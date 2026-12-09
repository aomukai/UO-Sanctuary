// SPDX-License-Identifier: GPL-3.0-or-later
using ModernUO.Serialization;
using Server;
using Server.Items;

namespace Sanctuary;

// White Scribes-crafted off-hand books, the shield-slot counterpart to the class wands. They
// reuse existing book artwork and equip on the shield layer like every other shield here; the
// class-skill grant is inherent (see ClassItemGrants) and adds to Imbuing instead of replacing it.
[SerializationGenerator(0, false)]
public partial class InfernalLedger : BaseShield
{
    [Constructible]
    public InfernalLedger() : base(0xFF1) { Layer = Layer.TwoHanded; }
}

[SerializationGenerator(0, false)]
public partial class ElementalTome : BaseShield
{
    [Constructible]
    public ElementalTome() : base(0xFF2) { Layer = Layer.TwoHanded; }
}

[SerializationGenerator(0, false)]
public partial class NecroticGrimoire : BaseShield
{
    [Constructible]
    public NecroticGrimoire() : base(0xEFA) { Layer = Layer.TwoHanded; }
}