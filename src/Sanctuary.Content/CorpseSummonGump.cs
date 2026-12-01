// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Gumps;
using Server.Items;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

internal readonly record struct CorpseSummonQuote(CorpseClaim Claim, Point3D Origin, Map Facet);

internal static class CorpseSummoning
{
    internal const int Fee = 10_000;

    internal static bool CanUse(PlayerMobile player, InsuranceClerk clerk) =>
        player is { Deleted: false, Alive: true, Criminal: false, Map: { } map } && map != Map.Internal
        && clerk is { Deleted: false, Alive: true } && map == clerk.Map
        && player.InRange(clerk, PortraitProtocol.NpcInteractionRange) && Math.Abs(player.Z - clerk.Z) < 16
        && player.CanSee(clerk) && player.InLOS(clerk) && ServerFeatureFlags.BankAccess;

    internal static CorpseSummonQuote[] Quotes(PlayerMobile player, InsuranceClerk clerk)
    {
        var quotes = new List<CorpseSummonQuote>();
        foreach (var claim in CorpseEscrow.Profiles.All.Where(claim => claim.Owner == player.Serial)
                     .OrderByDescending(claim => claim.Death))
        {
            if (FindBody(player, clerk, claim) is { } corpse)
                quotes.Add(new(claim, corpse.Location, corpse.Map));
        }
        return quotes.ToArray();
    }

    private static Corpse FindBody(PlayerMobile player, InsuranceClerk clerk, CorpseClaim claim)
    {
        if (claim.Owner != player.Serial || claim.Storage.Value != 0 || Core.Now >= claim.Death + CorpseEscrow.Lifetime
            || World.FindItem(claim.Corpse) is not Corpse { Deleted: false, Parent: null, OwnerWasBaseCreature: false, Map: { } map } corpse
            || map == Map.Internal || corpse.Owner != player || !ClassLoot.HasContents(corpse))
            return null;

        // A corpse delivered to a customer's feet is already within reach of this clerk.
        if (corpse.Map == clerk.Map && clerk.InRange(corpse, PortraitProtocol.NpcInteractionRange)
            && Math.Abs(clerk.Z - corpse.Z) < 16 && clerk.InLOS(corpse))
            return null;

        return corpse;
    }

    internal static bool Summon(PlayerMobile player, InsuranceClerk clerk, CorpseSummonQuote quote)
    {
        if (!CanUse(player, clerk))
        {
            player.SendMessage("Return to the insurance clerk to summon your corpse.");
            return false;
        }

        if (quote.Claim is not { } claim || CorpseEscrow.Profiles.Find(claim.Corpse) != claim
            || FindBody(player, clerk, claim) is not { } corpse || corpse.Map != quote.Facet || corpse.Location != quote.Origin)
        {
            player.SendMessage("That corpse is no longer available to summon.");
            return false;
        }

        var destination = player.Location;
        var map = player.Map;
        if (!map.CanFit(destination, 16, false, false, true))
        {
            player.SendMessage("Stand on a clear floor near the clerk and try again.");
            return false;
        }
        if (!SanctuaryBanking.TryPay(player, Fee))
        {
            player.SendMessage($"You need {Fee:N0} gold in your pack and bank to summon your corpse.");
            return false;
        }

        corpse.MoveToWorld(destination, map);
        player.SendMessage("The clerk has summoned your corpse to your feet.");
        return true;
    }
}

internal sealed class CorpseSummonGump(PlayerMobile player, InsuranceClerk clerk,
    CorpseSummonQuote[] quotes, int page = 0) : DynamicGump(30, 30)
{
    private const int PageSize = 4;
    private readonly NetState _connection = player.NetState;
    private bool _used;

    public override bool Singleton => true;

    internal static void Open(PlayerMobile player, InsuranceClerk clerk)
    {
        if (!CorpseSummoning.CanUse(player, clerk))
        {
            player.SendMessage("You must be alive and able to bank. Stand near the insurance clerk.");
            return;
        }
        player.SendGump(new CorpseSummonGump(player, clerk, CorpseSummoning.Quotes(player, clerk)));
    }

    protected override void BuildLayout(ref DynamicGumpBuilder b)
    {
        b.AddPage();
        b.AddBackground(0, 0, 480, quotes.Length == 0 ? 120 : 145 + 44 * Math.Min(PageSize, quotes.Length - page * PageSize), 5054);
        b.AddLabel(18, 16, 0x481, "Summon your corpse");
        b.AddButton(442, 16, 4017, 4019, 0);
        if (quotes.Length == 0)
        {
            b.AddLabel(18, 52, 0x481, "You have no corpses to summon.");
            b.AddLabel(18, 79, 0x47E, "For belongings in escrow, speak to a banker.");
            return;
        }

        b.AddLabel(18, 52, 0x481, $"{CorpseSummoning.Fee:N0} gold per corpse, from your pack and bank.");
        b.AddImageTiled(18, 75, 444, 1, 2624);
        int start = page * PageSize;
        int end = Math.Min(start + PageSize, quotes.Length);
        int y = 84;
        for (int i = start; i < end; i++, y += 44)
        {
            var quote = quotes[i];
            b.AddButton(18, y, 4005, 4007, 100 + i);
            b.AddLabel(53, y, 0x34, "Summon");
            string area = Region.Find(quote.Origin, quote.Facet).Name ?? quote.Facet.Name;
            b.AddLabel(128, y, 0x481, $"{area} ({quote.Origin.X}, {quote.Origin.Y})");
            b.AddLabel(128, y + 19, 0x47E, $"{quote.Claim.Death:yyyy-MM-dd HH:mm} UTC");
        }

        if (page > 0)
        {
            b.AddButton(18, y + 12, 4014, 4016, 1);
            b.AddLabel(53, y + 12, 0x481, "Previous");
        }
        if (end < quotes.Length)
        {
            b.AddButton(355, y + 12, 4005, 4007, 2);
            b.AddLabel(390, y + 12, 0x481, "Next");
        }
    }

    public override void OnResponse(NetState sender, in RelayInfo info)
    {
        if (_used || sender != _connection || sender.Mobile != player || player.NetState != _connection || info.ButtonID == 0)
            return;
        _used = true;

        if (info.ButtonID == 1 && page > 0 || info.ButtonID == 2 && (page + 1) * PageSize < quotes.Length)
        {
            if (CorpseSummoning.CanUse(player, clerk))
                player.SendGump(new CorpseSummonGump(player, clerk, quotes, page + (info.ButtonID == 1 ? -1 : 1)));
            return;
        }

        int index = info.ButtonID - 100;
        if (index >= 0 && index < quotes.Length && index / PageSize == page)
            CorpseSummoning.Summon(player, clerk, quotes[index]);
    }
}
