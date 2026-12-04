// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server;
using Server.Engines.Spawners;
using Server.Mobiles;
using Server.Regions;

namespace Sanctuary;

internal static class TokunoSpawnLightning
{
    private const int FirstLevel = 65;
    private const int LastLevel = 86;

    internal static int Outdoor(int level)
    {
        const int span = LastLevel - FirstLevel;
        int offset = Math.Clamp(level, FirstLevel, LastLevel) - FirstLevel;
        return 75 + (20 * offset + span / 2) / span;
    }

    internal static int[] AdjustOutdoor(int[] resistances, int level, bool dungeon = false)
    {
        if (!dungeon)
            resistances[3] = Math.Max(resistances[3], Outdoor(level));
        return resistances;
    }

    internal static int Minimum(BaseCreature creature, int level = FirstLevel)
    {
        if (!Wild(creature))
            return 0;

        var spawner = creature.Spawner as BaseSpawner;
        var map = spawner?.Map ?? creature.Map;
        if (map == Map.Tokuno)
            return Outdoor(level);

        // Legacy dungeon posts are identified by their spawn point. A resident
        // keeps the post's resistance even when it moves away from it.
        if (map == Map.Malas && spawner?.Region.GetRegion<DungeonRegion>() is { } dungeon
            && dungeon.Name is "The Citadel" or "Fan Dancer's Dojo" or "Yomotsu Mines")
            return 100;

        return 0;
    }

    private static bool Wild(BaseCreature creature) => creature is
        { Alive: true, Deleted: false, Controlled: false, Summoned: false, IsInvulnerable: false, FightMode: not FightMode.None }
        and not (BaseVendor or BaseHire or IScriptedSpeaker);

    internal static int EnergyResistance(BaseCreature creature)
    {
        int current = creature.EnergyResistance;
        if (creature.BaseEnergyResistance >= 100 || Minimum(creature) == 0)
            return current;

        int minimum = Minimum(creature, CreatureProfiles.Level(creature));
        return current + Math.Max(0, minimum - creature.BaseEnergyResistance);
    }

    public static void Configure()
    {
        BaseSpawner.ResidentSpawned += (_, mobile) => Apply(mobile);
        EventSink.ServerStarted += () => Timer.DelayCall(TimeSpan.Zero, () =>
        {
            foreach (var mobile in World.Mobiles.Values)
                Apply(mobile);
        });
    }

    internal static void ApplyOutdoor(BaseCreature creature, Map destination)
    {
        if (destination == Map.Tokuno && Wild(creature))
            ApplyMinimum(creature, Outdoor(CreatureProfiles.Level(creature)));
    }

    private static void Apply(Mobile mobile)
    {
        if (mobile is not BaseCreature { Alive: true, Deleted: false } creature || Minimum(creature) == 0)
            return;

        ApplyMinimum(creature, Minimum(creature, CreatureProfiles.Level(creature)));
    }

    private static void ApplyMinimum(BaseCreature creature, int minimum)
    {
        if (creature.BaseEnergyResistance < minimum)
        {
            creature.SetResistance(ResistanceType.Energy, minimum);
            creature.InvalidateProperties();
        }
    }
}
