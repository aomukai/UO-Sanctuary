// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using Server;
using Server.Items;

namespace Sanctuary;

public static class JewelleryCrafting
{
    public static EquipmentRecipe[] Recipes { get; private set; } = [];
    public static bool IsOutput(Type type) => type == typeof(GoldRing) || type == typeof(SilverNecklace) || type == typeof(SilverEarrings);
    public static void Load()
    {
        var rows = new List<EquipmentRecipe>();
        foreach (var band in TieredImbuing.Jewellery)
        {
            foreach (var type in new[] { typeof(GoldRing), typeof(SilverNecklace), typeof(SilverEarrings) })
            {
                EquipmentBalance.TryGet(type, out var definition);
                rows.Add(new("jewellery-" + band.Name + "-" + type.Name, type.Name,
                    band.Name + (type == typeof(GoldRing) ? " ring" : type == typeof(SilverEarrings) ? " earrings" : " amulet"), SkillName.Tinkering, GearTier.Normal,
                    definition.BaseCode, band.Skill, band.Skill + 50, [new("IronIngot", band.Ingots)]));
            }
        }
        Recipes = rows.ToArray();
    }
    public static bool Contains(EquipmentRecipe row) => Array.IndexOf(Recipes, row) >= 0;
    public static JewelleryBand Band(EquipmentRecipe row)
    {
        foreach (var band in TieredImbuing.Jewellery) { if (Contains(row) && row.RequiredSkill == band.Skill) { return band; } }
        return null;
    }
    internal static void Finish(Item item, EquipmentRecipe row, CraftQuality quality, Random random)
    {
        var band = Band(row); var basis = EquipmentBalance.Base(row.BaseCode);
        ((BaseJewel)item).Resource = CraftResource.Iron;
        item.Name = row.Name; item.Hue = 0; item.PlayerConstructed = true;
        var roll = new GearRoll(GearRarity.Normal, band.ItemLevel,
            AffixBalance.Level(band.ItemLevel, basis.QualityLevel, basis.MagicLevel), Math.Max(band.EquipLevel, basis.RequiredLevel), []);
        ClassGear.Profiles.Store(item, new(row.BaseCode, random.Next(basis.MinDefense, basis.MaxDefense + 1), false, roll)
        { CraftedEquipment = true, Quality = quality });
    }
    internal static bool Valid(Item item, GearState state)
    {
        if (!IsOutput(item.GetType()) || state.Tier != GearTier.Normal || state.NativeSockets != 0 || state.TinkerSockets != 0
            || state.MaterialRolls.Length != 0 || state.DurabilityPercent != 0) { return false; }
        // Craft-time levels are saved values, not a reference to today's tuning.
        return ((BaseJewel)item).Resource == CraftResource.Iron;
    }
}
