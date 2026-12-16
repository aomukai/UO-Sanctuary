using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Server;
using Server.Engines.Quests.Samurai;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary.Integration;

public static class RegionalGamblingChecks
{
    private const string Patron = "Regional gambling fixture";
    private static readonly ILogger _log = LogFactory.GetLogger(typeof(RegionalGamblingChecks));
    private static readonly Point3D _point = new(6560, 3610, 0);
    private static string GearManifest => Path.Join(Core.BaseDirectory, "regional-gambling-gear.txt");

    public static void Configure()
    {
        Register("regional-gambling-check", Check);
        Register("regional-gambling-reload-check", Reload);
    }

    private static void Register(string command, Action check) => ConsoleInputHandler.RegisterCommand(command,
        "Disposable regional gambling checks", _ => Core.LoopContext.Post(() =>
        {
            try { check(); _log.Information("{Command}: passed", command); }
            catch (Exception error) { _log.Error(error, "{Command}: failed", command); }
        }));

    private static void Check()
    {
        var player = new PlayerMobile { Player = true, Body = 0x190, Name = Patron };
        player.AddItem(new Backpack());
        player.MoveToWorld(_point, Map.Trammel);
        ClassCreation.Profiles.Assign(player, DiabloClass.Paladin);
        ClassCreation.Profiles.AdvanceLevel(player, 99);
        var jaana = new MayorJaana();
        var queen = new DestardQueen();
        var shigemori = new Shigemori();
        jaana.MoveToWorld(player.Location, player.Map);
        queen.MoveToWorld(player.Location, player.Map);
        shigemori.MoveToWorld(player.Location, player.Map);

        try
        {
            foreach (var shop in new[] { RegionalGambling.Cove, RegionalGambling.Destard, RegionalGambling.Tokuno })
            foreach (var category in Enum.GetValues<BountyGearCategory>())
            foreach (int level in new[] { 1, 17, 30, 44, 60, 99 })
            {
                var stock = Gambling.RegionalStock(shop, category, level, new Random(23));
                var (minimum, maximum) = shop.ItemLevels(level);
                int priceLevel = shop.PriceLevel(level);
                Require(stock.Length is > 0 and <= Gambling.RegionalStockSize
                    && stock.Select(o => o.Code).Distinct().Count() == stock.Length
                    && stock.All(o => o.Variant.Graphic > 0
                        && o.Price == (Gambling.Price(o.Code, priceLevel) + shop.GoldPerTrophy - 1) / shop.GoldPerTrophy
                        && shop.GoldPrice(o.Price) >= Gambling.Price(o.Code, priceLevel)
                        && shop.GoldPrice(o.Price) - Gambling.Price(o.Code, priceLevel) < shop.GoldPerTrophy
                        && o.ItemLevel >= minimum && o.ItemLevel <= maximum), "Stock escaped its regional range");
            }

            Require(Gambling.TrophyPrice(RegionalGambling.Cove, "rin", 99) == 1000
                && Gambling.TrophyPrice(RegionalGambling.Destard, "rin", 99) == 500
                && Gambling.TrophyPrice(RegionalGambling.Tokuno, "rin", 99) == 250
                && Gambling.TrophyPrice(RegionalGambling.Tokuno, "amu", 99) == 315
                && Gambling.TrophyPrice(RegionalGambling.Tokuno, "hax", 99) == 290,
                "Trophy prices do not match the Diablo II gold conversion");

            CheckTrophyDrops(player);
            var cove = RegionalGambling.Cove;
            var destard = RegionalGambling.Destard;
            const BountyGearCategory categoryToBuy = BountyGearCategory.Accessories;
            var earOffer = Gambling.RegionalStock(cove, categoryToBuy, 99, new Random(7)).First();
            var hornOffer = Gambling.RegionalStock(destard, categoryToBuy, 99, new Random(15)).First();
            Require(cove.GoldPrice(10) == 500 && cove.GoldPrice(15) == 750 && cove.GoldPrice(20) == 1000
                && destard.GoldPrice(10) == 1000 && destard.GoldPrice(15) == 1500 && destard.GoldPrice(20) == 2000,
                "Gold equivalent differed");
            Require(Buy(jaana, cove, earOffer, BountyPayment.Gold) == GambleResult.Invalid
                && Buy(queen, destard, hornOffer, BountyPayment.Gold) == GambleResult.Invalid, "Shop opened before turn-ins");

            WithDialogueConnection(player, () =>
            {
                PayJaana(49);
                Require(!cove.Unlocked(player) && cove.TurnIns(player) == 49 && Gold() == 2450, "Cove unlocked early");
                PayJaana(1);
                Require(cove.Unlocked(player) && Gold() == 2500 && Page(player).Line.Contains("great service"),
                    "Cove did not unlock at 50 ears");
                DestardBounty.Record(player, 49);
                Require(!destard.Unlocked(player), "Destard unlocked early");
                player.Backpack.DropItem(new DaemonHorn());
                queen.BeginConversation(player);
                Choose("Exchange for Gold", queen);
                Require(destard.Unlocked(player) && Gold() == 2600 && Page(player).Line.Contains("great service"),
                    "Destard did not unlock at 50 lifetime horns");
            });

            Require(Buy(jaana, cove, earOffer with { Price = 1 }, BountyPayment.Gold) == GambleResult.Invalid
                && Buy(queen, destard, hornOffer with { ItemLevel = 61 }, BountyPayment.Gold) == GambleResult.Invalid,
                "Forged price or item level accepted");
            Require(Buy(jaana, cove, earOffer, BountyPayment.Trophies) == GambleResult.NoFunds, "Missing ears accepted");
            player.Backpack.DropItem(new OrcEar { Amount = earOffer.Price + 1 });
            Require(Buy(jaana, cove, earOffer, BountyPayment.Trophies) == GambleResult.Purchased
                && player.Backpack.GetAmount(typeof(OrcEar)) == 1 && Gold() == 2600, "Ears debited incorrectly");
            int destardGold = destard.GoldPrice(hornOffer.Price);
            FundGold(2600 + destardGold);
            int beforeDestardGold = Gold();
            Require(Buy(queen, destard, hornOffer, BountyPayment.Gold) == GambleResult.Purchased
                && Gold() == beforeDestardGold - destardGold, "Gold debited incorrectly");
            player.Backpack.DropItem(new DaemonHorn { Amount = hornOffer.Price + 1 });
            Require(Buy(queen, destard, hornOffer, BountyPayment.Trophies) == GambleResult.Purchased
                && player.Backpack.GetAmount(typeof(DaemonHorn)) == 1, "Horns debited incorrectly");
            Require(cove.TurnIns(player) == 50 && destard.TurnIns(player) == 50, "A gear payment changed turn-in credit");
            CheckTokuno(player, shigemori);
            CheckLegacyProfiles(player);
            var bought = player.Backpack.Items.Where(ClassGear.Converted).ToArray();
            VerifyGear(player, bought);
            File.WriteAllLines(GearManifest, bought.Select(item => item.Serial.Value.ToString()));

            void PayJaana(int count)
            {
                player.Backpack.DropItem(new OrcEar { Amount = count });
                jaana.BeginConversation(player);
                Choose("Orc Bounty", jaana);
                Choose("Exchange for Gold", jaana);
            }

            void Choose(string choice, ConversationNpc npc) =>
                Page(player).Replies.Single(r => r.Text == choice).Select(player, npc);

            int Gold() => player.Backpack.GetAmount(typeof(Gold));
            void FundGold(int target)
            {
                for (int missing = target - Gold(); missing > 0; missing -= Math.Min(missing, 60000))
                    player.Backpack.DropItem(new Gold(Math.Min(missing, 60000)));
            }
            GambleResult Buy(ConversationNpc npc, RegionalGambleShop shop, GambleOffer offer, BountyPayment pay) =>
                Gambling.BuyRegional(player, npc, shop, categoryToBuy, offer, 99, pay, new GamblingChecks.Roll(), out _);
        }
        finally
        {
            jaana.Delete();
            queen.Delete();
            shigemori.Delete();
        }
    }

