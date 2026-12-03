// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Server;
using Server.Accounting;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class VeteranRewardChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(VeteranRewardChecks));
    private static string Manifest => Path.Join(Core.BaseDirectory, "retired-veteran-rewards.json");
    private sealed record Saved(uint Player, uint Tub, uint Cart, uint Mount, uint PackedMount, uint Horse, uint HorseOwner, int SkillCap, int StatCap);

    public static void Configure()
    {
        Register("veteran-item-seed", Seed);
        Register("veteran-retirement-check", Check);
    }

    private static void Register(string name, Action action) => ConsoleInputHandler.RegisterCommand(name,
        "Check account-age rewards and compatibility with saved veteran items", _ => Core.LoopContext.Post(() =>
        {
            try { action(); Log.Information("{Name}: passed", name); }
            catch (Exception e) { Log.Error(e, "{Name}: failed", name); }
        }));

    private static void Seed()
    {
        var account = new Account("vet-retirement-fixture", Guid.NewGuid().ToString()) { Created = Core.Now.AddYears(-6) };
        var player = new PlayerMobile { Player = true, Name = "Reward test", Body = 0x190, StatCap = 230, SkillsCap = 7050 };
        account[0] = player;
        account.SetTag("numRewardsChosen", "1");
        account.SetTag("fixture-keep", "yes");
        player.AddItem(new Backpack());
        player.MoveToWorld(new Point3D(3503, 2574, 14), Map.Trammel);
        var tub = new FurnitureDyeTub { DyedHue = 88 };
        var cart = new MiningCartDeed { Gems = 13, Ore = 27 };
        // The old build constructs the statuettes. The new build has only serial constructors for save loading.
        var mount = typeof(EtherealHorse).GetConstructor(Type.EmptyTypes)?.Invoke(null) as Item;
        var packed = typeof(ChargerOfTheFallen).GetConstructor(Type.EmptyTypes)?.Invoke(null) as Item;
        if (mount is IMount ethereal)
        {
            player.Backpack.DropItem(mount);
            ethereal.Rider = player;
            CraftingChecks.Require(player.Mounted && player.Followers == 1, "Old equipped statuette fixture failed");
        }
        if (packed != null) player.BankBox.DropItem(packed);
        var horseOwner = new PlayerMobile { Player = true, Name = "Horse rider", Body = 0x190 };
        account[1] = horseOwner;
        horseOwner.AddItem(new Backpack());
        horseOwner.MoveToWorld(player.Location, player.Map);
        var horse = new Horse();
        horse.MoveToWorld(horseOwner.Location, horseOwner.Map);
        CraftingChecks.Require(horse.SetControlMaster(horseOwner), "Failed to tame the fixture horse");
        horse.Rider = horseOwner;
        foreach (var item in new Item[] { tub, cart })
        {
            // Seed the same fixture on a server from before the migration or on a fresh build.
            item.GetType().GetProperty("IsRewardItem")?.SetValue(item, true);
            player.Backpack.DropItem(item);
        }
        File.WriteAllText(Manifest, JsonSerializer.Serialize(new Saved(player.Serial.Value, tub.Serial.Value, cart.Serial.Value, mount?.Serial.Value ?? 0, packed?.Serial.Value ?? 0, horse.Serial.Value, horseOwner.Serial.Value, player.SkillsCap, player.StatCap)));
    }

    private static void Check()
    {
        var saved = JsonSerializer.Deserialize<Saved>(File.ReadAllText(Manifest));
        var owner = (PlayerMobile)World.FindMobile((Serial)saved.Player);
        var account = (Account)owner.Account;
        var tub = (FurnitureDyeTub)World.FindItem((Serial)saved.Tub);
        PlayerMobile.PlayerLoginEvent(owner);
        CraftingChecks.Require(owner.SkillsCap == saved.SkillCap && owner.StatCap == saved.StatCap,
            "Logging in to an aged account changed its caps");
        CraftingChecks.Require(account.GetTag("numRewardsChosen") == null && account.GetTag("fixture-keep") == "yes",
            "Claim history migration removed an unrelated tag or kept the claim count");
        var cart = (MiningCartDeed)World.FindItem((Serial)saved.Cart);
        var horse = (Horse)World.FindMobile((Serial)saved.Horse);
        var horseOwner = (PlayerMobile)World.FindMobile((Serial)saved.HorseOwner);
        CraftingChecks.Require(cart.IsChildOf(owner.Backpack) && cart.Gems == 13 && cart.Ore == 27, "Cart contents changed");
        CraftingChecks.Require(!World.Items.Values.OfType<EtherealMount>().Any() && World.FindItem((Serial)saved.Mount) == null
            && World.FindItem((Serial)saved.PackedMount) == null && !owner.Mounted && owner.FindItemOnLayer(Layer.Mount) == null && owner.Followers == 0,
            "Retired statuette, mount layer, or follower slot persisted");
        CraftingChecks.Require(horse.ControlMaster == horseOwner && horseOwner.Mount == horse && horseOwner.Followers == horse.ControlSlots,
            "Tamed horse lost its rider, owner or follower count");
        horse.Rider = null;
        horse.OnDoubleClick(horseOwner);
        CraftingChecks.Require(horseOwner.Mount == horse, "Player could not remount the tamed horse");
        CraftingChecks.Require(!typeof(PlayerMobile).Assembly.GetTypes().Any(t => t.GetProperty("IsRewardItem") != null),
            "Item still exposes veteran status");
        foreach (string type in new[] { "IRewardItem", "RewardSystem", "RewardChoiceGump", "RewardNoticeGump", "RewardConfirmGump" })
            CraftingChecks.Require(typeof(PlayerMobile).Assembly.GetType("Server.Engines.VeteranRewards." + type) == null,
                "Account-age reward engine or claim gump is still compiled");
        CraftingChecks.Require(tub.IsChildOf(owner.Backpack) && tub.DyedHue == 88, "Saved dye tub changed on reload");
        var freshAccount = new Account("vet-age-" + Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString());
        var newcomer = new PlayerMobile { Player = true, Name = "New player", Body = 0x190 };
        freshAccount[0] = newcomer;
        newcomer.AddItem(new Backpack());
        newcomer.MoveToWorld(owner.Location, owner.Map);
        newcomer.Backpack.DropItem(tub);
        tub.OnDoubleClick(newcomer);
        CraftingChecks.Require(newcomer.Target != null, "New account could not use an existing reward item");
        owner.Backpack.DropItem(tub);
        newcomer.Delete();
        freshAccount.Delete();
    }
}
