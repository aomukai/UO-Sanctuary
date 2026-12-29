// SPDX-License-Identifier: GPL-3.0-or-later
using ModernUO.Serialization;
using Server;
using Server.Mobiles;

namespace Sanctuary;

[SerializationGenerator(0)]
public partial class FjellheimHealer : BaseHealer
{
    internal static readonly Point3D Post = new(3994, 579, 0);

    [Constructible]
    public FjellheimHealer()
    {
        Name = "Halldis";
        Title = "the healer";
        CantWalk = true;
    }

    public override bool IsInvulnerable => true;
    public override bool HealsYoungPlayers => false;

    public override void OnDoubleClick(Mobile from)
    {
        if (from is not PlayerMobile player || player.Map != Map || !InRange(player, PortraitProtocol.NpcInteractionRange))
            return;

        if (!player.Alive)
        {
            if (Map.CanFit(player.Location, 16, false, false))
                OfferResurrection(player);
            return;
        }

        base.OnDoubleClick(player);
    }
}
