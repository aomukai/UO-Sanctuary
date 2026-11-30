// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
namespace Sanctuary;

// Complete-original return ledger. A qualified spell body does not admit
// every other item using that body or an unresolved trigger stage.
internal static class NamedItemProcs
{
    private static readonly Lazy<string[]> Qualified=new(()=>
    {
        var items=BalanceCatalog.Read<string>("named-proc-items");
        if(items is not["unique/254"]){throw new InvalidDataException("Unqualified complete-original proc return ledger");}
        return items;
    });
    private static readonly Lazy<HashSet<int>> StrikingCurses = new(() =>
    {
        var supported = new HashSet<int>();
        foreach (int skill in BalanceCatalog.Read<int>("named-striking-curses"))
        {
            _ = ItemSkillExecution.RequireCurse(skill);
            if (!supported.Add(skill))
                throw new InvalidDataException("Duplicate named striking curse");
        }
        return supported;
    });

    internal static bool IsCurse(int sourceSkill) => StrikingCurses.Value.Contains(sourceSkill);
    internal const int ChargedBolt = 38;
    internal const int Enchant = 52;

    internal static ItemExecutionMetadata RequireEnchant()
    {
        var row = ItemSkillExecution.Skill(Enchant);
        if (row is not { Do: 25, Start: 0, ItemTarget: 1, ItemEffect: 1, ItemTargetDo: false, ItemCheckStart: false,
                UseManaOnDo: false, DecrementQuantity: false })
            throw new InvalidDataException("Named Enchant requires its self-cast item route");
        return row;
    }

    internal static bool Supports(int stat, int skill) =>
        (stat is 198 or 201 && IsCurse(skill))
        || (stat == 196 && skill == 87)
        || (stat is 198 or 201 && skill == Enchant)
        || (stat is 198 or 201 && skill == ChargedBolt)
        || NamedItemSpellEffects.Supports(stat, skill);

    internal static ItemExecutionMetadata RequireSkill(int id) =>
        IsCurse(id) ? ItemSkillExecution.RequireCurse(id)
        : id == Enchant ? RequireEnchant()
        : id is 47 or ChargedBolt ? NpcItemSpellDamage.Require(id)
        : NamedItemSpellEffects.Require(id);

    internal static int SetEventStat(NamedProperty property)
    {
        if (!property.SourceEnabled || property.SourceMin is not (> 0 and <= 100)
            || property.SourceMax is not (> 0 and <= 63))
            return 0;
        int stat = property.Code switch { "hit-skill" => 198, "gethit-skill" => 201, _ => 0 };
        return stat != 0 && Supports(stat, ItemSkillProperties.Parameter(property)) ? stat : 0;
    }

    internal static bool Supported(NamedItemDefinition item, NamedProperty property)
    {
        if (!property.SourceEnabled || !NamedPropertyRuntime.ProcArguments(property))
            return false;
        int id = ItemSkillProperties.Parameter(property);
        if (property.Code == "death-skill")
            return item.Id == "unique/349" && id == PlayerDeathNova.SourceSkill;
        int stat = property.Code switch
        {
            "att-skill" => 195,
            "kill-skill" => 196,
            "hit-skill" => 198,
            "gethit-skill" => 201,
            _ => 0
        };
        return Supports(stat, id)
            || Array.IndexOf(Qualified.Value, item.Id) >= 0 && item is { Id: "unique/254", SourceKey: "Hellslayer", BaseCode: "7bt" }
            && property is { Code: "att-skill", SourceMin: 10, SourceMax: 0 } && id == 47;
    }
}
