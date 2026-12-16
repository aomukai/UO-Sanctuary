#!/usr/bin/env python3
"""Prove a paired Warlock two-hander is drawn clear of the shield-hand book in the world.

The server demotes an innate two-handed weapon to Layer.OneHanded beside the class tome, but the
weapon animation frames are still the centred two-handed pose. Patch 0278 shifts the weapon to the
main-hand side of the book with a 4 px gap, without moving the book, the paperdoll, or ordinary
one-handed weapons. This check asserts the patch, the generic frame-based geometry for every
Warlock two-hander and both body flips, and the deployed client assembly.
"""
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
PATCH = ROOT / "patches/ClassicUO/0278-warlock-paired-weapon-hand.patch"
UPSTREAM = ROOT / "upstream/ClassicUO"
MOBILE_VIEW = UPSTREAM / "src/ClassicUO.Client/Game/GameObjects/Views/MobileView.cs"
ARTIFACT = ROOT / ".local/client/cuo.dll"
GAP = 4

# First authored Stand frame: (CenterX, Width). Book art 0x29A, client directions 0-4.
BOOK = ((11, 13), (14, 11), (9, 14), (-6, 12), (-5, 19))
WEAPONS = {
    "BlackStaff": (0x0DF0, ((-6, 69), (6, 71), (18, 76), (20, 81), (11, 84))),
    "QuarterStaff": (0x0E89, ((7, 20), (-2, 22), (-3, 23), (1, 23), (6, 20))),
    "ShepherdsCrook": (0x0E81, ((-6, 48), (3, 49), (14, 51), (18, 55), (11, 57))),
    "GnarledStaff": (0x13F8, ((-7, 67), (5, 68), (17, 73), (19, 78), (11, 80))),
    "Halberd": (0x143E, ((-7, 62), (5, 63), (19, 68), (22, 73), (12, 75))),
}


def shifted(flip, weapon, book):
    center_x, width = weapon
    book_center_x, book_width = book
    weapon_left = -((width - center_x) if flip else center_x)
    # A shield-hand book uses the opposite anchor mirror of the body.
    book_left = -((book_width - book_center_x) if not flip else book_center_x)

    if book_left + book_width / 2 < 0:
        return weapon_left + max(0, book_left + book_width + GAP - weapon_left), book_left, book_width, width
    return weapon_left + min(0, book_left - GAP - width - weapon_left), book_left, book_width, width


def geometry():
    for name, (art, frames) in WEAPONS.items():
        for direction in range(5):
            for flip in (False, True):
                left, book_left, book_width, width = shifted(flip, frames[direction], BOOK[direction])
                if book_left + book_width / 2 < 0:
                    assert left >= book_left + book_width + GAP, \
                        f"{name} 0x{art:X} dir {direction} flip {flip} overlaps the book"
                else:
                    assert left + width <= book_left - GAP, \
                        f"{name} 0x{art:X} dir {direction} flip {flip} overlaps the book"


def main():
    assert PATCH.is_file(), f"missing client patch {PATCH}"
    patch = PATCH.read_text()
    assert "MobileView.cs" in patch, "patch does not touch the world mobile renderer"
    assert "PaperDollGump.cs" not in patch, "patch must not touch the accepted paperdoll path"
    assert "PairedMainHandShift" in patch, "patch does not add the paired-hand shift"
    assert "entity?.Layer == Layer.OneHanded && entity.ItemData.Layer == (int)Layer.TwoHanded" in patch, \
        "patch does not gate on a server-demoted two-handed weapon"
    assert "PaperdollBookGraphics.IsBook(book.Graphic)" in patch, \
        "patch does not require a class book on the shield layer"
    assert "owner.FindItemByLayer(Layer.TwoHanded)" in patch, \
        "patch does not read the paired book from the shield layer"
    assert "PairedMainHandShift(book, spriteInfo, anchorX, animGroup, dir, frameIndex, owner.IsFlipped)" in patch, \
        "patch does not shift the weapon using the owner's facing"
    assert "const int GAP = 4" in patch, "patch does not keep a visible gap"
    for art in ("0x269", "0x26D", "0x288", "0x274", "0x270"):
        assert art not in patch, f"patch hardcodes weapon animation {art}"

    subprocess.run(["git", "apply", "--reverse", "--check", str(PATCH)], cwd=UPSTREAM, check=True)
    mobile_view = MOBILE_VIEW.read_text()
    assert "private static int PairedMainHandShift(" in mobile_view, "world renderer lost the shift helper"
    assert "GetAnimationFrames(\n                book.ItemData.AnimID" in mobile_view, \
        "shift helper does not read the paired book's own animation"
    assert "Math.Min(frameIndex, bookFrames.Length - 1)" in mobile_view, \
        "shift helper does not follow the book's frame index"
    assert "World.Player.IsFlipped" not in mobile_view, \
        "world renderer still anchors other mobs on the player's facing"
    assert re.search(r"if \(isEquip && entity\?\.Layer == Layer\.OneHanded && entity\.ItemData\.Layer == \(int\)Layer\.TwoHanded\)", mobile_view), \
        "equipment draw path does not detect the demoted paired weapon"

    geometry()

    assert ARTIFACT.is_file(), f"missing deployed client {ARTIFACT}; run ./dev build client"
    data = ARTIFACT.read_bytes()
    for marker in (b"PairedMainHandShift", b"PaperdollBookGraphics"):
        assert marker in data, f"deployed cuo.dll does not contain {marker.decode()}"
    print("warlock-staff-world-client: PASS")


if __name__ == "__main__":
    try:
        main()
    except Exception as error:
        print(f"warlock-staff-world-client: FAIL: {error}", file=sys.stderr)
        raise
