// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

internal static class EquipmentAuras
{
    // Derived leases are rebuilt from worn items. Keep them distinct from pet and Consume orders.
    internal const long Provider = long.MaxValue;
    internal static readonly CombatAbility[] Abilities = [CombatAbility.Warmth, CombatAbility.Prayer,
        CombatAbility.Cleansing, CombatAbility.Meditation, CombatAbility.Vigor, CombatAbility.Thorns,
        CombatAbility.BlessedAim, CombatAbility.HolyFreeze, CombatAbility.Might, CombatAbility.Conviction];

    private static readonly Dictionary<(uint, CombatAbility), (int Rank, DateTime Next)> pulses = new();
    private static DateTime nextScan;

    private static IEnumerable<RolledModifier> Effects(Mobile wearer)
    {
        foreach (var item in wearer.Items)
        {
            if (ClassGear.Slot(item) is not (GearSlot.Earrings or GearSlot.Gorget)
                || !(wearer is PlayerMobile p ? ClassGear.Active(p,item) : CompanionBuild.Worn(item))
                || ClassGear.State(item) is not { Identified:true } state) continue;
            foreach (var affix in state.Roll.Affixes)
                if (affix.Modifiers is [{ Code:"wearer-aura" } mod]) yield return mod;
        }
    }

    internal static int Warmth(PlayerMobile owner)
    {
        int learned = SorceressCombat.Passive(owner, CombatAbility.Warmth);
        int rank = Effects(owner).Where(m => m.Parameter == nameof(CombatAbility.Warmth)).Sum(m => m.Value ?? 0);
        return rank == 0 ? learned : Math.Max(learned, (int)SkillMechanics.UnsynergizedValues(
            CombatAbility.Warmth,rank,ClassStats.Level(owner)).Eval("passivecalc1"));
    }

    internal static void Tick(DateTime now)
    {
        if (now < nextScan) return;
        nextScan = now.AddMilliseconds(200);
        foreach (var connection in NetState.Instances)
        {
            if (!connection.Running || connection.Mobile is not PlayerMobile player) continue;
            Update(player,player,now);
            if (MercenaryCare.ActiveStoryCompanion(player) is { } ally && MercenaryCare.IsCompanion(player,ally))
                Update(ally,player,now);
        }
        foreach (var key in pulses.Keys.ToArray())
            if (pulses[key].Next.AddSeconds(5) < now) pulses.Remove(key);
    }

    internal static void Clear(Mobile wearer)
    {
        foreach (var ability in Abilities)
            if (pulses.Remove((wearer.Serial.Value,ability)))
                PaladinAuras.RemoveWearable(wearer,ability);
    }

    internal static void Update(Mobile wearer, PlayerMobile allegiance, DateTime now)
    {
        Dictionary<CombatAbility,int> ranks = null;
        if (wearer is { Alive:true, Deleted:false } && wearer.Map != null && wearer.Map != Map.Internal && wearer is not BaseCreature { IsDeadPet:true })
            foreach (var mod in Effects(wearer))
            {
                ranks ??= new();
                var ability = Enum.Parse<CombatAbility>(mod.Parameter);
                ranks[ability] = ranks.GetValueOrDefault(ability) + mod.Value.Value;
            }
        foreach (var ability in Abilities)
        {
            if (ability == CombatAbility.Warmth) continue;
            var key = (wearer.Serial.Value,ability);
            int rank = ranks?.GetValueOrDefault(ability) ?? 0;
            if (pulses.TryGetValue(key,out var old) && old.Rank == rank && old.Next > now
                && PaladinAuras.Effect(wearer,ability) != null) continue;
            if (old.Rank != rank) PaladinAuras.RemoveWearable(wearer,ability);
            if (rank == 0) { pulses.Remove(key); continue; }
            var values = wearer is PlayerMobile player ? SkillMechanics.Values(player,ability,rank)
                : SkillMechanics.UnsynergizedValues(ability,rank,MercenaryCare.CompanionLevel((BaseCreature)wearer) ?? 1);
            int frames = Math.Max(5,(int)values.Eval("perdelay"));
            pulses[key] = (rank,now.AddMilliseconds(frames*40));
            PaladinAuras.PulseWearable(wearer,allegiance,values,frames,now);
        }
    }
}

public static partial class PaladinAuras
{
    internal static void RemoveWearable(Mobile wearer, CombatAbility ability)
    {
        foreach (var lease in _leases.Values.Where(l => l.ProviderOrder == EquipmentAuras.Provider
            && l.ProviderOwner == wearer.Serial.Value && l.Ability == ability).ToArray())
        {
            RemoveLease((lease.Target,ability));
            if (ability == CombatAbility.Vigor && World.FindMobile((Serial)lease.Target) is { } target)
                PaladinVigor.Refresh(target);
        }
    }

    internal static void PulseWearable(Mobile wearer, PlayerMobile allegiance, SkillValues values, int frames, DateTime now)
    {
        var ability = values.Ability;
        var old = Effect(wearer,ability);
        if (old != null && (old.Rank > values.Rank || old.Rank == values.Rank
            && (old.ProviderOrder != EquipmentAuras.Provider || old.ProviderOwner != wearer.Serial.Value))
            && ability is CombatAbility.HolyFreeze or CombatAbility.Conviction) return;
        if (ability == CombatAbility.HolyFreeze)
            PaladinElements.Pulse(wearer,allegiance,ability,values,now,PaladinElements.Roll,providerOrder:EquipmentAuras.Provider);
        else if (ability == CombatAbility.Conviction)
            PaladinConviction.Pulse(wearer,allegiance,values,now,EquipmentAuras.Provider);
        else
        {
            var stats = StandardValues(ability,values,frames,true,true,now,null);
            ApplyStats(wearer,wearer,ability,values.Rank,stats,true,now,EquipmentAuras.Provider);
            if (wearer is { Alive:true, Deleted:false })
                StandardAllies(wearer,allegiance,ability,values,stats,now,EquipmentAuras.Provider);
        }
    }
}
