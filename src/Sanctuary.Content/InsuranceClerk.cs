// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using ModernUO.Serialization;
using Server;
using Server.Engines.Spawners;
using Server.Items;
using Server.Logging;
using Server.Misc;
using Server.Mobiles;

namespace Sanctuary;

[SerializationGenerator(0)]
public sealed partial class InsuranceClerk : BaseCreature
{
    [Constructible]
    public InsuranceClerk() : base(AIType.AI_Vendor, FightMode.None, 10, 1)
    {
        Name = NameList.RandomName("male");
        Title = "the insurance clerk";
        Body = 0x190;
        Hue = Race.Human.RandomSkinHue();
        CantWalk = true;
        RangeHome = 0;
        Utility.AssignRandomHair(this);
        AddItem(new FancyShirt(0x47E));
        AddItem(new LongPants(0x455));
        AddItem(new Boots(0x59C));
    }

    public override bool IsInvulnerable => true;
    public override bool CanTeach => false;

    public override void OnDoubleClick(Mobile from)
    {
        if (from is PlayerMobile player)
            CorpseSummonGump.Open(player, this);
    }
}

internal static class InsuranceClerks
{
    // Banks such as New Haven can have several banker posts in the same building.
    private const int BankRadius = 14;
    private static readonly ILogger _logger = LogFactory.GetLogger(typeof(InsuranceClerks));

    public static void Configure() => EventSink.ServerStarted += () => Timer.DelayCall(Install);

    internal static void Install()
    {
        foreach (var banker in World.Mobiles.Values.OfType<Banker>().OrderBy(banker => banker.Serial.Value).ToArray())
            EnsureAtBank(banker);
    }

    internal static void EnsureAtBank(Banker banker)
    {
        if (banker is not { Alive: true, Deleted: false, Map: { } map } || map == Map.Internal)
            return;

        var anchor = banker.Spawner is BaseSpawner spawner && spawner.Map == map ? spawner.Location
            : banker.Home != Point3D.Zero && banker.HomeMap == map ? banker.Home : banker.Location;
        var bankRegion = Region.Find(anchor, map);
        // The Britain bank keeps its clerk at the desk behind the banking floor.
        var desk = map == Map.Trammel && Math.Abs(anchor.X - 1425) <= 2 && Math.Abs(anchor.Y - 1690) <= 2
            ? new Point3D(1433, 1684, 0)
            : (Point3D?)null;
        foreach (var clerk in map.GetMobilesInRange<InsuranceClerk>(anchor, BankRadius))
        {
            if (clerk.Alive && Math.Abs(clerk.Z - anchor.Z) < 8 && clerk.Region == bankRegion)
            {
                if (map == Map.Tokuno && bankRegion.IsPartOf("Zento")) clerk.Name = "Tadashi";
                if (desk is { } seat && clerk.Location != seat)
                {
                    clerk.MoveToWorld(seat, map);
                    clerk.Home = seat;
                }
                return;
            }
        }

        if ((desk ?? FindPost(map, anchor, bankRegion)) is not { } post)
        {
            _logger.Warning("No insurance clerk floor near bank at {Location} on {Facet}", anchor, map.Name);
            return;
        }

        var resident = new InsuranceClerk { Home = post, HomeMap = map, Direction = Direction.South };
        if (map == Map.Tokuno && bankRegion.IsPartOf("Zento")) resident.Name = "Tadashi";
        resident.MoveToWorld(post, map);
    }

    private static Point3D? FindPost(Map map, Point3D anchor, Region bankRegion)
    {
        var eye = new Point3D(anchor.X, anchor.Y, anchor.Z + 14);
        for (int radius = 2; radius <= 5; radius++)
        {
            for (int dx = -radius; dx <= radius; dx++)
            for (int dy = -radius; dy <= radius; dy++)
            {
                if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius)
                    continue;

                var point = new Point3D(anchor.X + dx, anchor.Y + dy, anchor.Z);
                if (!map.CanFit(point, 16, false, true, true) || Region.Find(point, map) != bankRegion
                    || !map.LineOfSight(eye, new Point3D(point.X, point.Y, point.Z + 14)))
                    continue;

                for (int direction = 0; direction < 8; direction += 2)
                {
                    var neighbor = point;
                    Server.Movement.Movement.Offset((Direction)direction, ref neighbor);
                    if (map.CanFit(neighbor, 16, false, true, true))
                        return point;
                }
            }
        }
        return null;
    }
}
