// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

public static class GrandmasterTaming
{
    private static readonly HashSet<Serial> _visitors = new();
    private static readonly Dictionary<Serial, TamingMessenger> _speakers = new();

    public static void Initialize()
    {
        ClassMapHooks.LocationChanged += EnterTown;
        EventSink.Disconnected += Leave;
        foreach (var actor in new List<Mobile>(World.Mobiles.Values))
            if (actor is TamingMessenger messenger)
                messenger.Delete();
    }

    private static void Leave(Mobile mobile)
    {
        _visitors.Remove(mobile.Serial);
        if (_speakers.Remove(mobile.Serial, out var speaker))
        {
            if (mobile is PlayerMobile player)
                ScriptedDialogue.CloseForSpeaker(player, speaker.Serial);
            speaker.Delete();
        }
    }

    internal static bool Eligible(PlayerMobile player) => player.Alive && player.Skills.AnimalTaming.Base >= 100
        && YewStory.Has(player, YewProgress.Taming) && !YewStory.Has(player, YewProgress.BeastFeeding);

    internal static void EnterTown(Mobile mobile)
    {
        if (mobile is not PlayerMobile player)
            return;
        if (player.Map != Map.Trammel || !player.Region.IsPartOf("Yew"))
        {
            Leave(player);
            return;
        }
        if (_visitors.Contains(player.Serial) || !StatNetwork.SupportsCurrentProtocol(player))
            return;
        if (!Eligible(player))
        {
            _visitors.Add(player.Serial);
            return;
        }
        if (!PersistentMinions.FindPosition(player, out var position)
            || !player.InRange(position, PortraitProtocol.NpcInteractionRange) || !player.InLOS(position))
            return;
        _visitors.Add(player.Serial);
        var speaker = new TamingMessenger(player);
        _speakers[player.Serial] = speaker;
        speaker.MoveToWorld(position, player.Map);
        speaker.BeginConversation(player);
        Timer.DelayCall(TimeSpan.FromMinutes(2), () =>
        {
            if (_speakers.GetValueOrDefault(player.Serial) == speaker)
            {
                _speakers.Remove(player.Serial);
                ScriptedDialogue.CloseForSpeaker(player, speaker.Serial);
            }
            speaker.Delete();
        });
    }

    internal static void Offer(PlayerMobile player, Mobile speaker) => ScriptedDialogue.Show(player, speaker,
    [
        new("Hold a moment. I saw thee pass the horses. Thou gavest the shy mare room, and she turned to hear thy voice. I remember when thou wouldst have walked straight up to her nose. Wouldst thou learn a trick for approaching a fiercer beast?",
        [new("Teach me", 0, (owner, actor) =>
        {
            if (Eligible(owner) && ScriptedDialogue.CanTalk(owner, actor) && YewStory.Add(owner, YewProgress.BeastFeeding))
                ScriptedDialogue.Show(owner, actor, [new("Carry raw meat in thy pack. When a beast catches thy scent, offer it a piece. Keep feeding it while thou workest, one piece every thirty seconds. When thy pack is empty and the beast grows nervous, thou hast half a minute to fetch more or draw back.", [])]);
        }), new("Another time", 1)]),
        new("Then I shall see thee on the road another day.", [])
    ]);
}

[SerializationGenerator(0)]
public partial class TamingMessenger : ConversationNpc
{
    [SerializableField(0)] private Serial _recipient;
    internal TamingMessenger(PlayerMobile owner)
    {
        Recipient = owner.Serial;
        MountMerchant.Dress(this, true);
    }
    internal override ushort Portrait => (ushort)NpcPortrait.YewMountTrader;
    internal override IReadOnlyList<ScriptedDialogue.Node> Script => [];
    internal override bool CanTalkTo(PlayerMobile player) => player.Serial == Recipient && GrandmasterTaming.Eligible(player);
    internal override void BeginConversation(PlayerMobile owner) => GrandmasterTaming.Offer(owner, this);
}
