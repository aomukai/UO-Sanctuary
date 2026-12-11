// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
using Server.Multis;

namespace Sanctuary.Integration;

/// <summary>
/// Disposable GM console probe: an earned wardrobe locked down inside a house must stay usable by
/// its recipient (house regions otherwise deny locked-down non-container items). The synthetic cycle
/// locks a fresh wardrobe down in a placed house, verifies the recipient keeps access and strangers
/// do not, then restores the world. With [name], every world wardrobe of that character is audited.
/// Usage: wardrobe-lockdown-check [name]
/// </summary>
public static class WardrobeLockdownProbe
{
    private static readonly ILogger _log = LogFactory.GetLogger(typeof(WardrobeLockdownProbe));

    public static void Configure() => ConsoleInputHandler.RegisterCommand("wardrobe-lockdown-check",
        "Verify locked-down earned wardrobes stay accessible to their recipient", arg => Core.LoopContext.Post(() =>
        {
            try { Check((arg ?? "").Trim()); _log.Information("{Command}: passed", "wardrobe-lockdown-check"); }
            catch (Exception e) { _log.Error(e, "{Command}: failed", "wardrobe-lockdown-check"); }
        }));

    private static void Require(bool condition, string why)
    {
        if (!condition) { throw new InvalidOperationException(why); }
    }

    private static void Check(string name)
    {
        SyntheticCycle();

        var wardrobes = World.Items.Values.OfType<EarnedWardrobe>().Where(w => !w.Deleted).ToList();

        if (name.Length > 0)
        {
            var target = World.Mobiles.Values.OfType<PlayerMobile>()
                .FirstOrDefault(p => !p.Deleted && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
            Require(target != null, $"No character matches \"{name}\"");
            wardrobes = wardrobes.Where(w => w.Recipient == target.Serial.Value).ToList();
        }

        foreach (var wardrobe in wardrobes)
        {
            var recipient = World.FindMobile((Serial)wardrobe.Recipient) as PlayerMobile;
            _log.Information("wardrobe-lockdown-check: wardrobe serial={Serial} locked={Locked} secure={Secure} house={House} recipient={Recipient}",
                wardrobe.Serial.Value, wardrobe.IsLockedDown, wardrobe.IsSecure,
                BaseHouse.FindHouseAt(wardrobe)?.Serial.Value.ToString() ?? "<none>", recipient?.Name ?? "<unknown>");

            if (recipient != null && wardrobe.IsLockedDown)
            {
                Require(wardrobe.IsAccessibleTo(recipient), $"{recipient.Name} lost access to their locked-down wardrobe");
            }
        }

        _log.Information("wardrobe-lockdown-check: audited {Count} world wardrobes", wardrobes.Count);
    }

    private static void SyntheticCycle()
    {
        var house = World.Items.Values.OfType<BaseHouse>().FirstOrDefault(h => !h.Deleted && h.Map != Map.Internal);

        if (house is null)
        {
            _log.Information("wardrobe-lockdown-check: no placed house; synthetic lockdown cycle skipped");
            return;
        }

        var recipient = new PlayerMobile { Body = 0x190, Player = true, Name = "WardrobeLockdownCheck" };
        var wardrobe = new EarnedWardrobe(recipient);
        var spot = FindSpot(house, wardrobe);
        Require(spot != null, $"House {house.Serial.Value} has no interior tile for the synthetic wardrobe");

        try
        {
            wardrobe.MoveToWorld(spot.Value, house.Map);
            Require(BaseHouse.FindHouseAt(wardrobe) == house, "Synthetic wardrobe did not land inside the house");

            house.LockDowns.Add(wardrobe);
            wardrobe.IsLockedDown = true;
            Require(house.HasLockedDownItem(wardrobe), "Synthetic lockdown did not register");

            Require(wardrobe.IsAccessibleTo(recipient), "Recipient cannot access their locked-down wardrobe");

            var stranger = new PlayerMobile { Body = 0x190, Player = true, Name = "WardrobeLockdownStranger" };
            Require(!wardrobe.IsAccessibleTo(stranger), "Stranger can access a locked-down wardrobe");

            _log.Information("wardrobe-lockdown-check: synthetic cycle passed on house {House} (recipient kept, stranger denied)", house.Serial.Value);
        }
        finally
        {
            if (house.LockDowns.Contains(wardrobe)) { house.LockDowns.Remove(wardrobe); }
            wardrobe.IsLockedDown = false;
            wardrobe.Delete();
        }
    }

    private static Point3D? FindSpot(BaseHouse house, Item item)
    {
        var height = item.ItemData.Height;

        for (var floor = 0; floor <= 3; ++floor)
        {
            var z = house.Z + floor * 16;

            for (var dx = -32; dx <= 32; ++dx)
            {
                for (var dy = -32; dy <= 32; ++dy)
                {
                    var point = new Point3D(house.X + dx, house.Y + dy, z);
                    if (house.IsInside(point, height)) { return point; }
                }
            }
        }

        return null;
    }
}