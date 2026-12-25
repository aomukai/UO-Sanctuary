// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Server;
using Server.Items;

namespace Sanctuary;

public sealed record ClassItemGrant(string Item, DiabloClass CharacterClass, string Craft,
    string Talent = null, int TalentRank = 0, int Tree = -1, int TreeRank = 0, int ClassRank = 0);

// Per-rarity skill itemization for class equipment: how many talents an item of that rarity
// carries, the rank each may reach, and — when Points is non-zero — the exact total the rolled
// ranks must sum to (a shared budget instead of independent rolls).
public sealed record ClassSkillRule(GearRarity Rarity, int MinSkills, int MaxSkills, int MinRank, int MaxRank, int Points);

// Shared class-keyed grant seam: which class crafted equipment belongs to and what it grants.
// Starter daggers keep their single signature talent in ClassEquipment; class equipment made
// through a trade skill (wands and off-hand books now; bows and helms later) joins through data
// rows here, so a new item needs catalog rows, not a new grant code path. The grant lives in the
// gear state, outside the affix roll, so Imbuing re-rolls it at the new rarity instead of
// stacking with it.
public static class ClassItemGrants
{
    private const string Scribes = "Scribes";
    private static readonly Dictionary<string, ClassItemGrant> _items = new(StringComparer.Ordinal);
    private static readonly Dictionary<GearRarity, ClassSkillRule> _rules = new();
    private static readonly Dictionary<DiabloClass, TalentDefinition[]> _ordered = new();

    public static void Load()
    {
        _items.Clear();
        _rules.Clear();
        _ordered.Clear();
        foreach (var row in BalanceCatalog.Read<ClassItemGrant>("class-item-grants"))
        {
            // Craft is the owning workshop's tag (Scribes gates the Inscription recipe book);
            // any named workshop may host a class item, so only an empty tag is rejected.
            if (!_items.TryAdd(row.Item, row) || string.IsNullOrEmpty(row.Craft)
                || !EquipmentBalance.TryGet(EquipmentCrafting.Resolve(row.Item), out _))
            {
                throw new InvalidDataException("Invalid class item grant: " + row.Item);
            }
            if (Fixed(row))
            {
                if (row.Talent != null && row.TalentRank is < 1 or > 5
                    || row.Talent == null && row.TalentRank != 0
                    || row.Tree is < -1 or > 2 || row.Tree >= 0 && row.TreeRank is < 1 or > 5
                    || row.Tree < 0 && row.TreeRank != 0 || row.ClassRank is < 0 or > 5)
                {
                    throw new InvalidDataException("Invalid fixed class item grant: " + row.Item);
                }
            }
        }
        foreach (var rule in BalanceCatalog.Read<ClassSkillRule>("class-item-skills"))
        {
            // A point budget must fit one skill (Points <= MaxRank) and the widest roll
            // (Points >= MaxSkills * MinRank), so every legal count can spend it exactly.
            if (_rules.ContainsKey(rule.Rarity) || rule.MinSkills < 1 || rule.MaxSkills < rule.MinSkills
                || rule.MinRank < 1 || rule.MaxRank < rule.MinRank
                || rule.Points != 0 && (rule.Points > rule.MaxRank || rule.Points < rule.MaxSkills * rule.MinRank))
            {
                throw new InvalidDataException("Invalid class skill rule: " + rule.Rarity);
            }
            _rules.Add(rule.Rarity, rule);
        }
    }
    internal static bool IsGrant(Type type) => _items.ContainsKey(type.Name);
    public static DiabloClass? ClassOf(Item item) => item == null ? null
        : _items.TryGetValue(item.GetType().Name, out var row) ? row.CharacterClass : null;
    internal static bool IsScribeOutput(Type type) => _items.TryGetValue(type.Name, out var row) && row.Craft == Scribes;
    // White class equipment is crafted at the Normal tier, so it is rolled at that tier's item level.
    public static int Level => EquipmentCrafting.ItemLevel(GearTier.Normal);

