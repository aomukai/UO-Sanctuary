// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Server;
using Server.Mobiles;

namespace Sanctuary;

public sealed record BattleOrdersState(uint Recipient,uint Creator,uint Supplier,int Rank,int Percent,DateTime UntilUtc);
public sealed record NpcResourceMaximums(int Life256,int Mana256,int Stamina256);
public sealed record OrdersResources(uint Recipient,int LifeMaximum,int ManaMaximum,int StaminaMaximum,int StaminaFraction=0,int? Regeneration256=null,int? RegenerationLifeMaximum256=null,NpcResourceMaximums NpcMaximums=null);
public sealed record OrdersSave(BattleOrdersState[] States,OrdersResources[] Resources);
public sealed class OrdersProfiles:GenericPersistence
{
    public OrdersProfiles():base("SanctuaryBattleOrders",141){}
    public override void Serialize(IGenericWriter writer){writer.Write(0);writer.Write(JsonSerializer.Serialize(BattleOrders.Snapshot()));}
    public override void Deserialize(IGenericReader reader)
    {
        if(reader.ReadInt()!=0){throw new InvalidDataException("Unknown Battle Orders version");}
        BattleOrders.Restore(JsonSerializer.Deserialize<OrdersSave>(reader.ReadString()));
    }
    public override void PostDeserialize()=>BattleOrders.AfterLoad();
}
public static class BattleOrders
{
    internal readonly record struct Pools(int LifeMax,int ManaMax,int StaminaMax,int Life256,int Mana256,int Stamina256)
    {internal int ExactLifeMaximum256{get;init;}internal int ExactManaMaximum256{get;init;}internal int ExactStaminaMaximum256{get;init;}internal int RegenerationLifeMaximum256{get;init;}}
    private static readonly Dictionary<uint,BattleOrdersState> _states=new();
    private static readonly Dictionary<uint,OrdersResources> _resources=new();
    private static readonly List<uint> _keys=new();
    public static OrdersProfiles Profiles{get;private set;}
    public static void Configure()
    {
        Profiles=new();
        ClassCombatHooks.CreatureResourceMaximum=CreatureMaximum;
    }
    private sealed class NativeLifeQuery(BaseCreature actor)
    {internal readonly BaseCreature Actor=actor;internal int? Basis;}
    private static NativeLifeQuery _nativeLifeQuery;
    // Observe the native getter's input, rather than reverse a rounded/capped
    // buffed maximum or temporarily remove live resource effects.
    internal static int NativeLifeBase256(BaseCreature actor)
    {
        if(World.Loading||SkillHealth.SourceMaximum256(actor)!=null||PaladinConversion.Maximum256(actor)!=null
            ||actor.GetStatOffset(StatType.Str)!=0)
        {throw new NotSupportedException("Existing native life context needs a qualified unbuffed baseline");}
        var previous=_nativeLifeQuery;var query=new NativeLifeQuery(actor);int maximum;
        try{_nativeLifeQuery=query;maximum=actor.HitsMax;}finally{_nativeLifeQuery=previous;}
        if(query.Basis is not >0)
        {throw new NotSupportedException("Native life getter did not expose its unbuffed baseline");}
        long basis=(long)query.Basis.Value*256;
        long expected=Math.Clamp((basis+ClassResources.Percentage(basis,LifePercent(actor)))/256,0,65000);
        if(maximum!=expected||basis>int.MaxValue)
        {throw new NotSupportedException("Native life getter has an unsupported maximum modifier");}
        return(int)basis;
    }
    private static int? CreatureMaximum(BaseCreature actor,int resource,int basis)
    {
        int unmodified = basis;
        if (!World.Loading && resource == 0 && actor is IClassCompanion companion
            && MercenaryCare.CompanionLevel(actor).HasValue)
        {
            basis = Math.Clamp(basis + CompanionBuild.Bonus(actor, "hp")
                + CompanionBuild.Bonus(actor, "vit") * ClassStats.For(companion.CombatClass).LifeVitality4 / 4, 1, 65000);
        }
        if(resource==0&&_nativeLifeQuery?.Actor==actor){_nativeLifeQuery.Basis=basis;}
        // Original NPCs acquire source life through their saved Revive plan,
        // not a replacement subclass. Resolve it before the loading fallback.
        if(resource==0&&BoundDemonHosts.Maximum256(actor) is{} bound){return (bound+255)/256;}
        if(resource==0&&ReviveLife.Maximum256(actor) is{} revived){return (revived+255)/256;}
        if(World.Loading){return 65000;}
        if(NpcEquipmentResources.Maximum256(actor,resource) is{} equipped){return (equipped+255)/256;}
        if(resource==0 && PaladinConversion.Maximum256(actor) is{} converted){return (converted+255)/256;}
        if(resource==0 && SkillHealth.SourceMaximum256(actor) is{} exact){return (exact+255)/256;}
        int percent=resource==0?LifePercent(actor):Percent(actor);if(percent<=0){return basis != unmodified ? basis : null;}
        long base256=(long)basis*256;
        if(resource==0 && actor is SkeletonGuardian summon && actor.HitsMaxSeed==summon.CombatProfile.Life)
        {base256=summon.SourceLife256+((long)basis-summon.CombatProfile.Life)*256;}
        return (int)Math.Clamp((base256+ClassResources.Percentage(base256,percent))/256,0,65000);
    }
    public static void Initialize()=>Timer.StartTimer(TimeSpan.FromMilliseconds(40),TimeSpan.FromMilliseconds(40),Tick);
    private static bool Alive(Mobile actor)=>actor is{Alive:true,Deleted:false,IsDeadBondedPet:false};
    // Expiry removes the state and scales pools atomically on the logical timer.
    // Dropping its percentage in a maximum getter first would let native clamps lose saved life.
    public static BattleOrdersState State(Mobile actor)=>Alive(actor)?_states.GetValueOrDefault(actor.Serial.Value):null;
    public static int Percent(Mobile actor)=>State(actor)?.Percent??0;
    internal static int LifePercent(Mobile actor)=>Percent(actor)+DruidOakAuras.Percent(actor);
    internal static int StaminaMaximum256(Mobile actor)=>NpcEquipmentResources.Maximum256(actor,1)??actor.StamMax*256;
    internal static int Stamina256(Mobile actor)
    {
        int balance=actor.Stam*256+(actor.Stam<actor.StamMax?_resources.GetValueOrDefault(actor.Serial.Value)?.StaminaFraction??0:0);
        return NpcEquipmentResources.Maximum256(actor,1) is{} exact?Math.Min(exact,balance):balance;
    }
    internal static void SetStamina256(Mobile actor,int amount256)
    {
        amount256=Math.Clamp(amount256,0,StaminaMaximum256(actor));actor.Stam=amount256/256;
        Remember(actor,amount256%256,_resources.GetValueOrDefault(actor.Serial.Value)?.Regeneration256);
    }
    internal static Pools Capture(Mobile actor)=>new(actor.HitsMax,actor.ManaMax,actor.StamMax,SkillHealth.Balance256(actor),NecromancerEffects.ManaBalance256(actor),Stamina256(actor))
    {ExactLifeMaximum256=SkillHealth.Maximum256(actor),ExactManaMaximum256=NecromancerEffects.ManaMaximum256(actor),ExactStaminaMaximum256=StaminaMaximum256(actor),RegenerationLifeMaximum256=actor is SkeletonGuardian g?NpcEquipmentResources.LifeForRegeneration(g):0};
    internal static int Rescale256(int current,int previousMaximum,int nextMaximum)
    {
        if(current<=0 || previousMaximum<=0 || previousMaximum==nextMaximum){return current;}
        if(nextMaximum<=0){return 0;} // Native zero-mana species never gain mana from this percentage buff.
        return (int)Math.Clamp((long)(current/(double)Math.Max(256,previousMaximum)*nextMaximum),1,nextMaximum);
    }
    internal static int RegenerationAfter(int previous,int next,int life,int rate,int old)
        =>previous>0&&next!=previous&&life>0&&rate>0?checked((int)((long)rate*(next>>8)>>4)):old;
    private static int? Regen(Mobile actor,int previous,int next,int? old)
    {
        if(actor is not SkeletonGuardian guardian){return old;}
        int rate=NecromancerSummons.Source(guardian.SourceMonsterId,"DamageRegen",-1);
        return RegenerationAfter(previous,next,SkillHealth.Balance256(actor),rate,old??guardian.SourceRegeneration256);
    }
    internal static int Regeneration256(SkeletonGuardian actor)
    {
        // Old ledgers omit the observation basis. Establish the current one
        // without inventing a previous callback or replacing their saved rate.
        if(!World.Loading&&_resources.TryGetValue(actor.Serial.Value,out var prior)&&(prior.RegenerationLifeMaximum256==null||prior.NpcMaximums==null&&ItemDurationDefenses.HasEquipment(actor)))
        {Remember(actor,prior.StaminaFraction,prior.Regeneration256);}
        return _resources.GetValueOrDefault(actor.Serial.Value)?.Regeneration256??actor.SourceRegeneration256;
    }
    internal static void PrepareRegeneration(Item item)
    {
        if(!World.Loading&&item.Parent is SkeletonGuardian actor&&ItemDurationDefenses.HasEquipment(actor))
        {RefreshRegeneration(actor,NpcEquipmentResources.LifeForRegeneration(actor));}
    }
    private static void Remember(Mobile actor,int staminaFraction,int? regeneration)=>_resources[actor.Serial.Value]=new(actor.Serial.Value,actor.HitsMax,actor.ManaMax,actor.StamMax,staminaFraction,regeneration,
        actor is SkeletonGuardian g?NpcEquipmentResources.LifeForRegeneration(g):null,
        actor is SkeletonGuardian&&ItemDurationDefenses.HasEquipment(actor)?new(SkillHealth.Maximum256(actor),NecromancerEffects.ManaMaximum256(actor),StaminaMaximum256(actor)):null);
    internal static NpcResourceMaximums ObservedNpcMaximums(SkeletonGuardian actor)=>_resources.GetValueOrDefault(actor.Serial.Value)?.NpcMaximums;
    internal static int RawStamina256(Mobile actor)=>checked(actor.Stam*256+(_resources.GetValueOrDefault(actor.Serial.Value)?.StaminaFraction??0));
    internal static void RefreshRegeneration(SkeletonGuardian actor,int fallbackPrevious)
    {
        var prior=_resources.GetValueOrDefault(actor.Serial.Value);
        int current=NpcEquipmentResources.LifeForRegeneration(actor);
        int previous=prior?.RegenerationLifeMaximum256??(fallbackPrevious>0?fallbackPrevious:current);
        Remember(actor,Stamina256(actor)%256,Regen(actor,previous,current,prior?.Regeneration256));
    }
    internal static void Change(Mobile actor,Pools before,bool preserveSummonLifeRatio=false)
    {
        GeneratedNpcLiveResources.ExternalChange(actor,before);
        int life=actor.HitsMax,mana=actor.ManaMax,stamina=actor.StamMax;
        int? regen=_resources.GetValueOrDefault(actor.Serial.Value)?.Regeneration256;
        int priorLifeMaximum256=before.ExactLifeMaximum256>0?before.ExactLifeMaximum256:before.LifeMax*256;
        int nextLifeMaximum256=SkillHealth.Maximum256(actor);
        if(nextLifeMaximum256!=priorLifeMaximum256 || preserveSummonLifeRatio)
        {
            SkillHealth.SetBalance256(actor,preserveSummonLifeRatio
                ?SummonDifficulties.Life256(before.Life256,priorLifeMaximum256,nextLifeMaximum256)
                :Rescale256(before.Life256,priorLifeMaximum256,nextLifeMaximum256));
        }
        int previousMana=before.ExactManaMaximum256>0?before.ExactManaMaximum256:before.ManaMax*256,nextMana=NecromancerEffects.ManaMaximum256(actor);
        // Difficulty refresh setters can refill native mana/stamina even
        // when their source maxima are unchanged. Restore captured pools on
        // that path too,just as the existing forced life-ratio path does.
        if(nextMana!=previousMana||preserveSummonLifeRatio){NecromancerEffects.SetMana256(actor,Rescale256(before.Mana256,previousMana,nextMana));}
        int stam256=before.Stamina256;
        int previousStamina=before.ExactStaminaMaximum256>0?before.ExactStaminaMaximum256:before.StaminaMax*256,nextStamina=StaminaMaximum256(actor);
        if(nextStamina!=previousStamina||preserveSummonLifeRatio)
        {stam256=Rescale256(stam256,previousStamina,nextStamina);actor.Stam=stam256/256;}
        if(actor is SkeletonGuardian guardian)
        {int next=NpcEquipmentResources.LifeForRegeneration(guardian);regen=Regen(actor,before.RegenerationLifeMaximum256>0?before.RegenerationLifeMaximum256:next,next,regen);}
        Remember(actor,stam256%256,regen);
        actor.CheckStatTimers();actor.Delta(MobileDelta.Hits|MobileDelta.Mana|MobileDelta.Stam);
        if(actor is PlayerMobile player){ClassStats.Refresh(player);StatNetwork.Send(player);}
    }
    public static bool Begin(PlayerMobile owner,Serial selected,Point3D point,long now)=>SkillCombat.Begin(owner,CombatAbility.BattleOrders,selected,point,now,(p,_,_,_)=>BarbarianShout.ValidCast(p));
    public static bool Release(PlayerMobile owner)
    {
        if(!BarbarianCombat.Available(owner,CombatAbility.BattleOrders) || !BarbarianShout.ValidCast(owner)){return false;}
        var values=SkillMechanics.Values(owner,CombatAbility.BattleOrders);
        if(!NecromancerEffects.CanPay(owner,values.Mana256)){return false;}
        BarbarianShout.Cast(owner,values,TimedEffects.Now,CombatAbility.BattleOrders);
        // Generic no-start-function source dispatcher consumes after do68/self stats.
        // Its rare post-replacement insufficient-mana result is ignored, as in that source path.
        // Modern behavior of this edge remains explicitly unverified; ordinary cost is the pinned7.
        NecromancerEffects.Pay(owner,values.Mana256);return true;
    }
    internal static void Apply(PlayerMobile supplier,Mobile recipient,int rank,DateTime at)
    {
        if (Alive(recipient))
            Apply(supplier, recipient, rank, at, SkillMechanics.Values(supplier, CombatAbility.BattleOrders, rank));
    }

