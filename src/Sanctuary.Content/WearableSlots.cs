// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Server;

namespace Sanctuary;

internal sealed record WearableBase(string Type, GearSlot Slot, string Reference, double Skill,
    EquipmentIngredient[] Ingredients, string Excluded);
internal sealed record WearableAffix(string Id, string Name, AffixKind Kind, int Group, string[] Types,
    string Code, int Min, int Max, int Level, string Parameter);

internal static class WearableSlots
{
    private static WearableBase[] _rows = [];
    private static readonly Dictionary<(GearSlot, string), NormalBase> _bases = new();
    private static readonly Dictionary<string, WearableBase[]> _drops = new();
    internal static bool Extended(GearSlot slot) => slot is GearSlot.Arms or GearSlot.Legs or GearSlot.Gorget or GearSlot.Earrings;
    private static string Pool(GearSlot slot) => slot.ToString().ToLowerInvariant();

    internal static void Register(Dictionary<string, GearDefinition> gear, Dictionary<string, GearItemType> types,
        Dictionary<string, NormalBase> bases, Dictionary<string, GamblingCostRow> families)
    {
        _rows = BalanceCatalog.Read<WearableBase>("wearable-bases");
        _drops.Clear();
        _bases.Clear();
        foreach (var group in _rows.GroupBy(row => row.Slot))
            types.Add(Pool(group.Key), new(Pool(group.Key), [], group.Key == GearSlot.Earrings, true, ""));
        foreach (var group in _rows.GroupBy(row => row.Reference))
        {
            var basis = bases[group.Key];
            foreach (var row in group)
                gear[row.Type] = gear[row.Type] with { Slot = row.Slot, BaseCode = basis.Code, AffixType = Pool(row.Slot), AllowsAffixes = true };
            foreach (var slot in group.Select(row => row.Slot).Distinct())
            {
                var codes = slot == GearSlot.Earrings ? new[] { basis.Code }
                    : Enum.GetValues<GearTier>().Select(tier => EquipmentBalance.WearableTier(basis.Code, tier));
                foreach (var code in codes)
                {
                    var source = bases[code];
                    _bases.Add((slot, code), source with { Type = Pool(slot),
                        MinDefense = slot == GearSlot.Gorget ? source.MinDefense * 3 / 4 : source.MinDefense,
                        MaxDefense = slot == GearSlot.Gorget ? source.MaxDefense * 3 / 4 : source.MaxDefense });
                }
            }
            var variants = group.ToArray();
            _drops.Add(basis.Code, variants);
            if (families.TryGetValue(basis.Code, out var family))
                foreach (var code in new[] { family.Exceptional, family.Elite })
                    if (code != null && code != basis.Code) _drops.TryAdd(code, variants);
        }
    }

    // Select after quality so the named item pool and the number of drops are preserved.
    internal static DropVariant Drop(string code, DropVariant original, Random random)
    {
        if (!_drops.TryGetValue(code, out var rows) || random.Next(3) != 0) return original;
        var row = rows[random.Next(rows.Length)];
        return new(row.Type, EquipmentCrafting.AppearanceName(row.Type));
    }

    internal static NormalBase Basis(Item item, NormalBase source)
    {
        return source != null && EquipmentBalance.TryGet(item, out var gear) ? Basis(gear, source) : source;
    }
    internal static NormalBase Basis(GearDefinition gear, NormalBase source) =>
        Extended(gear.Slot) ? _bases[(gear.Slot, source.Code)] : source;

    // When UO permits pants under a skirt, prefer the innermost usable leg piece.
    internal static bool ActiveLegs(Mobile wearer, Item item)
    {
        foreach (var layer in LegLayers)
        {
            var candidate = wearer.FindItemOnLayer(layer);
            if (candidate != null && ClassGear.Slot(candidate) == GearSlot.Legs
                && !ClassGear.Broken(candidate) && ClassGear.State(candidate) is not { Identified: false })
                return candidate == item;
        }
        return false;
    }
    private static readonly Layer[] LegLayers = [Layer.InnerLegs, Layer.Pants, Layer.OuterLegs, Layer.OuterTorso];

