#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-or-later
"""Project the approved Buccaneer's Den painting onto independently sorted UO tiles."""

from collections import defaultdict
from math import floor
from pathlib import Path

from PIL import Image, ImageDraw

from build_succubus_bolt import encode_static

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "art/world/bucs-dry-dock"
SOURCE = ART / "site-study/brokers-shipyard-timber-turned.png"
FIRST_GRAPHIC = 59172
# The reference was shot at zoom 1.65, with the camera at (2778, 2146, -5).
# Register to the original 1120-pixel viewport, with the landing one Z above the road.
SCALE = 1120 * 1.65 / 1543
CAMERA = (2778, 2146)
ORIGIN = (1056, 719)

# Trace the yard only: the water, broker's house, road and foliage are live map art.
WALL = [(534,58),(551,52),(570,65),(569,77),(619,126),(626,123),(639,135),
        (638,144),(705,203),(715,199),(729,213),(729,222),(783,273),(793,268),
        (807,281),(807,288),(836,315),(843,312),(856,324),(856,385),(821,389),
        (790,367),(532,155)]
YARD = [(678,586),(681,487),(688,469),(702,460),(711,464),(751,422),(751,393),
        (765,380),(775,385),(827,338),(849,324),(855,360),(904,320),(998,351),
        (1010,375),(1172,504),(1182,510),(1275,608),(1272,619),(1300,704),
        (1309,718),(1309,760),(1246,815),(1231,835),(1173,885),(1149,906),
        (1111,941),(1088,933),(681,618)]
# The upper deck includes the shore entrance and the working apron. The stair,
# workbench, barrels, walls and ship below are scenery with collision.
DECK = [(757,487),(903,323),(1000,351),(1021,381),(1175,510),(1274,610),
        (1304,711),(1225,775),(852,482),(799,534)]
FURNITURE = [
    [(929,450),(976,461),(981,490),(959,505),(931,489)],
    [(1002,487),(1041,480),(1134,552),(1127,600),(1106,603),(1002,536)],
    [(1135,746),(1163,721),(1193,751),(1162,783)],
]


def polygon_mask(size, polygons):
    mask = Image.new("1", size)
    draw = ImageDraw.Draw(mask)
    for polygon in polygons:
        draw.polygon(polygon, fill=1)
    return mask


