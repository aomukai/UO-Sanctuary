// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Server;
using Server.Logging;
using Server.Items;
using Server.Mobiles;
using Server.Spells;
namespace Sanctuary;

internal sealed record NecromancerSpellFlight(long Id,uint Owner,int Map,int Z,CombatAbility Ability,int Rank,
    double X,double Y,double Vx,double Vy,int VelocityFp8,int Frame,int Frames,int Minimum256,int Maximum256,
    FirestormModifiers Modifiers,SlowMissilePayload Slow,ulong Seed,SourceStepTrace Steps,DateTime NextUtc,uint LastCollider=0,string Fault=null,long Cast=0,uint Flags=33,int Activation=0,GuidedFlight Guided=null,int ElementFrames=0,int RadialIndex=-1)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DiabloClass? ItemClass { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Guid? DeathFacet { get; init; }
}
internal sealed record NecromancerSpellLease(long Cast,uint Target,DateTime UntilUtc);
internal sealed record NecromancerSpellSave(NecromancerSpellFlight[] Flights,long NextId,NecromancerSpellLease[] Leases=null);
public sealed class NecromancerSpellProfiles:GenericPersistence
{
    private NecromancerSpellSave _snapshot;
    public NecromancerSpellProfiles():base("SanctuaryNecromancerSpellMissiles",225){}
    public override void Serialize(){_snapshot=NecromancerSpellMissiles.Snapshot();base.Serialize();}
    public override void Serialize(IGenericWriter writer){writer.Write(0);writer.Write(JsonSerializer.Serialize(_snapshot));}
    public override void Deserialize(IGenericReader reader)
    {if(reader.ReadInt()!=0){throw new InvalidDataException("Unknown Necromancer spell flight version");}NecromancerSpellMissiles.Restore(JsonSerializer.Deserialize<NecromancerSpellSave>(reader.ReadString()));}
}

