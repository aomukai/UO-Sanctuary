// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Spells;

namespace Sanctuary;

internal static partial class NpcUoCombat
{
    private sealed class Lease(BaseCreature source, NpcUoAbility ability, int power, long until)
    {
        internal readonly BaseCreature Source = source;
        internal readonly NpcUoAbility Ability = ability;
        internal readonly int Power = power;
        internal readonly long Until = until;
        internal int Remaining = power;
        internal long LastTick = Core.TickCount;
        internal int PreviousBody, PreviousHue, AppliedBody;
        internal uint? ParalysisSequence;
        internal Map Map;
    }

    private static readonly ConditionalWeakTable<Mobile, Dictionary<NpcUoAbility, Lease>> _effects = new();
    private sealed class ControlWindow { internal long Until; }
    private static readonly ConditionalWeakTable<Mobile, ControlWindow> _controlWindows = new();
    private const int TickMs = 1000;

    private static IEnumerable<Lease> EffectsOn(Mobile target)
    {
        if (target != null && _effects.TryGetValue(target, out var effects))
        {
            long now = Core.TickCount;
            foreach (var lease in effects.Values)
                if (now - lease.Until < 0 && (lease.ParalysisSequence == null || OwnsParalysis(target, lease)))
                    yield return lease;
        }
    }

    private static bool OwnsParalysis(Mobile target, Lease lease) =>
        target.Paralyzed && lease.ParalysisSequence == target.ParalysisSequence;

    private static bool HasEffect(Mobile target, NpcUoAbility ability) =>
        _effects.TryGetValue(target, out var effects) && effects.TryGetValue(ability, out var lease) && Core.TickCount < lease.Until;

    private static Lease FindEffect(Mobile target, NpcUoEffect effect) =>
        EffectsOn(target).FirstOrDefault(lease => lease.Ability.Effect == effect);

    private static bool HarmfulEffect(NpcUoAbility ability) => ability.Target is NpcUoTarget.Enemy or NpcUoTarget.EnemyArea
        or NpcUoTarget.EnemiesAroundSelf;

    private static bool HasHarmful(Mobile target) => EffectsOn(target).Any(lease => HarmfulEffect(lease.Ability));
    internal static bool Mortal(Mobile target) => FindEffect(target, NpcUoEffect.Mortal) != null;
    internal static bool Protected(Mobile target) => EffectsOn(target).Any(lease => lease.Ability.Variant is "protection" or "arch-protection");
    internal static int ManaCostPercent(Mobile target) => FindEffect(target, NpcUoEffect.Rot)?.Power ?? 0;

    private static Lease Apply(BaseCreature source, Mobile target, NpcUoAbility ability, int power, int duration)
    {
        var active = _effects.GetValue(target, static _ => new());
        if (active.TryGetValue(ability, out var previous))
            Remove(target, previous);

        var lease = new Lease(source, ability, power, Core.TickCount + duration) { Map = target.Map };
        active[ability] = lease;
        Timer.DelayCall(TimeSpan.FromMilliseconds(duration), () => Remove(target, lease));
        return lease;
    }

    private static void Remove(Mobile target, Lease lease)
    {
        if (!_effects.TryGetValue(target, out var effects)
            || !effects.TryGetValue(lease.Ability, out var current) || current != lease)
            return;

        effects.Remove(lease.Ability);
        if (OwnsParalysis(target, lease))
            target.Paralyzed = false;
        if (lease.Ability.Effect == NpcUoEffect.Stat)
        {
            foreach (var stat in StatsFor(lease.Ability.Variant))
                target.RemoveStatMod(StatKey(lease.Ability, stat));
        }
        if (lease.Ability.Effect == NpcUoEffect.Form && target.BodyMod == lease.AppliedBody)
        {
            target.BodyMod = target.Alive ? lease.PreviousBody : 0;
            target.HueMod = target.Alive ? lease.PreviousHue : -1;
        }
    }

    internal static void EndEffects(Mobile target)
    {
        if (_effects.TryGetValue(target, out var effects))
            foreach (var lease in effects.Values.ToArray())
                Remove(target, lease);
        _controlWindows.Remove(target);
        if (target is BaseCreature creature)
        {
            StopStealth(creature);
            if (_actors.TryGetValue(creature, out var actor))
                RemoveImage(actor);
        }
    }

