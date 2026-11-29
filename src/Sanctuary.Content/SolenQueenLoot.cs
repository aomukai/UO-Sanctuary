// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server.Items;

namespace Sanctuary;

internal static class SolenQueenLoot
{
    internal static void Award(RewardLife life, SolenRole role, Random random)
    {
        if (random.Next(100) >= 60)
            return;

        GearSlot[] slots = role switch
        {
            SolenRole.RedQueen => [GearSlot.Ring, GearSlot.Amulet],
            SolenRole.BlackQueen => [GearSlot.Belt, GearSlot.Hands, GearSlot.Head],
            SolenRole.RedInfiltratorQueen => [GearSlot.Body, GearSlot.Shield],
            SolenRole.BlackInfiltratorQueen => [GearSlot.Weapon, GearSlot.Quiver],
            _ => throw new ArgumentOutOfRangeException(nameof(role))
        };

        var item = Roll(slots[random.Next(slots.Length)], life.Level, life.MagicFind, random);
        if (item != null)
            life.Corpse.DropItem(item);
    }

    internal static Item Roll(GearSlot slot, int level, int magicFind, Random random)
    {
        if (slot == GearSlot.Quiver)
            return QuiverEquipment.Drop(level, random);

        var candidates = GearDrops.Bases.Where(basis => basis.QualityLevel <= level)
            .Select(basis => basis with
            {
                Variants = Array.FindAll(basis.Variants, variant =>
                    EquipmentBalance.TryGet(EquipmentCrafting.Resolve(variant.Type), out var gear) && gear.Slot == slot)
            })
            .Where(basis => basis.Variants.Length != 0).ToArray();

        return candidates.Length == 0 ? null : GearDrops.Generate(
            candidates[random.Next(candidates.Length)], level, magicFind, random, fallbackNamed: true);
    }
}
