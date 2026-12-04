// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Engines.Spawners;
using Server.Mobiles;
using Server.Network;
using Server.Regions;

namespace Sanctuary;

internal static class LunaDarkness
{
    internal const int DarknessLight = LightCycle.DungeonLevel;
    private const string CityName = "Luna";
    private static readonly Point3D _cityCenter = new(989, 520, -50);

    // Luna's stock vendor posts from Data/Spawns/shared/malas/Vendors.json.
    private static readonly HashSet<Guid> _vendorPosts =
    [
        new("0d9c6323-7da9-4e12-861a-76fd30b3e3dc"), new("3d301c77-1ade-4823-b2ff-f1d4e0ed2bf0"),
        new("54deea77-bc1e-446b-8274-ea23bddb369e"), new("79aa68b8-d2bd-4a4d-ad84-422588aeaaff"),
        new("7a10d380-53e3-48c9-9c5b-07a3c215032a"), new("7bd799ab-c7fb-446e-b6cb-580d1fe2f7fb"),
        new("99cde945-5b9c-4cff-924f-a59142bcbdb9"), new("a4200c02-8035-48bc-b79d-8b45225ffd4f"),
        new("c1bda852-fee4-45ee-aa79-630980bc44e9"), new("df531ac9-d2b0-48ae-bc19-dc043d6af3de"),
        new("e08eb38c-0b25-4387-8999-f9d8a0a877aa"), new("f62df843-74a7-4bb0-a101-53d1dc4cb806"),
    ];

    private sealed class Stay
    {
        internal TimerExecutionToken NextTick;
    }

    private sealed class DarknessRegion(Region luna) : BaseRegion(null, luna.Map, luna, luna.Priority + 1, luna.Area)
    {
        public override void AlterLightLevel(Mobile mobile, ref int global, ref int personal)
        {
            global = DarknessLight;
            personal = 0;
        }
    }

    private static readonly Dictionary<Serial, Stay> _occupants = [];
    private static DarknessRegion _region;

    public static void Configure()
    {
        EventSink.ServerStarted += Install;
        EventSink.Connected += mobile =>
        {
            if (mobile is PlayerMobile player)
                Timer.DelayCall(() => Refresh(player));
        };
        EventSink.Disconnected += mobile => Remove(mobile.Serial);
        EventSink.Logout += mobile => Remove(mobile.Serial);
        BaseSpawner.ResidentSpawned += (spawner, resident) =>
        {
            if (IsStockVendorPost(spawner))
            {
                spawner.Running = false;
                ParkVendor(resident, spawner);
            }
        };
    }

    public static void Initialize() => ClassMapHooks.LocationChanged += mobile =>
    {
        if (mobile is PlayerMobile player)
            Refresh(player);
    };

    private static void Install()
    {
        var luna = Region.Find(_cityCenter, Map.Malas).GetRegion(CityName);
        if (luna == null)
            return;

        _region = new DarknessRegion(luna);
        _region.Register();

        foreach (var post in World.Items.Values.OfType<BaseSpawner>())
        {
            if (!IsStockVendorPost(post))
                continue;

            post.Running = false;
            foreach (var resident in post.Spawned.Keys.OfType<Mobile>().ToArray())
                ParkVendor(resident, post);
        }
    }

    internal static bool IsStockVendorPost(BaseSpawner post) =>
        post.Map == Map.Malas && _vendorPosts.Contains(post.Guid) && post.Region.IsPartOf(CityName);

    private static void ParkVendor(Mobile resident, BaseSpawner post)
    {
        if (resident is BaseVendor { Deleted: false, Controlled: false, Summoned: false } && resident.Map == post.Map)
            resident.Internalize();
    }

    internal static bool Contains(Mobile mobile) => mobile.Map == Map.Malas && _region?.Contains(mobile.Location) == true;

    internal static void Refresh(PlayerMobile player, bool resend = false)
    {
        var net = player.NetState;
        if (player.Deleted || net?.Running != true || !Contains(player))
        {
            if (Remove(player.Serial) && net?.Running == true)
                SendView(player, net, false);
            return;
        }

        if (!_occupants.ContainsKey(player.Serial))
        {
            var stay = new Stay();
            _occupants.Add(player.Serial, stay);
            Schedule(player, stay);
            resend = true;
        }

        if (resend)
            SendView(player, net, true);
    }

    private static bool Remove(Serial player)
    {
        if (!_occupants.Remove(player, out var stay))
            return false;

        stay.NextTick.Cancel();
        return true;
    }

    private static void Schedule(PlayerMobile player, Stay stay) =>
        Timer.StartTimer(TimeSpan.FromMilliseconds(Utility.RandomMinMax(1000, 2000)), () => Tick(player, stay), out stay.NextTick);

    private static void Tick(PlayerMobile player, Stay stay)
    {
        if (_occupants.GetValueOrDefault(player.Serial) != stay)
            return;

        if (player.Deleted || !Contains(player) || player.NetState?.Running != true)
        {
            Refresh(player);
            return;
        }

        if (player is { AccessLevel: AccessLevel.Player, Alive: true })
            SkillHealth.Damage(null, player, Utility.RandomMinMax(1, 3) * 256, SkillDamageKind.Periodic);

        if (_occupants.GetValueOrDefault(player.Serial) == stay)
            Schedule(player, stay);
    }

    private static void SendView(PlayerMobile player, NetState net, bool active)
    {
        player.CheckLightLevels(false);
        Span<byte> packet = stackalloc byte[LunaDarknessProtocol.Length];
        var writer = new SpanWriter(packet);
        writer.Write((byte)0xBF);
        writer.Write((ushort)LunaDarknessProtocol.Length);
        writer.Write(LunaDarknessProtocol.SubCommand);
        writer.Write(LunaDarknessProtocol.Version);
        writer.Write(active ? (byte)1 : (byte)0);
        net.Send(writer.Span);
    }
}