    private static void CheckTokuno(PlayerMobile player, Shigemori shigemori)
    {
        var shop = RegionalGambling.Tokuno;
        const BountyGearCategory category = BountyGearCategory.Weapons;
        var offer = Gambling.RegionalStock(shop, category, 99, new Random(17)).First();
        var pack = player.Backpack;
        int originalGold = pack.GetAmount(typeof(Gold));
        Require(shop.ItemLevels(1) == (60, 64) && shop.ItemLevels(99) == (94, 99)
            && shop.GoldPrice(20) == 4000 && PortraitProtocol.IsNpcPortrait(shigemori.Portrait),
            "Tokuno range, price or portrait differed");
        Require(Buy(offer, BountyPayment.Gold) == GambleResult.Invalid, "Tokuno opened before turn-ins");

        WithDialogueConnection(player, () =>
        {
            shigemori.BeginConversation(player);
            Choose("Exchange for Items");
            Require(Page(player).Line.Contains("opens after 50 fingers"), "Missing Tokuno unlock instructions");
            Pay(49);
            Require(!shop.Unlocked(player) && shop.TurnIns(player) == 49 && Gold() == originalGold + 9800,
                "Tokuno unlocked early or paid the wrong bounty");
            Pay(1);
            Require(shop.Unlocked(player) && shop.TurnIns(player) == 50 && Gold() == originalGold + 10000
                && Page(player).Line.Contains("earned a wager") && pack.GetAmount(typeof(TokunoFinger)) == 0,
                "Tokuno did not unlock after 50 fingers");
        });

        Require(Buy(offer with { ItemLevel = 100 }, BountyPayment.Gold) == GambleResult.Invalid
            && Buy(offer, BountyPayment.Trophies) == GambleResult.NoFunds, "Tokuno accepted an invalid level or trophy payment");
        int offerGold = shop.GoldPrice(offer.Price);
        int fundedGold = Gold();
        FundGold(fundedGold + offerGold);
        int beforeGoldBuy = Gold();
        Require(Buy(offer, BountyPayment.Gold) == GambleResult.Purchased
            && Gold() == beforeGoldBuy - offerGold, "Tokuno gold debited incorrectly");
        pack.DropItem(new TokunoFinger { Amount = offer.Price + 2 });
        int beforeFingerBuy = Gold();
        Require(Buy(offer, BountyPayment.Trophies) == GambleResult.Purchased
            && pack.GetAmount(typeof(TokunoFinger)) == 2 && Gold() == beforeFingerBuy && shop.TurnIns(player) == 50 + offer.Price,
            "Tokuno trophy payment debited the wrong currency or missed lifetime credit");

        WithDialogueConnection(player, () =>
        {
            long missing = 100 - shop.TurnIns(player);
            if (missing > 1)
            {
                Pay((int)missing - 1);
                Require(shop.TurnIns(player) == 99 && Page(player).Replies.All(r => r.Text != "A letter for Fujimoto"),
                    "The introduction opened early");
                Pay(1);
            }
            else if (missing == 1) { Pay(1); }
            else { shigemori.BeginConversation(player); }
            Require(shop.TurnIns(player) >= 100 && Page(player).Line.Contains("earned my trust"), "Missing invitation at 100");
            Choose("A letter for Fujimoto");
            shigemori.BeginConversation(player);
            Choose("A letter for Fujimoto");
            Require(player.Backpack.GetAmount(typeof(ShigemoriLetter)) == 1, "Missing or duplicated introduction");
        });
        var host = World.Mobiles.Values.OfType<Fujimoto>().Single(f => !f.Recruited && f.Map == Map.Tokuno);
        Require(host.Location == ZentoCourt.House && host.Weapon is NoDachi, "Missing Fujimoto or his two-handed sword at the house");
        player.MoveToWorld(host.Location, host.Map);
        WithDialogueConnection(player, () =>
        {
            host.BeginConversation(player);
            Require(Page(player).Replies.Single().Text == "Give Shigemori's letter", "Letter missing from house dialogue");
            var session = (IDictionary)Field(typeof(ScriptedDialogue), "_sessions").GetValue(null);
            foreach (string reply in new[] { "Give Shigemori's letter", "What happened?", "And now?", "Travel with me" })
            {
                var current = session[player.Serial];
                uint token = (uint)current.GetType().GetProperty("Token").GetValue(current);
                byte choice = checked((byte)Array.FindIndex(Page(player).Replies, r => r.Text == reply));
                ScriptedDialogue.ReplyTo(player, token, choice);
            }
            var ally = MercenaryCare.ActiveStoryCompanion(player) as Fujimoto;
            var entries = ClassCreation.Profiles.DiscoveryOrder(player.Serial);
            Require(entries.Contains((byte)StoryJournal.CompanionEntry.Letter) && entries.Contains((byte)StoryJournal.CompanionEntry.RoninJoined), "Fujimoto's journal missed his letter or oath");
            Require(ally is { IsInvulnerable: false, ControlOrder: OrderType.Guard, Weapon: NoDachi } && ally.ControlMaster == player
                && !host.VisibleTo(player) && ShigemoriLetter.CarriedBy(player) == null, "Fujimoto failed to join or retained the letter");
        });
        player.MoveToWorld(shigemori.Location, shigemori.Map);
        WithDialogueConnection(player, () =>
        {
            shigemori.BeginConversation(player);
            Require(Page(player).Replies.All(r => r.Text != "A letter for Fujimoto"), "Shigemori repeated a completed introduction");
        });

        void Pay(int count)
        {
            pack.DropItem(new TokunoFinger { Amount = count });
            shigemori.BeginConversation(player);
            Choose("Exchange for Gold");
        }

        void Choose(string choice) => Page(player).Replies.Single(r => r.Text == choice).Select(player, shigemori);
        int Gold() => pack.GetAmount(typeof(Gold));
        void FundGold(int target)
        {
            for (int missing = target - Gold(); missing > 0; missing -= Math.Min(missing, 60000))
                pack.DropItem(new Gold(Math.Min(missing, 60000)));
        }
        GambleResult Buy(GambleOffer item, BountyPayment payment) =>
            Gambling.BuyRegional(player, shigemori, shop, category, item, 99, payment, new GamblingChecks.Roll(), out _);
    }

