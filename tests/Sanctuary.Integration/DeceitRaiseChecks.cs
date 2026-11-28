using System;
using Server;
using Server.Commands;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class DeceitRaiseChecks
{
    private static readonly ILogger _logger = LogFactory.GetLogger(typeof(DeceitRaiseChecks));

    public static void Configure() => ConsoleInputHandler.RegisterCommand("deceit-raise-check", "Check Deceit's shared resurrection",
        _ => Core.LoopContext.Post(Check));

    private static void Check()
    {
        var player = new PlayerMobile { Body = 0x190, Player = true, CantWalk = true };
        var first = new DeceitEncounter(DeceitRole.DevoutFollower);
        var second = new DeceitEncounter(DeceitRole.DevoutFollower);
        var fallenFirst = new DeceitEncounter(DeceitRole.DevoutFollower);
        var fallenSecond = new DeceitEncounter(DeceitRole.DevoutFollower);
        DeceitEncounter raised = null;
        var map = Map.Trammel;

        void Place(DeceitEncounter actor, int dx, int dy)
        {
            actor.CantWalk = true;
            actor.MoveToWorld(new Point3D(player.X + dx, player.Y + dy, player.Z), map);
            actor.AIObject.AITimer.Stop();
        }

        void CleanUp()
        {
            foreach (var actor in new[] { first, second, fallenFirst, fallenSecond, raised })
            {
                actor?.Corpse?.Delete();
                actor?.Delete();
            }
            player.Delete();
        }

        void Step(Action action)
        {
            try { action(); }
            catch (Exception exception)
            {
                CleanUp();
                _logger.Error(exception, "deceit-raise-check: failed");
            }
        }

        void After(int milliseconds, Action action) =>
            Timer.DelayCall(TimeSpan.FromMilliseconds(milliseconds), () => Step(action));

        Step(() =>
        {
            FixtureSpace.Corridor(player, 6907, 5, 3300);
            Place(first, -2, -1);
            Place(second, -2, 1);
            Place(fallenFirst, 2, -1);
            Place(fallenSecond, 2, 1);
            fallenFirst.Kill();
            fallenSecond.Kill();
            var firstCorpse = (Corpse)fallenFirst.Corpse;
            var secondCorpse = (Corpse)fallenSecond.Corpse;
            Require(!first.CanRaise(firstCorpse), "An idle follower can resurrect an ally");

            After(3100, () =>
            {
                first.Combatant = second.Combatant = player;
                Require(first.BeginRaise(firstCorpse) && second.BeginRaise(secondCorpse), "Both casts should be able to start");

                After(950, () =>
                {
                    foreach (var actor in map.GetMobilesInRange<DeceitEncounter>(player.Location, 8))
                    {
                        if (!actor.Raised)
                            continue;

                        Require(raised == null, "Both casts completed in the same fight");
                        raised = actor;
                    }
                    Require(raised != null, "Neither cast resurrected an ally");
                    raised.AIObject.AITimer.Stop();
                    var remainingCorpse = firstCorpse.Deleted || firstCorpse.SanctuaryConsumed ? secondCorpse : firstCorpse;
                    Require(!remainingCorpse.Deleted && !remainingCorpse.SanctuaryConsumed, "The second cast consumed its corpse");
                    Require(raised.Role == DeceitRole.DevoutFollower && raised.NoKillAwards, "Incorrect revived ally");
                    Require(!raised.CanRaise(remainingCorpse), "A revived follower can resurrect an ally");
                    Require(!first.CanRaise(remainingCorpse) && !second.CanRaise(remainingCorpse), "A second cast is allowed in the same fight");

                    raised.Kill();
                    Require(!first.CanRaise(remainingCorpse) && !second.CanRaise(remainingCorpse), "Killing the revived ally reopened the fight's resurrection");

                    int resetWindow = LeashedMeleeAI.ChaseTimeoutMs + 1100;
                    After(resetWindow, () =>
                    {
                        Require(first.Combatant == player && !first.CanRaise(remainingCorpse), "The resurrection reopened while the fight was still active");
                        first.Combatant = second.Combatant = null;

                        After(resetWindow, () =>
                        {
                            first.Combatant = player;
                            Require(first.BeginRaise(remainingCorpse), "A new fight could not resurrect another ally");
                            CleanUp();
                            _logger.Information("deceit-raise-check: passed");
                        });
                    });
                });
            });
        });
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
