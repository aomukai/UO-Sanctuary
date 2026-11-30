import json
from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'tools'))
from build_named_skill_backlog import compile_backlog, render


class NamedSkillBacklogTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.data = compile_backlog()
        cls.items = {r['id']: r for r in cls.data['items']}

    def test_shared_control_and_excluded_charms_are_not_class_tasks(self):
        definitions = json.loads((ROOT / 'data/Sanctuary/Balance/unique-items.json').read_text())
        excluded = [r['id'] for r in definitions if r['baseCode'] in {'cm1', 'cm2', 'cm3'}]
        for item_id in ['unique/1', 'unique/5', 'unique/49', 'piece/66', 'piece/69', *excluded]:
            self.assertNotIn(item_id, self.items)
        self.assertNotIn('unique/62', self.items)  # Both arrow grants are supported.

    def test_reproducible_data_and_readable_checklist(self):
        self.assertEqual(self.data, json.loads((ROOT / 'data/Sanctuary/Balance/named-skill-backlog.json').read_text()))
        self.assertEqual(render(self.data), (ROOT / 'tools/reference/reports/deferred-named-skills.md').read_text())

    def test_completed_item_effects_leave_the_backlog(self):
        self.assertNotIn('unique/129', self.items)
        self.assertNotIn('unique/135', self.items)
        for item in ['unique/349', 'unique/353', 'unique/355', 'unique/365', 'unique/415']:
            self.assertNotIn(item, self.items)

    def test_spawnable_sets_are_complete(self):
        self.assertFalse(self.data['heldSetPartners'])
        self.assertFalse(any(row['sourceSpawnable'] for row in self.data['items']))
        self.assertEqual([group['name'] for group in self.data['sets']], ["Warlord's Glory"])


if __name__ == '__main__':
    unittest.main()
