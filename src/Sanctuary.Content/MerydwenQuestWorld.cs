// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

internal enum MerydwenRole : byte { Broker, OutboundCaptain, ReturnCaptain, Silas, Ovummutt, Derane }

internal static partial class MerydwenQuest
{
    internal static readonly Point3D BucsLanding = new(2743, 2165, -2);
    private static readonly Point3D NujelmLanding = new(3789, 1279, 0);
    private static readonly Point3D DeraneChair = new(3772, 1127, 20);
    // The two arches are in the east wall at X=3777. Start on the room side.
    private static readonly Rectangle2D DeraneRoom = new(3768, 1126, 9, 9);
    private static readonly (Point3D At, Direction Facing)[] DeraneGuardPosts =
        [(new(3775, 1127, 20), Direction.Down), (new(3775, 1133, 20), Direction.Right)];
    private static MerydwenStoryNpc _silas, _derane;
    private static NujelmResident[] _deraneGuards = [];

    private static readonly (MerydwenRole Role, Point3D Location)[] _speakers =
    [
        (MerydwenRole.Broker, new(2778, 2132, 0)),
        (MerydwenRole.OutboundCaptain, new(2745, 2164, -2)),
        (MerydwenRole.ReturnCaptain, new(3791, 1278, 0)),
        (MerydwenRole.Silas, new(3772, 1222, 0)),
        (MerydwenRole.Ovummutt, new(3665, 1074, 0)),
        (MerydwenRole.Derane, DeraneChair)
    ];
    private static readonly (NujelmRole Role, Point3D Location)[] _residents =
    [
        (NujelmRole.Auctioneer, new(3665, 1085, 0)), (NujelmRole.Driver, new(3663, 1074, 0)),
        (NujelmRole.Driver, new(3663, 1086, 0)), (NujelmRole.Driver, new(3670, 1111, 0)),
        (NujelmRole.Driver, new(3730, 1212, 0)), (NujelmRole.Driver, new(3790, 1274, 0)),
        (NujelmRole.Captive, new(3664, 1084, 0)), (NujelmRole.Captive, new(3667, 1085, 0)),
        (NujelmRole.Captive, new(3668, 1082, 0)), (NujelmRole.Captive, new(3664, 1111, 0)),
        (NujelmRole.Captive, new(3670, 1112, 0)), (NujelmRole.Captive, new(3704, 1190, 0)),
        (NujelmRole.Captive, new(3729, 1214, 0)), (NujelmRole.Captive, new(3748, 1244, 0)),
        (NujelmRole.Captive, new(3788, 1275, 0)), (NujelmRole.Captive, new(3769, 1315, 0))
    ];

    private static void Install()
    {
        var map = Map.Trammel;
        RemoveLegacyDryDock(map);
        InstallDryDock(map);
        HashSet<(Map, Point3D)> occupied = [(map, BucsLanding), (map, NujelmLanding)];
        var speakers = World.Mobiles.Values.OfType<MerydwenStoryNpc>().ToLookup(npc => npc.Role);
        foreach (var (role, anchor) in _speakers)
        {
            var at = role == MerydwenRole.Derane ? anchor
                : TownMarkets.Floor(map, anchor, occupied, mobile: false, sameLevel: true);
            occupied.Add((map, at));
            var npc = speakers[role].FirstOrDefault(existing => !existing.Deleted);
            if (npc == null)
            {
                npc = new MerydwenStoryNpc(role);
                npc.MoveToWorld(at, map);
            }
            else if ((role is MerydwenRole.Broker or MerydwenRole.OutboundCaptain or MerydwenRole.Derane)
                && (npc.Map != map || npc.Location != at))
                npc.MoveToWorld(at, map);
            if (role == MerydwenRole.Silas)
                _silas = npc;
            else if (role == MerydwenRole.Derane)
            {
                _derane = npc;
                npc.Direction = Direction.South;
            }
        }

        var residents = World.Mobiles.Values.OfType<NujelmResident>().ToLookup(npc => npc.Home);
        foreach (var (role, anchor) in _residents)
        {
            var at = TownMarkets.Floor(map, anchor, occupied, mobile: false, sameLevel: true);
            occupied.Add((map, at));
            var npc = residents[at].FirstOrDefault(existing => !existing.Deleted && existing.Role == role);
            if (npc == null)
            {
                npc = new NujelmResident(role, at);
                npc.MoveToWorld(at, map);
            }
        }
        var savedGuards = residents.SelectMany(group => group).Where(npc => npc.Role == NujelmRole.Guard)
            .OrderBy(npc => npc.Serial.Value).ToArray();
        _deraneGuards = new NujelmResident[DeraneGuardPosts.Length];
        for (int i = 0; i < DeraneGuardPosts.Length; i++)
        {
            var (at, facing) = DeraneGuardPosts[i];
            var guard = i < savedGuards.Length ? savedGuards[i] : new NujelmResident(NujelmRole.Guard, at);
            guard.Home = at;
            guard.Direction = facing;
            if (guard.Map != map || guard.Location != at)
                guard.MoveToWorld(at, map);
            _deraneGuards[i] = guard;
        }
        foreach (var extra in savedGuards.Skip(DeraneGuardPosts.Length))
            extra.Delete();

        InstallSign(map, new(3663, 1085, 0), "Nujel’m slave market");
        InstallSign(map, new(3664, 1074, 0), "Slave pens");
    }