    private static string StatKey(NpcUoAbility ability, StatType stat) => $"SanctuaryNpcUo/{ability.Name}/{stat}";
    private static StatType[] StatsFor(string variant) => variant switch
    {
        "str" => [StatType.Str], "dex" => [StatType.Dex], "int" => [StatType.Int],
        _ => [StatType.Str, StatType.Dex, StatType.Int]
    };

    internal static int StatPercent(Mobile target, StatType stat) => EffectsOn(target)
        .Where(lease => lease.Ability.Effect == NpcUoEffect.Stat && StatsFor(lease.Ability.Variant).Contains(stat))
        .Sum(lease => lease.Power);

    internal static int WeaponDamagePercent(Mobile source) => Math.Max(-75,
        StatPercent(source, StatType.Str) + EffectsOn(source).Sum(lease => lease.Ability.Variant switch
        {
            "beast" or "wolf" => lease.Power,
            "defense-mastery" => -lease.Power,
            _ => 0
        }));

    internal static int Slow(Mobile target) => EffectsOn(target)
        .Where(lease => lease.Ability.Effect == NpcUoEffect.Sleep
            || lease.Ability.Effect == NpcUoEffect.Slow && lease.Ability.Variant != "casting")
        .Select(lease => lease.Power).DefaultIfEmpty(0).Max();

    internal static int CastingSlow(Mobile target) => EffectsOn(target)
        .Where(lease => lease.Ability.Effect == NpcUoEffect.Sleep || lease.Ability.Variant is "casting" or "wind")
        .Select(lease => lease.Power).DefaultIfEmpty(0).Max();

    internal static int Resistance(Mobile target, string element)
    {
        int modifier = 0;
        foreach (var lease in EffectsOn(target))
        {
            modifier += lease.Ability.Variant switch
            {
                "corpse-skin" => element is "fire" or "pois" ? -lease.Power : element is "cold" or "physical" ? lease.Power / 2 : 0,
                "stone" => lease.Power / 2,
                "lich" => element == "fire" ? -lease.Power : element is "cold" or "pois" ? lease.Power : 0,
                "vampire" => element == "fire" ? -lease.Power : 0,
                "wraith" => element == "physical" ? lease.Power : element == "fire" ? -lease.Power : 0,
                "reaper" => element == "fire" ? -lease.Power : lease.Power / 3,
                "defense-mastery" when element == "physical" => lease.Power,
                "failed-execution" => -20,
                _ => 0
            };
        }
        return modifier;
    }

    private static bool ControlReady(Mobile target) =>
        !target.Paralyzed && !target.Frozen && !FreezeStates.Waiting(target) && NamedControl.FrozenRemaining(target) == 0
        && (!_controlWindows.TryGetValue(target, out var window) || Core.TickCount >= window.Until);

    private static void StartControlWindow(Mobile target, int duration) =>
        _controlWindows.GetValue(target, static _ => new()).Until = Core.TickCount + duration + 3500;

    private static int Duration(NpcUoAbility ability, int level) =>
        Math.Max(1000, ability.DurationMs * (65 + Math.Clamp(level, 1, 99) * 35 / 99) / 100);

    // Round the cumulative budget up so even a one-point effect starts on its first tick.
    internal static int PulseAmount(int total, int ticks, int tick)
    {
        long Through(int count) => ((long)total * count + ticks - 1) / ticks;
        return (int)(Through(tick) - Through(tick - 1));
    }

    private static void PresentEffect(Mobile target, NpcUoAbility ability)
    {
        if (ability.Graphic != 0)
            target.FixedEffect(ability.Graphic, 10, 12);
        if (ability.Sound != 0)
            target.PlaySound(ability.Sound);
    }

