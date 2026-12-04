// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

public static class DestardBounty
{
    internal const int GoldPerHorn = 100;
    internal sealed record Favor(long Horns, int FirstAt, int SecondAt)
    {
        internal bool First => Horns >= FirstAt;
        internal bool Second => Horns >= SecondAt;
    }

    private static BountyProfiles _profiles;
    public static void Configure() => _profiles = new BountyProfiles();
    internal static Favor For(PlayerMobile player) => _profiles.PlayerFavor.GetValueOrDefault(player.Serial);

    internal static Favor Record(PlayerMobile player, int count)
    {
        var before = For(player) ?? new(0, Utility.RandomMinMax(10, 19), Utility.RandomMinMax(20, 29));
        var after = before with { Horns = before.Horns > long.MaxValue - count ? long.MaxValue : before.Horns + count };
        _profiles.PlayerFavor[player.Serial] = after;
        return after;
    }

    private sealed class BountyProfiles() : GenericPersistence("SanctuaryDestardBounty", 146)
    {
        internal readonly Dictionary<Serial, Favor> PlayerFavor = new();
        private KeyValuePair<Serial, Favor>[] _snapshot = [];

        public override void Serialize()
        {
            _snapshot = [.. PlayerFavor];
            base.Serialize();
        }

        public override void Serialize(IGenericWriter writer)
        {
            writer.Write(1);
            writer.Write(_snapshot.Length);
            foreach (var (serial, favor) in _snapshot)
            {
                writer.Write(serial.Value);
                writer.Write(favor.Horns);
                writer.Write(favor.FirstAt);
                writer.Write(favor.SecondAt);
            }
        }

        public override void Deserialize(IGenericReader reader)
        {
            int version = reader.ReadInt();
            if (version is < 0 or > 1)
                throw new InvalidDataException("Unsupported Destard bounty save.");

            int count = reader.ReadInt();
            if (count is < 0 or > 1000000)
                throw new InvalidDataException("Invalid Destard bounty count.");

            for (int i = 0; i < count; i++)
            {
                var serial = (Serial)reader.ReadUInt();
                long horns = version == 0 ? reader.ReadInt() : reader.ReadLong();
                var favor = new Favor(horns, reader.ReadInt(), reader.ReadInt());
                if (!serial.IsMobile || horns < 1 || version == 0 && horns > 29 || favor.FirstAt is < 10 or > 19
                    || favor.SecondAt is < 20 or > 29 || !PlayerFavor.TryAdd(serial, favor))
                    throw new InvalidDataException("Invalid Destard bounty entry.");
            }
        }

        public override void PostDeserialize()
        {
            foreach (var serial in new List<Serial>(PlayerFavor.Keys))
                if (World.FindMobile(serial) is not PlayerMobile { Deleted: false })
                    PlayerFavor.Remove(serial);
        }
    }
}

[SerializationGenerator(0)]
public partial class DestardQueen : ConversationNpc
{
    private static readonly ScriptedDialogue.Reply[] _exchange =
    [
        new("Exchange for Gold", 0, (player, speaker) => ((DestardQueen)speaker).Pay(player)),
        RegionalGambling.ExchangeItems,
        new("Tell me about your brood.", 0, (p, s) => ScriptedDialogue.Show(p, s, _brood))
    ];
    private static readonly ScriptedDialogue.Node[] _victory =
    [
        new("Thou hast freed our home. My brood can return to its halls, and for that thou hast my thanks. Daemons still linger here. I will pay one hundred gold for each horn thou bringest me.", _exchange)
    ];

    private static readonly ScriptedDialogue.Node[] _brood =
    [
        new("Rhazek brought the last hatchling to me in his mouth. He set her down as gently as he could. She went straight back between his teeth. It was the only safe place she knew.", [new("Did he mind?", 1), new("And the ones who turned?", 2)]),
        new("He stood there with his jaws apart until she fell asleep. Should he tell thee how long he held that passage, listen. Should he tell thee what a terror he was that night, remember the little tail sticking out of his mouth.", [new("And the ones who turned?", 2)]),
        new("A drake came at me crying my name, begging me to get out of her way. A wyrm waited until my back was turned. I have had to give orders concerning them both. I remember the difference.", [])
    ];

