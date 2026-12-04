// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Server;
using Server.Engines.Spawners;
using Server.Mobiles;
using Server.Regions;

namespace Sanctuary;

internal static class CompanionChatContext
{
    internal sealed record Context(CompanionChatCharacter Character, byte Tier, string Facts);
    private static ChatWorld _world;

    internal static void Configure() => _world = new ChatWorld();

    internal static void Send(PlayerMobile player, Mobile speaker, ushort portrait, uint token,
        Func<PlayerMobile, Mobile, bool> canReply)
    {
        if (speaker is not IScriptedSpeaker authored || (authored.Portrait != portrait
            && !(speaker is CampaignRefugee { Kind: RefugeeKind.Wolfgang }
                && MercenaryCare.ActiveStoryCompanion(player) is Wolfgang guard && guard.CurrentPortrait == portrait))
            || !player.Alive || player.Warmode || player.Combatant is { Alive: true } || speaker.Combatant is { Alive: true }
            || !(canReply ?? ScriptedDialogue.CanTalk)(player, speaker) || Build(player, speaker) is not { } context)
            return;

        byte[] locationBytes = Encoding.UTF8.GetBytes(DescribeLocation(player, speaker));
        byte[] facts = Encoding.UTF8.GetBytes(context.Facts);
        if (locationBytes.Length > CompanionChatProtocol.MaxLocationBytes || facts.Length > CompanionChatProtocol.MaxFactsBytes)
            return;
        byte[] worldId = Encoding.ASCII.GetBytes(_world.Id);
        Span<byte> packet = stackalloc byte[23 + worldId.Length + locationBytes.Length + facts.Length];
        var writer = AuthoredWriting.StartPacket(packet, CompanionChatProtocol.Context);
        writer.Write(token);
        writer.Write(speaker.Serial);
        writer.Write((byte)context.Character);
        writer.Write(context.Tier);
        AuthoredWriting.WriteFields(ref writer, [worldId, locationBytes, facts]);
        player.NetState?.Send(writer.Span);
    }

    internal static string DescribeLocation(PlayerMobile player, Mobile speaker)
    {
        var map = player.Map;
        if (map == null || map == Map.Internal)
            return "The current location is unknown.";

        var region = Region.Find(player.Location, map);
        var dungeon = region.GetRegion<DungeonRegion>();
        string name = region == map.DefaultRegion ? null : region.Name;
        string nearby = dungeon == null && string.IsNullOrWhiteSpace(name) ? DungeonNearSpawner(player.Location, map) : null;
        string location;
        if (dungeon?.Name is { Length: > 0 } dungeonName)
        {
            string room = string.IsNullOrWhiteSpace(name) || name == dungeonName ? "" : $", in {name}";
            location = $"You and the Avatar are inside the dungeon of {dungeonName}{room}, on the {map.Name} facet.";
        }
        else if (!string.IsNullOrWhiteSpace(name))
            location = $"You and the Avatar are at {name}, on the {map.Name} facet.";
        else if (nearby != null)
            location = $"You and the Avatar appear to be near the dungeon of {nearby}, on the {map.Name} facet. The exact area is unnamed.";
        else
            location = $"You and the Avatar are in an unnamed area on the {map.Name} facet.";

        var visible = new List<string>(2);
        foreach (var creature in player.GetMobilesInRange<EncounterCreature>(8))
        {
            if (creature.Hidden || creature.Name is not { Length: > 0 and <= 64 } enemy || visible.Contains(enemy)
                || Math.Abs(player.Z - creature.Z) >= 12 || !ClassCombat.IsHostile(player, creature) || !player.InLOS(creature)
                || !speaker.CanSee(creature) || !speaker.InLOS(creature))
                continue;
            visible.Add(enemy);
            if (visible.Count == 2)
                break;
        }
        if (visible.Count != 0)
            location += $" Nearby enemies you can see: {string.Join(", ", visible)}.";
        return location + (dungeon != null || nearby != null || visible.Count != 0 ? " Keep your voice down and stay alert."
            : " Be mindful of who can hear you.");
    }

