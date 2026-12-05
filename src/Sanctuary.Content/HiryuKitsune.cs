// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

[SerializationGenerator(0)]
public sealed partial class HiryuKitsune : HiryuEncounter, IScriptedSpeaker
{
    private const byte Warning = 5, Glance = 6;
    private const ushort PortraitId = (ushort)NpcPortrait.BakeKitsune;
    private const string DisguiseName = "an unassuming traveler";
    [SerializableField(0)] private bool _revealed;

    private static readonly string[] _names =
    [
        "Rie", "Haruko", "Tsuru", "Ryoko", "Yuina", "Akari", "Chizuko", "Ao", "Hisako", "Amane",
        "Hinano", "Miho", "Fuku", "Sachie", "Chinatsu", "Miyoko", "Moe", "Fuku", "Shigeko", "Mayumi",
        "Narumi", "Ayako", "Nagi", "Sara", "Hibiki", "Fuyuko", "Michi", "Chie", "Takara", "Kokoro",
    ];
    private static readonly string[] _questions = ["Werewolves", "Ronin", "Undead", "Yomotsu"];

    [Constructible]
    public HiryuKitsune(string id) : this(id, Random.Shared) { }

    internal HiryuKitsune(string id, Random random) : base(id == Kitsune ? FindSpecies(id)
        : throw new ArgumentException("Unknown kitsune role.", nameof(id)), random)
    {
        Name = DisguiseName;
        Female = true;
        Body = 0x191;
        Hue = 0x83EF;
        HairItemID = 0x203C;
        HairHue = 0x455;
        FightMode = FightMode.None;
        AddItem(new FemaleKimono { Hue = 0x53D, Movable = false });
        AddItem(new SamuraiTabi { Hue = 0x455, Movable = false });
    }

    public override bool IsInvulnerable => Dungeon.Id == Kitsune && !Revealed;
    ushort IScriptedSpeaker.Portrait => PortraitId;
    bool IScriptedSpeaker.CanTalkTo(PlayerMobile player) => !Revealed;

    [AfterDeserialization]
    private void RestoreDisguiseName()
    {
        if (!Revealed && Name != DisguiseName)
            Name = DisguiseName;
    }

    private static ScriptedDialogue.Node[] CreateDialogue(string name)
    {
        var voice = new ScriptedDialogue.Voice(name, PortraitId);
        var dialogue = new ScriptedDialogue.Node[Glance + 1];
        var topics = Topics(warned: false);
        dialogue[0] = new("You’re a long way from the road. What are you looking for on Homare-Jima?", topics, voice);
        dialogue[1] = new("The wolves near the old graves walk upright. If you hear one call in a man’s voice, keep walking.", topics, voice);
        dialogue[2] = new("The ronin still keep watch where the road narrows. Some will let you pass if you leave their dead alone.", topics, voice);
        dialogue[3] = new("The dead come up through the grass when the ground is wet. Keep to the stones after dark.", topics, voice);
        dialogue[4] = new("If you hear picks underground, leave the tunnel as you found it. The Yomotsu know which stones have moved.", topics, voice);
        dialogue[Warning] = new("Back off. I’ve told you enough.", Topics(warned: true), voice);
        dialogue[Glance] = new($"{name} and Red Moon exchange a brief glance. {name} turns back to you.",
            [new("Ask about Homare-Jima", 0)], ScriptedDialogue.Voice.Narration(PortraitId));
        return dialogue;

        ScriptedDialogue.Reply[] Topics(bool warned) => _questions
            .Select((question, index) => new ScriptedDialogue.Reply(question, 0,
                (player, speaker) => ((HiryuKitsune)speaker).Answer(player, dialogue, (byte)(index + 1), warned)))
            .Append(ScriptedDialogue.Later).ToArray();
    }

    public override void OnDoubleClick(Mobile from)
    {
        if (!Revealed && from is PlayerMobile player)
            ScriptedDialogue.Open(player, this);
        else
            base.OnDoubleClick(from);
    }

    void IScriptedSpeaker.BeginConversation(PlayerMobile player)
    {
        var redMoon = Escort(player);
        if (redMoon != null)
        {
            Direction = GetDirectionTo(redMoon);
            redMoon.Direction = redMoon.GetDirectionTo(this);
        }
        var dialogue = CreateDialogue(_names[Utility.Random(_names.Length)]);
        ScriptedDialogue.Show(player, this, dialogue, redMoon != null ? Glance : (byte)0);
    }

    internal static RedMoon Escort(PlayerMobile player) =>
        MercenaryCare.ActiveStoryCompanion(player) is RedMoon redMoon && redMoon.TravellingWith(player) ? redMoon : null;

    private static bool ProtectedByRedMoon(Mobile target) =>
        (target is BaseCreature creature ? creature.GetMaster() : target) is PlayerMobile player && Escort(player) != null;

    internal override bool IsEnemyIgnoringLeash(Mobile mobile) =>
        Revealed && base.IsEnemyIgnoringLeash(mobile) && !ProtectedByRedMoon(mobile);

    public override bool CanBeHarmful(Mobile target, bool message, bool ignoreOurBlessedness) =>
        Revealed && base.CanBeHarmful(target, message, ignoreOurBlessedness) && !ProtectedByRedMoon(target);

    private void Answer(PlayerMobile player, ScriptedDialogue.Node[] dialogue, byte topic, bool warned)
    {
        if (Escort(player) != null)
            ScriptedDialogue.Show(player, this, dialogue, topic);
        else if (warned)
            RevealTo(player);
        else
            ScriptedDialogue.Show(player, this, dialogue, Utility.RandomBool() ? Warning : topic);
    }

    private void RevealTo(PlayerMobile player)
    {
        Revealed = true;
        FightMode = FightMode.Closest;
        FindItemOnLayer(Layer.OuterTorso)?.Delete();
        FindItemOnLayer(Layer.Shoes)?.Delete();
        HairItemID = 0;
        Female = false; // Use the fox body rather than the human female animation flag.
        ChangeForm(Dungeon, Basis.Level);
        Direction = GetDirectionTo(player);
        PlaySound(GetAngerSound());
        Combatant = player;
    }
}
