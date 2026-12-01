"""Export local classic MUL monster poses for art direction (five stored facings)."""
import argparse
from pathlib import Path
from struct import unpack_from

from PIL import Image, ImageDraw


def read_frames(index, data, body, action, direction):
    entry = (body * 22 + action) * 5 + direction
    start, size, _ = unpack_from("<iii", index, entry * 12)
    if start < 0 or size <= 0:
        return []
    data.seek(start)
    blob = data.read(size)
    colors = unpack_from("<256H", blob)
    palette = [tuple(((color >> shift) & 31) * 255 // 31 for shift in (10, 5, 0))
               for color in colors]
    count, = unpack_from("<I", blob, 512)
    frames = []
    for offset in unpack_from(f"<{count}I", blob, 516):
        pos = 512 + offset
        cx, cy, width, height = unpack_from("<hhhh", blob, pos)
        pos += 8
        frame = Image.new("RGBA", (width, height))
        while True:
            run, = unpack_from("<I", blob, pos)
            pos += 4
            if run == 0x7FFF7FFF:
                break
            x = (((run >> 22) + 512) % 1024 - 512) + cx
            y = (((run >> 12 & 1023) + 512) % 1024 - 512) + cy + height
            length = run & 4095
            for i, color in enumerate(blob[pos:pos + length]):
                frame.putpixel((x + i, y), (*palette[color], 255))
            pos += length
        frames.append((frame, cx, cy))
    return frames


def write_action(index, data, directory, body, action):
    directions = [read_frames(index, data, body, action, d) for d in range(5)]
    frames = [pose for direction in directions for pose in direction]
    if not frames:
        return
    left = max(cx for _, cx, _ in frames) + 3
    top = max(im.height + cy for im, _, cy in frames) + 3
    width = left + max(im.width - cx for im, cx, _ in frames) + 3
    height = top + max(-cy for _, _, cy in frames) + 3
    sheet = Image.new("RGBA", (width * max(map(len, directions)), height * 5))
    for d, poses in enumerate(directions):
        for i, (im, cx, cy) in enumerate(poses):
            sheet.paste(im, (width * i + left - cx, height * d + top - im.height - cy))
    sheet.save(directory / f"{action:02d}.png")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("bodies", nargs="+", type=int, help="Body indices in the chosen MUL")
    parser.add_argument("--stem", default="anim")
    parser.add_argument("--strips", action="store_true", help="Also export every native action and frame")
    args = parser.parse_args()
    index = (args.directory / f"{args.stem}.idx").read_bytes()
    args.output.mkdir(exist_ok=True, parents=True)
    for body in args.bodies:
        with (args.directory / f"{args.stem}.mul").open("rb") as data:
            if args.strips:
                directory = args.output / f"{args.stem}-{body}"
                directory.mkdir(exist_ok=True)
                for action in range(22):
                    write_action(index, data, directory, body, action)
            rows = []
            for group, phase, label in ((1, 0, "stand"), (0, .15, "stride"), (0, .65, "opposite stride"),
                                        (4, .55, "attack"), (10, .5, "hurt"), (2, 1, "corpse")):
                poses = []
                for facing in range(5):
                    frames = read_frames(index, data, body, group, facing)
                    if frames:
                        poses.append((facing, *frames[round(phase * (len(frames) - 1))]))
                rows.append((label, poses))
        all_poses = [pose for _, poses in rows for pose in poses]
        if not all_poses:
            raise ValueError(f"No native monster poses in {args.stem} for index {body}")
        pivot = max(72, max(cx + 3 for _, _, cx, _ in all_poses))
        baseline = max(106, max(im.height + cy + 3 for _, im, _, cy in all_poses))
        width = pivot + max(72, max(im.width - cx + 3 for _, im, cx, _ in all_poses))
        label_y = baseline + max(18, max(3 - cy for _, _, _, cy in all_poses))
        height = label_y + 18
        sheet = Image.new("RGB", (5 * width, len(rows) * height), (64, 65, 62))
        draw = ImageDraw.Draw(sheet)
        for row, (label, poses) in enumerate(rows):
            for facing, im, cx, cy in poses:
                sheet.paste(im, (facing * width + pivot - cx, row * height + baseline - cy - im.height), im)
            draw.text((4, row * height + label_y), label, fill="white")
        sheet.save(args.output / f"{args.stem}-{body}.png")


if __name__ == "__main__":
    main()
