// SPDX-License-Identifier: GPL-3.0-or-later
using System.Collections.Generic;
using System.Linq;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

public static class ZentoCourt
{
    internal static readonly Point3D Roadside = new(371, 336, 29);
    internal static readonly Point3D Exchange = new(688, 1226, 25);
    internal static readonly Point3D Court = new(667, 1267, 47);
    internal static readonly Point3D House = new(917, 635, 15);

    public static void Configure() => EventSink.ServerStarted += Install;

    internal static void Install()
    {
        var residents = World.Mobiles.Values;
        Post(residents.OfType<Shigemori>().FirstOrDefault(s => s.Map == Map.Tokuno) ?? new Shigemori(), Exchange);
        Post(residents.OfType<DaimyoHarunobu>().FirstOrDefault(s => s.Map == Map.Tokuno) ?? new DaimyoHarunobu(), Court);
        Post(residents.OfType<Fujimoto>().FirstOrDefault(s => s.Map == Map.Tokuno && !s.Recruited && !s.Controlled)
            ?? new Fujimoto(), House);
        var fox = residents.OfType<RedMoon>().FirstOrDefault(s => s.Map == Map.Tokuno && !s.Recruited && !s.Controlled) ?? new RedMoon();
        Post(fox, Roadside);
        if (PersistentMinions.FindPosition(Map.Tokuno, Roadside, at => fox.InRange(at, 1) && fox.InLOS(at), out var body))
        {
            var remains = World.Items.Values.OfType<FallenIronReed>().FirstOrDefault(r => r.Map == Map.Tokuno) ?? new FallenIronReed();
            remains.MoveToWorld(body, Map.Tokuno);
            fox.Direction = fox.GetDirectionTo(body);
        }
    }

    private static void Post(ConversationNpc resident, Point3D home)
    {
        resident.Home = home;
        resident.HomeMap = Map.Tokuno;
        resident.RangeHome = 0;
        resident.CantWalk = true;
        if (resident.Location != home || resident.Map != Map.Tokuno)
            resident.MoveToWorld(home, Map.Tokuno);
    }
}

[SerializationGenerator(0)]
public partial class DaimyoHarunobu : ConversationNpc
{
    [Constructible]
    public DaimyoHarunobu() => Dress(this, "the daimyo of Zento");

    internal override bool CanTalkTo(PlayerMobile p) => !ZentoSuccession.Returned(p);

    internal static void Dress(ConversationNpc youth, string title)
    {
        youth.Name = "Harunobu";
        youth.Title = title;
        youth.Body = 0x190;
        youth.Hue = 0x83EF;
        youth.HairItemID = 0x204A;
        youth.HairHue = 0x455;
        youth.AddItem(new Hakama(0x455));
        youth.AddItem(new Kamishimo(0x53D));
        youth.AddItem(new SamuraiTabi(0x455));
    }

    internal override ushort Portrait => (ushort)NpcPortrait.Harunobu;
    internal override IReadOnlyList<ScriptedDialogue.Node> Script => _court;
    private static readonly ScriptedDialogue.Node[] _court =
    [
        new("They keep bringing my father's chair back. I've asked for a lower one twice. You may stand. What brings you to my court?",
            [new("Your father", 1), new("The islands", 2)]),
        new("Someone got close enough to kill him in his own house. I was in the next room, learning to sign my name on grain warrants. Now every warrant in Zento needs my seal. You may imagine how well I sleep.", [new("The islands", 2)]),
        new("I ordered the crossings watched. By noon the fishmongers were at my door with yesterday's catch going bad. The ferries sail again. This time I've sent men who know the boatmen by name.", [new("Your father", 1)])
    ];
}

[SerializationGenerator(0)]
public partial class ShigemoriLetter : AuthoredReadable
{
    [SerializableField(0, setter: "private")] private Serial _bearer;
    internal ShigemoriLetter(PlayerMobile player) : base(0x14ED, "letter", "tokuno.fujimoto.introduction",
        "A letter for Fujimoto", "Shigemori",
        "Fujimoto,\n\nYou once asked me to send word if I found someone I would trust on the road with you. I have. Put out a second cup for the bearer. Whatever you decide, write to me. It has been too long.\n\nShigemori", "")
    {
        Bearer = player.Serial;
        LootType = LootType.Blessed;
        QuestItem = true;
    }

    internal static ShigemoriLetter CarriedBy(PlayerMobile player)
    {
        if (player.Backpack != null)
            foreach (var letter in player.Backpack.FindItemsByType<ShigemoriLetter>())
                if (letter.Bearer == player.Serial) return letter;
        return null;
    }
}

[SerializationGenerator(0)]
public partial class FallenIronReed : Item
{
    public FallenIronReed() : base(0x3D67)
    {
        Name = "a fallen Iron Reed ronin";
        Movable = false;
    }
}
