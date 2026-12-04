// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Logging;
using Entry = Sanctuary.StoryJournal.CompanionEntry;

namespace Sanctuary.Integration;

public static class CitadelPactChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(CitadelPactChecks));
    public static void Configure()
    {
        Register("citadel-pact-check", Check);
        Register("citadel-pact-reload-check", Reload);
    }
    private static void Register(string name, Action check) => ConsoleInputHandler.RegisterCommand(name, name, _ =>
        Core.LoopContext.Post(() =>
        {
            try { check(); Log.Information("{Command}: passed", name); }
            catch (Exception e) { Log.Error(e, "{Command}: failed", name); }
        }));
    private sealed class Roll(int value) : Random { public override int Next(int limit) => value % limit; }
    private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    private static void Check()
    {
        var gates = World.Items.Values.OfType<PactDungeonPassage>().ToArray();
        var gate = gates.Single(g => g.Name.Contains("Iron Reed Citadel"));
        Require(gates.Length == 10, "Missing dungeon passages");
        foreach (var portal in gates)
        {
            Require(portal.Map.CanFit(portal.Location, 16, checkMobiles: false) && portal.MapDest.CanFit(portal.PointDest, 16, checkMobiles: false), $"Unusable {portal.Location} to {portal.PointDest}");
        }
        var lord = World.Mobiles.Values.OfType<CitadelDaimyo>().Single();
        Require(lord.Map.CanFit(lord.Location, 16, checkMobiles: false) && lord.Region.IsPartOf("The Citadel") && lord.HumanForm
            && lord.Weapon is NoDachi && lord.Grade == EncounterGrade.SuperUnique && lord.Basis.Level == 90, "Citadel lord");
        var p = new PlayerMobile { Name = "Citadel pact fixture", Body = 400, Player = true };
        foreach (var (from, to, area, map) in new (Point3D, Point3D, Rectangle2D, Map)[]
        {
            (new(107, 1884, 0), lord.Location, new(60, 1855, 136, 136), Map.Malas),
            (new(67, 337, -1), new(66, 352, -7), new(40, 320, 170, 110), Map.Malas),
            (new(63, 524, -1), ZentoSuccession.Lookout, new(40, 430, 170, 153), Map.Malas),
            (ZentoSuccession.Lookout, new(103, 556, -8), new(40, 430, 170, 153), Map.Malas),
            (new(76, 691, -1), new(110, 649, -1), new(40, 585, 170, 135), Map.Malas),
            (new(2113, 830, -16), new(2113, 1017, -30), new(2032, 808, 168, 256), Map.Ilshenar)
        })
            BritainStoryChecks.Walkable(p, from, area, to, map);
        p.AddItem(new Backpack());
        ClassCreation.Profiles.Assign(p, DiabloClass.Barbarian);
        p.MoveToWorld(gate.Location, gate.Map);
        var ally = new Fujimoto();
        ally.AddItem(new Backpack());
        Require(ally.SetControlMaster(p) && MercenaryCare.Register(p, ally, 1), "Register the ronin");
        ally.MoveToWorld(p.Location, p.Map);
        ally.ControlOrder = OrderType.Guard;
        gate.DoTeleport(p);
        Require(ally.Map == gate.MapDest && p.Map == gate.MapDest, "Companion failed to enter the Citadel");
        var ronin = new Ronin();
        ronin.MoveToWorld(p.Location, p.Map);
        var corpse = new Corpse(ronin, []);
        corpse.MoveToWorld(ronin.Location, ronin.Map);
        Fujimoto.RecogniseBodyguard(p, corpse, new Roll(5));
        Require(!ally.IdentifiedBodyguard, "5 percent upper boundary");
        ClassCreation.Profiles.AdvanceLevel(p, 4);
        RegionalGamblingChecks.WithDialogueConnection(p, () => ally.BeginConversation(p));
        Require(!Fujimoto.Knows(p, Entry.RetainerRecognised), "Trust alone unlocked the clue");
        // Exercise the reverse order with the discovery still unrolled.
        ally.LevelsTogether = 0;
        ronin.LastKiller = ally;
        RewardLife.Process(ronin, corpse, new Roll(4));
        RegionalGamblingChecks.WithDialogueConnection(p, () => ally.BeginConversation(p));
        Require(ally.IdentifiedBodyguard && !Fujimoto.Knows(p, Entry.RetainerRecognised), "Private recognition disclosed early");
        ronin.Delete(); corpse.Delete();
        ClassCreation.Profiles.AdvanceLevel(p, 6);
        lord.Damage(lord.HitsMax / 2 - 2, ally);
        Require(lord.HumanForm, "Premature reveal");
        SkillHealth.Damage(ally, lord, 4 * 256);
        Require(!lord.HumanForm && lord.Body.BodyID == 9 && lord.Hits == lord.HitsMax && lord.Grade == EncounterGrade.SuperUnique
            && lord.FindDamageEntryFor(ally) != null && lord.Basis.Level == 90, "Half-health transformation lost stats or credit");
        Require(!Fujimoto.Knows(p, Entry.FalseDaimyo), "Unrevealed story advanced");
        var burst = new CitadelDaimyo();
        burst.MoveToWorld(lord.Location, lord.Map);
        burst.Damage(burst.HitsMax + 1, ally);
        Require(burst.Alive && !burst.Deleted && !burst.HumanForm && burst.Hits == burst.HitsMax, "Lethal blow bypassed the daemon phase");
        burst.Delete();
    }

    private static void Reload()
    {
        var p = World.Mobiles.Values.OfType<PlayerMobile>().Single(m => m.Name == "Citadel pact fixture");
        var ally = (Fujimoto)MercenaryCare.ActiveStoryCompanion(p);
        var lord = World.Mobiles.Values.OfType<CitadelDaimyo>().Single();
        Require(ally.IdentifiedBodyguard && ally.LevelsTogether == 2 && !Fujimoto.Knows(p, Entry.RetainerRecognised)
            && !lord.HumanForm && lord.Hits == lord.HitsMax, "Lost private clue or daemon phase across restart");
        p.MoveToWorld(lord.Location, lord.Map);
        ally.MoveToWorld(p.Location, p.Map);
        Require(ally.SetControlMaster(p), "Could not resume travelling together");
        ClassCreation.Profiles.AdvanceLevel(p, 7);
        RegionalGamblingChecks.WithDialogueConnection(p, () => ally.BeginConversation(p));
        Require(Fujimoto.Knows(p, Entry.RetainerRecognised), "Clue and trust did not unlock the invitation");
        lord.Damage(lord.HitsMax + 1, p);
        Require(lord.Deleted && Fujimoto.Knows(p, Entry.FalseDaimyo), "Victory did not identify the impostor");
        RegionalGamblingChecks.WithDialogueConnection(p, () =>
        {
            ally.BeginConversation(p);
            RegionalGamblingChecks.Answer(p, 2);
            RegionalGamblingChecks.Answer(p, 0);
            Require(RegionalGamblingChecks.Page(p).Line.Contains("porcelain"), "Missing Iron Reed recollection");
            RegionalGamblingChecks.Answer(p, 0);
            RegionalGamblingChecks.Answer(p, 0);
            Require(RegionalGamblingChecks.Page(p).Line.Contains("avenging him was mine"), "Missing distinction between oath and revenge");
        });
        var gambler = World.Mobiles.Values.OfType<Shigemori>().Single(g => g.Map == Map.Tokuno);
        p.MoveToWorld(gambler.Location, gambler.Map);
        RegionalGamblingChecks.WithDialogueConnection(p, () =>
        {
            gambler.BeginConversation(p);
            Require(!RegionalGamblingChecks.Page(p).Replies.Any(r => r.Text.Contains("murders")), "Shigemori told the story without Fujimoto");
            ally.MoveToWorld(p.Location, p.Map);
            gambler.BeginConversation(p);
            RegionalGamblingChecks.Page(p).Replies.Single(r => r.Text.Contains("murders")).Select(p, gambler);
            Require(RegionalGamblingChecks.Page(p).Line.Contains("dojo") && !Fujimoto.Knows(p, Entry.ShigemoriWitness), "Premature runner clue");
            RegionalGamblingChecks.Answer(p, 0);
            RegionalGamblingChecks.Answer(p, 0);
        });
        Require(Fujimoto.Knows(p, Entry.ShigemoriWitness), "Missed the runner clue");
        var sister = World.Mobiles.Values.OfType<Sayaka>().Single(a => !a.AtCourt);
        var ruler = World.Mobiles.Values.OfType<Sayaka>().Single(a => a.AtCourt);
        var brother = World.Mobiles.Values.OfType<HarunobuAtCourt>().Single();
        var lookout = World.Mobiles.Values.OfType<FoldedFanLookout>().Single();
        p.MoveToWorld(sister.Location, sister.Map);
        ally.MoveToWorld(p.Location, p.Map);
        var stranger = new PlayerMobile { Name = "Another witness", Player = true, Body = 400 };
        stranger.MoveToWorld(p.Location, p.Map);
        Require(!p.CanSee(lookout) && p.CanSee(sister) && !lookout.IsEnemy(ally)
            && stranger.CanSee(lookout) && !stranger.CanSee(sister), "Lookout phase leaked between Avatars");
        RegionalGamblingChecks.WithDialogueConnection(p, () =>
        {
            sister.OnMovement(p, new(p.X - 10, p.Y, p.Z));
            Require(RegionalGamblingChecks.Page(p).Line.Contains("Lady Sayaka"), "Missing approach reveal");
            RegionalGamblingChecks.Answer(p, 0);
            RegionalGamblingChecks.Answer(p, 0);
            RegionalGamblingChecks.Answer(p, 0);
        });
        Require(!p.CanSee(sister) && !p.CanSee(lookout) && Fujimoto.Knows(p, Entry.SisterUndercover), "Sister remained in dojo");
        var spawner = World.Items.Values.OfType<DojoLastLantern>().Single();
        spawner.Respawn();
        var dancer = World.Mobiles.Values.OfType<FoxPactEncounter>().Single(d => d.Dungeon.Id == FoxPactEncounter.Lantern);
        p.MoveToWorld(dancer.Location, dancer.Map); ally.MoveToWorld(p.Location, p.Map);
        dancer.Damage(dancer.HitsMax + 1, ally);
        Require(ZentoSuccession.Returned(p) && !ZentoSuccession.Returned(stranger), "Wrong Avatar received the court transition");
        p.MoveToWorld(ruler.Location, ruler.Map);
        stranger.MoveToWorld(ruler.Location, ruler.Map);
        Require(p.CanSee(ruler) && p.CanSee(brother) && !stranger.CanSee(ruler) && !stranger.CanSee(brother) &&
            ruler.InRange(brother, 1) && ruler.Map.CanFit(brother.Location, 16, checkMobiles: false), "Siblings missing or visible too early");
        RegionalGamblingChecks.WithDialogueConnection(p, () =>
        {
            brother.BeginConversation(p);
            RegionalGamblingChecks.Answer(p, 0);
            Require(RegionalGamblingChecks.Page(p).Line.Contains("I’m happy"), "Missing Harunobu’s consent");
        });
        stranger.Delete();
        var chapter = StoryJournal.Read(StoryJournal.Contents.Single(t => t.Id == StoryJournal.Fujimoto),
            ClassCreation.Profiles.Discoveries(p.Serial), ClassCreation.Profiles.DiscoveryOrder(p.Serial), default, default, DateTimeOffset.UtcNow);
        Require(chapter.Status == StoryJournal.Status.Completed && chapter.Entries.Last().Title == "Two Cushions", "Succession missing from the journal");
    }
}
