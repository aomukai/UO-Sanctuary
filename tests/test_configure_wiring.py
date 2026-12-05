"""Configure must wire hooks and create stores; it must not read the world or another store.

``Configure`` runs from ``Main.ConfigurePrompts -> Configure`` before ``World.Load`` and before
any save is read, so a world read there silently sees an empty world. World access belongs in an
``Initialize`` / ``ServerStarted`` handler. The check is a static scan of the content tree; see
docs/architecture-contracts.md.
"""
import importlib.util
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[1]
_spec = importlib.util.spec_from_file_location(
    "architecture_contracts", ROOT / "tools/architecture_contracts.py")
contracts = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(contracts)


class ConfigureWiringTests(unittest.TestCase):
    def test_no_configure_reads_the_world_or_another_store(self):
        violations = contracts.configure_wiring_violations()
        self.assertEqual(
            violations, [],
            f"Configure must not read the world or dereference another store: {violations}")

    def test_extractor_still_sees_the_whole_configure_population(self):
        # Guards against the extractor silently matching nothing after a refactor.
        self.assertGreaterEqual(contracts.configure_method_count(), 250)

    def test_synchronous_world_read_is_flagged_but_a_deferred_one_is_not(self):
        sync = "{ var m = World.Mobiles; }"
        self.assertIsNotNone(
            contracts.FORBIDDEN_IN_CONFIGURE.search(contracts.top_level(sync)))

        deferred = "{ EventSink.ServerStarted += () => { var m = World.Mobiles; }; }"
        self.assertIsNone(
            contracts.FORBIDDEN_IN_CONFIGURE.search(contracts.top_level(deferred)))

    def test_expression_bodied_configure_does_not_borrow_the_next_method_body(self):
        # `Configure() => EventSink.ServerStarted += Install;` must yield only the wiring line,
        # not the following method's braces (which may legitimately read the world).
        body = contracts.top_level("{ EventSink.ServerStarted += Install; }")
        self.assertNotIn("World.", body)


if __name__ == "__main__":
    unittest.main()
