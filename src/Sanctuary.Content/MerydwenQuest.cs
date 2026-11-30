// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Server;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

internal static partial class MerydwenQuest
{
    private const int TrustLevels = 3;
    private readonly record struct Journey(MerydwenStage Stage, int Levels, DateTime AtCap, DateTime SilasReturns,
        bool PassagePaid, byte Scenes, MerydwenStage AbandonedFrom);
    private static QuestProfiles _profiles;
    private static readonly HashSet<Serial> _dungeonVisits = [];
    private static readonly HashSet<Serial> _deraneRoomVisits = [];
    private static readonly Dictionary<Serial, DateTime> _silasTimers = [];

    public static void Configure()
    {
        _profiles = new();
        EventSink.ServerStarted += Install;
        EventSink.Connected += mobile =>
        {
            if (mobile is PlayerMobile player)
                Timer.DelayCall(() =>
                {
                    if (Stage(player) == MerydwenStage.Deferred
                        && DungeonPlayerScaling.Contains(player.Map, player.Location, player.Region))
                        _dungeonVisits.Add(player.Serial);
                    ScheduleSilas(player);
                    TryStartDeraneScene(player);
                });
        };
        EventSink.Disconnected += player =>
        {
            _dungeonVisits.Remove(player.Serial);
            _deraneRoomVisits.Remove(player.Serial);
        };
    }

    public static void Initialize() => ClassMapHooks.LocationChanged += OnMove;

    private static Journey Progress(PlayerMobile player) => _profiles.Journeys.GetValueOrDefault(player.Serial);
    internal static MerydwenStage Stage(PlayerMobile player) => Progress(player).Stage;
    internal static bool PassagePaid(PlayerMobile player) => Progress(player).PassagePaid;
    internal static DateTime SilasReturns(PlayerMobile player) => Progress(player).SilasReturns;
    internal static bool SilasReady(PlayerMobile player, DateTime now) =>
        Progress(player) is { Stage: MerydwenStage.Waiting, SilasReturns: var due } && now >= due;

    private static bool Advance(PlayerMobile player, MerydwenStage expected, MerydwenStage next)
    {
        var journey = Progress(player);
        if (journey.Stage != expected)
            return false;
        bool unlocksMeeting = next == MerydwenStage.Confront && (journey.Scenes & MerydwenJournalState.Accepted) == 0;
        byte scenes = journey.Scenes;
        if (next == MerydwenStage.Confront)
            scenes |= MerydwenJournalState.Accepted;
        if (next == MerydwenStage.Deferred && (scenes & MerydwenJournalState.Postponed) == 0)
        {
            scenes |= MerydwenJournalState.Postponed;
            if ((scenes & MerydwenJournalState.Accepted) != 0)
                scenes |= MerydwenJournalState.PostponedAfterAcceptance;
        }
        _profiles.Journeys[player.Serial] = journey with
        {
            Stage = next,
            Scenes = scenes,
            AbandonedFrom = next == MerydwenStage.Abandoned ? expected : journey.AbandonedFrom
        };
        if (next == MerydwenStage.Deferred && DungeonPlayerScaling.Contains(player.Map, player.Location, player.Region))
            _dungeonVisits.Add(player.Serial);
        SendJournal(player);
        if (unlocksMeeting)
            SendVisibleActor(player, _derane);
        return true;
    }

    internal static Merydwen Present(PlayerMobile player) =>
        MercenaryCare.ActiveStoryCompanion(player) is Merydwen { Recruited: true, Deleted: false, Alive: true,
            IsDeadBondedPet: false } merydwen && merydwen is not Nightwind && MercenaryCare.IsCompanion(player, merydwen)
            && merydwen.Map == player.Map && Math.Abs(merydwen.Z - player.Z) < 16 && player.InRange(merydwen, 12)
            ? merydwen : null;

    internal static void RecordLevels(PlayerMobile player, int gained)
    {
        var journey = Progress(player);
        if (journey.Stage != MerydwenStage.None || gained <= 0 || Present(player) == null)
            return;
        _profiles.Journeys[player.Serial] = journey with { Levels = Math.Min(TrustLevels, journey.Levels + gained) };
        Observe(player);
    }

