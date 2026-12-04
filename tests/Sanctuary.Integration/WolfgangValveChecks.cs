// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
using Entry = Sanctuary.StoryJournal.CompanionEntry;

namespace Sanctuary.Integration;

public static class WolfgangValveChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(WolfgangValveChecks));
    public static void Configure()
    {
        Register("wolfgang-valve-check", Check);
        Register("wolfgang-valve-reload-check", Reload);
    }
    private static void Register(string name, Action check) => ConsoleInputHandler.RegisterCommand(name, name,
        _ => Core.LoopContext.Post(() =>
        {
            try { check(); Log.Information("{Command}: passed", name); }
            catch (Exception e) { Log.Error(e, "{Command}: failed", name); }
        }));
    private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }

    private static void Check()
    {
        var julia = World.Mobiles.Values.OfType<JuliaTheTinker>().Single();
        var bess = World.Mobiles.Values.OfType<BessWren>().Single(b => !b.InShop);
        Require(julia.Location == WolfgangQuest.Workshop && !julia.CanTeach, "Julia’s shop or services");
        foreach (var ending in new[] { Entry.WolfgangLeft, Entry.ValveRestored, Entry.BessApprentice, Entry.ValveTaken })
        {
            var p = new PlayerMobile { Name = "Valve " + ending, Player = true, Body = 400 };
            ClassCreation.Profiles.Assign(p, DiabloClass.Barbarian);
            ClassCreation.Profiles.Discover(p.Serial, StoryDiscoveries.IoloRetired);
            p.MoveToWorld(WolfgangQuest.Bench, Map.Trammel);
            var w = Wolfgang.Join(p);
            Require(w != null, "Recruitment");
            w.AIObject.AITimer.Stop();
            void Together(Point3D at) { p.MoveToWorld(at, Map.Trammel); w.MoveToWorld(at, Map.Trammel); }
            void Expect(Entry expected) => Require(WolfgangQuest.Stage(p) == expected, $"Expected {expected}, got {WolfgangQuest.Stage(p)}");
            void Click(params byte[] choices)
            {
                foreach (byte choice in choices) RegionalGamblingChecks.Answer(p, choice);
            }
            void Line(string value) => Require(RegionalGamblingChecks.Page(p).Line.Contains(value), "Expected dialogue about " + value);
            if (ending == Entry.WolfgangLeft)
                BritainStoryChecks.Walkable(p,new(6031,1494,5),new(6020,1420,160,105),bess.Location);
            Together(WolfgangQuest.Bench);
            // The stat handshake enables the production proximity prompts.
            var sessionType = typeof(StatNetwork).GetNestedType("Session", BindingFlags.NonPublic);
            var state = Activator.CreateInstance(sessionType, true);
            sessionType.GetField("Version").SetValue(state, StatProtocol.Version);
            ((IDictionary)typeof(StatNetwork).GetField("_sessions",BindingFlags.NonPublic | BindingFlags.Static).GetValue(null))[p.Serial] = state;
            RegionalGamblingChecks.WithDialogueConnection(p, () =>
            {
                julia.BeginConversation(p); Click(0,0); Expect(Entry.MissingValve); Click(PortraitProtocol.Leave);
                ClassCreation.Profiles.AdvanceLevel(p,3);
                w.BeginConversation(p); Line("ready"); Click(PortraitProtocol.Leave);
                if (ending == Entry.WolfgangLeft) ClassCreation.Profiles.RecordWolfgangTrust(p.Serial);
                else if (ending == Entry.ValveTaken) w.LevelCapSinceUtc = DateTime.UtcNow.AddDays(-8);
                else ClassCreation.Profiles.AdvanceLevel(p,4);
                w.BeginConversation(p); Click(0,0,1); Line("never recruit");
                Click(PortraitProtocol.Leave); Expect(Entry.MissingValve);
                w.BeginConversation(p); Click(0,0);
                if (ending == Entry.WolfgangLeft)
                {
                    Click(1,0); Expect(ending);
                    Require(Wolfgang.Join(p)==null && w.Map == Map.Internal && w.Backpack != null, "Recruited or lost retired inventory");
                    return;
                }
                Click(0); Expect(Entry.GuildPromise); Click(PortraitProtocol.Leave);
                Together(new(6031,1494,5)); w.NextStoryCheck = 0; WolfgangQuest.Observe(w);
                Expect(Entry.SewerDirections); Click(PortraitProtocol.Leave);
                Together(bess.Location); w.NextStoryCheck = 0; WolfgangQuest.Observe(w);
                Click(0,0,0,0); Expect(Entry.ValveBuyer); Line("Merrick Vale"); Click(PortraitProtocol.Leave);
                Together(new(1904,2687,7)); w.NextStoryCheck = 0; WolfgangQuest.Observe(w); Line("house");
                var sword = w.FindItemOnLayer(Layer.OneHanded);
                Click(0); Require(w.WorkSmock != null && sword.IsChildOf(w.GuardKit), "Disguise");
                Click(PortraitProtocol.Leave); Require(sword.Parent==w && w.GuardKit==null, "Closing early lost equipment");
                w.BeginConversation(p); Click(0,0,0); Expect(Entry.ValveTaken);
                Require(w.Backpack.Items.OfType<JuliaValvePlate>().Count() == 1, "Missing plate");
                if (ending == Entry.ValveTaken) return; // Save in plain clothes and reopen after reload.
                Click(PortraitProtocol.Leave); Expect(Entry.ValveEscape);
                Require(p.InRange(WolfgangQuest.Escape,1) && w.InRange(p,3) && w.WorkSmock == null && sword.Parent==w, "Getaway or gear");
                if (ending == Entry.BessApprentice)
                {
                    Click(0); Line("my word"); Click(0); Line("coat"); Click(0); Line("little girl");
                    Expect(Entry.ValveEscape);
                }
                Click(PortraitProtocol.Leave);
                if (ending == Entry.ValveRestored)
                {
                    Together(WolfgangQuest.Bench); julia.BeginConversation(p); Click(0); Line("blue bottles"); Click(0);
                }
                else
                {
                    Together(bess.Location); bess.BeginConversation(p); Click(0,0); Expect(Entry.BessReturns);
                    Click(PortraitProtocol.Leave); Require(p.InRange(julia,3),"Escorted return"); Line("Merrick Vale"); Click(0,0,0,0);
                }
                Expect(ending);
                Require(w.Backpack.FindItemByType<JuliaValvePlate>() == null, "Plate still in his kit");
                Require(w.AtPeace && w.CurrentPortrait==(ushort)NpcPortrait.WolfgangVeteran,"Veteran portrait");
            });
        }
    }
    private static void Reload()
    {
        foreach (var ending in new[]{Entry.WolfgangLeft,Entry.ValveRestored,Entry.BessApprentice,Entry.ValveTaken})
        {
            var p = World.Mobiles.Values.OfType<PlayerMobile>().Single(m=>m.Name=="Valve "+ending);
            if (p.Map == Map.Internal) p.MoveToWorld(p.LogoutLocation, p.LogoutMap);
            p.ClaimAutoStabledPets();
            Require(WolfgangQuest.Stage(p)==ending,"Lost quest progress for "+ending);
            var w = MercenaryCare.ActiveStoryCompanion(p) as Wolfgang;
            if (ending==Entry.WolfgangLeft) { Require(w==null && Wolfgang.Join(p)==null,"Departure lost"); continue; }
            Require(w!=null && w.GuardKit==null && w.WorkSmock==null && w.FindItemOnLayer(Layer.OneHanded) is BaseSword, $"Uniform after restart for {ending}, wolf {w?.Serial}, bag {w?.GuardKit?.Serial}, smock {w?.WorkSmock?.Serial}, weapon {w?.FindItemOnLayer(Layer.OneHanded)?.GetType()}, active {w?.ControlMaster?.Name}");
            if (ending==Entry.ValveTaken)
            {
                RegionalGamblingChecks.WithDialogueConnection(p,()=>{
                    w.BeginConversation(p); RegionalGamblingChecks.Answer(p,PortraitProtocol.Leave);
                    Require(WolfgangQuest.Stage(p)==Entry.ValveEscape,"Lost pending getaway");
                });
                continue;
            }
            var apprentice = World.Mobiles.Values.OfType<BessWren>().Single(b=>b.InShop);
            Require(apprentice.VisibleTo(p)==(ending==Entry.BessApprentice) && w.AtPeace,"Shared endings or lost veteran");
            var chapter = StoryJournal.Read(StoryJournal.Contents.Single(t=>t.Id==StoryJournal.Wolfgang),
                ClassCreation.Profiles.Discoveries(p.Serial),ClassCreation.Profiles.DiscoveryOrder(p.Serial),default,default,DateTimeOffset.UtcNow);
            var style = MercenaryCare.States[w.Serial];
            MercenaryCare.States[w.Serial] = style with { Styled = true };
            w.HairItemID = 0x203C;
            w.HairHue = 0x481;
            Require(StylistCatalogue.TryDecodeCompanion(w.CurrentPortrait, out var look, out int cut, out int dye)
                && look.Id == 1010 && cut == 1 && dye == 3, "Veteran lost his Linnet cut or dye");
            Require(chapter.Status==StoryJournal.Status.Completed,"Unfinished journal");
        }
    }
}