// Player spell flights share factory velocity,Q12 vectors,retained source
// cells,do1 update,FP rolls and spell defenses. No weapon AR,critical,leech,
// durability or on-strike proc path is substituted for SrcDam0 spells.
internal static class NecromancerSpellMissiles
{
    private static readonly ILogger Log=LogFactory.GetLogger(typeof(NecromancerSpellMissiles));
    private static Dictionary<long,NecromancerSpellFlight> Flights=new();
    private static long _nextId;
    private static Dictionary<(long,uint),NecromancerSpellLease> Leases=new();
    private static bool Explosion(CombatAbility ability)=>ability==CombatAbility.PoisonExplosion;
    private static bool Poison(CombatAbility ability)=>Nova(ability)||Explosion(ability);
    private static bool Nova(CombatAbility ability)=>ability==CombatAbility.PoisonNova;
    private static bool Teeth(CombatAbility ability)=>ability==CombatAbility.Teeth;
    private static bool Spirit(CombatAbility ability)=>ability==CombatAbility.BoneSpirit;
    private static string Missile(CombatAbility ability)=>Explosion(ability)?"poisonexplosioncloud":Nova(ability)?"poisonnova":Spirit(ability)?"bonespirit":Teeth(ability)?"teeth":"bonespear";
    internal static Func<int> SeedLow=()=>unchecked((int)Random.Shared.NextInt64(1L<<32));
    public static void Configure()=>_ = new NecromancerSpellProfiles();
    public static void Initialize()=>Timer.StartTimer(TimeSpan.FromMilliseconds(40),TimeSpan.FromMilliseconds(40),()=>Tick(TimedEffects.Now));
    private static void Route(SkillValues values)
    {
        bool teeth=Teeth(values.Ability),spirit=Spirit(values.Ability);string missile=Missile(values.Ability);
        var row=SkillMechanics.For(values.Ability);int M(string field)=>NecromancerSummons.Source(missile,field);
        if(Explosion(values.Ability))
        {
            if(values.Rank is <1 or >255||row.SourceId!=83||row.Number("srvstfunc")!=17||row.Number("srvdofunc")!=63||row.Text("srvmissilea")!=missile
                ||row.Text("EType")!="pois"||row.Number("SrcDam")!=0||values.DurationFrames!=50+10*(values.Rank-1)
                ||M("pSrvDoFunc")!=3||M("pSrvHitFunc")!=0||M("pSrvDmgFunc")!=0||M("Vel")!=0||M("Accel")!=0||M("Range")!=60||M("Size")!=2
                ||M("Param1")!=2||M("Param2")!=4||M("CollideType")!=3||M("CollideKill")!=0||M("LastCollide")!=1||M("NextHit")!=0||M("ToHit")!=0
                ||M("Pierce")!=0||M("SrcDamage")!=0||M("CanSlow")!=1||M("InitSteps")!=0||M("Activate")!=0||M("Collision")!=1||M("GetHit")!=0||M("ResultFlags")!=0)
            {throw new NotSupportedException("Unmapped Poison Explosion cloud route");}
            return;
        }
        if(Nova(values.Ability))
        {
            if(values.Rank is <1 or >255||row.SourceId!=92||row.Number("srvdofunc")!=22||row.Text("srvmissilea")!=missile
                ||row.Text("EType")!="pois"||row.Number("SrcDam")!=0||values.Eval("calc1")!=0||values.DurationFrames!=50
                ||M("pSrvDoFunc")!=1||M("pSrvHitFunc")!=0||M("pSrvDmgFunc")!=0||M("Vel")!=12||M("MaxVel")!=12||M("Accel")!=0||M("Range")!=30
                ||M("Size")!=1||M("CollideType")!=3||M("CollideKill")!=1||M("LastCollide")!=1||M("NextHit")!=1||M("NextDelay")!=4
                ||M("ToHit")!=0||M("Pierce")!=0||M("SrcDamage")!=0||M("CanSlow")!=0||M("InitSteps")!=0||M("Activate")!=0
                ||M("ReturnFire")!=1||M("GetHit")!=0||M("ResultFlags")!=0||M("HitClass")!=80)
            {throw new NotSupportedException("Unmapped Poison Nova missile route");}
            return;
        }
        if(values.Ability is not(CombatAbility.BoneSpear or CombatAbility.Teeth or CombatAbility.BoneSpirit or CombatAbility.PoisonNova)||values.Rank is <1 or >255||row.SourceId!=(spirit?93:teeth?67:84)
            ||row.Text(teeth||spirit?"srvmissilea":"srvmissile")!=missile||row.Text("EType")!="mag"||row.Number("SrcDam")!=0
            ||M("pSrvDoFunc")!=(spirit?7:1)||M("pSrvHitFunc")!=(spirit?10:0)||M("pSrvDmgFunc")!=0
            ||M("Vel")!=(spirit?12:teeth?16:24)||M("MaxVel")!=(spirit?12:teeth?16:24)||M("Accel")!=0||M("Range")!=(spirit?128:teeth?50:40)||M("Size")!=1||M("CollideType")!=3
            ||M("CollideKill")!=(teeth||spirit?1:0)||M("LastCollide")!=(spirit?0:1)||M("ToHit")!=0||M("NextHit")!=(teeth?1:0)||M("NextDelay")!=(teeth?4:0)
            ||M("Pierce")!=0||M("SrcDamage")!=0||M("CanSlow")!=1||M("InitSteps")!=(teeth||spirit?1:0)||M("Activate")!=0
            ||M("ReturnFire")!=1||M("GetHit")!=1||M("ResultFlags")!=4)
        {throw new NotSupportedException("Unmapped Necromancer spell missile route");}
        if(spirit&&(row.Number("srvdofunc")!=10||row.Text("srvmissileb")!="bonespirit"||values.Eval("calc1")!=0||M("Param1")!=5||M("Param2")!=15||M("AlwaysExplode")!=1))
        {throw new NotSupportedException("Unmapped Bone Spirit guidance");}
        if(teeth&&(values.Eval("calc1") is <2 or >24||values.Eval("calc2")!=0||values.Eval("calc3")!=0))
        {throw new NotSupportedException("Unmapped Teeth fan");}
    }
    internal static (int Min,int Max) Endpoints(SkillValues values,int mastery,SlowMissilePayload slow)
    {Route(values);return DruidFirestorm.Endpoints(values,mastery,slow);}
    private static PlayerMobile Owner(uint id, DiabloClass? itemClass = null)=>World.FindMobile((Serial)id) is PlayerMobile{Alive:true,Deleted:false} p
        &&ClassCreation.Profiles.TryGet(p.Serial,out var profile)&&profile.Class==(itemClass??DiabloClass.Necromancer)?p:null;
    private static NecromancerSpellFlight Prepare(PlayerMobile owner,Point3D point,SkillValues values,DateTime at,FanRay? ray=null,long? id=null,long cast=0,Mobile target=null,int radialIndex=-1,Point3D? origin=null,DiabloClass? itemClass=null)
    {
        Route(values);
        if(Owner(owner.Serial.Value,itemClass)!=owner||owner.Map==null||owner.Map==Map.Internal||at.Kind!=DateTimeKind.Utc
            ||point.X<=0||point.Y<=0||point.X>=owner.Map.Width||point.Y>=owner.Map.Height)
        {throw new NotSupportedException("Unsupported spell flight owner/aim");}
        bool nova=Nova(values.Ability),explosion=Explosion(values.Ability);var start=origin??owner.Location;var slow=AmazonSlowMissiles.Capture(owner,!nova);var ends=Endpoints(values,NamedElements.MasteryPercent(owner,Poison(values.Ability)?"pois":"mag"),slow);
        bool teeth=Teeth(values.Ability),spirit=Spirit(values.Ability);int flags=spirit?(target!=null?0x20:0x420):(int)(ray?.Flags??33);
        int velocity=SlowMissilePayload.VelocityFp8(explosion?0:nova||spirit?12:teeth?16:24,0,values.Rank,flags,explosion?256:nova?12:0,!nova,slow.VelocityPercent);
        int dx=ray?.X??point.X-owner.X,dy=ray?.Y??point.Y-owner.Y;if(dx==0&&dy==0){dx=dy=1;}
        var vector=MissileVectors.VelocityFp8(dx,dy,velocity);
        var guided=spirit?BoneSpiritGuidance.Capture(owner,target,point,velocity):null;
        var s=new NecromancerSpellFlight(id??checked(_nextId+1),owner.Serial.Value,owner.Map.MapID,start.Z,values.Ability,values.Rank,
            start.X,start.Y,vector.X,vector.Y,velocity,0,guided?.Remaining??(explosion?60:nova?30:teeth?50:40),ends.Min,ends.Max,DruidFirestorm.Modifiers(owner),slow,
            SourceRandom.InitLow(SeedLow()),new([new(start.X*2,start.Y*2)]),at.AddMilliseconds(40),teeth||nova?owner.Serial.Value:0,Cast:cast,Flags:(uint)flags,Activation:ray?.ActivationFrame??0,Guided:guided,ElementFrames:Poison(values.Ability)?values.DurationFrames:0,RadialIndex:radialIndex){ItemClass=itemClass};Validate(s);return s;
    }
    private static long Commit(NecromancerSpellFlight s){Flights.Add(s.Id,s);_nextId=s.Id;return s.Id;}
    internal static long Create(PlayerMobile owner,Point3D point,SkillValues values,DateTime at,Mobile target=null)=>Commit(Prepare(owner,point,values,at,target:target));
    private static NecromancerSpellFlight[] PrepareFan(PlayerMobile owner,Point3D point,SkillValues values,DateTime at)
    {
        Route(values);if(!Teeth(values.Ability)){throw new NotSupportedException("Expected Teeth fan");}
        long cast=checked(_nextId+1);
        return FanGeometry.Create((point.X-owner.X)*2,(point.Y-owner.Y)*2,(int)values.Eval("calc1"),(int)values.Eval("calc3"),(int)values.Eval("calc2"))
            .Select((ray,index)=>Prepare(owner,point,values,at,ray,checked(cast+index),cast)).ToArray();
    }
    internal static long[] CreateFan(PlayerMobile owner,Point3D point,SkillValues values,DateTime at)
    {var fan=PrepareFan(owner,point,values,at);return fan.Select(Commit).ToArray();}
    internal static NecromancerSpellFlight[] PrepareRing(PlayerMobile owner,SkillValues values,DateTime at,DiabloClass? itemClass=null)
    {
        Route(values);if(!Nova(values.Ability)){throw new NotSupportedException("Expected Poison Nova ring");}
        if(SpellHelper.IsTown(owner.Location,owner)){throw new NotSupportedException("Poison Nova cannot be cast in town");}
        long cast=checked(_nextId+1);
        return Enumerable.Range(0,64).Select(i=>
        {
            var direction=FrozenOrbs.Direction(i);
            return Prepare(owner,owner.Location,values,at,new FanRay(direction.X,direction.Y,7,0),checked(cast+i),cast,radialIndex:i,itemClass:itemClass);
        }).ToArray();
    }
    internal static void CommitDeathRing(PlayerMobile owner,NecromancerSpellFlight[] ring,Point3D origin,Guid token,DateTime at)
    {
        long cast=checked(_nextId+1);
        foreach(var flight in ring)
            Commit(flight with { Cast=cast, Id=cast+flight.RadialIndex, DeathFacet=token, NextUtc=at.AddMilliseconds(40) });
        NecromancerPoisonVisuals.Release(owner.Map,origin,true);
    }
    internal static long[] CreateRing(PlayerMobile owner,SkillValues values,DateTime at)=>PrepareRing(owner,values,at).Select(Commit).ToArray();
    private static NecromancerSpellFlight[] PrepareClouds(PlayerMobile owner,Point3D point,SkillValues values,DateTime at,DiabloClass? itemClass=null)
    {
        Route(values);if(!Explosion(values.Ability)){throw new NotSupportedException("Expected Poison Explosion clouds");}
        if(SpellHelper.IsTown(point,owner)){throw new NotSupportedException("Poison Explosion cannot be cast in town");}
        long first=checked(_nextId+1);
        return PoisonCloudGeometry.Pattern(2,0,0).Select((ray,i)=>Prepare(owner,point,values,at,ray,checked(first+i),radialIndex:i,origin:point,itemClass:itemClass)).ToArray();
    }
    internal static long[] CreateClouds(PlayerMobile owner,Point3D point,SkillValues values,DateTime at)=>PrepareClouds(owner,point,values,at).Select(Commit).ToArray();
    internal static bool ReleaseClouds(PlayerMobile owner,Corpse corpse,SkillValues values,Func<bool> spendCharge=null,DateTime? itemProcAt=null)
    {
        if(!CorpseCastTargets.Usable(owner,CombatAbility.PoisonExplosion,corpse)){return false;}
        NecromancerSpellFlight[] prepared;
        try{prepared=PrepareClouds(owner,corpse.Location,values,itemProcAt??TimedEffects.Now,
            spendCharge!=null||itemProcAt.HasValue?NamedChargeSpells.CasterClass(owner):null);}
        catch(NotSupportedException e){owner.SendMessage(0x22,e.Message);return false;}
        if(!itemProcAt.HasValue&&!(spendCharge?.Invoke()??NecromancerEffects.Pay(owner,values.Mana256))){return false;}
        if(CorpseSkillRules.Profiles.Find(corpse) is{} row){CorpseSkillRules.Profiles.Store(row with{NoSelect=true});}
        var origin = corpse.Location;
        NecromancerCombat.Consume(corpse);foreach(var s in prepared){Commit(s);}
        NecromancerPoisonVisuals.Release(owner.Map, origin, false);
        return true;
    }
    internal static bool Release(PlayerMobile owner,Point3D point,SkillValues values,Mobile target=null,DateTime? itemProcAt=null)
    {
        NecromancerSpellFlight[] prepared;
        var at=itemProcAt??TimedEffects.Now;
        var itemClass=itemProcAt.HasValue?NamedChargeSpells.CasterClass(owner):null;
        try{prepared=Nova(values.Ability)?PrepareRing(owner,values,at,itemClass):Teeth(values.Ability)?PrepareFan(owner,point,values,at):[Prepare(owner,point,values,at,target:target,itemClass:itemClass)];}
        catch(NotSupportedException e){owner.SendMessage(0x22,e.Message);return false;}
        if(!itemProcAt.HasValue&&!NecromancerEffects.Pay(owner,values.Mana256)){return false;}
        foreach(var s in prepared){Commit(s);}
        if (Nova(values.Ability))
        {
            NecromancerPoisonVisuals.Release(owner.Map, owner.Location, true);
            return true;
        }
        owner.PlaySound(values.Ability switch
        {
            CombatAbility.BoneSpear => SpellEffectSounds.BoneSpearRelease,
            CombatAbility.Teeth => SpellEffectSounds.TeethRelease,
            CombatAbility.BoneSpirit => SpellEffectSounds.BoneSpiritRelease,
            _ => 0x1E5
        });
        return true;
    }
    internal static void Cancel(Mobile owner)
    {if(owner!=null){foreach(long id in Flights.Where(x=>x.Value.Owner==owner.Serial.Value).Select(x=>x.Key).ToArray()){Flights.Remove(id);}PruneLeases();}}
    private static void PruneLeases()
    {var casts=Flights.Values.Where(x=>x.Cast>0).Select(x=>x.Cast).ToHashSet();foreach(var key in Leases.Keys.Where(x=>!casts.Contains(x.Item1)).ToArray()){Leases.Remove(key);}}
    // Existing cast-local adapter retained explicitly. The released2.7 rule
    // establishes same-skill isolation,not exact modern supplier/cast lifetime.
    private static bool Delayed(NecromancerSpellFlight s,uint target)=>s.Cast>0&&Leases.TryGetValue((s.Cast,target),out var lease)&&lease.UntilUtc>s.NextUtc;
    internal static NecromancerSpellFlight State(long id)=>Flights.GetValueOrDefault(id);
    internal static void Tick(DateTime at,bool? actions=null)
    {
        NecromancerPoisonVisuals.BeginFrame();
        while(true)
        {
            var s=Flights.Values.Where(x=>x.NextUtc<=at).OrderBy(x=>x.NextUtc).ThenByDescending(x=>x.Id).FirstOrDefault();if(s==null){PruneLeases();return;}
            try{Advance(s,actions,at);}
            catch(Exception e)
            {
                if(s.Frame+1>=s.Frames){Flights.Remove(s.Id);}else{Flights[s.Id]=s with{Frame=s.Frame+1,NextUtc=s.NextUtc.AddMilliseconds(40),Fault=e.Message};}
                Log.Error(e,"Necromancer spell flight suspended: {Id}",s.Id);
            }
        }
    }
    private static void Advance(NecromancerSpellFlight s,bool? actions,DateTime at)
    {
        using var deathContext=RainbowFacetProcs.Enter(s.DeathFacet);
        var owner=s.DeathFacet.HasValue?RainbowFacetProcs.Owner(s.Owner,s.Map,s.ItemClass):Owner(s.Owner,s.ItemClass);
        if(owner==null||owner.Map!=Map.Internal&&owner.Map?.MapID!=s.Map){Flights.Remove(s.Id);return;}
        bool spirit=Spirit(s.Ability);if(spirit){s=BoneSpiritGuidance.Steer(owner,s);}
        int frame=s.Frame+1;var next=s with{Frame=frame,NextUtc=s.NextUtc.AddMilliseconds(40),Guided=s.Guided is{} guidance?guidance with{Remaining=guidance.Remaining-1}:null};
        if(s.Fault!=null||owner.Map==Map.Internal||!(actions??owner.NetState is{Running:true}))
        {if(frame>=s.Frames){Flights.Remove(s.Id);}else{Flights[s.Id]=next;}return;}
        var map=owner.Map;bool barrier=false;
        bool boneSpear = s.Ability == CombatAbility.BoneSpear;
        Point3D? blockedAt = null;
        if(SpellHelper.IsTown(new Point3D((int)Math.Round(s.X),(int)Math.Round(s.Y),s.Z),owner)){Flights.Remove(s.Id);return;}
        int Move()
        {
            next=next with{X=s.X+s.Vx,Y=s.Y+s.Vy,Steps=SourceMissileSteps.Advance(s.X,s.Y,s.Vx,s.Vy,s.Steps)};
            barrier=next.X<0||next.Y<0||next.X>=map.Width||next.Y>=map.Height;return barrier?2:1;
        }
        Mobile Find(SourceMissileCell cell)
        {
            foreach(var candidate in map.GetMobilesInRange<Mobile>(new Point3D((cell.X+1)/2,(cell.Y+1)/2,s.Z),3))
            {
                if(candidate.Serial.Value==s.LastCollider||Delayed(s,candidate.Serial.Value)||candidate is not{Alive:true,Deleted:false,Blessed:false}
                    ||Math.Abs(candidate.Z-s.Z)>=16||!ClassCombat.IsHostile(owner,candidate)
                    ||SpellHelper.IsTown(candidate.Location,owner)){continue;}
                int size=candidate is BaseCreature creature?CreatureProfiles.For(creature).Traits.Size??2:2;
                if(CombatHitboxes.SourceTouches(Explosion(s.Ability)?2:1,size,cell.X-candidate.X*2,cell.Y-candidate.Y*2)){return candidate;}
            }
            return null;
        }
        bool Wall(SourceMissileCell cell)
        {
            // Reuse the Plague cloud tile-fit adapter. Very slow steps can
            // round both LOS endpoints into a wall tile and bypass LOS alone.
            bool blocked=Explosion(s.Ability)&&!map.CanFit(new Point3D((cell.X+1)/2,(cell.Y+1)/2,s.Z),1,false,false,false)
                ||DruidFirestorm.CellBlocked(map,s.Z,s.X,s.Y,cell.X,cell.Y);
            if (blocked)
            {
                barrier = true;
                if (boneSpear)
                {
                    blockedAt ??= new Point3D((cell.X + 1) / 2, (cell.Y + 1) / 2, s.Z);
                }
            }
            return blocked;
        }
        bool removed=false;
        int Hit(uint serial,bool terminal)
        {
            if(spirit)
            {
                int hit=GuidedArrows.Hit(next.Guided.Mode,next.Guided.Remaining,serial==0?0:serial==next.Guided.Target?1:2,barrier?4:0);
                if((hit&4)!=0)
                {if(next.Guided.Mode==2&&next.Guided.Remaining<=0){next=BoneSpiritGuidance.Acquire(owner,next);}return 1;}
                if(serial!=0&&(hit&2)!=0&&World.FindMobile((Serial)serial) is{} victim){next=next with{Seed=Impact(owner,victim,s)};}
                removed=true;return 2;
            }
            if(terminal){removed=true;return 2;}
            // Bone Spear's null hit callback leaves hit result2: direct
            // damage with no removal. LastCollide is only the latest identity.
            next=next with{LastCollider=serial};
            if(Teeth(s.Ability)||Nova(s.Ability)){Leases[(s.Cast,serial)]=new(s.Cast,serial,s.NextUtc.AddMilliseconds(160));}
            if(World.FindMobile((Serial)serial) is{} target){next=next with{Seed=Impact(owner,target,s)};}
            if(Teeth(s.Ability)||Nova(s.Ability)){removed=true;return 2;}return 1;
        }
        var result=BasicMissileUpdate.Run(new(true,true,s.VelocityFp8,s.Frames-s.Frame,2,s.Frames-s.Activation,true),
            new(Move,_=>{},()=>true,()=>true,()=>2,()=>next.Steps.Cells,
                cell=>Wall(cell)?4:Find(cell)!=null?1:0,cell=>Wall(cell)?0:Find(cell)?.Serial.Value??0,Hit));
        if (removed || result.Result == 2)
        {
            Flights.Remove(s.Id);
            if (boneSpear)
            {
                // The next point can be outside the map when Move rejected it.
                var endpoint = blockedAt ?? (barrier ? VisualPoint(s) : VisualPoint(next));
                Effects.SendLocationEffect(endpoint, map, SpellEffectGraphics.BoneSpearShatter,
                    SpellEffectGraphics.BoneSpearShatterFrames);
                Effects.PlaySound(endpoint, map, SpellEffectSounds.BoneSpearShatter);
            }
            return;
        }
        Flights[s.Id]=next;
        if (frame % 2 == 0)
        {
            if (Poison(s.Ability))
            {
                if ((at - s.NextUtc).TotalMilliseconds <= 100)
                {
                    NecromancerPoisonVisuals.Travel(owner, VisualPoint(next), next, at);
                }
                return;
            }
            int phase = frame / 2 % SpellEffectGraphics.NecromancerFrames;
            var (graphic, hue) = s.Ability switch
            {
                CombatAbility.BoneSpear => (SpellEffectGraphics.BoneSpearFlight
                    + SpellEffectGraphics.ProjectileFacing(s.Vx, s.Vy), 0),
                CombatAbility.Teeth => (NecromancerFlightGraphic(SpellEffectGraphics.TeethFlight, s, phase), 0),
                CombatAbility.BoneSpirit => (NecromancerFlightGraphic(SpellEffectGraphics.BoneSpiritFlight, s, phase), 0),
                _ => (0x36E4, 0)
            };
            Effects.SendLocationEffect(VisualPoint(next), map, graphic, 2, 10, hue, 0);
        }
    }
    private static Point3D VisualPoint(NecromancerSpellFlight flight) =>
        new((int)Math.Round(flight.X), (int)Math.Round(flight.Y), flight.Z);

