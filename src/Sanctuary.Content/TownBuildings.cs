// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Server;
using Server.Engines.Spawners;
using Server.Mobiles;

namespace Sanctuary;

internal sealed record TownBuildingPost(string Id, string Map, int[] Worker, int[][] Fixtures, int[] Customer,
    Guid SpawnId = default)
{
    internal Point3D Home => Point(Worker);
    internal Point3D Fixture(int index) => Point(Fixtures[index]);
    internal static Point3D Point(int[] xyz) => new(xyz[0], xyz[1], xyz[2]);
}

internal static class TownBuildings
{
    private static Dictionary<string, TownBuildingPost> _posts = new();
    private static readonly Dictionary<Guid, TownBuildingPost> _addedResidents = new();
    private static readonly Dictionary<(Guid, string), List<TownBuildingPost>> _native = new();
    private static readonly Dictionary<(string, Point3D), string> _workSides = new();
    internal static string WorkSide(Item item) => _workSides.GetValueOrDefault((item.Map?.Name, item.Location));
    private static readonly HashSet<Guid> _replaced = new();

    internal static TownBuildingPost At(string id) => _posts.GetValueOrDefault(id);
    internal static bool Replaced(Guid id) => _replaced.Contains(id);

    internal static void Load()
    {
        _posts = BalanceCatalog.Read<TownBuildingPost>("town-building-posts").ToDictionary(p => p.Id);
        _workSides.Clear();
        _addedResidents.Clear();
        _native.Clear();
        _replaced.Clear();
        foreach (var p in _posts.Values)
        {
            var fields = p.Id.Split('/');
            if (fields is ["Spawn", var retired] && p.Worker.Length == 0)
            {
                _replaced.Add(Guid.Parse(retired));
                continue;
            }
            if (p.Map is not ("Trammel" or "Tokuno" or "Ilshenar") || p.Worker.Length != 3 || p.Customer.Length != 3
                || p.Fixtures.Any(f => f.Length != 3))
                throw new InvalidDataException($"Invalid town building post {p.Id}.");
            if (fields[0] is "Trammel" or "Resident")
                foreach (var fixture in p.Fixtures)
                {
                    var position = TownBuildingPost.Point(fixture);
                    var side = CombatProtocol.WorkSides.Single(s => s.X == p.Customer[0] - position.X
                        && s.Y == p.Customer[1] - position.Y);
                    _workSides.Add((p.Map, position), side.Label);
                }
            if (p.SpawnId != Guid.Empty) _addedResidents.Add(p.SpawnId, p);
            if (fields is ["Spawn", var guid, var type, _])
            {
                var key = (Guid.Parse(guid), type);
                if (!_native.TryGetValue(key, out var seats)) _native.Add(key, seats = new());
                seats.Add(p);
            }
        }
    }

    public static void Configure() => BaseSpawner.ResidentSpawned += Seat;

    private static void Seat(BaseSpawner spawn, Mobile mobile)
    {
        if (mobile is not BaseCreature worker || worker.Controlled || worker.Summoned) return;
        if (!_addedResidents.TryGetValue(spawn.Guid, out var post))
        {
            if (!_native.TryGetValue((spawn.Guid, worker.GetType().Name), out var seats)) return;
            post = seats.FirstOrDefault(s => worker.Location == s.Home && worker.Map == spawn.Map)
                ?? seats.FirstOrDefault(s => !spawn.Spawned.Keys.OfType<Mobile>().Any(other =>
                    other != worker && !other.Deleted && other.Map == spawn.Map && other.Location == s.Home));
            if (post == null) return;
        }
        if (worker.Map != spawn.Map || worker.Location != post.Home)
            worker.MoveToWorld(post.Home, spawn.Map);
        worker.Home = post.Home;
        worker.RangeHome = 0;
        worker.CantWalk = true;
        if (post.Id.StartsWith("Resident/Zento/"))
            worker.Name = worker switch
            {
                Banker => worker.Female ? "Yumi" : "Hideo",
                Blacksmith => worker.Female ? "Tsubaki" : "Masaru",
                Carpenter => worker.Female ? "Kaede" : "Takumi",
                Healer => worker.Female ? "Chiyo" : "Satoru",
                Provisioner => worker.Female ? "Hana" : "Minoru",
                Tailor => worker.Female ? "Aya" : "Makoto",
                Tanner => worker.Female ? "Kinu" : "Isao",
                _ => worker.Name
            };
        if (worker is SocketArtisan artisan) artisan.AssignWorkshop(post.Id.Split('/')[1]);
        if (worker is Tinker) worker.Title = "the tinker shop clerk";
        if (post.Id.StartsWith("Resident/Lakeshire/") && worker.Race != Race.Elf)
        {
            worker.Race = Race.Elf;
            worker.Body = Race.Elf.AliveBody(worker.Female);
            worker.Hue = Race.Elf.RandomSkinHue();
            Utility.AssignRandomHair(worker, Race.Elf.RandomHairHue());
            worker.FacialHairItemID = 0;
        }
    }

    internal static void Install()
    {
        var spawns = World.Items.Values.OfType<BaseSpawner>().Where(s => s.Guid != Guid.Empty)
            .ToLookup(s => s.Guid);
        foreach (var id in _replaced)
            foreach (var spawn in spawns[id])
                if (spawn.Map == Map.Trammel && spawn.Name == "Britannia town resident") spawn.Delete();

        foreach (var (id, post) in _addedResidents)
        {
            Map.TryParse(post.Map, null, out var map);
            var type = post.Id.Split('/')[2];
            if (!spawns[id].Any())
            {
                var spawner = new Spawner(type) { Guid = id, Count = 1, Name = "Sanctuary town resident" };
                spawner.MoveToWorld(post.Home, map);
                spawner.HomeRange = 0;
                spawner.Respawn();
            }
            if (type is "Blacksmith" or "Tailor" or "Carpenter")
            {
                var skill = type == "Tailor" ? SkillName.Tailoring : type == "Carpenter" ? SkillName.Carpentry : SkillName.Blacksmith;
                for (int i = 0; i < post.Fixtures.Length; i++)
                {
                    var at = post.Fixture(i);
                    CraftFacilities.Register(new(skill, map.Name, at.X, at.Y, at.Z,
                        i == 1 ? 0xFB1 : CraftFacilities.DefaultGraphic(skill)));
                }
            }
        }
        foreach (var group in spawns)
            foreach (var spawner in group)
                if (!spawner.Deleted && spawner.Spawned != null && (spawner.Name == "Britannia town resident"
                    || _addedResidents.ContainsKey(spawner.Guid)))
                    foreach (var resident in spawner.Spawned.Keys.OfType<Mobile>().ToArray()) Seat(spawner, resident);
    }
}
