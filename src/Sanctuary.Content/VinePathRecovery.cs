// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server;
using Server.Mobiles;

namespace Sanctuary;

internal sealed class VinePathRecovery
{
    private DateTime? _blockedSince;

    internal void Failed(DateTime at) => _blockedSince ??= at;

    internal void Reset() => _blockedSince = null;

    internal bool TryRecall(BaseCreature vine, PlayerMobile owner, DateTime at, out Point3D destination)
    {
        destination = default;
        if (_blockedSince == null)
            return false;

        if (vine.InRange(owner, 2) && Math.Abs(vine.Z - owner.Z) < 16 && vine.InLOS(owner))
        {
            Reset();
            return false;
        }

        if (at - _blockedSince.Value <= TimeSpan.FromSeconds(20))
            return false;

        if (PetGroundWorld.ZeroFootprint(owner.Map, owner.Location))
        {
            destination = owner.Location;
        }
        else if (!PersistentMinions.FindPosition(owner, out destination))
        {
            return false;
        }

        Reset();
        return true;
    }
}
