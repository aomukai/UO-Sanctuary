// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

public static class BeastFeeding
{
    private const long Interval = 30_000;
    private static readonly Type[] _meat = [typeof(RawRibs), typeof(RawBird), typeof(RawLambLeg), typeof(RawChickenLeg)];
    private sealed record Feeding(long Due, bool Nervous);
    private static readonly Dictionary<(BaseCreature Beast, PlayerMobile Owner), Feeding> _feedings = new();

    public static void Initialize() => Timer.StartTimer(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), Observe);

    internal static bool NeedsMeat(BaseCreature beast, Mobile tamer) => beast is BaseMount && MountTaming.Supported(beast)
        && (beast.CanAngerOnTame || beast.SubdueBeforeTame || beast.FightMode is FightMode.Closest
            or FightMode.Weakest or FightMode.Strongest || beast.AlwaysMurderer
            || beast.FightMode == FightMode.Evil && tamer.Karma < 0);

    private static bool Trained(PlayerMobile owner) => owner.Alive && owner.Skills.AnimalTaming.Base >= 100
        && YewStory.Has(owner, YewProgress.BeastFeeding);

    private static bool InReach(PlayerMobile owner, BaseCreature beast) => !beast.Deleted && beast.Alive && beast.Tamable
        && !beast.Controlled && !beast.Summoned && !beast.IsStabled && owner.Map != Map.Internal && owner.Map == beast.Map
        && beast.InRange(owner, beast.RangePerception) && beast.CanSee(owner) && beast.InLOS(owner)
        && owner.Combatant != beast;

    internal static bool Calm(Mobile tamer, BaseCreature beast) => tamer is PlayerMobile owner
        && NeedsMeat(beast, owner) && Trained(owner) && InReach(owner, beast) && Feed(owner, beast, Core.TickCount);

    internal static bool PeacefulPair(Mobile actor, Mobile target)
    {
        if (actor is BaseMount { Controlled: false, Summoned: false } wild)
            return Calm(target is BaseCreature follower ? follower.GetMaster() : target, wild);
        return actor is BaseCreature pet && pet.GetMaster() is PlayerMobile tamer && target is BaseCreature animal
            && Calm(tamer, animal);
    }

    private static void Observe()
    {
        foreach (var key in _feedings.Keys.ToArray())
            if (key.Owner.NetState?.Running != true || !Trained(key.Owner) || !InReach(key.Owner, key.Beast))
                _feedings.Remove(key);
        foreach (var client in NetState.Instances)
            if (client.Mobile is PlayerMobile owner && Trained(owner) && owner.Map is { } map && map != Map.Internal)
                foreach (var beast in map.GetMobilesInRange<BaseMount>(owner.Location, Core.GlobalMaxUpdateRange))
                    if (NeedsMeat(beast, owner) && InReach(owner, beast))
                        Feed(owner, beast, Core.TickCount);
    }

    internal static bool Feed(PlayerMobile owner, BaseCreature beast, long now)
    {
        var key = (beast, owner);
        _feedings.TryGetValue(key, out var feeding);
        if (feeding != null && now < feeding.Due)
            return true;
        if (owner.Backpack is { } pack)
            foreach (var type in _meat)
                if (pack.ConsumeTotal(type, 1))
                {
                    _feedings[key] = new(now + Interval, false);
                    owner.SendMessage($"You feed a piece of raw meat to {beast.Name}. You have {pack.GetAmount(_meat)} left.");
                    if (beast.Combatant == owner || beast.Combatant is BaseCreature pet && pet.GetMaster() == owner)
                        beast.Combatant = null;
                    if (beast.FocusMob == owner || beast.FocusMob is BaseCreature focus && focus.GetMaster() == owner)
                        beast.FocusMob = null;
                    return true;
                }
        if (feeding is { Nervous: false })
        {
            _feedings[key] = new(now + Interval, true);
            owner.SendMessage($"You are out of raw meat. {beast.Name} is getting nervous. You have thirty seconds to back away.");
            return true;
        }
        _feedings.Remove(key);
        return false;
    }
}
