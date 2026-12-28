using System;
using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Engines.Spawners;
using Server.Logging;
using Server.Mobiles;
using Server.Regions;

namespace Sanctuary.Integration;

public static class WildlifeChecks
{
    private static readonly ILogger _logger = LogFactory.GetLogger(typeof(WildlifeChecks));
    private static readonly HashSet<string> _prey = new(StringComparer.Ordinal)
    {
        "Bird", "Boar", "Bull", "Cat", "Chicken", "Cow", "Crane", "Dog", "Goat", "GreatHart",
        "Hind", "Horse", "JackRabbit", "Llama", "Pig", "Rabbit", "Rat", "Sheep", "TropicalBird"
    };

    public static void Configure()
    {
        Register("moving-fire-check", MovementChecks.Ranged);
        Register("grey-check", GreyCombat);
        Register("wildlife-check", Survey);
        Register("wildlife-migration-check", Migration);
        Register("jhelom-pens-check", CheckPens);
    }

    private static void Register(string name, Action check) =>
        ConsoleInputHandler.RegisterCommand(name, "Check the disposable Trammel wildlife population", _ =>
            Core.LoopContext.Post(() =>
            {
                try { check(); _logger.Information("{Command}: passed", name); }
                catch (Exception e) { _logger.Error(e, "{Command}: failed", name); }
            }));

    private static void GreyCombat()
    {
        var point = CombatPractice.FindFloor(Map.Trammel, 1382, 1495);
        foreach (var kind in new[] { DiabloClass.Amazon, DiabloClass.Barbarian })
        foreach (var target in new BaseCreature[] { new Rabbit(), new SolenEncounter("Beetle") })
        {
            var player = new PlayerMobile { Player = true, Body = 0x190, Str = 100 };
            var other = new Rabbit();
            try
            {
                ClassCreation.Profiles.Assign(player, kind);
                foreach (var mob in new Mobile[] { player, target, other })
                    mob.MoveToWorld(point, Map.Trammel);
                var dagger = new Server.Items.Dagger();
                ClassGear.Profiles.MarkStarter(dagger);
                player.EquipItem(dagger);
                using var random = new CombatRandom();
                var hp = target.Hits;
                if (ClassCombat.IsHostile(player, target) || !ClassCombat.Begin(player, target))
                    throw new Exception($"Selection failed for {kind} against {target}");
                CombatTestActions.Step(player, Core.TickCount);
                if (target.Hits >= hp || ClassCombat.IsHostile(player, other))
                    throw new Exception($"Damage or bystander check failed for {kind} against {target} hp={hp}->{target.Hits} other={ClassCombat.IsHostile(player, other)} active={ClassCombat.IsHostile(player,target)} left={ClassCombat.For(player).Left}");
            }
            finally { player.Delete(); target.Delete(); other.Delete(); }
        }
    }

