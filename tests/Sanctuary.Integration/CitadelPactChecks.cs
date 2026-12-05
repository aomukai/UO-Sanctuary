// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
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
        var exit = gates.Single(g => g.Map == Map.Malas && g.Location == new Point3D(106, 1884, 0));
        Require(gates.Length == 44, "Unexpected number of dungeon passages");
        Require(gate.Map == Map.Tokuno && gate.Location == new Point3D(320, 408, 32)
            && gate.MapDest == Map.Malas && gate.PointDest == new Point3D(101, 1884, 0), "Citadel entrance");
        Require(exit.MapDest == Map.Tokuno && exit.PointDest == new Point3D(320, 409, 32), "Citadel return landing");
        foreach (var portal in gates)
        {
            Require(portal.Map.CanFit(portal.Location, 16, checkMobiles: false) && portal.MapDest.CanFit(portal.PointDest, 16, checkMobiles: false), $"Unusable {portal.Location} to {portal.PointDest}");
        }
        var lord = World.Mobiles.Values.OfType<CitadelDaimyo>().Single();
        var arena = new Point3D(86, 1955, 0);
        var seat = World.Items.Values.OfType<CitadelEmptySeat>().Single();
        Require(seat.Map == Map.Malas && seat.Location == arena && seat.Spawned.ContainsKey(lord)
            && lord.Home == arena && lord.HomeMap == Map.Malas && lord.InRange(arena, seat.WalkingRange), "Daimyo arena placement");
        Require(lord.Items.OfType<PlateDo>().Single().Hue == 0x538 && lord.Items.OfType<PlateHaidate>().Single().Hue == 0x538
            && lord.FindItemOnLayer(Layer.Shoes) is SamuraiTabi { Hue: 0x455, Movable: false }, "Daimyo armour and tabi");
        Require(lord.Map.CanFit(lord.Location, 16, checkMobiles: false) && lord.Region.IsPartOf("The Citadel") && lord.HumanForm
            && lord.Weapon is NoDachi && lord.Grade == EncounterGrade.SuperUnique && lord.Basis.Level == 90, "Citadel lord");
        var p = new PlayerMobile { Name = "Citadel pact fixture", Body = 400, Player = true };
        foreach (var (from, to, area, map) in new (Point3D, Point3D, Rectangle2D, Map)[]
        {
            (gate.PointDest, exit.Location, new(60, 1855, 136, 136), Map.Malas),
            (new(111, 1955, 0), lord.Location, new(60, 1855, 136, 136), Map.Malas),
            (new(67, 337, -1), new(66, 352, -7), new(40, 320, 170, 110), Map.Malas),
            (new(63, 524, -1), ZentoSuccession.Lookout, new(40, 430, 170, 153), Map.Malas),
            (ZentoSuccession.Lookout, new(103, 556, -8), new(40, 430, 170, 153), Map.Malas),
            (new(76, 691, -1), new(110, 649, -1), new(40, 585, 170, 135), Map.Malas),
            (new(2113, 830, -16), new(2113, 1017, -30), new(2032, 808, 168, 256), Map.Ilshenar)
        })
            BritainStoryChecks.Walkable(p, from, area, to, map);
        CheckGardenPassages(p, gate.PointDest, gates);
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
        exit.DoTeleport(p);
        Require(p.Map == Map.Tokuno && p.Location == exit.PointDest && ally.Map == p.Map, "Companion failed to leave the Citadel");
        p.Direction = Direction.North;
        p.Move(Direction.North);
        Require(p.Map == gate.MapDest && p.Location == gate.PointDest && ally.Map == p.Map, "Citadel entrance failed to trigger on foot");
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

    private static void CheckGardenPassages(PlayerMobile player, Point3D entrance, PactDungeonPassage[] gates)
    {
        var map = Map.Malas;
        var bounds = new Rectangle2D(60, 1855, 136, 136);
        var portalTiles = gates.Where(g => g.Map == map && bounds.Contains(g.Location))
            .Select(g => new Point2D(g.X, g.Y)).ToHashSet();
        player.MoveToWorld(entrance, map);

        // Northwest garden door, Master Thief wing and garden return.
        Via(new(77, 1872, 0), new(123, 1901, 0));
        Via(new(115, 1907, 20), new(118, 1922, 0));
        Via(new(122, 1927, 0), new(137, 1928, 0));
        Via(new(136, 1928, 0), new(121, 1927, 0));
        Via(new(118, 1918, -14), new(114, 1902, 0));
        Via(new(123, 1902, 0), new(77, 1873, 0));
        Via(new(77, 1872, 0), new(123, 1901, 0));
        Via(new(115, 1907, 20), new(118, 1922, 0));
        Via(new(122, 1927, 0), new(137, 1928, 0));
        Via(new(137, 1916, 0), new(100, 1875, 0));

        // Southwest fork, down to the Executioner and back to the garden.
        Via(new(72, 1890, 0), new(71, 1909, 0));
        Via(new(89, 1921, -8), new(164, 1976, 0));
        Via(new(159, 1975, 17), new(87, 1921, 0));
        Via(new(72, 1909, 0), new(73, 1890, 0));

        // Southwest fork, up to the long corridor, then its chute and the garden shortcut.
        Via(new(72, 1890, 0), new(71, 1909, 0));
        Via(new(91, 1917, 15), new(144, 1901, 0));
        Via(new(174, 1879, 0), new(182, 1950, 0));
        Via(new(159, 1975, 17), new(87, 1921, 0));
        Via(new(90, 1919, 0), new(100, 1875, 0));

        // East stairwell joins the same corridor. Visit the gallery and its garden return.
        Via(new(102, 1891, 0), new(102, 1918, 0));
        Via(new(102, 1925, 17), new(175, 1897, 0));
        Via(new(175, 1894, -13), new(102, 1920, 0));
        Via(new(101, 1918, 0), new(101, 1891, 0));
        Via(new(102, 1891, 0), new(102, 1918, 0));
        Via(new(102, 1925, 17), new(175, 1897, 0));
        Via(new(156, 1873, 0), new(140, 1861, 0));
        Via(new(140, 1860, 0), new(156, 1872, 0));
        Via(new(142, 1901, -8), new(87, 1917, 0));
        Via(new(91, 1917, 15), new(144, 1901, 0));
        Via(new(156, 1873, 0), new(140, 1861, 0));
        Via(new(122, 1869, 0), new(100, 1875, 0));

        // Grand Mage wing, both flights of the middle stairs, and the route back to the arena chamber.
        Via(new(72, 1890, 0), new(71, 1909, 0));
        Via(new(91, 1917, 15), new(144, 1901, 0));
        Via(new(156, 1873, 0), new(140, 1861, 0));
        Via(new(123, 1877, -11), new(160, 1921, 0));
        Via(new(161, 1918, 17), new(123, 1873, 0));
        Via(new(123, 1877, -11), new(160, 1921, 0));
        Via(new(161, 1924, -12), new(129, 1976, 0));
        Via(new(130, 1972, 12), new(160, 1921, 0));
        Via(new(161, 1924, -12), new(129, 1976, 0));
        Via(new(143, 1950, 0), new(177, 1914, 0));
        Via(new(176, 1914, 0), new(142, 1950, 0));
        Via(new(143, 1950, 0), new(177, 1914, 0));
        Via(new(181, 1932, 12), new(84, 1886, 0));
        Via(new(91, 1883, 0), new(111, 1955, 0));
        Via(new(114, 1955, 0), new(101, 1884, 0));

        // Existing garden-house passage, lower passage and return.
        Via(new(83, 1870, 0), new(88, 1883, 0));
        Via(new(83, 1885, 0), new(182, 1929, 0));
        Via(new(181, 1932, 12), new(84, 1886, 0));
        Via(new(85, 1880, 0), new(100, 1875, 0));

        // Click each wall from the approach without stepping on the pad.
        var panels = World.Items.Values.OfType<InteractionTeleporter>()
            .Where(w => w.Map == map && bounds.Contains(w.Location) && w.ItemID is 0x2949 or 0x294F).ToArray();
        Require(panels.Length == 12, "Missing or duplicate Citadel wall panels");
        foreach (var (wall, floor) in new (Point3D, Point3D)[]
        {
            (new(77, 1871, 1), new(77, 1872, 0)),
            (new(123, 1903, 1), new(123, 1902, 0)),
            (new(71, 1890, 1), new(72, 1890, 0)),
            (new(73, 1909, 1), new(72, 1909, 0)),
            (new(103, 1891, 1), new(102, 1891, 0)),
            (new(100, 1918, 1), new(101, 1918, 0)),
            (new(123, 1927, 1), new(122, 1927, 0)),
            (new(135, 1928, 1), new(136, 1928, 0)),
            (new(156, 1874, 1), new(156, 1873, 0)),
            (new(140, 1859, 1), new(140, 1860, 0)),
            (new(144, 1950, 1), new(143, 1950, 0)),
            (new(175, 1914, 1), new(176, 1914, 0)),
        })
        {
            var panel = panels.Single(w => w.Location == wall);
            var pad = gates.Single(g => g.Map == map && g.Location == floor);
            var approach = new Point3D(2 * floor.X - wall.X, 2 * floor.Y - wall.Y, floor.Z);
            player.MoveToWorld(approach, map);
            panel.OnDoubleClick(player);
            Require(player.Map == map && player.Location == pad.PointDest, $"Could not open Citadel wall at {wall} from {approach}");
        }

        void Via(Point3D pad, Point3D landing)
        {
            Require(!portalTiles.Contains(new Point2D(landing.X, landing.Y)), $"Citadel arrival on a trigger at {landing}");
            WalkTo(pad);
            Require(player.Map == map && player.Location == landing,
                $"Citadel pad at {pad} should land at {landing}, arrived at {player.Location}");
        }

        void WalkTo(Point3D pad)
        {
            var start = player.Location;
            var pending = new Queue<Point3D>();
            var previous = new Dictionary<Point3D, (Point3D Tile, Direction Direction)> { [start] = default };
            pending.Enqueue(start);
            while (pending.TryDequeue(out var point) && point != pad)
            {
                for (int i = 0; i < 8; i++)
                {
                    var direction = (Direction)i;
                    var next = point;
                    Server.Movement.Movement.Offset(direction, ref next);
                    if (!bounds.Contains(next) || !Server.Movement.Movement.CheckMovement(player, map, point, direction, out int z))
                        continue;
                    next.Z = z;
                    if (next != pad && portalTiles.Contains(new Point2D(next.X, next.Y)))
                        continue;
                    if (previous.TryAdd(next, (point, direction)))
                        pending.Enqueue(next);
                }
            }
            Require(previous.ContainsKey(pad), $"No walking route from {start} to Citadel pad at {pad}");

            var path = new Stack<Direction>();
            for (var point = pad; point != start; point = previous[point].Tile)
                path.Push(previous[point].Direction);
            foreach (var direction in path)
            {
                player.Direction = direction;
                player.Move(direction);
            }
        }
    }

    private static void Reload()
    {
        Require(World.Items.Values.OfType<PactDungeonPassage>().Count() == 44, "Dungeon passages changed across restart");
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