    private static void Resolve(BaseCreature source, Mobile target, NpcUoAbility ability, int level)
    {
        if (ability.Effect is NpcUoEffect.Teleport or NpcUoEffect.ShadowJump)
        {
            Jump(source, target, ability, level);
            return;
        }
        if (ability.Effect == NpcUoEffect.Mirror)
        {
            CreateImage(source, ability, level);
            return;
        }
        if (ability.Effect == NpcUoEffect.DispelField)
        {
            DispelFieldAt(source, FindEnemyField(source, ability.Range));
            PresentEffect(source, ability);
            return;
        }
        if (ability.Effect is NpcUoEffect.Backstab or NpcUoEffect.Surprise)
        {
            StopStealth(source);
            if ((ClassStats.CheckHit(source, target) ?? Utility.RandomBool()))
            {
                source.DoHarmful(target);
                Damage(source, target, ability, NpcUoAbilityBank.Damage(level, ability.Power));
                if (ability.Effect == NpcUoEffect.Surprise && target.Alive)
                    ApplyEffect(source, target, ability with { Effect = NpcUoEffect.Stat, Variant = "dex", Power = -20 }, level);
            }
            PresentEffect(source, ability);
            return;
        }
        if (ability.Target == NpcUoTarget.HiddenEnemy)
        {
            foreach (var hidden in SkillCombat.NearbySnapshot<Mobile>(source.Map, target.Location, ability.Radius))
                if (hidden.Hidden && Enemy(source, hidden, ability.Range, visible: false))
                    hidden.RevealingAction();
            PresentEffect(target, ability);
            return;
        }

        bool beneficial = ability.Target is NpcUoTarget.Self or NpcUoTarget.Ally or NpcUoTarget.AlliesAroundAlly;
        if (ability.Effect == NpcUoEffect.Fireball)
        {
            EliteBolts.CastBankFireball(source, target.Location, ability, NpcUoAbilityBank.Damage(level, ability.Power));
            return;
        }
        if (ability.Effect == NpcUoEffect.Field)
        {
            CreateField(source, target.Location, ability, level);
            return;
        }

        var center = ability.Target == NpcUoTarget.EnemiesAroundSelf ? source : target;
        var recipients = ability.Radius > 0
            ? SkillCombat.NearbySnapshot<Mobile>(source.Map, center.Location, ability.Radius) : [target];
        foreach (var victim in recipients)
        {
            int range = ability.Range + ability.Radius;
            if (beneficial ? !Ally(source, victim, range) : !Enemy(source, victim, range))
                continue;
            if (ability.Effect == NpcUoEffect.Dispel && victim is not BaseCreature { Summoned: true, IsDispellable: true })
                continue;
            if (!beneficial)
                source.DoHarmful(victim);
            else
                source.DoBeneficial(victim);
            ApplyEffect(source, victim, ability, level);
        }
    }