    [Constructible]
    public DestardQueen()
    {
        Name = "Vaelith";
        Title = "the dragon queen";
        Female = true;
        Body = 12;
        BaseSoundID = 362;
        CantWalk = true;
    }

    internal override ushort Portrait => (ushort)NpcPortrait.DestardQueen;
    internal override IReadOnlyList<ScriptedDialogue.Node> Script =>
    [
        new("My brood hears a voice from below, and its servants crawl over our stones. Bring me their horns. I will give thee one hundred gold for each.", _exchange)
    ];

    internal override void BeginConversation(PlayerMobile player)
    {
        bool firstAudience = (ClassCreation.Profiles.Discoveries(player.Serial) & StoryDiscoveries.DestardQueenAudience) == 0;
        ClassCreation.Profiles.Discover(player.Serial, StoryDiscoveries.DestardQueenAudience);
        if (BritanniaCampaign.Has(player, CampaignProgress.Diablo))
        {
            ScriptedDialogue.Show(player, this, _victory);
            return;
        }

        if (!firstAudience)
        {
            base.BeginConversation(player);
            return;
        }

        foreach (var consort in Map.GetMobilesInRange<DestardConsort>(Location, 8))
        {
            if (!consort.Alive || consort.Deleted || Math.Abs(consort.Z - Z) >= 16
                || !ScriptedDialogue.CanTalk(player, consort))
                continue;

            ScriptedDialogue.Show(player, this,
            [
                new("A small meal, but we have endured worse.", [new("Continue", 1)], new(consort.Name, consort.Portrait)),
                new("Be silent. This one may yet prove useful.", [new("Continue", 2)]),
                Script[0]
            ]);
            return;
        }
        base.BeginConversation(player);
    }

    private void Pay(PlayerMobile player)
    {
        if (!ScriptedDialogue.CanTalk(player, this) || player.Backpack == null)
            return;
        if (RegionalGambling.Destard.Redeem(player) is not { } redemption)
        {
            ScriptedDialogue.Show(player, this, [new("Thou hast brought no horns. I pay for those of the lesser daemons, daemons, and archdaemons.", _exchange)]);
            return;
        }

        string horns = redemption.Total == 1 ? "horn" : "horns";
        string thanks = redemption.NewlyUnlocked
            ? "Thou hast done a great service for my brood. From now on, thou mayest exchange thy horns for gear from our stores."
            : BritanniaCampaign.Has(player, CampaignProgress.Diablo)
                ? "The voice is gone, yet its servants remain. I still honour our bargain."
                : "Thou hast my thanks.";
        ScriptedDialogue.Show(player, this,
            [new($"Here is thy {redemption.Gold:N0} gold. Thou hast brought me {redemption.Total:N0} {horns} in all. {thanks}", _exchange)]);
    }
}

[SerializationGenerator(0)]
public partial class DestardConsort : ConversationNpc
{
    internal const string DragonName = "Rhazek";
    private static readonly ScriptedDialogue.Node[] _victory =
    [
        new("I took thee for a morsel. I was wrong. There, I have said it. My people have their home again, and I owe thee for that.", [])
    ];

    [Constructible]
    public DestardConsort()
    {
        Name = DragonName;
        Title = "the queen’s consort";
        Body = 12;
        BaseSoundID = 362;
        Hue = 0x455;
        CantWalk = true;
    }

    internal override ushort Portrait => (ushort)NpcPortrait.DestardConsort;
    internal override IReadOnlyList<ScriptedDialogue.Node> Script =>
    [
        new("The wyverns and wyrms betrayed us at the first whisper of power. The drakes and dragons heard the same voice and were enslaved. I shall remember who chose to kneel.", [])
    ];

    internal override void BeginConversation(PlayerMobile player) => GrindQuest.AddConsortTopic(player, this,
        BritanniaCampaign.Has(player, CampaignProgress.Diablo) ? _victory[0] : Script[0]);
}
