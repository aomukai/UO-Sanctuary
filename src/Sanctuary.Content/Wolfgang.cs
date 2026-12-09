// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

[SerializationGenerator(2)]
public partial class Wolfgang : ConversationNpc, IClassCompanion
{
    [SerializableField(0)]
    private bool _recruited;
    [SerializableField(1)]
    private bool _starterArmorIssued;
    [SerializableField(2)] private int _levelsTogether;
    [SerializableField(3)] private DateTime _levelCapSinceUtc;
    [SerializableField(4)] private bool _atPeace;
    [SerializableField(5)] private Bag _guardKit;
    [SerializableField(6)] private MonkRobe _workSmock;
    internal long NextStoryCheck;
    internal StoryJournal.CompanionEntry LastPrompt;
    private TimerExecutionToken _changeBack;

    internal void ChangeForWindow()
    {
        PutUniformOn();
        GuardKit = new Bag { Name = "Wolfgang’s folded uniform", Movable = false };
        Backpack.DropItem(GuardKit);
        foreach (var item in Items.ToArray())
            if (item.Layer is >= Layer.OneHanded and <= Layer.InnerLegs
                && item.Layer is not (Layer.Backpack or Layer.Hair or Layer.FacialHair or Layer.Shoes))
                GuardKit.DropItem(item);
        WorkSmock = new MonkRobe(0x3E8) { Movable = false };
        AddItem(WorkSmock);
        Timer.StartTimer(TimeSpan.FromMinutes(2), PutUniformOn, out _changeBack);
    }

    internal void PutUniformOn()
    {
        _changeBack.Cancel();
        WorkSmock?.Delete();
        WorkSmock = null;
        if (GuardKit == null) return;
        foreach (var item in GuardKit.Items.ToArray())
        {
            if (FindItemOnLayer(item.Layer) == null) AddItem(item);
            else Backpack.DropItem(item);
        }
        GuardKit.Delete();
        GuardKit = null;
    }

    private TimerExecutionToken _swing;
    private DateTime _nextShout;
    private long _nextStun;
    private BarbarianConcentrate.Mode _concentrate;
    internal bool Concentrating => _concentrate is { } stance && Core.TickCount < stance.Until && Recruited
        && Alive && !IsDeadPet && !Frozen && !Paralyzed && Map == stance.Map && Location == stance.Origin
        && Weapon is BaseSword sword && sword.Serial == stance.Weapon && CompanionBuild.Worn(sword);
    private DateTime _rushUntil, _nextRush;

    private const DiabloClass CombatClass = DiabloClass.Barbarian;
    private const double CombatPace = 0.18, RushPace = 0.085;
    private const int RecruitLeatherHue = 0x0590, RecruitPantsHue = 0x0455;
    DiabloClass IClassCompanion.CombatClass => CombatClass;
    CompanionEquipmentStyle IClassCompanion.EquipmentStyle => CompanionEquipmentStyle.Sword;
    public override bool IsInvulnerable => !Recruited;
    public override bool CanRegenMana => false;
    public override int ManaMax => 0;
    public override bool WandersWhileGuarding => false;
    internal override ushort Portrait => AtPeace ? (ushort)NpcPortrait.WolfgangVeteran : PortraitProtocol.WolfgangPortrait;
    internal override IReadOnlyList<ScriptedDialogue.Node> Script => Recruited ? _company : _recruit;
    internal static readonly ScriptedDialogue.Voice Voice = new("Wolfgang", PortraitProtocol.WolfgangPortrait);

    private static readonly ScriptedDialogue.Node[] _recruit =
    [
        new("Good day, Avatar. The captain says I ought to look people in the eye when I speak. I am working on it.", [])
    ];

    private static readonly ScriptedDialogue.Reply[] _topics =
    [
        new("Training", 1),
        new("Justice", 2),
        new("Equipment", 0, (player, speaker) =>
        {
            if (speaker.CanPaperdollBeOpenedBy(player))
                speaker.DisplayPaperdollTo(player);
        })
    ];

