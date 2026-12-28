// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Server;
using Server.Items;

namespace Sanctuary;

public sealed record ImbuingStat(string Code, string Label, int[][] Ranges, string Parameter = null);
public sealed record ImbuingRecipe(string Name, string Gem, string Bases, string[] Types, ImbuingStat[] Stats)
{
    private readonly AffixDefinition[] _grades = new AffixDefinition[5];
    internal AffixDefinition Affix(GemQuality grade) => _grades[(int)grade];
    internal bool Accepts(Item item) => ClassGear.Base(item) is { } basis
        && Types.Any(type => EquipmentBalance.IsType(basis.Type, type));

    internal IEnumerable<AffixDefinition> Definitions()
    {
        for (int grade = 0; grade < _grades.Length; grade++)
        {
            var mods = new List<AffixModifier>();
            foreach (var stat in Stats)
            {
                if (stat.Ranges.Length != _grades.Length || stat.Ranges[grade] is not [int min, int max] || min < 0 || stat.Parameter == null && max < min)
                    throw new InvalidDataException($"Invalid {Name} Imbuing range for {stat.Code}.");
                if (stat.Parameter != null) mods.Add(new(stat.Code, stat.Parameter, min, max, ModifierMode.Proc));
                else if (max > 0) mods.Add(new(stat.Code, "", min, max, ModifierMode.Numeric));
            }
            // These IDs and ranges are persisted like ordinary affixes. Allocate a new ID for a revised range.
            bool trigger = mods.Any(m => m.Mode == ModifierMode.Proc);
            var affix = new AffixDefinition($"Imbuing:{Gem}:v1:{grade}", Name,
                trigger ? AffixKind.Suffix : AffixKind.Prefix, true, 1, 0,
                grade * 20, 1, trigger ? 534 : 10000, "", "", 0, Types, [], mods.ToArray());
            if (mods.Count == 0 || !ClassGear.Implemented(affix)) throw new InvalidDataException($"Unsupported {Name} recipe.");
            yield return _grades[grade] = affix;
        }
    }

    internal string Preview(GemQuality grade) => string.Join("   ", Stats.Where(s => s.Ranges[(int)grade][1] > 0).Select(s =>
    {
        var range = s.Ranges[(int)grade];
        if (s.Parameter != null) return $"{range[0]}% chance to cast level {range[1]} {s.Label}";
        var amount = range[0] == range[1] ? range[0].ToString() : $"{range[0]}–{range[1]}";
        return $"+{amount}{(s.Label.StartsWith('%') ? "" : " ")}{s.Label}";
    }));
}

public static class ImbuingRecipes
{
    public static ImbuingRecipe[] All { get; private set; } = [];

    internal static IEnumerable<AffixDefinition> Load()
    {
        All = BalanceCatalog.Read<ImbuingRecipe>("imbuing-recipes");
        return All.SelectMany(recipe => recipe.Definitions());
    }

    internal static GemQuality Grade(Item item)
    {
        var state = ClassGear.State(item);
        if (item is BaseJewel)
            return (GemQuality)Array.IndexOf(TieredImbuing.Jewellery, TieredImbuing.JewelleryFor(state?.Roll.ItemLevel ?? 1));
        return (GemQuality)(2 * (int)(state?.Tier ?? GearTier.Normal));
    }
}
