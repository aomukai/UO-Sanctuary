// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Spells;

namespace Sanctuary;

public static class CreatureHitRecovery
{
    private static readonly Dictionary<string, int> _divisors = new(StringComparer.Ordinal);
    private static readonly Dictionary<string,string> _classes=new(StringComparer.Ordinal);
    private sealed record WeaponHitClass(string Code, string HitClass, int Divisor);
    public static void Configure()
    {
        foreach (var row in BalanceCatalog.Read<WeaponHitClass>("creature-hit-classes"))
        {
            if (row.Divisor is not (8 or 16 or 32 or 64))
            {
                throw new InvalidOperationException("Invalid D2 weapon hit class divisor.");
            }
            _divisors.Add(row.Code, row.Divisor);
            _classes.Add(row.Code,row.HitClass);
        }
        ClassCombatHooks.CreatureRecoveryRemaining = creature => creature is RedMoon fox
            ? Math.Max(Remaining(fox), fox.SmokeRemaining) : Remaining(creature);
        ClassCombatHooks.CreatureDamaged = Apply;
    }
    public static int Remaining(BaseCreature creature)
    {
        int frozen = NamedControl.FrozenRemaining(creature);
        if (CombatDisplacement.Active(creature)) { return frozen; }
        CreatureProfiles.Initialize(creature);
        return !creature.Deleted && creature.Alive
            ? Math.Max(SourceKnockbacks.Remaining(creature),Math.Max(CombatStuns.Remaining(creature),Math.Max(frozen, (int)Math.Clamp(CreatureProfiles.Session(creature).RecoveryUntil - Core.TickCount, 0, 10000)))) : 0;
    }
    public static int Frames(CreatureRecovery row)
    {
        int effective = 120 * row.Fhr / (120 + row.Fhr);
        int advance = Math.Max(1, row.Speed * (50 + effective) / 100);
        return Math.Max(1, (row.Frames * 256 + advance - 1) / advance);
    }
    public static int Chance(int damage, int maximumLife, int divisor = 16)
    {
        if (damage < 1 || maximumLife < 1 || (long)damage * divisor < maximumLife)
        {
            return 0;
        }
        return (long)damage * (divisor / 2) < maximumLife ? 3
            : (long)damage * (divisor / 4) < maximumLife ? 6 : 8;
    }
    public static int Divisor(Mobile attacker) => attacker?.Weapon is BaseWeapon weapon
        && ClassGear.Base(weapon) is { } basis && _divisors.TryGetValue(basis.Code, out int divisor) ? divisor : 16;
    // Pinned UNITS_GetHitClass/ITEMS_GetHitClassFromItem and D2C_HitClasses.
    // Native art/animation families do not establish a source hit class.
    internal static int PlayerHitClass(PlayerMobile player)
    {
        var weapon=CombatTiming.Equipped(player);if(weapon==null){return 1;}
        if(ClassGear.Base(weapon) is not{} basis||!_classes.TryGetValue(basis.Code,out string value))
        {throw new NotSupportedException("Player weapon has no pinned hit class");}
        return value switch
        {"hth"=>1,"1hss"=>2,"1hsl"=>3,"2hss"=>4,"2hsl"=>5,"1ht"=>6,"2ht"=>7,"club"=>8,"staf"=>9,"bow"=>10,"xbow"=>11,
            _=>throw new NotSupportedException("Unsupported player weapon hit class: "+value)};
    }
    // Called after final damage is applied; pure poison and periodic damage are excluded by callers.
    public static void Apply(BaseCreature creature, Mobile attacker, int damage, bool weaponDamage = false)
    {
        EliteCombat.OnStruck(creature, attacker, damage);
        if (creature.Deleted || !creature.Alive || creature.Hits <= 0 || creature.Blessed || creature.IsDeadBondedPet
            || creature is Wolfgang { Concentrating: true } || Remaining(creature) > 0)
        {
            return;
        }
        var row = CreatureProfiles.For(creature).HitRecovery;
        var companion = MercenaryCare.CompanionLevel(creature).HasValue ? creature as IClassCompanion : null;
        if (!row.Enabled && companion == null)
        {
            return;
        }
        int chance = Chance(damage, creature.HitsMax, weaponDamage ? Divisor(attacker) : 16);
        if (chance == 0 || chance < 8 && Utility.Random(8) >= chance)
        {
            return;
        }
        int duration = (companion != null ? CompanionBuild.Recovery(creature, companion.CombatClass) : Frames(row)) * ActionTiming.FrameMs;
        Begin(creature,duration);
    }
    // Called only after an actor consumer accepts a source GH mode request.
    // Its source policy has already handled stun, thresholds and target RNG;
    // do not suppress it with Remaining or roll an aggregate chance again.
    internal static bool BeginPreparedGetHit(BaseCreature creature,int duration)
    {
        if(duration<1){throw new ArgumentOutOfRangeException(nameof(duration));}
        if(creature is not{Alive:true,Deleted:false}){return false;}
        Begin(creature,duration);return true;
    }
    private static void Begin(BaseCreature creature,int duration)
    {
        ReviveSwings.Cancel(creature,false);
        CreatureProfiles.Session(creature).RecoveryUntil = Core.TickCount + duration;
        creature.AIObject?.ResetApproachState();
        if (creature is GraveyardUndead undead)
        {
            undead.InterruptForRecovery();
        }
        else if (creature is SkeletonGuardian pet)
        {
            pet.InterruptForRecovery();
        }
        if (creature.Spell is Spell spell)
        {
            spell.Disturb(DisturbType.Hurt);
        }
        byte animation = (byte)(creature.Body.IsHuman ? 20 : creature.Body.IsAnimal ? 7 : 10);
        if (creature.Map != null && creature.Map != Map.Internal)
        {
            ClassCombat.SendAnimation(creature, animation, duration);
            creature.Animate(animation, 5, 1, true, false, 0);
        }
        creature.AIObject?.AITimer.Prod();
    }
}
