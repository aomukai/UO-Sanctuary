// SPDX-License-Identifier: GPL-3.0-or-later
using ModernUO.Serialization;
using Server;
using Server.Mobiles;

namespace Sanctuary;

[SerializationGenerator(0)]
public partial class HealerCampHealer : BaseHealer
{
    [Constructible]
    public HealerCampHealer()
    {
        Name = "Sunniva";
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