    private sealed class TrophyRoll(int roll) : Random(37)
    {
        public override int Next(int maximum) => maximum == 2 ? roll : base.Next(maximum);
    }

    private static void CheckTrophyDrops(PlayerMobile player)
    {
        Check(new CoveEncounter("cove-orc-warrior", 19), Map.Trammel, _point, typeof(OrcEar), 0, 1);
        Check(new CoveEncounter("cove-orc-warrior", 19), Map.Trammel, _point, typeof(OrcEar), 1, 0);
        Check(new CoveEncounter("cove-orc-chief", 25), Map.Trammel, _point, typeof(OrcEar), 1, 1);
        Check(new CoveEncounter("cove-skeleton", 20), Map.Trammel, _point, typeof(OrcEar), 0, 0);
        Check(new DestardEncounter(DestardRole.Archdaemon), Map.Trammel, _point, typeof(DaemonHorn), 1, 1);
        Check(new DestardEncounter(DestardRole.DaemonSpawn), Map.Trammel, _point, typeof(DaemonHorn), 0, 0);
        var outdoors = new Point3D(260, 783, 0);
        Check(new Ronin(), Map.Tokuno, outdoors, typeof(TokunoFinger), 1, 1);
        Check(new YoungRonin(), Map.Tokuno, outdoors, typeof(TokunoFinger), 0, 0);
        Check(new YoungNinja(), Map.Tokuno, outdoors, typeof(TokunoFinger), 0, 0);
        Check(new EliteNinja(), Map.Malas, new Point3D(71, 29, -1), typeof(TokunoFinger), 1, 1);
        Check(new NinjaHighEncounter(NinjaHighEncounter.Species[0].Id), Map.Tokuno, outdoors, typeof(TokunoFinger), 1, 1);
        Check(new NinjaLowEncounter(NinjaLowEncounter.DojoSpecies[0].Id), Map.Malas, new Point3D(96, 540, -1), typeof(TokunoFinger), 1, 1);
        Check(new RoninHighEncounter(RoninHighEncounter.CitadelSpecies[0].Profile.Id), Map.Malas, new Point3D(106, 1884, 0), typeof(TokunoFinger), 1, 1);
        Check(new FanDancer(), Map.Malas, new Point3D(96, 540, -1), typeof(TokunoFinger), 0, 1);
        Check(new FanDancer(), Map.Tokuno, outdoors, typeof(TokunoFinger), 1, 0);
        Check(new Ronin(), Map.Trammel, _point, typeof(TokunoFinger), 1, 1);
        Check(new Ninja(), Map.Tokuno, outdoors, typeof(TokunoFinger), 0, 0);

        void Check(BaseCreature creature, Map map, Point3D at, Type trophy, int roll, int expected)
        {
            var corpse = GearDropChecks.Body(creature, player, at, map);
            try
            {
                var random = new TrophyRoll(roll);
                RewardLife.Process(creature, corpse, random);
                RewardLife.Process(creature, corpse, random);
                Require(corpse.GetAmount(trophy) == expected, $"Wrong {trophy.Name} reward for {creature.GetType().Name} on {map}");
            }
            finally { corpse.Delete(); creature.Delete(); }
        }
    }