def pack():
    source = Image.open(SOURCE).convert("RGB")
    if source.size != (1543, 1019):
        raise ValueError("The yard outline is registered to the 1543 x 1019 approved painting.")
    mask = polygon_mask(source.size, [WALL, YARD])
    pixels = source.load()
    alpha = mask.convert("L").point(lambda v: 255 if v else 0)
    # Keep native animated water visible between and beneath the mooring piles.
    for y in range(50, 942):
        for x in range(531, 1311):
            r, g, b = pixels[x, y]
            if b > r * 1.32 and g > r * 1.18:
                alpha.putpixel((x, y), 0)
    image = source.convert("RGBA")
    image.putalpha(alpha)
    image = image.resize(tuple(round(d * SCALE) for d in source.size), Image.Resampling.LANCZOS)
    deck = polygon_mask(source.size, [DECK])
    furniture = polygon_mask(source.size, FURNITURE)
    # Assign the long upright bank wall to its foot rather than the road behind its top.
    wall = polygon_mask(source.size, [WALL])
    tiles = defaultdict(list)
    left, top, right, bottom = image.getbbox()
    raster = image.load()
    for y in range(top, bottom):
        for x in range(left, right):
            r, g, b, a = raster[x, y]
            if a < 128:
                continue
            sx, sy = int(x / SCALE), int(y / SCALE)
            support_y = y + (56 if wall.getpixel((sx, sy)) else 0)
            dx = floor(((x - ORIGIN[0]) + (support_y - ORIGIN[1])) / 44 + 0.5)
            dy = floor(((support_y - ORIGIN[1]) - (x - ORIGIN[0])) / 44 + 0.5)
            tiles[dx, dy].append((x, y, max(1, (r >> 3) << 10 | (g >> 3) << 5 | (b >> 3))))

    xmin, xmax = min(x for x, _ in tiles), max(x for x, _ in tiles)
    ymin, ymax = min(y for _, y in tiles), max(y for _, y in tiles)
    rows = []
    graphic = FIRST_GRAPHIC
    destination = ART / "statics"
    destination.mkdir(exist_ok=True)
    for dy in range(ymin, ymax + 1):
        row = ""
        for dx in range(xmin, xmax + 1):
            section = tiles.get((dx, dy))
            if not section:
                row += "."
                continue
            cx = ORIGIN[0] + 22 * (dx - dy)
            cy = ORIGIN[1] + 22 * (dx + dy)
            center = (round(cx / SCALE), round(cy / SCALE))
            if deck.getpixel(center) and not furniture.getpixel(center):
                row += "W"
            elif mask.getpixel(center) and alpha.getpixel(center):
                row += "B"
            else:
                row += "D"
            # Static art is bottom-centred on the tile's south corner at base Z=0.
            # Its walking surface is at Z=1 (four screen pixels above that base).
            base = cy + 26
            first = min(y for _, y, _ in section)
            width, height = 44, base - first
            colors = [0] * (width * height)
            for x, y, color in section:
                colors[(y - first) * width + x - cx + 22] = color
            (destination / f"{graphic}.art").write_bytes(encode_static(width, height, colors))
            graphic += 1
        rows.append(row)
    if graphic > 59760:
        raise ValueError("The shipyard overlaps the graphics reserved for Diablo's carpet.")
    lines = "\n".join(f'        "{row}",' for row in rows)
    (ROOT / "shared/BucsShipyardLayout.cs").write_text(f'''// SPDX-License-Identifier: GPL-3.0-or-later
// Generated by tools/pack_bucs_dry_dock.py from the registered shipyard painting.
using System.Collections.Generic;
using System.Linq;

namespace Sanctuary;

public static class BucsShipyardLayout
{{
    public const int FirstGraphic = {FIRST_GRAPHIC}, EndGraphic = {graphic};
    private const int West = {CAMERA[0] + xmin}, North = {CAMERA[1] + ymin};
    // W = walkable deck, B = blocked structure, D = decorative fringe.
    private static readonly string[] Rows =
    [
{lines}
    ];

    public static readonly ILookup<(int, int), (int X, int Y, int Graphic, char Kind)> Blocks =
        Tiles().ToLookup(t => (t.X >> 3, t.Y >> 3));

    public static char KindAt(int x, int y)
    {{
        int row = y - North, col = x - West;
        return (uint)row < Rows.Length && (uint)col < Rows[row].Length ? Rows[row][col] : '.';
    }}

    public static bool CoversBrush(int x, int y, int z, int graphic) =>
        z == 0 && graphic is >= 0x0C9B and <= 0x0CA4 && KindAt(x, y) != '.';

    // Lower the uneven bank only at vertices surrounded by the new construction.
    public static sbyte GroundZ(int x, int y, sbyte z) =>
        z > -5 && IsBuilt(x, y) && IsBuilt(x - 1, y) && IsBuilt(x, y - 1) && IsBuilt(x - 1, y - 1)
            ? (sbyte)-5 : z;

    private static bool IsBuilt(int x, int y) => KindAt(x, y) is 'W' or 'B';

    public static IEnumerable<(int X, int Y, int Graphic, char Kind)> Tiles()
    {{
        int graphic = FirstGraphic;
        for (int y = 0; y < Rows.Length; y++)
            for (int x = 0; x < Rows[y].Length; x++)
                if (Rows[y][x] != '.')
                    yield return (West + x, North + y, graphic++, Rows[y][x]);
    }}
}}
''')
    print(f"Packed {graphic - FIRST_GRAPHIC} shipyard tiles.")


if __name__ == "__main__":
    pack()
