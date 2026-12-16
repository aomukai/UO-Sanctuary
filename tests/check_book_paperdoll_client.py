#!/usr/bin/env python3
"""Prove the client mirrors shield-hand book paperdoll art into the off hand.

The server carries class books on Layer.TwoHanded, but the stock paperdoll equipment gumps
for book arts are authored for the right hand. ClassicUO patch 0276 flips those gumps for
Layer.TwoHanded books only, leaving one-handed books and every other layer untouched. This
check asserts the patch, its shared art list, the patched render path and the deployed
client assembly agree.
"""
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
PATCH = ROOT / "patches/ClassicUO/0276-book-paperdoll-offhand.patch"
SHARED = ROOT / "shared/PaperdollBookGraphics.cs"
UPSTREAM = ROOT / "upstream/ClassicUO"
GUMP_PIC = UPSTREAM / "src/ClassicUO.Client/Game/UI/Controls/GumpPic.cs"
PAPERDOLL = UPSTREAM / "src/ClassicUO.Client/Game/UI/Controls/PaperDollInteractable.cs"
CLIENT_PROJECT = UPSTREAM / "src/ClassicUO.Client/ClassicUO.Client.csproj"
ARTIFACT = ROOT / ".local/client/cuo.dll"
ARTS = ("0x0E3B", "0x0EFA", "0x2252", "0x2253", "0x2254", "0x225A", "0x225B",
        "0x238C", "0x23A0", "0x2D50", "0x2D9D")


def main():
    assert PATCH.is_file(), f"missing client patch {PATCH}"
    patch = PATCH.read_text()
    for name in ("GumpPic.cs", "PaperDollInteractable.cs", "MobileView.cs", "ClassicUO.Client.csproj"):
        assert name in patch, f"patch does not touch {name}"
    assert "SpriteEffects.FlipHorizontally" in patch, "patch does not mirror the equipment gump"
    assert "PaperdollOffHandShiftX" in patch, "patch does not re-centre the mirrored gump on the figure"
    assert "IsOffHandBook" in patch and "Layer.TwoHanded" in patch, "patch does not gate the mirror on the shield layer"
    assert "PaperdollBookGraphics.IsBook(item.Graphic)" in patch and "!IsFlipped" in patch, \
        "patch does not place shield-hand books on the animated mobile's off hand"
    assert re.search(r"bool mirror,\s*\+\s*bool flip,", patch), \
        "patch does not decouple the sprite flip from the hand-side anchor"
    assert "flip ? SpriteEffects.FlipHorizontally" in patch, \
        "patch does not apply the decoupled flip to the equipment sprite"

    shared = SHARED.read_text()
    assert "PaperdollBookGraphics" in shared and "IsBook" in shared, "shared art helper is incomplete"
    assert "PaperdollBodyCenterX = 90" in shared, "shared helper does not anchor the mirror on the figure"
    assert "PaperdollOffHandShiftX" in shared, "shared helper does not expose the off-hand shift"
    for art in ARTS:
        assert art in shared, f"book art {art} missing from {SHARED}"

    subprocess.run(["git", "apply", "--reverse", "--check", str(PATCH)], cwd=UPSTREAM, check=True)
    gump_pic = GUMP_PIC.read_text()
    assert "FlipHorizontally" in gump_pic and "Width - sourceX - 1" in gump_pic, \
        "GumpPic does not mirror both rendering and hit testing"
    assert "PaperdollOffHandShiftX(Width)" in gump_pic, \
        "GumpPic does not move the mirrored frame onto the figure"
    mobile_view = (UPSTREAM / "src/ClassicUO.Client/Game/GameObjects/Views/MobileView.cs").read_text()
    assert "layer == Layer.TwoHanded && PaperdollBookGraphics.IsBook(item.Graphic)" in mobile_view, \
        "world mobile does not gate the mirror on shield-hand books"
    assert re.search(
        r"PaperdollBookGraphics\.IsBook\(item\.Graphic\)\s*\? !IsFlipped\s*: IsFlipped,\s*IsFlipped,",
        mobile_view,
    ), "world mobile does not keep the book's art flip aligned with the body while inverting its hand anchor"
    assert re.search(r"bool mirror,\s*bool flip,", mobile_view), \
        "world draw path does not separate anchor mirroring from sprite flipping"
    assert "flip ? SpriteEffects.FlipHorizontally" in mobile_view, \
        "world draw path does not use the decoupled sprite flip"
    assert "mirror ? SpriteEffects.FlipHorizontally" not in mobile_view, \
        "world draw path still couples sprite flipping to the anchor mirror"
    paperdoll = PAPERDOLL.read_text()
    assert paperdoll.count("FlipHorizontally = IsOffHandBook(") == 2, \
        "equipped and held-preview books must both mirror"
    assert "layer == Layer.TwoHanded && PaperdollBookGraphics.IsBook(graphic)" in paperdoll, \
        "mirror gate does not require the shield layer"
    assert "../../../../shared/PaperdollBookGraphics.cs" in CLIENT_PROJECT.read_text(), \
        "client project does not compile the shared book art helper"

    assert ARTIFACT.is_file(), f"missing deployed client {ARTIFACT}; run ./dev build client"
    data = ARTIFACT.read_bytes()
    for marker in (b"PaperdollBookGraphics", b"PaperdollOffHandShiftX", b"FlipHorizontally", b"IsOffHandBook"):
        assert marker in data, f"deployed cuo.dll does not contain {marker.decode()}"
    print("book-paperdoll-client: PASS")


if __name__ == "__main__":
    try:
        main()
    except Exception as error:
        print(f"book-paperdoll-client: FAIL: {error}", file=sys.stderr)
        raise
