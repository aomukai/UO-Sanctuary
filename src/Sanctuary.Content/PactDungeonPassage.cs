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
        var entrance = new Point3D(320, 408, 32);
        var returnLanding = new Point3D(320, 409, 32);
        var interiorLanding = new Point3D(101, 1884, 0);
        var exit = new Point3D(106, 1884, 0);

        var previousLanding = new Point3D(107, 1884, 0);
        var savedEntrance = FindSavedPassage(Map.Tokuno, entrance, Map.Malas, previousLanding)
            ?? FindSavedPassage(Map.Tokuno, new(1349, 769, 14), Map.Malas, previousLanding);
        if (savedEntrance != null)
        {
            if (savedEntrance.Location != entrance)
                savedEntrance.MoveToWorld(entrance, Map.Tokuno);
            savedEntrance.PointDest = interiorLanding;
        }
        if (FindSavedPassage(Map.Malas, exit, Map.Tokuno, new(1349, 770, 15)) is { } savedExit)
        {
            savedExit.PointDest = returnLanding;
            savedExit.Name = "Return to Tokuno";
        }

        Place(Map.Tokuno, entrance, Map.Malas, interiorLanding, "Passage to the Iron Reed Citadel");
        Place(Map.Malas, exit, Map.Tokuno, returnLanding, "Return to Tokuno");
        InstallCitadelRoute(interiorLanding);

        InstallFanDancerDojo();
        InstallYomotsuMines();
        Place(Map.Ilshenar, new(1746, 1236, -30), Map.Ilshenar, new(2113, 830, -16), "Enter Blood");
        Place(Map.Ilshenar, new(2113, 829, -13), Map.Ilshenar, new(1746, 1235, -29), "Leave Blood");
    }

    private static void InstallFanDancerDojo()
    {
        var malas = Map.Malas;
        var tokuno = Map.Tokuno;
        for (int y = 194; y <= 197; y++)
            PlaceVisiblePassage(tokuno, new(987, y, 12), malas, new(67, 337, -1), "Enter the Fan Dancer Dojo");

        Stair(65, 336, 339, 6, tokuno, new(983, 195, 24), "Return to Isamu-Jima");
        Stair(66, 351, 354, -7, malas, new(63, 524, -1), "Descend to the second floor");
        Stair(61, 523, 526, 6, malas, new(63, 352, -3), "Return to the first floor");
        // The cave descent has a lower tread in the middle.
        for (int y = 555; y <= 558; y++)
            PlaceVisiblePassage(malas, new(103, y, y == 556 ? -8 : -7), malas, new(76, 691, -1), "Descend to the third floor");
        Stair(73, 688, 694, 6, malas, new(100, 556, -2), "Return to the second floor");

        void Stair(int x, int firstY, int lastY, int z, Map destination, Point3D landing, string name)
        {
            for (int y = firstY; y <= lastY; y++)
                PlaceVisiblePassage(malas, new(x, y, z), destination, landing, name);
        }
    }

    private static void InstallYomotsuMines()
    {
        var mineLanding = new Point3D(5, 127, -1);
        var outdoorLanding = new Point3D(259, 785, 64);
        var stockMineLanding = new Point3D(5, 128, -1);

        for (int x = 257; x <= 260; x++)
        {
            var stockEntrance = new Point3D(x, 783, 63);
            foreach (var gate in Map.Tokuno.GetItemsAt<Teleporter>(stockEntrance))
                if (gate.Location == stockEntrance && gate.MapDest == Map.Malas && gate.PointDest == stockMineLanding)
                    gate.PointDest = mineLanding;

            var entrance = new Point3D(x, 784, x == 257 ? 64 : 63);
            PlaceVisiblePassage(Map.Tokuno, entrance, Map.Malas, mineLanding, "Enter the Yomotsu Mines");
        }

        for (int x = 3; x <= 8; x++)
            PlaceVisiblePassage(Map.Malas, new Point3D(x, 128, -1), Map.Tokuno, outdoorLanding, "Leave the Yomotsu Mines");
    }

    private static void PlaceVisiblePassage(Map map, Point3D from, Map destination, Point3D to, string name)
    {
        foreach (var gate in map.GetItemsAt<Teleporter>(from))
        {
            if (gate.Location != from || gate.MapDest != destination || gate.PointDest != to)
                continue;
            gate.Name = name;
            gate.ItemID = 0x1809;
            gate.Visible = true;
            gate.Active = true;
            return;
        }

        new PactDungeonPassage(to, destination, name).MoveToWorld(from, map);
    }

    private static void InstallCitadelRoute(Point3D entrance)
    {
        var map = Map.Malas;
        // The old linear route used the Executioner room's chute landing as an exit.
        FindSavedPassage(map, new(182, 1950, 0), map, new(122, 1902, 0))?.Delete();

        Pad(new(83, 1870, 0), new(88, 1883, 0), "Passage across the Citadel garden");
        Pad(new(83, 1885, 0), new(182, 1929, 0), "Enter the lower passage");
        Pad(new(181, 1932, 12), new(84, 1886, 0), "Climb to the garden chamber");
        Pad(new(91, 1883, 0), new(111, 1955, 0), "Enter the Citadel arena");
        Pad(new(114, 1955, 0), entrance, "Return to the Citadel entrance");

        // Garden doors. Each end deposits the player one tile beyond the opposite pad.
        Door(new(77, 1871, 0), new(77, 1872, 0), new(123, 1901, 0), "Enter the north stair hall");
        Door(new(123, 1903, 0), new(123, 1902, 0), new(77, 1873, 0), "Return to the northwest garden");
        Door(new(71, 1890, 0), new(72, 1890, 0), new(71, 1909, 0), "Enter the forked stair hall");
        Door(new(73, 1909, 0), new(72, 1909, 0), new(73, 1890, 0), "Return to the southwest garden");
        Door(new(103, 1891, 0), new(102, 1891, 0), new(102, 1918, 0), "Enter the east stairwell");
        Door(new(100, 1918, 0), new(101, 1918, 0), new(101, 1891, 0), "Return to the eastern garden");

        // Master Thief branch.
        Pad(new(115, 1907, 20), new(118, 1922, 0), "Climb to the inner passage");
        Pad(new(118, 1918, -14), new(114, 1902, 0), "Return to the north stair hall");
        Door(new(123, 1927, 0), new(122, 1927, 0), new(137, 1928, 0), "Enter the Master Thief hall");
        Door(new(135, 1928, 0), new(136, 1928, 0), new(121, 1927, 0), "Return to the inner passage");

        // The southwest fork goes down to the Executioner or up to the long corridor.
        Pad(new(89, 1921, -8), new(164, 1976, 0), "Descend to the Executioner hall");
        Pad(new(159, 1975, 17), new(87, 1921, 0), "Return to the forked stair hall");
        Pad(new(91, 1917, 15), new(144, 1901, 0), "Climb to the long corridor");
        Pad(new(142, 1901, -8), new(87, 1917, 0), "Return to the forked stair hall");
        Pad(new(174, 1879, 0), new(182, 1950, 0), "Drop to the Executioner hall");
        Pad(new(175, 1894, -13), new(102, 1920, 0), "Descend to the east stairwell");
        Pad(new(102, 1925, 17), new(175, 1897, 0), "Climb to the long corridor");

        // Grand Mage branch and the passage back to the garden chamber.
        Door(new(156, 1874, 0), new(156, 1873, 0), new(140, 1861, 0), "Enter the upper gallery");
        Door(new(140, 1859, 0), new(140, 1860, 0), new(156, 1872, 0), "Return to the long corridor");
        Pad(new(123, 1877, -11), new(160, 1921, 0), "Descend to the middle landing");
        Pad(new(161, 1918, 17), new(123, 1873, 0), "Climb to the upper gallery");
        Pad(new(161, 1924, -12), new(129, 1976, 0), "Descend to the Grand Mage hall");
        Pad(new(130, 1972, 12), new(160, 1921, 0), "Climb to the middle landing");
        FindSavedPassage(map, new(161, 1919, 12), map, new(123, 1874, -1))?.Delete();
        Door(new(144, 1950, 0), new(143, 1950, 0), new(177, 1914, 0), "Enter the garden passage");
        Door(new(175, 1914, 0), new(176, 1914, 0), new(142, 1950, 0), "Enter the Grand Mage hall");

        foreach (var tile in new Point3D[] { new(85, 1880, 0), new(90, 1919, 0), new(122, 1869, 0), new(137, 1916, 0) })
            Pad(tile, new(100, 1875, 0), "Return to the Citadel garden");

        void Pad(Point3D from, Point3D to, string name)
        {
            foreach (var saved in map.GetItemsAt<PactDungeonPassage>(from))
            {
                if (saved.Location != from || saved.MapDest != map) continue;
                saved.PointDest = to;
                saved.Name = name;
                return;
            }
            Place(map, from, map, to, name);
        }

        void Door(Point3D wall, Point3D floor, Point3D to, string name)
        {
            Pad(floor, to, name);
            // Draw a matching interactive panel just in front of the baked wall art.
            wall.Z++;
            foreach (var panel in map.GetItemsAt<InteractionTeleporter>(wall))
                if (panel.Location == wall && panel.MapDest == map && panel.PointDest == to) return;
            new InteractionTeleporter(to, map) { Name = name, ItemID = wall.X == floor.X ? 0x294F : 0x2949 }
                .MoveToWorld(wall, map);
        }
    }

    private static PactDungeonPassage FindSavedPassage(Map fromMap, Point3D from, Map toMap, Point3D to)
    {
        foreach (var gate in fromMap.GetItemsAt<PactDungeonPassage>(from))
            if (gate.Location == from && gate.MapDest == toMap && gate.PointDest == to) return gate;
        return null;
    }

    private static void Place(Map fromMap, Point3D from, Map toMap, Point3D to, string name)
    {
        foreach (var item in fromMap.GetItemsAt<Item>(from))
            if (item is Teleporter gate && gate.MapDest == toMap && gate.PointDest == to) return;
        new PactDungeonPassage(to, toMap, name).MoveToWorld(from, fromMap);
    }
}
