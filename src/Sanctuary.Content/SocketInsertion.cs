// SPDX-License-Identifier: GPL-3.0-or-later
using Server;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

public abstract record SocketInsertion(PlayerMobile Owner, Item Host, GearState State, NetState Connection, long Session)
{
    private readonly EquipmentSalvage.Snapshot _hostSnapshot = new(Host);
    public bool Claimed { get; internal set; }

    internal static GearState AvailableHost(PlayerMobile owner, Item host)
    {
        if (!RuneSockets.Ready(owner) || !RuneSockets.Accessible(owner, host) || !ClassGear.Converted(host)
            || !GearDetails.Socketable(host) || host.Origin == ItemOrigin.Vendor)
            return null;

        var state = ClassGear.State(host);
        return state is { Identified: true, Starter: false } && RuneSockets.Filled(state) < state.SocketCount
            ? state : null;
    }

    internal bool TryClaim()
    {
        if (Claimed)
            return false;

        Claimed = true;
        if (!RuneSockets.Current(Owner, Session))
            return false;

        RuneSockets.End(Owner, Session);
        return ReferenceEquals(Connection, Owner.NetState) && AvailableHost(Owner, Host) is { } state
            && ReferenceEquals(state, State) && _hostSnapshot.Valid;
    }
}
