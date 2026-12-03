// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Server;
using Server.Engines.Spawners;
using Server.Logging;
using Server.Mobiles;
using Server.Regions;

namespace Sanctuary;

public static class BritanniaWildlife
{
    private const string StockName = "Britannia Wildlife";
    private const string MeadowName = "Britannia Countryside Wildlife";
    private const int CellSize = 64;
    private const int MainlandWidth = 5120; // The remaining Trammel columns contain dungeon maps.
    private const int MainlandHeight = 4096;
    // Stock livestock spawners inside the two fenced paddocks on Jhelom's northern island.
    private static readonly Guid _eastPen = new("2ac8567f-97e0-4553-aefd-04404e6fa403");
    private static readonly Guid _westPen = new("b058d9e8-aa3b-4410-a984-736338f185e5");
    private static bool IsJhelomPen(Guid id) => id == _eastPen || id == _westPen;

    private const string NeutralCow = "FightMode Aggressor";
    private static readonly ILogger _logger = LogFactory.GetLogger(typeof(BritanniaWildlife));
    private static readonly HashSet<string> _prey = new(StringComparer.OrdinalIgnoreCase)
    {
        "Bird", "Boar", "Bull", "Cat", "Chicken", "Cow", "Dog", "Goat", "GreatHart",
        "Hind", "Horse", "JackRabbit", "Llama", "Pig", "Rabbit", "Rat", "Sheep"
    };
    private static readonly HashSet<string> _retired = new(StringComparer.OrdinalIgnoreCase)
    {
        "Alligator", "BlackBear", "BrownBear", "Cougar", "Eagle", "GreyWolf", "GrizzlyBear",
        "Panther", "PolarBear", "Snake", "TimberWolf"
    };
    private static readonly string[] _grass = ["Rabbit", "Hind", "GreatHart", "Bird", "Sheep", "Goat"];
    private static readonly string[] _forest = ["Hind", "GreatHart", "Rabbit", "Bird", "Boar"];
    private static readonly string[] _farm = ["Cow", "Bull", "Chicken", "Pig", "Sheep"];
    private static readonly string[] _jungle = ["TropicalBird", "Crane", "Boar"];
    private static readonly string[] _snow = ["Rabbit", "JackRabbit"];
    private static readonly string[] _sand = ["Bird", "JackRabbit"];

    public static void Configure() => EventSink.ServerStarted += Install;

    internal static bool IsNeutralAnimal(BaseCreature creature) =>
        creature.GetType().Assembly == typeof(Cow).Assembly
        && (creature.Body.IsAnimal || creature.AI == AIType.AI_Animal)
        && MobileNameColours.Classify(null, creature) == MobileNameStyle.Neutral;

    internal static void Install()
    {
        var stock = Definitions().ToArray();
        var known = stock.ToDictionary(site => site.Guid);
        var occupied = stock.Select(site => Cell(site.Location)).ToHashSet();
        foreach (var site in GraveyardPopulation.ReadSpawners("new-haven-encounters.json"))
            if (site.Name.EndsWith("Wildlife", StringComparison.Ordinal))
                occupied.Add(Cell(site.Location));
        var installed = new HashSet<Guid>();
        int migrated = 0;
        foreach (var spawner in World.Items.Values.OfType<BaseSpawner>().Where(s => s.Map == Map.Trammel).ToArray())
        {
            if (spawner.Name == StockName && known.TryGetValue(spawner.Guid, out var site))
            {
                installed.Add(spawner.Guid);
                if (UpdateStock(spawner, site))
                    migrated++;
            }
            else if (spawner.Name == MeadowName)
            {
                installed.Add(spawner.Guid);
                occupied.Add(Cell(spawner.Location));
            }
            else if (spawner.Name?.EndsWith("Wildlife", StringComparison.Ordinal) == true)
                occupied.Add(Cell(spawner.Location));
        }

        var missing = stock.Concat(Countryside(occupied)).Where(site => !installed.Contains(site.Guid));
        var polarBearSite = new SpawnerDataDto
        {
            Guid = new Guid("9652cfee-774f-49ac-a59a-e99d639866cd"), Name = "Dagger Isle Polar Bears",
            Map = Map.Trammel, Location = new Point3D(3963, 508, 0), Count = 1, HomeRange = 12, WalkingRange = 18,
            MinDelay = TimeSpan.FromMinutes(15), MaxDelay = TimeSpan.FromMinutes(20),
            Entries = [new SpawnerEntry("PolarBear", spawnedMaxCount: 1)]
        };
        int created = GraveyardPopulation.InstallSpawners(missing.Append(polarBearSite));
        _logger.Information("Britannia wildlife: installed {Count} prey spawners and updated {Migrated} stock sites", created, migrated);
    }