    private static GearMaterial Material(WearableBase row) => row.Ingredients?[0].Type switch
    {
        "IronIngot" => GearMaterial.Metal, "Leather" => GearMaterial.Leather, "Board" => GearMaterial.Wood,
        "Cloth" => GearMaterial.Cloth, "Bone" => GearMaterial.Bone, _ => GearMaterial.Unknown
    };
    internal static IEnumerable<EquipmentCraftScope> Scope => _rows.Where(r => r.Slot != GearSlot.Earrings)
        .Select(r => new EquipmentCraftScope(r.Type, Material(r), "Sanctuary wearable", r.Excluded));

    internal static IEnumerable<EquipmentRecipe> Recipes()
    {
        foreach (var row in _rows.Where(r => r.Slot != GearSlot.Earrings && r.Excluded == null))
        {
            foreach (var tier in Enum.GetValues<GearTier>())
            {
                var skill = tier switch { GearTier.Normal => row.Skill, GearTier.Exceptional => Math.Min(110, 80 + Math.Floor(row.Skill * .4)),
                    _ => Math.Min(120, 110 + Math.Floor(row.Skill * .15)) };
                var profession = Material(row) switch { GearMaterial.Metal => SkillName.Blacksmith, GearMaterial.Wood => SkillName.Fletching, _ => SkillName.Tailoring };
                yield return new(row.Type + "-" + tier, row.Type, EquipmentCrafting.AppearanceName(row.Type), profession,
                    tier, EquipmentBalance.WearableTier(row.Reference, tier), skill, skill + (tier == GearTier.Normal ? 25 : 50),
                    row.Ingredients.Select(i => i with { Amount = i.Amount * ((int)tier + 1) }).ToArray());
            }
        }
    }

    internal static IEnumerable<AffixDefinition> Affixes()
    {
        foreach (var row in BalanceCatalog.Read<WearableAffix>("wearable-affixes"))
        {
            var mod = new AffixModifier(row.Code, row.Parameter ?? "", row.Min, row.Max,
                row.Code is "gethit-skill" or "hit-skill" ? ModifierMode.Proc : ModifierMode.Numeric);
            yield return new("Wearable:" + row.Id, row.Name, row.Kind, true, row.Level, 0, row.Level * 3 / 4,
                row.Code == "mag%" ? 12 : 6, row.Group, "", "", 0, row.Types, [], [mod]);
        }
        foreach (var aura in EquipmentAuras.Abilities)
        {
            int weight = aura is CombatAbility.Might or CombatAbility.Conviction ? 1 : 3;
            yield return new($"Wearable:aura:{aura}", $"of {ClassAbilities.Label(aura)}", AffixKind.Suffix, true,
                1, 0, 1, weight, 537, "", "", 0, ["earrings", "gorget"], [],
                [new("wearer-aura", aura.ToString(), 1, 8, ModifierMode.Numeric)]);
        }
        CombatAbility[] spells = [CombatAbility.CycloneArmor, CombatAbility.OakSage, CombatAbility.SpiritOfBarbs,
            CombatAbility.Enchant, CombatAbility.LowerResist, CombatAbility.Confuse, CombatAbility.PoisonDagger];
        foreach (var spell in spells)
            yield return new($"Wearable:charge:{spell}", $"of {ClassAbilities.Label(spell)}", AffixKind.Suffix, true,
                1, 0, 1, 3, 536, "", "", 0, ["arms", "belt"], [],
                [new("spell-uses", spell.ToString(), 0, 100, ModifierMode.Numeric)]);
        // Class and tree prefixes share one group. Only blue jewellery can roll a +3 tree.
        string[] classes = ["ama", "sor", "nec", "pal", "bar", "dru", "ass", "war"];
        for (int c = 0; c < classes.Length; c++)
        {
            for (int rank = 1; rank <= 2; rank++)
                yield return Skill(classes[c], "", rank, rank == 1 ? 36 : 90);
            for (int tree = c * 3; tree < c * 3 + 3; tree++)
                for (int rank = 1; rank <= 3; rank++)
                    yield return Skill("skilltab", tree.ToString(System.Globalization.CultureInfo.InvariantCulture), rank, 20 * rank);
        }
    }

    private static AffixDefinition Skill(string code, string parameter, int rank, int level) =>
        new($"Wearable:{code}:{parameter}:{rank}", "Skilled", AffixKind.Prefix, rank < 3, level, 0, level * 3 / 4,
            1, 125, "", "", 0, ["amul", "earrings"], [], [new(code, parameter, rank, rank, ModifierMode.Numeric)]);
}