    // Talents whose first point can be taken at or below the item level, in grant order.
    private static TalentDefinition[] Ordered(DiabloClass characterClass) => _ordered.TryGetValue(characterClass, out var talents)
        ? talents
        : _ordered[characterClass] = TalentCatalog.ForClass(characterClass).Trees
            .SelectMany(tree => tree.Skills)
            .OrderBy(skill => skill.RequiredLevel)
            .ThenBy(skill => skill.Name, StringComparer.Ordinal)
            .ToArray();
    private static int EligibleCount(DiabloClass characterClass, int itemLevel)
    {
        var talents = Ordered(characterClass);
        int count = 0;
        while (count < talents.Length && talents[count].RequiredLevel <= itemLevel) { count++; }
        return count;
    }
    // Legal skill counts for a rarity at an item level: the rarity's range, narrowed to the
    // eligible pool and to counts that can spend a point budget exactly.
    private static (int Low, int High) CountRange(ClassSkillRule rule, int eligible)
    {
        int low = rule.Points == 0 ? rule.MinSkills : Math.Max(rule.MinSkills, (rule.Points + rule.MaxRank - 1) / rule.MaxRank);
        int high = Math.Min(rule.MaxSkills, eligible);
        if (rule.Points > 0) { high = Math.Min(high, rule.Points / rule.MinRank); }
        return (Math.Min(low, high), high);
    }
    internal static ClassSkillRoll[] Roll(DiabloClass characterClass, int itemLevel, GearRarity rarity, Random random)
    {
        if (!_rules.TryGetValue(rarity, out var rule))
        {
            return [];
        }
        int eligible = EligibleCount(characterClass, itemLevel);
        var (low, high) = CountRange(rule, eligible);
        if (high < 1)
        {
            return [];
        }
        int count = random.Next(low, high + 1);
        // Distinct eligible talents by partial Fisher-Yates; the sorted picks keep a stable order.
        var pool = new int[eligible];
        for (int i = 0; i < pool.Length; i++) { pool[i] = i; }
        var chosen = new int[count];
        for (int i = 0; i < count; i++)
        {
            int pick = random.Next(i, pool.Length);
            (pool[i], pool[pick]) = (pool[pick], pool[i]);
            chosen[i] = pool[i];
        }
        Array.Sort(chosen);
        var talents = Ordered(characterClass);
        var ranks = new int[count];
        if (rule.Points == 0)
        {
            for (int i = 0; i < count; i++) { ranks[i] = random.Next(rule.MinRank, rule.MaxRank + 1); }
        }
        else
        {
            for (int i = 0; i < count; i++) { ranks[i] = rule.MinRank; }
            for (int remaining = rule.Points - count * rule.MinRank; remaining > 0;)
            {
                int i = random.Next(count);
                if (ranks[i] >= rule.MaxRank) { continue; }
                ranks[i]++;
                remaining--;
            }
        }
        var rolls = new ClassSkillRoll[count];
        for (int i = 0; i < count; i++) { rolls[i] = new(talents[chosen[i]].Id, ranks[i]); }
        return rolls;
    }
    private static bool Fixed(ClassItemGrant row) => row.Talent != null || row.Tree >= 0 || row.ClassRank > 0;
    private static ClassSkillRoll[] FixedRolls(ClassItemGrant row)
    {
        var rolls = new List<ClassSkillRoll>(3);
        if (row.Talent != null) { rolls.Add(new(row.Talent, row.TalentRank)); }
        if (row.Tree >= 0) { rolls.Add(new("tree:" + row.Tree, row.TreeRank)); }
        if (row.ClassRank > 0) { rolls.Add(new("class", row.ClassRank)); }
        return rolls.ToArray();
    }
    internal static string FixedLabel(DiabloClass characterClass, string token)
    {
        if (token == "class") { return DiabloClasses.DisplayName(characterClass, false) + " skills"; }
        if (token.StartsWith("tree:", StringComparison.Ordinal)
            && int.TryParse(token.AsSpan(5), out var tree)
            && tree >= 0 && tree < TalentCatalog.ForClass(characterClass).Trees.Length)
        {
            return TalentCatalog.ForClass(characterClass).Trees[tree].Name;
        }
        return null;
    }
    // Fixed grants express explicit class-wide or skill-tree bonuses; ordinary class items roll talents by rarity.
    private static int TreeIndex(DiabloClass characterClass, string talentId)
    {
        var trees = TalentCatalog.ForClass(characterClass).Trees;
        for (int index = 0; index < trees.Length; index++)
        {
            if (trees[index].Skills.Any(skill => skill.Id == talentId)) { return index; }
        }
        return -1;
    }
    internal static int GeneralRank(Item item, DiabloClass characterClass, string talentId)
    {
        if (ClassOf(item) != characterClass) { return 0; }
        int treeIndex = TreeIndex(characterClass, talentId);
        int total = 0;
        foreach (var roll in ClassGear.State(item)?.ClassSkills ?? [])
        {
            if (roll.TalentId == "class" || treeIndex >= 0 && roll.TalentId == "tree:" + treeIndex)
            {
                total += roll.Rank;
            }
        }
        return total;
    }
    // Rolls a class item's inherent grant at its current rarity and item level; other gear is untouched.
    internal static GearState Grant(Item item, GearState state, Random random)
    {
        if (ClassOf(item) is not { } characterClass) { return state; }
        if (_items.TryGetValue(item.GetType().Name, out var row) && Fixed(row))
        {
            return state with { ClassSkills = FixedRolls(row) };
        }
        return state with { ClassSkills = Roll(characterClass, state.Roll.ItemLevel, state.Roll.Rarity, random) };
    }
    // Ranks this class item grants the talent, or zero when it grants none.
    public static int Rank(Item item, DiabloClass characterClass, string talentId)
    {
        if (ClassOf(item) != characterClass)
        {
            return 0;
        }
        // A class item that was never converted (admin-spawned) carries no rolled grant yet.
        foreach (var roll in ClassGear.State(item)?.ClassSkills ?? [])
        {
            if (roll.TalentId == talentId) { return roll.Rank; }
        }
        return 0;
    }
    internal static void Validate(Item item, GearState state)
    {
        var rolls = state.ClassSkills;
        if (ClassOf(item) is not { } characterClass)
        {
            if (rolls.Length != 0) { throw new InvalidDataException("Non-class equipment carries class-skill ranks."); }
            return;
        }
        if (_items.TryGetValue(item.GetType().Name, out var row) && Fixed(row))
        {
            var expected = FixedRolls(row);
            if (rolls.Length != expected.Length || !rolls.SequenceEqual(expected))
            {
                throw new InvalidDataException($"Fixed class equipment lost its inherent class grants: item={item.GetType().Name} rolls=[{string.Join(",", rolls.Select(r => r.TalentId + ":" + r.Rank))}] expected=[{string.Join(",", expected.Select(r => r.TalentId + ":" + r.Rank))}]");
            }
            return;
        }
        int eligible = EligibleCount(characterClass, state.Roll.ItemLevel);
        int low = 0, high = 0;
        ClassSkillRule rule = null;
        if (_rules.TryGetValue(state.Roll.Rarity, out var found)) { rule = found; (low, high) = CountRange(rule, eligible); }
        if (rolls.Length < low || rolls.Length > high)
        {
            throw new InvalidDataException("Class equipment carries the wrong number of class skills.");
        }
        if (rule == null || rolls.Length == 0)
        {
            return;
        }
        var talents = Ordered(characterClass);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int total = 0;
        foreach (var roll in rolls)
        {
            int index = 0;
            while (index < eligible && talents[index].Id != roll.TalentId) { index++; }
            if (!seen.Add(roll.TalentId) || index >= eligible
                || roll.Rank < rule.MinRank || roll.Rank > rule.MaxRank)
            {
                throw new InvalidDataException("Illegal saved class-skill rank.");
            }
            total += roll.Rank;
        }
        if (rule.Points > 0 && total != rule.Points)
        {
            throw new InvalidDataException("Saved class-skill ranks escaped their point budget.");
        }
    }
    // Crafted class equipment receives its gear state like other crafted equipment: converted,
    // marked as crafted gear, white (no rolled affixes — the grant is inherent and Imbuing adds).
    internal static void FinishCrafted(Item item)
    {
        if (ClassOf(item) == null)
        {
            return;
        }
        var state = ClassGear.Profiles.Convert(item, Level);
        ClassGear.Profiles.Store(item, state with { CraftedEquipment = true });
    }
}