    internal static void RecordLevelCap(PlayerMobile player, int level)
    {
        if (level != 99)
            return;
        var journey = Progress(player);
        if (journey is { Stage: MerydwenStage.None, AtCap: var at } && at == default)
            _profiles.Journeys[player.Serial] = journey with { AtCap = DateTime.UtcNow };
    }

    internal static void Observe(PlayerMobile player)
    {
        var journey = Progress(player);
        if (journey.Stage != MerydwenStage.None || journey.Levels < TrustLevels
            && (journey.AtCap == default || DateTime.UtcNow - journey.AtCap < TimeSpan.FromDays(7)))
            return;
        if (player.NetState is not { Running: true } connection || !player.Alive || Present(player) is not { } companion)
            return;
        if (Advance(player, MerydwenStage.None, MerydwenStage.Invitation))
            companion.PrivateOverheadMessage(MessageType.Regular, 0x30, false,
                "There’s something I’d like to talk to you about, when you’ve a moment.", connection);
    }

    private static void OnMove(Mobile mobile)
    {
        if (mobile is not PlayerMobile { Alive: true, NetState.Running: true } player)
            return;
        if (!InDeraneRoom(player))
            _deraneRoomVisits.Remove(player.Serial);
        else
            TryStartDeraneScene(player);
        if (player.Map == null || player.Map == Map.Internal || Stage(player) != MerydwenStage.Deferred)
            return;
        if (!DungeonPlayerScaling.Contains(player.Map, player.Location, player.Region))
        {
            _dungeonVisits.Remove(player.Serial);
            return;
        }
        if (!_dungeonVisits.Contains(player.Serial))
            Timer.DelayCall(() =>
            {
                if (player is { Alive: true, NetState: { Running: true } connection }
                    && Stage(player) == MerydwenStage.Deferred && Present(player) is { } companion
                    && DungeonPlayerScaling.Contains(player.Map, player.Location, player.Region)
                    && _dungeonVisits.Add(player.Serial))
                    companion.PrivateOverheadMessage(MessageType.Regular, 0x30, false,
                        "Don’t forget our business in Nujel’m, darling.", connection);
            });
    }

    private static bool TryStartDeraneScene(PlayerMobile player)
    {
        if (!StatNetwork.SupportsCurrentProtocol(player) || !ValidDeraneScene(player, _derane)
            || !_deraneRoomVisits.Add(player.Serial))
            return false;
        OpenDerane(player, _derane);
        return true;
    }

    private static bool Abandon(PlayerMobile player, MerydwenStage expected)
    {
        if (Stage(player) != expected || Present(player) is not { } companion
            || !MercenaryCare.Retire(player, companion, keepPotions: true))
            return false;
        _dungeonVisits.Remove(player.Serial);
        Advance(player, expected, MerydwenStage.Abandoned);
        ScriptedDialogue.SendStoryState(player);
        return true;
    }

    private static void BeginSilasWait(PlayerMobile player, DateTime now)
    {
        var journey = Progress(player);
        if (journey.Stage != MerydwenStage.Tavern)
            return;
        _profiles.Journeys[player.Serial] = journey with
        {
            Stage = MerydwenStage.Waiting,
            SilasReturns = now.AddHours(1)
        };
        SendJournal(player);
        ScheduleSilas(player);
    }

    private static void HideSilas(PlayerMobile player, Mobile silas)
    {
        if (!SilasReady(player, DateTime.UtcNow) && Stage(player) == MerydwenStage.Waiting)
            player.NetState?.SendRemoveEntity(silas.Serial);
    }

    private static void ScheduleSilas(PlayerMobile player)
    {
        if (Stage(player) != MerydwenStage.Waiting || SilasReturns(player) <= DateTime.UtcNow)
            return;
        var due = SilasReturns(player);
        if (_silasTimers.TryGetValue(player.Serial, out var scheduled) && scheduled == due)
            return;
        _silasTimers[player.Serial] = due;
        Timer.DelayCall(due - DateTime.UtcNow, () =>
        {
            _silasTimers.Remove(player.Serial);
            if (DateTime.UtcNow < due)
            {
                ScheduleSilas(player);
                return;
            }
            if (player.Deleted || !SilasReady(player, DateTime.UtcNow))
                return;
            SendJournal(player);
            SendVisibleActor(player, _silas);
        });
    }

