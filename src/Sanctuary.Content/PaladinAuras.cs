// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Server.Mobiles;
using Server.Spells;

namespace Sanctuary;

public sealed record PaladinEmitter(uint Owner, CombatAbility Ability, DateTime NextUtc,bool SuppressBaseMana=false,int FlatManaNumerator=0);
public sealed record PaladinAuraLease(uint Target, uint Source, CombatAbility Ability, int Rank, int Percent, DateTime UntilUtc,int MaximumResistance=0,int StaminaPercent=0,int VelocityPercent=0,int DamagePercent=0,int AttackPercent=0,int UninterruptChance=0,int WeaponMin=0,int WeaponMax=0,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] int SourceSkill=0,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] uint ProviderOwner=0,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] long ProviderOrder=0);
public sealed record PaladinAuraSave(PaladinEmitter[] Emitters, PaladinAuraLease[] Leases);
public sealed class PaladinAuraProfiles : GenericPersistence
{
    private PaladinAuraSave _snapshot;
    public PaladinAuraProfiles() : base("SanctuaryPaladinAuras", 121) { }
    public override void Serialize(){_snapshot=PaladinAuras.Snapshot();base.Serialize();}
    public override void Serialize(IGenericWriter writer) { writer.Write(0); writer.Write(JsonSerializer.Serialize(_snapshot)); }
    public override void Deserialize(IGenericReader reader)
    {
        if (reader.ReadInt()!=0) { throw new InvalidDataException("Unknown Paladin aura version"); }
        PaladinAuras.Restore(JsonSerializer.Deserialize<PaladinAuraSave>(reader.ReadString()));
    }
    public override void PostDeserialize()
    {
        foreach(var lease in PaladinAuras.Snapshot().Leases)
        {if(lease.Ability==CombatAbility.Vigor && World.FindMobile((Serial)lease.Target) is {} target){PaladinVigor.Refresh(target);}}
        foreach (var emitter in PaladinAuras.Snapshot().Emitters)
        { if (World.FindMobile((Serial)emitter.Owner) is {} actor) { actor.CheckStatTimers(); } }
    }
}

