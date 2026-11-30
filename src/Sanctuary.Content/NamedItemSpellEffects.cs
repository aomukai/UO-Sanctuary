// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Server;
using Server.Mobiles;
using Server.Spells;

namespace Sanctuary;

internal static class NamedItemSpellEffects
{
    private static readonly Lazy<Dictionary<int, CombatAbility>> _skills = new(() =>
    {
        var abilities = SkillMechanics.All.ToDictionary(skill => skill.SourceId, skill => skill.Ability);
        return BalanceCatalog.Read<int>("named-combat-proc-skills").ToDictionary(id => id,
            id => abilities.TryGetValue(id, out var ability) ? ability
                : throw new InvalidDataException("Unknown combat item skill " + id));
    });

    internal static bool Supports(int stat, int skill)
        => stat is 195 or 198 or 201 && _skills.Value.ContainsKey(skill)
            && (skill != 54 || stat == 201);

    internal static ItemExecutionMetadata Require(int skill)
    {
        if (!_skills.Value.ContainsKey(skill))
            throw new NotSupportedException("Unknown combat item skill " + skill);
        var row = ItemSkillExecution.Skill(skill);
        if (row.ItemEffect <= 0 || row.ItemTarget is < 0 or > 4 || (row.ItemTarget == 3) != (skill == 83)
            || row.ItemTargetDo != (skill == 54) || row.ItemCheckStart != (skill is 62 or 88))
            throw new InvalidDataException("Unsupported combat item skill context for " + row.Name);
        return row;
    }

    internal static bool TryTeleportLanding(PlayerMobile owner, out Point3D landing)
    {
        landing = default;
        if (!Teleportation.Ready(owner, Core.TickCount) || owner.Mounted)
            return false;

        const int radius = 6;
        int count = 0;
        for (int x = -radius; x <= radius; x++)
        for (int y = -radius; y <= radius; y++)
        {
            var point = new Point3D(owner.X + x, owner.Y + y, owner.Z);
            if ((Math.Abs(x) > 1 || Math.Abs(y) > 1) && Teleportation.Landing(owner, point)
                && !SpellHelper.IsTown(point, owner) && Random.Shared.Next(++count) == 0)
                landing = point;
        }
        return count > 0;
    }

    internal static bool Cast(PlayerMobile owner, int skill, int rank, Point3D point, Mobile target, DateTime at)
    {
        if (!_skills.Value.TryGetValue(skill, out var ability) || rank is < 1 or > 63
            || owner is not { Alive: true, Deleted: false } || owner.Map == null || owner.Map == Map.Internal
            || point.X <= 0 || point.Y <= 0 || point.X >= owner.Map.Width || point.Y >= owner.Map.Height
            || SpellHelper.IsTown(owner.Location, owner) || SpellHelper.IsTown(point, owner))
            return false;

        var values = SkillMechanics.Values(owner, ability, rank);
        switch (ability)
        {
            case CombatAbility.StaticField:
                return StaticFields.Cast(owner, owner, values);
            case CombatAbility.Blaze:
                return Blazes.ItemProc(owner, values, at);
            case CombatAbility.Nova:
            case CombatAbility.FrostNova:
                return SorceressSpellMissiles.CastRing(owner, values, itemProcAt: at);
            case CombatAbility.IceBlast:
            case CombatAbility.GlacialSpike:
            case CombatAbility.Lightning:
                var birth = new PlayerItemSpellBirth(NamedChargeSpells.CasterClass(owner).Value, owner.Location, NpcWorldAllocation.UnitSeed());
                SorceressSpellMissiles.Commit(SorceressSpellMissiles.Prepare(owner, point, values, at, item: birth));
                owner.PlaySound(SorceressVisuals.CastSound(ability));
                return true;
            case CombatAbility.ChainLightning:
                ChainLightning.CommitPlayer(ChainLightning.PreparePlayer(owner, point, values, at) with
                    { ItemClass = NamedChargeSpells.CasterClass(owner) });
                owner.PlaySound(SorceressVisuals.CastSound(ability));
                return true;
            case CombatAbility.Teleport:
                if (!Teleportation.Landing(owner, point))
                    return false;
                Teleportation.CommitTransfer(owner, point, owner.Location, owner.Map, SorceressVisuals.Teleport);
                return true;
            case CombatAbility.Meteor:
                return Meteors.Release(owner, Serial.Zero, point, values, itemProcAt: at);
            case CombatAbility.Blizzard:
                return PlayerBlizzards.Release(owner, Serial.Zero, point, values, itemProcAt: at);
            case CombatAbility.Hydra:
                return PlayerHydras.Release(owner, Serial.Zero, point, values, itemProcAt: at);
            case CombatAbility.FrozenOrb:
                return PlayerFrozenOrbs.Release(owner, Serial.Zero, point, values, itemProcAt: at);
            case CombatAbility.BonePrison:
                return target != null && BoneBarrierCasts.Release(owner, ability, target.Serial, point, values, () => true);
            case CombatAbility.BoneSpear:
            case CombatAbility.BoneSpirit:
            case CombatAbility.PoisonNova:
                return NecromancerSpellMissiles.Release(owner, point, values, target, itemProcAt: at);
            case CombatAbility.HolyBolt:
                HolyBolts.Cast(owner, point, values, itemCast: true);
                return true;
            case CombatAbility.FistOfTheHeavens:
                return HeavenFists.ItemProc(owner, target, values, at);
            case CombatAbility.Fissure:
                return DruidFissure.ItemProc(owner, point, values, at);
            case CombatAbility.Twister:
                return DruidTwister.ItemProc(owner, point, values, at);
            case CombatAbility.Tornado:
                return DruidTornado.ItemProc(owner, point, values, at);
            case CombatAbility.Volcano:
                return DruidVolcano.ItemProc(owner, point, values, at);
            case CombatAbility.RingOfFire:
                if (RingOfFireWorld.CreateItemProc(owner,values,at)==0)
                    return false;
                owner.FixedEffect(SpellEffectGraphics.RingOfFireCast,10,8);
                owner.PlaySound(SpellEffectSounds.RingOfFireCast);
                return true;
            case CombatAbility.FlameWave:
                return FlameWaveWorld.ReleasePrepared(owner,point,at,values)>0;
            case CombatAbility.MiasmaChain:
                return MiasmaChainWorld.ReleasePrepared(owner,target?.Serial??Serial.Zero,point,at,values)>0;
            case CombatAbility.Firestorm:
                return DruidFirestorm.ItemProc(owner, point, values, at);
            case CombatAbility.Fade:
                AssassinBuffs.Cast(owner, values, at);
                return true;
            default:
                if (!ClassAbilities.NecromancerCurse(ability))
                    throw new NotSupportedException("Missing combat item skill adapter for " + ability);
                return NecromancerCurseCasts.ItemCurse(owner, ability, point, rank, at);
        }
    }
}