    private static void ApplyEffect(BaseCreature source, Mobile target, NpcUoAbility ability, int level)
    {
        int amount = NpcUoAbilityBank.Damage(level, ability.Power);
        int power = NpcUoAbilityBank.ScalePercent(ability.Power, level);
        int duration = Duration(ability, level);
        switch (ability.Effect)
        {
            case NpcUoEffect.Missile:
                source.MovingEffect(target, ability.Graphic, 7, 0, false, false, 0, 0);
                DelayDamage(source, target, ability, amount, 350);
                if (ability.Sound != 0)
                    source.PlaySound(ability.Sound);
                return;
            case NpcUoEffect.Damage:
                rangeEffects();
                if (ability.Variant == "explosion")
                    DelayDamage(source, target, ability, amount, 2000);
                else
                    Damage(source, target, ability, amount);
                if (target.Alive && ability.Variant is "storm" or "wind")
                    Apply(source, target, ability with { Effect = NpcUoEffect.Slow,
                        Variant = ability.Variant == "storm" ? "casting" : "wind" }, 25, duration);
                else if (target.Alive && ability.Variant == "bombard")
                    ApplyEffect(source, target, ability with { Effect = NpcUoEffect.Paralyze, Graphic = 0, Sound = 0 }, level);
                break;
            case NpcUoEffect.Poison:
            case NpcUoEffect.Infectious:
                target.ApplyPoison(source, Poison.GetPoisonByIndex(Math.Clamp((level - 1) / 25, 0, 3)));
                break;
            case NpcUoEffect.Heal:
                bool mortallyWounded = Mortal(target);
                if (ability.Variant == "cleanse")
                    Cleanse(source, target, level);
                if (!target.Poisoned && !mortallyWounded)
                    SkillHealth.Heal(target, Empowered(source, amount) * 256);
                break;
            case NpcUoEffect.Cure:
                if (ability.Variant == "purge")
                {
                    var beneficial = EffectsOn(target).FirstOrDefault(lease => !HarmfulEffect(lease.Ability));
                    if (beneficial != null && Utility.Random(100) < Math.Clamp(35 + level, 35, 90))
                        Remove(target, beneficial);
                }
                else
                    Cleanse(source, target, level, ability.Variant == "cleanse");
                break;
            case NpcUoEffect.Renewal:
                if (target.Poisoned)
                    Cleanse(source, target, level, false);
                else
                    Periodic(source, target, ability, Empowered(source, amount), duration, targetBeneficial: true, interval: 2000);
                break;
            case NpcUoEffect.Stat:
                Apply(source, target, ability, power, duration);
                foreach (var stat in StatsFor(ability.Variant))
                {
                    int raw = stat switch { StatType.Str => target.RawStr, StatType.Dex => target.RawDex, _ => target.RawInt };
                    int offset = (int)Math.Clamp((long)raw * power / 100, -int.MaxValue, int.MaxValue);
                    target.AddStatMod(new StatMod(stat, StatKey(ability, stat), offset, TimeSpan.FromMilliseconds(duration)));
                }
                break;
            case NpcUoEffect.Paralyze:
            case NpcUoEffect.Nerve:
                if (ControlReady(target))
                {
                    int ms = Math.Min(3500, duration);
                    StartControlWindow(target, ms);
                    target.Paralyze(TimeSpan.FromMilliseconds(ms));
                    Apply(source, target, ability, power, ms).ParalysisSequence = target.ParalysisSequence;
                }
                break;
            case NpcUoEffect.Sleep:
            case NpcUoEffect.Slow:
                if (ability.Effect == NpcUoEffect.Slow || ControlReady(target))
                {
                    if (ability.Effect == NpcUoEffect.Sleep)
                        StartControlWindow(target, Math.Min(6000, duration));
                    Apply(source, target, ability, Math.Min(65, power), Math.Min(6000, duration));
                }
                break;
            case NpcUoEffect.ManaDrain:
            case NpcUoEffect.ManaVampire:
                int drained = Math.Min(target.Mana, amount);
                target.Mana -= drained;
                if (ability.Effect == NpcUoEffect.ManaDrain && ability.DurationMs > 0)
                    Timer.DelayCall(TimeSpan.FromMilliseconds(duration), () =>
                    {
                        if (target is { Alive: true, Deleted: false })
                            target.Mana = Math.Min(target.ManaMax, target.Mana + drained);
                    });
                break;
            case NpcUoEffect.Dispel:
                if (target is BaseCreature { Summoned: true, IsDispellable: true } summon)
                {
                    int targetLevel = CreatureProfiles.Level(summon);
                    if (Utility.Random(100) < Math.Clamp(55 + (level - targetLevel) * 2, 10, 95))
                        summon.Delete();
                }
                break;
            case NpcUoEffect.Hide:
                if (target == source)
                {
                    if (source is YomotsuEncounter { IsPriest: true })
                        duration = YomotsuEncounter.PriestInvisibilityMs;
                    var actor = _actors.GetValue(source, static _ => new());
                    actor.VeilUntil = Core.TickCount + duration;
                    source.NextCombatTime = Math.Max(source.NextCombatTime, actor.VeilUntil);
                    source.Hidden = true;
                    NpcUoTransientEffects.Hide(source);
                    source.AllowedStealthSteps = 0;
                    Timer.DelayCall(TimeSpan.FromMilliseconds(duration), () =>
                    {
                        if (actor.VeilUntil > 0 && actor.VeilUntil <= Core.TickCount)
                            StopStealth(source);
                    });
                }
                break;
            case NpcUoEffect.Form:
                ApplyForm(source, target, ability, power, duration);
                break;
            case NpcUoEffect.Blood:
                Periodic(source, target, ability, amount, duration);
                break;
            case NpcUoEffect.Plague:
                Damage(source, target, ability, amount / 2);
                if (target.Alive)
                    Apply(source, target, ability, amount, duration).Remaining = 3;
                break;
            case NpcUoEffect.PainSpike:
                var map = target.Map;
                int loss = Damage(source, target, ability, amount);
                Timer.DelayCall(TimeSpan.FromMilliseconds(duration), () =>
                {
                    if (target is { Alive: true, Deleted: false } && target.Map == map)
                        SkillHealth.Heal(target, loss * 256);
                });
                break;
            case NpcUoEffect.Confidence:
                Apply(source, target, ability, power, duration);
                Periodic(source, target, ability with { Variant = "confidence-regen" }, amount, Math.Min(duration, 4000),
                    targetBeneficial: true);
                break;
            default:
                int shield = ability.Effect is NpcUoEffect.Attune or NpcUoEffect.Reflect || ability.Variant is "reactive-armor" or "self-block"
                    ? amount * 256 : power;
                Apply(source, target, ability, shield, duration);
                break;
        }
        if (!target.Deleted)
            PresentEffect(target, ability);

        void rangeEffects()
        {
            switch (ability.Variant)
            {
                case "distance":
                    amount = source.InRange(target, 1) ? amount : source.InRange(target, 2) ? amount / 2 : amount / 4;
                    break;
                case "lightning":
                    target.BoltEffect(0);
                    break;
                case "quake":
                    amount = Math.Min(amount, target.Hits * Math.Max(8, 12 + level / 5) / 100);
                    break;
                case "cyclone":
                    if (target is PlayerMobile)
                        target.Mana = Math.Max(0, target.Mana - amount / 5);
                    target.Stam = Math.Max(0, target.Stam - amount / 5);
                    break;
                case "word" when target.Hits * 4 <= target.HitsMax:
                    amount = amount * 2;
                    break;
            }
        }
    }

