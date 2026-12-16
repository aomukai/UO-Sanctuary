#!/usr/bin/env python3
"""Prove a Warlock staff and shield-hand book can request an equip pairing.

Both a two-handed weapon and a class book occupy Layer.TwoHanded, so stock ClassicUO refuses
the paperdoll drop before sending the request. Patch 0277 lets exactly one book and one weapon
through in either order and leaves the server as the pairing authority. This check asserts the
patch, the shared predicate truth table, the patched gate, and the deployed client assembly.
"""
import os
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
PATCH = ROOT / "patches/ClassicUO/0277-warlock-offhand-book-equip.patch"
SHARED = ROOT / "shared/PaperdollBookGraphics.cs"
UPSTREAM = ROOT / "upstream/ClassicUO"
PAPERDOLL = UPSTREAM / "src/ClassicUO.Client/Game/UI/Gumps/PaperdollGump.cs"
ARTIFACT = ROOT / ".local/client/cuo.dll"
DOTNET = ROOT / ".tools/dotnet/dotnet"
ARTS = ("0x0E3B", "0x0EFA", "0x2252", "0x2253", "0x2254", "0x225A", "0x225B",
        "0x238C", "0x23A0", "0x2D50", "0x2D9D")


def truth_table():
    with tempfile.TemporaryDirectory(prefix="sanctuary-staff-book-", dir="/dev/shm") as temp:
        folder = Path(temp)
        (folder / "staff-book.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework></PropertyGroup>
  <ItemGroup><Compile Include="{SHARED}" Link="PaperdollBookGraphics.cs" /></ItemGroup>
</Project>""")
        (folder / "Program.cs").write_text("""using System;
using Sanctuary;

static void Require(bool value, string label)
{
    if (!value) { throw new Exception(label); }
}

ushort[] books = [0x0E3B, 0x0EFA, 0x2252, 0x2253, 0x2254, 0x225A, 0x225B, 0x238C, 0x23A0, 0x2D50, 0x2D9D];
ushort[] weapons = [0x13F8, 0x143E, 0x13B9]; // GnarledStaff, Halberd, Longsword.
const ushort Buckler = 0x1B72;

foreach (ushort book in books)
{
    Require(PaperdollBookGraphics.IsBook(book), $"book art {book:X} not recognised");
    foreach (ushort weapon in weapons)
    {
        Require(PaperdollBookGraphics.PairsOffHandBook(book, false, weapon, true), $"held book + occupied weapon {weapon:X} refused");
        Require(PaperdollBookGraphics.PairsOffHandBook(weapon, true, book, false), $"held weapon {weapon:X} + occupied book refused");
        Require(!PaperdollBookGraphics.PairsOffHandBook(weapon, true, weapon, true), "weapon + weapon allowed");
    }
    Require(!PaperdollBookGraphics.PairsOffHandBook(book, false, book, false), "book + book allowed");
    Require(!PaperdollBookGraphics.PairsOffHandBook(Buckler, false, book, false), "shield + book allowed");
    Require(!PaperdollBookGraphics.PairsOffHandBook(book, false, Buckler, false), "book + shield allowed");
}
Require(!PaperdollBookGraphics.PairsOffHandBook(Buckler, false, weapons[0], true), "shield + weapon allowed");
Console.WriteLine("truth-table: PASS");
""")
        env = {**os.environ, "DOTNET_ROOT": str(DOTNET.parent), "TMPDIR": "/dev/shm"}
        result = subprocess.run(
            [str(DOTNET), "run", "--project", str(folder / "staff-book.csproj"),
             "-c", "Release", "--nologo", "-p:UseSharedCompilation=false"],
            env=env, capture_output=True, text=True,
        )
        if result.returncode != 0:
            raise AssertionError(result.stdout + result.stderr)
        assert "truth-table: PASS" in result.stdout, result.stdout


def main():
    assert PATCH.is_file(), f"missing client patch {PATCH}"
    patch = PATCH.read_text()
    assert "PaperdollGump.cs" in patch, "patch does not touch the paperdoll gate"
    assert "AllowsOffHandBookDrop" in patch, "patch does not add the book/weapon gate"
    assert "equipment == null || AllowsOffHandBookDrop(equipment)" in patch, \
        "patch does not allow the request through only for the book/weapon pair"
    assert "Layer.TwoHanded" in patch, "patch does not require the shield layer"

    shared = SHARED.read_text()
    assert "PairsOffHandBook" in shared, "shared helper does not expose the pairing predicate"
    for art in ARTS:
        assert art in shared, f"book art {art} missing from {SHARED}"

    subprocess.run(["git", "apply", "--reverse", "--check", str(PATCH)], cwd=UPSTREAM, check=True)
    paperdoll = PAPERDOLL.read_text()
    assert "equipment == null || AllowsOffHandBookDrop(equipment)" in paperdoll, \
        "paperdoll gate does not forward the book/weapon pair"
    assert "held.EquipLayer != Layer.TwoHanded || occupied.Layer != Layer.TwoHanded" in paperdoll, \
        "paperdoll gate does not require both items on the shield layer"
    assert "PaperdollBookGraphics.PairsOffHandBook(" in paperdoll, \
        "paperdoll gate does not use the shared predicate"
    assert "held.ItemData.IsWeapon" in paperdoll and "occupied.ItemData.IsWeapon" in paperdoll, \
        "paperdoll gate does not distinguish a weapon from a shield"

    truth_table()

    assert ARTIFACT.is_file(), f"missing deployed client {ARTIFACT}; run ./dev build client"
    data = ARTIFACT.read_bytes()
    for marker in (b"PaperdollBookGraphics", b"PairsOffHandBook", b"AllowsOffHandBookDrop"):
        assert marker in data, f"deployed cuo.dll does not contain {marker.decode()}"
    print("warlock-staff-equip: PASS")


if __name__ == "__main__":
    try:
        main()
    except Exception as error:
        print(f"warlock-staff-equip: FAIL: {error}", file=sys.stderr)
        raise
