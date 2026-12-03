"""Pack a painted hairstyle study into the full-colour portraits used by ClassicUO."""
import argparse
import cmath
import math
from pathlib import Path

from PIL import Image, ImageChops, ImageOps, ImageStat


CELL = (192, 256)
PALETTES = [
    ("#09090b", "#292528", "#938784"),
    ("#1b0a08", "#864027", "#f0aa75"),
    ("#21160e", "#a5804f", "#ffe6b0"),
    ("#19191c", "#9c9b9c", "#fff9ed"),
    ("#140d0a", "#5b3928", "#b18a69"),
]


def column_count(strip):
    # A face gives one warm peak per column. The study may have an extra
    # painting in a row, even when all the other rows have exactly six.
    sample = strip.crop((0, strip.height * .32, strip.width, strip.height * .70)).resize((252, 24))
    scores = [sum(r > 50 and r > g * 1.25 and g > b * 1.08
                  for r, g, b in sample.crop((x, 0, x + 1, 24)).getdata()) for x in range(sample.width)]
    def strength(count):
        return abs(sum(v * cmath.exp(2j * math.pi * count * x / len(scores)) for x, v in enumerate(scores)))
    return max(range(4, 9), key=strength)


def row_boundaries(source):
    # At a row break, textured shoulders give way to the flat background
    # around the next row's crowns. The break can be above the nominal third.
    width, height = source.size
    difference = ImageChops.difference(source.crop((4, 0, width, height)),
                                       source.crop((0, 0, width - 4, height)))
    red, green, blue = difference.split()
    texture = ImageChops.lighter(red, ImageChops.lighter(green, blue)).point(lambda v: 255 if v > 8 else 0)
    density = list(texture.resize((1, height), Image.Resampling.BOX).getdata())
    edges = [0]
    for row in (1, 2):
        nominal = height * row / 3
        band = round(height * .026)
        candidates = range(round(nominal) - band, round(nominal) + band + 1)
        edges.append(max(candidates, key=lambda y: sum(density[y-4:y]) - sum(density[y:y+4])))
    return [*edges, height]


