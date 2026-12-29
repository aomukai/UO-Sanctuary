// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using ModernUO.Serialization;
using Server;
using Server.Commands;
using Server.Items;
using Server.Mobiles;
using Server.Targeting;

namespace Sanctuary;

/// <summary>
/// A roadside healer camp: the wagon multi <see cref="CampMulti"/> dressed with a tripod cauldron, a
/// hitching post, a fallen log, a lit campfire, an open door pair, a healer sign and two residents.
/// </summary>
[SerializationGenerator(0)]
public partial class HealerCampSite : BaseMulti
{
    // Multi 0x1F4 ships the wagon and a collapsing roof; the engine builds it as Server.Multis.HealerCamp.
    internal const int CampMulti = 0x1F4;

    internal readonly record struct PropSpec(int Graphic, int X, int Y, int Rise, LightType? Light);

    // Offsets match free cells inside multi 0x1F4's 13x11 footprint, so the props stand on open ground.
    internal static readonly PropSpec[] SketchProps =
    [
        new(0x14E7, 4, 1, 0, null),                 // hitching post
        new(0x0974, -1, 3, 0, LightType.Circle225), // tripod and cauldron
        new(0x1BDD, 0, 4, 0, null)                  // fallen log
    ];

    internal static readonly Point2D[] NpcSpots = [new(0, 1), new(5, 1)];

    internal static readonly (int X, int Y, int Z)[] DoorSpots = [(-4, 4, 7), (-3, 4, 7)];
    internal static readonly Point3D SignSpot = new(-5, 5, -4);

    private static Point2D _footprintMin;
    private static Point2D _footprintMax;
    private static bool _footprintLoaded;

    [SerializableField(0, getter: "private", setter: "private")]
    private List<Item> _items = [];

    [SerializableField(1, getter: "private", setter: "private")]
    private List<Mobile> _mobiles = [];

    [SerializableField(2, getter: "private", setter: "private")]
    private bool _built;

    private Timer _buildTimer;

    [Constructible]
    public HealerCampSite() : base(CampMulti)
    {
        _buildTimer = Timer.DelayCall(TimeSpan.Zero, Build);
    }

    public override string DefaultName => "a healer camp";

    public static void Configure()
    {
        CommandSystem.Register("HealerCamp", AccessLevel.GameMaster, PlaceHealerCampCommand);
    }

    [Usage("HealerCamp [x y [z]]"),
     Description("Places a roadside healer camp with a wagon, healer, horse, hitching post and campfire.")]
    private static void PlaceHealerCampCommand(CommandEventArgs args)
    {
        var gm = args.Mobile;
        var map = gm.Map;
        if (map == null || map == Map.Internal)
            return;

        if (args.Length == 0)
        {
            gm.Target = new CampTarget(map);
            gm.SendMessage("Target the ground where the healer camp should stand.");
            return;
        }

        int z = 0;
        if (args.Length is not (2 or 3) || !int.TryParse(args.GetString(0), out int x)
            || !int.TryParse(args.GetString(1), out int y) || args.Length == 3 && !int.TryParse(args.GetString(2), out z))
        {
            gm.SendMessage("Use [HealerCamp x y with an optional z, or omit the coordinates to target the ground.");
            return;
        }

        if (!OnMap(map, x, y))
        {
            gm.SendMessage("That ground lies outside this facet.");
            return;
        }

        PlaceFor(gm, map, new(x, y, args.Length == 2 ? map.GetAverageZ(x, y) : z));
    }

    private sealed class CampTarget(Map map) : Target(-1, true, TargetFlags.None)
    {
        protected override void OnTarget(Mobile from, object targeted)
        {
            if (from.AccessLevel < AccessLevel.GameMaster || from.Map != map)
                return;
            if (targeted is LandTarget or StaticTarget && targeted is IPoint3D spot && OnMap(map, spot.X, spot.Y))
                PlaceFor(from, map, new(spot.X, spot.Y, map.GetAverageZ(spot.X, spot.Y)));
            else
                from.SendMessage("Target a ground tile where the healer camp should stand.");
        }
    }

    private static void PlaceFor(Mobile gm, Map map, Point3D center) =>
        gm.SendMessage(TryPlace(map, center, out var camp, out _)
            ? $"Placed {camp.Name} at {camp.Location}."
            : "The healer camp needs clear, dry ground for its wagon, props and folk.");

    internal static bool TryPlace(Map map, Point3D center, out HealerCampSite camp, out string reason)
    {
        camp = null;
        if (!Fits(map, center, out reason))
            return false;

        camp = new HealerCampSite();
        try
        {
            camp.MoveToWorld(center, map);
            camp.Build();
        }
        catch
        {
            camp.Delete();
            throw;
        }

        reason = null;
        return true;
    }

