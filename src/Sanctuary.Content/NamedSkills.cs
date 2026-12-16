// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Server.Mobiles;

namespace Sanctuary;

public sealed record NamedSkillBinding(int SourceId, string SourceKey, string TalentId,
    string CharacterClass, string ClassCode, int SourceTab, string Element = null);
public static class NamedSkills
{
    private static readonly Dictionary<string, NamedSkillBinding> _byTalent = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, NamedSkillBinding> _bySource = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<int, NamedSkillBinding> _byTab = new();
    private static readonly HashSet<string> _working = new(StringComparer.Ordinal);
    public static void Load()
    {
        _byTalent.Clear(); _bySource.Clear(); _byTab.Clear(); _working.Clear();
        foreach (var binding in BalanceCatalog.Read<NamedSkillBinding>("named-skill-bindings"))
        {
            _byTalent.Add(binding.TalentId, binding);
            _byTab.TryAdd(binding.SourceTab, binding);
            _bySource.Add(binding.SourceId.ToString(System.Globalization.CultureInfo.InvariantCulture), binding);
            _bySource.Add(binding.SourceKey, binding);
        }
        foreach (string talent in BalanceCatalog.Read<string>("named-active-skills"))
        { if (!_byTalent.ContainsKey(talent) || !_working.Add(talent)) { throw new System.IO.InvalidDataException("Unknown/duplicate named active skill."); } }
    }
    public static bool Supported(NamedProperty property) => !property.SourceEnabled || property.Code switch
    {
        "skill" => property.Parameter is { } param && _bySource.TryGetValue(param.ToString(), out var skill) && _working.Contains(skill.TalentId),
        "skill-rand" => NamedPropertyRuntime.Supported(property) &&
            Enumerable.Range(property.SourceMin.Value, property.SourceMax.Value - property.SourceMin.Value + 1)
                .All(id => _bySource.ContainsKey(id.ToString(CultureInfo.InvariantCulture))),
        "skilltab" => NamedPropertyRuntime.Parameter(property) is >= 0 and < 24,
        _ => true
    };
    internal static NamedSkillBinding DirectGrant(NamedProperty property, NamedPropertyRoll roll) => property.Code switch
    {
        "skill" when property.Parameter is { } parameter => _bySource.GetValueOrDefault(parameter.ToString()),
        "skill-rand" or "roguesbow-affix1" => _bySource.GetValueOrDefault(roll.Maximum.ToString(CultureInfo.InvariantCulture)),
        _ => null
    };

    internal static NamedSkillBinding Binding(string talentId) => _byTalent.GetValueOrDefault(talentId);

    internal static (string Skill, string CharacterClass) Description(NamedProperty property, NamedPropertyRoll roll = default)
    {
        if (DirectGrant(property, roll) is { } binding)
        {
            string name = Enum.TryParse<DiabloClass>(binding.CharacterClass, out var ownerClass)
                && TalentCatalog.TryGet(ownerClass, binding.TalentId, out var talent) ? talent.Name : binding.SourceKey;
            return (name, binding.CharacterClass);
        }
        int tab = property.Code == "skilltab-war" ? roll.Maximum : NamedPropertyRuntime.Parameter(property);
        if (property.Code is "skilltab" or "skilltab-war" && _byTab.TryGetValue(tab, out var treeSkill))
        {
            var characterClass = Enum.Parse<DiabloClass>(treeSkill.CharacterClass);
            var tree = TalentCatalog.ForClass(characterClass).Trees
                .First(tree => tree.Skills.Any(skill => skill.Id == treeSkill.TalentId));
            return (tree.Name, treeSkill.CharacterClass);
        }
        return ("Skill", "Class");
    }
    public static int Rank(PlayerMobile player, string talentId, int baseline = -1)
    {
        if (baseline < 0) { baseline = ClassCreation.Profiles.GetRank(player.Serial, talentId); }
        if (!_byTalent.TryGetValue(talentId, out var talent) || !ClassCreation.Profiles.TryGet(player.Serial, out var profile))
            return baseline;
        var ability = SkillMechanics.Source(talent.SourceKey).Ability;
        int oskill = NamedChargeSpells.GrantRank(player,ability);
        bool native = profile.Class.ToString() == talent.CharacterClass;
        if (!native && oskill == 0)
            return baseline;
        if (native)
            oskill = Math.Min(oskill,3);
        else
            baseline = 0;
        var weapon = CombatTiming.Equipped(player);
        int direct = oskill;
        int general = 0;
        if (native)
        {
            if (ClassGear.Active(player, weapon) && ClassEquipment.GrantedTalents(weapon, profile.Class).Contains(talentId))
            { direct += 1; }
            // Worn class equipment (a wand, an off-hand book, a Druid mask) adds its inherent ranks.
            foreach (var equipped in player.Items)
            {
                if (ClassItemGrants.ClassOf(equipped) == profile.Class && ClassGear.Active(player, equipped))
                {
                    direct += ClassItemGrants.Rank(equipped, profile.Class, talentId);
                    general += ClassItemGrants.GeneralRank(equipped, profile.Class, talentId);
                }
            }
        }
        foreach (var value in NamedGear.ActiveProperties(player))
        {
            var property = value.Property;
            if (native && DirectGrant(property, value.Roll)?.TalentId == talentId)
            { direct += value.Roll.Value; }
            else if (property.Code == "allskills" || property.Code == "fireskill" && talent.Element == "fire"
                || native && (property.Code == talent.ClassCode
                    || property.Code == "skilltab" && NamedPropertyRuntime.Parameter(property) == talent.SourceTab
                    || property.Code == "skilltab-war" && value.Roll.Maximum == talent.SourceTab))
            { general += value.Roll.Value; }
        }
        // General +skills raises learned/granted skills without spending points
        // or granting every unlearned skill. Specific staffmods may grant a skill.
        return baseline + direct > 0 ? Math.Max(0, baseline + direct + general + ConsumeEffects.AllSkills(player) + BattleCommand.Bonus(player)) : 0;
    }
}
