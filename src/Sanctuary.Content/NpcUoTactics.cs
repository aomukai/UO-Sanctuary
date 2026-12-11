// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Collections;
using Server.Items;
using Server.Mobiles;
using Server.Spells;

namespace Sanctuary;

internal static partial class NpcUoCombat
{
    private sealed class Field(BaseCreature source, Map map, Point3D center, NpcUoAbility ability)
    {
        internal readonly BaseCreature Source = source;
        internal readonly Map Map = map;
        internal readonly Point3D Center = center;
        internal readonly NpcUoAbility Ability = ability;
        internal bool Active = true;
    }

    private static readonly HashSet<Field> _fields = [];

    private static void CreateField(BaseCreature source, Point3D center, NpcUoAbility ability, int level)
    {
        var field = new Field(source, source.Map, center, ability);
        _fields.Add(field);
        int ticks = Math.Max(1, Duration(ability, level) / TickMs);
        int tick = 0;
        int amount = NpcUoAbilityBank.Damage(level, ability.Power);

        if (ability.Graphic != 0)
            Effects.SendLocationEffect(center, field.Map, ability.Graphic, 20);
        if (ability.Sound != 0)
            Effects.PlaySound(center, field.Map, ability.Sound);

        Timer.StartTimer(TimeSpan.FromMilliseconds(TickMs), TimeSpan.FromMilliseconds(TickMs), ticks, () =>
        {
            if (!field.Active || !Present(source) || source.Map != field.Map || !source.InRange(center, ability.Range + 4))
            {
                RemoveField(field);
                return;
            }
            if (ability.Graphic != 0)
                Effects.SendLocationEffect(center, field.Map, ability.Graphic, 12);
            int share = PulseAmount(amount, ticks, ++tick);
            foreach (var target in SkillCombat.NearbySnapshot<Mobile>(field.Map, center, ability.Radius))
            {
                if (!Enemy(source, target, ability.Range + ability.Radius + 4) || Math.Abs(center.Z - target.Z) >= 16)
                    continue;
                source.DoHarmful(target);
                if (ability.Variant == "poison-field")
                    ApplyEffect(source, target, ability with { Effect = NpcUoEffect.Poison, Graphic = 0, Sound = 0 }, level);
                else if (ability.Variant == "paralyze-field")
                    ApplyEffect(source, target, ability with { Effect = NpcUoEffect.Paralyze, Graphic = 0, Sound = 0,
                        DurationMs = 2300 }, level);
                else if (share > 0)
                    Damage(source, target, ability, share, SkillDamageKind.Periodic);
            }
            if (tick == ticks)
                RemoveField(field);
        });
    }

    private static void RemoveField(Field field)
    {
        field.Active = false;
        _fields.Remove(field);
    }

    private static Field FindEnemyField(BaseCreature source, int range) =>
        _fields.FirstOrDefault(field => field.Map == source.Map && source.InRange(field.Center, range)
            && source.InLOS(field.Center) && Enemy(source, field.Source, range + field.Ability.Range));

    private static void DispelFieldAt(BaseCreature source, Field field)
    {
        if (field != null && field.Map == source.Map && source.InLOS(field.Center))
            RemoveField(field);
    }

    private static bool TrySneak(BaseCreature source, Actor actor, NpcUoAbility ability, NpcUoAbilityUse use, long now)
    {
        if (source.Hidden || source.Mounted || source.DisallowAllMoves || source.AIObject == null
            || !source.CanBeginAction<Server.SkillHandlers.Stealth>() || actor.SneakUntil > now
            || !Enemy(source, source.Combatant, Math.Clamp(source.RangePerception, 1, 14))
            || !Roll(ability, use))
            return false;

        actor.SneakTarget = source.Combatant;
        actor.SneakMove = ability;
        actor.SneakUntil = now + 6500;
        source.AIObject.ClearMoveIntent();
        source.Hidden = true;
        NpcUoTransientEffects.Hide(source);
        source.AllowedStealthSteps = 3 + CreatureProfiles.Level(source) * 13 / 99;
        source.NextCombatTime = Math.Max(source.NextCombatTime, actor.SneakUntil);
        return true;
    }