    private static bool UpdateStock(BaseSpawner spawner, SpawnerDataDto site)
    {
        bool pen = IsJhelomPen(spawner.Guid);
        bool changed = false;
        foreach (var entry in spawner.Entries.ToArray())
        {
            if ((_retired.Contains(entry.SpawnedName) || pen && entry.SpawnedName is ("Chicken" or "Sheep"))
                && string.IsNullOrEmpty(entry.Parameters) && string.IsNullOrEmpty(entry.Properties))
            {
                // RemoveEntry defrags tamed/stabled animals before deleting the wild spawns.
                spawner.RemoveEntry(entry);
                changed = true;
            }
            else if (entry.SpawnedName == "Cow" && string.IsNullOrEmpty(entry.Properties))
            {
                entry.Properties = NeutralCow;
                foreach (var cow in entry.Spawned.OfType<Cow>().Where(cow => !cow.Controlled && !cow.IsStabled))
                    cow.FightMode = FightMode.Aggressor;
                changed = true;
            }
        }
        if (spawner.Entries.Count == 0 || pen)
        {
            foreach (var desired in site.Entries)
            {
                var entry = spawner.Entries.FirstOrDefault(e => e.SpawnedName == desired.SpawnedName);
                if (entry == null)
                {
                    spawner.AddEntry(desired.SpawnedName, desired.SpawnedProbability, desired.SpawnedMaxCount, properties: desired.Properties);
                    changed = true;
                }
                else if (entry.SpawnedMaxCount != desired.SpawnedMaxCount)
                {
                    entry.SpawnedMaxCount = desired.SpawnedMaxCount;
                    foreach (var extra in entry.Spawned.OfType<BaseCreature>()
                                 .Where(m => m.Spawner == spawner && !m.Controlled && !m.IsStabled && !m.IsBonded)
                                 .Skip(desired.SpawnedMaxCount).ToArray())
                        extra.Delete();
                    changed = true;
                }
            }
        }
        if (spawner.Count != site.Count)
        {
            spawner.Count = site.Count;
            changed = true;
        }
        if (!changed || !spawner.Running)
            return changed;

        spawner.Defrag();
        foreach (var surplus in spawner.Spawned.Keys.OfType<BaseCreature>()
                     .Where(mob => mob.Spawner == spawner && !mob.Controlled && !mob.IsStabled && !mob.IsBonded)
                     .Skip(site.Count).ToArray())
            surplus.Delete();
        int vacancies = site.Count - spawner.Spawned.Count;
        for (int i = 0; i < vacancies; i++)
            spawner.Spawn();
        return true;
    }