def column_boundaries(strip, count):
    width, height = strip.size
    nominal = [round(col * width / count) for col in range(count + 1)]
    if count == 6:
        return nominal
    # Extra studies can taper in width across a row. Find clear backdrop
    # between the heads, using the edge of each shoulder to resolve wide gaps.
    heads = strip.crop((0, height // 5, width, height * 7 // 10)).convert("L")
    foreground = heads.point(lambda v: min(100, max(0, (v - 27) * 3)))
    density = list(foreground.resize((width, 1), Image.Resampling.BOX).getdata())
    shoulders = strip.crop((0, height * 77 // 100, width, height * 96 // 100)).convert("L")
    difference = ImageChops.difference(shoulders.crop((1, 0, width, shoulders.height)),
                                       shoulders.crop((0, 0, width - 1, shoulders.height)))
    edges = [0] + list(difference.resize((width - 1, 1), Image.Resampling.BOX).getdata())
    span = width / count
    cuts = [0]
    for mid in nominal[1:-1]:
        def cost(x):
            brightness = sum(density[x-3:x+4]) / 7
            jump = min(55, max(edges[x-1:x+2]))
            return brightness * 2.1 - jump * .52 + abs(x - mid) / span * 17
        cuts.append(min(range(round(mid - span / 2), round(mid + span / 2) + 1), key=cost))
    return [*cuts, width]


def paintings(source, excluded, face=None):
    heights = row_boundaries(source)
    for row in range(3):
        strip = source.crop((0, heights[row], source.width, heights[row + 1]))
        count = column_count(strip)
        skip = set()
        if row == 2 and count == 7:
            # In these reviewed studies column three has the cleaner elven
            # long or braided bun. Three sheets put a second knob there.
            reviewed = face is not None and (1 <= face <= 139 or face == 214 or 1001 <= face <= 1009)
            skip = {1 if reviewed and face not in (71, 93, 105) else 2}
        skip = excluded.get(row, skip)
        if count - len(skip) != 6:
            raise ValueError(f"Row {row + 1} has {count} columns. Inspect the study and specify any extra cells.")
        edges = column_boundaries(strip, count)
        for col in range(count):
            if col not in skip:
                cell = strip.crop((edges[col] + 2, 2, edges[col + 1] - 2, strip.height - 2))
                # Retain the whole crown and both shoulders. Pad with the
                # painting's edge colour when the source cell is unusually wide.
                yield ImageOps.pad(cell, CELL, method=Image.Resampling.LANCZOS, color=cell.getpixel((0, 0)))


def dye_portraits(cell, bald, palettes):
    red, green, blue = cell.split()
    chroma = ImageChops.subtract(ImageChops.darker(green, blue), red)
    mask = chroma.point(lambda v: min(255, v * 20))
    area = ImageStat.Stat(mask).mean[0] / 255
    if bald:
        if area > .055:
            raise ValueError(f"Bald study has {area:.0%} marked hair. Inspect the grid alignment.")
        return [cell] * len(palettes)
    if area < .009:
        raise ValueError(f"Haired study has only {area:.1%} marked hair. Inspect the source painting.")
    light = ImageOps.grayscale(cell)
    return [Image.composite(ImageOps.colorize(light, shadow, high, middle, 0, 185, 69), cell, mask)
            for shadow, middle, high in palettes]


def pack(path, output, excluded):
    face = int(path.stem.split("-")[0])
    # These creator faces have native brown hair. A fifth column keeps their
    # original colour available for a cut without charging them for a dye.
    group, index = divmod(face - 1, 56)
    originally_bald = index // 4 == (9 if group < 2 else 8)
    colours = 5 if index % 4 == 1 and not originally_bald else 4
    with Image.open(path) as study:
        study = study.convert("RGB")
        if face == 1008:
            # Zevior has eight horn shapes and a bare head, all at his original hue.
            cells = [ImageOps.pad(study.crop((col * study.width // 3 + 2, row * study.height // 3 + 2,
                                              (col + 1) * study.width // 3 - 2, (row + 1) * study.height // 3 - 2)),
                                  CELL, method=Image.Resampling.LANCZOS, color=study.getpixel((0, 0)))
                     for row in range(3) for col in range(3)]
        else:
            cells = list(paintings(study, excluded, face))
    if face in (1, 11, 21, 31, 43, 115, 153, 160, 168, 177, 208, 209):
        # A few bald studies retain keyed wisps behind the ear. Restore the
        # adjacent painted backdrop in that area, preserving the face and ear.
        bald = cells[-1]
        right = face == 153
        box = (128, 116, 143, 160) if right else (40, 116, 88, 165)
        patch = bald.crop(box)
        red, green, blue = patch.split()
        fringe = ImageChops.subtract(ImageChops.darker(green, blue), red).point(lambda v: min(255, v * 30))
        offset = 12 if right else -24
        backdrop = bald.crop((box[0] + offset, box[1], box[2] + offset, box[3]))
        bald.paste(backdrop, box, fringe)
    palettes = PALETTES[:colours]
    if face > 1000:
        native = {1001: PALETTES[4], 1002: PALETTES[1], 1003: PALETTES[4], 1005: PALETTES[4], 1010: PALETTES[4]}
        palettes = PALETTES[:4] + ([native[face]] if face in native else [])
    columns = 1 if face == 1008 else len(palettes)
    pages = []
    for page in range((len(cells) + 3) // 4):
        rows = cells[page * 4:page * 4 + 4]
        sheet = Image.new("RGB", (CELL[0] * columns, CELL[1] * len(rows)))
        for row, cell in enumerate(rows):
            portraits = [cell] if face == 1008 else dye_portraits(cell, page * 4 + row == 17, palettes)
            for col, portrait in enumerate(portraits):
                sheet.paste(portrait, (col * CELL[0], row * CELL[1]))
        pages.append(sheet)
    output.mkdir(parents=True, exist_ok=True)
    for page, sheet in enumerate(pages):
        target = output / f"{face}-{page}.jpg"
        staged = target.with_suffix(".part")
        sheet.save(staged, "JPEG", quality=90, subsampling=0, optimize=True)
        staged.replace(target)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("studies", type=Path, nargs="+")
    parser.add_argument("--output", type=Path, default=Path("art/player-ui/hairstyles"))
    parser.add_argument("--skip", action="append", default=[], metavar="ROW,COLUMN",
                        help="omit an extra painting, using one-based row and column numbers")
    args = parser.parse_args()
    excluded = {}
    for item in args.skip:
        row, col = map(int, item.split(","))
        excluded.setdefault(row - 1, set()).add(col - 1)
    for study in args.studies:
        try:
            pack(study, args.output, excluded)
        except ValueError as error:
            parser.exit(1, f"{study}: {error}\n")


if __name__ == "__main__":
    main()