public static partial class PaladinAuras
{
    // Approved Sanctuary zero-cost self packet; creator/rank replacement stays unchanged.
    // See tools/reference/fanaticism-mana-approval.json.
    private static readonly Dictionary<uint,PaladinEmitter> _emitters=new();
    private static readonly Dictionary<(uint,CombatAbility),PaladinAuraLease> _leases=new();
    private static readonly List<uint> _owners=new();
    private static readonly List<(uint,CombatAbility)> _expired=new();
    public static PaladinAuraProfiles Profiles { get; private set; }
    public static void Configure()
    {
        Profiles=new();var previous=ClassGearHooks.CanRegenerateMana;
        ClassGearHooks.CanRegenerateMana=actor=>!ManaSuppressed(actor) && previous?.Invoke(actor)!=false;
    }
    public static void Initialize() => Timer.StartTimer(TimeSpan.Zero,TimeSpan.FromMilliseconds(40),Tick);
    public static CombatAbility Selected(Mobile owner) => _emitters.TryGetValue(owner.Serial.Value,out var emitter) ? emitter.Ability : CombatAbility.None;
    public static PaladinAuraLease Effect(Mobile target, CombatAbility ability) => target is { Alive:true,Deleted:false }
        && _leases.TryGetValue((target.Serial.Value,ability),out var lease) && lease.UntilUtc>TimedEffects.Now ? lease : null;
    public static bool ManaSuppressed(Mobile target)=>target!=null && _emitters.TryGetValue(target.Serial.Value,out var emitter)
        && emitter.Ability==CombatAbility.Prayer && emitter.SuppressBaseMana && Effect(target,CombatAbility.Prayer)!=null;
    public static int ManaRecoveryPercent(Mobile target)=>Effect(target,CombatAbility.Meditation)?.Percent ?? 0;
    public static int DamagePercent(Mobile target) => (Effect(target,CombatAbility.Might)?.Percent ?? 0)+(Effect(target,CombatAbility.Concentration)?.Percent ?? 0)+(Effect(target,CombatAbility.Fanaticism)?.DamagePercent ?? 0);
    public static int DefensePercent(Mobile target) => (Effect(target,CombatAbility.Defiance)?.Percent ?? 0)+PaladinConviction.DefensePercent(target);
    public static int AttackPercent(Mobile target)
    {
        int fanaticism=Effect(target,CombatAbility.Fanaticism)?.AttackPercent ?? 0;
        if (Effect(target,CombatAbility.BlessedAim) is {} aura) { return aura.Percent+fanaticism; }
        return target is PlayerMobile player && ClassCreation.Profiles.TryGet(player.Serial,out var profile) && profile.Class==DiabloClass.Paladin
            ? ClassCreation.Profiles.GetRank(player.Serial,"paladin.blessedaim")*SkillMechanics.For(CombatAbility.BlessedAim).Parameter(8)+fanaticism : fanaticism;
    }
    public static double NativeWeaponMultiplier(Mobile source, bool weapon) => CombatAuras.NativeWeaponMultiplier(source,weapon);
    public static bool CombatStats(Mobile mobile) => Effect(mobile,CombatAbility.Defiance)!=null || Effect(mobile,CombatAbility.BlessedAim)!=null || Effect(mobile,CombatAbility.Fanaticism)!=null || PaladinConviction.Managed(mobile);
    public static void SelectionChanged(PlayerMobile owner, CombatAbility oldAbility, CombatAbility ability)
    {
        bool wasSuppressed=ManaSuppressed(owner);_emitters.Remove(owner.Serial.Value);
        if (PaladinCombat.IsAura(oldAbility)) { RemoveLease((owner.Serial.Value,oldAbility));if(oldAbility==CombatAbility.Vigor){PaladinVigor.Refresh(owner);} }
        if (owner.Alive && PaladinCombat.IsAura(ability) && PaladinCombat.Available(owner,ability))
        {
            var now=TimedEffects.Now;
            if (SkillMechanics.For(ability).Number("immediate")!=0) { Pulse(owner,ability,now); }
            else { _emitters[owner.Serial.Value]=new(owner.Serial.Value,ability,now.AddMilliseconds(Math.Max(5,SkillMechanics.Values(owner,ability).Eval("perdelay"))*40)); }
        }
        if (wasSuppressed!=ManaSuppressed(owner)) { owner.CheckStatTimers(); }
    }
    private static bool Apply(Mobile target, Mobile owner, CombatAbility ability, int rank, int value, int healing256, DateTime now, DateTime until,int maximumResistance=0,int staminaPercent=0,int velocityPercent=0,int damagePercent=0,int attackPercent=0,int uninterruptChance=0,long providerOrder=0)
    {
        var key=(target.Serial.Value,ability);
        _leases.TryGetValue(key,out var old);
        bool same=old!=null&&SourceSkill(old)==SkillMechanics.For(ability).SourceId;
        if (same && old.UntilUtc>now && (old.Rank>rank || old.Rank==rank
            && providerOrder==EquipmentAuras.Provider && (old.ProviderOrder!=providerOrder || old.ProviderOwner!=owner.Serial.Value)))
            return false;
        if(ability==CombatAbility.Thorns&&target is IronGolemBody iron){iron.ReplaceIntrinsicThorns();}
        uint source=same && old.UntilUtc>now && old.Rank==rank ? old.Source : owner.Serial.Value;
        var lease = new PaladinAuraLease(target.Serial.Value,source,ability,rank,value,until,maximumResistance,staminaPercent,velocityPercent,damagePercent,attackPercent,uninterruptChance,
            ProviderOwner:providerOrder>0?owner.Serial.Value:0,ProviderOrder:providerOrder);
        _leases[key] = lease;
        if (PaladinElementVisuals.IsWard(ability)) { PaladinElementVisuals.WardApplied(target, lease, old, now); }
        if (PaladinOffenseVisuals.Handles(ability)) { PaladinOffenseVisuals.Pulse(target, lease, old, now); }
        if (PaladinDefenseVisuals.Handles(ability)) { PaladinDefenseVisuals.Pulse(target, lease, old, now); }
        if(ability==CombatAbility.Vigor && old?.StaminaPercent!=staminaPercent){PaladinVigor.Refresh(target);}
        bool purified = ability == CombatAbility.Cleansing && value > 0 && PaladinCleansing.Apply(target, value, now);
        bool healed = healing256 > 0 && SkillHealth.Heal(target, healing256) > 0;
        if (PaladinRecoveryVisuals.Handles(ability)) { PaladinRecoveryVisuals.Pulse(target, lease, old, healed, purified, now); }
        return purified || healed || value!=0 && ability is not (CombatAbility.Prayer or CombatAbility.Cleansing);
    }
    internal static int SourceSkill(PaladinAuraLease lease)=>lease.SourceSkill==0?SkillMechanics.For(lease.Ability).SourceId:lease.SourceSkill;
    internal static bool ApplyNpcResistance(BaseCreature source,Mobile target,int sourceSkill,int rank,int percent,DateTime at,DateTime until)
    {
        if(sourceSkill!=420||source is not{Alive:true,Deleted:false}||target is not{Alive:true,Deleted:false}
            ||rank is <1 or >99||percent is <0 or >100||at.Kind!=DateTimeKind.Utc||until.Kind!=DateTimeKind.Utc||until<=at)
        {throw new NotSupportedException("Unsupported NPC resistance-aura state");}
        var key=(target.Serial.Value,CombatAbility.ResistFire);_leases.TryGetValue(key,out var old);
        bool same=old!=null&&SourceSkill(old)==sourceSkill;
        if(same&&old.UntilUtc>at&&old.Rank>rank){return false;}
        uint creator=same&&old.UntilUtc>at&&old.Rank==rank?old.Source:source.Serial.Value;
        // A different skill sharing state3 replaces regardless of rank. NPC420
        // has no maxfireresist stat or Paladin passive-stat payload.
        _leases[key]=new(target.Serial.Value,creator,CombatAbility.ResistFire,rank,percent,until,SourceSkill:sourceSkill);
        PaladinElementVisuals.ClearWard(target, old);
        return true;
    }
    internal static void ClearResistanceState(Mobile target)=>RemoveLease((target.Serial.Value,CombatAbility.ResistFire));
    private static void Pulse(PlayerMobile owner, CombatAbility ability, DateTime now)
        =>PulseCore(owner,ability,SkillMechanics.Values(owner,ability),now,null,0);
    internal static void PulseProvided(PlayerMobile owner,CombatAbility ability,SkillValues values,DateTime now,DateTime deadline,long order)
    {
        if(owner is not{Alive:true,Deleted:false}||owner.Map==null||owner.Map==Map.Internal||ability is not(CombatAbility.HolyFire or CombatAbility.Meditation or CombatAbility.Salvation)
            ||values.Ability!=ability||values.Rank is<1 or>99||now.Kind!=DateTimeKind.Utc||deadline.Kind!=DateTimeKind.Utc||deadline<=now||order<=0)
        {throw new NotSupportedException("Unqualified provided aura context");}
        PulseCore(owner,ability,values,now,deadline,order);
    }
    private static void PulseCore(PlayerMobile owner,CombatAbility ability,SkillValues values,DateTime now,DateTime? deadline,long providerOrder)
    {
        bool provided=providerOrder>0;var definition=SkillMechanics.For(ability);
        int frames=Math.Max(5,(int)values.Eval("perdelay")),cost=provided?0:values.Mana256;
        if(ability==CombatAbility.Sanctuary)
        {
            if (!_equippedSanctuary.TryGetValue(owner.Serial.Value,out var equipped) || values.Rank >= equipped.Rank)
                PaladinSanctuary.Pulse(owner,values,now);
            if(owner is{Alive:true,Deleted:false}){_emitters[owner.Serial.Value]=new(owner.Serial.Value,ability,now.AddMilliseconds(frames*40));}
            return;
        }
        if (ability is CombatAbility.Conviction or CombatAbility.HolyFreeze
            && Effect(owner,ability) is { ProviderOrder:EquipmentAuras.Provider } equipment && equipment.Rank > values.Rank)
        {
            if (!provided) _emitters[owner.Serial.Value]=new(owner.Serial.Value,ability,now.AddMilliseconds(frames*40));
            return;
        }
        if(ability==CombatAbility.Conviction)
        {
            PaladinConviction.Pulse(owner,values,now);
            if(owner is{Alive:true,Deleted:false}){_emitters[owner.Serial.Value]=new(owner.Serial.Value,ability,now.AddMilliseconds(frames*40));}
            return;
        }
        if(PaladinElements.Handles(ability))
        {
            if(provided)
            {
                _leases.TryGetValue((owner.Serial.Value,ability),out var old);
                if(old!=null&&old.UntilUtc>now&&old.Rank>values.Rank&&(old.ProviderOwner!=owner.Serial.Value||old.ProviderOrder!=providerOrder)){return;}
                PaladinElements.Pulse(owner,owner,ability,values,now,PaladinElements.Roll,deadline,providerOrder);
            }
            else{PaladinElements.Pulse(owner,ability,values,now);}
            if(!provided&&owner is {Alive:true,Deleted:false}){_emitters[owner.Serial.Value]=new(owner.Serial.Value,ability,now.AddMilliseconds(frames*40));}
            return;
        }
        bool canPay=NecromancerEffects.CanPay(owner,cost),wasSuppressed=ManaSuppressed(owner);
        var stats=StandardValues(ability,values,frames,canPay,NecromancerEffects.ManaBalance256(owner)>cost,now,deadline);
        bool changed=ApplyStats(owner,owner,ability,values.Rank,stats,true,now,providerOrder);
        // Settling a pending poison tick during Cleansing can kill the caster before allied applications.
        if (owner is not { Alive:true,Deleted:false }) { return; }
        if(ability==CombatAbility.Redemption)
        {
            PaladinRedemption.Pulse(owner,values);
            _emitters[owner.Serial.Value]=new(owner.Serial.Value,ability,now.AddMilliseconds(frames*40));
            return;
        }
        changed=StandardAllies(owner,owner,ability,values,stats,now,providerOrder)||changed;
        bool suppress=cost>0 && changed;
        if (suppress) { NecromancerEffects.Pay(owner,cost); } // One payment for the useful pulse, not per recipient.
        int flat=wasSuppressed && suppress && _emitters.TryGetValue(owner.Serial.Value,out var oldEmitter)?oldEmitter.FlatManaNumerator:0;
        if(!provided){_emitters[owner.Serial.Value]=new(owner.Serial.Value,ability,now.AddMilliseconds(frames*40),suppress,flat);}
        if (!provided&&wasSuppressed!=suppress) { owner.CheckStatTimers(); }
    }
    private sealed record AuraStats(int Value,int Healing,int Stamina,int Velocity,int Damage,int SelfDamage,int Attack,int Uninterrupt,int Maximum,DateTime Until);
    private static AuraStats StandardValues(CombatAbility ability,SkillValues values,int frames,bool canPay,bool fullSelfDamage,DateTime now,DateTime? deadline)
    {
        int value=canPay?(int)values.Eval("aurastatcalc1"):0;
        int healing=canPay ? ability==CombatAbility.Prayer?value:ability is CombatAbility.Cleansing or CombatAbility.Meditation?(int)values.Eval("aurastatcalc2"):0 :0;
        int stamina=ability==CombatAbility.Vigor?(int)values.Eval("aurastatcalc2"):0;
        int velocity=ability==CombatAbility.Vigor?(int)values.Eval("aurastatcalc3"):0;
        int damage=ability==CombatAbility.Fanaticism?(int)values.Eval("aurastatcalc3"):ability==CombatAbility.Thorns?(int)values.Eval("aurastatcalc2"):0;
        int selfDamage=ability==CombatAbility.Fanaticism && (fullSelfDamage||values.Mana256==0)?(int)values.Eval("passivecalc1"):damage;
        int attack=ability==CombatAbility.Fanaticism?(int)values.Eval("aurastatcalc2"):0;
        int uninterrupt=ability==CombatAbility.Concentration?(int)values.Eval("aurastatcalc2"):0;
        int maximum=canPay && PaladinResistance.Single(ability)?(int)values.Eval("aurastatcalc2"):0;
        var until=now.AddMilliseconds((frames+1)*40);
        if(deadline is{} limit&&until>limit){until=limit;}
        return new(value,healing,stamina,velocity,damage,selfDamage,attack,uninterrupt,maximum,until);
    }
    private static bool ApplyStats(Mobile target,Mobile source,CombatAbility ability,int rank,AuraStats s,bool self,DateTime now,long order)
        =>Apply(target,source,ability,rank,s.Value,s.Healing,now,s.Until,s.Maximum,s.Stamina,s.Velocity,self?s.SelfDamage:s.Damage,s.Attack,s.Uninterrupt,order);
    private static bool StandardAllies(Mobile owner,PlayerMobile allegiance,CombatAbility ability,SkillValues values,AuraStats stats,DateTime now,long providerOrder)
    {
        bool changed=false;var definition=SkillMechanics.For(ability);
        double radius=SkillGeometry.Tiles(values.Eval("aurarangecalc"));int filter=definition.Number("aurafilter");
        using var targets=Server.Collections.PooledRefList<Mobile>.Create();
        foreach (var target in owner.Map.GetMobilesInRange<Mobile>(owner.Location,(int)Math.Ceiling(radius)))
        {
            double dx=target.X-owner.X,dy=target.Y-owner.Y;
            if (target!=owner && target is { Alive:true,Deleted:false } && target is not BaseVendor
                && (target is PlayerMobile || (filter&2)!=0) && Math.Abs(target.Z-owner.Z)<16 && dx*dx+dy*dy<=radius*radius
                && ClassCombat.Friendly(allegiance,target) && CorpseSkillRules.AllowsAura(target) && ((filter&0x2000)==0 || !SpellHelper.IsTown(target.Location,target)))
            { targets.Add(target); }
        }
        foreach (var target in targets)
        { if (target is { Alive:true,Deleted:false }) { changed=ApplyStats(target,owner,ability,values.Rank,stats,false,now,providerOrder) || changed; } }
        return changed;
    }
    internal static bool BoundAura(CombatAbility ability)=>ability is CombatAbility.Concentration or CombatAbility.Vigor or CombatAbility.Thorns or CombatAbility.HolyFreeze or CombatAbility.Fanaticism;
    internal static void PulseBoundNpc(BaseCreature source,PlayerMobile allegiance,SkillValues values,DateTime now,long order)
    {
        if(!BoundDemonAuras.Qualified(source,allegiance,values)||!BoundAura(values.Ability)||now.Kind!=DateTimeKind.Utc||order!=BattleCommand.PetOrder(source))
        {throw new NotSupportedException("Unqualified bound native aura provider");}
        var ability=values.Ability;
        if(ability==CombatAbility.HolyFreeze)
        {
            var old=Effect(source,ability);
            if(old!=null&&old.Rank>values.Rank&&(old.ProviderOwner!=source.Serial.Value||old.ProviderOrder!=order)){return;}
            PaladinElements.Pulse(source,allegiance,ability,values,now,PaladinElements.Roll,providerOrder:order);return;
        }
        PulseAlliedNpc(source,allegiance,values,now,order);
    }