    private static int NecromancerFlightGraphic(ushort first, NecromancerSpellFlight flight, int phase) =>
        first + SpellEffectGraphics.NecromancerFrames * SpellEffectGraphics.ProjectileFacing(flight.Vx, flight.Vy) + phase;

    internal static GearDamage Packet(NecromancerSpellFlight s,int magic256,int potion=0)
    {
        // Potion eligibility is supplied at impact, as required by T29. These are
        // separate from the D2 SrcDam0 packet and introduce no weapon stats.
        var m=s.Modifiers;double magic=magic256/256.0,added=magic*potion/100;
        return new(0,added*Math.Max(0,100+m.FireMastery)/100,added*Math.Max(0,100+m.ColdMastery)/100,
            added*Math.Max(0,100+m.LightningMastery)/100,added*Math.Max(0,100+m.PoisonMastery)/100,Magic:magic);
    }
    internal static ulong Impact(PlayerMobile owner,Mobile target,NecromancerSpellFlight s)
    {
        SorceressEffects.MissileHit(owner,target,Missile(s.Ability));ulong seed=s.Seed;
        int raw=WeaponMissileDamage.RollValue(s.Minimum256,s.Maximum256,0,n=>(int)SourceRandom.Limited(ref seed,n));
        if(ClassAvoidance.Missile(target,Missile(s.Ability))){return seed;}
        owner.DoHarmful(target,true);
        if(Poison(s.Ability))
        {
            var prepared=SpellPoisonTicks.Prepare(owner,target,raw,s.ElementFrames);
            if (SpellPoisonTicks.Apply(owner,target,raw,s.ElementFrames,s.Modifiers,s.NextUtc) && prepared.Rate256 > 0)
            {
                NecromancerPoisonVisuals.PoisonContact(owner, target);
            }
            // Retain the shared older-source initial-rate bridge explicitly.
            // Modern initial health delivery remains a documented source gap.
            PoisonStates.Drain(owner,target,prepared.Rate256);return seed;
        }
        var parts=SkillCombat.MitigatePrepared(owner,target,Packet(s,raw,CombatPotions.BonusAt(owner,"magical-penetration",s.NextUtc)));
        var contact = target.Location;
        int loss=SkillHealth.TypedDamage(owner,target,NamedElements.To256(parts.Total),DirectDamageParts.From(parts));
        if (loss > 0)
        {
            switch (s.Ability)
            {
                case CombatAbility.BoneSpear:
                    Effects.SendLocationEffect(contact, owner.Map, SpellEffectGraphics.BoneSpearContact, 2);
                    Effects.PlaySound(contact, owner.Map, SpellEffectSounds.BoneSpearContact);
                    break;
                case CombatAbility.Teeth:
                    Effects.SendLocationEffect(contact, owner.Map, SpellEffectGraphics.TeethContact, SpellEffectGraphics.NecromancerFrames);
                    SpellAreaSounds.Pulse(owner.Serial.Value, SpellEffectSounds.BoneSpearContact, contact, owner.Map, TimedEffects.Now, 130);
                    break;
                case CombatAbility.BoneSpirit:
                    Effects.SendLocationEffect(contact, owner.Map, SpellEffectGraphics.BoneSpiritBurst, SpellEffectGraphics.NecromancerFrames);
                    Effects.PlaySound(contact, owner.Map, SpellEffectSounds.BoneSpiritImpact);
                    break;
            }
        }
        if(target is BaseCreature creature){CreatureHitRecovery.Apply(creature,owner,loss);}CombatDamage.Finish(target,owner);return seed;
    }
    private static void Validate(NecromancerSpellFlight s)
    {
        bool teeth=s!=null&&Teeth(s.Ability),spirit=s!=null&&Spirit(s.Ability),nova=s!=null&&Nova(s.Ability),explosion=s!=null&&Explosion(s.Ability);int frames=explosion?60:nova?30:teeth?50:40;
        if(s==null||s.ItemClass is {} itemClass && (!Enum.IsDefined(itemClass) || !(nova || spirit || explosion || s.Ability==CombatAbility.BoneSpear))
            ||s.Id<=0||!((Serial)s.Owner).IsMobile||s.Map<0||s.Map>=Map.Maps.Length||Map.Maps[s.Map]==null||Map.Maps[s.Map]==Map.Internal
            ||s.Z is <-128 or >127||s.Ability is not(CombatAbility.BoneSpear or CombatAbility.Teeth or CombatAbility.BoneSpirit or CombatAbility.PoisonNova or CombatAbility.PoisonExplosion)||s.Rank is <1 or >255||s.Frame<0
            ||(spirit?!BoneSpiritGuidance.Valid(s):s.Frame>=frames||s.Frames!=frames||s.Guided!=null)
            ||s.Cast<0||teeth&&(s.Cast<=0||s.Cast>s.Id||s.Flags!=2080||s.Activation!=0)||nova&&(s.Cast<=0||s.Cast>s.Id||s.Flags!=7||s.Activation!=0||s.RadialIndex is <0 or >63||s.ElementFrames!=50||s.VelocityFp8!=2304||s.Slow.VelocityPercent!=100)
            ||explosion&&(s.Cast!=0||s.Flags!=23||s.Activation!=0||s.RadialIndex is <0 or >7||s.ElementFrames!=50+10*(s.Rank-1)||s.VelocityFp8>192)
            ||!nova&&!explosion&&(s.ElementFrames!=0||s.RadialIndex!=-1)||!teeth&&!spirit&&!nova&&!explosion&&(s.Cast!=0||s.Flags!=33||s.Activation!=0)
            ||s.Minimum256<0||s.Maximum256<s.Minimum256||s.VelocityFp8<0||s.VelocityFp8>(explosion?192:nova||spirit?2304:teeth?3072:4608)||s.Slow.VelocityPercent is <0 or >100||s.Slow.DamagePercent is <0 or >100
            ||s.Modifiers==null||s.Modifiers.Potion<0||s.NextUtc.Kind!=DateTimeKind.Utc||s.NextUtc>DateTime.MaxValue.AddMilliseconds(-2000)
            ||!double.IsFinite(s.X)||!double.IsFinite(s.Y)||!double.IsFinite(s.Vx)||!double.IsFinite(s.Vy)||Math.Abs(s.Vx)>.5625||Math.Abs(s.Vy)>.5625
            ||s.X<0||s.Y<0||s.X>=Map.Maps[s.Map].Width||s.Y>=Map.Maps[s.Map].Height||s.LastCollider!=0&&!((Serial)s.LastCollider).IsMobile
            ||s.Steps?.Cells is not{Length:>=1 and <=10}||s.Steps.Cells.Any(c=>c.X<0||c.Y<0||c.X>=Map.Maps[s.Map].Width*2||c.Y>=Map.Maps[s.Map].Height*2))
        {throw new InvalidDataException("Invalid saved Necromancer spell flight");}
    }
    internal static NecromancerSpellSave Snapshot()=>new(Flights.Values.OrderBy(x=>x.Id).ToArray(),_nextId,Leases.Values.OrderBy(x=>x.Cast).ThenBy(x=>x.Target).ToArray());
    internal static void Restore(NecromancerSpellSave saved)
    {
        if(saved?.Flights==null||saved.NextId<0){throw new InvalidDataException("Missing Necromancer spell save");}
        var prepared=new Dictionary<long,NecromancerSpellFlight>();
        foreach(var s in saved.Flights){Validate(s);if(s.Id>saved.NextId||!prepared.TryAdd(s.Id,s)){throw new InvalidDataException("Duplicate spell flight");}}
        var leases=new Dictionary<(long,uint),NecromancerSpellLease>();var casts=prepared.Values.Where(x=>x.Cast>0).Select(x=>x.Cast).ToHashSet();
        foreach(var lease in saved.Leases??[])
        {
            if(lease==null||!casts.Contains(lease.Cast)||!((Serial)lease.Target).IsMobile||lease.UntilUtc.Kind!=DateTimeKind.Utc
                ||!leases.TryAdd((lease.Cast,lease.Target),lease)){throw new InvalidDataException("Invalid saved Necromancer hit-delay lease");}
        }
        Flights=prepared;Leases=leases;_nextId=saved.NextId;
    }
}