    private static void InstallDryDock(Map map)
    {
        foreach (var group in BucsShipyardLayout.Blocks)
        {
            var (bx, by) = group.Key;
            var block = map.Tiles.GetStaticBlock(bx, by).Select(column => column.ToArray()).ToArray();
            var land = map.Tiles.GetLandBlock(bx, by).ToArray();
            foreach (var (x, y, graphic, kind) in group)
            {
                var flags = kind == 'W' ? TileFlag.Background | TileFlag.Surface
                    : kind == 'B' ? TileFlag.Impassable : TileFlag.Background;
                int height = kind == 'W' ? 1 : kind == 'B' ? 16 : 0;
                TileData.ItemTable[graphic] = new ItemData("shipbroker's yard", flags, 255, 0, 0, 0, 0, height);
                int dx = x & 7, dy = y & 7;
                ref var vertex = ref land[(dy << 3) + dx];
                vertex.Z = BucsShipyardLayout.GroundZ(x, y, (sbyte)vertex.Z);
                block[dx][dy] = [..block[dx][dy].Where(t => t.ID != graphic
                    && !BucsShipyardLayout.CoversBrush(x, y, t.Z, t.ID)),
                    new StaticTile((ushort)graphic, (byte)dx, (byte)dy, 0, 0)];
            }
            map.Tiles.SetLandBlock(bx, by, land);
            map.Tiles.SetStaticBlock(bx, by, block);
        }

        // Characters saved inside the new basin or a prop resume on the broker's path.
        foreach (var player in World.Mobiles.Values.OfType<PlayerMobile>())
        {
            if (player.LogoutMap == map)
                player.LogoutLocation = PlaceOnYard(player.LogoutLocation);
            if (player.Map == map)
            {
                var at = PlaceOnYard(player.Location);
                if (at != player.Location)
                    player.MoveToWorld(at, map);
            }
        }

        static Point3D PlaceOnYard(Point3D at) => BucsShipyardLayout.KindAt(at.X, at.Y) switch
        {
            'B' when at.Z is >= -5 and < 16 => new Point3D(2774, 2135, 0),
            'W' when at.Z is >= -5 and <= 0 => new Point3D(at.X, at.Y, 1),
            _ => at
        };
    }

