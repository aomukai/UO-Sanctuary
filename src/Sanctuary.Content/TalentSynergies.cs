// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Sanctuary;

internal static partial class TalentSynergies
{
    private static readonly Dictionary<string, (string[] Incoming, string[] Improves)> _relationships = new();

    internal static (string[] Incoming, string[] Improves) For(string id) => _relationships[id];

    [GeneratedRegex("""skill\(\s*['"]([^'"]+)['"]\s*\.\s*(\w+)""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SkillReferences();

    [GeneratedRegex(@"^pa(?:r)?\d+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FixedParameters();

    internal static void Load()
    {
        var skills = SkillMechanics.All.ToArray();
        var bySource = skills.ToDictionary(skill => skill.SourceKey, StringComparer.OrdinalIgnoreCase);
        var incoming = skills.ToDictionary(skill => skill, skill => Incoming(skill, bySource));
        var improves = skills.ToDictionary(skill => skill, _ => new Dictionary<SkillDefinition, HashSet<string>>());
        foreach (var (skill, references) in incoming)
            foreach (var (reference, effects) in references)
                improves[reference].Add(skill, effects);

        _relationships.Clear();
        foreach (var skill in skills)
            _relationships.Add(skill.TalentId, (Describe(incoming[skill]), Describe(improves[skill])));
    }

    private static string[] Describe(Dictionary<SkillDefinition, HashSet<string>> relationships) =>
        relationships.OrderBy(pair => pair.Key.Name, StringComparer.OrdinalIgnoreCase)
            .Select(pair => pair.Value.Count == 0 ? pair.Key.Name
                : $"{pair.Key.Name} · {string.Join(", ", pair.Value.Order(StringComparer.Ordinal))}").ToArray();

    private static Dictionary<SkillDefinition, HashSet<string>> Incoming(SkillDefinition skill,
        Dictionary<string, SkillDefinition> bySource)
    {
        var references = new Dictionary<SkillDefinition, HashSet<string>>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Visit(skill.SourceFields);

        if (skill.Ability is CombatAbility.RaiseSkeleton or CombatAbility.RaiseSkeletalMage
            or CombatAbility.ClayGolem or CombatAbility.BloodGolem or CombatAbility.IronGolem or CombatAbility.FireGolem)
            Add(SkillMechanics.For(CombatAbility.SummonResist), "elemental resistance");

        return references;

        void Add(SkillDefinition other, string effect)
        {
            if (!references.TryGetValue(other, out var effects))
                references.Add(other, effects = new(StringComparer.Ordinal));
            if (effect != null)
                effects.Add(effect);
        }

        void Visit(IReadOnlyDictionary<string, JsonElement> fields)
        {
            foreach (var (field, value) in fields)
            {
                if (value.ValueKind != JsonValueKind.String || value.GetString() is not { Length: > 0 } text)
                    continue;

                foreach (Match reference in SkillReferences().Matches(text))
                {
                    if (!FixedParameters().IsMatch(reference.Groups[2].Value)
                        && bySource.TryGetValue(reference.Groups[1].Value, out var other)
                        && other.CharacterClass == skill.CharacterClass && other != skill)
                        Add(other, Effect(skill, field, fields));
                }

                // Include bonuses carried by server-side child missiles, such as Meteor's fire.
                if ((field.StartsWith("srvmissile", StringComparison.OrdinalIgnoreCase)
                        || field.StartsWith("submissile", StringComparison.OrdinalIgnoreCase)
                        || field.StartsWith("hitsubmissile", StringComparison.OrdinalIgnoreCase)
                        || field.Equals("explosionmissile", StringComparison.OrdinalIgnoreCase))
                    && visited.Add(text) && NecromancerSummons.TryFields(text, out var missile))
                    Visit(missile);
            }
        }
    }

    private static string Effect(SkillDefinition skill, string field, IReadOnlyDictionary<string, JsonElement> fields)
    {
        string Text(string key) => fields.TryGetValue(key, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

        if (field is "EDmgSymPerCalc" or "edmgsympercalc")
            return Text("EType") switch
            {
                "fire" => "fire damage", "ltng" => "lightning damage", "cold" => "cold damage",
                "pois" => "poison damage", "mag" => "magic damage", _ => "elemental damage"
            };
        if (field is "DmgSymPerCalc" or "dmgSymPerCalc")
            return "physical damage";
        if (field == "ELenSymPerCalc" || field == "auralencalc")
            return "duration";
        if (field == "aurarangecalc")
            return "radius";
        if (field == "ToHitCalc")
            return "attack rating";
        if (field == "sumsk1calc" && skill.Ability == CombatAbility.RaiseSkeletalMage)
            return "spell damage";

        string stat = field.StartsWith("aurastatcalc", StringComparison.Ordinal)
            ? Text(field.Replace("calc", "", StringComparison.Ordinal))
            : field.StartsWith("passivecalc", StringComparison.Ordinal)
                ? Text(field.Replace("calc", "stat", StringComparison.Ordinal)) : null;
        return stat switch
        {
            "maxhp" or "item_maxhp_percent" => "life",
            "maxmana" or "item_maxmana_percent" => "mana",
            "armorclass" or "skill_armor_percent" => "defense",
            "tohit" or "item_tohit_percent" => "attack rating",
            "item_normaldamage" or "damagepercent" => "physical damage",
            "velocitypercent" => "movement speed",
            "attackrate" => "attack speed",
            "fireresist" => "fire resistance",
            "coldresist" => "cold resistance",
            "lightresist" => "lightning resistance",
            "poisonresist" => "poison resistance",
            _ => null
        };
    }
}