    private static bool ContinueStealth(BaseCreature source, Actor actor, NpcUoAbilityUse[] loadout, long now)
    {
        var target = actor.SneakTarget;
        if (!source.Hidden || source.AllowedStealthSteps <= 0 || now - actor.SneakUntil >= 0
            || source.Combatant != target || !Enemy(source, target, Math.Clamp(source.RangePerception, 1, 14)))
        {
            StopStealth(source);
            return false;
        }

        foreach (var use in loadout)
        {
            var ability = NpcUoAbilityBank.Find(use.Ability);
            if (ability.Delivery != NpcUoDelivery.Ambush || !Ready(actor, ability, now)
                || !source.InRange(target, ability.Range) || ability.Effect == NpcUoEffect.ShadowJump && source.InRange(target, 2))
                continue;
            if (ability != actor.SneakMove && (!source.InRange(target, 1) || !Roll(ability, use)))
                continue;
            if (TryCast(source, target, ability))
            {
                actor.SneakMove = null;
                Cooldown(actor, ability, use, now);
                return true;
            }
        }
        if (source.InRange(target, 1) || source.AIObject == null)
        {
            StopStealth(source);
            return false;
        }
        source.AIObject.ClearMoveIntent();
        if (actor.NextDecision <= now)
        {
            actor.NextDecision = now + 320;
            source.AIObject.DoMove(source.GetDirectionTo(target));
        }
        return true;
    }

    private static void StopStealth(BaseCreature source)
    {
        if (!_actors.TryGetValue(source, out var actor) || !NpcUoTransientEffects.Reveal(source))
            return;
        actor.SneakTarget = null;
        actor.SneakMove = null;
        actor.VeilUntil = 0;
        actor.SneakUntil = Core.TickCount + 5200;
        source.AllowedStealthSteps = 0;
        source.NextCombatTime = Math.Min(source.NextCombatTime, Core.TickCount + 750);
        if (source.Hidden)
            source.RevealingAction();
    }

    private static void Jump(BaseCreature source, Mobile target, NpcUoAbility ability, int level)
    {
        bool hidden = ability.Effect == NpcUoEffect.ShadowJump && source.Hidden;
        if (ability.Effect == NpcUoEffect.ShadowJump && !hidden)
            return;
        for (int radius = 1; radius <= 2; radius++)
        for (int x = -radius; x <= radius; x++)
        for (int y = -radius; y <= radius; y++)
        {
            if (Math.Max(Math.Abs(x), Math.Abs(y)) != radius)
                continue;
            int px = target.X + x, py = target.Y + y;
            if (px < 1 || py < 1 || px >= source.Map.Width || py >= source.Map.Height)
                continue;
            var at = new Point3D(px, py, target.Z);
            if (!source.InRange(at, ability.Range) || !source.InLOS(at) || !source.Map.CanSpawnMobile(at)
                || SpellHelper.IsTown(at, source) || SpellHelper.CheckMulti(at, source.Map, true, 5)
                || source.Home != Point3D.Zero && source.HomeMap == source.Map
                    && !Utility.InRange(source.Home, at, source is GraveyardUndead undead ? undead.HomeLeashRadius : LeashedMeleeAI.HomeRadius)
                || source is EncounterCreature encounter && encounter.RepelledByRefuge(at))
                continue;
            Effects.SendLocationEffect(source.Location, source.Map, 0x3728, 12);
            source.Location = at;
            source.ProcessDelta();
            PresentEffect(source, ability);
            if (hidden)
                source.AllowedStealthSteps = Math.Max(source.AllowedStealthSteps, 2 + level / 25);
            return;
        }
    }

    private static void CreateImage(BaseCreature source, NpcUoAbility ability, int level)
    {
        var actor = _actors.GetValue(source, static _ => new());
        if (source.Mounted || source.Followers >= source.FollowersMax || actor.Image is { Deleted: false })
            return;
        var image = new Clone(source) { Blessed = true, NoKillAwards = true, Combatant = null };
        actor.Image = image;
        NpcUoTransientEffects.Track(image);
        image.MoveToWorld(source.Location, source.Map);
        Timer.DelayCall(TimeSpan.FromMilliseconds(Duration(ability, level)), () =>
        {
            if (actor.Image == image)
                RemoveImage(actor);
        });
        PresentEffect(source, ability);
    }

    internal static bool HasFoxImage(RedMoon source) =>
        _actors.TryGetValue(source, out var actor) && actor.Image is { Deleted: false };

