// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Server;
using Server.Items;

namespace Sanctuary;

public sealed record ClassItemGrant(string Item, DiabloClass CharacterClass, string Craft);

// Shared class-keyed grant seam: which class crafted equipment belongs to and what it grants.
// Starter daggers keep their single signature talent in ClassEquipment; class equipment made
// through a trade skill (wands and off-hand books now; shields and bows later) joins through
// data rows here, so a new item needs catalog rows, not a new grant code path. The inherent
// grant lives outside the gear roll, so Imbuing adds to it instead of replacing it.
public static class ClassItemGrants
{
    private const string Carpentry = "Carpentry";
    private const string Scribes = "Scribes";
    private static readonly Dictionary<string, ClassItemGrant> _items = new(StringComparer.Ordinal);
    private static readonly Dictionary<DiabloClass, IReadOnlyList<string>> _talents = new();

    public static void Load()
    {
        _items.Clear();
        _talents.Clear();
        foreach (var row in BalanceCatalog.Read<ClassItemGrant>("class-item-grants"))
        {
            if (!_items.TryAdd(row.Item, row) || row.Craft is not (Carpentry or Scribes)
                || !EquipmentBalance.TryGet(EquipmentCrafting.Resolve(row.Item), out _))
            {
                throw new InvalidDataException("Invalid class item grant: " + row.Item);
            }
        }
    }
    internal static bool IsGrant(Type type) => _items.ContainsKey(type.Name);
    public static DiabloClass? ClassOf(Item item) => item == null ? null
        : _items.TryGetValue(item.GetType().Name, out var row) ? row.CharacterClass : null;
    internal static bool IsScribeOutput(Type type) => _items.TryGetValue(type.Name, out var row) && row.Craft == Scribes;
    // White class equipment is crafted at the Normal tier, so it grants at that tier's item level.
    public static int Level => EquipmentCrafting.ItemLevel(GearTier.Normal);
    // Talents whose first point can be taken at or below the grant level, one rank each.
    public static IReadOnlyList<string> Talents(DiabloClass characterClass) => _talents.TryGetValue(characterClass, out var talents)
        ? talents
        : _talents[characterClass] = TalentCatalog.ForClass(characterClass).Trees
            .SelectMany(tree => tree.Skills)
            .Where(skill => skill.RequiredLevel <= Level)
            .OrderBy(skill => skill.RequiredLevel)
            .ThenBy(skill => skill.Name, StringComparer.Ordinal)
            .Select(skill => skill.Id)
            .ToArray();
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