    internal static IEnumerable<SpawnerDataDto> Definitions()
    {
        string root = Path.Join(Core.BaseDirectory, "Data", "Spawns");
        foreach (string layer in new[] { "shared", Core.Expansion >= Expansion.SA ? "post-uoml" : "uoml" })
        foreach (string file in new[] { "WildLife.json", "TownsLife.json", "Outdoors.json" })
        {
            string path = Path.Join(root, layer, "trammel", file);
            var spawners = JsonSerializer.Deserialize<SpawnerDto[]>(File.ReadAllText(path), SpawnerJsonSerializer.Options);
            foreach (var definition in spawners.OfType<SpawnerDataDto>())
            {
                if (definition.Map != Map.Trammel || !BritanniaWorld.Include(definition.Location))
                    continue;

                if (IsJhelomPen(definition.Guid))
                {
                    yield return definition with
                    {
                        Name = StockName, Count = 5,
                        Entries = [new SpawnerEntry("Bull", spawnedMaxCount: 4), new SpawnerEntry("Cow", properties: NeutralCow)]
                    };
                    continue;
                }

                var entries = definition.Entries.Where(entry => entry.Enabled && string.IsNullOrWhiteSpace(entry.Parameters)
                    && string.IsNullOrWhiteSpace(entry.Properties)).ToArray();
                var prey = entries.Where(entry => _prey.Contains(entry.SpawnedName)).ToList();
                if (prey.Count == 0)
                {
                    if (!entries.Any(entry => _retired.Contains(entry.SpawnedName)))
                        continue;
                    string species = entries.Any(entry => entry.SpawnedName == "Alligator") ? "Crane" : "Rabbit";
                    prey.Add(new SpawnerEntry(species, spawnedMaxCount: 2));
                }
                foreach (var entry in prey.Where(entry => entry.SpawnedName == "Cow"))
                    entry.Properties = NeutralCow;
                yield return definition with
                {
                    Name = StockName, Count = Math.Min(4, Math.Min(definition.Count, prey.Sum(entry => entry.SpawnedMaxCount))), Entries = prey
                };
            }
        }
    }

    private static (int, int) Cell(Point3D location) => (location.X / CellSize, location.Y / CellSize);

    private static IEnumerable<SpawnerDataDto> Countryside(HashSet<(int, int)> occupied)
    {
        var map = Map.Trammel;
        for (int x = 0; x < MainlandWidth; x += CellSize)
        for (int y = 0; y < MainlandHeight; y += CellSize)
        {
            int col = x / CellSize, row = y / CellSize;
            if (occupied.Contains((col, row)))
                continue;
            // Sample sixteen different ground tiles per cell so islands and narrow shores are included.
            int seed = col * 31 + row * 17;
            for (int i = 0; i < 16; i++)
            {
                int slot = (seed + i * 7) % 16;
                var p = new Point3D(x + 8 + slot % 4 * 16, y + 8 + slot / 4 * 16, 0);
                var land = TileData.LandTable[map.Tiles.GetLandTile(p.X, p.Y).ID];
                string[] species = land.Name switch
                {
                    "grass" or "dirt" => _grass,
                    "forest" or "leaves" => _forest,
                    "furrows" => _farm,
                    "jungle" => _jungle,
                    "snow" => _snow,
                    "sand" => _sand,
                    _ => null
                };
                if (species == null || (land.Flags & (TileFlag.Wet | TileFlag.Impassable)) != 0)
                    continue;
                p = new Point3D(p.X, p.Y, map.GetAverageZ(p.X, p.Y));
                var region = Region.Find(p, map);
                if (region.IsPartOf<GuardedRegion, DungeonRegion>() || region.IsPartOf<HouseRegion>()
                    || !region.AllowSpawn() || !map.CanFit(p, 16, checkMobiles: false)
                    || HasRoof(map, p))
                    continue;
                string first = species[seed % species.Length], second = species[(seed + 1) % species.Length];
                yield return new SpawnerDataDto
                {
                    Guid = new Guid(0x75A9CB43, (short)col, (short)row, 0x84, 0xD3, 0x24, 0xD5, 0x4B, 0x68, 0xBC, 0x62),
                    Name = MeadowName, Map = map, Location = p, Count = 2, HomeRange = 6, WalkingRange = 12,
                    MinDelay = TimeSpan.FromMinutes(2), MaxDelay = TimeSpan.FromMinutes(4),
                    Entries = [new SpawnerEntry(first, properties: first == "Cow" ? NeutralCow : null),
                               new SpawnerEntry(second, properties: second == "Cow" ? NeutralCow : null)]
                };
                break;
            }
        }
    }

    private static bool HasRoof(Map map, Point3D p)
    {
        foreach (var tile in map.Tiles.GetStaticTiles(p.X, p.Y))
            if (TileData.ItemTable[tile.ID].Roof && tile.Z >= p.Z)
                return true;
        return false;
    }
}
