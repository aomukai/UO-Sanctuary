// SPDX-License-Identifier: GPL-3.0-or-later
using System;

namespace Sanctuary;

// Wearable book and spellbook item arts. The shared paperdoll equipment gumps for these
// items are authored for the right hand; when the server carries one in the shield hand
// (Layer.TwoHanded) the client mirrors that gump at draw time so it appears in the left
// hand. Books still equipped in the ordinary one-handed slot keep the stock rendering.
internal static class PaperdollBookGraphics
{
    internal static ReadOnlySpan<ushort> Arts =>
    [
        0x0E3B, // spellbook
        0x0EFA, // spellbook (Necrotic Grimoire, Warlock Grimoire)
        0x2252, // paladin spellbook
        0x2253, // necromancer book (Infernal Ledger)
        0x2254, // book of arms
        0x225A, // Bard Spell Book
        0x225B, // Bard Spell Book
        0x238C, // book of bushido
        0x23A0, // book of ninjitsu
        0x2D50, // spell weaving book (Elemental Tome)
        0x2D9D, // MysticSpellBook East
    ];

    // The paperdoll body art is authored in a 260x237 frame, but the figure itself sits
    // around x=90 (body gumps 0x0C/0x0D/0x0299/0x029A span roughly x=33..146), not at the
    // frame centre x=130. Mirroring a right-hand book around x=90 puts it in the shield
    // hand; mirroring around the frame centre leaves it floating right of the body.
    internal const int PaperdollBodyCenterX = 90;

    internal static int PaperdollOffHandShiftX(int gumpWidth) => 2 * PaperdollBodyCenterX - gumpWidth;

    internal static bool IsBook(ushort graphic)
    {
        foreach (ushort art in Arts)
        {
            if (art == graphic)
            {
                return true;
            }
        }

        return false;
    }

    // Both a shield-hand book and a two-handed weapon use Layer.TwoHanded, so the stock
    // paperdoll drop refuses the second item before the server can validate the pair. This
    // predicate lets exactly one book and one weapon through, in either order; the server
    // remains the authority on class and pair eligibility.
    internal static bool PairsOffHandBook(ushort heldGraphic, bool heldWeapon, ushort occupiedGraphic, bool occupiedWeapon) =>
        IsBook(heldGraphic) && occupiedWeapon || heldWeapon && IsBook(occupiedGraphic);
}
