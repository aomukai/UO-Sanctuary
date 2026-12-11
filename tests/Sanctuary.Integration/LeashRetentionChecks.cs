// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

/// <summary>
/// Throwaway diagnostic probe (not a permanent check): exercises the shared wild-melee leash
/// end to end. A leashing mob must stay in the threat model (combatant, focus and war mode
/// survive the walk home; player hostility and pet harmability hold), a pet hit must register
/// as aggression so the leash grace fires, and a mob that loses its target must hold position
/// through the reorient window before committing to walk home - acquiring a nearby target
/// resumes the fight instead.
/// </summary>
public static class LeashRetentionChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(LeashRetentionChecks));

    public static void Configure() => ConsoleInputHandler.RegisterCommand("leash-retention-check", "Leash retention and reorient probe", _ => Core.LoopContext.Post(Check));

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void Check()
    {
        var owner = new PlayerMobile { Body = 0x190, Player = true, Name = "Leash fixture" };
        BaseCreature companion = null;
        Point3D origin;
        Map map;
        try
        {
            owner.AddItem(new Backpack());
            owner.Backpack.DropItem(new Gold(60000));
            ClassCreation.Profiles.Assign(owner, DiabloClass.Necromancer);
            FixtureSpace.Corridor(owner, 6300, 40);
            origin = owner.Location;
            map = owner.Map;
            companion = Merydwen.Hire(owner, out byte response);
            Require(companion != null, $"Could not hire the Nightwind species companion (response {response}).");
            companion.MoveToWorld(new Point3D(origin.X + 1, origin.Y, origin.Z), map);
            companion.AIObject.AITimer.Stop();

            WalkHomeKeepsThreatModel(owner, companion, origin, map);
            Log.Information("leash-retention-check: {Phase}", "walk-home-retention");

            GraceReorientReturn(owner, companion, origin, map);
            Log.Information("leash-retention-check: {Phase}", "grace-reorient-return");
        }
        catch (Exception error)
        {
            Fail(error, owner, companion);
            return;
        }

        ReorientWindow(owner, origin, map);
    }

    private static void Fail(Exception error, PlayerMobile owner, BaseCreature companion = null)
    {
        if (companion != null && !companion.Deleted)
        {
            MercenaryCare.States.Remove(companion.Serial);
            companion.Delete();
        }
        if (!owner.Deleted)
        {
            owner.Delete();
        }
        Log.Error(error, "{Name}: failed", "leash-retention-check");
    }

    private static void CleanupMob(GraveyardUndead mob)
    {
        mob.Combatant = null;
        mob.FocusMob = null;
        mob.Delete();
    }

    private static GraveyardSkeleton SpawnMob(Point3D position, Map map)
    {
        var mob = new GraveyardSkeleton { CantWalk = true, NoKillAwards = true };
        mob.MoveToWorld(position, map);
        mob.AIObject.AITimer.Stop();
        return mob;
    }

    private static LeashedMeleeAI AiOf(GraveyardUndead mob)
    {
        var ai = mob.AIObject as LeashedMeleeAI;
        Require(ai != null, "The wild melee AI must be the leashed melee AI.");
        return ai;
    }

    // Straying outside home territory commits the walk home at once, but the retreat must not
    // leave the threat model: combatant, focus and war mode survive it, the player-facing
    // hostility predicate still accepts the mob, and the companion keeps fighting it.
    private static void WalkHomeKeepsThreatModel(PlayerMobile owner, BaseCreature companion, Point3D origin, Map map)
    {
        var mob = SpawnMob(new Point3D(origin.X + 3, origin.Y, origin.Z), map);
        try
        {
            var ai = AiOf(mob);
            mob.Home = new Point3D(origin.X - 60, origin.Y, origin.Z);
            mob.HomeMap = map;
            mob.Combatant = owner;
            mob.FocusMob = owner;
            mob.Warmode = true;

            Require(ai.UpdateLeash(Core.TickCount), "The territory leash must commit the walk home.");
            Require(ai.ReturningHome && ai.ApproachPhase == MonsterApproachPhase.Returning, "The leash must mark the returning phase.");
            Require(mob.Combatant == owner, "A leashing mob must not drop its combatant.");
            Require(mob.FocusMob == owner, "A leashing mob must not drop its focus.");
            Require(mob.Warmode, "A leashing mob must not drop war mode.");
            Require(ClassCombat.IsHostile(owner, mob), "Player-facing hostility must survive the retreat.");
            Require(companion.CanBeHarmful(mob, false), "The companion must remain allowed to harm a retreating mob.");

            // Companion keeps engaging it mid-retreat (the ronin-probe retaliation pattern).
            mob.Combatant = companion;
            companion.Combatant = mob;
            companion.AIObject.NextMove = Core.TickCount;
            companion.AIObject.DoOrderGuard();
            Require(companion.Combatant == mob, "The companion must keep the retreating mob as its combatant.");
        }
        finally
        {
            companion.Combatant = null;
            companion.FocusMob = null;
            mob.Combatant = null;
            mob.Delete();
        }
    }

    // A pet hit registers as aggression and holds the mob in combat (grace). Once pressure ends
    // with no valid target, the lost target opens a reorient window - the mob holds position
    // instead of walking home immediately. Only after the window expires without a target does
    // it commit to the walk, still without dropping combat state; arrival at home disengages.
    private static void GraceReorientReturn(PlayerMobile owner, BaseCreature companion, Point3D origin, Map map)
    {
        var mob = SpawnMob(new Point3D(origin.X + 5, origin.Y, origin.Z), map);
        var npc = new GraveyardZombie { CantWalk = true, NoKillAwards = true };
        try
        {
            npc.MoveToWorld(new Point3D(origin.X + 6, origin.Y, origin.Z), map);
            npc.AIObject.AITimer.Stop();
            var ai = AiOf(mob);
            mob.Combatant = npc;
            mob.FocusMob = npc;
            mob.Warmode = true;

            Require(!ai.UpdateLeash(Core.TickCount), "An engaged in-territory mob must not leash.");

            // Requirement: pet hits register as aggression - the leash grace's input.
            Require(companion.CanBeHarmful(mob, false), "The companion must be allowed to harm the engaged mob.");
            companion.DoHarmful(mob);
            bool registered = false;
            foreach (var aggression in mob.Aggressors)
            {
                if (aggression.Attacker == companion && Core.Now - aggression.LastCombatTime < TimeSpan.FromSeconds(5))
                {
                    registered = true;
                }
            }
            Require(registered, "A pet hit must register as aggression on the mob.");

            // DoHarmful re-pinned the combatant to the pet; restore the fight target, then end it.
            mob.Combatant = npc;
            npc.Delete();
            Require(!ai.UpdateLeash(Core.TickCount), "Recent pet pressure must hold the mob in combat (grace).");
            Require(!ai.ReturningHome && !ai.Reorienting, "Pet grace must prevent both leash and walk-home commitment.");

            // Pressure ends: companion removed, owner out of sight range. The lost target now
            // opens the reorient window instead of committing to the walk home at once.
            MercenaryCare.States.Remove(companion.Serial);
            companion.Delete();
            owner.MoveToWorld(new Point3D(origin.X - 40, origin.Y, origin.Z), map);

            Require(ai.UpdateLeash(Core.TickCount), "A lost target without pressure must open the reorient window.");
            Require(ai.Reorienting && !ai.ReturningHome, "The mob must hold position while reorienting.");
            Require(mob.Warmode, "The reorient window must not drop war mode.");

            var held = mob.Location;
            Require(ai.Think(), "The reorient hold must keep the mob thinking.");
            ai.Think();
            Require(mob.Location.X == held.X && mob.Location.Y == held.Y && mob.Location.Z == held.Z,
                "The mob must not move while reorienting.");

            long expiry = Core.TickCount + LeashedMeleeAI.ReorientMs + 1;
            Require(ai.UpdateLeash(expiry), "An expired window still reports leash state until disengage.");
            Require(ai.ReturningHome && ai.ApproachPhase == MonsterApproachPhase.Returning,
                "With no target found the mob must commit to walking home.");
            Require(mob.Warmode && mob.Combatant == npc, "Walking home must not drop combat state.");

            long arrived = expiry + 3000;
            Require(!ai.UpdateLeash(arrived), "Reaching home ends the leash.");
            Require(!ai.ReturningHome && mob.Combatant == null && mob.FocusMob == null && !mob.Warmode,
                "Arrival at home must disengage the mob.");
        }
        finally
        {
            if (!npc.Deleted)
            {
                npc.Delete();
            }
            mob.Combatant = null;
            mob.FocusMob = null;
            mob.Delete();
        }
    }

    // Acquisition half, first stage: losing the active target opens the hold window. The scan
    // resumes on a later tick so the species throttle expires against real server time.
    private static void ReorientWindow(PlayerMobile owner, Point3D origin, Map map)
    {
        var mob = SpawnMob(new Point3D(origin.X + 3, origin.Y, origin.Z), map);
        var npc = new GraveyardZombie { CantWalk = true, NoKillAwards = true };
        try
        {
            npc.MoveToWorld(new Point3D(origin.X + 4, origin.Y, origin.Z), map);
            npc.AIObject.AITimer.Stop();
            var ai = AiOf(mob);
            mob.Combatant = npc;
            mob.FocusMob = npc;
            mob.Warmode = true;

            Require(!ai.UpdateLeash(Core.TickCount), "An engaged mob must not leash.");
            npc.Delete();
            Require(ai.UpdateLeash(Core.TickCount), "A lost target must open the reorient window.");
            Require(ai.Reorienting && !ai.ReturningHome, "The mob must hold position while reorienting.");
        }
        catch (Exception error)
        {
            if (!npc.Deleted)
            {
                npc.Delete();
            }
            CleanupMob(mob);
            Fail(error, owner);
            return;
        }

        Timer.DelayCall(TimeSpan.FromMilliseconds(500), () => ReorientScan(mob, owner, origin));
    }

    // Acquisition half, second stage: with the throttle expired and the owner back in perception
    // range, the hold window scan acquires the nearby target and resumes the fight.
    private static void ReorientScan(GraveyardUndead mob, PlayerMobile owner, Point3D origin)
    {
        try
        {
            var ai = AiOf(mob);
            Require(ai.Reorienting, "The reorient window must still be open when the scan runs.");

            // Owner walks back into perception range while the mob holds position.
            owner.MoveToWorld(new Point3D(origin.X + 1, origin.Y, origin.Z), owner.Map);
            mob.NextReacquireTime = 0;

            Require(!ai.UpdateLeash(Core.TickCount), "Acquiring a target must resume the fight, not leash.");
            Require(mob.Combatant == owner && mob.FocusMob == owner, "The reorient scan must acquire the nearby owner.");
            Require(!ai.Reorienting && !ai.ReturningHome, "Acquisition must cancel the walk-home commitment.");
            Require(mob.Warmode, "Resuming combat must keep war mode.");
            Log.Information("leash-retention-check: {Phase}", "reorient-acquisition");
            Log.Information("{Name}: passed", "leash-retention-check");
        }
        catch (Exception error)
        {
            Log.Error(error, "{Name}: failed", "leash-retention-check");
        }
        finally
        {
            CleanupMob(mob);
            if (!owner.Deleted)
            {
                owner.Delete();
            }
        }
    }
}