    internal static bool MaintainFoxImage(RedMoon source, int level)
    {
        if (_actors.TryGetValue(source, out var actor))
        {
            if (actor.Image is { Deleted: false, Alive: true } image && image.Map == source.Map && source.InRange(image, 4))
                return false;
            RemoveImage(actor);
        }
        if (!PersistentMinions.FindPosition(source.Map, source.Location, at => source.InRange(at, 1) && source.InLOS(at), out var spot))
            return false;
        CreateImage(source, NpcUoAbilityBank.Find("Mirror Image"), level);
        if (!_actors.TryGetValue(source, out actor) || actor.Image == null) return false;
        actor.Image.CantWalk = true;
        actor.Image.Location = spot;
        return true;
    }

    internal static void ClearFoxImage(RedMoon source)
    {
        if (_actors.TryGetValue(source, out var actor)) RemoveImage(actor);
    }

    private static void RemoveImage(Actor actor)
    {
        if (actor.Image is { } image)
        {
            NpcUoTransientEffects.Forget(image);
            image.Delete();
        }
        actor.Image = null;
    }

    internal static bool DecoyIntercept(Mobile attacker, Mobile defender)
    {
        if (defender is not BaseCreature ninja || !_actors.TryGetValue(ninja, out var actor)
            || actor.Image is not { Alive: true, Deleted: false } image || image.Map != ninja.Map
            || !ninja.InRange(image, 4) || Utility.Random(100) >= Math.Clamp(15 + (MercenaryCare.CompanionLevel(ninja) ?? CreatureProfiles.Level(ninja)) / 3, 15, 48))
            return false;
        attacker.MovingEffect(image, 0x373A, 8, 0, false, false, 0, 0);
        RemoveImage(actor);
        return true;
    }

    private static bool CanArmStance(BaseCreature source, NpcUoAbility ability) =>
        ability.Effect is not (NpcUoEffect.Evasion or NpcUoEffect.CounterAttack or NpcUoEffect.Confidence)
        || ability.Effect == NpcUoEffect.Evasion && source is HiryuEncounter { Dungeon.Id: HiryuEncounter.Lesser }
        || source is TokunoOutdoorEncounter encounter && encounter.UsesInnateStance(ability.Effect)
        || source.FindItemOnLayer(Layer.TwoHanded) is BaseShield || HasMeleeWeapon(source);

    private static bool HasMeleeWeapon(BaseCreature source) =>
        source.Weapon is BaseWeapon and not (Fists or BaseRanged);

    internal static bool Parry(Mobile attacker, Mobile defender, bool ranged)
    {
        if (defender is not BaseCreature samurai || !Present(samurai) || !Enemy(samurai, attacker, 14))
            return false;
        var stance = EffectsOn(defender).FirstOrDefault(lease =>
            lease.Ability.Effect is NpcUoEffect.Evasion or NpcUoEffect.Confidence
            || lease.Ability.Effect == NpcUoEffect.CounterAttack && !ranged);
        if (!ranged && samurai is CitadelDaimyo && samurai.InRange(attacker, 2) && HasMeleeWeapon(samurai))
        {
            if (Utility.Random(100) >= AmazonAvoidance.CompanionChance(CombatAbility.Dodge, CreatureProfiles.Level(samurai))) return false;
            if (samurai.Body.IsHuman) samurai.Animate(8, 3, 1, true, false, 0);
            SourceBlocking.Present(samurai, false, 0x37B9, 0x236);
            if (stance == null) return true;
        }
        else if (stance == null || !CanArmStance(samurai, stance.Ability)
            || Utility.Random(100) >= Math.Clamp(stance.Power, 1, 43))
            return false;

        defender.FixedEffect(0x37B9, 10, 10);
        switch (stance.Ability.Effect)
        {
            case NpcUoEffect.Confidence:
                SkillHealth.Heal(defender, NpcUoAbilityBank.Damage(CreatureProfiles.Level(samurai), 35) * 256);
                defender.Stam = Math.Min(defender.StamMax, defender.Stam + stance.Power);
                break;
            case NpcUoEffect.CounterAttack when Enemy(samurai, attacker, 1):
                Remove(defender, stance);
                Damage(samurai, attacker, stance.Ability, NpcUoAbilityBank.Damage(CreatureProfiles.Level(samurai), 72),
                    SkillDamageKind.Return);
                break;
        }
        return true;
    }

