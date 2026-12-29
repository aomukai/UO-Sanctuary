// SPDX-License-Identifier: GPL-3.0-or-later
using ModernUO.Serialization;
using Server.Mobiles;

namespace Sanctuary;

[SerializationGenerator(0)]
public partial class HealerCampHorse : Horse
{
    [Constructible]
    public HealerCampHorse()
    {
        Tamable = false;
        Blessed = true;
        CantWalk = true;
        FightMode = FightMode.None;
    }

    public override bool IsInvulnerable => true;
}
