// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class TownDialogueChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(TownDialogueChecks));

    public static void Configure() => ConsoleInputHandler.RegisterCommand("town-dialogue-check", "Check optional dialogue and story gates",
        _ => Core.LoopContext.Post(() =>
        {
            try { Check(); Log.Information("town-dialogue-check: passed"); }
            catch (Exception e) { Log.Error(e, "town-dialogue-check: failed"); }
        }));

    private static void Check()
    {
        var player = new PlayerMobile { Player = true, Body = 400 };
        if (player.Backpack == null) player.AddItem(new Backpack());
        ClassCreation.Profiles.Assign(player, DiabloClass.Paladin);
        var inn = World.Mobiles.Values.OfType<AyilaInn>().Single();
        var thomas = World.Mobiles.Values.OfType<CoveGuard>().First(n => n.Name == "Thomas");
        var queen = World.Mobiles.Values.OfType<DestardQueen>().First(n => n.Map == Map.Trammel);
        var scholar = World.Mobiles.Values.OfType<Scholar>().First(n => n.Map == Map.Trammel);
        var mayor = World.Mobiles.Values.OfType<MayorOfYew>().First(n => n.Map == Map.Trammel);
        var cleric = World.Mobiles.Values.OfType<EmpathAbbeyCleric>().First(n => n.Map == Map.Trammel);
        var skrik = World.Mobiles.Values.OfType<DespiseWitness>().First(n => n.Name == "Skrik" && n.Map == Map.Trammel);
        var stable = World.Mobiles.Values.OfType<MountMerchant>().Where(n => n.Map == Map.Trammel).ToArray();
        var vampire = new YewVampire();
        Wolfgang wolfgang = null;
        ScriptedDialogue.Node Page() => RegionalGamblingChecks.Page(player);
        void Open(Mobile npc)
        {
            player.MoveToWorld(npc.Location, npc.Map);
            ((IScriptedSpeaker)npc).BeginConversation(player);
        }
        void Choose(string text)
        {
            int index = Array.FindIndex(Page().Replies, r => r.Text == text);
            if (index < 0) throw new InvalidOperationException("Missing reply: " + text);
            RegionalGamblingChecks.Answer(player, (byte)index);
        }
        void Contains(string text)
        {
            if (!Page().Line.Contains(text)) throw new InvalidOperationException("Expected: " + text + " in " + Page().Line);
        }
        try
        {
            player.MoveToWorld(inn.Location, inn.Map);
            RegionalGamblingChecks.WithDialogueConnection(player, () =>
            {
                Open(inn); Choose("About the inn");
                if (Page().Replies.Any(r => r.Text.Contains("Wolfgang"))) throw new InvalidOperationException("Unknown guest");
                ClassCreation.Profiles.Discover(player.Serial, StoryDiscoveries.IoloRetired);
                wolfgang = Wolfgang.Join(player);
                if (wolfgang == null || !MercenaryCare.ParkAtInn(player, wolfgang)) throw new InvalidOperationException("Parking Wolfgang");
                Open(inn); Choose("About the inn"); Choose("How is Wolfgang settling in?"); Contains("muster bell");

                Open(scholar); Choose("How do you read a piece?"); Choose("What did the pin tell you?"); Choose("Who taught her?"); Contains("margin");
                Open(stable.Single(n => n.Name == "Rowena")); Choose("What do you look for in a horse?"); Choose("Did you find the trouble?"); Contains("barley");
                Open(stable.Single(n => n.Name == "Brennan")); Choose("List an animal"); Choose("How do you judge an animal?"); Contains("one eye");
                Open(skrik); Choose("What changed first?"); Choose("Did you try to reach her?"); Choose("How do you stay out of sight?"); Contains("room for two");
                Open(mayor); Choose("Why arrange visits?"); Choose("What happened to the pie?"); Contains("flour");
                Open(cleric);
                if (Page().Replies.Any(r => r.Text.Contains("Rainsong"))) throw new InvalidOperationException("Premature testimony");
                YewStory.Add(player, YewProgress.ClericReadLetter | YewProgress.Heartwood);
                Open(cleric); Choose("What was Rainsong like?"); Choose("What did you sing?"); Contains("walking song");
                if (YewStory.Find(player, YewKeepsakeKind.Recommendation) != null) throw new InvalidOperationException("Memory granted a second recommendation");

                Open(thomas); Choose("Vesper"); Contains("no word");
                ScriptedDialogue.RecordDiscovery(player, StoryDiscoveries.CoveFerry);
                Open(thomas); Contains("off the list"); Choose("Vesper"); Contains("docks"); Choose("Bounty"); Contains("fifty gold");

                Open(queen); Open(queen); Choose("Tell me about your brood."); Choose("Did he mind?"); Contains("tail");
                Open(queen); Choose("Exchange for Gold"); Contains("no horns");
                vampire.MoveToWorld(inn.Location, inn.Map);
                Open(vampire); Choose("I can feel what thou art. There is nothing holy in thee."); Contains("Vael lets his");
                RegionalGamblingChecks.Answer(player, PortraitProtocol.Leave);
                if (!vampire.IsInvulnerable) throw new InvalidOperationException("Leaving the accusation started combat");
            });
        }
        finally
        {
            vampire.Delete();
            wolfgang?.Delete();
            player.Delete();
        }
    }
}
