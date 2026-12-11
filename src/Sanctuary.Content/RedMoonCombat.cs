// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Runtime.CompilerServices;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary;

public partial class RedMoon
{
    internal const int FoxBody = 246;
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(RedMoon));
    private static readonly ConditionalWeakTable<Mobile, Exposure> Exposures = new();
    private sealed class Exposure { public long Until; }
    internal static bool Exposed(Mobile target) => target != null && Exposures.TryGetValue(target, out var e) && Core.TickCount < e.Until;
    internal static bool NinjaWeapon(BaseWeapon weapon) => WeaponHands.Claw(weapon) || weapon is Kama or Sai or Tessen or Tekagi
        && CompanionBuild.Worn(weapon);
    internal static SkillValues Mastery(BaseWeapon weapon, int level) => NinjaWeapon(weapon) ? CompanionBuild.Values(CombatAbility.ClawMastery, level) : null;
    internal int BlockChance => NinjaWeapon(FindItemOnLayer(Layer.OneHanded) as BaseWeapon)
        && NinjaWeapon(FindItemOnLayer(Layer.TwoHanded) as BaseWeapon) && MercenaryCare.CompanionLevel(this) is { } level
        ? (int)CompanionBuild.Values(CombatAbility.WeaponBlock, level).Eval("passivecalc1") : 0;

    internal bool Block(Func<double> roll)
    {
        int chance = BlockChance;
        if (chance == 0 || IsDeadPet || Frozen || Paralyzed || LastMoveTime != 0 && Core.TickCount - LastMoveTime < CurrentMoveSpeed * 1000
            || roll() * 100 >= chance) return false;
        SourceBlocking.Present(this, false);
        return true;
    }

    private TimerExecutionToken _smoke, _swing;
    private Mobile _openedOn;
    private long _nextSmoke, _nextImage, _leaveFormAt;
    private bool _vanished, _recovering, _supporting, _offhand;
    private long _nextThrow;
    private bool Wounded => Hits * 2L < HitsMax;
    private long _hiddenUntil, _nextEscape;
    internal int SmokeRemaining => _vanished ? (int)Math.Clamp(_hiddenUntil - Core.TickCount, 0, 4000) : 0;
    private bool Engaged(PlayerMobile owner, Mobile target) => owner is { Alive: true } && Alive && !Deleted && !IsDeadPet && !Mounted
        && target is { Alive: true, Deleted: false } && Combatant == target && MercenaryCare.IsCompanion(owner, this)
        && MercenaryCare.WithinCompanionLeash(owner, this, target) && ClassCombat.IsHostile(owner, target);
    private bool CanStrike(Mobile target) => target.CanBeDamaged() && CanBeHarmful(target, false) && InLOS(target);
    private bool MayFight(PlayerMobile owner, Mobile target) => Engaged(owner, target) && CanStrike(target);
    private bool MayAct => !Frozen && !Paralyzed && CreatureHitRecovery.Remaining(this) == 0 && ClassCombatHooks.ActionAllowed?.Invoke(this) != false;

    public override void OnThink()
    {
        base.OnThink();
        InviteToTalk();
        ThinkCombat();
    }

    private void ThinkCombat()
    {
        var owner = ControlMaster as PlayerMobile;
        if (_recovering && Alive && !IsDeadPet && owner is { Alive: true, Mounted: false } && owner.Map == Map && owner.InRange(this, 12))
            return;
        var foe = Combatant;
        if (!Engaged(owner, foe))
        {
            if (!Recruited) return;
            if (_vanished) RevealFromSmoke();
            _openedOn = null;
            if (owner == null || !Alive || IsDeadPet || Mounted || Map != owner.Map || Core.TickCount >= _leaveFormAt)
                LeaveCombatForm();
            return;
        }
        _leaveFormAt = Core.TickCount + 3000;
        if (BodyMod == FoxBody) WitnessShift(owner);
        if (!MayAct || !CanStrike(foe)) return;
        if (Wounded && Core.TickCount >= _nextEscape)
        {
            if (!MercenaryCare.TryDrink(this, TimedEffects.Now)) EscapeForPotion();
            return;
        }
        if (!Wounded && _supporting)
        {
            _supporting = false;
            RangeFight = 1;
            _openedOn = null;
        }
        if (_supporting && Wounded)
        {
            ThrowShuriken(owner, foe);
            MaintainImage();
            return;
        }
        if (!InRange(foe, MercenaryCare.CompanionCombatRange)) return;
        if (_smoke.Running || _vanished) return;
        if (_openedOn != foe && Core.TickCount >= _nextSmoke)
        {
            _openedOn = foe;
            _nextSmoke = Core.TickCount + 2200;
            var map = Map;
            Vanish(550);
            Timer.StartTimer(TimeSpan.FromMilliseconds(550), () => Ambush(owner, foe, map), out _smoke);
            return;
        }
        MaintainImage();
    }

    private void OnLandedHit(PlayerMobile owner)
    {
        if (BodyMod == FoxBody || Utility.RandomDouble() >= 0.01) return;
        BodyMod = FoxBody;
        HueMod = 0;
        _leaveFormAt = Core.TickCount + 3000;
        FixedEffect(0x3728, 10, 8);
        NpcUoCombat.ClearFoxImage(this);
        _nextImage = 0;
        WitnessShift(owner);
    }

    private void WitnessShift(PlayerMobile owner)
    {
        if (!RevealedToOwner && !Hidden && owner.NetState is { Running: true } && owner.InRange(this, 12) && owner.CanSee(this) && owner.InLOS(this))
        {
            RevealedToOwner = true;
            CompanionJournal.Record(owner, StoryJournal.CompanionEntry.FoxRevealed);
            if (!Knows(owner, StoryJournal.CompanionEntry.FoxConfided))
                SayToOwner(owner, "Oh, for— Close your mouth, Avatar. You've seen a fox before. Watch his hands!");
        }
    }

    private void Vanish(int milliseconds)
    {
        _smoke.Cancel();
        _swing.Cancel();
        AIObject?.ClearMoveIntent();
        FixedParticles(0x3709, 1, 30, 9904, 1108, 6, EffectLayer.RightFoot);
        PlaySound(0x22F);
        _vanished = true;
        _hiddenUntil = Core.TickCount + milliseconds;
        NpcUoTransientEffects.Hide(this);
        Hidden = true;
    }

    internal void EscapeForPotion()
    {
        if (_recovering || Core.TickCount < _nextEscape || !Wounded
            || ControlMaster is not PlayerMobile owner || !MayFight(owner, Combatant) || !MayAct) return;
        var foe = Combatant;
        _nextEscape = Core.TickCount + 10000;
        _recovering = _supporting = true;
        RangeFight = 2 * MercenaryCare.CompanionCombatRange;
        Vanish(2000);
        _openedOn = null;
        Timer.StartTimer(TimeSpan.FromSeconds(2), () =>
        {
            if (owner.Alive && owner.Map == Map && !owner.Mounted && MercenaryCare.IsCompanion(owner, this)
                && !owner.InRange(this, 1) && PersistentMinions.FindPosition(Map, owner.Location, at =>
                    owner.InRange(at, 1) && owner.InLOS(at), out var besideOwner))
                Location = besideOwner;
            RevealFromSmoke();
            ProcessDelta();
            if (Combatant == null && MercenaryCare.IsCompanion(owner, this) && ControlOrder is OrderType.Guard or OrderType.Attack
                && MercenaryCare.WithinCompanionLeash(owner, this, foe) && ClassCombat.IsHostile(owner, foe) && InLOS(foe))
                Combatant = foe;
        }, out _smoke);
    }

    private void ThrowShuriken(PlayerMobile owner, Mobile foe)
    {
        if (_vanished || !InRange(foe, 10) || Core.TickCount < _nextThrow) return;
        var bow = EquipmentBalance.Base("lbw");
        var timing = CombatTiming.Calculate(DiabloClass.Assassin, CombatAbility.BasicAttack, new(AttackFamily.Bow, bow.Speed),
            CompanionBuild.AttackSpeedBonus(this), chill: GearEffects.AttackSlowTotal(this), skillAttackRate: CombatTiming.SkillAttackRate(this));
        _nextThrow = Core.TickCount + timing.DurationMs;
        Direction = GetDirectionTo(foe);
        Animate(Body.IsHuman ? 9 : 4, 5, 1, true, false, 0);
        PlaySound(0x23A);
        MovingEffect(foe, 0x27AC, 1, 0, false, false);
        DoHarmful(foe, indirect: true);
        if (ClassStats.CheckHit(this, foe, CompanionBuild.Bonus(this, "att%"), projectile: true) != true) return;
        int bonus = ClassStats.WeaponStatPercent(Str + CompanionBuild.Bonus(this, "str"), Dex + CompanionBuild.Bonus(this, "dex"),
            bow.StrengthBonus, bow.DexterityBonus) + CombatAuras.DamagePercent(this) + CompanionBuild.Bonus(this, "dmg%");
        double physical = Utility.RandomMinMax(bow.TwoHandMin, bow.TwoHandMax) * (100 + Math.Max(-90, bonus)) / 100.0;
        CompanionBuild.BowHit(this, foe, new(physical, 0, 0, 0, 0));
        OnLandedHit(owner);
    }

    private void Ambush(PlayerMobile owner, Mobile foe, Map originMap)
    {
        bool jump = _vanished && Hidden && Map == originMap && MayAct && MayFight(owner, foe) && InRange(foe, MercenaryCare.CompanionCombatRange);
        RevealFromSmoke();
        if (!jump) return;
        if (PersistentMinions.FindPosition(Map, foe.Location, at => foe.InRange(at, 1) && foe.InLOS(at) && InLOS(at)
            && owner.InRange(at, MercenaryCare.CompanionCombatRange), out var landing))
        {
            Location = landing;
            ProcessDelta();
        }
        if (!InRange(foe, 1)) return;
        Direction = GetDirectionTo(foe);
        FixedEffect(0x3728, 10, 8);
        PlaySound(0x512);
        int level = MercenaryCare.CompanionLevel(this) ?? 1;
        if (Weapon is BaseWeapon claw && Mastery(claw, level) is { } mastery)
        {
            SwingClaw(claw);
            if (CompanionBuild.WeaponHit(this, foe, claw, level, mastery))
            {
                if (foe.Alive && !foe.Deleted) Exposures.GetOrCreateValue(foe).Until = Core.TickCount + 3000;
                OnLandedHit(owner);
            }
        }
        MaintainImage();
    }

    private void SwingClaw(BaseWeapon claw)
    {
        if (Body.IsHuman) claw.PlaySwingAnimation(this);
        else Animate(4, 5, 1, true, false, 0);
    }

    private void MaintainImage()
    {
        if (Core.TickCount < _nextImage) return;
        // The mirror is a melee decoy: never spend a fresh cast beyond swing range, but keep an existing image following her.
        var foe = Combatant;
        if (!NpcUoCombat.HasFoxImage(this) && (foe == null || !InRange(foe, 1))) return;
        if (NpcUoCombat.MaintainFoxImage(this, MercenaryCare.CompanionLevel(this) ?? 1))
            _nextImage = Core.TickCount + 1500;
    }

    internal TimeSpan BeginMelee(Mobile foe)
    {
        if (Wounded)
        {
            ThinkCombat();
            return TimeSpan.FromMilliseconds(250);
        }
        if (ControlMaster is not PlayerMobile owner || _vanished || _swing.Running || !MayFight(owner, foe) || !MayAct
            || !InRange(foe, 1) || Weapon is not BaseWeapon claw || ClassGear.Broken(claw))
            return TimeSpan.FromMilliseconds(100);
        if (_openedOn != foe && Core.TickCount >= _nextSmoke)
        {
            ThinkCombat();
            return TimeSpan.FromMilliseconds(650);
        }
        int level = MercenaryCare.CompanionLevel(this) ?? 1;
        if (_offhand && FindItemOnLayer(Layer.TwoHanded) is BaseWeapon second && NinjaWeapon(second))
            claw = second;
        _offhand = !_offhand;
        var timing = CompanionBuild.Timing(this, DiabloClass.Assassin, CombatAbility.BasicAttack, claw);
        Direction = GetDirectionTo(foe);
        SwingClaw(claw);
        Timer.StartTimer(TimeSpan.FromMilliseconds(timing.EffectMs), () =>
        {
            if (!Wounded && !_vanished && claw.Parent == this && !ClassGear.Broken(claw) && MayFight(owner, foe) && MayAct && InRange(foe, 1)
                && CompanionBuild.WeaponHit(this, foe, claw, level, Mastery(claw, level)))
                OnLandedHit(owner);
        }, out _swing);
        return TimeSpan.FromMilliseconds(timing.DurationMs);
    }

    private void RevealFromSmoke()
    {
        _smoke.Cancel();
        if (!_vanished) return;
        _vanished = _recovering = false;
        NpcUoTransientEffects.Reveal(this);
        RevealingAction();
    }

    private void LeaveCombatForm()
    {
        RevealFromSmoke();
        _swing.Cancel();
        _openedOn = null;
        _supporting = false;
        RangeFight = 1;
        NpcUoCombat.ClearFoxImage(this);
        if (BodyMod == FoxBody) { BodyMod = 0; HueMod = -1; }
    }

    [AfterDeserialization]
    private void RestoreHumanForm() => Timer.DelayCall(() => { if (!Deleted) LeaveCombatForm(); });
    protected override void OnMapChange(Map oldMap) { base.OnMapChange(oldMap); LeaveCombatForm(); }
    public override bool OnBeforeDeath() { LeaveCombatForm(); return base.OnBeforeDeath(); }
    public override void OnAfterDelete() { LeaveCombatForm(); base.OnAfterDelete(); }
}
