// SPDX-License-Identifier: GPL-3.0-or-later
using System.Collections.Generic;
using ModernUO.Serialization;
using Server;
using Server.Items;

namespace Sanctuary;

// Shared appearance and class defaults for the Tokuno and gargoyle companions.
public abstract class UnplacedCompanion : ConversationNpc, IClassCompanion
{
    protected UnplacedCompanion(string name, string title, NpcPortrait portrait)
    {
        StylistCatalogue.TryCompanion((ushort)portrait, out var look);
        Name = name;
        Title = title;
        Female = look.Female;
        Race = look.Race == 3 ? Race.Gargoyle : Race.Human;
        Body = Race == Race.Gargoyle ? 0x29A : Female ? 0x191 : 0x190;
        Hue = Race == Race.Gargoyle ? 0x06E4 : 0x0417;
        HairItemID = look.Hair;
        HairHue = look.HairHue;
        ControlSlots = 0;
    }

    protected UnplacedCompanion(Serial serial) : base(serial) { }
    public override bool CanRegenMana => false;
    public override int ManaMax => 0;
    internal abstract DiabloClass Class { get; }
    DiabloClass IClassCompanion.CombatClass => Class;
    CompanionEquipmentStyle IClassCompanion.EquipmentStyle =>
        this is RedMoon ? CompanionEquipmentStyle.NinjaWeapons : this is Fujimoto ? CompanionEquipmentStyle.TwoHandedSwords : Race == Race.Gargoyle ? CompanionEquipmentStyle.Staff : CompanionEquipmentStyle.Sword;
}

[SerializationGenerator(3)]
public partial class Fujimoto : StoryCombatCompanion
{
    [SerializableField(0)] private int _levelsTogether;
    [SerializableField(1)] private System.DateTime _levelCapSinceUtc;
    [SerializableField(2)] private bool _identifiedBodyguard;
    [Constructible]
    public Fujimoto() : base("Fujimoto", "the ronin", NpcPortrait.Fujimoto)
    {
        AddItem(new PlateDo { Hue = 0x530, Movable = false });
        AddItem(new PlateHaidate { Movable = false });
        AddItem(new NoDachi { Movable = false });
    }
    internal override DiabloClass Class => DiabloClass.Barbarian;
    internal override ushort Portrait => (ushort)NpcPortrait.Fujimoto;

}

[SerializationGenerator(2)]
public partial class RedMoon : StoryCombatCompanion
{
    [SerializableField(0)] private bool _revealedToOwner;
    [SerializableField(1)] private int _levelsTogether;
    [SerializableField(2)] private System.DateTime _levelCapSinceUtc;
    [Constructible]
    public RedMoon() : base("Red Moon", "the ninja", NpcPortrait.RedMoon)
    {
        AddItem(new LeatherNinjaJacket { Hue = 0x455, Movable = false });
        AddItem(new LongPants(0x455) { Movable = false });
        AddItem(new Boots(0x455) { Movable = false });
        foreach (var hand in new[] { Layer.OneHanded, Layer.TwoHanded })
        {
            var claw = new Kama { Layer = hand, Movable = false };
            ClassGear.Profiles.Convert(claw);
            AddItem(claw);
        }
    }
    internal override DiabloClass Class => DiabloClass.Assassin;
    internal override ushort Portrait => (ushort)NpcPortrait.RedMoon;

}

[SerializationGenerator(1)]
public partial class Zevior : StoryCombatCompanion
{
    [SerializableField(0)] private bool _woundedWing;

    [Constructible]
    public Zevior() : base("Zevior", "the mystic", NpcPortrait.Zevior)
    {
        RangeFight = 6;
        AddItem(new GargishClothChestType1 { Hue = 0x530, Movable = false });
    }
    internal override DiabloClass Class => DiabloClass.Druid;
    internal override ushort Portrait => (ushort)NpcPortrait.Zevior;
}