    internal static void FireballImpact(BaseCreature source, Mobile victim, NpcUoAbility ability, int damage)
    {
        source.DoHarmful(victim);
        Damage(source, victim, ability, damage);
    }

    private static void DelayDamage(BaseCreature source, Mobile target, NpcUoAbility ability, int damage, int ms)
    {
        var map = source.Map;
        Timer.DelayCall(TimeSpan.FromMilliseconds(ms), () =>
        {
            if (source.Map == map)
                Damage(source, target, ability, damage);
        });
    }

    private static void Cleanse(BaseCreature source, Mobile target, int level, bool clearEffects = true)
    {
        if (target.Poison is { } poison && Utility.Random(100) < Math.Clamp(70 + level - poison.Level * 16, 10, 100))
            target.CurePoison(source);
        if (clearEffects)
            foreach (var lease in EffectsOn(target).Where(lease => HarmfulEffect(lease.Ability)).ToArray())
                Remove(target, lease);
    }

    private static int BodyFor(string form, bool female) => form switch
    {
        "lich" => 749, "beast" => 746, "wraith" => female ? 747 : 748, "vampire" => female ? 745 : 744,
        "reaper" => 285, "stone" => 0x2C1, "wolf" => 0xE1, _ => 0
    };

    private static void ApplyForm(BaseCreature source, Mobile target, NpcUoAbility ability, int power, int duration)
    {
        int body = BodyFor(ability.Variant, source.Female);
        if (target != source || body <= 0 || source.Mounted)
            return;
        foreach (var old in EffectsOn(source).Where(lease => lease.Ability.Effect == NpcUoEffect.Form).ToArray())
            Remove(source, old);
        var lease = Apply(source, source, ability, power, duration);
        lease.PreviousBody = source.BodyMod;
        lease.PreviousHue = source.HueMod;
        lease.AppliedBody = body;
        source.BodyMod = body;
        source.HueMod = ability.Variant switch { "vampire" => 0x847E, "wraith" when !source.Female => 0x4001, _ => 0 };
    }

    private static void Periodic(BaseCreature source, Mobile target, NpcUoAbility ability, int amount, int duration,
        bool targetBeneficial = false, int interval = TickMs, bool startImmediately = false)
    {
        var lease = Apply(source, target, ability, amount, duration + interval);
        int ticks = Math.Max(1, duration / interval);
        int tick = 0;
        var period = TimeSpan.FromMilliseconds(interval);
        Timer.StartTimer(startImmediately ? TimeSpan.Zero : period, period, ticks, () =>
        {
            int share = PulseAmount(amount, ticks, ++tick);
            if (share == 0 || !HasCurrent(target, lease) || !Present(source) || target.Map != lease.Map)
                return;
            if (targetBeneficial)
            {
                if (Ally(source, target, 14) && !target.Poisoned && !Mortal(target))
                    SkillHealth.Heal(target, share * 256);
            }
            else if (Enemy(source, target, 14))
                Damage(source, target, ability, share, SkillDamageKind.Periodic);
        });
    }

    private static bool HasCurrent(Mobile target, Lease lease) =>
        _effects.TryGetValue(target, out var effects) && effects.TryGetValue(lease.Ability, out var active) && active == lease;

