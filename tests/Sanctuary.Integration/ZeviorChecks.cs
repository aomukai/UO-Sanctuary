// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class ZeviorChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(ZeviorChecks));
    public static void Configure()
    {
        ConsoleInputHandler.RegisterCommand("zevior-check", "Check Ice rescue, injury and six spells", _ =>
            Core.LoopContext.Post(() => Step(Check().GetEnumerator())));
        ConsoleInputHandler.RegisterCommand("zevior-reload-check", "Check saved rescue outcomes and healer visit", _ => Core.LoopContext.Post(() =>
        {
            try
            {
                var host = Resident();
                var who = Player("Ice rescue fixture");
                var z = World.Mobiles.Values.OfType<Zevior>().Single(m => MercenaryCare.States.TryGetValue(m.Serial, out var st) && st.Owner == who.Serial);
                Require(z.WoundedWing && !host.VisibleTo(who) && !host.VisibleTo(Player("Ice refusal fixture")), "Saved wound or permanent choice was lost");
                var healer = World.Mobiles.Values.OfType<NewHavenHealer>().First();
                Require(PersistentMinions.FindPosition(healer.Map, healer.Location, healer.InLOS, out var tile), "No healer approach");
                who.MoveToWorld(tile, healer.Map);
                who.ClaimAutoStabledPets();
                z.MoveToWorld(tile, healer.Map);
                int reduced = z.HitsMax;
                RegionalGamblingChecks.WithDialogueConnection(who, () =>
                {
                    Require(z.ActiveOwner == who && healer.InRange(who,4) && healer.InRange(z,4) && healer.InRange(NewHavenHealer.House,3)
                        && healer.InLOS(who) && healer.InLOS(z) && healer.CanSee(who) && healer.CanSee(z),
                        $"Invalid reunion approach: owner {z.ActiveOwner}, master {z.ControlMaster}, stabled {z.IsStabled}, healer {healer.Location}, Zevior {z.Location}, Avatar {who.Location}, LOS {healer.InLOS(who)}/{healer.InLOS(z)}, visible {healer.CanSee(who)}/{healer.CanSee(z)}");
                    z.VisitHealer();
                    Require(z.WoundedWing && RegionalGamblingChecks.Page(who).Speaker?.Name == "Merryn", "Merryn did not open the reunion on approach");
                    RegionalGamblingChecks.Answer(who, PortraitProtocol.Leave);
                    Require(z.WoundedWing, "Closing the dialogue treated the wound");
                    healer.OnDoubleClick(who);
                    for (int i = 0; i < 5; i++) RegionalGamblingChecks.Answer(who, 0);
                    RegionalGamblingChecks.Answer(who, 0);
                    Require(RegionalGamblingChecks.Page(who).Line.Contains("wing was rather obvious"), "Missing post-treatment exchange");
                    z.BeginConversation(who);
                    RegionalGamblingChecks.Answer(who, 1);
                    Require(RegionalGamblingChecks.Page(who).Line.Contains("fair versions"), "Cannot ask about the book after treatment");
                });
                Require(!z.WoundedWing && z.HitsMax / 2 == reduced && z.Hits == z.HitsMax
                    && ClassCreation.Profiles.Discoveries(who.Serial).HasFlag(StoryDiscoveries.ZeviorTreated), "Healer did not set the wing for the uninjured Avatar");
                var chapter = Journal(who);
                Require(chapter.Status == StoryJournal.Status.Completed && chapter.Entries.Count == 3 &&
                    Journal(Player("Ice refusal fixture")).Status == StoryJournal.Status.Closed, "Rescue and refusal journals did not survive reload");
                Log.Information("zevior-reload-check: passed");
            }
            catch (Exception e) { Log.Error(e, "zevior-reload-check: failed"); }
        }));
    }
    private static StoryJournal.Chapter Journal(PlayerMobile p) => StoryJournal.Read(StoryJournal.Contents.Single(t => t.Id == StoryJournal.Zevior),
        ClassCreation.Profiles.Discoveries(p.Serial), ClassCreation.Profiles.DiscoveryOrder(p.Serial), default, default, DateTimeOffset.UtcNow);
    private static Zevior Resident() => World.Mobiles.Values.OfType<Zevior>().Single(z => z.Map == Map.Trammel && !z.Recruited && z.Location == Zevior.Ledge);
    private static PlayerMobile Player(string name) => World.Mobiles.Values.OfType<PlayerMobile>().Single(p => p.Name == name);
    private static void Require(bool okay, string why) { if (!okay) throw new InvalidOperationException(why); }
    private static void Step(IEnumerator<TimeSpan> check)
    {
        try
        {
            if (check.MoveNext()) Timer.DelayCall(check.Current, () => Step(check));
            else { check.Dispose(); Log.Information("zevior-check: passed"); }
        }
        catch (Exception e) { check.Dispose(); Log.Error(e, "zevior-check: failed"); }
    }
    private static IEnumerable<TimeSpan> Check()
    {
        var host = Resident();
        Require(host.Map.CanFit(host.Location, 16, checkMobiles:false) &&
            PersistentMinions.FindPosition(host.Map, host.Location, host.InLOS, out _), "No clear approach to the explorer");
        var other = ClassSkillChecks.Player(DiabloClass.Barbarian);
        var owner = ClassSkillChecks.Player(DiabloClass.Druid);
        other.Name = "Ice refusal fixture";
        owner.Name = "Ice rescue fixture";
        void Meet(PlayerMobile p, int choice)
        {
            Require(PersistentMinions.FindPosition(host.Map, host.Location, at => host.InRange(at, 2) && host.InLOS(at), out var tile), "No dialogue tile");
            p.MoveToWorld(tile, host.Map);
            RegionalGamblingChecks.WithDialogueConnection(p, () => {
                host.BeginConversation(p);
                Require(RegionalGamblingChecks.Page(p).Line.Contains("copper"), "Missing book introduction");
                host.Script[2].Replies[choice].Select(p, host);
            });
        }
        Meet(other, 1);
        Require(!host.VisibleTo(other) && host.VisibleTo(owner) && !MercenaryCare.HasContract<Zevior>(other), "Refusal affected another Avatar or left a contract");
        Meet(owner, 0);
        var z = (Zevior)MercenaryCare.ActiveStoryCompanion(owner);
        Require(z.WoundedWing && !host.VisibleTo(owner) && z.Class == DiabloClass.Druid && z.HitsMax == z.HitsMaxSeed / 2, "Recruitment or Druid growth failed");
        Require(Journal(owner).NextStep.Contains("Britannia") && !Journal(owner).Entries.Any(e => e.Body.Contains("New Haven")),
            "Journal gave away Merryn's town or omitted the lead");
        z.Hits = int.MaxValue;
        SkillHealth.Heal(z, 1000000);
        Require(z.Hits == z.HitsMax && SkillHealth.Maximum256(z) == z.HitsMax * 256, "Healing bypassed wound cap");
        var skills = CompanionCharacterStats.Skills(z, 99);
        Require(skills.Length == 6 && skills.Take(4).Select(s => s.First).Distinct().Count() == 4 && z.InnateArmor?.Rank == 20 && z.ManaMax == 0, "Missing skill rows, armour or zero mana");
        FixtureSpace.Corridor(owner, 6100, 15);
        z.MoveToWorld(new(owner.X + 1, owner.Y, owner.Z), owner.Map);
        z.AIObject.AITimer.Stop();
        var foe = new HythlothEncounter(HythlothRole.RoyalSoldier) { CantWalk = true, NoKillAwards = true };
        var second = new HythlothEncounter(HythlothRole.RoyalSoldier) { CantWalk = true, NoKillAwards = true };
        try
        {
            void Place(BaseCreature m, int x)
            {
                m.MoveToWorld(new(owner.X + x, owner.Y, owner.Z), owner.Map);
                m.SetHits(20000); m.Hits = m.HitsMax;
                m.AIObject.AITimer.Stop();
                m.NextCombatTime = Core.TickCount + 60000;
            }
            Place(foe, 4);
            Place(second, 5);
            owner.Hits = owner.HitsMax / 3;
            int wounded = owner.Hits;
            z.Combatant = foe;
            z.OnThink();
            Require((z.Spell as Server.Spells.Spell)?.Info.Name == "Cleansing Winds", $"First cast while the Avatar is hurt was {(z.Spell as Server.Spells.Spell)?.Info.Name}");
            yield return TimeSpan.FromSeconds(2.1);
            Require(owner.Hits > wounded + 1 && z.Mana == 0 && foe.Hits == foe.HitsMax, "Winds did not heal the Avatar");
            z.NextSpellTime = Core.TickCount;
            z.OnThink();
            Require((z.Spell as Server.Spells.Spell)?.Info.Name == "Hail Storm", $"Did not pick Hail Storm against a group: {(z.Spell as Server.Spells.Spell)?.Info.Name}");
            yield return TimeSpan.FromSeconds(2.3);
            Require(second.Hits < second.HitsMax && foe.Hits < foe.HitsMax, "Hail did not hit both foes");
            int before = foe.Hits;
            z.NextSpellTime = Core.TickCount;
            Require(NpcUoCombat.TryCast(z, foe, NpcUoAbilityBank.Find("Bombard")), "Bombard refused enemy");
            yield return TimeSpan.FromSeconds(2.1);
            Require(foe.Hits < before, "Bombard did not land");
            before = foe.Hits;
            z.NextSpellTime = Core.TickCount;
            Require(NpcUoCombat.TryCast(z, foe, NpcUoAbilityBank.Find("Nether Bolt")), "Nether Bolt refused enemy");
            yield return TimeSpan.FromSeconds(1.2);
            Require(foe.Hits < before && !NpcUoCombat.TryCast(z, owner, NpcUoAbilityBank.Find("Nether Bolt")), "Bolt missed or targeted the Avatar");
            z.StormTick(99);
            Require(CombatStuns.Remaining(foe) is > 0 and <= 1000 || CombatStuns.Remaining(second) is > 0 and <= 1000, "Storm did not deliver a one-second stun");
            SorceressEffects.MeleeHit(foe, z, 10, false);
            Require(FreezeStates.Shattered(foe) || ColdStates.OtherRate(foe) != 0, "Frozen Armour did not retaliate");
        }
        finally { foe.Delete(); second.Delete(); z.Combatant = null; }
    }
}
