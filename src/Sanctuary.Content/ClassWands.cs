// SPDX-License-Identifier: GPL-3.0-or-later
using ModernUO.Serialization;
using Server;
using Server.Items;

namespace Sanctuary;

// White Carpentry-crafted caster weapons, one per caster class. The class-skill grant is
// inherent to the base item (see ClassItemGrants) and always active; these wands carry no
// spell charges, so the native wand use/charge surface yields to the ordinary gear property list.
[SerializationGenerator(0, false)]
public partial class InfernalWand : BaseWand
{
    [Constructible]
    public InfernalWand() : base(WandEffect.Fireball, 0, 0) { }

    public override void OnDoubleClick(Mobile from) { }

    public override void GetProperties(IPropertyList list)
    {
        if (ClassGearHooks.Properties?.Invoke(this, list) == true) { return; }
        base.GetProperties(list);
    }
}

[SerializationGenerator(0, false)]
public partial class ElementalWand : BaseWand
{
    [Constructible]
    public ElementalWand() : base(WandEffect.Lightning, 0, 0) { }

    public override void OnDoubleClick(Mobile from) { }

    public override void GetProperties(IPropertyList list)
    {
        if (ClassGearHooks.Properties?.Invoke(this, list) == true) { return; }
        base.GetProperties(list);
    }
}

[SerializationGenerator(0, false)]
public partial class NecroticWand : BaseWand
{
    [Constructible]
    public NecroticWand() : base(WandEffect.Harming, 0, 0) { }

    public override void OnDoubleClick(Mobile from) { }

    public override void GetProperties(IPropertyList list)
    {
        if (ClassGearHooks.Properties?.Invoke(this, list) == true) { return; }
        base.GetProperties(list);
    }
}