    private static readonly ScriptedDialogue.Node[] _company =
    [
        new("I am ready when thou art, Avatar. At least, I think I am.", _topics),
        new("Captain Geoffrey put me on shield drill all winter. If something comes at us, let me take the first blow. That part I know.", _topics),
        new("If a man is about to hurt someone, I'll kick his knee out and answer for it after. The captain says I ought to learn to tell when someone is about to hurt a soul and when he is merely loud. I think I understand. In the yard, anyway.", _topics)
    ];

    private static readonly ScriptedDialogue.Reply[] _cityTopics =
        [.._topics, new("The City", 3)];

    private static readonly ScriptedDialogue.Node[] _companyCity =
    [
        _company[0] with { Replies = _cityTopics },
        _company[1] with { Replies = _cityTopics },
        _company[2] with { Replies = _cityTopics },
        new("Britain rings by its bells and answers by its gates. I know the castle yard where Captain Geoffrey drilled me all winter, the market steps where the watch buys its bread, and the streets I walk now as a guard are the ones I walked as a boy stealing bread. Same city either way. Different man on the pavement.", _cityTopics)
    ];

    private static readonly ScriptedDialogue.Node[] _trusted = TrustedDialogue();

    private static ScriptedDialogue.Node[] TrustedDialogue()
    {
        ScriptedDialogue.Reply[] topics = [.._topics, new("The Streets", 3)];
        return
        [
            _company[0] with { Replies = topics },
            _company[1] with { Replies = topics },
            _company[2] with { Replies = topics },
            new("I did not learn to fight in the yard. I learned in the alleys. I stole bread and fought whoever meant to take it back. One night I picked a fight I could not finish. Geoffrey pulled me out, still breathing. I wanted to be the sort of guard who would do that for someone like me. That is why I signed on.", topics)
        ];
    }

    internal override void BeginConversation(PlayerMobile player)
    {
        if (Recruited && WolfgangQuest.SpeakWithWolfgang(player, this)) return;
        if (Recruited && WolfgangQuest.Stage(player) == StoryJournal.CompanionEntry.ValveEscape)
        {
            ScriptedDialogue.Show(player, this, [new("I’ve got the plate safe in my pack.", [
                new("About the break-in…", 0, (p, s) => ScriptedDialogue.Show(p, s, WolfgangQuest.OnTheRoad)),
                new("Something else.", 0, (p, _) => OrdinaryConversation(p))])]);
            return;
        }
        OrdinaryConversation(player);
    }

    private void OrdinaryConversation(PlayerMobile player)
    {
        ScriptedDialogue.Show(player, this, AtPeace ? _veteran : !Recruited ? Script :
            ClassCreation.Profiles.WolfgangOpenedUp(player.Serial) ? _trusted : _companyCity);
    }

    private static readonly ScriptedDialogue.Node[] _veteran =
    [
        _trusted[0] with { Line = "Ready, Avatar. Give me the street side. I like to see who might need a hand." },
        _trusted[1],
        _trusted[2] with { Line = "Geoffrey could have locked me up. Instead he sat with me till I could stand. Next lad I find bleeding in an alley gets the same chance." },
        _trusted[3]
    ];

    [Constructible]
    public Wolfgang()
    {
        Name = "Wolfgang";
        Title = "the recruit";
        Body = 0x190;
        Hue = 0x83EF;
        HairItemID = 0x203B;
        HairHue = 0x045A;
        CantWalk = true;
        Direction = Direction.North;
        AddItem(new Broadsword());
        AddItem(new WoodenShield());
        AddItem(new LeatherChest { Hue = RecruitLeatherHue });
        AddItem(new FancyShirt(0x0591));
        AddItem(new LongPants(RecruitPantsHue));
        AddItem(new Boots(0x0590));
    }

