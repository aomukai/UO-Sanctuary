#!/usr/bin/env python3
"""Prove a paired Warlock weapon is drawn in front of the shield-hand book in the world.

The server demotes an innate two-handed weapon to Layer.OneHanded beside the class tome. An
x-offset cannot be frame-stable because DrawInternal splits each frame into strips at depths that
change per frame, so patch 0278 instead draws the book before the body and lets the weapon paint
last. Animation directions 0 and 2 are the toward-camera diagonals where the shield-hand book
spills past the weapon arm, so the paired book is omitted in both. This check pins both rules, with no per-frame or flip arithmetic, and checks the deployed client assembly.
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


def added_lines(patch):
    return "\n".join(line[1:] for line in patch.splitlines()
                     if line.startswith("+") and not line.startswith("+++"))


def main():
    assert PATCH.is_file(), f"missing client patch {PATCH}"
    patch = PATCH.read_text()
    targets = {line.split(" b/", 1)[1] for line in patch.splitlines() if line.startswith("+++ b/")}
    assert targets == {"src/ClassicUO.Client/Game/GameObjects/Views/MobileView.cs"}, \
        f"patch must touch only the world mobile renderer, got {sorted(targets)}"

    added = added_lines(patch)
    assert "FindPairedOffHandBook" in added, "patch does not add the paired-book lookup"
    assert "PaperdollBookGraphics.IsBook(book.Graphic)" in added, \
        "patch does not require a class book on the shield layer"
    assert "FindItemByLayer(Layer.OneHanded)" in added, \
        "patch does not require a weapon on the main-hand layer"
    assert "weapon.ItemData.IsWeapon" in added and "weapon.ItemData.AnimID != 0" in added, \
        "patch does not require an animated weapon, so a wand or demoted staff is missed"
    assert "pairedBook != null && !IsCovered(this, Layer.TwoHanded)" in added, \
        "patch does not draw the paired book behind the body"
    assert "layer == Layer.TwoHanded && pairedBook != null" in added, \
        "patch does not skip the later shield-hand book draw"
    assert "if (dir != 2)" not in added, \
        "patch still hides the paired book in only one toward-camera diagonal"
    assert "if (dir != 0 && dir != 2)" in added, \
        "patch does not hide the paired book in both toward-camera diagonals"
    assert re.search(r"\+\s+!IsFlipped,\n\+\s+IsFlipped,", patch), \
        "paired book does not use the opposite anchor mirror with unflipped art"
    for banned in ("PairedMainHandShift", "const int GAP", "frameIndex", "GetAnimationFrames",
                   "Math.Min", "Math.Max", "World.Player.IsFlipped"):
        assert banned not in added, f"patch still contains frame/facing arithmetic: {banned}"

    subprocess.run(["git", "apply", "--reverse", "--check", str(PATCH)], cwd=UPSTREAM, check=True)
    mobile_view = MOBILE_VIEW.read_text()
    assert "PairedMainHandShift" not in mobile_view, "world renderer still contains the old shift"
    assert "const int GAP" not in mobile_view, "world renderer still contains the old gap arithmetic"
    assert "private Item FindPairedOffHandBook()" in mobile_view, \
        "world renderer lost the paired-book lookup"
    assert "if (dir != 0 && dir != 2)" in mobile_view, \
        "world renderer does not hide the paired book in both toward-camera diagonals"

    book_pos = mobile_view.index("Item pairedBook")
    book_call_pos = mobile_view.index("DrawInternal(", book_pos)
    body_pos = mobile_view.index("DrawInternal(", book_call_pos + 1)
    body_call = mobile_view[body_pos:body_pos + 220]
    assert "null," in body_call, "paired book is not drawn before the body"
    assert body_pos < mobile_view.index("layer == Layer.TwoHanded && pairedBook != null", body_pos), \
        "shield-hand book is not skipped in the equipment pass after the paired draw"

    book_call = re.search(
        r"DrawInternal\(\s*batcher,\s*this,\s*pairedBook,.*?!IsFlipped,\s*IsFlipped,", mobile_view, re.S)
    assert book_call is not None, "paired book draw does not keep its unflipped art mirror"

    assert ARTIFACT.is_file(), f"missing deployed client {ARTIFACT}; run ./dev build client"
    data = ARTIFACT.read_bytes()
    for marker in (b"FindPairedOffHandBook", b"PaperdollBookGraphics"):
        assert marker in data, f"deployed cuo.dll does not contain {marker.decode()}"
    assert b"PairedMainHandShift" not in data, "deployed cuo.dll still contains the old shift"
    print("warlock-staff-world-client: PASS")


if __name__ == "__main__":
    try:
        main()
    except Exception as error:
        print(f"warlock-staff-world-client: FAIL: {error}", file=sys.stderr)
        raise