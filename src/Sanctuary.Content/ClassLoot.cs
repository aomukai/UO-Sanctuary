using System;
using System.Buffers;
using System.Collections.Generic;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

public static class ClassLoot
{
    private sealed class Session
    {
        public bool Open;
        public Serial Anchor;
        public long NextPoll = Core.TickCount;
        public long NextTake = Core.TickCount;
    }
    private static readonly Dictionary<Serial, Session> _sessions = new();
    public static void Configure()
    {
        ClassLootHooks.SuppressDrops = creature => creature is not BaseVendor && !creature.Controlled && !creature.Summoned;
        ClassLootHooks.PreserveCorpse = (creature, container) => !creature.Controlled && !creature.Summoned
            && CreatureGold.Policy(creature.GetType()) is { Eligible: true } && container is Corpse corpse && HasContents(corpse);
        ClassLootHooks.CreatureDied = (creature, corpse) => { CorpseSkillRules.Capture(creature,corpse); RewardLife.Process(creature, corpse); };
        ClassLootHooks.Carved = (from, corpse) =>
        {
            if (from is PlayerMobile player && ClassCombat.Enabled(player) && corpse.OwnerWasBaseCreature)
            {
                corpse.SanctuaryHarvested = true;
                RemoveHarvestedIfEmpty(corpse);
            }
        };
        ClassLootHooks.ContentsChanged = corpse => Timer.DelayCall(() => RemoveHarvestedIfEmpty(corpse));
        EventSink.Disconnected += from => _sessions.Remove(from.Serial);
        EventSink.Logout += from => _sessions.Remove(from.Serial);
    }
    public static unsafe void Initialize() => IncomingExtendedCommandPackets.RegisterExtended(LootProtocol.SubCommand, true, &Receive);
    public static bool IsOpen(PlayerMobile from) => _sessions.TryGetValue(from.Serial, out var session) && session.Open;
    public static bool HasContents(Corpse corpse)
    {
        foreach (var item in corpse.Items)
        {
            if (!item.Deleted && item.Layer is not (Layer.Hair or Layer.FacialHair))
            {
                return true;
            }
        }
        return false;
    }
    public static bool CanOpen(PlayerMobile from, Corpse corpse, int range = LootProtocol.Range) =>
        ClassCombat.Enabled(from) && from.Alive && !from.Deleted && AlliedOverlap.Allowed(from) && corpse is { Deleted: false, OwnerWasBaseCreature: true }
        && corpse.Parent == null && corpse.Map == from.Map && from.InRange(corpse, range)
        && Math.Abs(from.Z - corpse.Z) < 16 && from.CanSee(corpse) && from.InLOS(corpse)
        && corpse.CanLoot(from, null) && !corpse.IsCriminalAction(from);
    public static bool CanTake(PlayerMobile from, Corpse corpse, Item item) =>
        CanOpen(from, corpse) && item is { Deleted: false, Movable: true } && item.Parent == corpse
        && item.Layer is not (Layer.Hair or Layer.FacialHair)
        && corpse.IsChildVisibleTo(from, item) && corpse.CanLoot(from, item) && from.CanSee(item)
        && item.VerifyMove(from) && item.IsAccessibleTo(from);
    public static bool Take(PlayerMobile from, Item item)
    {
        if (item?.Parent is not Corpse corpse || !CanTake(from, corpse, item)
            || !MoveLootToBackpack(from, corpse, item))
            return false;
        RemoveHarvestedIfEmpty(corpse);
        return true;
    }