    internal static Action WeaponContact(Mobile attacker, Mobile target, int physical256, bool ranged)
    {
        if (attacker is not BaseCreature source || Loadout(source) is not { Length: > 0 } loadout || !CanAct(source)
            || !Enemy(source, target, ranged ? 14 : 2))
            return null;
        int level = CreatureProfiles.Level(source);
        if (!ranged && source is CitadelDaimyo lord && lord.ExecuteWounded(target)) return null;
        if (FindEffect(source, NpcUoEffect.CurseWeapon) is { } curse)
            SkillHealth.Heal(source, physical256 * curse.Power / 100);
        if (FindEffect(source, NpcUoEffect.FireWeapon) is { } flame)
            Damage(source, target, flame.Ability, NpcUoAbilityBank.Damage(level, flame.Power), SkillDamageKind.Return);

        var actor = _actors.GetValue(source, static _ => new());
        long now = Core.TickCount;
        foreach (var use in loadout)
        {
            var ability = NpcUoAbilityBank.Find(use.Ability);
            Mobile recipient = ability.Target == NpcUoTarget.Self ? source : target;
            int range = use.StrikeRange ?? ability.Range;
            if (source is CitadelDaimyo && ability.Effect == NpcUoEffect.Honor) continue;
            if (ability.Delivery != NpcUoDelivery.Strike || !Ready(actor, ability, now)
                || !source.InRange(target, range)
                || ability.Variant == "ranged" && !ranged || ability.Variant == "melee" && ranged
                || ranged && ability.Effect is (NpcUoEffect.Honor or NpcUoEffect.Momentum or NpcUoEffect.KiAttack
                    or NpcUoEffect.Whirlwind or NpcUoEffect.FrenziedWhirlwind)
                || ability.Effect == NpcUoEffect.Infectious && !use.InnateVenom
                    && source.Weapon is not BaseWeapon { Poison: not null, PoisonCharges: > 0 }
                || !Useful(source, recipient, ability) || !Roll(ability, use))
                continue;

            if (ability.Effect == NpcUoEffect.KiAttack
                && (actor.KiUntil <= now || source.InRange(actor.KiOrigin, 1)))
                continue;
            if (ability.Effect == NpcUoEffect.Momentum)
            {
                recipient = MomentumTarget(source, target, ability.Radius);
                if (recipient == null)
                    continue;
            }
            Cooldown(actor, ability, use, now);
            if (ability.Effect is NpcUoEffect.Nerve or NpcUoEffect.Paralyze)
                return ParalysisAfterHit(source, recipient, ability, level, range);
            Strike(source, actor, recipient, ability, physical256, level, use.InnateVenom);
            break;
        }
        return null;
    }

    private static Action ParalysisAfterHit(BaseCreature source, Mobile target, NpcUoAbility ability, int level, int range)
    {
        var map = source.Map;
        return () =>
        {
            if (source.Map == map && Present(source) && Enemy(source, target, range) && ControlReady(target))
                ApplyEffect(source, target, ability, level);
        };
    }

    private static Mobile MomentumTarget(BaseCreature source, Mobile primary, int radius)
    {
        using var candidates = PooledRefQueue<Mobile>.Create();
        foreach (var nearby in source.GetMobilesInRange<Mobile>(radius))
            if (nearby != primary && nearby.Combatant == source && Enemy(source, nearby, radius))
                candidates.Enqueue(nearby);
        return candidates.Count > 0 ? candidates.PeekRandom() : null;
    }