    internal static void PulseAlliedNpc(BaseCreature source,PlayerMobile allegiance,SkillValues values,DateTime now,long order=0)
    {
        var ability=values.Ability;
        int frames=Math.Max(5,(int)values.Eval("perdelay"));
        var stats=StandardValues(ability,values,frames,true,true,now,null);
        ApplyStats(source,source,ability,values.Rank,stats,true,now,order);
        if(source is{Alive:true,Deleted:false}){StandardAllies(source,allegiance,ability,values,stats,now,order);}
    }
    internal static void ElementalWeapon(PaladinAuraLease lease)
    {
        if(lease.Ability==CombatAbility.Thorns&&World.FindMobile((Serial)lease.Target) is IronGolemBody iron){iron.ReplaceIntrinsicThorns();}
        _leases[(lease.Target,lease.Ability)]=lease;
    }
    private static bool RemoveLease((uint Target, CombatAbility Ability) key)
    {
        if (!_leases.Remove(key, out var lease)) { return false; }
        bool elemental = PaladinElements.Handles(key.Ability);
        bool ward = PaladinElementVisuals.HasWard(lease);
        bool recovery = PaladinRecoveryVisuals.Active(lease);
        bool offense = PaladinOffenseVisuals.Active(lease);
        bool defense = PaladinDefenseVisuals.Active(lease);
        bool hostileSupplier = PaladinHostileAuraVisuals.IsSupplier(key.Ability);
        if ((elemental || ward || recovery || offense || defense || hostileSupplier) && World.FindMobile((Serial)key.Target) is { } target)
        {
            if (elemental && target is not NecromancerMinion) { PaladinElementVisuals.Clear(target, key.Ability); }
            if (ward) { PaladinElementVisuals.ClearWard(target, lease); }
            if (recovery) { PaladinRecoveryVisuals.Clear(target, lease); }
            if (offense) { PaladinOffenseVisuals.Clear(target, lease); }
            if (defense) { PaladinDefenseVisuals.Clear(target, lease); }
            if (hostileSupplier) { PaladinHostileAuraVisuals.ClearSupplier(target, key.Ability); }
        }
        return true;
    }

