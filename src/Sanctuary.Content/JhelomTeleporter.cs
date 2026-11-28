// SPDX-License-Identifier: GPL-3.0-or-later
using ModernUO.Serialization;
using Server;
using Server.Collections;
using Server.Items;

namespace Sanctuary;

[SerializationGenerator(0)]
public sealed partial class JhelomTeleporter : Teleporter
{
    private const int Sparkles = 0x375A;
    private const int ReturnPad = 0x1809;
    private static readonly Point3D _plazaPad = new(1414, 3828, 5);
    private static readonly Point3D _plazaLanding = new(1414, 3829, 5);

    private static readonly (Point3D From, Point3D To, int Graphic, string Name)[] _routes =
    [
        (new(1409, 3824, 5), new(1124, 3623, 5), 0x17EE, "To Jhelom’s north island"),
        (new(1419, 3832, 5), new(1466, 4015, 5), 0x1800, "To Jhelom’s south island"),
        (_plazaPad, new(1499, 3772, 5), Sparkles, "To the Jhelom moongate"),
        (new(1142, 3621, 5), _plazaLanding, ReturnPad, "To central Jhelom"),
        (new(1406, 3996, 6), _plazaLanding, ReturnPad, "To central Jhelom"),
        (new(1498, 3771, 5), _plazaLanding, Sparkles, "To central Jhelom")
    ];

    private JhelomTeleporter(Point3D to, Map map, int graphic, string name) : base(to, map)
    {
        ItemID = graphic;
        Name = name;
        Visible = true;
    }

    internal static void Install(Map map)
    {
        foreach (var (from, to, graphic, name) in _routes)
        {
            JhelomTeleporter passage = null;
            using var obsolete = PooledRefList<Item>.Create();
            foreach (var item in map.GetItemsAt<Item>(from))
            {
                // The stock south island decoration sits one Z below the walkable floor.
                if (item.Z != from.Z && (from.X != 1406 || item.Z != 5))
                    continue;
                if (item is JhelomTeleporter existing && existing.Location == from && passage == null)
                {
                    passage = existing;
                    continue;
                }
                if (item is JhelomTeleporter
                    || !item.Movable && item.GetType() == typeof(Static) && item.ItemID == graphic
                    || item is Teleporter stock && item.GetType() == typeof(Teleporter)
                        && (stock.MapDest == map || stock.MapDest == null)
                        && (stock.PointDest == to || to == _plazaLanding && stock.PointDest == _plazaPad))
                    obsolete.Add(item);
            }
            foreach (var item in obsolete)
                item.Delete();
            if (passage == null)
                new JhelomTeleporter(to, map, graphic, name).MoveToWorld(from, map);
        }
    }

    public override void AddProperties(IPropertyList list) { }

    public override void OnSingleClick(Mobile from) => LabelTo(from, Name);
}