    private void Deserialize(IGenericReader reader, int version)
    {
        _recruited = reader.ReadBool();
        if (version >= 1) _starterArmorIssued = reader.ReadBool();
    }

    internal static Wolfgang Join(PlayerMobile player)
    {
        if (WolfgangQuest.Left(player) || !BritainStory.Retired(player) || MercenaryCare.HasActiveCompanion(player)
            || MercenaryCare.HasContract<Wolfgang>(player))
            return null;

        var wolfgang = new Wolfgang { Recruited = true, CantWalk = false, AI = AIType.AI_Melee, ControlSlots = 0 };
        if (!wolfgang.SetControlMaster(player) || !MercenaryCare.Register(player, wolfgang, ClassStats.Level(player)))
        {
            wolfgang.Delete();
            return null;
        }

        wolfgang.MoveToWorld(PersistentMinions.FindPosition(player, out var nearby) ? nearby : player.Location, player.Map);
        wolfgang.ControlTarget = player;
        wolfgang.ControlOrder = OrderType.Guard;
        return wolfgang;
    }

    private bool OwnedBy(Mobile from) => from is PlayerMobile player && Recruited && MercenaryCare.IsCompanion(player, this);
    internal override bool CanTalkTo(PlayerMobile player) =>
        Recruited ? OwnedBy(player) : BritainStory.MobileVisible(player, this);
    private bool CanHandleGear(Mobile from) => GuardKit == null && OwnedBy(from) && from.Alive && Alive && !IsDeadPet
        && from.Map == Map && Math.Abs(from.Z - Z) < 16 && from.InRange(this, PortraitProtocol.NpcInteractionRange)
        && from.CanSee(this) && from.InLOS(this);

    internal void PrepareForDuty()
    {
        if (Backpack == null)
            AddItem(new Backpack { Movable = false });
        if (!StarterArmorIssued)
        {
            IssueStarterArmor(new StuddedChest());
            IssueStarterArmor(new StuddedArms());
            IssueStarterArmor(new StuddedGloves());
            IssueStarterArmor(new StuddedGorget());
            IssueStarterArmor(new StuddedLegs());
            IssueStarterArmor(new ChainCoif());
            StarterArmorIssued = true;
        }
        if (ActiveSpeed != 0.12)
            SetSpeed(0.12, PassiveSpeed, isPassive: !Warmode);
        ActiveMoveSpeed = CombatPace;
    }

    private void IssueStarterArmor(BaseArmor armor)
    {
        var existing = FindItemOnLayer(armor.Layer);
        if (existing != null)
        {
            bool recruitOutfit = existing is LeatherChest { Hue: RecruitLeatherHue, Quality: ArmorQuality.Regular }
                or LongPants { Hue: RecruitPantsHue };
            if (!recruitOutfit || existing.Name != null || existing.Origin != ItemOrigin.Drop
                || ClassGear.State(existing) != null || !Backpack.TryDropItem(this, existing, false))
            {
                armor.Delete();
                return;
            }
        }

        if (!EquipItem(armor))
        {
            armor.Delete();
            if (existing != null)
                AddItem(existing);
        }
    }

    public override bool CanPaperdollBeOpenedBy(Mobile from) => CanHandleGear(from);
    public override bool AllowEquipFrom(Mobile from) => CanHandleGear(from);
    public override bool IsSnoop(Mobile from) => !CanHandleGear(from) && base.IsSnoop(from);
    public override bool CheckItemUse(Mobile from, Item item) => CanHandleGear(from);
    public override bool CheckNonlocalLift(Mobile from, Item item) => item != Backpack && CanHandleGear(from);
    public override bool CheckNonlocalDrop(Mobile from, Item item, Item target) => CanHandleGear(from);
    public override bool CanBeRenamedBy(Mobile from) => false;
    public override bool OnDragDrop(Mobile from, Item dropped) =>
        CanHandleGear(from) && (dropped is BasePotion
            ? Backpack?.TryDropItem(from, dropped, true) == true : base.OnDragDrop(from, dropped));
    public override int GetResistance(ResistanceType type) => CompanionBuild.Resistance(this, type, base.GetResistance(type));