    internal static void ClearProvidedSelf(Mobile owner,long order)
    {
        bool changed=false;
        foreach(var ability in new[]{CombatAbility.HolyFire,CombatAbility.Meditation,CombatAbility.Salvation,CombatAbility.Concentration,CombatAbility.Vigor,CombatAbility.Thorns,CombatAbility.HolyFreeze,CombatAbility.Fanaticism})
        {
            var key=(owner.Serial.Value,ability);
            if(_leases.TryGetValue(key,out var lease)&&lease.ProviderOwner==owner.Serial.Value&&lease.ProviderOrder==order){changed|=RemoveLease(key);if(ability==CombatAbility.Vigor&&!owner.Deleted){PaladinVigor.Refresh(owner);}}
        }
        if(changed&&!owner.Deleted){owner.CheckStatTimers();owner.UpdateResistances();}
    }
    public static void Clear(Mobile actor)
    {
        if (actor is PlayerMobile or IClassCompanion) EquipmentAuras.Clear(actor);
        bool suppressed=ManaSuppressed(actor);_emitters.Remove(actor.Serial.Value); _expired.Clear();
        foreach (var key in _leases.Keys) { if (key.Item1==actor.Serial.Value) { _expired.Add(key); } }
        foreach (var key in _expired) { RemoveLease(key); }
        if (suppressed) { actor.CheckStatTimers(); }
        PaladinVigor.Refresh(actor);
        // Recipient stat lists on other actors retain their remaining source lifetime.
    }
    private sealed record EquippedSanctuary(uint Item, int Rank, DateTime NextUtc);
    private static readonly Dictionary<uint, EquippedSanctuary> _equippedSanctuary = new();