    private static void CheckLegacyProfiles(PlayerMobile player)
    {
        var profiles = Gambling.Profiles;
        var current = new BufferWriter(new byte[4096], true);
        profiles.Serialize(current);
        try
        {
            foreach (int version in new[] { 0, 1 })
            {
                var legacy = new BufferWriter(new byte[128], true);
                legacy.Write(version);
                legacy.Write(1);
                legacy.Write("fixture-tavern");
                legacy.Write(player.Serial.Value);
                if (version == 1)
                {
                    legacy.Write(1);
                    legacy.Write(player.Serial.Value);
                    legacy.Write(42L);
                }
                profiles.Deserialize(new BufferReader(legacy.Buffer[..(int)legacy.Position]));
                Require(profiles.At("fixture-tavern") == player.Serial && profiles.TokunoTurnIns(player) == 0
                    && profiles.CoveTurnIns(player) == (version == 1 ? 42 : 0), $"Gambling save version {version} migrated incorrectly");
            }
        }
        finally { profiles.Deserialize(new BufferReader(current.Buffer[..(int)current.Position])); }
    }

    private static void Reload()
    {
        var player = World.Mobiles.Values.OfType<PlayerMobile>().Single(p => p.Name == Patron);
        player.MoveToWorld(_point, Map.Trammel);
        Require(RegionalGambling.Cove.TurnIns(player) == 50 && RegionalGambling.Destard.TurnIns(player) == 50
            && RegionalGambling.Cove.Unlocked(player) && RegionalGambling.Destard.Unlocked(player)
            && RegionalGambling.Tokuno.TurnIns(player) == 100 && MercenaryCare.HasContract<Fujimoto>(player),
            "Bounty unlock lost on reload");
        var ronin = World.Mobiles.Values.OfType<Fujimoto>().Single(f => MercenaryCare.States.TryGetValue(f.Serial, out var state) && state.Owner == player.Serial);
        Require(ronin.Weapon is NoDachi && ronin.Backpack?.FindItemByType<NoDachi>() == null && CompanionCharacterStats.Skills(ronin, 99).Length == 6,
            "Fujimoto's sword or combat kit did not survive reload");
        Require(player.Backpack.GetAmount(typeof(TokunoFinger)) == 0, "Consumed Tokuno fingers returned on reload");
        VerifyGear(player, File.ReadAllLines(GearManifest)
            .Select(line => World.FindItem((Serial)uint.Parse(line))).ToArray());
    }

