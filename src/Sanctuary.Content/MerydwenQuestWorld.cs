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
    private static readonly Point3D BucsLanding = new(2736, 2166, 0);
    private static readonly Point3D NujelmLanding = new(3789, 1279, 0);
    private static MerydwenStoryNpc _silas;
    private static NujelmResident[] _deraneGuards = [];

    private static readonly (MerydwenRole Role, Point3D Location)[] _speakers =
    [
        (MerydwenRole.Broker, new(2734, 2165, 0)),
        (MerydwenRole.OutboundCaptain, new(2738, 2166, 0)),
        (MerydwenRole.ReturnCaptain, new(3791, 1278, 0)),
        (MerydwenRole.Silas, new(3772, 1222, 0)),
        (MerydwenRole.Ovummutt, new(3665, 1074, 0)),
        (MerydwenRole.Derane, new(3779, 1135, 20))
    ];
    private static readonly (NujelmRole Role, Point3D Location)[] _residents =
    [
        (NujelmRole.Guard, new(3778, 1135, 20)), (NujelmRole.Guard, new(3780, 1135, 20)),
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
        HashSet<(Map, Point3D)> occupied = [(map, BucsLanding), (map, NujelmLanding)];
        var speakers = World.Mobiles.Values.OfType<MerydwenStoryNpc>().ToLookup(npc => npc.Role);
        foreach (var (role, anchor) in _speakers)
        {
            var at = TownMarkets.Floor(map, anchor, occupied, mobile: false, sameLevel: true);
            occupied.Add((map, at));
            var npc = speakers[role].FirstOrDefault(existing => !existing.Deleted);
            if (npc == null)
            {
                npc = new MerydwenStoryNpc(role);
                npc.MoveToWorld(at, map);
            }
            if (role == MerydwenRole.Silas)
                _silas = npc;
        }

        var residents = World.Mobiles.Values.OfType<NujelmResident>().ToLookup(npc => npc.Home);
        var guards = new List<NujelmResident>();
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
            if (role == NujelmRole.Guard)
                guards.Add(npc);
        }
        _deraneGuards = guards.ToArray();

        InstallSign(map, new(3663, 1085, 0), "Nujel’m slave market");
        InstallSign(map, new(3664, 1074, 0), "Slave pens");
    }

    private static void InstallSign(Map map, Point3D at, string label)
    {
        foreach (var sign in map.GetItemsAt<Static>(at))
            if (sign.Z == at.Z && sign.Name == label)
                return;
        new Static(0x0BD2) { Name = label }.MoveToWorld(at, map);
    }

    internal static bool VisibleTo(PlayerMobile player, Mobile target) =>
        target is not MerydwenStoryNpc { Role: MerydwenRole.Silas }
        || Stage(player) != MerydwenStage.Waiting || SilasReady(player, DateTime.UtcNow);

    internal static bool Talkable(PlayerMobile player, MerydwenRole role)
    {
        if (role is MerydwenRole.OutboundCaptain or MerydwenRole.ReturnCaptain && PassagePaid(player))
            return true;
        if (Present(player) == null)
            return false;
        var stage = Stage(player);
        return role switch
        {
            MerydwenRole.Broker => stage == MerydwenStage.Broker,
            MerydwenRole.OutboundCaptain => stage == MerydwenStage.Passage,
            MerydwenRole.Silas => stage is MerydwenStage.Tavern or MerydwenStage.Witness
                || SilasReady(player, DateTime.UtcNow),
            MerydwenRole.Ovummutt => stage is >= MerydwenStage.Witness and <= MerydwenStage.Confront,
            MerydwenRole.Derane => stage == MerydwenStage.Confront,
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
            case MerydwenRole.Derane: OpenDerane(player, npc); break;
        }
    }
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
