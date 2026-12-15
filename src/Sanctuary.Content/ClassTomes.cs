// SPDX-License-Identifier: GPL-3.0-or-later
using ModernUO.Serialization;
using Server;
using Server.Items;

namespace Sanctuary;

// White Scribes-crafted off-hand books, the shield-slot counterpart to the class wands. They
// equip on Layer.TwoHanded like every other shield here; the class-skill grant is inherent
// (see ClassItemGrants) and adds to Imbuing instead of replacing it.
//
// Every tome must use a *wearable* book art. The client decides equipability from tiledata.mul,
// not from the server: ClassicUO ItemHold.EquipLayer => ItemData.Layer and GameActions.Equip
// requires ItemData.IsWearable. Decorative book arts (0xFF1/0xFF2) are layer 0 and not wearable,
// so the client could never equip a tome using them. The arts below are layer-1 wearable book
// artwork, one per class and distinct from WarlockGrimoire's 0xEFA.
//
// Known client/server mismatch, accepted for now: the server equips these on the shield layer
// while the client reads their tiledata layer as 1 (OneHanded), so the client draws a tome as a
// hand item and refuses a paperdoll drop while a wand occupies the hand. A future iteration
// should patch the client tiledata layer for the class tome arts to 2 so the client matches the
// server.
[SerializationGenerator(0, false)]
public partial class InfernalLedger : BaseShield
{
    [Constructible]
    public InfernalLedger() : base(0x2253) { Layer = Layer.TwoHanded; }
}

[SerializationGenerator(0, false)]
public partial class ElementalTome : BaseShield
{
    [Constructible]
    public ElementalTome() : base(0x2D50) { Layer = Layer.TwoHanded; }
}

[SerializationGenerator(0, false)]
public partial class NecroticGrimoire : BaseShield
{
    [Constructible]
    public NecroticGrimoire() : base(0xEFA) { Layer = Layer.TwoHanded; }
}