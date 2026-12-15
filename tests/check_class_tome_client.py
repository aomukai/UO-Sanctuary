#!/usr/bin/env python3
"""Prove the client tiledata layer patch for the Scribes class tomes is installed.

The server equips Infernal Ledger, Elemental Tome and Necrotic Grimoire on Layer.TwoHanded (the
shield slot), but their stock tiledata layer is 1 (OneHanded). ClassicUO patch 0274 forces layer 2
at load so the client draws them on the shield layer and wand+tome coexistence works. This check
asserts the patch is applied to the pinned upstream tree and that the deployed client carries the
ClassTomeGraphics override.
"""
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
PATCH = ROOT / "patches/ClassicUO/0274-class-tome-shield-layer.patch"
SHARED = ROOT / "shared/ClassTomeGraphics.cs"
UPSTREAM = ROOT / "upstream/ClassicUO"
TILE_DATA = UPSTREAM / "src/ClassicUO.Assets/TileDataLoader.cs"
ASSETS_PROJECT = UPSTREAM / "src/ClassicUO.Assets/ClassicUO.Assets.csproj"
ARTIFACT = ROOT / ".local/client/ClassicUO.Assets.dll"
ARTS = ("0x2253", "0x2D50", "0xEFA")


def main():
    assert PATCH.is_file(), f"missing client patch {PATCH}"
    patch = PATCH.read_text()
    assert "ClassicUO.Assets.csproj" in patch and "TileDataLoader.cs" in patch, "patch does not touch the tiledata loader"
    assert "ClassTomeGraphics" in patch, "patch does not call the class-tome override"

    shared = SHARED.read_text()
    for art in ARTS:
        assert art in shared, f"class-tome art {art} missing from {SHARED}"
    assert "ShieldLayer = 2" in shared, "class-tome override does not force layer 2"

    tomes = (ROOT / "src/Sanctuary.Content/ClassTomes.cs").read_text()
    for art in ARTS:
        assert art in tomes, f"class-tome art {art} missing from ClassTomes.cs"

    subprocess.run(["git", "apply", "--reverse", "--check", str(PATCH)], cwd=UPSTREAM, check=True)
    loader = TILE_DATA.read_text()
    assert "ClassTomeGraphics.Arts" in loader and "_staticData[art].Layer = ClassTomeGraphics.ShieldLayer" in loader, \
        "tiledata loader does not force the class-tome layer"
    assert "../../../../shared/ClassTomeGraphics.cs" in ASSETS_PROJECT.read_text(), \
        "Assets project does not compile the class-tome override"

    assert ARTIFACT.is_file(), f"missing built client asset {ARTIFACT}; run ./dev build client"
    assert b"ClassTomeGraphics" in ARTIFACT.read_bytes(), "built ClassicUO.Assets.dll does not contain ClassTomeGraphics"
    print("class-tome-client: PASS")


if __name__ == "__main__":
    try:
        main()
    except Exception as error:
        print(f"class-tome-client: FAIL: {error}", file=sys.stderr)
        raise
