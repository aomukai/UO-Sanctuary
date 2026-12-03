import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

from tools.companion_live import available_notes, story_checkpoints, CHARACTERS, configured_model, handle, scope_file, tested_model as verification_record
from tools.companion_practice import Model, OpenRouter, PracticeError
from tools.launcher_config import LauncherConfig, read_json, write_private_json


class LiveConversationTests(unittest.TestCase):
    def setUp(self):
        temporary = TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        root = Path(temporary.name)
        self.config = LauncherConfig(root / "game", root / "profile")
        self.model = Model("example/model", "Fixture")
        self.ai = {"provider": "online", "model": self.model.id, "openrouter_key": "synthetic-fixture-key",
                   "live_enabled": True}
        self.ai["live_test"] = verification_record(self.ai, self.model)
        write_private_json(self.config.path, {"version": 1, "ai": self.ai})
        self.request = {"character": 4, "tier": 2, "language": "ENU", "session": "a" * 32,
                        "scope": ["1" * 32, "test-owner", "42"],
                        "operation": "reply", "message": "Have you ever mended a sail?",
                        "facts": "The Avatar earned Grind's trust.", "location": "At a camp in Trammel.", "transcript": []}

    @staticmethod
    def completion(text):
        return {"choices": [{"finish_reason": "stop", "message": {"content": text}}]}

    def test_live_gate_requires_enabled_matching_model(self):
        self.assertIsNotNone(configured_model(self.ai))
        self.assertIsNone(configured_model({**self.ai, "live_enabled": False}))
        self.assertIsNone(configured_model({**self.ai, "model": "example/changed"}))
        self.assertIsNone(configured_model({**self.ai, "extra_room": True}))

    def test_all_requested_characters_use_their_own_voice_and_send_no_account_data(self):
        with patch.object(OpenRouter, "_request", return_value=self.completion("Aye.")) as provider:
            for character, (name, _) in CHARACTERS.items():
                self.assertEqual(handle(self.config.path, {**self.request, "character": character})["text"], "Aye.")
                messages = provider.call_args.args[1]["messages"]
                self.assertIn(f"Portray {name}", messages[0]["content"])
                self.assertIn(self.request["location"], messages[0]["content"])
                self.assertNotIn("test-owner", str(messages))
                self.assertNotIn(self.ai["openrouter_key"], str(messages))

    def test_memory_commits_once_and_stays_scoped_to_actor_character_world_and_tier(self):
        rows = [{"role": "user", "text": "My sister taught me to mend sails."},
                {"role": "assistant", "text": "A skill worth knowing."}]
        report = {"schema_version": 1, "memorable": True, "discussion_summary": "They discussed mending sails.",
                  "memory_proposals": [{"operation": "add", "target_memory_id": None,
                                        "text": "The Avatar's sister taught them to mend sails.",
                                        "source": "conversation", "evidence_message_ids": ["m1"]}]}
        with patch.object(OpenRouter, "_request", return_value=self.completion(json.dumps(report))) as provider:
            finish = {**self.request, "operation": "finish", "transcript": rows}
            handle(self.config.path, finish)
            handle(self.config.path, finish)
            self.assertEqual(provider.call_count, 1)
        path = scope_file(self.config.path, self.request, 4)
        self.assertEqual(read_json(path)["revision"], 1)
        self.assertEqual(path.stat().st_mode & 0o777, 0o600)

        with patch.object(OpenRouter, "_request", return_value=self.completion("Aye.")) as provider:
            for differences in ({}, {"tier": 1}, {"character": 5},
                                {"scope": ["1" * 32, "test-owner", "43"]},
                                {"scope": ["2" * 32, "test-owner", "42"]},
                                {"scope": ["1" * 32, "other-owner", "42"]}):
                handle(self.config.path, {**self.request, **differences})
                self.assertEqual("sister taught" in provider.call_args.args[1]["messages"][0]["content"],
                                 not differences)

        bad = {**finish, "session": "b" * 32}
        with patch.object(OpenRouter, "_request", return_value=self.completion('{"memorable":false}')):
            with self.assertRaises(PracticeError):
                handle(self.config.path, bad)
        state = read_json(path)
        self.assertEqual(state["revision"], 1)
        self.assertEqual(len(state["notes"]), 1)
        self.assertEqual(state["sessions"][-1]["status"], "failed")

    def test_memory_follows_the_actual_branch_after_loading_a_save(self):
        earlier = "Story checkpoints: discovery-64"
        ending = earlier + " discovery-65"
        other_branch = earlier + " discovery-66"
        state = {"notes": [{"id": "first", "text": "Before the choice.", "tier": 1},
                           {"id": "last", "text": "After the choice.", "tier": 1,
                            "checkpoints": story_checkpoints(ending)}]}
        for facts, expected in [(earlier, ["first"]), (other_branch, ["first"]), (ending, ["first", "last"])]:
            self.assertEqual([n["id"] for n in available_notes(state, 1, story_checkpoints(facts))], expected)

    def test_routine_conversation_does_not_change_memory(self):
        report = {"schema_version": 1, "memorable": False, "discussion_summary": "They greeted each other.",
                  "memory_proposals": []}
        rows = [{"role": "user", "text": "Hello."}, {"role": "assistant", "text": "Good day, Avatar."}]
        with patch.object(OpenRouter, "_request", return_value=self.completion(json.dumps(report))):
            handle(self.config.path, {**self.request, "operation": "finish", "transcript": rows})
        state = read_json(scope_file(self.config.path, self.request, 4))
        self.assertEqual(state["notes"], [])
        self.assertEqual(state["revision"], 0)
