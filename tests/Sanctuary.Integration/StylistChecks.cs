using System;
using System.Linq;
using Server;
using Server.Accounting;
using Server.Gumps;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary.Integration;

public static class StylistChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(StylistChecks));
    private static PlayerMobile Player => (PlayerMobile)Accounts.GetAccount("classui")[0];
    private static HavenHairStylist Stylist => World.Mobiles.Values.OfType<HavenHairStylist>().Single();
    private static int Gold => Player.Backpack.GetAmount(typeof(Gold));
    private static StylistMirrorGump _quote;
    private static ushort Template => ClassCreation.Profiles.AppearanceTemplate(Player.Serial);

    public static void Configure()
    {
        Register("setup", Setup);
        Register("preview", () =>
        {
            Require(Gold == 20000 && !ClassCreation.Profiles.HasStyledHair(Player.Serial), "Browsing charged or committed a haircut");
            _quote = Player.FindGump<StylistMirrorGump>() ?? throw new Exception("Missing quote");
        });
        Register("bought", () =>
        {
            CheckPurchase();
            _quote.OnResponse(Player.NetState, new RelayInfo(1, [], [], [], []));
            CheckPurchase();
            StylistMirrorGump.Open(Player, Stylist);
        });
        Register("separate-prices", CheckSeparatePrices);
        Register("horn-preview", () =>
        {
            var zevior = new Zevior();
            Join(zevior);
            Player.Backpack.DropItem(new Gold(20000));
            Require(StylistMirrorGump.CanStyleCompanion(Player, Stylist, zevior), "Zevior must be at the chair");
            Player.CloseGump<StylistMirrorGump>();
            StylistMirrorGump.Open(Player, Stylist, zevior);
        });
        Register("companions", CheckCompanions);
        Register("reload", () =>
        {
            CheckPurchase();
            var nightwind = MercenaryCare.ActiveStoryCompanion(Player) as Nightwind;
            Require(nightwind is { HasPaidStyle: true, HairItemID: 0 }, "Nightwind lost her paid look during reload");
            var zevior = MercenaryCare.ParkedCompanions(Player).OfType<Zevior>().Single();
            Require(zevior.HasPaidStyle && zevior.HairItemID == 0x425A && zevior.Hue == 0x06E4,
                "Zevior’s horns or skin changed during reload");
        });
    }

    private static void Setup()
    {
        Require(Template is 58 or 97 or 213, $"Unexpected test portrait {Template}");
        Require(Stylist.Location == HavenHairStylist.Chair && Stylist.Map == Map.Trammel, "Stylist is missing from her Britain studio");
        Player.MoveToWorld(new Point3D(1682, 1572, 20), Map.Trammel);
        Require(ScriptedDialogue.CanTalk(Player, Stylist), "Studio furnishings obstruct the stylist");
        var pack = Player.Backpack;
        pack.ConsumeTotal(typeof(Gold), Gold);
        StylistMirrorGump.Open(Player, Stylist);
        void Reply(int button) => Player.FindGump<StylistMirrorGump>().OnResponse(Player.NetState, new RelayInfo(button, [], [], [], []));
        Reply(3);
        Reply(1);
        Require(!ClassCreation.Profiles.HasStyledHair(Player.Serial), "Unfunded haircut committed");
        pack.DropItem(new Gold(20000));
        Player.MoveToWorld(new Point3D(3503, 2574, 14), Map.Trammel);
        Reply(1);
        Require(Gold == 20000 && !ClassCreation.Profiles.HasStyledHair(Player.Serial), "Remote haircut committed");
        Player.MoveToWorld(new Point3D(1682, 1572, 20), Map.Trammel);
        Player.CloseGump<StylistMirrorGump>();
        Stylist.OnDoubleClick(Player);
    }

    private static void CheckPurchase()
    {
        Require(AppearanceTemplates.TryGet(Template, out var look), "Missing face");
        int nextCut = StylistCatalogue.CutIndex(look.Female, look.Hair) + 1;
        Require(Gold == 0 && ClassCreation.Profiles.HasStyledHair(Player.Serial)
            && Player.HairItemID == StylistCatalogue.GetCuts(look.Female)[nextCut].Graphic
            && Player.HairHue == StylistCatalogue.Hue(Player.Race == Race.Elf, Template == 58 ? 0 : 1),
            "Paid cut and dye did not persist exactly once");
    }

    private static void CheckSeparatePrices()
    {
        CheckPurchase();
        int startingHair = Player.HairItemID, startingHue = Player.HairHue;
        Player.Backpack.DropItem(new Gold(40000));
        void Change(int button)
        {
            StylistMirrorGump.Open(Player, Stylist);
            Player.FindGump<StylistMirrorGump>().OnResponse(Player.NetState, new RelayInfo(button, [], [], [], []));
            Player.FindGump<StylistMirrorGump>().OnResponse(Player.NetState, new RelayInfo(1, [], [], [], []));
        }
        Change(3);
        Require(Gold == 30000 && Player.HairHue == startingHue && Player.HairItemID != startingHair, "Cut price or hue");
        int newHair = Player.HairItemID;
        Change(5);
        Require(Gold == 20000 && Player.HairHue != startingHue && Player.HairItemID == newHair, "Dye price or cut");
        Change(2);
        Change(4);
        CheckPurchase();
        if (AppearanceTemplates.TryGet(Template, out var template) && StylistCatalogue.ColumnCount(template) == 5)
        {
            Player.HairHue = template.HairHue;
            Player.Backpack.DropItem(new Gold(10000));
            Change(3);
            Require(Gold == 0 && Player.HairHue == template.HairHue && Player.HairItemID == newHair,
                "Changing the cut forced a creator-brown character to buy a dye");
            Player.HairItemID = startingHair;
            Player.HairHue = startingHue;
        }
    }

    private static void Join(ConversationNpc actor)
    {
        actor.MoveToWorld(new Point3D(1682, 1573, 20), Map.Trammel);
        Require(actor.SetControlMaster(Player) && MercenaryCare.Register(Player, actor, 1), "Contract could not start");
    }

    private static void CheckCompanions()
    {
        var zevior = (Zevior)MercenaryCare.ActiveStoryCompanion(Player);
        var nightwind = new Nightwind { ControlSlots = 0 };
        typeof(Merydwen).GetMethod("PrepareRangedCompanion",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(nightwind, null);
        void Reply(int button) => Player.FindGump<StylistMirrorGump>().OnResponse(Player.NetState, new RelayInfo(button, [], [], [], []));
        Require(zevior.HairItemID == 0x425A && zevior.HairHue == 0x763 && zevior.Hue == 0x06E4 && Gold == 10000,
            $"Unexpected horn purchase: cut={zevior.HairItemID:X} hue={zevior.HairHue:X} skin={zevior.Hue:X} gold={Gold}");
        Require(StylistCatalogue.TryDecodeCompanion(zevior.CurrentPortrait, out var look, out int cut, out int column)
            && look.Race == 3 && cut == 2 && column == 0, "Wrong horn portrait");
        StylistMirrorGump.Open(Player, Stylist, zevior);
        Reply(3);
        Require(MercenaryCare.ParkAtInn(Player, zevior), "Failed to park Zevior");
        Reply(1);
        Require(Gold == 10000 && zevior.HairItemID == 0x425A, "A parked companion accepted a stale quote");
        Join(nightwind);
        StylistMirrorGump.Open(Player, Stylist, nightwind);
        Reply(2); // Long → Crop → Bald.
        Reply(2);
        Reply(1);
        Require(nightwind.HasPaidStyle && nightwind.HairItemID == 0 && Gold == 0, "Nightwind’s new cut did not apply");
        Require(MercenaryCare.CanReadVitals(Player, nightwind) && !MercenaryCare.CanReadVitals(Player, zevior),
            "Vitals contract ownership mismatch");
        CheckPurchase();
        ScriptedDialogue.SendStoryState(Player);
    }

    private static void Register(string action, Action run)
    {
        string name = "stylist-" + action;
        ConsoleInputHandler.RegisterCommand(name, "Inspect the in-game stylist prototype",
            _ => Core.LoopContext.Post(() =>
            {
                try { run(); Log.Information("{Command}: passed", name); }
                catch (Exception ex) { Log.Error(ex, "{Command}: failed", name); }
            }));
    }
    private static void Require(bool ok, string problem) { if (!ok) throw new InvalidOperationException(problem); }
}
