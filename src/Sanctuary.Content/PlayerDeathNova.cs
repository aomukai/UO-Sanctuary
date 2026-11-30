// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Spells;

namespace Sanctuary;

internal static class PlayerDeathNova
{
    internal const int SourceSkill = 48;

    private sealed record Pending(Map Map, Point3D Origin, SorceressSpellFlight[] Flights, HashSet<Serial> Targets);
    private sealed record Burst(PlayerMobile Player, Pending Prepared);
    private static readonly ConditionalWeakTable<PlayerMobile, Pending> Prepared = new();
    private static readonly Dictionary<long, Burst> Bursts = new();

    internal static void Prepare(PlayerMobile player, bool allowed)
    {
        Prepared.Remove(player);
        if (!allowed || !ClassCombat.Enabled(player) || player is not { Alive: true, Deleted: false, Map: not null }
            || player.Map == Map.Internal || SpellHelper.IsTown(player.Location,player)
            || NamedChargeSpells.CasterClass(player) is not { } casterClass)
            return;

        // Read active originals before the native death handler moves equipment.
        foreach (var item in player.Items)
        {
            if (ClassGear.State(item)?.NamedItemId != "unique/349" || !ClassGear.Active(player,item))
                continue;
            var (property, roll) = NamedGear.IntrinsicProperties(item).Single(entry => entry.Property.Code == "death-skill");
            int chance = roll.Value <= 0 ? 5 : roll.Value;
            if (Utility.Random(100) >= chance)
                return;
            int rank = ItemSkillPropertyWriter.ProcRank(property,roll,ClassGear.State(item).Roll.ItemLevel);
            var values = SkillMechanics.Values(player,CombatAbility.Nova,rank);
            var targets = SkillCombat.NearbySnapshot<BaseCreature>(player.Map,player.Location,16)
                .Where(target => ClassCombat.IsHostile(player,target)).Select(target => target.Serial).ToHashSet();
            Prepared.Add(player,new(player.Map,player.Location,
                SorceressSpellMissiles.PrepareRing(player,values,TimedEffects.Now,casterClass),targets));
            return;
        }
    }

    internal static void Release(PlayerMobile player, Container corpse)
    {
        if (!Prepared.TryGetValue(player,out var prepared))
            return;
        Prepared.Remove(player);
        if (player.Alive || player.Deleted || corpse is not Corpse { Deleted:false } body || body.Owner != player
            || body.Map != prepared.Map || body.Location != prepared.Origin || player.Map != prepared.Map)
            return;

        long cast = SorceressSpellMissiles.CommitDeathNova(player,prepared.Flights,prepared.Origin,TimedEffects.Now);
        Bursts.Add(cast,new(player,prepared));
        Timer.StartTimer(TimeSpan.FromMilliseconds((SorceressSpellMissiles.NovaFrames + 2) * 40), () => Bursts.Remove(cast));
    }

    // Ghosts cannot initiate harm. The burst can finish against monsters
    // authorized while the wearer was alive. The short-lived grant is transient.
    internal static PlayerMobile Owner(SorceressSpellFlight flight) =>
        Bursts.TryGetValue(flight.Cast,out var burst) && burst.Player is { Alive:false, Deleted:false } player
        && player.Serial.Value == flight.Owner && player.Map == burst.Prepared.Map
        && NamedChargeSpells.CasterClass(player) == flight.PlayerItemClass ? player : null;

    internal static bool CanHit(long cast,PlayerMobile owner,Mobile target) => Bursts.TryGetValue(cast,out var burst)
        && burst.Prepared.Targets.Contains(target.Serial) && ClassCombat.HostileMonster(owner,target);
}