    private static void RemoveLegacyDryDock(Map map)
    {
        const int plank = 0x07CD, piling = 0x03A5;
        const int x = 2779;
        var retired = new List<Static>();
        CollectOldDock(new Point3D(2773, 2156, -5), 4);
        CollectOldDock(new Point3D(2774, 2154, -5), 8);
        CollectOldDock(new Point3D(2785, 2150, -5), 8);
        for (int y = 2136; y <= 2140; y++)
            for (int tx = 2778; tx <= 2782; tx++)
                foreach (var item in map.GetItemsAt<Static>(new Point3D(tx, y, 0)))
                    if (item.GetType() == typeof(Static) && !item.Movable && item.Z == 0
                        && ((item.Name == "a shipyard landing" && (item.ItemID is >= 59158 and < 59172 or >= 0x07CD and <= 0x07CF))
                            || (item.Name == "dry dock gangway" && item.ItemID == 0x21A4)))
                        retired.Add(item);
        for (int y = 2141; y <= 2148; y++)
            Collect(plank, new Point3D(x, y, y == 2141 ? 1 : -1));
        Collect(piling, new Point3D(x, 2144, -9));
        Collect(piling, new Point3D(x, 2147, -9));
        bool removedWalkway = retired.Any(item => item.ItemID == plank && item.Name == null);
        foreach (var item in retired)
            item.Delete();
        if (removedWalkway)
        {
            var shore = new Point3D(x, 2140, 0);
            foreach (var player in World.Mobiles.Values.OfType<PlayerMobile>())
            {
                if (player.LogoutMap == map && OnOldWalkway(player.LogoutLocation))
                    player.LogoutLocation = shore;
                if (player.Map == map && OnOldWalkway(player.Location))
                    player.MoveToWorld(shore, map);
            }
        }

        void CollectOldDock(Point3D at, int count)
        {
            foreach (var item in map.GetItemsAt<Static>(at))
                if (item.GetType() == typeof(Static) && !item.Movable && item.Z == at.Z && item.Name == "a dry dock"
                    && item.ItemID >= WorldDecorationGraphics.BucsDryDockFirst && item.ItemID < WorldDecorationGraphics.BucsDryDockFirst + count)
                    retired.Add(item);
        }

        void Collect(int graphic, Point3D at)
        {
            foreach (var item in map.GetItemsAt<Static>(at))
                if (item.GetType() == typeof(Static) && !item.Movable && item.ItemID == graphic && item.Z == at.Z && item.Name == null)
                    retired.Add(item);
        }

        static bool OnOldWalkway(Point3D at) => at.X == x && at.Y is >= 2141 and <= 2148 && at.Z == (at.Y == 2141 ? 2 : 0);
    }

    private static void InstallSign(Map map, Point3D at, string label)
    {
        foreach (var sign in map.GetItemsAt<Static>(at))
            if (sign.Z == at.Z && sign.Name == label)
                return;
        new Static(0x0BD2) { Name = label }.MoveToWorld(at, map);
    }

    internal static bool VisibleTo(PlayerMobile player, Mobile target) => target switch
    {
        MerydwenStoryNpc { Role: MerydwenRole.Silas } =>
            Stage(player) != MerydwenStage.Waiting || SilasReady(player, DateTime.UtcNow),
        MerydwenStoryNpc { Role: MerydwenRole.Derane } => (Progress(player).Scenes & MerydwenJournalState.Accepted) != 0,
        _ => true
    };

    internal static bool Talkable(PlayerMobile player, MerydwenRole role)
    {
        if (role is MerydwenRole.OutboundCaptain or MerydwenRole.ReturnCaptain && PassagePaid(player))
            return true;
        var stage = Stage(player);
        if (role == MerydwenRole.Derane)
            return InDeraneRoom(player)
                && (stage == MerydwenStage.Complete || stage == MerydwenStage.Confront && Present(player) != null);
        if (Present(player) == null)
            return false;
        return role switch
        {
            MerydwenRole.Broker => stage == MerydwenStage.Broker,
            MerydwenRole.OutboundCaptain => stage == MerydwenStage.Passage,
            MerydwenRole.Silas => stage is MerydwenStage.Tavern or MerydwenStage.Witness
                || SilasReady(player, DateTime.UtcNow),
            MerydwenRole.Ovummutt => stage is >= MerydwenStage.Witness and <= MerydwenStage.Confront,
            _ => false
        };
    }

    internal static void Open(PlayerMobile player, MerydwenStoryNpc npc)
    {
        switch (npc.Role)
        {
            case MerydwenRole.Broker: OpenBroker(player, npc); break;
            case MerydwenRole.OutboundCaptain or MerydwenRole.ReturnCaptain: OpenPassage(player, npc); break;
            case MerydwenRole.Silas when Stage(player) == MerydwenStage.Witness:
                Show(player, npc, "Ovummutt, in the pens in the slave quarter. That’s the man to ask.");
                break;
            case MerydwenRole.Silas: OpenSilas(player, npc); break;
            case MerydwenRole.Ovummutt when Stage(player) == MerydwenStage.Witness: OpenWitness(player, npc); break;
            case MerydwenRole.Ovummutt: Show(player, npc, "Derane bought the house at the north-eastern edge of town."); break;
            case MerydwenRole.Derane when Stage(player) == MerydwenStage.Complete:
                Show(player, npc, "Leave me alone, Avatar. Don’t come back.");
                break;
            case MerydwenRole.Derane: OpenDerane(player, npc); break;
        }
    }

