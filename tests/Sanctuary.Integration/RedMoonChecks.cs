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
            host.OnMovement(p, new(host.X - PortraitProtocol.NpcInteractionRange - 1, host.Y, host.Z));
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
        fox.AllowedStealthSteps = 16; // stray steps inside a concealment window must not reveal her mid-probe
        var mob = new HythlothEncounter(HythlothRole.RoyalSoldier) { CantWalk = true, NoKillAwards = true };
        using var rolls = new CombatRandom(0.01);
        try
        {
            mob.MoveToWorld(new(p.X + 13, p.Y, p.Z), p.Map);
            mob.SetHits(20000);
            mob.Hits = mob.HitsMax;
            mob.AIObject.AITimer.Stop();
            mob.NextCombatTime = fox.NextCombatTime = Core.TickCount + 60000;
            fox.Combatant = mob;
            fox.OnThink();
            Require(!fox.Hidden, "Smoke opened a fight beyond her leash");
            mob.Location = new(p.X + 9, p.Y, p.Z);
            RegionalGamblingChecks.WithDialogueConnection(p, fox.OnThink);
            Log.Information("diag106: hidden={0} fox={1} mob={2} hp={3} exposed={4} companion={5} leash={6} hostile={7} los={8}",
                fox.Hidden, fox.Location, mob.Location, mob.Hits, RedMoon.Exposed(mob), MercenaryCare.IsCompanion(p, fox),
                MercenaryCare.WithinCompanionLeash(p, fox, mob), ClassCombat.IsHostile(p, mob), fox.InLOS(mob));
            Require(!fox.IsBodyMod && fox.Hidden && !fox.RevealedToOwner, "Vanish on aggro should leave her human");
            fox.AIObject.AITimer.Stop(); // assigning the combatant wakes the guard AI; pin her through the smoke window
            var prevJump = fox.Location;
            for (var i = 0; i < 8 && !fox.InRange(mob, 1); i++)
            {
                yield return TimeSpan.FromMilliseconds(100);
                if (fox.Location != prevJump || i % 4 == 0) Log.Information("diagJ: t={0} hidden={1} fox={2} mob={3}", i, fox.Hidden, fox.Location, mob.Location);
                prevJump = fox.Location;
            }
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
            var replacementDeadline = Core.TickCount + 3500;
            var prevFox = fox.Location;
            while (!Images(fox).Any() && Core.TickCount < replacementDeadline)
            {
                yield return TimeSpan.FromMilliseconds(150);
                if (fox.Location != prevFox)
                {
                    Log.Information("diagM: moved {0} -> {1}", prevFox, fox.Location);
                    prevFox = fox.Location;
                }
                fox.Combatant = mob;
                fox.OnThink(); // the shift cleared the mirror; an engaged think recasts it
            }
            Require(Images(fox).Any(), "Red Moon did not replace a lost mirror");
            var image = Images(fox).Single();
            Log.Information("diagP: replaced count={0}", Images(fox).Count());
            Require(image.Body == RedMoon.FoxBody && NpcUoCombat.DecoyIntercept(mob, fox) && image.Deleted, "Mirror could not intercept a hit");
            var recastDeadline = Core.TickCount + 3500;
            while (!Images(fox).Any() && Core.TickCount < recastDeadline)
            {
                yield return TimeSpan.FromMilliseconds(150);
                fox.Combatant = mob;
                fox.OnThink(); // the cooldown lapses during the wait and an engaged think recasts beside her
            }
            Require(Images(fox).Any(), "Red Moon did not recast after the intercept");
            var stale = Images(fox).Single();
            Log.Information("diagQ: recast count={0}", Images(fox).Count());
            yield return TimeSpan.FromMilliseconds(1600); // cooldown lapses while she keeps it close
            stale.Location = new(p.X, p.Y + 9, p.Z); // leave the mirror behind her
            fox.Combatant = mob;
            fox.OnThink(); // the next think spends it beside her
            Log.Information("diagC: fox={0} oldDeleted={1} images={2} exposed={3} defense={4}",
                fox.Location, stale.Deleted, Images(fox).Count(), RedMoon.Exposed(mob), ClassStats.Defense(mob));
            Require(stale.Deleted && Images(fox).Count() == 1 && Images(fox).Single().InRange(fox, 1) && !RedMoon.Exposed(mob) && ClassStats.Defense(mob) > 0, "Image failed to relocate or defense failed to recover");
            var dose = new GreaterHealPotion();
            fox.Backpack.DropItem(dose);
            fox.Hits = fox.HitsMax / 3;
            fox.OnThink();
            Require(fox.Hidden && dose.Deleted && MercenaryCare.Stock(fox) == 0 && !MercenaryCare.TryDrink(fox, TimedEffects.Now), "Defensive smoke did not consume exactly one dose");
            yield return TimeSpan.FromSeconds(2.3);
            Require(!fox.Hidden && p.InRange(fox, 1) && fox.ControlMaster == p, "Red Moon did not return to the Avatar after drinking");
            var throwFrom = fox.Location;
            Log.Information("diagT: hidden={0} hits={1}/{2} fox={3} mob={4}", fox.Hidden, fox.Hits, fox.HitsMax, fox.Location, mob.Location);
            int beforeThrow = mob.Hits;
            var landed = false;
            for (var i = 0; i < 12 && !landed; i++)
            {
                yield return TimeSpan.FromMilliseconds(150);
                fox.OnThink();
                if (mob.Hits < beforeThrow) landed = true;
            }
            Require(landed && fox.Location == throwFrom && !fox.InRange(mob, 1), "Shuriken did not land from the Avatar's side");
            fox.Hits = fox.HitsMax / 3;
            yield return TimeSpan.FromSeconds(8.1);
            fox.Combatant = mob;
            var escapeDeadline = Core.TickCount + 6000;
            while (!fox.Hidden && Core.TickCount < escapeDeadline)
            {
                yield return TimeSpan.FromMilliseconds(150);
                fox.OnThink();
            }
            Require(fox.Hidden && MercenaryCare.Stock(fox) == 0, "No empty-pack escape");
            yield return TimeSpan.FromSeconds(2.3);
            Require(!fox.Hidden && MercenaryCare.Stock(fox) == 0, "Empty-pack retreat did not end");
            fox.Combatant = null;
            mob.MoveToWorld(new(p.X + 40, p.Y, p.Z), p.Map); // out of her leash so the fight truly ends
            var formDeadline = Core.TickCount + 6000;
            while (fox.IsBodyMod && Core.TickCount < formDeadline)
            {
                yield return TimeSpan.FromMilliseconds(150);
                fox.OnThink();
            }
            mob.MoveToWorld(new(p.X + 9, p.Y, p.Z), p.Map);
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
