// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Server;

namespace Sanctuary;

internal sealed class NinjaEmergencyEscape : GenericPersistence
{
    private sealed class Escape(Point3D? goal)
    {
        internal readonly Point3D? Goal = goal;
        internal TimerExecutionToken Timer;
    }

    private static readonly HashSet<Serial> _spent = [];
    private static readonly ConditionalWeakTable<EncounterCreature, Escape> _escape = new();

    public NinjaEmergencyEscape() : base("SanctuaryNinjaEmergencyEscape", 267) { }
    public static void Configure() => _ = new NinjaEmergencyEscape();

    internal static bool Active(EncounterCreature ninja) => _escape.TryGetValue(ninja, out _);

    internal static void TryStart(EncounterCreature ninja, Mobile attacker)
    {
        if (ninja is not { Alive: true, Deleted: false, Hits: 1 } || ninja.Map == null || ninja.Map == Map.Internal
            || !_spent.Add(ninja.Serial))
            return;

        NinjaHighCombat.Unlink(ninja);
        if (ninja.Hidden)
            ninja.RevealingAction();
        ninja.StopCombatActions();
        ninja.AIObject?.ResetApproachState();
        SkillHealth.SetBalance256(ninja, SkillHealth.Maximum256(ninja) / 4);

        var escape = new Escape(NinjaHighCombat.FindRetreat(ninja, attacker));
        _escape.Add(ninja, escape);
        NinjaHighCombat.ThrowSmoke(ninja);
        ninja.AllowedStealthSteps = 40;
        Timer.StartTimer(TimeSpan.FromSeconds(escape.Goal.HasValue ? 6 : 2), ninja.RevealingAction, out escape.Timer);
    }

    internal static bool Advance(EncounterCreature ninja)
    {
        if (!_escape.TryGetValue(ninja, out var escape))
            return false;
        if (!ninja.Hidden)
            ninja.RevealingAction();
        else if (!EliteCombat.CanAct(ninja) || !NamedControl.SpecialAllowed(ninja) || NinjaHighCombat.Rooted(ninja)
            || CreatureHitRecovery.Remaining(ninja) > 0)
            ninja.AIObject?.ClearMoveIntent();
        else if (escape.Goal is { } goal)
            ninja.AIObject?.MoveToPoint(goal, 0);
        return true;
    }

    internal static void OnMove(EncounterCreature ninja)
    {
        if (_escape.TryGetValue(ninja, out var state) && state.Goal == ninja.Location)
            ninja.RevealingAction();
    }

    internal static void End(EncounterCreature ninja)
    {
        if (!_escape.TryGetValue(ninja, out var state))
            return;
        _escape.Remove(ninja);
        state.Timer.Cancel();
        NpcUoTransientEffects.Reveal(ninja);
        ninja.AIObject?.ResetApproachState();
    }

    public override void Serialize(IGenericWriter writer)
    {
        _spent.RemoveWhere(serial => World.FindMobile(serial) is not { Alive: true, Deleted: false });
        writer.Write(0);
        writer.Write(_spent.Count);
        foreach (var serial in _spent)
            writer.Write(serial.Value);
    }

    public override void Deserialize(IGenericReader reader)
    {
        if (reader.ReadInt() != 0)
            throw new InvalidOperationException("Unknown ninja emergency escape version.");
        _spent.Clear();
        int count = reader.ReadInt();
        if (count is < 0 or > 100000)
            throw new InvalidOperationException("Invalid ninja emergency escape count.");
        for (int i = 0; i < count; i++)
            _spent.Add((Serial)reader.ReadUInt());
    }
}
