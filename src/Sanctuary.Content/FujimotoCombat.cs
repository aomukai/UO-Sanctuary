// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

public partial class Fujimoto
{
    // Duration and haste of the companion's successful execution. Refresh on another kill.
    internal const int HonorSeconds = 6, HonorHaste = 25, HonorRegenPercent = 2;
    private long _honorUntil, _confidenceUntil, _nextConfidence, _nextHealing;
    private long _nextCounter, _nextLightning, _nextMomentum;
    private TimerExecutionToken _swing;
    private static NpcUoAbility Lightning => NpcUoAbilityBank.Find("Lightning Strike");
    private static NpcUoAbility Momentum => NpcUoAbilityBank.Find("Momentum Strike");
    private static NpcUoAbility Confidence => NpcUoAbilityBank.Find("Confidence");
    private static NpcUoAbility Counter => NpcUoAbilityBank.Find("Counter Attack");

    internal int ExecutionAttackRate => Core.TickCount < _honorUntil ? HonorHaste : 0;
    private bool TwoHandedGuard => Weapon is BaseSword sword && CompanionBuild.Worn(sword)
        && SamuraiWeapon(sword) && FindItemOnLayer(Layer.OneHanded) is null
        && sword.Layer == Layer.TwoHanded;
    internal int ParryChance => TwoHandedGuard && MercenaryCare.CompanionLevel(this) is { } level
        ? AmazonAvoidance.CompanionChance(CombatAbility.Dodge, level) : 0;

    internal static CompanionSkillStat[] SkillRows(int level)
    {
        int rank = CompanionBuild.Values(CombatAbility.Dodge, level).Rank;
        return [
            new(RoninSkillRows.Parry, rank, AmazonAvoidance.CompanionChance(CombatAbility.Dodge, level)),
            new(RoninSkillRows.Lightning, rank, NpcUoAbilityBank.ScalePercent(Lightning.Power, level)),
            new(RoninSkillRows.Counter, rank), new(RoninSkillRows.Confidence, rank),
            new(RoninSkillRows.Momentum, rank, Momentum.Power),
            new(RoninSkillRows.Execution, rank, HonorRegenPercent, HonorHaste, HonorSeconds)
        ];
    }

    private bool CanFight(PlayerMobile owner, Mobile target, int range) =>
        !Deleted && Alive && !IsDeadPet && !Frozen && !Paralyzed && owner.Alive && target is { Deleted: false, Alive: true }
        && MercenaryCare.IsCompanion(owner, this) && MercenaryCare.WithinCompanionLeash(owner, this, target)
        && InRange(target, range) && Math.Abs(Z - target.Z) < 16 && InLOS(target) && target.CanBeDamaged()
        && ClassCombatHooks.ActionAllowed?.Invoke(this) != false && CreatureHitRecovery.Remaining(this) == 0
        && ClassCombat.IsHostile(owner, target);

    internal bool Parry(Mobile attacker, Func<double> roll)
    {
        int chance = ParryChance;
        if (chance <= 0 || ControlMaster is not PlayerMobile owner || !CanFight(owner, attacker, 2) || roll() * 100 >= chance)
            return false;

        // Classic human animation 8 is the two-handed guard pose. 0x236 is hvyswrd1.wav.
        if (!Mounted) Animate(8, 3, 1, true, false, 0);
        SourceBlocking.Present(this, false, 0x37B9, 0x236);
        long now = Core.TickCount;
        if (now < _confidenceUntil)
        {
            HealPercent(2);
            Stam = Math.Min(StamMax, Stam + Confidence.Power);
        }
        else if (now >= _nextCounter && InRange(attacker, 1) && Weapon is BaseSword sword)
        {
            _nextCounter = now + Counter.CooldownMs;
            // Resolve after the incoming hit check, and revalidate both fighters.
            Timer.DelayCall(() =>
            {
                if (Weapon == sword && TwoHandedGuard && CanFight(owner, attacker, 1) && MercenaryCare.CompanionLevel(this) is { } level)
                {
                    sword.PlaySwingAnimation(this);
                    CompanionBuild.WeaponHit(this, attacker, sword, level);
                }
            });
        }
        return true;
    }

