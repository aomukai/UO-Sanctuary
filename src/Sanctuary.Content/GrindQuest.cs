// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

internal enum GrindStage : byte
{
    None, JailAccess, Met, Charges, Writ, CellOpen, Recruited, Searching, TotemFound, ReturnToDestard,
    Witness, ThingAccess, Complete, Abandoned
}

internal static partial class GrindQuest
{
    private static QuestProfiles _profiles;

    public static void Configure()
    {
        _profiles = new QuestProfiles();
        EventSink.ServerStarted += InstallTrinsic;
    }

    public static void Initialize()
    {
        ClassLootHooks.CreatureDied += TryDropTotem;
        ClassMapHooks.LocationChanged += OnMove;
        EventSink.Connected += mobile =>
        {
            if (mobile is PlayerMobile player)
                Timer.DelayCall(TimeSpan.Zero, () => OnMove(player));
        };
    }

    internal static GrindStage Stage(PlayerMobile player) => _profiles.Progress.GetValueOrDefault(player.Serial);

    internal static bool Advance(PlayerMobile player, GrindStage expected, GrindStage next)
    {
        if (Stage(player) != expected)
            return false;
        _profiles.Progress[player.Serial] = next;
        return true;
    }

    internal static GrindHrodisson Active(PlayerMobile player) =>
        MercenaryCare.ActiveStoryCompanion(player) is GrindHrodisson { Deleted: false, Recruited: true } grind
        && MercenaryCare.IsCompanion(player, grind) ? grind : null;

    internal static GrindHrodisson Present(PlayerMobile player) => Active(player) is
        { Alive: true, IsDeadBondedPet: false, Map: var map } grind && map == player.Map
        && Math.Abs(grind.Z - player.Z) < 16 && player.InRange(grind, 12) ? grind : null;

    private static bool InDestard(Mobile actor) => actor.Map == Map.Trammel && actor.Region.IsPartOf("Destard");

    private static void TryDropTotem(BaseCreature creature, Container container) =>
        TryDropTotem(creature, container, Utility.Random);

    internal static bool TryDropTotem(BaseCreature creature, Container container, Func<int, int> roll)
    {
        if (container is not Corpse { Deleted: false } corpse || creature is
            { Controlled: true } or { Summoned: true } or { NoKillAwards: true } || !InDestard(creature)
            || ClassLoot.Killer(creature) is not { Alive: true } player || Stage(player) != GrindStage.Searching
            || Present(player) == null || roll(100) != 0)
            return false;

        // Another corpse can roll a replacement until a totem actually reaches the owner's pack.
        corpse.DropItem(new BragiTotem(player));
        return true;
    }

    internal static void CollectTotem(PlayerMobile player, BragiTotem totem)
    {
        if (!Advance(player, GrindStage.Searching, GrindStage.TotemFound))
            return;
        totem.LootType = LootType.Blessed;
        totem.QuestItem = true;
        if (Present(player) is { } grind && player.NetState is { Running: true } net)
            grind.PrivateOverheadMessage(MessageType.Regular, 0x59, false,
                "Let me see that totem when we are outside. It is too dangerous here.", net);
        Timer.DelayCall(TimeSpan.Zero, () => OnMove(player));
    }

    internal static bool CanDiscussTotem(PlayerMobile player) => Stage(player) == GrindStage.TotemFound
        && !InDestard(player) && Present(player) != null;

    internal static void AddConsortTopic(PlayerMobile player, DestardConsort consort, ScriptedDialogue.Node opening)
    {
        if (Stage(player) != GrindStage.ReturnToDestard || Present(player) == null || !InDestard(consort))
        {
            ScriptedDialogue.Show(player, consort, [opening]);
            return;
        }

        ScriptedDialogue.Show(player, consort,
        [
            opening with { Replies = [.. opening.Replies, new("Ask about Bragi Asbjornsson", 1)] },
            new("There was a mortal here who looked like your axe-man, only much taller. A cocky little brat. Had the queen allowed it, I would have eaten him alive on the spot.",
                [new("What happened to him?", 2)]),
            new("I saw the demons kill him. They likely devoured the body. I would not have thee search for traces.",
                [new("Speak to Grind", 0, (owner, speaker) =>
                {
                    if (Present(owner) is not { } grind || !InDestard(owner)
                        || !Advance(owner, GrindStage.ReturnToDestard, GrindStage.Witness))
                        return;
                    ScriptedDialogue.Show(owner, speaker,
                    [
                        new("Then I must bring the news home. Herkja will be heartbroken, but with his totem she can put her son's spirit to rest. Take me to Fjellheim.",
                            [], GrindHrodisson.Voice)
                    ]);
                })])
        ]);
    }

    internal static bool ThingAdmits(PlayerMobile player) => Stage(player) == GrindStage.Complete
        || Stage(player) == GrindStage.ThingAccess && Active(player) != null;

    internal static bool HasFjellheimPassage(PlayerMobile player) => Stage(player) is >= GrindStage.Witness and <= GrindStage.Complete;

