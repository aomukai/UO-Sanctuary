// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Reflection;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

/// <summary>
/// Throwaway diagnostic probe (not a permanent check): exercises the ninja scout's
/// smoke as combat state. A visible scout must be hostile and engageable like the
/// rest of the ronin/ninja family; while smoke-hidden it must stay in the threat
/// model (target-visible, companion combatant retained) but be un-harmable; on
/// reveal the same fight must resume with real damage.
/// </summary>
public static class NinjaStealthRetentionChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(NinjaStealthRetentionChecks));

    public static void Configure() => ConsoleInputHandler.RegisterCommand("ninja-stealth-retention-check", "Ninja scout stealth retention probe", _ => Core.LoopContext.Post(Check));

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void Check()
    {
        var owner = new PlayerMobile { Body = 0x190, Player = true, Name = "Stealth fixture" };
        BaseCreature companion = null;
        RoninLowEncounter scout = null;
        try
        {
            owner.AddItem(new Backpack());
            owner.Backpack.DropItem(new Gold(60000));
            ClassCreation.Profiles.Assign(owner, DiabloClass.Necromancer);
            FixtureSpace.Corridor(owner, 6300, 40);
            var origin = owner.Location;
            var map = owner.Map;
            companion = Merydwen.Hire(owner, out byte response);
            Require(companion != null, $"Could not hire the Nightwind species companion (response {response}).");
            companion.MoveToWorld(new Point3D(origin.X + 1, origin.Y, origin.Z), map);
            companion.AIObject.AITimer.Stop();

            scout = new RoninLowEncounter("ronin-low-ninja") { NoKillAwards = true };
            scout.MoveToWorld(new Point3D(origin.X + 3, origin.Y, origin.Z), map);
            scout.AIObject.AITimer.Stop();

            VisibleScoutIsEngageable(owner, companion, scout);
            Log.Information("ninja-stealth-retention-check: {Phase}", "visible-engagement");

            SmokeHidesButKeepsTracking(owner, companion, scout);
        }
        catch (Exception error)
        {
            Fail(error, owner, companion, scout);
        }
    }

    private static void VisibleScoutIsEngageable(PlayerMobile owner, BaseCreature companion, RoninLowEncounter scout)
    {
        Require(ClassCombat.IsHostile(owner, scout), "The visible scout must be a hostile target for the player.");
        Require(companion.CanSee(scout), "The companion must see the visible scout.");

        scout.Combatant = companion;
        companion.Combatant = scout;
        companion.AIObject.NextMove = Core.TickCount;
        companion.AIObject.DoOrderGuard();
        Require(companion.Combatant == scout, "The companion must engage the visible scout.");
    }

    private static void SmokeHidesButKeepsTracking(PlayerMobile owner, BaseCreature companion, RoninLowEncounter scout)
    {
        // BeginSmoke is the production stealth entry point; trigger it directly so the
        // probe does not depend on AI gate timing.
        var begin = typeof(RoninLowEncounter).GetMethod("BeginSmoke", BindingFlags.NonPublic | BindingFlags.Instance);
        Require(begin != null, "The scout smoke trigger must exist.");
        begin.Invoke(scout, null);
        Require(scout.Hidden, "The scout smoke must hide the scout.");

        Timer.DelayCall(TimeSpan.FromMilliseconds(700), () =>
        {
            try
            {
                Require(scout.Hidden, "The scout must still be hidden inside the smoke window.");
                Require(companion.CanSee(scout), "A stealthed scout must stay visible to combat targeting.");
                Require(owner.CanSee(scout), "A stealthed scout must stay visible to player targeting.");
                Require(ClassCombat.IsHostile(owner, scout), "A stealthed scout must stay hostile in the threat model.");
                Require(companion.Combatant == scout, "Stealth must not drop the companion's combatant.");
                int hiddenDamage = AOS.Damage(scout, companion, 5000, false, 5000, 0, 0, 0, 0, keepAlive: true);
                Require(hiddenDamage == 0, "A stealthed scout must be un-harmable while hidden.");
                Log.Information("ninja-stealth-retention-check: {Phase}", "hidden-tracked-unharmable");

                Timer.DelayCall(TimeSpan.FromMilliseconds(2500), () => RevealResumesFight(owner, companion, scout));
            }
            catch (Exception error)
            {
                Fail(error, owner, companion, scout);
            }
        });
    }

    private static void RevealResumesFight(PlayerMobile owner, BaseCreature companion, RoninLowEncounter scout)
    {
        try
        {
            Require(!scout.Hidden, "The scout smoke must have revealed by now.");
            Require(companion.CanSee(scout), "The revealed scout must stay targetable.");
            Require(companion.Combatant == scout, "The fight must resume on the same combatant.");
            int hits = scout.Hits;
            int dealt = AOS.Damage(scout, companion, 5000, false, 5000, 0, 0, 0, 0, keepAlive: true);
            Require(dealt > 0 && scout.Hits < hits, "The revealed scout must take damage again.");
            Log.Information("ninja-stealth-retention-check: {Phase}", "reveal-reattackable");
            Log.Information("{Name}: passed", "ninja-stealth-retention-check");
        }
        catch (Exception error)
        {
            Fail(error, owner, companion, scout);
        }
    }

    private static void Fail(Exception error, PlayerMobile owner, BaseCreature companion, RoninLowEncounter scout)
    {
        if (scout != null && !scout.Deleted)
        {
            scout.Combatant = null;
            scout.Delete();
        }
        if (companion != null && !companion.Deleted)
        {
            companion.Combatant = null;
            companion.FocusMob = null;
            MercenaryCare.States.Remove(companion.Serial);
            companion.Delete();
        }
        if (!owner.Deleted)
        {
            owner.Delete();
        }
        Log.Error(error, "{Name}: failed", "ninja-stealth-retention-check");
    }
}