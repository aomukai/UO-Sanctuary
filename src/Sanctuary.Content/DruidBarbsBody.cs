// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using ModernUO.Serialization;
namespace Sanctuary;

[SerializationGenerator(0)]
public partial class DruidBarbsBody:DruidOakBody
{
    internal override CombatAbility SpiritAbility=>CombatAbility.SpiritOfBarbs;
    internal override void ScheduleAura(DateTime at)=>DruidWolverineAuras.Schedule(this,at);
    internal override void AdvanceAura(DateTime at)=>DruidWolverineAuras.Advance(this,at);
    internal override void StopAura()=>DruidWolverineAuras.Stop(this);
    public DruidBarbsBody()
    {
        SetHits(213);
    }
}
