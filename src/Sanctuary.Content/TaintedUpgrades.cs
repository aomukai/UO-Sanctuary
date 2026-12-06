// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server;
using Server.Mobiles;
namespace Sanctuary;

// Approved Sanctuary additions to the summoned Succubus. Hard points are the
// Summon Succubus ranks frozen at her birth, like the other summons; the
// effective skill rank and later owner training remain independent.
internal static class TaintedUpgrades
{
    internal static int HardRank(Mobile actor)=>actor is WarlockTaintedBody{ControlMaster:PlayerMobile{Deleted:false}}
        ?SummonUpgradeSnapshots.HardRank(actor,CombatAbility.SummonTainted):0;
    // 10 hard points: half of the Fire Ball's damage is added as cold.
    internal static bool Frostfire(Mobile actor)=>HardRank(actor)>=10;
    // 20 hard points: the Fire Ball hits as if the target's fire resistance were
    // 25% lower - a quarter off the current value, never a literal -25.
    internal static int FirePenetration(Mobile actor)=>HardRank(actor)>=20?25:0;
}