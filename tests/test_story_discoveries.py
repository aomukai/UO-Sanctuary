"""The 64-bit discovery mask is full; new discoveries use the ordered CompanionEntry axis.

``StoryDiscoveries`` occupies bits 0..63 of a ``ulong`` and bit 63 is already taken, so a 65th
discovery cannot be a new flag. ``StoryJournal`` already persists ``DiscoveryOrder`` (save v17+)
over ``CompanionEntry`` ids starting at 64, so a new discovery is simply the next ``CompanionEntry``
id. The mask stays as a derived projection, which keeps the save layout and the
``PortraitProtocol.BritainDiscoveries`` wire kind compatible. See docs/architecture-contracts.md.
"""
import importlib.util
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[1]
_spec = importlib.util.spec_from_file_location(
    "architecture_contracts", ROOT / "tools/architecture_contracts.py")
contracts = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(contracts)


class StoryDiscoveryTests(unittest.TestCase):
    def setUp(self):
        self.mask = dict(contracts.story_discoveries())
        self.entries = dict(contracts.companion_entries())

    def test_every_mask_member_is_a_distinct_power_of_two(self):
        bits = [value for name, value in self.mask.items() if name != "None"]
        self.assertEqual(self.mask["None"], 0)
        self.assertEqual(len(bits), len(set(bits)), "two discovery flags share a bit")
        for value in bits:
            self.assertEqual(value & (value - 1), 0, f"{value} is not a power of two")

    def test_mask_bits_are_fully_consumed(self):
        # The trigger for this whole contract: bits 0..63 are all in use.
        used = {value.bit_length() - 1 for value in self.mask.values() if value}
        self.assertEqual(used, set(range(64)), f"mask bits in use: {sorted(used)}")

    def test_companion_entries_start_above_the_mask_and_are_ordered(self):
        values = [value for _, value in contracts.companion_entries()]
        self.assertEqual(values, sorted(values), "CompanionEntry ids must be strictly increasing")
        self.assertEqual(values, list(range(64, 64 + len(values))), "ids must be contiguous from 64")
        self.assertGreaterEqual(min(values), 64)
        self.assertLessEqual(max(values), 255, "ids must fit in the byte the save format uses")

    def test_discovery_count_is_one_past_the_last_ordered_id(self):
        self.assertEqual(contracts.discovery_count(), max(self.entries.values()) + 1)

    def test_axes_do_not_share_names_or_ids(self):
        self.assertEqual(set(self.mask) & set(self.entries), set(), "a name is in both axes")
        # The mask axis is a bit *index* (0..63); the ordered axis is an *id* (>= 64).
        bits = {value.bit_length() - 1 for value in self.mask.values() if value}
        self.assertLessEqual(max(bits), 63)
        self.assertGreaterEqual(min(self.entries.values()), 64)
        self.assertLess(max(bits), min(self.entries.values()))

    def test_ordered_axis_width_matches_the_save_format(self):
        self.assertEqual(
            contracts.enum_underlying_type(contracts.read_source(contracts.STORY_JOURNAL), "CompanionEntry"),
            "byte")
        # If this fails, widen CompanionEntry (byte -> ushort) and bump the save version: the
        # ordered axis has run out of ids.
        self.assertLessEqual(contracts.discovery_count(), 256)

    def test_every_referenced_discovery_flag_exists(self):
        unknown = contracts.story_discoveries_consumers() - set(self.mask)
        self.assertEqual(unknown, set(), f"references to undefined StoryDiscoveries flags: {unknown}")


if __name__ == "__main__":
    unittest.main()