    /// <summary>Whether the camp can stand at <paramref name="center"/> without placing it.</summary>
    internal static bool Fits(Map map, Point3D center, out string reason)
    {
        if (map == null || map == Map.Internal || !OnMap(map, center.X, center.Y))
        {
            reason = "the ground lies outside this facet";
            return false;
        }

        foreach (var existing in map.GetItemsAt<HealerCampSite>(center))
        {
            if (existing.Location == center)
            {
                reason = "a healer camp already stands here";
                return false;
            }
        }

        LoadFootprint();
        for (int y = _footprintMin.Y; y <= _footprintMax.Y; y++)
        for (int x = _footprintMin.X; x <= _footprintMax.X; x++)
        {
            if (!Ground(map, center.X + x, center.Y + y))
            {
                reason = "the camp footprint reaches off-map or onto wet ground";
                return false;
            }
        }

        foreach (var prop in SketchProps)
        {
            if (!Clear(map, center, prop.X, prop.Y, prop.Rise))
            {
                reason = "a camp prop has no clear ground";
                return false;
            }
        }

        foreach (var spot in NpcSpots)
        {
            if (!Clear(map, center, spot.X, spot.Y, 0))
            {
                reason = "a camp resident has no clear ground";
                return false;
            }
        }

        foreach (var (dx, dy, dz) in DoorSpots)
        {
            if (!Clear(map, center, dx, dy, dz))
            {
                reason = "the wagon doorway has no clear ground";
                return false;
            }
        }

        if (!Clear(map, center, SignSpot.X, SignSpot.Y, SignSpot.Z))
        {
            reason = "the healer sign has no clear ground";
            return false;
        }

        reason = null;
        return true;
    }

    // Computed from the component offsets: MultiData's UOP path can leave MultiComponentList.Min/Max at
    // (0,0) because it maps flagValue 1 to TileFlag.None and then skips those entries when sizing.
    private static void LoadFootprint()
    {
        if (_footprintLoaded)
            return;

        _footprintLoaded = true;
        var list = MultiData.GetComponents(CampMulti).List;
        if (list is not { Length: > 0 })
            return;

        int minX = list[0].OffsetX, maxX = minX, minY = list[0].OffsetY, maxY = minY;
        for (int i = 1; i < list.Length; i++)
        {
            int x = list[i].OffsetX, y = list[i].OffsetY;
            if (x < minX) minX = x;
            else if (x > maxX) maxX = x;
            if (y < minY) minY = y;
            else if (y > maxY) maxY = y;
        }

        _footprintMin = new Point2D(minX, minY);
        _footprintMax = new Point2D(maxX, maxY);
    }

    private static bool Clear(Map map, Point3D center, int dx, int dy, int rise)
    {
        int x = center.X + dx, y = center.Y + dy;
        if (!Ground(map, x, y))
            return false;

        int z = map.GetAverageZ(x, y) + rise;
        return z is >= sbyte.MinValue and <= sbyte.MaxValue
            && map.CanFit(x, y, z, 8, checkBlocksFit: false, checkMobiles: false, requireSurface: false);
    }

    private static bool Ground(Map map, int x, int y) =>
        OnMap(map, x, y)
        && (TileData.LandTable[map.Tiles.GetLandTile(x, y).ID & TileData.MaxLandValue].Flags
            & (TileFlag.Wet | TileFlag.Impassable)) == 0;

    internal void Build()
    {
        _buildTimer?.Stop();
        _buildTimer = null;

        if (_built || Deleted || Map == null || Map == Map.Internal)
            return;

        _built = true;

        BaseDoor west, east;
        AddItem(west = new LightWoodGate(DoorFacing.WestCW), DoorSpots[0].X, DoorSpots[0].Y, DoorSpots[0].Z);
        AddItem(east = new LightWoodGate(DoorFacing.EastCCW), DoorSpots[1].X, DoorSpots[1].Y, DoorSpots[1].Z);

        west.Link = east;
        east.Link = west;

        AddItem(new Sign(SignType.Healer, SignFacing.West), SignSpot.X, SignSpot.Y, SignSpot.Z);

        foreach (var prop in SketchProps)
        {
            var item = new Static(prop.Graphic);
            if (prop.Light is { } light)
                item.Light = light;
            AddItem(item, prop.X, prop.Y, prop.Rise);
        }

        AddNpc(new HealerCampHealer(), NpcSpots[0].X, NpcSpots[0].Y);
        AddNpc(new HealerCampHorse(), NpcSpots[1].X, NpcSpots[1].Y);
    }

    private void AddItem(Item item, int xOffset, int yOffset, int zOffset)
    {
        _items.Add(item);
        item.Movable = false;
        item.MoveToWorld(new Point3D(X + xOffset, Y + yOffset, Map.GetAverageZ(X + xOffset, Y + yOffset) + zOffset), Map);
    }

    private void AddNpc(Mobile m, int xOffset, int yOffset)
    {
        _mobiles.Add(m);
        if (m is BaseVendor)
            m.Direction = Direction.South;
        m.MoveToWorld(new Point3D(X + xOffset, Y + yOffset, Map.GetAverageZ(X + xOffset, Y + yOffset)), Map);
    }

    public override void OnAfterDelete()
    {
        _buildTimer?.Stop();
        _buildTimer = null;

        foreach (var item in _items)
            item?.Delete();

        foreach (var mobile in _mobiles)
            mobile?.Delete();

        _items.Clear();
        _mobiles.Clear();

        base.OnAfterDelete();
    }

    [AfterDeserialization]
    private void AfterDeserialization()
    {
        if (!_built)
            _buildTimer = Timer.DelayCall(TimeSpan.Zero, Build);
    }

    private static bool OnMap(Map map, int x, int y) => (uint)x < map.Width && (uint)y < map.Height;
}
