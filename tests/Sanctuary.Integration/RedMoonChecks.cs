// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Mobiles;
using Server.Items;
using Server.Logging;

namespace Sanctuary.Integration;

public static class RedMoonChecks
{
    private const string Command = "red-moon-check";
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(RedMoonChecks));
    public static void Configure()
    {
        ConsoleInputHandler.RegisterCommand(Command, "Exercise Red Moon's introduction and combat", _ => Core.LoopContext.Post(() => Step(Check().GetEnumerator())));
        ConsoleInputHandler.RegisterCommand("red-moon-reload-check", "Verify the saved fox and her reveal", _ => Core.LoopContext.Post(() =>
        {
            try
            {
                var player = World.Mobiles.Values.OfType<PlayerMobile>().Single(p => p.Name == "Red Moon fixture");
                var fox = World.Mobiles.Values.OfType<RedMoon>().Single(f => MercenaryCare.States.TryGetValue(f.Serial, out var s) && s.Owner == player.Serial);
                Require(fox.RevealedToOwner && !fox.Hidden && !fox.IsBodyMod && fox.Weapon is Kama && !Images(fox).Any(), "Reload lost gear or reveal, or retained an illusion");
                CompanionJournal.RestoreIntroductions(player);
                var journal = StoryJournal.Read(StoryJournal.Contents.Single(t => t.Id == StoryJournal.RedMoon),
                    ClassCreation.Profiles.Discoveries(player.Serial), ClassCreation.Profiles.DiscoveryOrder(player.Serial), default, default, DateTimeOffset.UtcNow);
                Require(journal.Entries.Count == 3 && journal.Entries[2].Title == "A Fox in the Fight", "Fox journal lost its witnessed reveal");
                Log.Information("red-moon-reload-check: passed");
            }
            catch (Exception e) { Log.Error(e, "red-moon-reload-check: failed"); }
        }));
    }

    private static void Step(IEnumerator<TimeSpan> run)
    {
        try
        {
            if (run.MoveNext()) Timer.DelayCall(run.Current, () => Step(run));
            else { run.Dispose(); Log.Information("red-moon-check: passed"); }
        }
        catch (Exception e) { run.Dispose(); Log.Error(e, "red-moon-check: failed"); }
    }
    private static void Require(bool pass, string reason) { if (!pass) throw new InvalidOperationException(reason); }
    private static IEnumerable<Clone> Images(RedMoon fox) => World.Mobiles.Values.OfType<Clone>().Where(c => !c.Deleted && c.Caster == fox);
    private static IEnumerable<TimeSpan> Check()
    {
        var p = ClassSkillChecks.Player(DiabloClass.Druid);
        p.Name = "Red Moon fixture";
        p.AddItem(new Backpack());
        var host = World.Mobiles.Values.OfType<RedMoon>().Single(f => f.Location == ZentoCourt.Roadside && f.Map == Map.Tokuno);
        var body = World.Items.Values.OfType<FallenIronReed>().Single(i => i.Map == Map.Tokuno);
        Require(host.InRange(body, 1) && host.InLOS(body) && body.Location != host.Location &&
            host.Map.CanFit(host.Location, 16, checkMobiles: false), "The ronin or Red Moon is on an unusable tile");
        p.MoveToWorld(host.Location, host.Map);
        RegionalGamblingChecks.WithDialogueConnection(p, () =>
        {
            host.OnMovement(p, new(host.X - 5, host.Y, host.Z));
            var page = RegionalGamblingChecks.Page(p);
            Require(page.Line.Contains("brass bell"), "Approach did not start the roadside conversation");
            Require(page.Replies[1].Next == 5 && host.Script[5].Replies.Length == 0, "Leave did not lead to the end of the conversation");
            Require(!MercenaryCare.HasContract<RedMoon>(p), "Walking away recruited Red Moon");
            host.Script[4].Replies[0].Select(p, host);
        });
        var fox = (RedMoon)MercenaryCare.ActiveStoryCompanion(p);
        Require(fox != null && !host.VisibleTo(p) && fox.ControlOrder == OrderType.Guard && !fox.RevealedToOwner, "Recruitment state is wrong");
        var chapters = ClassCreation.Profiles.DiscoveryOrder(p.Serial);
        Require(chapters.Contains((byte)StoryJournal.CompanionEntry.NinjaJoined) && !chapters.Contains((byte)StoryJournal.CompanionEntry.FoxRevealed),
            "Red Moon's journal disclosed her form before a witnessed shift");
        var kit = CompanionCharacterStats.Skills(fox, 99);
        Require(kit.Length == 6 && kit.Select(k => k.Ability).Distinct().Count() == 6 && fox.BlockChance > 0
            && fox.BlockChance == kit.Single(k => k.Ability == CombatAbility.WeaponBlock).First && RedMoon.Mastery((BaseWeapon)fox.Weapon, 99) != null,
            $"Claw passives missing, equipped {fox.Weapon} and block {fox.BlockChance}");
        var starter = (BaseWeapon)fox.FindItemOnLayer(Layer.OneHanded);
        fox.Backpack.DropItem(starter);
        Require(fox.BlockChance == 0, "Weapon Block survived removal of the second weapon");
        foreach (var replacement in new BaseWeapon[] { new Sai(), new Tessen(), new Tekagi() })
        {
            ClassGear.Profiles.Convert(replacement);
            fox.Backpack.DropItem(replacement);
            Require(fox.EquipItem(replacement) && RedMoon.Mastery(replacement, 99) != null && fox.BlockChance == 58,
                $"Could not use {replacement.GetType().Name} with a kama");
            fox.Backpack.DropItem(replacement);
        }
        Require(fox.EquipItem(starter), "Could not restore the starter kama");
        FixtureSpace.Corridor(p, 6075, 16);
        fox.MoveToWorld(new(p.X, p.Y - 1, p.Z), p.Map);
        fox.AIObject.AITimer.Stop();
        var mob = new HythlothEncounter(HythlothRole.RoyalSoldier) { CantWalk = true, NoKillAwards = true };
        using var rolls = new CombatRandom(0.01);
        try
        {
            mob.MoveToWorld(new(p.X + 8, p.Y, p.Z), p.Map);
            mob.SetHits(20000);
            mob.Hits = mob.HitsMax;
            mob.AIObject.AITimer.Stop();
            mob.NextCombatTime = fox.NextCombatTime = Core.TickCount + 60000;
            fox.Combatant = mob;
            fox.OnThink();
            Require(!fox.Hidden, "Vanish began outside seven tiles");
            mob.Location = new(p.X + 7, p.Y, p.Z);
            RegionalGamblingChecks.WithDialogueConnection(p, fox.OnThink);
            Require(!fox.IsBodyMod && fox.Hidden && !fox.RevealedToOwner, "Vanish on aggro should leave her human");
            yield return TimeSpan.FromMilliseconds(800);
            Require(!fox.Hidden && fox.InRange(mob, 1) && mob.Hits < mob.HitsMax && RedMoon.Exposed(mob)
                && ClassStats.Defense(mob) == 0, $"Jump/backstab failed (hidden {fox.Hidden}, at {fox.Location}, foe {mob.Location}, hp {mob.Hits}, exposed {RedMoon.Exposed(mob)})");
            Require(!fox.IsBodyMod && Images(fox).Single().Body == fox.Body, "A roll at the one-percent boundary shifted Red Moon or her image");
            using (new CombatRandom(0.0099))
            {
                var swing = fox.BeginMelee(mob);
                yield return swing + TimeSpan.FromMilliseconds(100);
            }
            Require(fox.BodyMod == RedMoon.FoxBody && !fox.RevealedToOwner, "A landed melee hit below the one-percent boundary did not shift, or an absent owner witnessed it");
            RegionalGamblingChecks.WithDialogueConnection(p, fox.OnThink);
            Require(fox.RevealedToOwner, "Witnessed first shift was not remembered");
            var image = Images(fox).Single();
            Require(image.Body == RedMoon.FoxBody && NpcUoCombat.DecoyIntercept(mob, fox) && image.Deleted, "Mirror could not intercept a hit");
            var replacementDeadline = Core.TickCount + 3500;
            while (!Images(fox).Any() && Core.TickCount < replacementDeadline)
            {
                yield return TimeSpan.FromMilliseconds(150);
                fox.Combatant = mob;
                fox.OnThink();
            }
            Require(Images(fox).Any(), "Red Moon did not replace a lost mirror");
            image = Images(fox).Single();
            fox.Location = new(p.X, p.Y + 1, p.Z);
            yield return TimeSpan.FromSeconds(3.2);
            fox.Combatant = mob;
            fox.OnThink();
            Require(image.Deleted && Images(fox).Single().InRange(fox, 1) && !RedMoon.Exposed(mob) && ClassStats.Defense(mob) > 0, "Image failed to relocate or defense failed to recover");
            var dose = new GreaterHealPotion();
            fox.Backpack.DropItem(dose);
            fox.Hits = fox.HitsMax / 3;
            fox.OnThink();
            Require(fox.Hidden && dose.Deleted && MercenaryCare.Stock(fox) == 0 && !MercenaryCare.TryDrink(fox, TimedEffects.Now), "Defensive smoke did not consume exactly one dose");
            yield return TimeSpan.FromSeconds(2.3);
            Require(!fox.Hidden && p.InRange(fox, 1) && fox.ControlMaster == p, "Red Moon did not return to the Avatar after drinking");
            var throwFrom = fox.Location;
            int beforeThrow = mob.Hits;
            fox.OnThink();
            Require(fox.Location == throwFrom && !fox.InRange(mob, 1) && mob.Hits < beforeThrow, "Shuriken did not land from the Avatar's side");
            fox.Hits = fox.HitsMax / 3;
            yield return TimeSpan.FromSeconds(8.1);
            fox.Combatant = mob;
            fox.OnThink();
            Require(fox.Hidden && MercenaryCare.Stock(fox) == 0, "No empty-pack escape");
            yield return TimeSpan.FromSeconds(2.3);
            Require(!fox.Hidden && MercenaryCare.Stock(fox) == 0, "Empty-pack retreat did not end");
            fox.Combatant = null;
            fox.OnThink();
            yield return TimeSpan.FromSeconds(3.2);
            fox.OnThink();
            Require(!fox.IsBodyMod && !Images(fox).Any(), "Ending combat left the fox form or mirror active");
            fox.MoveToWorld(p.Location, Map.Tokuno);
            Require(!fox.IsBodyMod && !Images(fox).Any(), "Travel left the fox form or old image active");
            fox.MoveToWorld(new(p.X, p.Y - 1, p.Z), p.Map);
            // Save during an ambush; concealment and mirror effects are encounter-local.
            fox.Hits = fox.HitsMax;
            fox.Combatant = mob;
            fox.OnThink();
        }
        finally { mob.Delete(); }
    }
}
