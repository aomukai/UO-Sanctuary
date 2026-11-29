// SPDX-License-Identifier: GPL-3.0-or-later
using Server;
using Server.Items;

namespace Sanctuary;

internal static class SolenHivePassages
{
    private sealed record Landing(Point2D Hole, Point3D? Up = null, Point3D? Right = null,
        Point3D? Down = null, Point3D? Left = null);

    private static readonly (Point2D Surface, Point2D Cave)[] _entrances =
    [
        (new(2608, 763), new(5918, 1794)), // Minoc
        (new(730, 1451), new(5654, 1791)), // Yew
        (new(1690, 2789), new(5655, 2018)), // Trinsic
        (new(1724, 814), new(5919, 2021)) // Britain
    ];

    private static readonly (Point2D From, Point2D To)[] _tunnels =
    [
        (new(5897, 1877), new(5871, 1867)),
        (new(5852, 1848), new(5771, 1867)),
        (new(5747, 1895), new(5658, 1898)),
        (new(5727, 1894), new(5756, 1794)),
        (new(5784, 1929), new(5700, 1929)),
        (new(5711, 1952), new(5657, 1954)),
        (new(5809, 1905), new(5876, 1891)),
        (new(5814, 2015), new(5913, 1893))
    ];

    // Stand beside the hole on the actual cave floor, which is uneven in these chambers.
    private static readonly Landing[] _landings =
    [
        new(new(5654, 1791), Down: new(5657, 1794, 4)),
        new(new(5655, 2018), Left: new(5654, 2022, 1)),
        new(new(5657, 1954), Right: new(5660, 1953, 1), Down: new(5660, 1957, 2)),
        new(new(5658, 1898), Left: new(5657, 1901, 1)),
        new(new(5700, 1929), Down: new(5703, 1932, 2)),
        new(new(5711, 1952), Left: new(5710, 1956, 0)),
        new(new(5727, 1894), Down: new(5730, 1897, 2)),
        new(new(5747, 1895), Up: new(5745, 1894, 1), Right: new(5749, 1893, 1),
            Down: new(5750, 1898, 1), Left: new(5746, 1899, 1)),
        new(new(5756, 1794), Up: new(5754, 1793, 2), Right: new(5759, 1793, 3),
            Down: new(5759, 1797, 3), Left: new(5754, 1797, 3)),
        new(new(5784, 1929), Down: new(5787, 1932, 1)),
        new(new(5809, 1905), Left: new(5808, 1908, 1)),
        new(new(5814, 2015), Down: new(5817, 2018, 1), Left: new(5813, 2019, 1)),
        new(new(5871, 1867), Down: new(5874, 1870, 2), Left: new(5870, 1870, 1)),
        new(new(5913, 1893), Down: new(5916, 1896, 1)),
        new(new(5919, 2021), Right: new(5922, 2020, 1))
    ];

    internal static void Install(Map map)
    {
        foreach (var (surface, cave) in _entrances)
            SHTeleporter.Link(Add(map, surface, true), Add(map, cave));
        foreach (var (from, to) in _tunnels)
            SHTeleporter.Link(Add(map, from), Add(map, to));

        // The stock route out of the secret cave shares the Yew exit.
        Add(map, new(5734, 1859)).ChangeDest(Add(map, new(730, 1451), true));

        foreach (var landing in _landings)
        {
            var hole = Add(map, landing.Hole);
            if (landing.Up is { } up)
                hole.UpTele.TelePoint = up;
            if (landing.Right is { } right)
                hole.RightTele.TelePoint = right;
            if (landing.Down is { } down)
                hole.DownTele.TelePoint = down;
            if (landing.Left is { } left)
                hole.LeftTele.TelePoint = left;
        }
    }

    private static SHTeleporter Add(Map map, Point2D point, bool surface = false)
    {
        var hole = SHTeleporter.AddSHT(map, surface, point.X, point.Y, 0);
        hole.ChangeActive(true);
        return hole;
    }
}
