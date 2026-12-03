// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Server;
using Server.Engines.Spawners;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class PolarBearMountChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(PolarBearMountChecks));
    private static string Manifest => Path.Join(Core.BaseDirectory, "polar-bear-mount.json");
    private sealed record Saved(uint Owner, uint Bear, int Strength, int Hue);
    public static void Configure()
    {
        Register("polar-bear-seed", Seed);
        Register("polar-bear-tame", Tame);
        Register("polar-bear-reload", Reload);
    }

    private static void Register(string command, Action action) =>
        ConsoleInputHandler.RegisterCommand(command, "Check the living polar bear mount on an isolated world", _ => Core.LoopContext.Post(() =>
        {
            try { action(); Log.Information("{Command}: passed", command); }
            catch (Exception e) { Log.Error(e, "{Command}: failed", command); }
        }));

    private static void Seed()
    {
        var owner = new PlayerMobile { Name = "Tamer", Body = 0x190, Player = true };
        owner.AddItem(new Backpack());
        owner.MoveToWorld(new Point3D(3963, 508, 0), Map.Trammel);
        YewStory.Add(owner, YewProgress.Taming);
        var bear = new PolarBear { Name = "Frost", Hue = 1150 };
        bear.MoveToWorld(owner.Location, owner.Map);
        File.WriteAllText(Manifest, JsonSerializer.Serialize(new Saved(owner.Serial.Value, bear.Serial.Value, bear.RawStr, bear.Hue)));
    }

    private static (PlayerMobile Owner, PolarBear Bear) Load()
    {
        var s = JsonSerializer.Deserialize<Saved>(File.ReadAllText(Manifest));
        var owner = (PlayerMobile)World.FindMobile((Serial)s.Owner);
        // The server parks logged-out players internally. Restore the saved login position for interaction.
        if (owner.Map == Map.Internal)
            owner.MoveToWorld(owner.LogoutLocation, owner.LogoutMap);
        var bear = (PolarBear)World.FindMobile((Serial)s.Bear);
        CraftingChecks.Require(bear is { Name: "Frost", Body: { BodyID: 213 }, ItemID: 0x3EC5 } && bear.RawStr == s.Strength
            && bear.Hue == s.Hue && bear.InternalItem.Hue == bear.Hue && bear.MinTameSkill == 100,
            "Polar bear lost its identity, appearance or riding graphic");
        return (owner, bear);
    }

    private static void Tame()
    {
        var (p, bear) = Load();
        var spawner = World.Items.Values.OfType<BaseSpawner>().Single(s => s.Name == "Dagger Isle Polar Bears");
        CraftingChecks.Require(spawner.Spawned.Keys.OfType<PolarBear>().Any(b => b.Tamable && !b.Controlled),
            "No wild polar bear at the Dagger Isle site");
        p.Skills.AnimalTaming.Base = 99.9;
        CraftingChecks.Require(!MountTaming.CanTame(p, bear) && MountTaming.Completed(p, bear) && !bear.Controlled,
            "Tame succeeded below Grandmaster");
        p.Skills.AnimalTaming.Base = 100;
        CraftingChecks.Require(MountTaming.CanTame(p, bear) && MountTaming.Completed(p, bear) && MountTravel.Active(p) == bear
            && bear.ControlMaster == p, "Grandmaster could not tame the original bear");
        bear.OnDoubleClick(p);
        CraftingChecks.Require(p.Mount == bear && p.FindItemOnLayer(Layer.Mount) == bear.InternalItem, "Could not ride the living bear");
    }

    private static void Reload()
    {
        var (p, bear) = Load();
        CraftingChecks.Require(p.Mount == bear && MountTravel.Active(p) == bear && bear.ControlMaster == p, "Mounted bear lost on reload");
        bear.Rider = null;
        CraftingChecks.Require(!p.Mounted && bear.Map == p.Map && bear.Location == p.Location && bear.ControlMaster == p,
            "Dismount did not put the original bear beside its owner");
        MountTravel.Store(bear, MountTravel.Find(bear) with { Stable = "fixture" });
        CraftingChecks.Require(bear.IsStabled && MountTravel.Active(p) == null, "Could not stable the bear");
        MountTravel.Retrieve(p, bear, MountTravel.Find(bear) with { Stable = null }, p.Location);
        bear.OnDoubleClick(p);
        CraftingChecks.Require(p.Mount == bear && MountTravel.Active(p) == bear, "Could not retrieve and remount the same bear");
    }
}