    private static string DungeonNearSpawner(Point3D position, Map map)
    {
        string candidate = null;
        foreach (var spawner in map.GetItemsInRange<Spawner>(position, 8))
        {
            if (spawner.Deleted || spawner.Parent != null || spawner.Entries.Count == 0 || Math.Abs(position.Z - spawner.Z) >= 12
                || !map.LineOfSight(new Point3D(position.X, position.Y, position.Z + 12),
                    new Point3D(spawner.X, spawner.Y, spawner.Z + 12)))
                continue;
            var dungeon = Region.Find(spawner.Location, map).GetRegion<DungeonRegion>();
            if (dungeon?.Name is not { Length: > 0 } name)
                continue;
            if (candidate != null && !string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase))
                return null;
            candidate = name;
        }
        return candidate;
    }

    private sealed class ChatWorld() : GenericPersistence("SanctuaryChatWorld", 100)
    {
        internal string Id { get; private set; } = Guid.NewGuid().ToString("N");

        public override void Serialize(IGenericWriter writer) => writer.Write(Id);

        public override void Deserialize(IGenericReader reader)
        {
            string value = reader.ReadString();
            if (!Guid.TryParseExact(value, "N", out var id) || id == Guid.Empty)
                throw new InvalidDataException("Invalid Sanctuary conversation world identity.");
            Id = value;
        }
    }

    internal static Context Build(PlayerMobile player, Mobile speaker)
    {
        if (BuildCharacter(player, speaker) is not { } context)
            return null;
        string storyId = context.Character switch
        {
            CompanionChatCharacter.Iolo => StoryJournal.Return,
            CompanionChatCharacter.Wolfgang => StoryJournal.Wolfgang,
            CompanionChatCharacter.Nightwind => StoryJournal.Nightwind,
            CompanionChatCharacter.Fujimoto => StoryJournal.Fujimoto,
            CompanionChatCharacter.RedMoon => StoryJournal.RedMoon,
            CompanionChatCharacter.Zevior => StoryJournal.Zevior,
            CompanionChatCharacter.Merydwen => StoryJournal.Merydwen,
            CompanionChatCharacter.Grind => StoryJournal.Grind,
            CompanionChatCharacter.Celeste => StoryJournal.Celeste,
            _ => null
        };
        if (storyId == null)
            return context;

        var profiles = ClassCreation.Profiles;
        var topic = StoryJournal.Contents.First(topic => topic.Id == storyId);
        var chapter = StoryJournal.Read(topic, profiles.Discoveries(player.Serial), profiles.DiscoveryOrder(player.Serial),
            MerydwenQuest.Journal(player), GrindQuest.Stage(player), DateTimeOffset.UtcNow);
        if (chapter.Entries.Count == 0)
            return context;

        var facts = new StringBuilder(context.Facts);
        // Keep every unlocked entry ID even when only the latest entries fit in the prose budget.
        facts.Append("\nStory checkpoints: ").AppendJoin(' ', chapter.Entries.Select(e => e.Id));
        facts.Append("\nShared journal events, recorded by the Avatar. Use them as background and preserve who witnessed what:");
        int remaining = CompanionChatProtocol.MaxFactsBytes - Encoding.UTF8.GetByteCount(facts.ToString());
        var events = new Stack<string>();
        for (int i = chapter.Entries.Count - 1; i >= 0; i--)
        {
            var entry = chapter.Entries[i];
            string line = $"\n[{storyId}/{entry.Id}] {entry.Title}. {entry.Body}";
            remaining -= Encoding.UTF8.GetByteCount(line);
            if (remaining < 0)
                break;
            events.Push(line);
        }
        foreach (string entry in events)
            facts.Append(entry);
        return context with { Facts = facts.ToString() };
    }

    private static Context BuildCharacter(PlayerMobile player, Mobile speaker)
    {
        var profiles = ClassCreation.Profiles;
        var known = profiles.Discoveries(player.Serial);
        bool hired = MercenaryCare.States.TryGetValue(speaker.Serial, out var contractState)
            && contractState.Owner == player.Serial && !contractState.Retired;
        // The shore refugees are alternate appearances of the same people during the empty-towns chapter.
        if (speaker is CampaignRefugee refugee)
        {
            var role = refugee.Kind switch
            {
                RefugeeKind.Wolfgang => CompanionChatCharacter.Wolfgang,
                RefugeeKind.Merydwen => CompanionChatCharacter.Merydwen,
                RefugeeKind.Nightwind => CompanionChatCharacter.Nightwind,
                _ => CompanionChatCharacter.None
            };
            if (role == CompanionChatCharacter.None) return null;
            foreach (var (serial, contract) in MercenaryCare.States)
                if (contract.Owner == player.Serial && !contract.Retired && World.FindMobile(serial) is ConversationNpc ally
                    && (ally.Portrait == refugee.Portrait || ally is Wolfgang && role == CompanionChatCharacter.Wolfgang))
                {
                    var self = BuildCharacter(player, ally);
                    if (self != null) return self with { Facts = self.Facts + " You are sheltering in New Haven while the towns are empty. The shore is where you are speaking now." };
                }
            return new(role, 0, "You are sheltering in New Haven while the towns are empty. Speak from what you have seen here.");
        }
        switch (speaker)
        {
            case Wolfgang { AtPeace: true } when hired:
                return new(CompanionChatCharacter.Wolfgang, 3,
                    "You helped restore Julia’s public pump. Geoffrey once gave you a chance, and protecting the people in the courts is why you wear his shield. "
                    + (WolfgangQuest.Stage(player) == StoryJournal.CompanionEntry.BessApprentice
                        ? "Your old friend Bess returned the brass plate herself and agreed to consider Julia’s apprenticeship."
                        : "You and the Avatar returned the plate to Julia and kept your promise to Bess."));
            case Wolfgang:
                if (hired && WolfgangQuest.Stage(player) is StoryJournal.CompanionEntry.ValveEscape or StoryJournal.CompanionEntry.BessReturns)
                    return new(CompanionChatCharacter.Wolfgang, 2, "You recovered Julia’s plate. Bess once kept watch over you all night and gave you her coat when there was a price on your head. You enjoyed lifting the window sash until you heard a father calling to his little girl. You will keep your word whichever way the plate goes home.");
                return profiles.WolfgangOpenedUp(player.Serial) && hired
                    ? new(CompanionChatCharacter.Wolfgang, 2,
                        "The Avatar earned your trust. You grew up stealing bread and fighting in the alleys. "
                        + "Geoffrey saved your life, and you joined to become the sort of guard who would help someone like you.")
                    : new(CompanionChatCharacter.Wolfgang, hired ? (byte)1 : (byte)0, hired
                        ? "You travel with the Avatar. Geoffrey trained you to take the first blow on your shield. Keep your childhood private."
                        : "You are a recruit. You barely know the Avatar. Geoffrey advises you to meet people's eyes.");
            case Nightwind:
                bool ring = YewStory.Has(player, YewProgress.ReturnedRing);
                if (hired && NightwindStory.Stage(player) == StoryJournal.CompanionEntry.VaelAtRest)
                    return new(CompanionChatCharacter.Nightwind, 2, "You carry Father’s nicked wedding ring. In Heartwood he called you Lady Longlocks when you hung curls of apple peel over your ears. You would sooner remember him at home than describe his death.");
                if (hired && NightwindStory.Stage(player) == StoryJournal.CompanionEntry.LethielNote)
                    return new(CompanionChatCharacter.Nightwind, 2, "Rainsong used to send you down the path to see if Father was coming. You are angry at the thought that he chose to leave. You do not know if he did. You have no idea how often he read Mother’s letter or whether he ever unfolded it.");
                return new(CompanionChatCharacter.Nightwind, hired ? (byte)2 : ring ? (byte)1 : (byte)0,
                    ring ? "The Avatar brought back your father Vael’s wedding ring. You remember the nick in it under your thumb when you sat on his knee. Rainsong was your mother. Distinguish what people suspect from what they have actually told you."
                    : "You are a ranger from Heartwood. You know these woods, their animals and their trails. You have just met this traveller.");
            case Fujimoto:
                if (hired && Fujimoto.Knows(player, StoryJournal.CompanionEntry.FalseDaimyo))
                    return new(CompanionChatCharacter.Fujimoto, 2, "Your dying lord in Zento asked you to live. Seeking revenge was your own decision. The real Iron Reed daimyo broke three porcelain cups learning to drink after losing two fingertips. You regret watching the impostor’s sword instead of noticing his hand. The real lord’s fate is unknown.");
                return new(CompanionChatCharacter.Fujimoto, hired ? (byte)1 : (byte)0, hired
                    ? "You keep your dying lord’s promise by living. You carry a no-dachi and seek the person who ordered his death. Shigemori is an old friend."
                    : "You live quietly on Isamu-Jima. Offer a visitor water. Keep the reasons for your exile private until you recognise a trusted introduction.");
            case RedMoon:
                if (hired && RedMoon.Knows(player, StoryJournal.CompanionEntry.IncubusHeart))
                    return new(CompanionChatCharacter.RedMoon, 2, "You intend to show Vareth’s mark to your sister so she can teach the kits while you keep following the bells with the Avatar.");
                if (hired && RedMoon.Knows(player, StoryJournal.CompanionEntry.FoxConfided))
                    return new(CompanionChatCharacter.RedMoon, 2, "You are a kitsune. Shoes took practice. You can hear a mouse through the floorboards. Showing your ears is your choice. When the clans turned, the older kits froze at the warning bells just as you had taught them.");
                return new(CompanionChatCharacter.RedMoon, hired ? (byte)1 : (byte)0, hired
                    ? "You and the Avatar follow the trail of the bells. Answer questions about your own past only as far as the shared events establish."
                    : "A traveller caught you going through a dead ronin’s gear on Homare-Jima. You dislike being caught off guard.");
            case Zevior:
                bool treated = (known & StoryDiscoveries.ZeviorTreated) != 0;
                return new(CompanionChatCharacter.Zevior, treated ? (byte)2 : hired ? (byte)1 : (byte)0,
                    treated ? "Merryn set your wing in New Haven and kept the copper page. You used to make fair copies of explorers’ notes in Ter Mur. A tiny pointing hand beside a slip of the engraver’s tool made you want to know the people behind this book. You have yet to recover it."
                    : hired ? "Your injured wing needs Merryn. You know she returned to Britannia and still hope she practises healing. You do not know which town."
                    : "You hurt your wing exploring the wyrm den in Ice Dungeon. You have a copper leaf from an expedition’s book.");
            case Merydwen:
                var voyage = MerydwenQuest.Stage(player);
                return new(CompanionChatCharacter.Merydwen, !hired ? (byte)0 : voyage switch
                {
                    MerydwenStage.Complete => (byte)3,
                    >= MerydwenStage.Broker and < MerydwenStage.Complete => (byte)2,
                    _ => (byte)1
                }, !hired
                    ? "You are looking for paid work. You would rather keep your boots dry. You barely know the Avatar and keep your past private."
                    : voyage switch
                    {
                        MerydwenStage.Complete =>
                            "Edgar Derane is your father. He returned a bag that belonged to you, and you called him a stranger. The Avatar saw you settle the account. Keep the contents of the bag private until they appear in the shared journal. Speak warmly and keep your appetite for adventure.",
                        >= MerydwenStage.Broker and < MerydwenStage.Complete =>
                            "You told the Avatar that Edgar Derane sold your damaged ship and disappeared with the surviving crew's shares. You trust the Avatar to help find him. Keep the rest of your past private while you follow the trail.",
                        _ =>
                            "The Avatar hired you. Trade familiar banter about archery and life on the road. You still keep your reasons for leaving bigger crews private."
                    });
            case Celeste:
                if (hired && (known & StoryDiscoveries.CelestePast) != 0)
                    return new(CompanionChatCharacter.Celeste, 2,
                        "You told the Avatar that your father was captain of Trinsic's paladins. You wanted to earn your place without his influence. "
                        + "You followed rumours to Covetous and took on more than you could handle."
                        + ((known & StoryDiscoveries.CelesteTrinsicReport) != 0 ? " You agreed to report what you found in Trinsic." : ""));
                return new(CompanionChatCharacter.Celeste, hired ? (byte)1 : (byte)0, hired
                    ? "The Avatar helped you in Covetous and you now travel together. Be grateful but reserved about your family."
                    : "You are stranded in Covetous. Be alert, formal and discreet about personal matters.");
            case GrindHrodisson:
                return Grind(player);
            case Iolo or CollegeIolo:
                string history = "";
                if (profiles.HasInvestigatedHavenMine(player.Serial, out var witness))
                    history = witness == speaker.Serial
                        ? " You fought beside the Avatar against an unusually powerful ogre below the New Haven mine."
                        : " The Avatar reported fighting an unusually powerful ogre below the New Haven mine. You did not witness it.";
                if (profiles.ReceivedIoloRunebook(player.Serial))
                    history += " You gave the Avatar your runebook, marked with a rune to the college.";
                if ((known & StoryDiscoveries.IoloDungeonReports) != 0)
                    history += " You shared the reports about the trouble in the dungeons.";
                if (BritainStory.Retired(player))
                    return new(CompanionChatCharacter.Iolo, 2,
                        "The Avatar is an old friend. You retired from adventuring to teach young bards at the college in Britain." + history);
                return new(CompanionChatCharacter.Iolo, hired ? (byte)1 : (byte)0,
                    "You sent for the Avatar to investigate creatures driving people away from places where they worked in peace."
                    + (hired ? " You currently travel together." : "") + history);
            case LordBritish:
                return (known & StoryDiscoveries.RoyalInvestigation) != 0
                    ? new(CompanionChatCharacter.LordBritish, 1,
                        "You have asked the Avatar to investigate what is driving Britannia's people from their work. "
                        + "Your responsibilities bind you to Britain. You can listen to reports and weigh testimony.")
                    : new(CompanionChatCharacter.LordBritish, 0,
                        "You heard that Iolo is looking into the trouble in Britannia and welcome his account. Speak formally and avoid assuming the Avatar has reported anything.");
            default:
                return null;
        }
    }

    private static Context Grind(PlayerMobile player)
    {
        const CompanionChatCharacter character = CompanionChatCharacter.Grind;
        const string origin = "Fjellheim is an Ostmen trading outpost. Your people live along their continent's coasts, where they have harbours, trade and laws. "
            + "Large inland settlements never took hold. You started a brawl at the Keg and Anchor and struck one of the watch.";
        const string search = " You told the Avatar you serve Jarl Asbjorn. His son Bragi left after his parents chose a bride for him. "
            + "You lost the boy's trail in Trinsic and mean to find him. The Avatar has earned your warmth and trust.";
        const string witness = " Rhazek reported that he saw the demons kill Bragi. You heard his testimony. You did not witness Bragi's death.";
        return GrindQuest.Stage(player) switch
        {
            GrindStage.Abandoned => null,
            < GrindStage.Recruited => new(character, 0, origin + " You are in the Trinsic jail. Address the Avatar formally. The watch can overhear. Your private travels are your own affair."),
            GrindStage.Recruited => new(character, 1, origin + " You travel with the Avatar. Your private reasons for coming south are still undisclosed."),
            GrindStage.Searching => new(character, 2, origin + search),
            GrindStage.TotemFound when !GrindQuest.CanDiscussTotem(player) =>
                new(character, 2, origin + search + " Keep the totem safe and wait until it is safe to discuss it."),
            GrindStage.TotemFound or GrindStage.ReturnToDestard => new(character, 3, origin + search
                + " You recognize Bragi's carved totem. You fear the worst, but the totem is not proof of his death."),
            GrindStage.Witness or GrindStage.ThingAccess => new(character, 4, origin + search + witness
                + " You mean to bring the news and his totem to the Thing in Fjellheim."),
            GrindStage.Complete => new(character, 5, origin + search + witness
                + " You brought the news and his totem home to Herkja and Jarl Asbjorn. Speak as a close companion who has finished his search."),
            _ => null
        };
    }
}