    internal static void TrackEquipmentAura(PlayerMobile owner)
    {
        if (World.Loading)
            return;

        Item provider = null;
        int rank = 0;
        foreach (var item in owner.Items)
        {
            if (!ClassGear.Active(owner,item))
                continue;
            int candidate = NamedGear.IntrinsicProperties(item).Where(entry => entry.Property.Code == "aura"
                && entry.Property.Parameter?.ToString() == "Sanctuary").Sum(entry => entry.Roll.Value);
            if (candidate > rank)
            {
                provider = item;
                rank = candidate;
            }
        }
        uint id = owner.Serial.Value;
        if (_equippedSanctuary.TryGetValue(id,out var previous))
        {
            if (provider?.Serial.Value == previous.Item && rank == previous.Rank)
                return;
            RemoveEquipmentAura(id,previous);
        }
        if (provider != null)
            _equippedSanctuary[id] = new(provider.Serial.Value,rank,TimedEffects.Now);
    }

    private static void RemoveEquipmentAura(uint owner, EquippedSanctuary previous)
    {
        _equippedSanctuary.Remove(owner);
        var key = (owner,CombatAbility.Sanctuary);
        if (_leases.TryGetValue(key,out var equipped) && equipped.ProviderOrder == previous.Item)
            RemoveLease(key);
    }

