import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

from tools.companion_practice import (
    CHAT_TOKENS, REPORT_TOKENS, Model, Ollama, OpenRouter, PracticeError, SCENES, chat_messages, memory_report,
    openrouter_key, sample_transcript, validate_report,
)


class CompanionPracticeTests(unittest.TestCase):
    def test_ollama_memory_report_uses_local_schema_and_disables_optional_thinking(self):
        client = Ollama()
        report = {"schema_version": 1, "memorable": False, "discussion_summary": "They said hello.",
                  "memory_proposals": []}
        reply = {"done": True, "done_reason": "stop", "message": {"content": json.dumps(report)}}
        with patch.object(client, "_request", side_effect=[{"thinking": {"values": [True, False]}}, reply]) as request:
            actual, completion = memory_report(client, Model("localmodel:latest", "Local"), "ENU",
                                               sample_transcript(False))
            self.assertEqual(actual, report)
            self.assertEqual(completion.provider, "Ollama")
            path, payload = request.call_args.args
            self.assertEqual(path, "/api/chat")
            self.assertIs(payload["think"], False)
            self.assertIn("memory_proposals", payload["format"]["properties"])
            self.assertFalse(request.call_args.kwargs["authenticated"])

    def test_reads_only_openrouter_key_from_dotenv(self):
        with TemporaryDirectory() as folder:
            path = Path(folder) / ".env"
            path.write_text('DEEPSEEK_API_KEY=something_else\nexport OPENROUTER_API_KEY="sample-fixture-value" # comment\n')
            self.assertEqual(openrouter_key(path), "sample-fixture-value")
            path.write_text("DEEPSEEK_API_KEY=still_not_openrouter\n")
            with self.assertRaisesRegex(PracticeError, "Set OPENROUTER_API_KEY"):
                openrouter_key(path)

    def test_stage_and_setting_are_separate_and_future_facts_are_absent(self):
        jail, danger, camp, finished = [chat_messages(scene, "JPN", [], "Tell me about your travels.")[0]["content"]
                                        for scene in SCENES]
        self.assertIn("Answer in Japanese", jail)
        self.assertNotIn("Bragi", jail)
        self.assertIn("Keep your voice down", danger)
        self.assertIn("time to talk frankly", camp)
        self.assertNotIn("demons kill Bragi", camp)
        self.assertIn("Rhazek told you he saw", finished)

    def test_mundane_report_passes_and_missing_decision_rejects(self):
        report = {"schema_version": 1, "memorable": False, "discussion_summary": "They greeted each other.",
                  "memory_proposals": []}
        self.assertEqual(validate_report(json.dumps(report), sample_transcript(False)), report)
        duplicated = json.dumps(report).replace('"memorable": false', '"memorable": true, "memorable": false')
        with self.assertRaisesRegex(PracticeError, "repeats a field"):
            validate_report(duplicated, sample_transcript(False))
        del report["memorable"]
        with self.assertRaisesRegex(PracticeError, "missing required fields"):
            validate_report(json.dumps(report), sample_transcript(False))

    def test_report_rejects_unknown_memory_and_evidence(self):
        change = {"operation": "add", "target_memory_id": None, "text": "The Avatar wants to write their sister.",
                  "source": "conversation", "evidence_message_ids": ["m1"]}
        report = {"schema_version": 1, "memorable": True, "discussion_summary": "They discussed a letter.",
                  "memory_proposals": [change]}
        self.assertEqual(validate_report(json.dumps(report), sample_transcript(True)), report)
        change["evidence_message_ids"] = ["another-character"]
        with self.assertRaisesRegex(PracticeError, "outside this conversation"):
            validate_report(json.dumps(report), sample_transcript(True))
        change.update(operation="update", target_memory_id="another-memory", evidence_message_ids=["m1"])
        with self.assertRaisesRegex(PracticeError, "unknown or inapplicable memory"):
            validate_report(json.dumps(report), sample_transcript(True))

    def test_provider_uses_selected_model_and_rejects_truncated_output(self):
        client = OpenRouter("")
        model = Model("author/model", "Practice", structured=True)
        response = {"choices": [{"finish_reason": "stop", "message": {"content": "{}"}}], "model": "author/model"}
        with patch.object(client, "_request", return_value=response) as request:
            self.assertEqual(client.complete(model, [], 100, report=True).text, "{}")
            endpoint, payload = request.call_args.args
            self.assertEqual(endpoint, "/chat/completions")
            self.assertEqual(payload["model"], model.id)
            self.assertEqual(payload["max_tokens"], 100)
            self.assertNotIn("reasoning", payload)
            self.assertEqual(payload["response_format"]["type"], "json_schema")
            self.assertTrue(payload["provider"]["require_parameters"])
            response["choices"][0]["finish_reason"] = "length"
            with self.assertRaisesRegex(PracticeError, "reply limit"):
                client.complete(model, [], 100)

    def test_practice_prefers_thinking_off_or_lowest_supported_effort(self):
        client = OpenRouter("")
        response = {"choices": [{"finish_reason": "stop", "message": {"content": "Aye."}}]}
        cases = (
            ({"mandatory": False, "supported_efforts": ["high", "none"]}, {"effort": "none", "exclude": True}, 550),
            ({"mandatory": False}, {"enabled": False}, 550),
            ({"mandatory": True, "supported_efforts": ["high", "medium", "low"]},
             {"effort": "low", "exclude": True}, 3_550),
            ({"mandatory": True, "supported_efforts": None}, {"effort": "minimal", "exclude": True}, 3_550),
            ({"mandatory": True, "supports_max_tokens": True}, {"max_tokens": 1_536, "exclude": True}, 3_550),
        )
        for metadata, reasoning, limit in cases:
            with self.subTest(metadata=metadata), patch.object(client, "_request", return_value=response) as request:
                model = Model.from_catalogue({"id": "author/model", "reasoning": metadata})
                client.complete(model, [], CHAT_TOKENS)
                payload = request.call_args.args[1]
                self.assertEqual(payload["reasoning"], reasoning)
                self.assertEqual(payload["max_tokens"], limit)

    def test_more_output_room_retries_a_truncated_memory_report_within_provider_cap(self):
        model = Model.from_catalogue({"id": "author/model", "supported_parameters": ["structured_outputs"],
                                      "reasoning": {"mandatory": True, "supported_efforts": ["medium", "low"]},
                                      "top_provider": {"max_completion_tokens": 5_000}})
        client = OpenRouter("")
        report = {"schema_version": 1, "memorable": False, "discussion_summary": "They exchanged greetings.",
                  "memory_proposals": []}
        usage = {"total_tokens": 5_700, "completion_tokens_details": {"reasoning_tokens": 3_849}}
        truncated = {"choices": [{"finish_reason": "length", "message": {"content": "{"}}], "usage": usage}
        success = {"choices": [{"finish_reason": "stop", "message": {"content": json.dumps(report)}}], "usage": usage}
        transcript = sample_transcript(False)
        with patch.object(client, "_request", side_effect=[truncated, success]) as request:
            with self.assertRaisesRegex(PracticeError, r"3,850-token.*3,849 thinking tokens.*More output room"):
                memory_report(client, model, "ENU", transcript)
            self.assertEqual(request.call_count, 1)
            actual, completion = memory_report(client, model, "ENU", transcript, extra_room=True)
            self.assertEqual(actual, report)
            self.assertEqual(completion.thinking_tokens, 3_849)
            first, second = (call.args[1] for call in request.call_args_list)
            self.assertEqual(first["max_tokens"], REPORT_TOKENS + 3_000)
            self.assertEqual(second["max_tokens"], 5_000)
            self.assertEqual(first["reasoning"], second["reasoning"])
            self.assertEqual(first["messages"], second["messages"])

    def test_dynamic_routing_budget_respects_small_context_without_forcing_reasoning_settings(self):
        client = OpenRouter("")
        model = Model.from_catalogue({"id": "openrouter/free", "context_length": 4_096})
        response = {"choices": [{"finish_reason": "stop", "message": {"content": "Aye."}}]}
        with patch.object(client, "_request", return_value=response) as request:
            client.complete(model, [{"role": "user", "content": "é" * 1_000}], CHAT_TOKENS, extra_room=True)
            payload = request.call_args.args[1]
            self.assertEqual(payload["max_tokens"], 1_840)
            self.assertNotIn("reasoning", payload)
