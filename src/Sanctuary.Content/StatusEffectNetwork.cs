// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Server;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

public static class StatusEffectNetwork
{
    private sealed class Session
    {
        internal long NextPoll;
        internal Serial Target;
        internal string TargetName;
        internal SanctuaryStatusEffects.Entry[] Last = [];
    }

    private static readonly Dictionary<Serial, Session> _sessions = new();

    public static void Configure()
    {
        EventSink.Disconnected += player => _sessions.Remove(player.Serial);
        EventSink.Logout += player => _sessions.Remove(player.Serial);
    }

    internal static void Request(PlayerMobile player, NetState net, Serial selected, bool initial)
    {
        if (!StatNetwork.SupportsCurrentProtocol(player))
            return;
        if (!_sessions.TryGetValue(player.Serial, out var session))
            _sessions[player.Serial] = session = new Session();
        long tick = Core.TickCount;
        if (tick < session.NextPoll)
            return;
        session.NextPoll = tick + 300;

        var target = VisibleTarget(player, World.FindMobile(selected))
            ?? VisibleTarget(player, World.FindMobile(ClassCombat.For(player).Target))
            ?? VisibleTarget(player, player.Combatant);
        var targetId = target?.Serial ?? Serial.Zero;
        string targetName = target?.Name ?? "";
        var now = TimedEffects.TimeAt(tick);
        var entries = new List<SanctuaryStatusEffects.Entry>();
        SanctuaryStatusEffects.Collect(entries, player, now, false);
        if (target != null)
            SanctuaryStatusEffects.Collect(entries, target, now, true);
        if (!initial && targetId == session.Target && targetName == session.TargetName && entries.SequenceEqual(session.Last))
            return;

        var rows = entries.Take(StatusEffectProtocol.MaxEntries).Select(entry =>
            (entry, title: Encoding.UTF8.GetBytes(entry.Name), detail: Encoding.UTF8.GetBytes(entry.Description))).ToArray();
        byte[] targetText = Encoding.UTF8.GetBytes(targetName);
        if (targetText.Length > PortraitProtocol.MaxTextBytes)
            targetText = [];
        int length = 14 + targetText.Length + rows.Sum(row => 11 + row.title.Length + row.detail.Length);
        Span<byte> packet = new byte[length];
        var writer = AuthoredWriting.StartPacket(packet, StatusEffectProtocol.Snapshot);
        writer.Write(targetId.Value);
        AuthoredWriting.WriteFields(ref writer, [targetText]);
        writer.Write((byte)rows.Length);
        foreach (var (entry, title, detail) in rows)
        {
            writer.Write(entry.Icon);
            writer.Write(entry.Flags);
            uint milliseconds = entry.Until is { } deadline
                ? (uint)Math.Clamp(Math.Ceiling((deadline - now).TotalMilliseconds), 1, uint.MaxValue)
                : 0;
            writer.Write(milliseconds);
            AuthoredWriting.WriteFields(ref writer, [title, detail]);
        }
        net.Send(writer.Span);
        session.Target = targetId;
        session.TargetName = targetName;
        session.Last = entries.ToArray();
    }

    private static Mobile VisibleTarget(PlayerMobile player, Mobile candidate) =>
        player.Alive && candidate != null && player.InRange(candidate, 18) && Math.Abs(player.Z - candidate.Z) < 16
        && (ClassCombat.IsHostile(player, candidate) || ClassCombat.CanTargetHostileOrWild(player, candidate))
        && player.InLOS(candidate) ? candidate : null;
}