    private static void SendVisibleActor(PlayerMobile player, Mobile actor)
    {
        if (player.NetState is { Running: true } net && actor is { Deleted: false } && actor.Map == player.Map
            && Utility.InUpdateRange(player.Location, actor.Location) && player.CanSee(actor))
        {
            net.SendMobileIncoming(player, actor);
            actor.SendOPLPacketTo(net);
        }
    }

    internal static MerydwenJournalState Journal(PlayerMobile player)
    {
        var journey = Progress(player);
        long due = journey.Stage == MerydwenStage.Waiting
            ? new DateTimeOffset(journey.SilasReturns, TimeSpan.Zero).ToUnixTimeSeconds() : 0;
        return new(journey.Stage, journey.PassagePaid, due, journey.Scenes, journey.AbandonedFrom);
    }

    internal static void SendJournal(PlayerMobile player)
    {
        var status = Journal(player);
        const int length = 19;
        var writer = ScriptedDialogue.Packet(length, PortraitProtocol.MerydwenJournal, stackalloc byte[length]);
        writer.Write((byte)status.Stage);
        writer.Write(status.PassagePaid);
        writer.Write((ulong)status.SilasReturnsUnix);
        writer.Write(status.Scenes);
        writer.Write((byte)status.AbandonedFrom);
        player.NetState?.Send(writer.Span);
    }

    private sealed class QuestProfiles() : GenericPersistence("SanctuaryMerydwenQuest", 148)
    {
        internal readonly Dictionary<Serial, Journey> Journeys = [];
        private KeyValuePair<Serial, Journey>[] _snapshot = [];

        public override void Serialize()
        {
            _snapshot = [.. Journeys];
            base.Serialize();
        }

        public override void Serialize(IGenericWriter writer)
        {
            writer.Write(1);
            writer.Write(_snapshot.Length);
            foreach (var (serial, journey) in _snapshot)
            {
                writer.Write(serial.Value);
                writer.Write((byte)journey.Stage);
                writer.Write(journey.Levels);
                writer.Write(journey.AtCap);
                writer.Write(journey.SilasReturns);
                writer.Write(journey.PassagePaid);
                writer.Write(journey.Scenes);
                writer.Write((byte)journey.AbandonedFrom);
            }
        }

        public override void Deserialize(IGenericReader reader)
        {
            int version = reader.ReadInt();
            if (version is < 0 or > 1)
                throw new InvalidDataException("Unsupported Merydwen quest save.");
            int count = reader.ReadInt();
            if (count is < 0 or > 1_000_000)
                throw new InvalidDataException("Invalid Merydwen quest count.");
            for (int i = 0; i < count; i++)
            {
                var serial = (Serial)reader.ReadUInt();
                var stage = (MerydwenStage)reader.ReadByte();
                int levels = reader.ReadInt();
                var atCap = reader.ReadDateTime();
                var due = reader.ReadDateTime();
                bool paid = reader.ReadBool();
                byte scenes = version >= 1 ? reader.ReadByte() : stage switch
                {
                    MerydwenStage.Deferred => MerydwenJournalState.Postponed,
                    MerydwenStage.Confront or MerydwenStage.Complete => MerydwenJournalState.Accepted,
                    _ => (byte)0
                };
                var from = version >= 1 ? (MerydwenStage)reader.ReadByte() : MerydwenStage.None;
                var journey = new Journey(stage, levels, atCap, due, paid, scenes, from);
                if (!serial.IsMobile || !Enum.IsDefined(journey.Stage) || journey.Levels is < 0 or > TrustLevels
                    || journey.AbandonedFrom is not (MerydwenStage.None or MerydwenStage.Waiting or MerydwenStage.Decision
                        or MerydwenStage.Deferred or MerydwenStage.Confront)
                    || journey.Stage == MerydwenStage.Waiting && journey.SilasReturns == default
                    || !Journeys.TryAdd(serial, journey))
                    throw new InvalidDataException("Invalid Merydwen quest entry.");
            }
        }

        public override void PostDeserialize()
        {
            foreach (var serial in Journeys.Keys.ToArray())
                if (World.FindMobile(serial) is not PlayerMobile)
                    Journeys.Remove(serial);
        }
    }
}
