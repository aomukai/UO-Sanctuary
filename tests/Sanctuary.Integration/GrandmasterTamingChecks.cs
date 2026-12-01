using System;
using System.Linq;
using System.Collections.Generic;
using Server;
using Server.Items;
using Server.Logging;
using Server.Misc;
using Server.Mobiles;
using Server.Multis;

namespace Sanctuary.Integration;

public static class GrandmasterTamingChecks
{
    private static readonly ILogger _log = LogFactory.GetLogger(typeof(GrandmasterTamingChecks));
    public static void Configure() => ConsoleInputHandler.RegisterCommand("grandmaster-taming-check",
        "Check practice tames, household animals, ownership and feeding in a disposable world", _ => Core.LoopContext.Post(() =>
        {
            try { Check(); _log.Information("grandmaster-taming-check: passed"); }
            catch (Exception e) { _log.Error(e, "grandmaster-taming-check: failed"); }
        }));

    private static void Require(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException(description);
    }

    private static PlayerMobile Player(Mobile where)
    {
        var p = new PlayerMobile { Name = "Tamer", Body = 0x190, Player = true };
        p.AddItem(new Backpack());
        p.MoveToWorld(where.Location, where.Map);
        YewStory.Add(p, YewProgress.Taming);
        return p;
    }

    private static void Check()
    {
        var trader = World.Mobiles.Values.OfType<MountMerchant>().Single(m => m.Trader);
        Require(trader.Script.All(page => page.Replies.Length <= PortraitProtocol.MaxReplies), "Trader dialogue exceeds the client reply limit");
        var seller = Player(trader);
        var buyer = Player(trader);
        var cat = new Cat();
        var dog = new Dog();
        var beast = new Nightmare();
        var horse = new Horse();
        try
        {
            foreach (var pet in new BaseCreature[] { cat, dog, beast, horse })
                pet.MoveToWorld(trader.Location, trader.Map);
            seller.Skills.AnimalTaming.Base = 99.9;
            MountTaming.Completed(seller, cat);
            Require(cat.Deleted && !GrandmasterTaming.Eligible(seller), "A cat below GM must be released");
            seller.Skills.AnimalTaming.Base = 100;
            Require(GrandmasterTaming.Eligible(seller) && MountTaming.RequiredSkill(beast) == 100, "Grandmaster entry");
            Require(!MountTaming.CanTame(seller, beast), "Untrained player approached a nightmare");
            seller.Backpack.DropItem(new RawRibs(2));
            Require(!MountTaming.CanTame(seller, beast), "Carrying meat alone unlocked feeding");
            YewStory.Add(seller, YewProgress.BeastFeeding);
            long start = Core.TickCount;
            Require(MountTaming.CanTame(seller, beast) && seller.Backpack.GetAmount(typeof(RawRibs)) == 1, "First feeding");
            Require(ClassMountHooks.CalmTaming(seller, beast) && !ClassFoodHooks.CanAcquire(beast, seller)
                && !BeastFeeding.Calm(buyer, beast), "Only the trained player's approach is protected");
            Require(BeastFeeding.Feed(seller, beast, start + 29000) && seller.Backpack.GetAmount(typeof(RawRibs)) == 1, "Early charge");
            Require(BeastFeeding.Feed(seller, beast, start + 31000) && seller.Backpack.GetAmount(typeof(RawRibs)) == 0, "Second feeding");
            Require(BeastFeeding.Feed(seller, beast, start + 61000) && BeastFeeding.Feed(seller, beast, start + 90999)
                && !BeastFeeding.Feed(seller, beast, start + 91000), "Thirty-second nervous grace");
            seller.Backpack.DropItem(new RawBird(1));
            Require(MountTaming.Completed(seller, beast) && beast.ControlMaster == seller, "A fed nightmare must become a mount");

            seller.Skills.AnimalTaming.Cap = 120;
            seller.Skills.AnimalTaming.Base = 120;
            var hind = new Hind();
            MountTaming.Completed(seller, hind);
            Require(hind.Deleted, "Ordinary animals must still be released at 120");
            var declined = new Cat();
            MountTaming.Completed(seller, declined);
            KeptAnimals.Resolve(seller, declined, MountTravel.Find(declined), false);
            Require(declined.Deleted, "Declined adoption");
            MountTaming.Completed(seller, dog);
            var offer = MountTravel.Find(dog);
            Require(offer?.Stable == KeptAnimals.Pending, "Keep prompt");
            KeptAnimals.Resolve(seller, dog, offer, true);
            KeptAnimals.Resolve(seller, dog, offer, false);
            Require(dog.ControlMaster == seller && dog.Blessed && dog.ControlOrder == OrderType.Follow
                && dog.ControlTarget == seller && KeptAnimals.Following(dog) && !dog.CanBeHarmful(buyer), "Companion adoption");
            RenameRequests.RenameRequest(seller, dog, "Pepper");
            RenameRequests.RenameRequest(seller, dog, "Max");
            Require(dog.Name == "Pepper" && MountTravel.Find(dog).Renamed, "One permanent name");
            var home = new SmallOldHouse(seller, 0x64);
            try
            {
                var plot = new Point3D(5400, 1100, 0);
                var floor = new Point3D(plot.X, plot.Y, plot.Z + 7);
                home.MoveToWorld(plot, Map.Trammel);
                seller.MoveToWorld(floor, home.Map);
                dog.MoveToWorld(floor, home.Map);
                new KeptAnimals.HomeEntry(false).OnClick(seller, dog);
                Require(MountTravel.Find(dog).Stable == KeptAnimals.AtHome && dog.ControlOrder == OrderType.Stay,
                    "Owner can settle the pet at home");
                BaseCreature.TeleportPets(seller, trader.Location, trader.Map);
                Require(dog.Location == floor, "Resident pet was pulled away from home");
                new KeptAnimals.HomeEntry(true).OnClick(seller, dog);
                Require(KeptAnimals.Following(dog), "Owner can take the pet back out");
                BaseCreature.TeleportPets(seller, trader.Location, trader.Map);
                seller.MoveToWorld(trader.Location, trader.Map);
                Require(dog.InRange(trader, 4), "Following pet did not travel with its owner");
            }
            finally { home.Delete(); }
            Require(MountTravel.Adopt(buyer, horse), "Buyer owns an active mount");
            var quote = MountTravel.Find(dog) with { Price = 7 };
            MountTravel.Store(dog, quote);
            buyer.Backpack.DropItem(new Gold(7));
            MountMarketGump.TakeListing(buyer, trader, dog, quote);
            MountMarketGump.TakeListing(buyer, trader, dog, quote);
            Require(dog.ControlMaster == buyer && dog.ControlTarget == buyer && MountTravel.Find(dog).Owner == buyer.Serial
                && !dog.CanBeRenamedBy(buyer) && MountTravel.Profiles.Proceeds.GetValueOrDefault(seller.Serial) == 7,
                "Pet sale, rename continuity and duplicate purchase");
        }
        finally
        {
            foreach (var m in new Mobile[] { seller, buyer, dog, cat, beast, horse }) m.Delete();
        }
    }
}
