// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

public partial class Fujimoto
{
    internal override IReadOnlyList<ScriptedDialogue.Node> Script => Recruited ? _company : _guest;

    private static readonly ScriptedDialogue.Node[] _guest = [new("Sit with me a while. The road can wait.", [])];
    private static readonly ScriptedDialogue.Node[] _introduction =
    [
        new("Another traveller. Sit, if you like. I've water on the fire.", [new("Give Shigemori's letter", 1)]),
        new("That crooked seal! He chipped it opening a bottle at my wedding. He never did buy another. If Shigemori sent you, I'll tell you why I came here.", [new("What happened?", 2)]),
        new("My daimyo was assassinated. I knelt beside him and he took my wrist. 'Promise me you will live,' he said. He held on until I gave him my word. I laid down my office and came to this island.", [new("And now?", 3)]),
        new("My lord forbade me to take my own life. He said nothing about hunting the man who took his. Let me travel with you. Somewhere beyond this house, someone knows who ordered his death.",
            [new("Travel with me", 0, (player, speaker) => ((Fujimoto)speaker).Recruit(player)), new("I need time", 4)]),
        new("Then keep the letter. My door will be open.", [])
    ];
    private static readonly ScriptedDialogue.Reply[] _companyTopics =
        [new("Your oath", 1), new("Equipment", 0, (p, s) => { if (s.CanPaperdollBeOpenedBy(p)) s.DisplayPaperdollTo(p); }), new("Zento", 2)];
    private static readonly ScriptedDialogue.Node[] _company =
    [
        new("I used to wait at this hour for the sound of his sandals in the corridor. It does me good to be on the road.", _companyTopics),
        new("I promised him I would live. I intend to keep my word. I also intend to learn who paid for his death.", _companyTopics),
        new("Isamu-Jima is a small island and the bay keeps its own weather. Across the water Zento rings its bells on the hour, and I once knew every one of them by what it was calling me to do. Now the sound carries over the water and belongs to neither of us. It is quieter here, and I am not sure I trust quieter.", _companyTopics)
    ];

    private bool Eligible(PlayerMobile player) => !Recruited && ClassCreation.Profiles.TryGet(player.Serial, out _)
        && RegionalGambling.Tokuno.TurnIns(player) >= Shigemori.TrustCount && !MercenaryCare.HasContract<Fujimoto>(player)
        && ShigemoriLetter.CarriedBy(player) != null;

    internal bool VisibleTo(Mobile viewer) => Recruited || viewer is not PlayerMobile player || !MercenaryCare.HasContract<Fujimoto>(player);
    internal override bool CanTalkTo(PlayerMobile player) => Recruited ? MercenaryCare.IsCompanion(player, this) : VisibleTo(player);
    internal override void BeginConversation(PlayerMobile player)
    {
        if (Recruited && TryDiscussCitadel(player)) return;
        if (Recruited && Knows(player, StoryJournal.CompanionEntry.FalseDaimyo))
        {
            ScriptedDialogue.Show(player, this, [
                _company[0] with { Replies = [.. _company[0].Replies, new("The lord at the Citadel", 0, (p, s) => ScriptedDialogue.Show(p, s, Aftermath, 1))] },
                _company[1], _company[2]]);
            return;
        }
        ScriptedDialogue.Show(player, this, Eligible(player) ? _introduction : Script);
    }

    private void Recruit(PlayerMobile player)
    {
        if (!ScriptedDialogue.CanTalk(player, this) || !Eligible(player)) return;
        var letter = ShigemoriLetter.CarriedBy(player);
        var ally = new Fujimoto();
        if (!JoinOwner(player, ally))
        {
            player.SendMessage("Fujimoto cannot join you just now. Keep Shigemori's letter.");
            return;
        }
        letter.Delete();
        ScriptedDialogue.Show(player, ally, [new("Let me take my sword from its stand. There. For the first time in years I have somewhere to go.", [])]);
    }

    internal static bool SamuraiWeapon(Item item) => item is BaseSword && ClassGear.Base(item)?.TwoHanded == true;
    public override bool EquipItem(Item item)
    {
        if (!Recruited || item is not (BaseWeapon or BaseShield)) return base.EquipItem(item);
        if (!SamuraiWeapon(item)) return false;
        var original = item.Layer;
        item.Layer = Layer.TwoHanded;
        if (base.EquipItem(item)) return true;
        item.Layer = original;
        return false;
    }
    public override int GetResistance(ResistanceType type) => CompanionBuild.Resistance(this, type, base.GetResistance(type));

    protected override string[] BattleLines { get; } = ["Take the outside. I have his sword.", "Wait for his shoulder to drop. There."];
    protected override string[] HealingLines { get; } = ["My fingers are going numb. A potion, if you have one.", "A little help with this wound, Avatar. Hold this tight while I open the bottle."];
    protected override string[] ResurrectionLines { get; } = ["For a moment I thought I heard my lord. Thank you for bringing me back.", "A promise is a troublesome thing to outlive. Help me up."];

    private int _oldSwordVersion = -1;
    private void Deserialize(IGenericReader reader, int version) => _oldSwordVersion = version < 2 ? version : -1;

    [AfterDeserialization]
    private void RestoreSword()
    {
        if (_oldSwordVersion < 0) return;
        Timer.DelayCall(() =>
        {
            if (Deleted) return;
            var main = FindItemOnLayer(Layer.OneHanded);
            var off = FindItemOnLayer(Layer.TwoHanded);
            if (main == null && SamuraiWeapon(off)) return;
            if (_oldSwordVersion > 0 && main == null && off is not (BaseShield or BaseWeapon)) return;
            if (Backpack == null) AddItem(new Backpack { Movable = false });
            if (main != null) Backpack.DropItem(main);
            if (off is BaseShield || off is BaseWeapon && !SamuraiWeapon(off)) Backpack.DropItem(off);
            if (SamuraiWeapon(off)) return;
            if (off != null && off.Parent == this) return;
            var sword = Backpack.FindItemByType<BaseSword>(true, s => SamuraiWeapon(s)) ?? new NoDachi();
            sword.Layer = Layer.TwoHanded;
            AddItem(sword);
        });
    }
}
