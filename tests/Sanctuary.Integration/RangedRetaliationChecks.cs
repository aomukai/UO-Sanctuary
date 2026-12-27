// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

/// <summary>
/// Throwaway diagnostic probe (not a permanent check): a Sanctuary wild monster shot from beyond
/// its own perception range must retaliate. Receiving harm bypasses the initial perception check
/// (the AI enters Combat and pins the attacker), and a monster shot from beyond even its leash
/// still advances toward its territory edge and keeps the attacker instead of standing and
/// absorbing arrows. A bow's missile contact ends in the attacker's DoHarmful(target, true), so
/// driving that call down a clear corridor reproduces the retaliation decision without a live
/// client. The perception check that used to swallow the shot is the AI's own; the full bow
/// session (net state, missile flight) is out of scope here.
/// </summary>
public static class RangedRetaliationChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(RangedRetaliationChecks));
    private const int ShotRange = 17;
    private const int ProbePerception = 5;
    private const int CloseRequired = 8;
    private const int PollMilliseconds = 250;
    private const int WindowMilliseconds = 20000;

    public static void Configure() => ConsoleInputHandler.RegisterCommand(
        "ranged-retaliation-check", "Ranged retaliation from beyond perception and leash", _ => Core.LoopContext.Post(Check));

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void Check()
    {
        var owner = new PlayerMobile { Body = 0x190, Player = true, Name = "Ranged fixture" };
        GraveyardUndead mob = null;
        try
        {
            owner.AddItem(new Backpack());
            FixtureSpace.Corridor(owner, 6300, 40);
            var origin = owner.Location;
            var map = owner.Map;
            owner.MoveToWorld(new Point3D(origin.X + ShotRange, origin.Y, origin.Z), map);

            mob = new GraveyardSkeleton { NoKillAwards = true };
            mob.MoveToWorld(origin, map);
            // Outdoors (Trammel corridor, not a dungeon region) the leash separates from
            // perception: 3x the creature's own perception. A low perception puts the shot
            // beyond both, so the old perception gate would have ignored it.
            mob.RangePerception = ProbePerception;
            mob.Home = origin;
            mob.HomeMap = map;
            // A live shooter would keep its sector awake; the headless fixture has no client, so
            // activate the shooter's sector block the way a player's presence does. Activating the
            // block (not just the mob's own sector) keeps the AI ticking as the monster closes
            // across the sector boundary between its home and the shooter.
            map.ActivateSectors((origin.X + ShotRange) >> 4, origin.Y >> 4);

            var ai = mob.AIObject as LeashedMeleeAI;
            Require(ai != null, "The wild melee AI must be the leashed melee AI.");
            Require(mob.ChaseLeashRange == ProbePerception * 3,
                $"Outdoors the leash must be 3x perception, was {mob.ChaseLeashRange}.");
            Require(mob.InRange(owner, ShotRange) && !mob.InRange(owner, mob.RangePerception)
                && !mob.InRange(owner, mob.ChaseLeashRange),
                "The shooter must stand beyond both perception and the leash.");
            Require(owner.CanBeHarmful(mob, false), "The shooter must be allowed to harm the monster.");

            // The arrow's missile contact terminus (PlayerWeaponContact calls DoHarmful(target, true)).
            owner.DoHarmful(mob, true);

            Require(mob.Aggressors.Any(a => a.Attacker == owner), "The shot must register as aggression on the monster.");
            Require(mob.Combatant == owner, "The shot must pin the monster's combatant.");
            Require(ai.Action == ActionType.Combat, "Receiving harm beyond perception must enter combat.");
            Log.Information("ranged-retaliation-check: {Phase}", "perception-bypass");

            Poll(owner, mob, ai, mob.GetDistanceToSqrt(owner), Core.TickCount + WindowMilliseconds);
        }
        catch (Exception error)
        {
            Fail(error, owner, mob);
        }
    }

    // A retaliating monster must keep the attacker and close on it. The shooter is stationary
    // beyond the leash, so a meaningful response drives the monster toward its territory edge
    // instead of standing still; the window tolerates the species approach roll.
    private static void Poll(PlayerMobile owner, GraveyardUndead mob, LeashedMeleeAI ai, double start, long deadline)
    {
        void Sample()
        {
            try
            {
                if (mob.Deleted || owner.Deleted)
                {
                    Require(false, "A fixture was removed before the monster closed.");
                }

                Require(mob.Combatant == owner, "A retaliating monster must not drop its attacker.");
                Require(ai.Action == ActionType.Combat, "A retaliating monster must stay in combat while closing.");

                var distance = mob.GetDistanceToSqrt(owner);
                if (distance <= start - CloseRequired)
                {
                    Require(!ai.ReturningHome, "Closing on the attacker must not commit the walk home.");
                    Log.Information("ranged-retaliation-check: {Phase} {From}->{To}", "leash-approach", (int)start, (int)distance);
                    Log.Information("{Name}: passed", "ranged-retaliation-check");
                    Finish(owner, mob);
                    return;
                }

                if (Core.TickCount >= deadline)
                {
                    Require(false, $"The monster never closed: distance stayed near {distance:F1} (start {start:F1}).");
                }

                Timer.DelayCall(TimeSpan.FromMilliseconds(PollMilliseconds), Sample);
            }
            catch (Exception error)
            {
                Fail(error, owner, mob);
            }
        }

        Timer.DelayCall(TimeSpan.FromMilliseconds(PollMilliseconds), Sample);
    }

    private static void Finish(PlayerMobile owner, GraveyardUndead mob)
    {
        mob.Combatant = null;
        mob.FocusMob = null;
        mob.Delete();
        if (!owner.Deleted)
        {
            owner.Delete();
        }
    }

    private static void Fail(Exception error, PlayerMobile owner, GraveyardUndead mob = null)
    {
        if (mob is { Deleted: false })
        {
            mob.Combatant = null;
            mob.FocusMob = null;
            mob.Delete();
        }
        if (owner is { Deleted: false })
        {
            owner.Delete();
        }
        Log.Error(error, "{Name}: failed", "ranged-retaliation-check");
    }
}
