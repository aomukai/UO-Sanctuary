// SPDX-License-Identifier: GPL-3.0-or-later
using System;

namespace Sanctuary;

// The Scribes class tomes are shields on the server (Layer.TwoHanded). Their wearable book arts
// have tiledata layer 1 (OneHanded), so ClassicUO drew them in the hand and refused a paperdoll
// drop while a wand occupied the hand. Patch 0274 applies this override at tiledata load, forcing
// layer 2 so equip requests, the paperdoll and wand+tome coexistence match the server shield slot.
internal static class ClassTomeGraphics
{
    internal const byte ShieldLayer = 2;

    // Infernal Ledger 0x2253, Elemental Tome 0x2D50, Necrotic Grimoire 0xEFA.
    internal static ReadOnlySpan<ushort> Arts => [0x2253, 0x2D50, 0x0EFA];
}
