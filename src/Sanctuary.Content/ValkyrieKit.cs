// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

internal sealed record ValkyrieKit(int Points, CraftResource Metal, MaterialRoll[] Rolls)
{
    // Use the same material table as crafting. Sleeves have no affix.
    internal static ValkyrieKit Roll(int points, Random random)
    {
        var metal = (CraftResource)random.Next((int)CraftResource.DullCopper, (int)CraftResource.Valorite + 1);
        var rolls = Enumerable.Range(0, 6).SelectMany(i => EquipmentCrafting.RollMaterial(i == 0, metal, random));
        return new(points, metal, rolls.ToArray());
    }

    internal int Bonus(string code) => Rolls.Where(r => r.Code == code).Sum(r => r.Value);
    internal static int ActiveBonus(PlayerMobile owner, string code)
    {
        if (owner?.Map == null || owner.Map == Map.Internal || owner.AllFollowers == null) return 0;
        foreach (var pet in owner.AllFollowers)
            if (pet is AmazonValkyrieBody { Alive: true, Deleted: false, Kit: {} kit } b && b.ControlMaster == owner
                && b.Map == owner.Map && owner.InRange(b, 18))
                return kit.Bonus(code);
        return 0;
    }

    internal NpcFillPacket Enhance(NpcFillPacket hit)
    {
        int Extra(string element) => (int)((long)hit.Physical * Bonus("damage-" + element) / 100);
        int cold = Extra("cold"), poison = Extra("poison");
        int duration = hit.PoisonFrames > 0 ? hit.PoisonFrames : 50;
        return hit with
        {
            Physical = hit.Physical + Extra("physical"), Fire = hit.Fire + Extra("fire"),
            Lightning = hit.Lightning + Extra("lightning"), Cold = hit.Cold + cold,
            ColdFrames = hit.ColdFrames + (cold > 0 ? 50 : 0),
            Poison = hit.Poison + poison / duration, PoisonFrames = poison > 0 ? duration : hit.PoisonFrames
        };
    }
}

public partial class AmazonValkyrieBody
{
    private const int CircletGraphic = 0x2B6E;
    internal ValkyrieKit Kit => State?.Kit;
    // The initial mobile packet precedes the paid cast commit. Only legacy saved casts need the old art.
    internal SkeletonAppearance ChampionAppearance => State is { LearnedCast: true, Kit: null }
        ? SkeletonAppearance.Valkyrie : SkeletonAppearance.ArmouredValkyrie;
    internal int ExtraSpeed => Kit?.Points >= 5 ? EncounterProfiles.ModifierMovementPercent(EliteModifier.ExtraFast) : 0;
    private int PlateDefense(int basis) => Kit?.Points >= 20 ? EncounterProfiles.ModifierDefense(basis, EliteModifier.StoneSkin) : basis;
    private int PlateResistance(ResistanceType type, int basis)
    {
        if (Kit == null) return basis;
        string element = type == ResistanceType.Energy ? "lightning" : type.ToString().ToLowerInvariant();
        int value = basis + Kit.Bonus("resistance-" + element);
        return type == ResistanceType.Physical && Kit.Points >= 20
            ? EncounterProfiles.Resistances(new(value,0,0,0,0,0),null,[EliteModifier.StoneSkin])[0] : value;
    }

    internal CombatAbility Strike(int attempts) => Kit?.Points switch
    {
        >= 15 when attempts % 4 == 3 => CombatAbility.Impale,
        >= 10 => CombatAbility.Jab,
        _ => CombatAbility.BasicAttack
    };

    internal void EquipChampion(PlayerMobile owner)
    {
        var kit = ValkyrieKit.Roll(ClassCreation.Profiles.GetRank(owner.Serial,"amazon.valkyrie"), Random.Shared);
        var motion = State.GroundMotion;
        var world = motion.World;
        RestorePrepared(State with { LearnedCast = true, Kit = kit,
            GroundMotion = motion with { World = world with { Controller = IronGolemWorld.Park(world.Controller) } } });
        Female = true;
        Body = 0x191;
        Hue = Race.Human.RandomSkinHue();
        HairItemID = Hair.Long;
        HairHue = 0x45E;
        // Visual layers only. The private generated weapon still owns damage, procs and skill rolls.
        void Wear(int id, Layer layer) => AddItem(new Item(id) { Layer = layer, Hue = CraftResources.GetHue(kit.Metal), Movable = false });
        Wear(0x1C04, Layer.InnerTorso);
        Wear(0x1410, Layer.Arms);
        Wear(0x1411, Layer.InnerLegs);
        Wear(0x1413, Layer.Neck);
        Wear(0x1414, Layer.Gloves);
        Wear(CircletGraphic, Layer.Helm);
        Wear(0x26C0, Layer.OneHanded);
    }
}