    private static bool InDeraneRoom(PlayerMobile player) =>
        player.Map == Map.Trammel && player.Z is >= 20 and < 24 && DeraneRoom.Contains(player.Location);
}

[SerializationGenerator(0)]
public partial class MerydwenStoryNpc : ConversationNpc
{
    [SerializableField(0, getter: "internal", setter: "private")] private MerydwenRole _role;

    internal MerydwenStoryNpc(MerydwenRole role)
    {
        Role = role;
        Name = role switch
        {
            MerydwenRole.Broker => "the shipbroker",
            MerydwenRole.OutboundCaptain or MerydwenRole.ReturnCaptain => "Captain Mara Vale",
            MerydwenRole.Silas => "Silas Venn",
            MerydwenRole.Ovummutt => "Ovummutt",
            _ => "Edgar ‘Deceiver’ Derane"
        };
        Female = role is MerydwenRole.OutboundCaptain or MerydwenRole.ReturnCaptain;
        Body = role == MerydwenRole.Ovummutt ? 0x2F6 : Female ? 0x191 : 0x190;
        Hue = role == MerydwenRole.Ovummutt ? 0x45D : 0x83EF;
        CantWalk = true;
        Blessed = true;
        Direction = Direction.South;
        if (role == MerydwenRole.Ovummutt)
            return;
        HairItemID = Female ? 0x203B : 0x203C;
        HairHue = role == MerydwenRole.Silas ? 0x455 : 0x44E;
        AddItem(new FancyShirt(role == MerydwenRole.Silas ? 0x58D : 0x481));
        AddItem(new LongPants(0x455));
        AddItem(new Boots());
        if (role != MerydwenRole.Broker)
            AddItem(new Cloak(role == MerydwenRole.Derane ? 0x59B : 0x53D));
    }

    internal override ushort Portrait => (ushort)(Role switch
    {
        MerydwenRole.Broker => NpcPortrait.BucsBroker,
        MerydwenRole.OutboundCaptain or MerydwenRole.ReturnCaptain => NpcPortrait.NujelmPassageCaptain,
        MerydwenRole.Silas => NpcPortrait.SilasVenn,
        MerydwenRole.Ovummutt => NpcPortrait.Ovummutt,
        _ => NpcPortrait.EdgarDerane
    });

    internal override IReadOnlyList<ScriptedDialogue.Node> Script => [];
    internal override bool CanTalkTo(PlayerMobile player) => MerydwenQuest.Talkable(player, Role);
    internal override void BeginConversation(PlayerMobile player) => MerydwenQuest.Open(player, this);
}

internal enum NujelmRole : byte { Captive, Driver, Auctioneer, Guard }

[SerializationGenerator(0)]
public partial class NujelmResident : BaseCreature
{
    [SerializableField(0, getter: "internal", setter: "private")] private NujelmRole _role;

    internal NujelmResident(NujelmRole role, Point3D home) : base(AIType.AI_Animal, FightMode.None)
    {
        Role = role;
        Home = home;
        RangeHome = role == NujelmRole.Captive ? 3 : 0;
        CantWalk = RangeHome == 0;
        Blessed = true;
        NoKillAwards = true;
        Name = role switch
        {
            NujelmRole.Captive => "an enslaved laborer",
            NujelmRole.Driver => "a slave driver",
            NujelmRole.Auctioneer => "a slave market auctioneer",
            _ => "Derane’s thug"
        };
        Female = role == NujelmRole.Captive && (home.X & 1) == 0;
        bool gargoyle = role == NujelmRole.Captive && home.Y % 3 == 0;
        Body = gargoyle ? Female ? 0x2F7 : 0x2F6 : Female ? 0x191 : 0x190;
        Hue = gargoyle ? 0x45D : 0x83EA;
        if (gargoyle)
            return;
        HairItemID = Female ? 0x203B : 0x203C;
        HairHue = 0x455;
        AddItem(new Shirt(role == NujelmRole.Captive ? 0x44E : 0x46A));
        AddItem(new LongPants(0x455));
        if (role != NujelmRole.Captive)
            AddItem(new Boots());
        if (role is NujelmRole.Driver or NujelmRole.Guard)
            AddItem(new Cutlass());
    }
}