    internal static bool OpenThingGuard(PlayerMobile player, DaggerThingResident guard)
    {
        if (Stage(player) != GrindStage.Witness || Present(player) == null)
            return false;

        ScriptedDialogue.Show(player, guard,
        [
            new("Grind! When your business is done, come down to the pier and have a drink with us.", [new("Continue", 1)]),
            new("Another time, comrade. I am here on the Jarl's business.", [new("Continue", 2)], GrindHrodisson.Voice),
            new("I see. Go in. They are by the hearth.",
                [new("Enter the Thing", 0, (owner, _) =>
                {
                    if (Present(owner) != null)
                        Advance(owner, GrindStage.Witness, GrindStage.ThingAccess);
                })])
        ], canReply: (owner, speaker) => Present(owner) != null && ScriptedDialogue.CanTalk(owner, speaker));
        return true;
    }

    internal static bool CanSpeakAtThing(PlayerMobile player) => Stage(player) == GrindStage.Complete
        || Stage(player) == GrindStage.ThingAccess && Present(player) != null;

    internal static void OpenThing(PlayerMobile player, DaggerThingResident resident)
    {
        if (Stage(player) == GrindStage.Complete)
        {
            ScriptedDialogue.Show(player, resident, [new("You will always have a place at our hearth.", [])]);
            return;
        }
        if (!CanSpeakAtThing(player))
            return;

        ScriptedDialogue.Show(player, resident,
        [
            new("Herkja. My Jarl. I found Bragi's trail in Destard. Rhazek saw the demons kill him. This was Bragi's.",
                [new("Continue", 1)], GrindHrodisson.Voice),
            new("He asked me to hear him. I told him what had already been decided.",
                [new("Continue", 2)], new("Seer Herkja", (ushort)NpcPortrait.Herkja)),
            new("It is the way of our people. I thought that would be enough. Thank you for finding out what happened to our son. You will always be welcome in Fjellheim.",
                [new("Speak to Grind", 3)], new("Jarl Asbjorn Isisson", (ushort)NpcPortrait.Asbjorn)),
            new("My own quest is done. My axe will always be at your service.",
                [new("Farewell", 0, (owner, _) =>
                {
                    if (Present(owner) == null || !Advance(owner, GrindStage.ThingAccess, GrindStage.Complete))
                        return;
                    if (owner.Backpack?.FindItemByType<BragiTotem>(predicate: totem => totem.BelongsTo(owner)) is { } totem)
                        totem.Delete();
                    owner.SendMessage("The ban on bringing Grind to Trinsic has been lifted.");
                })], GrindHrodisson.Voice)
        ], canReply: (owner, speaker) => CanSpeakAtThing(owner) && ScriptedDialogue.CanTalk(owner, speaker));
    }

    private static void OnMove(Mobile mobile)
    {
        if (mobile is not PlayerMobile { Alive: true, Map: var map } player || map == null || map == Map.Internal)
            return;
        if (EnforceTrinsic(player))
            return;
        if (!StatNetwork.SupportsCurrentProtocol(player) || Present(player) is not { } grind)
            return;
        grind.TryStartConversation(player);
    }

    private sealed class QuestProfiles() : GenericPersistence("SanctuaryGrindQuest", 147)
    {
        internal readonly Dictionary<Serial, GrindStage> Progress = new();
        private KeyValuePair<Serial, GrindStage>[] _snapshot = [];

        public override void Serialize()
        {
            _snapshot = [.. Progress];
            base.Serialize();
        }

        public override void Serialize(IGenericWriter writer)
        {
            writer.Write(0);
            writer.Write(_snapshot.Length);
            foreach (var (serial, stage) in _snapshot)
            {
                writer.Write(serial.Value);
                writer.Write((byte)stage);
            }
        }

        public override void Deserialize(IGenericReader reader)
        {
            if (reader.ReadInt() != 0)
                throw new System.IO.InvalidDataException("Unsupported Grind quest save.");
            int count = reader.ReadInt();
            if (count is < 0 or > 1_000_000)
                throw new System.IO.InvalidDataException("Invalid Grind quest count.");
            for (int i = 0; i < count; i++)
            {
                var serial = (Serial)reader.ReadUInt();
                var stage = (GrindStage)reader.ReadByte();
                if (!serial.IsMobile || stage == GrindStage.None || !Enum.IsDefined(stage) || !Progress.TryAdd(serial, stage))
                    throw new System.IO.InvalidDataException("Invalid Grind quest entry.");
            }
        }

        public override void PostDeserialize()
        {
            foreach (var serial in Progress.Keys.ToArray())
                if (World.FindMobile(serial) is not PlayerMobile)
                    Progress.Remove(serial);
        }
    }
}

[SerializationGenerator(0)]
public partial class BragiTotem : Item
{
    [SerializableField(0)] private Serial _questOwner;

    internal BragiTotem(PlayerMobile owner) : base(0x2F59)
    {
        _questOwner = owner.Serial;
        Name = "Bragi's carved totem";
        Weight = 1;
    }

    internal bool BelongsTo(PlayerMobile player) => player.Serial == _questOwner;

    public override bool CheckLift(Mobile from, Item item, ref LRReason reject) =>
        from is PlayerMobile player && BelongsTo(player)
        && (Parent is not Corpse || GrindQuest.Stage(player) == GrindStage.Searching)
        && base.CheckLift(from, item, ref reject);

    public override void OnAdded(IEntity parent)
    {
        base.OnAdded(parent);
        if (!World.Loading && RootParent is PlayerMobile { Backpack: { } pack } player && BelongsTo(player) && IsChildOf(pack))
            GrindQuest.CollectTotem(player, this);
    }
}
