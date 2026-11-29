// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using ModernUO.Serialization;
using Server;
using Server.Engines.Spawners;
using Server.Items;

namespace Sanctuary;

[SerializationGenerator(0)]
public partial class SolenLow : Spawner
{
    [Constructible]
    public SolenLow() : base(1, TimeSpan.FromSeconds(75), TimeSpan.FromMinutes(2)) =>
        SolenHivePopulation.ConfigureSpawner(this, "SolenLow",
            (SolenRole.RedWorker, 20), (SolenRole.RedWarrior, 20), (SolenRole.BlackWorker, 20),
            (SolenRole.BlackWarrior, 20), (SolenRole.Beetle, 10), (SolenRole.GiantSpider, 10));
}

[SerializationGenerator(0)]
public partial class SolenHigh : Spawner
{
    [Constructible]
    public SolenHigh() : base(1, TimeSpan.FromSeconds(75), TimeSpan.FromMinutes(2)) =>
        SolenHivePopulation.ConfigureSpawner(this, "SolenHigh",
            (SolenRole.RedInfiltrator, 45), (SolenRole.BlackInfiltrator, 45), (SolenRole.DreadSpider, 10));
}

[SerializationGenerator(0)]
public partial class SolenSpiderling : Spawner
{
    [Constructible]
    public SolenSpiderling() : base(1, TimeSpan.FromSeconds(75), TimeSpan.FromMinutes(2)) =>
        SolenHivePopulation.ConfigureSpawner(this, "SolenSpiderling", (SolenRole.Spiderling, 100));
}

internal static class SolenHivePopulation
{
    // The stock Solen Hive places ant lions on these sand-pool floors.
    internal static readonly Point3D[] SandPools =
        [new(5884, 1920, -15), new(5887, 1840, -18), new(5665, 1868, 11), new(5782, 2021, -11), new(5707, 1843, -15)];

    public static void Initialize()
    {
        SkillDamageEvents.BeforeDirectDamage += SolenEncounter.OnDirectHit;
        EventSink.ServerStarted += Install;
    }

    internal static void ConfigureSpawner(Spawner spawner, string name, params (SolenRole Role, int Weight)[] pool)
    {
        spawner.Name = name;
        spawner.HomeRange = 4;
        spawner.WalkingRange = 4;
        spawner.SpawnLocationIsHome = true;
        foreach (var (role, weight) in pool)
            spawner.AddEntry(nameof(SolenEncounter), probability: weight, dotimer: false, parameters: role.ToString());
    }

    private static void Install()
    {
        var map = Map.Trammel;
        foreach (var point in SandPools)
        {
            if (HasAntPool(map, point))
                continue;

            var pool = new Spawner(1, TimeSpan.FromSeconds(75), TimeSpan.FromMinutes(2));
            ConfigureSpawner(pool, "Solen ant lion pool", (SolenRole.AntLion, 100));
            pool.HomeRange = 0;
            pool.WalkingRange = 2;
            pool.MoveToWorld(point, map);
            pool.Respawn();
        }
        SolenQueenSite.Install(map);
    }

    private static bool HasAntPool(Map map, Point3D point)
    {
        foreach (var item in map.GetItemsAt<Spawner>(point))
            if (item.Location == point && item.Name == "Solen ant lion pool")
                return true;
        return false;
    }
}

[SerializationGenerator(0)]
public sealed partial class SolenQueenSite : Item
{
    internal static readonly Point3D Chamber = new(5766, 1891, 2);
    internal static readonly Point3D WidowChamber = new(5770, 1958, 4);
    private static readonly string[] _queenNames =
    [
        "Kahu", "Kyshf", "Mothra", "Protego", "Lorn", "Ned", "Slash", "Anastera", "Pyihel", "Gahan", "Haze",
        "Atahez", "Elifif", "Ibavof", "Qualnvrae", "Zoll", "Skrill", "Acrisius", "Reclusa", "Annelida", "Vessex"
    ];
    private static readonly string[] _widowNames =
    [
        "Eqol", "Khrialee", "Shelish", "Rhalle", "Qieshalo", "Akkih", "Qhokad", "Qonqucos", "Qhian'qa", "Klaviezsa",
        "Szak'zod", "Khiakko", "Loshartil", "Lessucia", "Nassocor", "Zeshi", "Szeqshash", "Shralih", "Havhuvis", "Szarnash"
    ];

    [SerializableField(0, setter: "private")] private SolenEncounter _queen;
    [SerializableField(1, setter: "private")] private DateTime _respawnAt;
    private TimerExecutionToken _clock;

    private SolenQueenSite() : base(0x1B72)
    {
        Movable = false;
        Visible = false;
    }

    internal static void Install(Map map)
    {
        Install(map, Chamber);
        Install(map, WidowChamber);
    }

    private static void Install(Map map, Point3D chamber)
    {
        SolenQueenSite site = null;
        foreach (var existing in map.GetItemsAt<SolenQueenSite>(chamber))
            if (existing.Location == chamber)
            {
                site = existing;
                break;
            }

        if (site == null)
        {
            site = new SolenQueenSite();
            site.MoveToWorld(chamber, map);
        }

        // Keep each site's incumbent and respawn deadline across reloads.
        site._clock.Cancel();
        Timer.StartTimer(TimeSpan.Zero, TimeSpan.FromSeconds(1), site.Tick, out site._clock);
    }

    private void Tick()
    {
        if (Deleted || Map == null || Map == Map.Internal || _queen is { Deleted: false, Alive: true }
            || Core.Now < RespawnAt)
            return;

        var point = Location;
        if (!Map.CanSpawnMobile(point) && !FindOpenFloor(out point))
            return;

        bool widow = Location == WidowChamber;
        var role = widow ? SolenRole.Widow
            : (SolenRole)Utility.RandomMinMax((int)SolenRole.RedQueen, (int)SolenRole.BlackInfiltratorQueen);
        var pool = widow ? _widowNames : _queenNames;
        string title = widow ? "Lady" : "Queen";
        var boss = new SolenEncounter(role, this, $"{title} {pool[Utility.Random(pool.Length)]}")
            { Home = Location, HomeMap = Map, RangeHome = 4 };
        boss.MoveToWorld(point, Map);
        boss.OnAfterSpawn();
        Queen = boss;
        RespawnAt = default;
    }

    private bool FindOpenFloor(out Point3D point)
    {
        for (int x = X - 2; x <= X + 2; ++x)
        for (int y = Y - 2; y <= Y + 2; ++y)
        {
            if (Map.CanSpawnMobile(x, y, Z - 2, Z + 2, false, false, out int z))
            {
                point = new Point3D(x, y, z);
                if (EncounterProfiles.ClearSight(Map, Location, point))
                    return true;
            }
        }
        point = default;
        return false;
    }

    internal void BossDied(SolenEncounter boss)
    {
        if (_queen != boss)
            return;
        Queen = null;
        RespawnAt = Core.Now.AddMinutes(5);
    }

    public override void OnAfterDelete()
    {
        _clock.Cancel();
        _queen?.Delete();
        base.OnAfterDelete();
    }
}
