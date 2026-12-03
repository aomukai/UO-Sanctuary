// SPDX-License-Identifier: GPL-3.0-or-later
using Server;
using Server.Items;
using ModernUO.Serialization;

namespace Sanctuary;

[SerializationGenerator(0)]
public sealed partial class PactDungeonPassage : Teleporter
{
    private PactDungeonPassage(Point3D to, Map map, string name) : base(to, map)
    {
        Name = name;
        Visible = true;
        ItemID = 0x1809;
    }

    internal static void Install()
    {
        var hut = new Point3D(1349, 769, 14);
        var returnLanding = new Point3D(1349, 770, 15);
        Place(Map.Tokuno, hut, Map.Malas, new(107, 1884, 0), "Passage to the Iron Reed Citadel");
        Place(Map.Malas, new(106, 1884, 0), Map.Tokuno, returnLanding, "Return to Isamu-Jima");

        Place(Map.Tokuno, new(987, 196, 12), Map.Malas, new(67, 337, -1), "Enter the Fan Dancer Dojo");
        Place(Map.Malas, new(65, 337, 6), Map.Tokuno, new(983, 195, 24), "Return to Isamu-Jima");
        Place(Map.Malas, new(66, 352, -7), Map.Malas, new(63, 524, -1), "Descend to the second floor");
        Place(Map.Malas, new(61, 524, 6), Map.Malas, new(63, 352, -3), "Return to the first floor");
        Place(Map.Malas, new(103, 556, -8), Map.Malas, new(76, 691, -1), "Descend to the third floor");
        Place(Map.Malas, new(73, 691, 6), Map.Malas, new(100, 556, -2), "Return to the second floor");
        Place(Map.Ilshenar, new(1746, 1236, -30), Map.Ilshenar, new(2113, 830, -16), "Enter Blood");
        Place(Map.Ilshenar, new(2113, 829, -13), Map.Ilshenar, new(1746, 1235, -29), "Leave Blood");
    }

    private static void Place(Map fromMap, Point3D from, Map toMap, Point3D to, string name)
    {
        foreach (var item in fromMap.GetItemsAt<Item>(from))
            if (item is Teleporter gate && gate.MapDest == toMap && gate.PointDest == to) return;
        new PactDungeonPassage(to, toMap, name).MoveToWorld(from, fromMap);
    }
}