    internal static void ApplyEncounter(EncounterCreature supplier, Mobile recipient, int rank, DateTime at) =>
        Apply(supplier, recipient, rank, at, new SkillValues(SkillMechanics.For(CombatAbility.BattleOrders), _ => rank, _ => 0, 1));

    internal static void KeepCompanionSupply(GrindHrodisson supplier, Mobile recipient, SkillValues values, DateTime at)
    {
        int percent = (int)values.Eval("aurastatcalc1");
        var prior = State(recipient);
        if (prior != null && prior.UntilUtc > at && (prior.Percent > percent
            || prior.Percent == percent && prior.UntilUtc > at.AddSeconds(1.5)))
            return;
        Apply(supplier, recipient, values.Rank, at, values, milliseconds: 2500);
    }

    private static void Apply(Mobile supplier, Mobile recipient, int rank, DateTime at, SkillValues values, int? milliseconds = null)
    {
        if(!Alive(recipient)){return;}
        var before=Capture(recipient);
        uint creator=_states.TryGetValue(recipient.Serial.Value,out var prior)?prior.Creator:supplier.Serial.Value;
        _states[recipient.Serial.Value]=new(recipient.Serial.Value,creator,supplier.Serial.Value,rank,(int)values.Eval("aurastatcalc1"),
            at.AddMilliseconds(milliseconds ?? values.Eval("auralencalc") * 40));
        Change(recipient,before);
        BarbarianWardVisuals.Apply(supplier, recipient, CombatAbility.BattleOrders, _states[recipient.Serial.Value].UntilUtc, prior?.UntilUtc ?? default, at);
    }
    public static void Clear(Mobile recipient)
    {
        if(recipient==null){return;}
        if(!Alive(recipient)){Drop(recipient.Serial.Value, recipient);return;}
        if(!_states.ContainsKey(recipient.Serial.Value)){return;}
        var before=Capture(recipient);_states.Remove(recipient.Serial.Value);Change(recipient,before);
        BarbarianWardVisuals.Clear(recipient.Serial.Value, recipient, CombatAbility.BattleOrders);
    }
    private static void Drop(uint serial, Mobile recipient)
    {
        _states.Remove(serial);
        _resources.Remove(serial);
        BarbarianWardVisuals.Clear(serial, recipient, CombatAbility.BattleOrders);
    }
    private static void Tick()
    {
        if(World.Loading){return;}
        var now=TimedEffects.Now;_keys.Clear();_keys.AddRange(_states.Keys);
        foreach(uint key in _keys)
        {
            var actor=World.FindMobile((Serial)key);
            if(!Alive(actor)){Drop(key, actor);continue;}
            if (!_states.TryGetValue(key, out var state)) { continue; }
            if (state.UntilUtc<=now) { Clear(actor); }
            else { BarbarianWardVisuals.Refresh(actor, CombatAbility.BattleOrders, state.UntilUtc, now); }
        }
        // Existing equipment/history rules retain their own pool policy. Merely
        // observing a changed maximum must not rescale that already-handled change again.
        _keys.Clear();_keys.AddRange(_resources.Keys);
        foreach(uint key in _keys)
        {
            var actor=World.FindMobile((Serial)key);
            if(!Alive(actor)){_resources.Remove(key);continue;}
            var prior=_resources[key];int? regen=prior.Regeneration256;
            if(actor is SkeletonGuardian guardian)
            {int next=NpcEquipmentResources.LifeForRegeneration(guardian);regen=Regen(actor,prior.RegenerationLifeMaximum256??next,next,regen);}
            Remember(actor,Stamina256(actor)%256,regen);
        }
    }
    internal static void AfterLoad()
    {
        Tick();
        // Creature getters keep the loading ceiling until all saved species/buffs
        // are available; now enforce true maxima for both managed and ordinary NPCs.
        foreach(var actor in World.Mobiles.Values)
        {
            if(actor is BaseCreature{Deleted:false} creature)
            {creature.Hits=Math.Min(creature.Hits,creature.HitsMax);creature.Mana=Math.Min(creature.Mana,creature.ManaMax);creature.Stam=Math.Min(creature.Stam,creature.StamMax);}
        }
    }
    public static OrdersSave Snapshot()=>new(new List<BattleOrdersState>(_states.Values).ToArray(),new List<OrdersResources>(_resources.Values).ToArray());
    public static void Restore(OrdersSave saved)
    {
        if(saved?.States==null || saved.Resources==null){throw new InvalidDataException("Missing Battle Orders states");}
        _states.Clear();_resources.Clear();
        foreach(var state in saved.States)
        {if(state.Recipient==0 || state.Creator==0 || state.Supplier==0 || state.Rank<1 || state.Percent<=0 || !_states.TryAdd(state.Recipient,state)){throw new InvalidDataException("Invalid Battle Orders recipient");}}
        foreach(var ledger in saved.Resources)
        {
            // Source-life NPCs can exceed the native 65000 basis cap. Keep
            // their saved whole maximum within the supported FP256 domain.
            if(ledger.Recipient==0 || ledger.LifeMaximum is <0 or >int.MaxValue/256 || ledger.ManaMaximum is <0 or >65000 || ledger.StaminaMaximum is <0 or >65000
                || ledger.StaminaFraction is <0 or >255 || ledger.Regeneration256<0 || ledger.RegenerationLifeMaximum256 is <=0
                ||ledger.NpcMaximums is{} maxima&&(maxima.Life256<=0||maxima.Mana256<0||maxima.Stamina256<0) || !_resources.TryAdd(ledger.Recipient,ledger))
            {throw new InvalidDataException("Invalid Battle Orders resource ledger");}
        }
    }
}