    private static void Survey()
    {
        var map = Map.Trammel;
        var sites = World.Items.Values.OfType<BaseSpawner>()
            .Where(s => s.Map == map && s.Name?.EndsWith("Wildlife", StringComparison.Ordinal) == true).ToArray();
        var animals = sites.SelectMany(s => s.Spawned.Keys.OfType<BaseCreature>())
            .Where(m => m.Alive && !m.Controlled && !m.IsStabled && m.Map == map).ToArray();
        var prey = animals.Where(m => _prey.Contains(m.GetType().Name)).ToArray();
        var predators = World.Mobiles.Values.OfType<BaseCreature>().Where(m => m.Map == map && m.Alive &&
            !m.Controlled && !m.IsStabled && !m.Summoned && m.GetType().Assembly == typeof(Cow).Assembly &&
            m.GetType().Name is "BlackBear" or "BrownBear" or "GrizzlyBear" or "PolarBear" or "GreyWolf" or "TimberWolf"
                or "WhiteWolf" or "DireWolf" or "Alligator" or "Snake" or "Cougar" or "Panther" or "SnowLeopard")
            .GroupBy(m => $"{m.GetType().Name}/{(m.Spawner as Item)?.Name ?? "untracked"}")
            .Select(group => $"{group.Key} ({group.Count()})");
        _logger.Information("Native predators elsewhere on Trammel: {Groups}", string.Join(", ", predators));
        var distances = new List<int>();
        // Independent sample grid and offsets. Measure distance to live animals, including gaps across cell edges.
        for (int x = 21; x < 5120; x += 47)
        for (int y = 19; y < 4096; y += 47)
        {
            var land = TileData.LandTable[map.Tiles.GetLandTile(x, y).ID];
            if ((land.Flags & (TileFlag.Impassable | TileFlag.Wet)) != 0 ||
                land.Name is not ("grass" or "dirt" or "forest" or "jungle" or "snow" or "sand" or "furrows" or "leaves"))
                continue;
            var p = new Point3D(x, y, map.GetAverageZ(x, y));
            var region = Region.Find(p, map);
            if (region.IsPartOf<GuardedRegion, DungeonRegion>() || region.IsPartOf<HouseRegion>()
                || !region.AllowSpawn() || !map.CanFit(p, 16, checkMobiles: false))
                continue;
            distances.Add(prey.Min(m => Math.Max(Math.Abs(x - m.X), Math.Abs(y - m.Y))));
        }
        distances.Sort();
        int p95 = distances[distances.Count * 95 / 100];
        _logger.Information("Wildlife survey: {Sites} sites, {Prey} live prey, {Predators} other wildlife, {Samples} wilderness samples, median {Median} tiles, P95 {P95} tiles, maximum {Maximum} tiles",
            sites.Length, prey.Length, animals.Length - prey.Length, distances.Count, distances[distances.Count / 2], p95, distances[^1]);
        GearDropChecks.Require(sites.Select(site => site.Guid).Distinct().Count() == sites.Length, "Duplicated wildlife site");
        GearDropChecks.Require(sites.All(site => site.Entries.All(e => _prey.Contains(e.SpawnedName))) && animals.Length == prey.Length,
            "Stock predator still in ambient wildlife");
        GearDropChecks.Require(prey.All(m => MobileNameColours.Classify(null, m) == MobileNameStyle.Neutral
            && CreatureProfiles.Experience(m) == 0), "Ambient prey classified as hostile or eligible for kill rewards");
        GearDropChecks.Require(new[] { "Hind", "GreatHart", "Bird", "Cow", "Bull" }.All(name => prey.Any(m => m.GetType().Name == name)),
            "A requested prey species is missing from the live world");
        GearDropChecks.Require(distances.Count > 1000 && p95 <= 64, "More than 5% of sampled wilderness has no prey within 64 tiles");
    }

    private static void CheckPens()
    {
        foreach (var point in new[] { new Point3D(1183, 3607, 0), new Point3D(1127, 3583, 0) })
        {
            var site = World.Items.Values.OfType<BaseSpawner>().Single(s => s.Map == Map.Trammel
                && s.Location == point && s.Name == "Britannia Wildlife");
            void CheckHerd()
            {
                var herd = site.Spawned.Keys.OfType<BaseCreature>().ToArray();
                GearDropChecks.Require(site.Running && site.Count == 5 && site.Entries.Count == 2
                    && herd.Count(m => m is Bull) == 4 && herd.Count(m => m is Cow) == 1
                    && herd.All(m => m.Tamable && !m.Controlled && m.InRange(point, 15)
                        && Utility.InRange(m.Home, point, 15 - m.RangeHome)
                        && MobileNameColours.Classify(null, m) == MobileNameStyle.Neutral),
                    $"Incorrect cattle or roaming range in the Jhelom pen at {point}");
            }
            CheckHerd();
            var cow = site.Spawned.Keys.OfType<Cow>().Single();
            var bull = site.Spawned.Keys.OfType<Bull>().First();
            bull.Delete();
            site.OnTick();
            CheckHerd();
            var before = site.Spawned.Keys.ToHashSet();
            BritanniaWildlife.Install();
            GearDropChecks.Require(before.SetEquals(site.Spawned.Keys) && !cow.Deleted,
                "A repeat install replaced the established herd");
        }
    }

    private static void Migration()
    {
        var site = World.Items.Values.OfType<BaseSpawner>().First(s => s.Name == "Britannia Wildlife" && s.IsFull);
        var kept = site.Spawned.Keys.OfType<BaseCreature>().First();
        var owner = new PlayerMobile();
        var entry = site.AddEntry("TimberWolf", amount: 2, dotimer: false);
        site.Count += 2;
        try
        {
            GearDropChecks.Require(site.Spawn(entry, out _) && site.Spawn(entry, out _), "Could not set up old predator spawner");
            var wolves = entry.Spawned.Cast<TimberWolf>().ToArray();
            wolves[0].SetControlMaster(owner);
            BritanniaWildlife.Install();
            GearDropChecks.Require(!wolves[0].Deleted && wolves[0].ControlMaster == owner && wolves[1].Deleted
                && !kept.Deleted && site.Entries.All(e => e.SpawnedName != "TimberWolf"), "Migration lost a pet or prey, or left a wild predator");
            wolves[0].Delete();
        }
        finally { owner.Delete(); }
    }
}