    internal static void TickEquipmentAuras(DateTime now, bool? actions = null)
    {
        foreach (var (id, aura) in _equippedSanctuary.ToArray())
        {
            if (World.FindMobile((Serial)id) is not PlayerMobile { Alive:true,Deleted:false } owner
                || World.FindItem((Serial)aura.Item) is not { Deleted:false } item || !ClassGear.Active(owner,item))
            {
                RemoveEquipmentAura(id,aura);
                continue;
            }
            if (aura.NextUtc > now || owner.Map == null || owner.Map == Map.Internal || !(actions ?? owner.NetState is { Running:true }))
                continue;

            var values = SkillMechanics.UnsynergizedValues(CombatAbility.Sanctuary,aura.Rank,ClassStats.Level(owner));
            _equippedSanctuary[id] = aura with { NextUtc = now.AddMilliseconds(Math.Max(5,values.Eval("perdelay"))*40) };
            if (!_emitters.TryGetValue(id,out var learned) || learned.Ability != CombatAbility.Sanctuary
                || SkillMechanics.Rank(owner,CombatAbility.Sanctuary) < aura.Rank)
                PaladinSanctuary.Pulse(owner,values,now,aura.Item);
        }
    }

    private static void Tick()
    {
        var now=TimedEffects.Now; _expired.Clear();
        foreach (var row in _leases)
        { if (row.Value.UntilUtc<=now || World.FindMobile((Serial)row.Key.Item1) is not { Alive:true,Deleted:false }) { _expired.Add(row.Key); } }
        foreach (var key in _expired) { RemoveLease(key);if(key.Item2==CombatAbility.Vigor && World.FindMobile((Serial)key.Item1) is {} target){PaladinVigor.Refresh(target);} }
        _owners.Clear(); _owners.AddRange(_emitters.Keys);
        foreach (uint serial in _owners)
        {
            if (!_emitters.TryGetValue(serial,out var emitter)) { continue; }
            if (World.FindMobile((Serial)serial) is not PlayerMobile { Alive:true,Deleted:false } owner
                || !PaladinCombat.Available(owner,emitter.Ability) || SkillBindings.Instance.Get(owner).Right!=emitter.Ability)
            { if (World.FindMobile((Serial)serial) is {} actor) { SelectionChangedOrClear(actor,emitter.Ability); } else { _emitters.Remove(serial); } continue; }
            if (emitter.SuppressBaseMana && Effect(owner,CombatAbility.Prayer)==null)
            { emitter=emitter with { SuppressBaseMana=false,FlatManaNumerator=0 };_emitters[serial]=emitter;owner.CheckStatTimers(); }
            if (owner.Map==null || owner.Map==Map.Internal) { continue; }
            if (emitter.SuppressBaseMana)
            {
                // Prayer suppresses natural recovery, while approved Verite flat recovery remains independent.
                int numerator=emitter.FlatManaNumerator+Math.Max(0,ClassGear.Material(owner,"mana-per-five"))*256;
                NecromancerEffects.AddMana(owner,numerator/125);
                emitter=emitter with { FlatManaNumerator=owner.Mana>=owner.ManaMax?0:numerator%125 };_emitters[serial]=emitter;
            }
            if (emitter.NextUtc>now) { continue; }
            Pulse(owner,emitter.Ability,now); // No offline/lag catch-up burst.
        }
        TickEquipmentAuras(now);
        EquipmentAuras.Tick(now);
    }
    private static void SelectionChangedOrClear(Mobile actor, CombatAbility ability)
    { bool suppressed=ManaSuppressed(actor);_emitters.Remove(actor.Serial.Value); RemoveLease((actor.Serial.Value,ability));if(ability==CombatAbility.Vigor){PaladinVigor.Refresh(actor);}if(suppressed){actor.CheckStatTimers();} }
    public static PaladinAuraSave Snapshot() => new(new List<PaladinEmitter>(_emitters.Values).ToArray(),_leases.Values.Where(l=>l.ProviderOrder!=EquipmentAuras.Provider).ToArray());
    public static void Restore(PaladinAuraSave saved)
    {
        if (saved?.Emitters==null || saved.Leases==null) { throw new InvalidDataException("Missing Paladin auras"); }
        var emitters=new Dictionary<uint,PaladinEmitter>();var leases=new Dictionary<(uint,CombatAbility),PaladinAuraLease>();
        foreach (var emitter in saved.Emitters)
        { if (emitter==null || !PaladinCombat.IsAura(emitter.Ability) || emitter.FlatManaNumerator is <0 or >=125 || emitter.SuppressBaseMana && emitter.Ability!=CombatAbility.Prayer || !emitters.TryAdd(emitter.Owner,emitter)) { throw new InvalidDataException("Invalid Paladin emitter"); } }
        foreach (var lease in saved.Leases)
        { if (lease==null || !PaladinCombat.IsAura(lease.Ability) || lease.Rank<1 || lease.Percent<0 || lease.MaximumResistance<0 || lease.StaminaPercent<0 || lease.VelocityPercent<0 || lease.DamagePercent<0 || lease.AttackPercent<0 || lease.UninterruptChance is <0 or >100
            ||lease.ProviderOrder<0||(lease.ProviderOwner==0)!=(lease.ProviderOrder==0)
            ||lease.ProviderOrder>0&&(!((Serial)lease.ProviderOwner).IsMobile||lease.Ability is not(CombatAbility.HolyFire or CombatAbility.Meditation or CombatAbility.Salvation)&&!BoundAura(lease.Ability)||lease.SourceSkill!=0)
            ||lease.SourceSkill!=0&&lease.SourceSkill!=SkillMechanics.For(lease.Ability).SourceId&&!(lease.Ability==CombatAbility.ResistFire&&lease.SourceSkill==420)
            ||lease.SourceSkill==420&&(lease.MaximumResistance!=0||lease.Rank>99)
            || !leases.TryAdd((lease.Target,lease.Ability),lease)) { throw new InvalidDataException("Invalid Paladin aura lease"); } }
        _emitters.Clear();foreach(var row in emitters){_emitters.Add(row.Key,row.Value);}
        _leases.Clear();foreach(var row in leases){_leases.Add(row.Key,row.Value);}
    }
}
