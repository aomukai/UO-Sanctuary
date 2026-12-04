"""Pack the painted monster roles at the scale of the original classic bodies."""
import json
from pathlib import Path
from statistics import median
from struct import pack

from PIL import Image

from build_succubus_animations import ACTIONS
from build_summon_animations import FORWARD, encode, silhouette, torso_center, transform, transition, walking

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "art/monster-roles"
CATALOG = ROOT / "data/Sanctuary/Balance/monster-appearances.json"
CELL, X, Y = 208, 104, 145
# Height of the original standing body after discarding the outer 5% of its
# opaque pixels at each end. This keeps a staff or raised blade from shrinking its owner.
NATIVE = {"orc": (49, 2), "lizardman": (58, 2), "ratman": (50, 3),
          "ogre": (88, 12), "troll": (78, 6), "oni": (67, 8), "yomotsu": (62, 2)}


def cuts(mask, count, horizontal=False):
    axis = mask.height if horizontal else mask.width
    projection = mask.resize((1, axis) if horizontal else (axis, 1), Image.Resampling.BOX)
    weights = list(projection.getdata())
    edges = [0]
    for i in range(1, count):
        mid = round(axis * i / count)
        margin = round(axis / count * .38)
        # Find a real transparent gutter before considering the nominal cell boundary.
        edges.append(min(range(mid - margin, mid + margin + 1),
                         key=lambda x: (sum(weights[x-1:x+2]), abs(mid - x))))
    return [*edges, axis]


def keyframes(name):
    with Image.open(ART / f"{name}.png") as sheet:
        mask = silhouette(sheet)
        rows = cuts(mask, 6, horizontal=True)
        poses = []
        for top, bottom in zip(rows, rows[1:]):
            band = mask.crop((0, top, sheet.width, bottom))
            columns = cuts(band, 5)
            row = []
            for left, right in zip(columns, columns[1:]):
                tile = sheet.crop((left, top, right, bottom))
                bounds = silhouette(tile).getbbox()
                if not bounds:
                    raise ValueError(f"{name} has an empty pose at {len(poses)}, {len(row)}")
                row.append(tile.crop(bounds))
            poses.append(row)
        return poses


def core_height(sprite):
    mask = silhouette(sprite)
    weights = list(mask.resize((1, mask.height), Image.Resampling.BOX).getdata())
    target = sum(weights) * .05
    def tail(rows):
        total = 0
        for i, weight in enumerate(rows):
            total += weight
            if total >= target:
                return i
    return sprite.height - tail(weights) - tail(reversed(weights))


def anchored(tile, scale, foot, fallen):
    sprite = tile.resize((round(tile.width * scale), round(tile.height * scale)), Image.Resampling.LANCZOS)
    pivot = sprite.width / 2 if fallen else torso_center(sprite)
    left, top = X - round(pivot), Y + foot - sprite.height
    if not (0 <= left <= CELL - sprite.width and 0 <= top <= CELL - sprite.height):
        raise ValueError(f"Pose clips its anchor: {sprite.size} at {(left, top)}")
    frame = Image.new("RGBA", (CELL, CELL))
    frame.paste(sprite, (left, top))
    return frame


def animations(name):
    poses = keyframes(name)
    height, foot = NATIVE[name.split("-")[0]]
    scale = height / median(core_height(tile) for tile in poses[0])
    for facing in range(5):
        idle, left, right, strike, hurt, fallen = [
            anchored(row[facing], scale, foot, i == 5) for i, row in enumerate(poses)]
        dx, dy = FORWARD[facing]
        windup = transform(idle, -dx, -dy, .97, dx * .01, ground_y=Y)
        crouch = transform(hurt, dy=2, height=.79, ground_y=Y)
        attack = [windup, transition(windup, strike, .38), strike, transition(strike, idle, .63)]
        yield {
            "walk": walking(idle, left, right, facing, Y),
            "idle": [idle], "attack": attack,
            "hit": [idle, hurt, transition(hurt, idle, .4), idle],
            "death": [hurt, crouch, transition(crouch, fallen, .65), fallen],
        }


def main():
    data, index = bytearray(), bytearray()
    catalogue = json.loads(CATALOG.read_text())
    roles = sorted((entry for entry in catalogue if entry["body"] >= 2019), key=lambda row: row["body"])
    assert [row["body"] for row in roles] == list(range(2019, 2036))
    # The two standalone Tokuno bodies follow the contiguous role slots in ClassicUO.
    for name in [*(row["id"] for row in roles), "oni-tetsubo", "yomotsu-miner"]:
        blocks = {}
        for facing, moves in enumerate(animations(name)):
            for action, frames in moves.items():
                block = encode(frames, X, Y)
                blocks[action, facing] = pack("<III", len(data), len(block), 0)
                data.extend(block)
        for action in ACTIONS:
            for facing in range(5):
                index.extend(blocks[action, facing])
    (ART / "monster-roles.mul").write_bytes(data)
    (ART / "monster-roles.idx").write_bytes(index)


if __name__ == "__main__":
    main()