    public override bool EquipItem(Item item)
    {
        if (Recruited && item is BaseWeapon and not BaseSword and not Fists)
        {
            ControlMaster?.SendMessage("Wolfgang: I can't wield that.");
            return false;
        }
        return base.EquipItem(item);
    }

    public override void OnAfterResurrect()
    {
        base.OnAfterResurrect();
        EndBarkFight();
        if (ControlMaster is PlayerMobile owner && OwnedBy(owner))
        {
            ControlTarget = owner;
            ControlOrder = OrderType.Guard;
        }
    }

    private BaseShield ActiveShield => FindItemOnLayer(Layer.TwoHanded) is BaseShield shield
        && !ClassGear.Broken(shield) && ClassGear.State(shield) is not { Identified: false } ? shield : null;

    internal int DefenseBonus
    {
        get
        {
            if (MercenaryCare.CompanionLevel(this) is not { } level)
                return 0;

            int ironSkin = (int)CompanionBuild.Values(CombatAbility.IronSkin, level).Eval("passivecalc1");
            return ironSkin + (Concentrating ? _concentrate.Defense : 0)
                + (ActiveShield == null ? 0 : HolyShields.DefensePercent(CompanionBuild.Values(CombatAbility.HolyShield, level)));
        }
    }

    internal int BlockChance
    {
        get
        {
            if (ActiveShield is not { } shield || MercenaryCare.CompanionLevel(this) is not { } level)
                return 0;

            int shieldBlock = ClassGear.Base(shield)?.Block ?? 0;
            int holyShield = HolyShields.BlockBonus(CompanionBuild.Values(CombatAbility.HolyShield, level));
            // His starter shield and rank-one Holy Shield give 50% together.
            return Math.Clamp(31 + Math.Max(5, shieldBlock) + holyShield + CompanionBuild.Bonus(this, "block"), 50, 75);
        }
    }

    internal static SkillValues SwordMastery(BaseWeapon weapon, int level) =>
        weapon is BaseSword ? CompanionBuild.Values(CombatAbility.SwordMastery, level) : null;

    private bool CanFight(Mobile target, out PlayerMobile owner)
    {
        owner = ControlMaster as PlayerMobile;
        return Alive && !Deleted && !IsDeadPet && !Frozen && !Paralyzed && owner is { Alive: true }
            && MercenaryCare.IsCompanion(owner, this) && Combatant == target && MercenaryCare.WithinCompanionLeash(owner, this, target)
            && ClassCombatHooks.ActionAllowed?.Invoke(this) != false && CreatureHitRecovery.Remaining(this) == 0
            && target.Map == Map && ClassCombat.IsHostile(owner, target) && Math.Abs(Z - target.Z) < 16 && InLOS(target);
    }

    public override void OnCombatantChange()
    {
        base.OnCombatantChange();
        if (!Recruited)
            return;

        var now = TimedEffects.Now;
        if (Combatant is Mobile target && now >= _nextRush && !InRange(target, 1)
            && InRange(target, 7) && CanFight(target, out _))
        {
            _rushUntil = now.AddSeconds(1);
            _nextRush = now.AddSeconds(4);
            ActiveMoveSpeed = RushPace;
        }
        else if (Combatant == null)
        {
            ActiveMoveSpeed = CombatPace;
        }
    }

