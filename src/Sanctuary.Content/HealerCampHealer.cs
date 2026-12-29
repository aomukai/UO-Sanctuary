// SPDX-License-Identifier: GPL-3.0-or-later
using ModernUO.Serialization;
using Server;
using Server.Mobiles;

namespace Sanctuary;

[SerializationGenerator(0)]
public partial class HealerCampHealer : BaseHealer
{
    /// <summary>
    /// One camp per road: a shared pool keeps a road full of camps reading as different healers
    /// rather than the same Sunniva at every halt.
    /// </summary>
    internal static readonly string[] Names =
    [
        "Sunniva", "Evelyn", "Johanna", "Itzel", "Jordin", "Fatima", "Dixie", "Whitney", "Shayla",
        "Brisa", "Selena", "Amiyah", "Cassidy", "Kenley", "Destinee", "Irene", "Gabriela", "Charity",
        "Leyla", "Julianne", "Helen", "Bridget", "Aleah", "Grace", "Crystal", "Clara", "Jennifer",
        "Mckayla", "Juliana", "Lauren", "Taniyah", "Estrella", "Kate", "Jaida", "Jessie", "Elizabeth",
        "Carmen", "Jewel", "Aimee", "Emily", "Jenna", "Gemma", "Maci", "Madisyn", "Nataly", "Ayana",
        "Yamilet", "Norah"
    ];

    [Constructible]
    public HealerCampHealer()
    {
        Name = Utility.RandomList(Names);
        Title = "the healer";
        CantWalk = true;
    }

    // BaseVendor dresses the body inside its own constructor, before this one runs: pinning the
    // gender there keeps every pool name on a woman instead of a random-gender vendor.
    public override bool GetGender() => true;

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