    private void HealPercent(int percent) => SkillHealth.Heal(this, (int)((long)SkillHealth.Maximum256(this) * percent / 100));

    public override void OnThink()
    {
        base.OnThink();
        if (ControlMaster is not PlayerMobile owner || !Alive || IsDeadPet || !MercenaryCare.IsCompanion(owner, this))
        {
            _honorUntil = _confidenceUntil = 0;
            return;
        }

        InviteToDiscussCitadel(owner);
        long now = Core.TickCount;
        if (now >= _nextConfidence && Hits * 100L <= HitsMax * 60L && TwoHandedGuard
            && Combatant is { } enemy && CanFight(owner, enemy, 8))
        {
            _nextConfidence = now + Confidence.CooldownMs;
            _confidenceUntil = now + Confidence.DurationMs;
            FixedEffect(Confidence.Graphic, 10, 10);
        }
        if (now >= _nextHealing && (now < _honorUntil || now < _confidenceUntil))
        {
            _nextHealing = now + 1000;
            HealPercent((now < _honorUntil ? HonorRegenPercent : 0) + (now < _confidenceUntil ? 1 : 0));
        }
    }

    internal TimeSpan BeginMelee(Mobile target)
    {
        if (_swing.Running || ControlMaster is not PlayerMobile owner || Weapon is not BaseSword sword
            || !TwoHandedGuard || Combatant != target || !CanFight(owner, target, 1))
            return TimeSpan.FromMilliseconds(100);

        var timing = CompanionBuild.Timing(this, DiabloClass.Barbarian, CombatAbility.BasicAttack, sword);
        Direction = GetDirectionTo(target);
        sword.PlaySwingAnimation(this);
        Timer.StartTimer(TimeSpan.FromMilliseconds(timing.EffectMs), () =>
        {
            if (Combatant == target && Weapon == sword && TwoHandedGuard && CanFight(owner, target, 1)
                && MercenaryCare.CompanionLevel(this) is { } level)
                Strike(owner, target, sword, level);
        }, out _swing);
        return TimeSpan.FromMilliseconds(timing.DurationMs);
    }

    private void Strike(PlayerMobile owner, Mobile target, BaseSword sword, int level)
    {
        long now = Core.TickCount;
        int life = SkillHealth.Balance256(target);
        if (life > 0 && 10L * life < SkillHealth.Maximum256(target))
        {
            DoHarmful(target);
            SkillHealth.Execute(this, target);
            if (!target.Alive || target.Deleted)
            {
                _honorUntil = now + HonorSeconds * 1000;
                FixedEffect(0x373A, 1, 17);
            }
            return;
        }

        int accuracy = 0;
        if (now >= _nextLightning && Utility.Random(100) < Lightning.Chance)
        {
            _nextLightning = now + Lightning.CooldownMs;
            accuracy = NpcUoAbilityBank.ScalePercent(Lightning.Power, level);
            FixedEffect(Lightning.Graphic, 10, 6);
        }
        if (!CompanionBuild.WeaponHit(this, target, sword, level, accuracy: accuracy)
            || now < _nextMomentum || Utility.Random(100) >= Momentum.Chance)
            return;

        foreach (var other in Map.GetMobilesInRange<BaseCreature>(Location, Momentum.Radius))
        {
            if (other == target || other.Combatant != this || !CanFight(owner, other, Momentum.Radius)) continue;
            _nextMomentum = now + Momentum.CooldownMs;
            other.FixedEffect(Momentum.Graphic, 10, 6);
            CompanionBuild.WeaponHit(this, other, sword, level, damagePercent: Momentum.Power);
            break;
        }
    }
}
