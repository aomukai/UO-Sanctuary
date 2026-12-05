"""Evidence freshness: stale provenance is not the same as a failed qualification.

The evidence corpus records the sources and snapshots available when it was generated
(tools/reference/README.md), and the project already treats source digests from an earlier
qualification as expected history (docs/local-development.md, docs/roadmap.md). So a referenced
file changing is drift to surface, not a failure to raise; only evidence that self-reports failure
is ``failed``. Files the evidence does not name are never consulted, so an unrelated change cannot
invalidate it.
"""
import hashlib
import importlib.util
import json
from pathlib import Path
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
_spec = importlib.util.spec_from_file_location(
    "architecture_contracts", ROOT / "tools/architecture_contracts.py")
contracts = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(contracts)


def _sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


class EvidenceClassifierTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.target = self.root / "src" / "Thing.cs"
        self.target.parent.mkdir(parents=True)
        self.target.write_text("current\n")

    def test_matching_in_repo_hash_is_ok(self):
        doc = {"fixture": {"path": "src/Thing.cs", "sha256": _sha(self.target)}}
        self.assertEqual(contracts.classify_evidence(doc, self.root)[0], "ok")

    def test_changed_in_repo_hash_is_stale_not_failed(self):
        doc = {"fixture": {"path": "src/Thing.cs", "sha256": "0" * 64}}
        self.assertEqual(contracts.classify_evidence(doc, self.root)[0], "stale")

    def test_missing_in_repo_file_is_stale(self):
        doc = {"fixture": {"path": "src/Gone.cs", "sha256": "0" * 64}}
        self.assertEqual(contracts.classify_evidence(doc, self.root)[0], "stale")

    def test_self_reported_failure_is_failed(self):
        doc = {"verified": False, "fixture": {"path": "src/Thing.cs", "sha256": _sha(self.target)}}
        self.assertEqual(contracts.classify_evidence(doc, self.root)[0], "failed")

    def test_external_only_reference_is_unverifiable(self):
        doc = {"sourceHashes": {"source/D2Common/src/Path/Path.cpp": "a" * 64}}
        self.assertEqual(contracts.classify_evidence(doc, self.root)[0], "unverifiable")

    def test_unrelated_change_does_not_invalidate_evidence(self):
        doc = {"fixture": {"path": "src/Thing.cs", "sha256": _sha(self.target)}}
        (self.root / "src" / "Unrelated.cs").write_text("churn\n")
        self.assertEqual(contracts.classify_evidence(doc, self.root)[0], "ok")


class EvidenceCorpusTests(unittest.TestCase):
    def test_no_corpus_evidence_self_reports_failure(self):
        files = sorted((ROOT / "tools" / "reference").glob("*evidence*.json"))
        self.assertGreater(len(files), 100, "evidence corpus not found")
        failed = []
        counts = {"ok": 0, "stale": 0, "failed": 0, "unverifiable": 0}
        for path in files:
            try:
                doc = json.loads(path.read_text())
            except json.JSONDecodeError as error:  # pragma: no cover - diagnostic path
                self.fail(f"{path.name} is not valid JSON: {error}")
            status, reasons = contracts.classify_evidence(doc)
            counts[status] += 1
            if status == "failed":
                failed.append((path.name, reasons))
        self.assertEqual(failed, [], f"evidence self-reports failure: {failed}")
        self.assertEqual(sum(counts.values()), len(files))


if __name__ == "__main__":
    unittest.main()
