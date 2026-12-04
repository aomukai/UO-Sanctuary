"""The authoring tool uses the same reviewed sources as the native variant catalogue."""

import json
from pathlib import Path
import re
import struct
import sys
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))

from tools.mob_bake import BALANCE, MobCatalog, load_json, mob_sheet, pool_chance_summary, project_levels

PINNED_MONLVL = ROOT / ".local/research/foundation-pinned/MonLvl.txt"
RONIN = "Server.Mobiles.Ronin"
SUCCUBUS = "Server.Mobiles.Succubus"


class MobCreatorTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.catalog = MobCatalog()

    @unittest.skipUnless(PINNED_MONLVL.exists(), "Pinned source cache unavailable")
    def test_level_factors_match_the_pinned_table(self):
        self.assertEqual(self.catalog.levels, project_levels(PINNED_MONLVL, load_json(BALANCE / "d2-creature-fields.json")))

    def test_default_higher_difficulty_stats_match_the_runtime_catalogue(self):
        catalogue = load_json(BALANCE / "creature-difficulties.json")
        expected_types = set()
        for group in catalogue["groups"]:
            for base in group["types"]:
                expected_types.add(base)
                for difficulty, expected in group["variants"].items():
                    stats = self.catalog.bake("Fixture", base, expected["level"], difficulty)["stats"]
                    for field in ("life", "defense", "resistances"):
                        self.assertEqual(stats[field], expected[field], (base, difficulty, field))
                    for mode, attack in (("A1", "attack1"), ("A2", "attack2")):
                        if mode in stats["attacks"]:
                            expected_attack = expected[attack]
                            self.assertEqual(stats["attacks"][mode],
                                             {key: expected_attack[key] for key in stats["attacks"][mode]})
        self.assertEqual(set(self.catalog.bases), expected_types)

    def test_normal_and_custom_levels(self):
        ronin = self.catalog.bake("Ronin", RONIN, 24, "Normal")
        self.assertEqual(ronin["stats"]["life"], 123)
        self.assertEqual(ronin["counterpart"], "cr_lancer5")
        lower = self.catalog.bake("Succubus", SUCCUBUS, 50, "Hell")
        higher = self.catalog.bake("Succubus", SUCCUBUS, 83, "Hell")
        self.assertLess(lower["stats"]["life"], higher["stats"]["life"])
        self.assertLess(lower["stats"]["attacks"]["A1"]["maxDamage"], higher["stats"]["attacks"]["A1"]["maxDamage"])
        self.assertEqual(lower["stats"]["resistances"], higher["stats"]["resistances"])

    def test_role_appearances_export_with_original_base_stats(self):
        standard = self.catalog.bake("Fixture", RONIN, 24, "Normal")
        self.assertNotIn("appearance", standard)
        expected = {f"{species}-{role}" for species in ("orc", "lizardman", "ratman", "ogre", "troll")
                    for role in ("warrior", "archer", "rogue", "caster")}
        expected.add("yomotsu-miner")
        self.assertEqual(set(self.catalog.appearances), expected)
        for key, body in self.catalog.appearances.items():
            mob = self.catalog.bake("Fixture", RONIN, 24, "Normal", appearance=key)
            self.assertEqual(mob, dict(standard, appearance=key, body=body))
            self.assertIn(key.replace("-", " ").title(), mob_sheet("Looks", [mob], self.catalog.source_commit))
        with self.assertRaisesRegex(ValueError, "appearance"):
            self.catalog.bake("Fixture", RONIN, 24, "Normal", appearance="missing")

    def test_level_range_bakes_each_level_and_keeps_fixed_entries_compatible(self):
        def bake(level, maximum_level=None):
            return self.catalog.bake("Kensai", RONIN, level, "Nightmare", players=3, maximum_level=maximum_level)

        fixed = bake(64)
        self.assertEqual(fixed, bake(64, 64))
        self.assertNotIn("levelStats", fixed)
        ranged = bake(64, 66)
        self.assertEqual((ranged["level"], ranged["maximumLevel"]), (64, 66))
        self.assertEqual(list(ranged["levelStats"]), ["64", "65", "66"])
        for level in range(64, 67):
            self.assertEqual(ranged["levelStats"][str(level)], {key: bake(level)[key] for key in ("baseStats", "stats")})
        sheet = mob_sheet("RoninLow", [ranged], self.catalog.source_commit)
        self.assertIn("Level 64–66 · Nightmare · Players 3 · 3,404–3,562 HP", sheet)
        self.assertEqual(json.loads(sheet.split("```json\n")[1].split("\n```")[0]), ranged)
        for invalid in (63, 100, "66", True):
            with self.subTest(maximum_level=invalid), self.assertRaisesRegex(ValueError, "maximum level"):
                bake(64, invalid)

    def test_custom_body_ids_address_complete_animation_blocks(self):
        archive = ROOT / "art/monster-roles/monster-roles"
        idx = archive.with_suffix(".idx").read_bytes()
        data = archive.with_suffix(".mul").read_bytes()
        custom = sorted(body for body in self.catalog.appearances.values() if body >= 2019)
        self.assertEqual(custom, list(range(2019, 2036)))
        self.assertEqual(self.catalog.appearances["yomotsu-miner"], 1998)
        custom.extend((1999, 1998))  # The Tetsubo Oni and Yomotsu miner follow the original roles.
        self.assertEqual(len(idx), len(custom) * 22 * 5 * 12)
        for slot, body in enumerate(custom):
            with self.subTest(body=body):
                for action in range(22):
                    for facing in range(5):
                        entry = ((slot * 22 + action) * 5 + facing) * 12
                        offset, length, _ = struct.unpack_from("<III", idx, entry)
                        self.assertLessEqual(offset + length, len(data))
                        frames, = struct.unpack_from("<I", data, offset + 512)
                        self.assertGreaterEqual(frames, {0: 10, 2: 4, 4: 4, 12: 4}.get(action, 1))

    def test_player_count_scales_life_and_experience(self):
        base = self.catalog.bake("Guard", RONIN, 53, "Nightmare")["stats"]
        self.assertEqual(base["life"], 1270)
        for players, multiplier in ((3, 2), (5, 3)):
            with self.subTest(players=players):
                mob = self.catalog.bake("Guard", RONIN, 53, "Nightmare", players=players)
                self.assertEqual(mob["players"], players)
                self.assertEqual(mob["baseStats"], {"life": base["life"], "experience": base["experience"]})
                self.assertEqual(mob["stats"], dict(base, life=1270 * multiplier,
                                                    experience=base["experience"] * multiplier))

    def test_player_scaling_respects_the_runtime_life_limit(self):
        mob = self.catalog.bake("Juggernaut", "Server.Mobiles.Juggernaut", 99, "Hell", players=5)
        self.assertGreater(mob["baseStats"]["life"] * 3, 65_000)
        self.assertEqual(mob["stats"]["life"], 65_000)
        self.assertEqual(mob["stats"]["experience"], mob["baseStats"]["experience"] * 3)

    def test_sheet_retains_order_selected_skills_and_authored_behaviour(self):
        custom = "Calls for help after the first hit.\nOnly once per fight."
        guard = self.catalog.bake("North Gate Guard", RONIN, 53, "Nightmare", ["Bless", "Feint", "Bless"], custom,
                                 players=5)
        scout = self.catalog.bake("North Gate Scout", RONIN, 48, "Nightmare", ["Backstab"], players=3)
        text = mob_sheet("North Gate", [guard, scout], self.catalog.source_commit)
        self.assertTrue(text.startswith("# North Gate\n"))
        self.assertIn("Nightmare · Players 5 · 3,810 HP", text)
        self.assertIn("Nightmare · Players 3", text)
        self.assertEqual([json.loads(block) for block in re.findall(r"```json\n(.+?)\n```", text, re.S)], [guard, scout])
        self.assertEqual(guard["abilities"], ["Bless", "Feint"])
        self.assertEqual(guard["customAbility"], custom)
        self.assertEqual(scout["abilities"], ["Backstab"])

    def test_weighted_pool_exports_each_spawn_chance_and_total(self):
        entries = (("RedSolenWorker", 20), ("RedSolenWarrior", 20), ("BlackSolenWorker", 20),
                   ("BlackSolenWarrior", 20), ("Beetle", 10), ("GiantSpider", 10))
        mobs = [self.catalog.bake(name, f"Server.Mobiles.{name}", 42, "Normal", spawn_chance=chance)
                for name, chance in entries]
        text = mob_sheet("SolenLow", mobs, self.catalog.source_commit)
        self.assertIn("Pool total 100% / 100%", text)
        blocks = [json.loads(block) for block in re.findall(r"```json\n(.+?)\n```", text, re.S)]
        self.assertEqual([mob["spawnChancePercent"] for mob in blocks], [20, 20, 20, 20, 10, 10])

    def test_incomplete_pool_can_be_exported(self):
        guard = self.catalog.bake("Guard", RONIN, 53, "Nightmare", spawn_chance=" 90% ")
        scout = self.catalog.bake("Scout", RONIN, 48, "Nightmare", spawn_chance="")
        self.assertNotIn("spawnChancePercent", scout)
        self.assertEqual(pool_chance_summary([scout]), "")
        sheet = mob_sheet("Guard patrol", [guard, scout], self.catalog.source_commit)
        self.assertIn("Pool total 90% / 100% · Missing chances 1", sheet)
        self.assertEqual(pool_chance_summary([guard, guard]), "Pool total 180% / 100%")

    def test_invalid_inputs(self):
        for args in (("", RONIN, 50, "Normal"), ("Ronin", RONIN, 100, "Normal"),
                     ("Ronin", RONIN, 32.5, "Normal"), ("Ronin", RONIN, 50, "Hard"),
                     ("Ronin", "Unmapped", 50, "Normal"), ("Ronin", RONIN, 50, "Normal", ["Energy Vortex"])):
            with self.subTest(args=args), self.assertRaises(ValueError):
                self.catalog.bake(*args)
        with self.assertRaises(ValueError):
            mob_sheet("Empty", [], self.catalog.source_commit)
        with self.assertRaises(ValueError):
            self.catalog.bake("Ronin", RONIN, 50, "Normal", players=0)
        for chance in (0, -1, 101, "12.5", "five", True):
            with self.subTest(chance=chance), self.assertRaises(ValueError):
                self.catalog.bake("Ronin", RONIN, 50, "Normal", spawn_chance=chance)


if __name__ == "__main__":
    unittest.main()
