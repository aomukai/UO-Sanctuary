// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

public readonly record struct SkillHitResult(int LifeLost, int Physical, int LifeBefore);

public static class SkillCombat
{
    // Damage and death callbacks can remove actors from the native map enumerator.
    internal static List<T> NearbySnapshot<T>(Map map, Point3D center, int radius) where T : Mobile
    {
        var targets = new List<T>();
        foreach (var target in map.GetMobilesInRange<T>(center, radius))
            targets.Add(target);
        return targets;
    }

    public static int HolyImpact(PlayerMobile source,Mobile target,int enhanced256,bool bypassResistance)
    {
        if(target is not {Alive:true,Deleted:false} || ClassCombat.Friendly(source,target)){return 0;}
        if(ClassAvoidance.Missile(target)){return 0;}
        source.DoHarmful(target,true);double value;
        if(bypassResistance)
        {
            // Selected Holy species bit: clamp positive resistance to0; preserve negative resistance. Skip MDR/absorb.
            int resist=Math.Min(0,NamedElements.Resistance(source,target,"mag",NamedElements.MagicResistance(target)));
            value=enhanced256/256.0*Math.Clamp(100-resist,0,200)/100;
        }
        else
        {
            double magic=SorceressEffects.Absorb(target,new(0,0,0,0,0,Magic:enhanced256/256.0),source).Magic;
            value=NamedElements.Damage(source,target,magic,"mag",enhance:false);
        }
        int amount=NamedElements.To256(value);int loss=SkillHealth.TypedDamage(source,target,amount,new(0,amount,0,0,0));
        if(target is BaseCreature creature){CreatureHitRecovery.Apply(creature,source,loss);}
        return loss;
    }
    public static int AuraElement(Mobile source,Mobile target,int enhanced256,string element)
    {
        if(element is not ("fire" or "ltng" or "cold" or "mag")){throw new NotSupportedException("Unsupported elemental aura damage: "+element);}
        if(target is not {Alive:true,Deleted:false} || ClassCombat.Friendly(source,target)){return 0;}
        source.DoHarmful(target,true);
        var parts=SorceressEffects.Absorb(target,element=="fire"?new(0,enhanced256/256.0,0,0,0):element=="cold"?new(0,0,enhanced256/256.0,0,0):element=="mag"?new(0,0,0,0,0,Magic:enhanced256/256.0):new(0,0,0,enhanced256/256.0,0),source);
        double value=NamedElements.Damage(source,target,element=="fire"?parts.Fire:element=="cold"?parts.Cold:element=="mag"?parts.Magic:parts.Lightning,element,enhance:false);
        // Source SOFTHIT pulse: no ordinary attack check, block, weapon proc or get-hit request.
        return SkillHealth.Damage(source,target,(int)Math.Clamp(Math.Floor(value*256),0,int.MaxValue),SkillDamageKind.Periodic);
    }
    public static int LightningImpact(PlayerMobile source, Mobile target, int enhanced256)
    {
        if (target is not { Alive: true, Deleted: false } || ClassCombat.Friendly(source, target)) { return 0; }
        if(ClassAvoidance.Missile(target)){return 0;}
        source.DoHarmful(target, true);
        double lightning = SorceressEffects.Absorb(target, new(0, 0, 0, enhanced256 / 256.0, 0), source).Lightning;
        lightning = NamedElements.Damage(source, target, lightning, "ltng", enhance: false);
        int amount=NamedElements.To256(lightning);int loss = SkillHealth.TypedDamage(source,target,amount,new(0,0,0,0,amount));
        if (target is BaseCreature creature) { CreatureHitRecovery.Apply(creature, source, loss); }
        return loss;
    }
    public static int ColdImpact(PlayerMobile source,Mobile target,int enhanced256,int coldFrames)
        =>ColdImpact(source,target,enhanced256,coldFrames,false);
    public static int FreezeImpact(PlayerMobile source,Mobile target,int enhanced256,int freezeFrames)
        =>ColdImpact(source,target,enhanced256,freezeFrames,true);
    private static int ColdImpact(PlayerMobile source,Mobile target,int enhanced256,int coldFrames,bool freeze)
    {
        if (target is not { Alive: true, Deleted: false } || ClassCombat.Friendly(source, target)) { return 0; }
        if(ClassAvoidance.Missile(target)){return 0;}
        source.DoHarmful(target, true);
        double cold = SorceressEffects.Absorb(target, new(0, 0, enhanced256 / 256.0, 0, 0), source).Cold;
        cold = NamedElements.Damage(source, target, cold, "cold", enhance: false);
        // Native damage commits death synchronously. Apply source freeze first
        // so its current hide/shatter/udead state participates in that commit.
        if(freeze){FreezeStates.Apply(source,target,coldFrames,Core.TickCount);}
        int amount=NamedElements.To256(cold);int loss = SkillHealth.TypedDamage(source,target,amount,new(0,0,0,amount,0));
        if (target is BaseCreature creature) { CreatureHitRecovery.Apply(creature, source, loss); }
        if (!freeze && target is { Alive: true, Deleted: false })
        { GearEffects.ApplyChill(target, Core.TickCount, coldFrames * 40 / NecromancerEffects.DifficultyDivisor(target), source); }
        return loss;
    }
    public static int FireImpact(PlayerMobile source, Mobile target, int enhanced256, int? pierceOverride = null, int damageRate = 0)
    {
        int loss = FireFrame(source, target, enhanced256, damageRate, pierceOverride,SkillDamageKind.Direct);
        if (target is BaseCreature creature) { CreatureHitRecovery.Apply(creature, source, loss); }
        return loss;
    }
    public static int FireFrame(PlayerMobile source, Mobile target, int enhanced256, int damageRate = 0, int? pierceOverride = null, SkillDamageKind kind = SkillDamageKind.Periodic)
    {
        if (target is not { Alive: true, Deleted: false } || ClassCombat.Friendly(source, target)) { return 0; }
        if(ClassAvoidance.Missile(target)){return 0;}
        source.DoHarmful(target, true);
        double fire = SorceressEffects.Absorb(target, new(0, enhanced256 / 256.0, 0, 0, 0), source).Fire;
        fire = NamedElements.Damage(source, target, fire, "fire", enhance: false, damageRate: damageRate, pierceOverride: pierceOverride);
        int amount=NamedElements.To256(fire);return SkillHealth.TypedDamage(source,target,amount,new(0,0,amount,0,0),kind);
    }
    public static bool Begin(PlayerMobile owner, CombatAbility ability, Serial selected, Point3D point, long now,
        Func<PlayerMobile, CombatAbility, Serial, Point3D, bool> validTarget,bool requireMana=true,ActionTiming? timing=null)
        =>BeginCore(owner,ability,selected,point,now,validTarget,ClassCombat.Available,requireMana,timing);
    // Internal prepared components may exercise the same windup without
    // publishing a learned handler. Network callers retain Available above.
    internal static bool BeginPrepared(PlayerMobile owner,CombatAbility ability,Serial selected,Point3D point,long now,
        Func<PlayerMobile,CombatAbility,Serial,Point3D,bool> validTarget,Func<PlayerMobile,CombatAbility,bool> eligible,ActionTiming timing,bool requireMana=true)
        =>BeginCore(owner,ability,selected,point,now,validTarget,eligible,requireMana,timing);
    private static bool BeginCore(PlayerMobile owner,CombatAbility ability,Serial selected,Point3D point,long now,
        Func<PlayerMobile,CombatAbility,Serial,Point3D,bool> validTarget,Func<PlayerMobile,CombatAbility,bool> eligible,bool requireMana,ActionTiming? timing)
    {
        if (ClassAbilities.SelfTarget(ability)) { selected = Serial.Zero; point = owner.Location; }
        var session = ClassCombat.For(owner);
        if (!eligible(owner, ability) || !owner.Alive || !AlliedOverlap.Allowed(owner) || owner.Frozen || owner.Paralyzed
            || owner.Spell != null || HitRecovery.Active(owner, now) || session.PendingAbility != CombatAbility.None
            || now - session.NextAction < 0 || !FireGround.Ready(owner, ability) || !validTarget(owner, ability, selected, point)
            || requireMana && !NecromancerEffects.CheckMana(owner, SkillMechanics.CastManaCost256(owner, ability))) { return false; }
        session.Timing = timing??CombatTiming.For(owner, ability);
        session.PendingAbility = ability; session.PendingTarget = selected; session.PendingPoint = point;
        session.ActionOrigin = owner.Location; session.ActionMap = owner.Map;
        session.PendingWeapon = CombatTiming.Equipped(owner)?.Serial ?? Serial.Zero;
        session.NextAction = now + session.Timing.DurationMs; session.EffectAt = now + session.Timing.EffectMs;
        session.Animation = CombatTiming.WeaponAttack(ability)?ClassCombat.AnimationFor(owner,ability,CombatTiming.Equipped(owner)):(byte)16;
        DruidFormInterruption.Capture(owner,now);
        if (point.X != owner.X || point.Y != owner.Y) { owner.Direction = owner.GetDirectionTo(point); }
        owner.RevealingAction(); ClassCombat.SendAnimation(owner, session.Animation, session.Timing.DurationMs);
        owner.Animate(session.Animation, 5, 1, true, false, 0); ClassCombat.SendState(owner, session); return true;
    }
    internal static List<Mobile> Targets(PlayerMobile owner, Point3D center, double radius)=>Targets(owner,owner,center,radius);
    internal static List<Mobile> Targets(Mobile caster,PlayerMobile owner,Point3D center,double radius)
    {
        var targets = new List<Mobile>();
        foreach (var target in caster.Map.GetMobilesInRange<Mobile>(center, (int)Math.Ceiling(radius)))
        {
            double dx = target.X - center.X, dy = target.Y - center.Y;
            if (dx * dx + dy * dy <= radius * radius && Math.Abs(target.Z - center.Z) < 16
                && ClassCombat.IsHostile(owner, target) && caster.Map.LineOfSight(new Point3D(center.X, center.Y, center.Z + 12), new Point3D(target.X, target.Y, target.Z + 12))) { targets.Add(target); }
        }
        targets.Sort((a, b) => a.Serial.CompareTo(b.Serial)); return targets;
    }
    internal static void CopiedArea(PlayerMobile owner,Point3D center,double radius,Action<Mobile> impact)
    {
        foreach(var target in Targets(owner,center,radius))
        {
            // Shared copied-area defense context1/0: no direct-missile
            // return-fire callback or inherited block-reaction request.
            if(target is not{Alive:true,Deleted:false}||ClassAvoidance.Missile(target)){continue;}
            impact(target);
        }
    }
    public static ClassSkillDamage? ResistedDamage(Mobile target, Mobile source, int damage, int physical, int fire, int cold, int poison, int lightning, bool spell, bool weapon,bool ranged=false)
    {
        bool classPlayer=target is PlayerMobile victim && ClassCombat.Enabled(victim) || source is PlayerMobile attacker && ClassCombat.Enabled(attacker);
        if (!classPlayer && !(target is BaseCreature equipped&&NpcEquipmentCombat.Context(equipped)!=null)
            && !ReviveCombat.Active(source) && !ReviveCombat.Active(target) && !BoundDemonHosts.Active(source) && !BoundDemonHosts.Active(target) && NecromancerEffects.Armor(target) == 0 && NecromancerEffects.Curse(source) == null
            && NecromancerEffects.Curse(target) == null && target is not (NecromancerMinion or AmazonDecoy or ISourceLifeMaximum)
            && SorceressEffects.Shield(target) == null && SorceressEffects.Armor(target) == null
            && !PaladinResistance.Active(target) && !PaladinThorns.Active(target) && !PaladinConviction.Managed(target)
            && !HexPurgeReactionProposal.ManagedPrepared(target)
            && (!weapon || SorceressEffects.Enchantment(source) == null && !PaladinElements.WeaponActive(source) && PaladinAuras.NativeWeaponMultiplier(source,true)==1)) { return null; }
        double physicalBase=damage*physical/100.0+(weapon&&damage>0?BoundDemonHosts.FlatDamage(source):0);
        var ward=PsychicWardReactionProposal.Capture(source,target,NamedElements.To256(physicalBase),weapon&&!ranged,weapon);
        var spectral=BoundDemonUpgrades.Capture(source,target,weapon,ranged,damage);
        var packet=SpectralHit.Direct(new(physicalBase * PaladinAuras.NativeWeaponMultiplier(source,weapon),
            damage * fire / 100.0 + (weapon ? SorceressEffects.EnchantFire(source, Utility.RandomDouble()) + PaladinElements.WeaponForHit(source,"fire",Utility.RandomDouble(),source.Weapon is BaseRanged) : 0),
            damage * cold / 100.0 + (weapon?PaladinElements.WeaponForHit(source,"cold",Utility.RandomDouble(),source.Weapon is BaseRanged):0), damage * lightning / 100.0 + (weapon?PaladinElements.WeaponForHit(source,"ltng",Utility.RandomDouble(),source.Weapon is BaseRanged):0), damage * poison / 100.0, Magic: weapon?HexBane.WeaponMagic(source):0),spectral?.Roll);
        var parts=Mitigate(source,target,packet,spell);BoundDemonUpgrades.PrepareDelivery(spectral,parts);
        return new ClassSkillDamage((int)Math.Max(0, parts.Total), (int)Math.Max(0, parts.Physical))
            {Total256=NamedElements.To256(parts.Total),Physical256=NamedElements.To256(parts.Physical),WeaponContext=ward};
    }
    // Native armor-ignore bypasses resistance,not finite physical shields.
    // Leave all pre-existing unshielded damage routes untouched.
    internal static ClassSkillDamage? UnresistedDamage(Mobile target,Mobile source,int damage,int physical,bool weapon,bool ranged)
        =>UnresistedDamageCore(target,source,damage,physical,weapon,ranged,null);
    internal static ClassSkillDamage? UnresistedTypedDamage(Mobile target,Mobile source,ClassUnresistedPacket packet)
    {
        bool energy=SorceressEffects.Shield(target)!=null;
        if(!energy&&DruidCycloneArmor.State(target)==null){return null;}
        // Refuse unclassified native direct/remainder damage before spending
        // mana or any pool. It is not a D2 magic or drain field.
        if(packet.Damage<0||packet.Direct!=0||packet.Physical<0||packet.Fire<0||packet.Cold<0||packet.Poison<0||packet.Lightning<0
            ||(long)packet.Physical+packet.Fire+packet.Cold+packet.Poison+packet.Lightning!=100)
        {throw new NotSupportedException("Unclassified native armor-ignore channel projection");}
        if(energy&&PsychicWard.State(target)!=null)
        {throw new NotSupportedException("Psychic Ward/Energy Shield priority remains unverified");}
        var raw=new GearDamage(packet.Damage*(packet.Physical/100.0),packet.Damage*(packet.Fire/100.0),
            packet.Damage*(packet.Cold/100.0),packet.Damage*(packet.Lightning/100.0),packet.Damage*(packet.Poison/100.0));
        return UnresistedDamageCore(target,source,packet.Damage,packet.Physical,packet.Weapon,packet.Ranged,raw);
    }
    private static ClassSkillDamage? UnresistedDamageCore(Mobile target,Mobile source,int damage,int physical,bool weapon,bool ranged,GearDamage? typed)
    {
        bool boundWeapon=weapon&&damage>0&&BoundDemonHosts.Active(source);
        if(typed==null&&!boundWeapon&&NecromancerEffects.Armor(target)==0&&PsychicWard.State(target)==null&&target is not WrongEncounter { HasWard: true }&&!HexPurgeReactionProposal.ManagedPrepared(target)&&!BloodOathDamageProposal.ManagedPrepared(target)){return null;}
        if(damage<0||physical is <0 or >100){throw new NotSupportedException("Unsupported Ward native armor-ignore packet");}
        double physicalBase=damage*physical/100.0;int originalPhysical=NamedElements.To256(physicalBase);
        int raw=boundWeapon?NamedElements.To256((physicalBase+BoundDemonHosts.FlatDamage(source))*PaladinAuras.NativeWeaponMultiplier(source,true)):originalPhysical;
        var ward=PsychicWardReactionProposal.Capture(source,target,raw,weapon&&!ranged,weapon);
        var parts = typed is { } channels
            ? DefensiveArmors.Absorb(target, channels with { Physical = raw / 256.0 }, source, melee: weapon && !ranged)
            : new GearDamage(PsychicWard.AbsorbPhysical(target, NecromancerEffects.AbsorbPhysical(target, raw / 256.0)), 0, 0, 0, 0);
        if (typed == null && target is WrongEncounter { HasWard: true } merchant)
            parts = parts with { Physical = merchant.AbsorbWard(parts.Physical, source, weapon && !ranged) };
        int remaining=NamedElements.To256(parts.Physical);
        var spectral=BoundDemonUpgrades.Capture(source,target,weapon,ranged,damage);
        var added=SpectralHit.Direct(default,spectral?.Roll);
        long baseTotal=typed!=null?NamedElements.To256(parts.Total):(long)NamedElements.To256(damage)-originalPhysical+remaining;
        int total=(int)Math.Clamp(baseTotal+NamedElements.To256(added.Total),0,int.MaxValue);
        BoundDemonUpgrades.PrepareDelivery(spectral,new(total/256.0,0,0,0,0));
        return new(total/256,remaining/256){Total256=total,Physical256=remaining,WeaponContext=ward};
    }
    private static GearDamage Mitigate(Mobile source, Mobile target, GearDamage damage, bool spell,bool enhanceBase=true)
    {
        double added = spell && source is PlayerMobile caster ? damage.Total * CombatPotions.Bonus(caster, "magical-penetration") / 100.0 : 0;
        if(!enhanceBase)
        {
            return MitigatePrepared(source,target,damage with
            {
                Fire=damage.Fire+NamedElements.Enhance(source,added,"fire"),
                Cold=damage.Cold+NamedElements.Enhance(source,added,"cold"),
                Lightning=damage.Lightning+NamedElements.Enhance(source,added,"ltng"),
                Poison=damage.Poison+NamedElements.Enhance(source,added,"pois")
            });
        }
        var raw = damage with
        {
            Physical = NamedElements.Enhance(source, damage.Physical, "physical"),
            Fire = NamedElements.Enhance(source, damage.Fire + added, "fire"),
            Cold = NamedElements.Enhance(source, damage.Cold + added, "cold"),
            Lightning = NamedElements.Enhance(source, damage.Lightning + added, "ltng"),
            Poison = NamedElements.Enhance(source, damage.Poison + added, "pois"),
            Magic = NamedElements.Enhance(source, damage.Magic, "mag")
        };
        return MitigatePrepared(source,target,raw);
    }
    internal static GearDamage MitigatePrepared(Mobile source,Mobile target,GearDamage damage,int damageRate=0)
    {
        var parts=MitigatePrepared(source,target,damage,out int healing256,damageRate);
        if(healing256>0){SkillHealth.Heal(target,healing256);}
        return parts;
    }
    internal static GearDamage MitigatePrepared(Mobile source,Mobile target,GearDamage damage,out int absorbed256,int damageRate=0,Func<string,int?> pierceOverride=null,Func<string,int> skillResistanceDelta=null,Func<string,int> skillResistanceCut=null, bool melee = false)
    {
        var raw = DefensiveArmors.Absorb(target, damage, source, melee);
        long healing256=0;
        double Channel(double value,string element)
        {
            var result=NamedElements.Resolve256(source,target,NamedElements.To256(value),element,enhance:false,damageRate:damageRate,pierceOverride:pierceOverride?.Invoke(element),skillResistanceDelta:skillResistanceDelta?.Invoke(element)??0,skillResistanceCut:skillResistanceCut?.Invoke(element)??0);
            healing256+=result.Absorbed256;return result.Damage256/256.0;
        }
        var parts=raw with
        {
            Physical=Channel(raw.Physical,"physical"),
            Fire=Channel(raw.Fire,"fire"),Cold=Channel(raw.Cold,"cold"),Lightning=Channel(raw.Lightning,"ltng"),
            Poison=Channel(raw.Poison,"pois"),Magic=Channel(raw.Magic,"mag")
        };
        absorbed256=(int)Math.Min(healing256,int.MaxValue);
        return parts;
    }
    public static int Hit(Mobile owner, Mobile target, double damage, string element, bool recover = true,bool missileDefense=false)
    {
        if(owner==null || target is not{Alive:true,Deleted:false} || ClassCombat.Friendly(owner,target)){return 0;}
        if(missileDefense && ClassAvoidance.Missile(target)){return 0;}
        return HitParts(owner, target,
        element switch
        {
            "physical" => new(damage, 0, 0, 0, 0), "fire" => new(0, damage, 0, 0, 0),
            "cold" => new(0, 0, damage, 0, 0), "ltng" => new(0, 0, 0, damage, 0),
            _ => new(0, 0, 0, 0, 0, Magic: damage)
        }, recover, spell: recover && element != "physical");
    }
    public static int HitParts(Mobile source, Mobile target, GearDamage damage, bool recover, bool weapon = false, bool ranged = false, bool spell = false,bool enhanceBase=true)
        => ResolveHitParts(source, target, damage, recover, weapon, ranged, spell,enhanceBase).LifeLost;
    public static SkillHitResult ResolveHitParts(Mobile source, Mobile target, GearDamage damage, bool recover,
        bool weapon = false, bool ranged = false, bool spell = false,bool enhanceBase=true,bool addWeaponElements=true,int sourceColdFrames=0,int sourceFreezeFrames=0)
    {
        if (source == null || target is not { Alive: true, Deleted: false } || ClassCombat.Friendly(source, target)) { return default; }
        if (ranged) { SorceressEffects.MissileHit(source, target, "arrow"); }
        if (weapon)
        {
            damage=damage with{Physical=damage.Physical*PaladinAuras.NativeWeaponMultiplier(source,true)};
            if(addWeaponElements){damage=damage with{Fire=damage.Fire+SorceressEffects.EnchantFire(source,Utility.RandomDouble())+PaladinElements.WeaponForHit(source,"fire",Utility.RandomDouble(),ranged),Cold=damage.Cold+PaladinElements.WeaponForHit(source,"cold",Utility.RandomDouble(),ranged),Lightning=damage.Lightning+PaladinElements.WeaponForHit(source,"ltng",Utility.RandomDouble(),ranged),Magic=damage.Magic+HexBane.WeaponMagic(source)};}
        }
        var ward=PsychicWardReactionProposal.Capture(source,target,NamedElements.To256(damage.Physical),weapon&&!ranged,weapon);
        var parts = Mitigate(source, target, damage with { Poison = 0 }, spell,enhanceBase);
        double physical = parts.Physical, total = parts.Total;
        int before = target.Hits;
        source.DoHarmful(target, true);
        var afterDamage = weapon ? PreparedWeaponEvents.BeforeReturn(source,target,NamedElements.To256(physical),ranged,ward:ward) : null;
        if(weapon&&damage.Cold>0&&sourceColdFrames>0){ColdStates.Apply(source,target,sourceColdFrames,Core.TickCount);}
        if(sourceFreezeFrames>0){FreezeStates.Apply(source,target,sourceFreezeFrames,Core.TickCount);}
        if (total > 0) { SkillHealth.TypedDamage(source,target,NamedElements.To256(total),DirectDamageParts.From(parts)); }
        afterDamage?.Invoke();
        int loss = Math.Max(0, before - target.Hits);
        if (recover && target is BaseCreature creature) { CreatureHitRecovery.Apply(creature, source, loss, weapon); }
        if (weapon) { NecromancerEffects.WeaponHit(source, target, Math.Min(loss, (int)physical), ranged,lifeTap:false,ironMaiden:false,frozenArmor:false); }
        return new(loss, (int)Math.Clamp(physical, 0, int.MaxValue), before);
    }
}

public abstract class SkillField(PlayerMobile owner, int frames, DiabloClass characterClass)
    {
        protected readonly PlayerMobile Owner = owner;
        protected readonly Map Map = owner.Map;
        private readonly long _deadline = Core.TickCount + frames * 40;
        private TimerExecutionToken _timer;
        internal bool Active => !Owner.Deleted && Owner.Alive && Owner.Map == Map && Map != Map.Internal
            && ClassCreation.Profiles.TryGet(Owner.Serial, out var profile) && profile.Class == characterClass
            && Core.TickCount - _deadline < 0;
        protected abstract void Step();
        public void Start() => Timer.StartTimer(TimeSpan.Zero, TimeSpan.FromMilliseconds(40), Tick, out _timer);
        private void Tick()
        {
            if (Owner.Deleted || !Owner.Alive || Owner.Map != Map || Map == Map.Internal
                || !ClassCreation.Profiles.TryGet(Owner.Serial, out var profile) || profile.Class != characterClass
                || Core.TickCount - _deadline >= 0) { _timer.Cancel(); return; }
            Step();
        }
        protected void Stop() => _timer.Cancel();
    }
