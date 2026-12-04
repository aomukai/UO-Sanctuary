// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Runtime.CompilerServices;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Spells;

namespace Sanctuary;

internal static class NinjaHighCombat
{
    internal const int LinkRange = 8;
    private sealed record HealthLink(NinjaHighEncounter Guardian, EncounterCreature Ally);
    private sealed class RootState { internal DateTime Until; }
    private static readonly ConditionalWeakTable<EncounterCreature, HealthLink> _links = new();
    private static readonly ConditionalWeakTable<Mobile, RootState> _roots = new();
    private static readonly int[] _retreatDistances = [10, 8, 6, 4, 2, 1];
    private static readonly int[] _awayTurns = [0, -1, 1, -2, 2, -3, 3, 4];

    internal static void EquipOutfit(Mobile ninja, int hue)
    {
        ninja.Female = Utility.RandomBool();
        ninja.Body = ninja.Female ? 0x191 : 0x190;
        ninja.Hue = Race.Human.RandomSkinHue();
        ninja.AddItem(RoninLowEncounter.Costume(0x278F, hue)); // Cloth ninja hood
        ninja.AddItem(RoninLowEncounter.Costume(0x2793, hue)); // Leather ninja jacket
        ninja.AddItem(RoninLowEncounter.Costume(0x2791, hue)); // Leather ninja pants
        ninja.AddItem(new NinjaTabi(hue) { Movable = false });
    }

    internal static void ThrowSmoke(EncounterCreature ninja)
    {
        ninja.FixedParticles(0x3709, 1, 30, 9904, 1108, 6, EffectLayer.RightFoot);
        ninja.PlaySound(0x22F);
        NpcUoTransientEffects.Hide(ninja);
        ninja.Hidden = true;
    }

    internal static bool Rooted(Mobile target) => _roots.TryGetValue(target, out var state) && state.Until > TimedEffects.Now;

    internal static void ShurikenRoot(Mobile target)
    {
        _roots.GetOrCreateValue(target).Until = TimedEffects.Now.AddSeconds(3);
        if (target is BaseCreature creature)
            creature.AIObject?.ClearMoveIntent();
        target.FixedEffect(0x376A, 10, 30);
    }

    internal static Point3D? FindRetreat(EncounterCreature ninja, Mobile foe)
    {
        var origin = ninja.Location;
        var threat = foe is { Deleted: false } && foe.Map == ninja.Map ? foe.Location : origin;
        int toward = threat != origin ? (int)ninja.GetDirectionTo(threat) : (int)ninja.Direction;
        int originalDistance = Distance(origin, threat);
        foreach (int distance in _retreatDistances)
        {
            foreach (int turn in _awayTurns)
            {
                var tile = origin;
                var direction = (Direction)((toward + 4 + turn) & 7);
                for (int step = 0; step < distance; step++)
                    Server.Movement.Movement.Offset(direction, ref tile);

                if (Distance(tile, threat) > originalDistance && TryFit(ninja, tile.X, tile.Y, out var spot)
                    && (StraightRoute(ninja, direction, distance, spot) || new MovementPath(ninja, spot).Success))
                    return spot;
            }
        }
        return null;
    }

    private static bool StraightRoute(EncounterCreature ninja, Direction direction, int distance, Point3D goal)
    {
        var current = ninja.Location;
        for (int step = 0; step < distance; step++)
        {
            if (!Server.Movement.Movement.CheckMovement(ninja, ninja.Map, current, direction, out int nextZ))
                return false;
            Server.Movement.Movement.Offset(direction, ref current);
            current.Z = nextZ;
        }
        return current == goal;
    }

    private static int Distance(Point3D first, Point3D second) => Math.Max(Math.Abs(first.X - second.X), Math.Abs(first.Y - second.Y));

    internal static bool TryFit(EncounterCreature ninja, int x, int y, out Point3D spot)
    {
        spot = default;
        var map = ninja.Map;
        int startZ = ninja.Z;
        if (map == null || map == Map.Internal || !map.CanSpawnMobile(x, y, startZ, startZ, false, false, out int z)
            && !map.CanSpawnMobile(x, y, startZ - 6, startZ + 6, false, false, out z))
            return false;
        spot = new(x, y, z);
        return (ninja.Home == Point3D.Zero || Utility.InRange(ninja.Home, spot, ninja.HomeLeashRadius))
            && !ninja.RepelledByRefuge(spot) && !SpellHelper.IsTown(spot, ninja);
    }

    internal static EncounterCreature NearestNinja(EncounterCreature source, int range, Func<EncounterCreature, bool> permitted)
    {
        if (source.Map is not { } map || map == Map.Internal)
            return null;

        EncounterCreature closest = null;
        double best = double.MaxValue;
        foreach (var ally in map.GetMobilesInRange<EncounterCreature>(source.Location, range))
        {
            if (ally == source || !IsAlly(source, ally) || !permitted(ally))
                continue;
            double distance = source.GetDistanceToSqrt(ally);
            if (distance < best || distance == best && ally.Serial.Value < closest.Serial.Value)
            {
                closest = ally;
                best = distance;
            }
        }
        return closest;
    }

    private static bool IsAlly(EncounterCreature source, EncounterCreature ally) =>
        ally is NinjaLowEncounter or NinjaHighEncounter && ally is { Alive: true, Deleted: false, Controlled: false, Summoned: false }
        && Math.Abs(ally.Z - source.Z) < 16 && source.IsFriend(ally);

    private static bool ValidLink(NinjaHighEncounter guardian, EncounterCreature ally) =>
        guardian is { Alive: true, Deleted: false, Controlled: false, Summoned: false } && guardian.Map is { } map && map != Map.Internal
        && !NinjaEmergencyEscape.Active(guardian) && !NinjaEmergencyEscape.Active(ally)
        && ally.Map == map && guardian.CanBeDamaged() && ally.CanBeDamaged() && IsAlly(guardian, ally)
        && guardian.InRange(ally, LinkRange) && guardian.InLOS(ally);

    internal static void RefreshLink(NinjaHighEncounter guardian)
    {
        if (LinkedPartner(guardian) != null)
            return;

        var ally = NearestNinja(guardian, LinkRange, candidate => ValidLink(guardian, candidate) && LinkedPartner(candidate) == null);
        if (ally == null)
            return;

        var link = new HealthLink(guardian, ally);
        _links.Add(guardian, link);
        _links.Add(ally, link);
    }

    internal static EncounterCreature LinkedPartner(Mobile target)
    {
        if (target is not (NinjaLowEncounter or NinjaHighEncounter) || target is not EncounterCreature ninja
            || !_links.TryGetValue(ninja, out var link))
            return null;
        if (ValidLink(link.Guardian, link.Ally))
            return ninja == link.Guardian ? link.Ally : link.Guardian;

        Unlink(ninja);
        return null;
    }

    internal static void Unlink(EncounterCreature ninja)
    {
        if (_links.TryGetValue(ninja, out var link))
        {
            _links.Remove(link.Guardian);
            _links.Remove(link.Ally);
        }
    }
}