    private static void VerifyGear(PlayerMobile player, Item[] gear)
    {
        Require(gear.Length == 5 && gear.All(item => item?.Parent == player.Backpack
            && ClassGear.State(item) is { Gambled: true, Identified: true }),
            "Purchased gear flags missing");
        Require(gear.Count(item => ClassGear.State(item).Roll.ItemLevel is >= 25 and <= 30) == 1
            && gear.Count(item => ClassGear.State(item).Roll.ItemLevel is >= 55 and <= 60) == 2
            && gear.Count(item => ClassGear.State(item).Roll.ItemLevel is >= 94 and <= 99) == 2,
            "Purchased gear escaped its region");
        var tool = new TinkerTools();
        player.Backpack.DropItem(tool);
        try
        {
            Require(gear.All(item => TradePrices.CanSell(item)
                && EquipmentEconomy.Quote(player, item, EssenceAction.Salvage, tool) == null),
                "Gambled gear was salvageable or could not be sold");
        }
        finally { tool.Delete(); }
    }

    internal static void Answer(PlayerMobile player, byte choice)
    {
        var sessions = (IDictionary)Field(typeof(ScriptedDialogue), "_sessions").GetValue(null);
        var session = sessions[player.Serial];
        ScriptedDialogue.ReplyTo(player, (uint)session.GetType().GetProperty("Token").GetValue(session), choice);
    }

    internal static ScriptedDialogue.Node Page(PlayerMobile player)
    {
        var sessions = (IDictionary)Field(typeof(ScriptedDialogue), "_sessions").GetValue(null);
        var session = sessions[player.Serial];
        var script = (System.Collections.Generic.IReadOnlyList<ScriptedDialogue.Node>)
            session.GetType().GetProperty("Script").GetValue(session);
        return script[(byte)session.GetType().GetProperty("Node").GetValue(session)];
    }

    internal static void WithDialogueConnection(PlayerMobile player, Action action)
    {
        var state = (NetState)RuntimeHelpers.GetUninitializedObject(typeof(NetState));
        state.Mobile = player;
        var socket = Field(typeof(NetState), "_socket");
        socket.SetValue(state, RuntimeHelpers.GetUninitializedObject(socket.FieldType));
        Field(typeof(NetState), "_running").SetValue(state, true);
        var connection = Field(typeof(Mobile), "m_NetState");
        connection.SetValue(player, state);
        player.Map?.OnClientChange(null, state, player);
        try { action(); }
        finally
        {
            player.Map?.OnClientChange(state, null, player);
            connection.SetValue(player, null);
        }
    }

    private static FieldInfo Field(Type type, string name) =>
        type.GetField(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic);

    private static void Require(bool value, string message) => RuneChecks.Require(value, message);
}
