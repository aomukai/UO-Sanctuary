// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
using Entry = Sanctuary.StoryJournal.CompanionEntry;

namespace Sanctuary.Integration;

public static class FoxPactChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(FoxPactChecks));
    public static void Configure()
    {
        ConsoleInputHandler.RegisterCommand("dojo-blade-check", "Exercise the dojo boss’s blade attacks", _ =>
            Core.LoopContext.Post(CheckBlades));
        Register("fox-pact-check", Check);
        Register("fox-pact-reload-check", Reload);
    }
    private static void Register(string command, Action check) => ConsoleInputHandler.RegisterCommand(command, command, _ =>
        Core.LoopContext.Post(() =>
        {
            try { check(); Log.Information("{Command}: passed", command); }
            catch (Exception e) { Log.Error(e, "{Command}: failed", command); }
        }));

    private static void Require(bool pass, string reason)
    {
        if (!pass) throw new InvalidOperationException(reason);
    }

    private static FoxPactEncounter Boss(string role) => World.Mobiles.Values.OfType<FoxPactEncounter>().Single(b => b.Dungeon.Id == role);
    private static void JoinBoss(PlayerMobile p, RedMoon fox, FoxPactEncounter boss)
    {
        p.MoveToWorld(boss.Location, boss.Map);
        fox.MoveToWorld(boss.Location, boss.Map);
        boss.AIObject.AITimer.Stop();
        fox.AIObject.AITimer.Stop();
    }
    private static void CheckBlades()
    {
        var boss = Boss(FoxPactEncounter.Lantern);
        var player = ClassSkillChecks.Player(DiabloClass.Barbarian);
        int startingLife = 0;
        try
        {
            // No ordinary swing can land from four tiles. The travelling sentinel must reach the target itself.
            player.MoveToWorld(new(boss.X + 4, boss.Y, boss.Z), boss.Map);
            boss.AIObject.AITimer.Stop();
            boss.CantWalk = true;
            boss.Combatant = player;
            boss.NextCombatTime = Core.TickCount + 60000;
            startingLife = SkillHealth.Balance256(player);
            boss.OnThink();
            Require(SkillHealth.Balance256(player) == startingLife, "Ranged blade struck before crossing the lane");
            Timer.DelayCall(TimeSpan.FromSeconds(1.25), () =>
            {
                try
                {
                    Require(SkillHealth.Balance256(player) < startingLife, "Blade Sentinel never struck along its lane");
                    player.MoveToWorld(boss.Location, boss.Map);
                    int before = SkillHealth.Balance256(player);
                    boss.Combatant = player;
                    boss.OnThink();
                    Require(SkillHealth.Balance256(player) < before, "Blade Shield failed to pulse on an adjacent enemy");
                    var origin = boss.Location;
                    using (new CombatRandom()) boss.OnDamage(1, player, false);
                    Require(!boss.InRange(origin, 2) && boss.InRange(origin, 3), "Fan dancer did not sidestep three tiles");
                    Log.Information("dojo-blade-check: passed");
                }
                catch (Exception e) { Log.Error(e, "dojo-blade-check: failed"); }
                finally { boss.Combatant = null; boss.CantWalk = false; boss.Location = boss.Home; player.Delete(); }
            });
        }
        catch (Exception e) { player.Delete(); Log.Error(e, "dojo-blade-check: failed"); }
    }

    private static void Check()
    {
        var dojo = Boss(FoxPactEncounter.Lantern);
        var blood = Boss(FoxPactEncounter.Incubus);
        Require(dojo.Basis.Level == 90 && dojo.Body.BodyID == 247 && blood.Basis.Level == 95 && blood.Grade == EncounterGrade.SuperUnique
            && dojo.EncounterProfile.Resistances.Lightning == 100 && blood.EncounterProfile.Resistances.Poison == 100
            && dojo.Region.IsPartOf("Fan Dancer's Dojo") && blood.Map == Map.Ilshenar
            && blood.Map.CanFit(blood.Location, 16, checkMobiles: false) && dojo.Map.CanFit(dojo.Location, 16, checkMobiles: false), "Boss placement or stats");
        Require(blood.Body.BodyID == 400 && blood.FindItemOnLayer(Layer.Arms) is BoneArms && blood.FindItemOnLayer(Layer.Pants) is BoneLegs
            && blood.FindItemOnLayer(Layer.Neck) is Necklace && blood.FindItemOnLayer(Layer.OneHanded)?.ItemID == 0xA289, "Incubus costume");

        var p = new PlayerMobile { Name = "Blood pact fixture", Player = true, Body = 400 };
        p.AddItem(new Backpack());
        ClassCreation.Profiles.Assign(p, DiabloClass.Druid);
        var host = World.Mobiles.Values.OfType<RedMoon>().Single(f => f.Map == Map.Tokuno && f.Location == ZentoCourt.Roadside);
        p.MoveToWorld(host.Location, host.Map);
        RegionalGamblingChecks.WithDialogueConnection(p, () => host.Script[4].Replies[0].Select(p, host));
        var fox = (RedMoon)MercenaryCare.ActiveStoryCompanion(p);
        Require(fox != null && fox.TravellingWith(p), "Roadside recruitment");
        JoinBoss(p, fox, dojo);
        ClassCreation.Profiles.AdvanceLevel(p, 3);
        RegionalGamblingChecks.WithDialogueConnection(p, () => fox.BeginConversation(p));
        RedMoon.EncounterScene(p, dojo, true);
        Require(fox.LevelsTogether == 2 && !RedMoon.Knows(p, Entry.FoxConfided) && !RedMoon.Knows(p, Entry.FoldedFanPact), "Early clue or trust");
        ClassCreation.Profiles.AdvanceLevel(p, 4);
        RegionalGamblingChecks.WithDialogueConnection(p, () =>
        {
            fox.BeginConversation(p);
            Require(RegionalGamblingChecks.Page(p).Line.Contains("I’m a fox"), "Unwitnessed confession");
            RegionalGamblingChecks.Answer(p, 1);
            Require(RegionalGamblingChecks.Page(p).Line.Contains("keep out of my way"), "Missing answer about honesty");
            foreach (byte choice in new byte[] { 0, 0, 0, 0, 0 }) RegionalGamblingChecks.Answer(p, choice);
            Require(RegionalGamblingChecks.Page(p).Line.Contains("older ones"), "Fox questions did not lead back to the clan story");
        });
        fox.MoveToWorld(ZentoCourt.Roadside, Map.Tokuno);
        RedMoon.EncounterScene(p, dojo, true);
        Require(!RedMoon.Knows(p, Entry.FoldedFanPact), "Benched fox got the pact");
        JoinBoss(p, fox, dojo);
        dojo.Damage(dojo.HitsMax + 100, fox);
        Require(RedMoon.Knows(p, Entry.FoldedFanPact), "Dojo death via companion did not credit the owner");

        JoinBoss(p, fox, blood);
        blood.Combatant = p;
        blood.OnThink();
        Require(RedMoon.Knows(p, Entry.BloodChallenge), "Vareth did not recognise the fox");
        fox.Combatant = blood;
        var order = fox.ControlOrder;
        Require(blood.CharmFollower(p) && CombatStuns.Remaining(fox) is > 9850 and <= 10000 && fox.Combatant == null
            && fox.ControlMaster == p && fox.ControlOrder == order, "Charm did not pause the follower for ten seconds");
        blood.Hits = blood.HitsMax / 4;
        Require(blood.WavesDue == 3 && blood.Arrived == 0 && blood.CallDue > Core.Now, "Skipped thresholds or no warning");
        blood.Hits = blood.HitsMax;
        for (int i = 1; i <= 3; i++)
        {
            blood.CallDue = Core.Now.AddSeconds(-1);
            blood.OnThink();
            Require(blood.Arrived == i * 5, "Incorrect wave size at wave " + i);
        }
        var adds = World.Mobiles.Values.OfType<FoxPactEncounter>().Where(a => a.GroupLeader == blood.Serial.Value).ToArray();
        Require(adds.Length == 15 && adds.Any(a => a.Race == Race.Elf) && adds.Any(a => a.Race == Race.Human)
            && adds.All(a => a.Female && a.Basis.Level == 75 && a.Weapon is Fists && a.FindItemOnLayer(Layer.InnerTorso) == null),
            "Incorrect sworn attendants");
        blood.Hits = blood.HitsMax / 5;
        Require(blood.CallDue == default, "Waves repeated on healing");
        blood.Damage(blood.HitsMax + 100, p);
        Require(RedMoon.Knows(p, Entry.IncubusHeart) && fox.Backpack.Items.OfType<VarethHeart>().Count() == 1
            && adds.All(a => a.Deleted), "Finale, physical trophy or attendant cleanup failed");
        RegionalGamblingChecks.WithDialogueConnection(p, () =>
        {
            fox.RecountInvestigation(p);
            RegionalGamblingChecks.Answer(p, 0);
            RegionalGamblingChecks.Answer(p, 0);
            Require(RegionalGamblingChecks.Page(p).Line.Contains("My sister"), "Missing plans for the kits");
        });
        var pending = new FoxPactEncounter(FoxPactEncounter.Incubus) { Name = "Pact persistence fixture" };
        pending.MoveToWorld(new(2113, 1017, -30), Map.Ilshenar);
        pending.Hits = pending.HitsMax / 2;
        pending.CallDue = Core.Now.AddHours(1);
        p.MoveToWorld(ZentoCourt.Exchange, Map.Tokuno);
        fox.MoveToWorld(ZentoCourt.Exchange, Map.Tokuno);
    }

    private static void Reload()
    {
        var p = World.Mobiles.Values.OfType<PlayerMobile>().Single(m => m.Name == "Blood pact fixture");
        var fox = (RedMoon)MercenaryCare.ActiveStoryCompanion(p);
        var chapter = StoryJournal.Read(StoryJournal.Contents.Single(t => t.Id == StoryJournal.RedMoon), ClassCreation.Profiles.Discoveries(p.Serial),
            ClassCreation.Profiles.DiscoveryOrder(p.Serial), default, default, DateTimeOffset.UtcNow);
        Require(chapter.Status == StoryJournal.Status.Completed && chapter.Entries.Last().Title == "Something to Take Home"
            && fox.LevelsTogether == 3 && fox.Backpack.Items.OfType<VarethHeart>().Count() == 1, "Lost ending or trophy");
        var pending = World.Mobiles.Values.OfType<FoxPactEncounter>().Single(b => b.Name == "Pact persistence fixture");
        Require(pending.WavesDue == 2 && pending.Arrived == 0 && pending.CallDue > Core.Now, "Lost pending threshold warnings");
        pending.CallDue = Core.Now.AddSeconds(-1);
        pending.OnThink();
        Require(pending.Arrived == 5 && pending.CallDue > Core.Now, "Saved wave did not resume");
        Require(World.Items.Values.OfType<BloodIncubus>().Count() == 1 && World.Items.Values.OfType<DojoLastLantern>().Count() == 1,
            "Duplicate spawner after restart");
    }
}