    internal static bool MoveLootToBackpack(PlayerMobile from, Container source, Item item)
    {
        if (from.Backpack is not { } backpack || from.Frozen || from.Paralyzed || from.Holding != null)
        {
            return false;
        }
        var reject = LRReason.Inspecific;
        if (!source.CheckLift(from, item, ref reject) || !item.CheckLift(from, item, ref reject))
        {
            return false;
        }
        if (from.TotalWeight + item.TotalWeight + item.PileWeight > from.MaxWeight)
        {
            from.SendMessage("You cannot carry that much weight.");
            return false;
        }
        if (!from.OnDragLift(item) || !item.OnDragLift(from) || !from.Alive || item.Deleted || item.Parent != source)
        {
            return false;
        }
        if (!backpack.TryDropItem(from, item, true))
        {
            return false;
        }
        source.OnItemLifted(from, item);
        from.RevealingAction();
        from.PlaySound(0x57);
        return true;
    }
    public static void RemoveHarvestedIfEmpty(Corpse corpse)
    {
        if (!corpse.Deleted && (corpse.SanctuaryHarvested || corpse.SanctuaryConsumed) && !HasContents(corpse))
        {
            corpse.Delete();
        }
    }
    public static PlayerMobile Killer(BaseCreature creature) => creature.LastKiller as PlayerMobile
        ?? (creature.LastKiller is BaseCreature converted?PaladinConversion.DamageMaster(converted,creature) as PlayerMobile:null)
        ?? (creature.LastKiller as BaseCreature)?.GetMaster() as PlayerMobile
        ?? (creature.LastKiller as FireGolemDeathBody)?.DeathOwner
        ?? PreparedMonsterCredit.Owner(creature,creature.LastKiller);
    private static void Receive(NetState state, SpanReader reader)
    {
        if (state.Mobile is not PlayerMobile from || !ClassCombat.Enabled(from) || reader.Remaining != 6
            || reader.ReadByte() != LootProtocol.Version)
        {
            return;
        }
        var action = (LootRequest)reader.ReadByte();
        var serial = (Serial)reader.ReadUInt32();
        if (action == LootRequest.TakeChestGold)
        {
            if (World.FindItem(serial) is Gold { Parent: CryptGoldChest chest } gold)
                chest.TakeGold(from, gold);
            return;
        }
        if (action is < LootRequest.Poll or > LootRequest.Close)
        {
            return;
        }
        if (!_sessions.TryGetValue(from.Serial, out var session))
        {
            _sessions[from.Serial] = session = new Session();
        }
        switch (action)
        {
            case LootRequest.Open:
                var corpse = World.FindItem(serial) as Corpse;
                if (corpse != null && MountTaming.OfferRaise(from, corpse))
                {
                    ClassCombat.Stop(from);
                    break;
                }
                if (corpse is { OwnerWasBaseCreature: false })
                {
                    session.Open = false;
                    if (corpse.Owner == from)
                    {
                        ClassDeath.Recover(from, corpse);
                        SendState(from, session);
                        return;
                    }
                    corpse.OnDoubleClick(from);
                    return;
                }
                if (!CanOpen(from, corpse))
                {
                    from.SendMessage("You cannot loot that corpse from here.");
                    break;
                }
                ClassCombat.Stop(from);
                session.Open = true;
                session.Anchor = serial;
                break;
            case LootRequest.Take:
                if (session.Open && Core.TickCount - session.NextTake >= 0)
                {
                    session.NextTake = Core.TickCount + 100;
                    if (!Take(from, World.FindItem(serial)))
                    {
                        from.SendMessage("That item could not be taken. Check your carrying capacity and distance.");
                    }
                }
                break;
            case LootRequest.Close:
                session.Open = false;
                break;
            case LootRequest.Poll:
                if (Core.TickCount - session.NextPoll < 0)
                {
                    return;
                }
                session.NextPoll = Core.TickCount + LootProtocol.PollMs;
                break;
        }
        SendState(from, session);
    }
    private static void SendState(PlayerMobile from, Session session)
    {
        if (!from.Alive)
        {
            session.Open = false;
        }
        else
        {
            // The nearby grid is always on while a lootable corpse is within reach.
            long best = long.MaxValue;
            foreach (var corpse in from.Map.GetItemsInRange<Corpse>(from.Location, LootProtocol.Range))
            {
                if (!CanOpen(from, corpse))
                {
                    continue;
                }
                var dx = corpse.X - from.X;
                var dy = corpse.Y - from.Y;
                var squared = (long)dx * dx + (long)dy * dy;
                if (squared < best)
                {
                    best = squared;
                    session.Anchor = corpse.Serial;
                }
            }
            session.Open = best < long.MaxValue;
        }
        Span<uint> corpses = stackalloc uint[LootProtocol.MaxCorpses];
        Span<byte> empty = stackalloc byte[LootProtocol.MaxCorpses];
        Span<uint> items = stackalloc uint[LootProtocol.MaxItems];
        var count = 0;
        var itemCount = 0;
        foreach (var corpse in from.Map.GetItemsInRange<Corpse>(from.Location, LootProtocol.SightRange))
        {
            if (count == corpses.Length || !CanOpen(from, corpse, LootProtocol.SightRange))
            {
                continue;
            }
            corpses[count] = corpse.Serial.Value;
            empty[count++] = (byte)(HasContents(corpse) ? 0 : 1);
            if (!session.Open || !CanOpen(from, corpse))
            {
                continue;
            }
            corpse.ProcessOpeners(from);
            corpse.SendContentTo(from.NetState);
            foreach (var item in corpse.Items)
            {
                if (itemCount < items.Length && CanTake(from, corpse, item))
                {
                    items[itemCount++] = item.Serial.Value;
                    from.NetState.SendOPLInfo(item);
                }
            }
        }
        uint own = 0;
        if (from.Corpse is Corpse { Deleted: false, Parent: null } body && body.Owner == from
            && !body.OwnerWasBaseCreature && body.Map == from.Map)
        {
            own = body.Serial.Value;
        }
        var length = 18 + count * 5 + itemCount * 4;
        Span<byte> data = stackalloc byte[length];
        var writer = new SpanWriter(data);
        writer.Write((byte)0xBF);
        writer.Write((ushort)length);
        writer.Write(LootProtocol.SubCommand);
        writer.Write(LootProtocol.Version);
        writer.Write((byte)(session.Open ? 1 : 0));
        writer.Write(session.Anchor.Value);
        writer.Write((byte)count);
        writer.Write((ushort)itemCount);
        writer.Write(own);
        for (var i = 0; i < count; i++)
        {
            writer.Write(corpses[i]);
            writer.Write(empty[i]);
        }
        for (var i = 0; i < itemCount; i++)
        {
            writer.Write(items[i]);
        }
        from.NetState.Send(data);
    }
}
