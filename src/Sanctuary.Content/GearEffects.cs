// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

public readonly record struct GearDamage(double Physical, double Fire, double Cold, double Lightning, double Poison, int PoisonMs = 3000, int ColdMs = 2000, double Magic = 0)
{
    public WeaponPoisonRoll SourcePoison{get;init;}
    internal double ImpactPoison { get; init; }
    public double Total => Physical + Fire + Cold + Lightning + Poison + Magic;
}

public readonly record struct PreparedWeaponImpact(GearDamage Damage,GearDamage Parts,int Absorbed256,int? LifeDamage256=null)
{
    public int SourceStunFrames{get;init;}
    internal PreparedPoison? AllocatedPoison{get;init;}
    internal int ElementalLeech256 { get; init; }
}

public static class GearEffects
{
    public static void Configure()
    {
        ClassGearHooks.MovementDelay = (mobile, seconds) => SigilLethargy.MovementDelay(mobile,seconds)??GrimWardCurseTransport.MovementDelay(mobile,seconds)
            ?? SourceTerror.MovementDelay(mobile,PaladinVigor.MovementDelay(mobile,seconds)) * 100 / (100 - MovementSlow(mobile));
        ClassGearHooks.AttackDelay = (mobile, delay) => TimeSpan.FromTicks(delay.Ticks * 100 / Math.Clamp(100 + (mobile is BaseCreature?PaladinOffense.AttackRate(mobile):0)+BoundDemonHosts.AttackSpeed(mobile)+(BoundDemonHosts.Active(mobile)?EngorgeEffects.AttackSpeed(mobile):0) - AttackSlow(mobile),15,175));
    }
    [CallPriority(100)]
    public static void Initialize()
    {
        var hits = Mobile.HitsRegenRateHandler;
        Mobile.HitsRegenRateHandler = mobile => RegenerationRate(mobile, hits?.Invoke(mobile) ?? Mobile.DefaultHitsRate, "life-per-five");
        var mana = Mobile.ManaRegenRateHandler;
        Mobile.ManaRegenRateHandler = mobile => RegenerationRate(mobile, mana?.Invoke(mobile) ?? Mobile.DefaultManaRate, "mana-per-five");
        var stamina = Mobile.StamRegenRateHandler;
        Mobile.StamRegenRateHandler = mobile =>
        {
            var baseline = stamina?.Invoke(mobile) ?? Mobile.DefaultStamRate;
            if (mobile is PlayerMobile player && ClassCombat.Enabled(player))
                return baseline;

            int bonus = PaladinVigor.RecoveryPercent(mobile);
            return mobile.Alive && bonus!=0 ? TimeSpan.FromTicks(Math.Max(1,baseline.Ticks*100/Math.Max(1,100+bonus))):baseline;
        };
    }
    public static TimeSpan RegenerationRate(Mobile mobile, TimeSpan baseline, string code)
    {
        if (mobile is not PlayerMobile player || !ClassCombat.Enabled(player) || !player.Alive
            || !(code == "life-per-five" ? player.CanRegenHits : player.CanRegenMana) || baseline.Ticks <= 0) { return baseline; }
        double perSecond = 1 / baseline.TotalSeconds;
        if (code == "life-per-five") { perSecond += ClassGear.Bonus(player, "replenish-life") * 25.0 / 256; }
        else { perSecond *= (100 + Math.Max(0, ClassGear.Bonus(player, "mana-regen%") + SorceressCombat.Passive(player, CombatAbility.Warmth) + PaladinAuras.ManaRecoveryPercent(player))) / 100.0; }
        perSecond += ClassGear.Material(player, code) / 5.0;
        return TimeSpan.FromTicks(Math.Max(1, (long)(TimeSpan.TicksPerSecond / perSecond)));
    }
    public static int ChillPercent(Mobile mobile) => ChillPercent(mobile, Core.TickCount);
    public static int ChillPercent(Mobile mobile, long now)
    {
        int cold=ItemDurationDefenses.CannotFreeze(mobile)?0:TimedEffects.Chill(mobile,TimedEffects.TimeAt(now));
        int elite=EliteAuras.Slow(mobile);return elite>0?Math.Max(cold,elite):cold;
    }
    internal static int MovementSlowTotal(Mobile mobile) => ChillPercent(mobile) + NpcUoCombat.Slow(mobile)
        + TimedEffects.Slow(mobile, TimedEffects.Now) + NecromancerEffects.Slow(mobile) + PaladinHolyFreeze.VelocitySlow(mobile) + ImpaleSlow.Velocity(mobile) - GrimWardCurseTransport.Velocity(mobile)-SigilLethargy.Velocity(mobile);
    public static int MovementSlow(Mobile mobile) => Math.Clamp(MovementSlowTotal(mobile), -100, 75);
    // Player source-rate consumers add haste/WSM before their final rate clamp.
    // Keep the bounded projection for native NPC delay divisors.
    internal static int AttackSlowTotal(Mobile mobile) => ChillPercent(mobile) + NpcUoCombat.Slow(mobile)
        + TimedEffects.SlowAttack(mobile, TimedEffects.Now) + NecromancerEffects.Slow(mobile) + PaladinHolyFreeze.AttackSlow(mobile) + ImpaleSlow.Attack(mobile) - GrimWardCurseTransport.Attack(mobile)-SigilLethargy.Attack(mobile)-SigilRancorPrimary.AttackRate(mobile);
    public static int AttackSlow(Mobile mobile) => Math.Clamp(AttackSlowTotal(mobile), -100, 85);
    public static bool ApplyChill(Mobile target, long now, int durationMs = 2000, Mobile attacker = null)
    {
        if(target is BaseCreature && ItemDurationDefenses.HasDurationEquipment(target))
        {return ColdStates.Apply(attacker,target,Math.Max(0,durationMs/40),now);}
        if (target.Deleted || !target.Alive || DruidSpiritWolfBody.ObservedChillImmune(target) || NamedElements.Resistance(attacker, target, "cold", target.ColdResistance) >= 100) { return false; }
        if (ItemDurationDefenses.CannotFreeze(target)) { return false; }
        if (ItemDurationDefenses.HalfFreeze(target)) { durationMs /= 2; }
        int effect = 50;
        if (target is BaseCreature creature)
        {
            var row = CreatureProfiles.For(creature);
            if (row.Traits.ChillEffectiveness is { } percent) { effect = percent; }
            else if (row.SourceStats.TryGetValue("coldeffect", out var value) && int.TryParse(value, out int source))
            { effect = Math.Abs(source); }
        }
        effect = Math.Clamp(effect, 0, 50);
        int resistance = NamedElements.Resistance(attacker, target, "cold", target.ColdResistance);
        int duration = durationMs * Math.Clamp(100 - resistance, 0, 200) / 100;
        if (effect == 0 || duration == 0) { return false; }
        TimedEffects.Chill(target, effect, duration, TimedEffects.TimeAt(now));
        target.FixedEffect(0x374A, 10, 15, 0x480, 0);
        return true;
    }
    public static bool ApplyPoison(Mobile source, Mobile target, double total, long now, int durationMs = 3000,bool enhance=true)
        =>ApplyCreditedPoison(source,source,target,total,now,durationMs,null,enhance);
    internal static bool ApplyCreditedPoison(Mobile source,Mobile credit,Mobile target,double total,long now,int durationMs,int? pierceOverride,bool enhance)
    {
        total = NamedElements.Damage(source, target, total, "pois",enhance:enhance,pierceOverride:pierceOverride);
        if (target is PlayerMobile player)
        {
            int reduction = Math.Clamp(ClassGear.Bonus(player, "res-pois-len"), 0, 75);
            durationMs = durationMs * (100 - reduction) / 100;
            total *= (100 - reduction) / 100.0;
        }
        else if (target is BaseCreature && ItemDurationDefenses.HasDurationEquipment(target))
        {
            // Aggregate producers retain their existing rate projection. Apply
            // the NPC duration lane through the same source helper as packets.
            int length=PoisonPackets.Mitigate(256,Math.Max(0,durationMs/40),false,0,ItemDurationDefenses.PoisonLength(target),pierceOverride??NamedElements.PoisonPierce(source),0,0).Frames*40;
            total=durationMs>0?total*length/durationMs:0;durationMs=length;
        }
        if (total <= 0 || durationMs <= 0 || target.Deleted || !target.Alive || target.Blessed) { return false; }
        if (!TimedEffects.Poison(credit, target, total, durationMs, TimedEffects.TimeAt(now))) { return false; }
        target.FixedEffect(0x374A, 10, 15, 0x3F, 0);
        return true;
    }
    public static void Tick(long now) => TimedEffects.Tick(TimedEffects.TimeAt(now));
    public static void Clear(Mobile mobile) => TimedEffects.ClearGear(mobile);
    public static GearDamage Damage(PlayerMobile player,double roll,Mobile target=null,int? skillPhysicalPercent=null,Func<int,int> physicalRoll=null,Func<int,int> poisonRoll=null,Func<WeaponPoisonRoll> poisonFactory=null)
    {
        var result=OrdinaryDamage(player,roll,target,skillPhysicalPercent,physicalRoll);
        if(poisonFactory!=null)
        {
            var prepared=poisonFactory()??throw new InvalidOperationException("Missing prepared weapon poison");
            return result with{Poison=prepared.Total,PoisonMs=prepared.Frames*40,SourcePoison=prepared};
        }
        if(Venoms.State(player) is not{} venom){return result;}
        int EndPoint(int span)=>Math.Clamp((int)(Math.Clamp(roll,0,1)*Math.Max(0,span-1)),0,Math.Max(0,span-1));
        var poison=WeaponPoisonPackets.Capture(player,CombatTiming.Equipped(player),venom,poisonRoll??EndPoint);
        return result with{Poison=poison.Total,PoisonMs=poison.Frames*40,SourcePoison=poison};
    }
    private static int SpeciesDamageBonus(PlayerMobile player,Mobile target)
        =>GemCombat.Undead(target)?ClassGear.Bonus(player,"dmg-undead%")+PaladinSanctuary.DamagePercent(player,target)
            :NamedCombat.Demon(target)?ClassGear.Bonus(player,"dmg-demon%"):0;
    internal static (int Min,int Max) PhysicalRange256(PlayerMobile player,Mobile target,int skillPercent)
        =>ClassStats.SkillPhysicalRange256(player,skillPercent,SpeciesDamageBonus(player,target));
    private static GearDamage OrdinaryDamage(PlayerMobile player, double roll, Mobile target = null,int? skillPhysicalPercent=null,Func<int,int> physicalRoll=null)
    {
        roll = Math.Clamp(roll, 0, 1);
        var weapon = CombatTiming.Equipped(player);
        int targetBonus=SpeciesDamageBonus(player,target);
        var physical = ClassStats.PhysicalDamageRange(player,targetBonus);
        double value = physical.Min + (physical.Max - physical.Min) * roll;
        if(skillPhysicalPercent is{} skillPercent)
        {
            var range=ClassStats.SkillPhysicalRange256(player,skillPercent,targetBonus);
            int span=Math.Max(1,range.Max-range.Min);
            int rolled=(physicalRoll??Utility.Random)(span);
            value=(range.Min+Math.Clamp(rolled,0,span-1))/256.0+CombatPotions.Bonus(player,"deep-wounds");
        }
        if (weapon == null || ClassGear.CombatBase(weapon) is not { } basis)
        {
            var unarmed = NamedGear.Poison(player, roll);
            int duration = unarmed.Count == 0 ? 3000 : unarmed.Length / unarmed.Count;
            return new(value, NamedGear.Elemental(player, "fire", roll) + SorceressEffects.EnchantFire(player, roll) + PaladinElements.Weapon(player,"fire",roll), NamedGear.Elemental(player, "cold", roll) + PaladinElements.Weapon(player,"cold",roll),
                NamedGear.Elemental(player, "lightning", roll) + PaladinElements.Weapon(player,"ltng",roll), unarmed.Rate * duration, duration, NamedGear.ColdDuration(player), NamedGear.Elemental(player, "magic", roll));
        }
        var (min, max) = ClassGear.BaseDamage(weapon, basis);
        double physicalReference = (min + (max - min) * roll) * Math.Max(10, 100 + ClassStats.PhysicalDamageBonus(player, weapon)+(skillPhysicalPercent??0)) / 10000.0;
        double reference = (min + (max - min) * roll) * Math.Max(0, 100 + ClassStats.DamageBonus(player, weapon) - CombatAuras.DamagePercent(player)) / 10000.0;
        var poison = GemCombat.PoisonCombined(weapon, reference * ClassGear.Material(weapon, "damage-poison"), NamedGear.Poison(player, roll));
        double cold = reference * ClassGear.Material(weapon, "damage-cold");
        int coldMs = (cold > 0 ? 2000 : 0) + GemCombat.Duration(weapon, "cold-damage") + NamedGear.ColdDuration(player);
        return new(value + physicalReference * ClassGear.Material(weapon, "damage-physical"),
            reference * ClassGear.Material(weapon, "damage-fire") + GemCombat.Value(weapon, "fire-damage", roll) + NamedGear.Elemental(player, "fire", roll) + SorceressEffects.EnchantFire(player, roll) + PaladinElements.Weapon(player,"fire",roll),
            cold + GemCombat.Value(weapon, "cold-damage", roll) + NamedGear.Elemental(player, "cold", roll) + PaladinElements.Weapon(player,"cold",roll),
            reference * ClassGear.Material(weapon, "damage-lightning") + GemCombat.Value(weapon, "lightning-damage", roll) + NamedGear.Elemental(player, "lightning", roll) + PaladinElements.Weapon(player,"ltng",roll),
            poison.Total, poison.Duration, coldMs, NamedGear.Elemental(player, "magic", roll)+HexBane.WeaponMagic(player,roll));
    }
    private static double WeaponElement(PlayerMobile player,double total,string element,double roll,bool ranged)
    {
        double aura=ranged?PaladinElements.Weapon(player,element,roll):0;
        double enhanced=NamedElements.Enhance(player,total-aura,element)+aura;
        return enhanced;
    }
    internal static PreparedWeaponImpact PrepareWeaponImpact(PlayerMobile player,Mobile target,double roll,Random effects,GearDamage damage,GearDamage? skillElements=null,int physicalToMagicPercent=0,bool? projectileCritical=null,int physicalToFirePercent=0,Func<GearDamage> skillElementsFactory=null,Func<int,int> physicalAfterCritical=null,bool leechSkillElements=false,int procBonus=0)
    {
        if(skillElementsFactory!=null&&skillElements.HasValue){throw new ArgumentException("Use one skill-element provider");}
        bool ranged=NamedCombat.Ranged(player);
        double rawPhysical=damage.Physical*(projectileCritical is{} critical?(critical?2:1):NamedCombat.Deadly(player,effects,procBonus));
        // Skill elements already include their source percentage/mastery rounding.
        // Ordinary weapon hits must also reach Energy Shield before resistance.
        double convertedMagic=0,convertedFire=0;
        if(physicalToMagicPercent>0 && physicalToFirePercent>0){throw new NotSupportedException("Simultaneous weapon conversion families are unmapped");}
        if(physicalToMagicPercent>0)
        {
            var split=BarbarianConcentrate.Split(NamedElements.To256(rawPhysical),physicalToMagicPercent);
            rawPhysical=split.Physical256/256.0;convertedMagic=split.Magic256/256.0;
        }
        if(physicalToFirePercent>0)
        {
            var split=WeaponMissileDamage.ConvertPhysical(NamedElements.To256(rawPhysical),physicalToFirePercent);
            rawPhysical=split.Physical256/256.0;convertedFire=split.Magic256/256.0;
        }
        // Fire Claws rolls its skill element after weapon critical, before mitigation.
        var extra=skillElementsFactory?.Invoke()??skillElements.GetValueOrDefault();
        if(physicalAfterCritical!=null){rawPhysical=physicalAfterCritical(NamedElements.To256(rawPhysical))/256.0;}
        var rawParts = new GearDamage(NamedElements.Enhance(player,rawPhysical,"physical"),
            WeaponElement(player,damage.Fire,"fire",roll,ranged)+extra.Fire+convertedFire,
            WeaponElement(player,damage.Cold,"cold",roll,ranged)+extra.Cold,
            WeaponElement(player,damage.Lightning,"ltng",roll,ranged)+extra.Lightning,0,
            Magic:NamedElements.Enhance(player,damage.Magic,"mag")+convertedMagic);
        rawParts = QuiverEquipment.Convert(rawParts, QuiverEquipment.Element(player));
        rawParts = rawParts with { Poison = rawParts.ImpactPoison };
        var parts = SkillCombat.MitigatePrepared(player,target,rawParts,out int absorbed256, melee: !ranged);
        damage=damage with{Cold=damage.Cold+extra.Cold,ColdMs=damage.ColdMs+extra.ColdMs};
        double Share(double landed, double raw, double skill) => raw > 0 ? landed * Math.Clamp(skill / raw, 0, 1) : 0;
        int elementalLeech = leechSkillElements ? NamedElements.To256(
            Share(parts.Fire, rawParts.Fire, extra.Fire) + Share(parts.Cold, rawParts.Cold, extra.Cold)
            + Share(parts.Lightning, rawParts.Lightning, extra.Lightning)) : 0;
        return new(damage,parts,absorbed256){SourceStunFrames=DruidAttackCharges.StunFrames(player), ElementalLeech256=elementalLeech};
    }
    public static int Strike(PlayerMobile player, Mobile target, double roll, Random effects = null, bool wearWeapon = true,GearDamage? skillElements=null,
        int? skillPhysicalPercent=null,Func<int,int> physicalRoll=null,Func<int,bool> beforeCommit=null,bool skillKnockback=false,GearDamage? preparedDamage=null,PreparedWeaponImpact? preparedImpact=null,bool? projectileCritical=null,PlayerWeaponDrain? sourceDrain=null,bool softHit=false,int? sourceColdFrames=null,int sourceFreezeFrames=0)
    {
        effects ??= Random.Shared;
        var weapon = CombatTiming.Equipped(player);
        bool ranged = NamedCombat.Ranged(player);
        var packet=preparedImpact??PrepareWeaponImpact(player,target,roll,effects,preparedDamage??Damage(player,roll,target,skillPhysicalPercent,physicalRoll,Utility.Random),skillElements,projectileCritical:projectileCritical);
        var damage=packet.Damage;var parts=packet.Parts;int absorbed256=packet.Absorbed256;
        double physical=parts.Physical,total=packet.LifeDamage256 is{} stored?stored/256.0:parts.Total;
        if(beforeCommit!=null && !beforeCommit(NamedElements.To256(physical))){return 0;}
        int before = target.Hits; var impact = target.Location; var impactMap = target.Map;
        NamedCombat.Crushing(player, target, ranged, effects);
        var drain=sourceDrain??WeaponLeech.Capture(player);
        PreparedWeaponEvents.BeforeReturn(player,target,NamedElements.To256(physical),ranged,absorbed256,
            target is BaseCreature victim?clipped=>WeaponLeech.Apply(player,victim,checked(clipped + packet.ElementalLeech256),drain):null);
        if(sourceColdFrames is{} coldFrames){ColdStates.Apply(player,target,coldFrames,Core.TickCount);FreezeStates.Apply(player,target,sourceFreezeFrames,Core.TickCount);}
        int normalBefore = target.Hits;
        if (total > 0 && target.Alive && !target.Deleted)
        {
            int life256=NamedElements.To256(total),parts256=NamedElements.To256(parts.Total);
            var direct=DirectDamageParts.From(parts);
            // An override may add its explicitly prepared poison tick. Never
            // infer an element for an unexplained or truncated life budget.
            bool known=packet.LifeDamage256 is null || packet.LifeDamage256==parts256
                || packet.AllocatedPoison is{Rate256:>=0} poison && (long)parts256+poison.Rate256==packet.LifeDamage256;
            if(known&&direct.Total<=life256){SkillHealth.TypedDamage(player,target,life256,direct);}
            else{SkillHealth.Damage(player,target,life256);}
            if (target is BaseCreature creature)
            {
                int reactionDamage=Math.Max(0,before-target.Hits);
                // SOFTHIT suppresses the recovery reaction, preserving the
                // existing elite damage callback independently of that pose.
                if(softHit){EliteCombat.OnStruck(creature,player,reactionDamage);}
                else{CreatureHitRecovery.Apply(creature,player,reactionDamage,true);}
            }
            CombatDamage.Finish(target, player);
        }
        if(target is BaseCreature{Alive:true,Deleted:false} stunned&&packet.SourceStunFrames>0){CombatStuns.Apply(stunned,packet.SourceStunFrames);}
        if (target.Alive && !target.Deleted)
        {
            if (damage.Cold > 0 && sourceColdFrames==null) { ApplyChill(target, Core.TickCount, damage.ColdMs, player); }
            if(damage.Poison>0){if(packet.AllocatedPoison is{} allocated){allocated.Commit(player,target,TimedEffects.Now);}else if(damage.SourcePoison is{} poison){poison.Commit(player,target,TimedEffects.Now);}else{ApplyPoison(player,target,damage.Poison,Core.TickCount,damage.PoisonMs);}}
        }
        int loss = Math.Max(0, before - target.Hits);
        if (loss > 0 && impactMap != null && impactMap != Map.Internal && ClassGear.Bonus(player, "bloody") > 0)
        { new Blood().MoveToWorld(impact, impactMap); }
        if(sourceDrain==null && target is not BaseCreature){GemCombat.Leech(player,target,Math.Min(Math.Max(0,normalBefore-target.Hits),(int)Math.Floor(physical)));}
        NecromancerEffects.WeaponHit(player, target, Math.Min(loss, (int)physical), ranged,lifeTap:false,ironMaiden:false,frozenArmor:false);
        NamedCombat.AfterStrike(player, target, ranged, effects,skipKnockback:skillKnockback);
        GemCombat.WeaponHit(player, target, loss, ranged);
        if (wearWeapon && weapon != null) { weapon.WearOnHit(player, target); }
        return Math.Max(0, before - target.Hits);
    }
    public static void WearArmor(PlayerMobile player, BaseWeapon weapon, int damage)
    {
        double chance = Utility.RandomDouble();
        var item = chance switch
        {
            < .07 => player.NeckArmor, < .14 => player.HandArmor, < .28 => player.ArmsArmor,
            < .43 => player.HeadArmor, < .65 => player.LegsArmor, _ => player.ChestArmor
        };
        switch (item)
        {
            case BaseArmor armor: armor.OnHit(weapon, damage); break;
            case BaseClothing clothing: clothing.OnHit(weapon, damage); break;
        }
    }
}
