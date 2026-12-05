"""Persistence load-order contract: stores may not read each other during Deserialize.

``Deserialize`` runs in priority order (``PersistenceComparer``; ``CallPriority`` defaults to 50),
so a store that reads another store while deserializing would depend on that store's priority.
Cross-store reads are only valid from ``PostDeserialize``, which runs after every store has been
deserialized (``World.PostDeserializeAll``). See docs/architecture-contracts.md.

The analysis is static and heuristic: it extracts method bodies by brace matching and follows
same-file calls up to depth 3. A cross-file helper that reads another store would not be seen, so
the rule is stated as an invariant on the content tree rather than a proof.
"""
import importlib.util
from collections import defaultdict
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[1]
_spec = importlib.util.spec_from_file_location(
    "architecture_contracts", ROOT / "tools/architecture_contracts.py")
contracts = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(contracts)

# Cross-store reads reachable from Deserialize would impose a load-order dependency; the set is
# empty on purpose. An intentional exception must be declared here with a reason.
DESERIALIZE_ALLOWLIST = {}

# PostDeserialize readers whose target has a higher-or-equal priority. PostDeserializeAll runs
# after every Deserialize call, so no store ordering applies to the data; these are recorded to
# show why no priority reassignment is needed.
POSTDESERIALIZE_REVERSE_ALLOWLIST = {
    "CharacterProfiles": {
        "GearProfiles":
            "CharacterProfiles.PostDeserialize calls ClassGear.Profiles.Prune(); Prune is "
            "idempotent and operates on already-deserialized data, and GearProfiles.PostDeserialize "
            "prunes again.",
    },
}


class PersistenceContractTests(unittest.TestCase):
    def setUp(self):
        self.stores = contracts.parse_stores()
        self.cross = contracts.store_cross_reads()

    def test_store_inventory_is_complete_and_named(self):
        self.assertGreaterEqual(len(self.stores), 130)
        unnamed = [c for c, row in self.stores.items() if not row["name"]]
        self.assertEqual(unnamed, [], f"stores without a persistence name: {unnamed}")
        names = [row["name"] for row in self.stores.values()]
        self.assertEqual(len(names), len(set(names)), "two stores share a persistence file name")

    def test_no_store_reads_another_store_during_deserialize(self):
        unexpected = [
            row for row in self.cross["deserialize"]
            if row["target"] not in DESERIALIZE_ALLOWLIST.get(row["reader"], {})
        ]
        self.assertEqual(
            unexpected, [],
            f"stores read another store in Deserialize; move the read to PostDeserialize: {unexpected}")

    def test_postdeserialize_reads_stay_within_documented_reverse_order_exceptions(self):
        violations = []
        for target, readers in self.cross["postdeserialize"].items():
            target_priority = self.stores[target]["priority"]
            for reader in readers:
                reader_priority = self.stores[reader]["priority"]
                reverse = (
                    reader_priority is not None
                    and target_priority is not None
                    and reader_priority <= target_priority)
                if reverse and target not in POSTDESERIALIZE_REVERSE_ALLOWLIST.get(reader, {}):
                    violations.append((reader, reader_priority, target, target_priority))
        self.assertEqual(violations, [], f"undocumented reverse-order PostDeserialize reads: {violations}")

    def test_stores_sharing_a_priority_do_not_depend_on_each_other(self):
        # Ties are only safe because tied stores are independent; assert that directly.
        by_priority = defaultdict(list)
        for cls, row in self.stores.items():
            by_priority[row["priority"]].append(cls)

        edges = set()
        for target, readers in self.cross["postdeserialize"].items():
            for reader in readers:
                edges.add((reader, target))
        for row in self.cross["deserialize"]:
            edges.add((row["reader"], row["target"]))

        for priority, classes in by_priority.items():
            for a in classes:
                for b in classes:
                    if a != b:
                        self.assertNotIn(
                            (a, b), edges,
                            f"{a} and {b} share priority {priority} and depend on each other")

    def test_deserialize_rule_detects_a_direct_and_a_transitive_read(self):
        direct = (
            "public class Fake {\n"
            "  public override void Deserialize(IGenericReader reader) { ClassCreation.Profiles.Touch(); }\n"
            "}\n")
        self.assertIn("ClassCreation", contracts.deserialize_cross_reads_in(direct))

        transitive = (
            "public class Fake {\n"
            "  public override void Deserialize(IGenericReader reader) { LoadAll(); }\n"
            "  private void LoadAll() { ClassGear.Profiles.Prune(); }\n"
            "}\n")
        self.assertIn("ClassGear", contracts.deserialize_cross_reads_in(transitive))

    def test_deserialize_rule_ignores_a_postdeserialize_only_read(self):
        src = (
            "public class Fake {\n"
            "  public override void Deserialize(IGenericReader reader) { }\n"
            "  public override void PostDeserialize() { ClassCreation.Profiles.Prune(); }\n"
            "}\n")
        self.assertEqual(contracts.deserialize_cross_reads_in(src), [])


if __name__ == "__main__":
    unittest.main()
