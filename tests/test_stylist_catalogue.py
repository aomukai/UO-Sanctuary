"""Validate ClassicUO's shipped portrait pages against the saved creator templates."""
import re
import unittest
from pathlib import Path

from PIL import Image


ROOT = Path(__file__).resolve().parents[1]


class StylistCatalogueTest(unittest.TestCase):
    def test_all_human_and_elf_looks_have_complete_portrait_pages(self):
        source = (ROOT / "shared/AppearanceTemplates.cs").read_text()
        looks = source.split("// Human male, IDs", 1)[1].split("// Gargoyle male, IDs", 1)[0]
        templates = re.findall(r"new\(0x[0-9A-F]+, (0x[0-9A-F]+), (0x[0-9A-F]+),", looks)
        self.assertEqual(len(templates), 224)
        folder = ROOT / "art/player-ui/hairstyles"
        expected = set()
        for face, (graphic, hue) in enumerate(templates, start=1):
            # Brown-haired creator faces can also keep their original hue.
            columns = 5 if int(graphic, 16) and int(hue, 16) in (0x45A, 0x15B) else 4
            for page in range(5):
                path = folder / f"{face}-{page}.jpg"
                expected.add(path)
                with self.subTest(face=face, page=page), Image.open(path) as image:
                    self.assertEqual(image.format, "JPEG")
                    self.assertEqual(image.size, (192 * columns, 256 * (2 if page == 4 else 4)))
                    image.load()
        companion_columns = [5, 5, 5, 4, 5, 4, 4, 1, 4, 5]
        for face, columns in enumerate(companion_columns, start=1001):
            cuts = 9 if face == 1008 else 18
            for page in range((cuts + 3) // 4):
                path = folder / f"{face}-{page}.jpg"
                expected.add(path)
                with self.subTest(face=face, page=page), Image.open(path) as image:
                    self.assertEqual(image.size, (192 * columns, 256 * min(4, cuts - 4 * page)))
                    image.load()
        self.assertEqual(set(folder.glob("*.jpg")), expected)


if __name__ == "__main__":
    unittest.main()