    private static int Damage(BaseCreature source, Mobile target, NpcUoAbility ability, int amount,
        SkillDamageKind kind = SkillDamageKind.Direct, bool reflect = true)
    {
        if (!Present(source) || !Enemy(source, target, Math.Min(18, ability.Range + ability.Radius + 2)))
            return 0;
        var element = ability.Element;
        if (element == NpcUoElement.Chaos)
            element = (NpcUoElement)Utility.Random(5);
        if (reflect && FindEffect(target, NpcUoEffect.Reflect) is { Remaining: > 0 } barrier && kind == SkillDamageKind.Direct)
        {
            barrier.Remaining = Math.Max(0, barrier.Remaining - amount * 256);
            if (barrier.Remaining == 0)
                Remove(target, barrier);
            if (target is BaseCreature creature && Enemy(creature, source, 14))
                return Damage(creature, source, ability, amount, kind, reflect: false);
            return 0;
        }
        if (FindEffect(source, NpcUoEffect.Form) is { Ability.Variant: "reaper" or "lich" } form)
            amount = amount * (100 + form.Power) / 100;
        amount = Empowered(source, amount);
        if (element == NpcUoElement.Direct)
            return SkillHealth.Damage(source, target, amount * 256, kind);

        var raw = new GearDamage(element == NpcUoElement.Physical ? amount : 0, element == NpcUoElement.Fire ? amount : 0,
            element == NpcUoElement.Cold ? amount : 0, element == NpcUoElement.Energy ? amount : 0,
            element == NpcUoElement.Poison ? amount : 0);
        var parts = SkillCombat.MitigatePrepared(source, target, raw);
        int damage = NamedElements.To256(parts.Total);
        var loss = SkillHealth.TypedDamage(source, target, damage, DirectDamageParts.From(parts), kind);
        if (kind == SkillDamageKind.Direct && target is BaseCreature creatureTarget)
            CreatureHitRecovery.Apply(creatureTarget, source, loss);
        if (kind == SkillDamageKind.Direct && target is PlayerMobile player)
            HitRecovery.Apply(player, loss, Core.TickCount);
        return loss;
    }

    private static int Empowered(BaseCreature source, int amount)
    {
        var empowerment = EffectsOn(source).FirstOrDefault(lease => lease.Ability.Variant == "empowerment");
        return empowerment == null ? amount : amount * (100 + empowerment.Power) / 100;
    }

    internal static int BeforeDamage(Mobile source, Mobile target, int damage, SkillDamageKind kind, DirectDamageParts? parts)
    {
        if (target is BaseCreature { Hidden: true } hidden)
            StopStealth(hidden);
        if (kind != SkillDamageKind.Direct)
            return damage;

        if (FindEffect(source, NpcUoEffect.Feint) is { } feint && feint.Source == target)
            damage = damage * (100 - feint.Power) / 100;
        if (FindEffect(target, NpcUoEffect.ArmorPierce) is { } pierced)
            damage = damage * (100 + pierced.Power) / 100;
        if (FindEffect(target, NpcUoEffect.Omen) is { } omen)
        {
            damage = damage * (100 + omen.Power) / 100;
            Remove(target, omen);
        }
        if (FindEffect(target, NpcUoEffect.Sleep) is { } sleep)
            Remove(target, sleep);
        if (parts is { Physical256: > 0 } typed
            && EffectsOn(target).FirstOrDefault(lease => lease.Remaining > 0
                && (lease.Ability.Effect == NpcUoEffect.Attune || lease.Ability.Variant is "reactive-armor" or "self-block")) is { } armor)
        {
            int blocked = Math.Min(damage, Math.Min(typed.Physical256, armor.Remaining));
            damage -= blocked;
            armor.Remaining -= blocked;
            if (armor.Ability.Variant == "reactive-armor" && source != target)
                ScheduleReturn(target, source, blocked / 5);
            if (armor.Remaining == 0)
                Remove(target, armor);
        }
        if (FindEffect(source, NpcUoEffect.Oath) is { } oath && oath.Source == target && damage > 0)
            ScheduleReturn(target, source, damage * oath.Power / 100);
        if (FindEffect(target, NpcUoEffect.Plague) is { Remaining: > 0 } plague && source != null && damage > 0
            && Core.TickCount >= plague.LastTick)
        {
            plague.LastTick = Core.TickCount + 1000;
            if (--plague.Remaining == 0)
                Remove(target, plague);
            Timer.DelayCall(() => Damage(plague.Source, target, plague.Ability, plague.Power / 2, SkillDamageKind.Return));
        }
        return damage;
    }

