// SPDX-License-Identifier: GPL-3.0-or-later
using Server;
using Server.Mobiles;
using Server.Network;
using Server.Targeting;

namespace Sanctuary;

// Quick-slot fixture for every class: start a target cursor that dismisses one summoned creature.
public static class Unsummon
{
    internal static bool Begin(PlayerMobile player)
    {
        player.SendMessage("Select a summoned creature to dismiss it.");
        player.Target = new DismissTarget(player.NetState);
        return true;
    }

    private sealed class DismissTarget : Target
    {
        private readonly NetState _connection;
        internal DismissTarget(NetState connection) : base(-1, true, TargetFlags.None)
        {
            _connection = connection;
            // Ownership is the gate; pets may stand inside houses or behind obstacles.
            CheckLOS = false;
        }
        protected override void OnTarget(Mobile from, object selected)
        {
            if (from is not PlayerMobile player || !ReferenceEquals(player.NetState, _connection))
            {
                return;
            }
            if (selected is BaseCreature pet && pet.ControlMaster == player && PersistentMinions.Behavior(pet) != null)
            {
                pet.Delete();
            }
            else
            {
                player.SendMessage("You can't dismiss that.");
            }
        }
    }
}