    private static void Strike(BaseCreature source, Actor actor, Mobile target, NpcUoAbility ability, int physical256, int level,
        bool innateVenom)
    {
        int amount = NpcUoAbilityBank.Damage(level, ability.Power);
        switch (ability.Effect)
        {
            case NpcUoEffect.Bleed:
            case NpcUoEffect.Blood:
                Periodic(source, target, ability, amount, Duration(ability, level));
                break;
            case NpcUoEffect.DeathStrike:
                MarkDeathStrike(source, target, ability, level);
                break;
            case NpcUoEffect.Momentum:
                Damage(source, target, ability, amount, SkillDamageKind.Return);
                break;
            case NpcUoEffect.Whirlwind:
            case NpcUoEffect.FrenziedWhirlwind:
                foreach (var nearby in SkillCombat.NearbySnapshot<Mobile>(source.Map, source.Location, ability.Radius))
                {
                    if (nearby == target || !Enemy(source, nearby, ability.Radius))
                        continue;
                    if (ability.Effect == NpcUoEffect.FrenziedWhirlwind)
                        Periodic(source, nearby, ability, amount, ability.DurationMs, interval: 250, startImmediately: true);
                    else
                        Damage(source, nearby, ability, amount, SkillDamageKind.Return);
                }
                PresentEffect(source, ability);
                return;
            case NpcUoEffect.Crush:
            case NpcUoEffect.DoubleStrike:
            case NpcUoEffect.Focus:
                if (physical256 > 0)
                    Timer.DelayCall(() =>
                    {
                        if (Present(source) && Enemy(source, target, 14))
                            SkillHealth.Damage(source, target, physical256 * ability.Power / 100, SkillDamageKind.Return);
                    });
                break;
            case NpcUoEffect.Honor:
                Damage(source, target, ability, amount, SkillDamageKind.Return);
                if (!target.Alive)
                {
                    SkillHealth.Heal(source, amount * 256);
                    Apply(source, source, ability with { Effect = NpcUoEffect.Stat, Target = NpcUoTarget.Self, Variant = "dex" }, 10, 6000);
                }
                else
                    Apply(source, source, ability with { Effect = NpcUoEffect.Ward, Variant = "failed-execution" }, -20, 5000);
                break;
            case NpcUoEffect.KiAttack:
                int distance = Math.Clamp((int)source.GetDistanceToSqrt(actor.KiOrigin), 1, 8);
                actor.KiUntil = 0;
                Damage(source, target, ability, amount * distance / 4, SkillDamageKind.Return);
                break;
            case NpcUoEffect.Feint:
                Apply(source, target, ability, NpcUoAbilityBank.ScalePercent(ability.Power, level), Duration(ability, level));
                break;
            case NpcUoEffect.Dismount:
                if (target.Mount is { } mount)
                    mount.Rider = null;
                break;
            case NpcUoEffect.Infectious:
                if (innateVenom)
                {
                    ApplyEffect(source, target, ability, level);
                    return;
                }
                if (source.Weapon is BaseWeapon { Poison: { } poison, PoisonCharges: > 0 } weapon)
                {
                    weapon.PoisonCharges--;
                    var scaled = Poison.GetPoisonByFamilyAndLevel(poison.Family, Math.Min(poison.Level + 1, (level - 1) / 24));
                    target.ApplyPoison(source, scaled ?? poison);
                }
                break;
            default:
                ApplyEffect(source, target, ability, level);
                return;
        }
        if (!target.Deleted)
            PresentEffect(target, ability);
    }

    private static void MarkDeathStrike(BaseCreature source, Mobile target, NpcUoAbility ability, int level)
    {
        var lease = Apply(source, target, ability, NpcUoAbilityBank.Damage(level, ability.Power), 3350);
        var last = target.Location;
        int steps = 0;
        int ticks = 0;
        Timer.StartTimer(TimeSpan.FromMilliseconds(250), TimeSpan.FromMilliseconds(250), 12, () =>
        {
            if (!HasCurrent(target, lease) || target.Map != lease.Map || !Present(source) || !Enemy(source, target, 14))
                return;
            if (target.Location != last)
            {
                steps += Math.Max(Math.Abs(last.X - target.X), Math.Abs(last.Y - target.Y));
                last = target.Location;
            }
            if (++ticks >= 12 || steps >= 5)
            {
                Remove(target, lease);
                Damage(source, target, ability, lease.Power);
            }
        });
    }

    private static void ObserveRunUp(BaseCreature source, Actor actor, long now)
    {
        if (actor.KiUntil > now || source.Hidden || source.InRange(source.Combatant, 2))
            return;
        actor.KiOrigin = source.Location;
        actor.KiUntil = now + 2000;
    }

    internal static int AccuracyBonus(Mobile attacker, Mobile defender, bool ranged)
    {
        if (ranged || attacker is not BaseCreature source || Loadout(source) is not { Length: > 0 } loadout
            || !CanAct(source) || !Enemy(source, defender, 1))
            return 0;
        var actor = _actors.GetValue(source, static _ => new());
        long now = Core.TickCount;
        foreach (var use in loadout)
        {
            var ability = NpcUoAbilityBank.Find(use.Ability);
            if (ability.Delivery == NpcUoDelivery.Accuracy && Ready(actor, ability, now) && Roll(ability, use))
            {
                Cooldown(actor, ability, use, now);
                PresentEffect(source, ability);
                return NpcUoAbilityBank.ScalePercent(ability.Power, CreatureProfiles.Level(source));
            }
        }
        return 0;
    }
}