    public override void OnThink()
    {
        base.OnThink();
        if (!Recruited)
            return;
        ObserveCombatBarks();
        WolfgangQuest.Observe(this);

        var now = TimedEffects.Now;
        if (ActiveMoveSpeed == RushPace && (now >= _rushUntil || Combatant == null || InRange(Combatant, 1)))
            ActiveMoveSpeed = CombatPace;
        if (now < _nextShout || Combatant is not Mobile target || !CanFight(target, out var owner))
            return;

        int level = MercenaryCare.CompanionLevel(this) ?? 1;
        var shout = CompanionBuild.Values(CombatAbility.Shout, level);
        _nextShout = now.AddMilliseconds(shout.Eval("auralencalc") * ActionTiming.FrameMs);
        TryShoutBark(owner);
        BarbarianCryVisuals.Cast(this, CombatAbility.Shout, now);
        BarbarianShout.Apply(this, this, shout, now, keepStronger: true);
        foreach (var ally in Map.GetMobilesInRange<Mobile>(Location, 5))
            if (ally != this && InParty(owner, ally) && Math.Abs(Z - ally.Z) < 16 && InLOS(ally))
                BarbarianShout.Apply(this, ally, shout, now, keepStronger: true);
        foreach (var foe in Map.GetMobilesInRange<BaseCreature>(Location, 3))
            if (foe.Combatant is Mobile ally && ally != this && InParty(owner, ally)
                && foe is not EncounterCreature { Grade: EncounterGrade.Unique or EncounterGrade.SuperUnique }
                && BarkHostile(owner, foe) && InLOS(foe))
                foe.Combatant = this;
    }

    private static bool InParty(PlayerMobile owner, Mobile ally)
    {
        var player = ally is BaseCreature creature ? creature.GetMaster() : ally;
        return player == owner || owner.Party is { } party && player?.Party == party;
    }

    internal TimeSpan BeginMelee(Mobile target)
    {
        if (_swing.Running || !CanFight(target, out _) || Weapon is not BaseWeapon weapon
            || !InRange(target, 1) || ClassGear.Broken(weapon))
            return TimeSpan.FromMilliseconds(100);

        long now = Core.TickCount;
        var ability = CombatAbility.BasicAttack;
        if (weapon is BaseSword && CompanionBuild.Worn(weapon))
            ability = now >= _nextStun && target is BaseCreature foe && CombatStuns.Rules(foe, out bool boss, out int velocity) && !boss && velocity != 0
                ? CombatAbility.Stun : CombatAbility.Concentrate;

        var values = ability == CombatAbility.BasicAttack ? null : CompanionBuild.Values(ability, MercenaryCare.CompanionLevel(this) ?? 1);
        var timing = CompanionBuild.Timing(this, CombatClass, ability, weapon);
        _concentrate = ability == CombatAbility.Concentrate
            ? new(weapon.Serial, Location, Map, now + timing.DurationMs, (int)values.Eval("aurastatcalc1")) : null;
        if (ability == CombatAbility.Stun)
            _nextStun = now + 5000;
        Direction = GetDirectionTo(target);
        weapon.PlaySwingAnimation(this);
        if (values != null) BarbarianStrikeVisuals.Swing(this, ability);
        Timer.StartTimer(TimeSpan.FromMilliseconds(timing.EffectMs), () => Strike(target, weapon, values), out _swing);
        return TimeSpan.FromMilliseconds(timing.DurationMs);
    }

    private void Strike(Mobile target, BaseWeapon weapon, SkillValues values)
    {
        if (!CanFight(target, out _) || Weapon != weapon || !InRange(target, 1) || ClassGear.Broken(weapon))
            return;
        int level = MercenaryCare.CompanionLevel(this) ?? 1;
        if (values?.Ability == CombatAbility.Concentrate && !Concentrating) return;
        bool hit = CompanionBuild.WeaponHit(this, target, weapon, level, SwordMastery(weapon, level),
            accuracy: (int)(values?.Formula("toht") ?? 0), skillBonus: (int)(values?.Eval("calc1") ?? 0));
        if (hit && values?.Ability == CombatAbility.Stun && target is BaseCreature { Alive: true, Deleted: false } foe)
            CombatStuns.Apply(foe, values.DurationFrames);
    }
}
