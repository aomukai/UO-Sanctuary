// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ModernUO.Serialization;
using Server;
using Server.Mobiles;

namespace Sanctuary;

public sealed record RainbowFacetRoll(int Variant, int SkillDamage, int ResistancePierce)
{
    internal const int RequiredLevel = 49;
    private const int FirstVariant = 392;
    private const int VariantCount = 8;
    internal static bool IsVariant(int id) => id is >= FirstVariant and < FirstVariant+VariantCount;
    internal static RainbowFacetRoll Create(Random random)
        => new(FirstVariant+random.Next(VariantCount),random.Next(3,6),random.Next(3,6));

    internal void Validate()
    {
        if (!IsVariant(Variant)
            || SkillDamage is < 3 or > 5 || ResistancePierce is < 3 or > 5)
            throw new InvalidDataException("Invalid saved Rainbow Facet.");
    }

    internal string Element => ((Variant-FirstVariant)%4) switch
    {
        0 => "Lightning", 1 => "Cold", 2 => "Fire", _ => "Poison"
    };
    public string DisplayName => $"Rainbow Facet ({Element})";

    internal IEnumerable<(NamedProperty Property, NamedPropertyRoll Roll)> Properties()
    {
        foreach(var property in NamedGear.Catalog.Item($"unique/{Variant}").Properties.Where(p=>p.SourceEnabled))
        {
            int min=property.SourceMin.Value, max=property.SourceMax.Value;
            if(property.Code.StartsWith("extra-",StringComparison.Ordinal)) { min=max=SkillDamage; }
            if(property.Code.StartsWith("pierce-",StringComparison.Ordinal)) { min=max=ResistancePierce; }
            yield return (property,new($"p/{property.Slot}",min,max));
        }
    }
    internal IEnumerable<string> Labels() => Properties().Select(entry=>
        NamedGear.PropertyText(entry.Property,entry.Roll,RequiredLevel,RequiredLevel));
}

[SerializationGenerator(0)]
public partial class RainbowFacet : Item
{
    internal const string SocketFamily = "RainbowFacet";
    [SerializableField(0, setter:"private")] private int _variant;
    [SerializableField(1, setter:"private")] private int _skillDamage;
    [SerializableField(2, setter:"private")] private int _resistancePierce;

    internal RainbowFacetRoll Roll => new(_variant,_skillDamage,_resistancePierce);
    internal RainbowFacet(RainbowFacetRoll roll) : base(0xF26)
    {
        roll.Validate();
        _variant=roll.Variant;
        _skillDamage=roll.SkillDamage;
        _resistancePierce=roll.ResistancePierce;
        Name=roll.DisplayName;
        Hue=roll.Element switch { "Lightning"=>0x47E, "Cold"=>0x480, "Fire"=>0x489, _=>0x48E };
        Weight=.1;
    }

    [AfterDeserialization] private void ValidateSaved() => Roll.Validate();

    internal static void Award(PlayerMobile player, int inscription, Random random)
    {
        if(inscription<1200 || random.Next(100)!=0)
            return;
        var facet=ItemOrigins.Create(ItemOrigin.Crafted,()=>new RainbowFacet(RainbowFacetRoll.Create(random)));
        if(player.AddToBackpack(facet))
            player.SendMessage($"Masterwork bonus: you also crafted a {facet.Name}.");
        else
            player.SendMessage($"Your backpack is full. Your {facet.Name} was placed at your feet.");
    }

    public override void OnDoubleClick(Mobile from)
    { if(from is PlayerMobile player){ GemInsertionGump.Target(player,this); } }

    public override void GetProperties(IPropertyList list)
    {
        base.GetProperties(list);
        foreach(string label in Roll.Labels()) { list.Add($"{label}"); }
        list.Add($"{"Requires level 49 after socketing."}");
        list.Add($"{"Double-click to install in an empty socket."}");
    }
}