    private static void ScheduleReturn(Mobile owner, Mobile attacker, int damage)
    {
        if (attacker == null || damage <= 0)
            return;
        var map = owner.Map;
        Timer.DelayCall(() =>
        {
            if (owner is { Alive: true, Deleted: false } && owner.Map == map && attacker.Map == map
                && owner.CanBeHarmful(attacker, false))
                SkillHealth.Damage(owner, attacker, damage, SkillDamageKind.Return);
        });
    }

    internal static void CollectStatuses(List<SanctuaryStatusEffects.Entry> entries, Mobile target, DateTime now, bool onTarget)
    {
        foreach (var lease in EffectsOn(target))
        {
            var ability = lease.Ability;
            bool harmful = HarmfulEffect(ability);
            string description = ability.Effect switch
            {
                NpcUoEffect.Stat => $"Changes {ability.Variant switch { "str" => "Strength", "dex" => "Dexterity", "int" => "Intelligence", _ => "Strength, Dexterity and Intelligence" }} by {lease.Power:+0;-0}%.",
                NpcUoEffect.Sleep => $"Movement, attacks and casting slow by {lease.Power}%. Damage wakes the target.",
                NpcUoEffect.Slow => ability.Variant == "casting" ? $"Casting slows by {lease.Power}%."
                    : $"Movement, attacks and casting slow by {lease.Power}%.",
                NpcUoEffect.Mortal => "Prevents life restoration.",
                NpcUoEffect.Rot => $"Skills cost {lease.Power}% more mana.",
                NpcUoEffect.Bleed or NpcUoEffect.Blood or NpcUoEffect.FrenziedWhirlwind => "Deals periodic damage.",
                NpcUoEffect.ArmorPierce or NpcUoEffect.Omen => $"Increases incoming damage by {lease.Power}%.",
                NpcUoEffect.DeathStrike => "Deals delayed damage. Moving can trigger it sooner.",
                NpcUoEffect.Paralyze or NpcUoEffect.Nerve => "Prevents movement and actions until broken or expired.",
                NpcUoEffect.Plague => $"Further hits can trigger up to {lease.Remaining} bursts of chaos damage.",
                NpcUoEffect.Oath => $"Returns {lease.Power}% of damage done to the caster.",
                NpcUoEffect.Feint => $"Reduces damage dealt to the attacker by {lease.Power}%.",
                NpcUoEffect.Reflect => "Reflects incoming NPC spells while the ward lasts.",
                NpcUoEffect.Attune => $"Absorbs up to {(lease.Remaining + 255) / 256} physical damage.",
                NpcUoEffect.Confidence => "Regenerates life briefly and restores life and stamina on a parry.",
                NpcUoEffect.Evasion => "Increases the chance to parry.",
                NpcUoEffect.CounterAttack => "Returns an attack after a successful melee parry.",
                NpcUoEffect.Renewal => "Restores life over time.",
                NpcUoEffect.Form => "Changes the caster's form and combat attributes.",
                NpcUoEffect.FireWeapon => "Weapon hits deal extra fire damage.",
                NpcUoEffect.CurseWeapon => $"Steals {lease.Power}% of physical damage as life.",
                NpcUoEffect.Ward when ability.Variant is "protection" or "arch-protection" => "Prevents damage from interrupting casts.",
                NpcUoEffect.Ward when ability.Variant == "corpse-skin" => "Lowers fire and poison resistance and raises cold and physical resistance.",
                NpcUoEffect.Ward when ability.Variant == "failed-execution" => "Reduces resistances by 20%.",
                NpcUoEffect.Ward when ability.Variant == "defense-mastery" => "Raises physical resistance and reduces weapon damage.",
                NpcUoEffect.Ward when ability.Variant == "empowerment" => "Strengthens spells.",
                NpcUoEffect.Ward when lease.Remaining > 0 => "Absorbs physical damage.",
                _ => ""
            };
            if (description.Length == 0)
                continue;
            ushort icon = ClassSkillIcons.For(harmful ? CombatAbility.AmplifyDamage : CombatAbility.ShiverArmor);
            byte flags = (byte)((harmful ? StatusEffectProtocol.Harmful : 0) | (onTarget ? StatusEffectProtocol.OnTarget : 0));
            entries.Add(new(icon, flags, now.AddMilliseconds(Math.Max(0, lease.Until - Core.TickCount)), ability.Name, description));
        }
    }
}
