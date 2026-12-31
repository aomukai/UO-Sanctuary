// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using ModernUO.Serialization;
using Server;
using Server.Logging;
using Server.Mobiles;
using Server.Spells;

namespace Sanctuary;

internal sealed record SentryCorpseState(DateTime CompletedUtc);
internal sealed record SentryBodyState(uint Owner,SentryCreationStats Creation,int Map,Point3D Position,
    SentryControlState Control,ulong Seed,DateTime NextFrameUtc,string ControllerFault=null)
{
    // Null identifies an older save whose dynamic-path aim was not retained.
    // New actors start with the source allocation's zero-initialized field.
    public Point2D? CachedAim{get;init;}
    // A distinct ordinary S2 clock; older CBS saves retain their sequence clock.
    public WakeFireControlState WakeControl{get;init;}
    public InfernoControlState InfernoControl{get;init;}
    public DeathSentryControlState DeathControl{get;init;}
    public SentryCorpseState Corpse{get;init;}
    public SentryRetirementState Retirement{get;init;}
}

// Saved stationary actor backend. Learned CBS/Lightning casting reuses this
// actor; other trap families retain their individually staged input paths.
[SerializationGenerator(0)]
public partial class AssassinSentryBody:BaseCreature,ILimitedSummonCorpse
{
    [SerializableField(0,setter:"private")] private string _saved="{}";
    private SentryBodyState _prepared;
    private ushort _visualFrame;
    private DateTime _visualRenewal;
    private DateTime _flashAfter;
    internal SentryBodyState Prepared=>_prepared??(string.IsNullOrEmpty(_saved)||_saved=="{}"?null:_prepared=JsonSerializer.Deserialize<SentryBodyState>(_saved));
    public override bool Alive=>Prepared?.Retirement==null&&Prepared?.Corpse==null&&base.Alive;
    string ILimitedSummonCorpse.CorpseSource=>SkillMechanics.For(Prepared.Creation.Ability).Text("summon");
    bool ILimitedSummonCorpse.SourceDead=>Prepared?.Corpse!=null;
    internal bool RetainedCorpse=>Prepared?.Corpse!=null&&LimitedSummonCorpses.Contains(this);
    internal bool ReleasedProjectileOwner=>RetainedCorpse||Prepared?.Retirement!=null;
    public override bool BlocksFit=>false;
    public override bool UsesNativeSummonTimer=>false;
    public override bool CanBeDamaged()=>false;
    public override bool Commandable=>false;
    public override bool IsBondable=>false;
    public override bool IsDispellable=>false;
    public override bool CanRegenHits=>false;
    public override bool CanRegenMana=>false;
    public override bool CanRegenStam=>false;
    public override bool DeleteCorpseOnDeath=>true;
    public override bool OnMoveOver(Mobile mobile)=>true;
    public override bool IsEnemy(Mobile mobile)=>false;
    public override bool CanBeHarmful(Mobile mobile,bool message,bool ignoreOurBlessedness)=>false;
    public AssassinSentryBody():base(AIType.AI_Melee,FightMode.None,0)
    {
        Name="Charged Bolt Sentry";Body=0x9C;Hue=0x482;Blessed=true;CantWalk=true;
        Summoned=true;ControlSlots=0;NoKillAwards=true;SetStr(0);SetDex(0);SetInt(0);SetStam(0);SetMana(0);SetDamage(0,0);
        AIObject?.AITimer.Stop();
    }
    private static bool Stopped(SentryBodyState state,bool pending)
        =>state.Creation.Ability==CombatAbility.WakeOfFire
            ?state.WakeControl is{Mode:0,Target:0,ActionAt:0,EndAt:0}&&(!pending||state.WakeControl.NextThink==0)
            :state.Creation.Ability==CombatAbility.DeathSentry
            ?state.DeathControl is{Mode:0,Target:0,Corpse:0,Sequence:null,ActionAt:0,EndAt:0}&&(!pending||state.DeathControl.NextThink==0)
            :state.Creation.Ability==CombatAbility.WakeOfInferno
            ?state.InfernoControl is{Mode:0,EndAt:0,Target:0,Burst:null,Inferno:false}&&(!pending||state.InfernoControl.NextThink==0)
            :state.Control is{Mode:0,EmergenceEnd:0,Target:0,Sequence:null}&&(!pending||state.Control.NextThink==0);
    private static void Validate(SentryBodyState s)
    {
        if(s?.Creation is not{Rank:>=1 and <=255,CasterLevel:>=1 and <=99,Level:>=1 and <=99,Life256:25600} c
            || c.Passives==null || c.Passives.Length!=(c.Ability==CombatAbility.DeathSentry?7:3) || c.Skills==null || c.Passives.Select(x=>x.Name).Distinct().Count()!=c.Passives.Length
            || c.Ability is not(CombatAbility.ChargedBoltSentry or CombatAbility.WakeOfFire or CombatAbility.LightningSentry or CombatAbility.WakeOfInferno or CombatAbility.DeathSentry) || c.Skills.Any(x=>x.Value is <1 or >255)
            || c.Skills.Select(x=>x.Name).Distinct().Count()!=c.Skills.Length
            || c.Difficulty is <MonsterDifficulty.Normal or >MonsterDifficulty.Hell
            || c.Passive("item_pierce_light_immunity")!=0 || c.Passive("item_pierce_fire_immunity")!=0 || c.Passive("item_pierce_damage_immunity")!=0 || !((Serial)s.Owner).IsMobile
            || s.Map<0 || s.Map>=Map.Maps.Length || Map.Maps[s.Map]==null || Map.Maps[s.Map]==Map.Internal
            || s.Position.X<=0 || s.Position.Y<=0 || s.Position.X>=Map.Maps[s.Map].Width || s.Position.Y>=Map.Maps[s.Map].Height
            || s.Position.Z is <-128 or >127 || s.NextFrameUtc.Kind!=DateTimeKind.Utc)
        {throw new InvalidDataException("Unsupported saved sentry body state");}
        if(s.Corpse!=null && (c.Ability is not(CombatAbility.ChargedBoltSentry or CombatAbility.LightningSentry or CombatAbility.WakeOfInferno or CombatAbility.DeathSentry or CombatAbility.WakeOfFire) || s.Corpse.CompletedUtc.Kind!=DateTimeKind.Utc || !Stopped(s,false)))
        {throw new InvalidDataException("Unsupported completed sentry corpse");}
        if(s.Retirement is{} retirement)
        {
            AssassinSentryRetirement.Validate(retirement,c.Ability);
            if(c.Ability is not(CombatAbility.ChargedBoltSentry or CombatAbility.LightningSentry or CombatAbility.WakeOfInferno or CombatAbility.DeathSentry or CombatAbility.WakeOfFire) || s.Corpse!=null || !Stopped(s,true) || s.NextFrameUtc!=retirement.CompletesUtc)
            {throw new InvalidDataException("Unsupported pending Sentry death");}
        }
        if(c.Ability==CombatAbility.DeathSentry)
        {
            if(s.Control!=null || s.InfernoControl!=null || s.WakeControl!=null)
            {throw new InvalidDataException("Death Sentry requires its distinct AI104 context");}
            AssassinDeathSentryControl.Validate(s.DeathControl);
        }
        else if(c.Ability==CombatAbility.WakeOfFire)
        {
            if(s.Control!=null || s.InfernoControl!=null || s.DeathControl!=null){throw new InvalidDataException("Wake cannot retain a lightning/Inferno/death sequence clock");}
            AssassinWakeFire.Validate(s.WakeControl);
        }
        else if(c.Ability==CombatAbility.WakeOfInferno)
        {
            if(s.Control!=null || s.WakeControl!=null || s.DeathControl!=null){throw new InvalidDataException("Inferno cannot retain another sentry clock");}
            AssassinInfernoControl.Validate(s.InfernoControl);
            if(s.InfernoControl.Burst is{} burst && burst.HardWake!=c.Skill("Wake of Fire Sentry"))
            {throw new InvalidDataException("Saved Inferno burst disagrees with captured hard Wake");}
        }
        else
        {
            if(s.WakeControl!=null || s.InfernoControl!=null || s.DeathControl!=null){throw new InvalidDataException("Lightning sentry cannot retain a fire/death clock");}
            AssassinSentryController.Validate(s.Control);
        }
        if(s.CachedAim is{} aim && (aim.X is <0 or >65535 || aim.Y is <0 or >65535))
        {throw new InvalidDataException("Invalid saved sentry target-path coordinate");}
        var expected=AssassinSentryCreation.Rescale(c,c.Difficulty);var row=SkillMechanics.For(c.Ability);
        string actorSkill=row.Text("sumskill1");
        var passiveNames=Enumerable.Range(1,7).Select(i=>row.Text("passivestat"+i)).Where(x=>x!="0").ToArray();
        var skillNames=Enumerable.Range(1,5).Select(i=>row.Text("sumskill"+i)).Where(x=>x!="0").ToArray();
        if(c.Level!=expected.Level || c.Defense!=expected.Defense || c.Attack!=expected.Attack
            || !c.Skills.Any(x=>x.Name==actorSkill&&x.Value==c.Rank)
            || c.Passives.Any(x=>!passiveNames.Contains(x.Name)) || c.Skills.Any(x=>!skillNames.Contains(x.Name)))
        {throw new InvalidDataException("Saved sentry creation context disagrees with retained source bases");}
    }
    private void Store(SentryBodyState s){Validate(s);_prepared=s;_saved=JsonSerializer.Serialize(s);}
    // Preserve the same registered dead actor throughout its nonfighting DT
    // interval. Only the source-backed completed-death boundary joins the pool.
    internal void BeginRetirement(DateTime at,string cause)
    {
        if(Deleted || Prepared.Creation.Ability is not(CombatAbility.ChargedBoltSentry or CombatAbility.LightningSentry or CombatAbility.WakeOfInferno or CombatAbility.DeathSentry or CombatAbility.WakeOfFire))
        {throw new NotSupportedException("Unsupported natural Sentry retirement");}
        if(Prepared.Corpse!=null || Prepared.Retirement!=null){return;}
        var death=AssassinSentryRetirement.Begin(at,cause,Prepared.Creation.Ability);
        Store(Prepared with{Retirement=death,Control=Prepared.Control==null?null:Prepared.Control with{Mode=0,NextThink=0,Sequence=null,Target=0,EmergenceEnd=0},
            InfernoControl=Prepared.InfernoControl==null?null:Prepared.InfernoControl with{Mode=0,NextThink=0,EndAt=0,Target=0,Burst=null,Inferno=false},
            DeathControl=Prepared.DeathControl==null?null:Prepared.DeathControl with{Mode=0,NextThink=0,Target=0,Corpse=0,Sequence=null,ActionAt=0,EndAt=0},
            WakeControl=Prepared.WakeControl==null?null:Prepared.WakeControl with{Mode=0,NextThink=0,Target=0,ActionAt=0,EndAt=0},
            NextFrameUtc=death.CompletesUtc,ControllerFault=null});
        Combatant=null;FocusMob=null;Warmode=false;AIObject?.AITimer.Stop();AssassinTrapRoster.Forget(this);
        AssassinSentryActors.Track(this);
        AssassinSentryVisuals.Collapse(this,death);
    }
    // Also usable by explicitly supplied completed-death services. Other
    // flagged summon families retain their separate death adapters.
    internal void CompleteRetirement(DateTime at)
    {
        if(at.Kind!=DateTimeKind.Utc || Deleted || Prepared.Creation.Ability is not(CombatAbility.ChargedBoltSentry or CombatAbility.LightningSentry or CombatAbility.WakeOfInferno or CombatAbility.DeathSentry or CombatAbility.WakeOfFire))
        {throw new NotSupportedException("Sentry completed-death context is not supported");}
        if(Prepared.Corpse!=null){LimitedSummonCorpses.Retain(this);return;}
        var before=Prepared;
        Store(before with{Corpse=new(at),Retirement=null,Control=before.Control==null?null:before.Control with{Mode=0,NextThink=0,Sequence=null,Target=0,EmergenceEnd=0},
            InfernoControl=before.InfernoControl==null?null:before.InfernoControl with{Mode=0,NextThink=0,EndAt=0,Target=0,Burst=null,Inferno=false},
            DeathControl=before.DeathControl==null?null:before.DeathControl with{Mode=0,NextThink=0,Target=0,Corpse=0,Sequence=null,ActionAt=0,EndAt=0},
            WakeControl=before.WakeControl==null?null:before.WakeControl with{Mode=0,NextThink=0,Target=0,ActionAt=0,EndAt=0},ControllerFault=null});
        try{LimitedSummonCorpses.Retain(this);}catch{Store(before);throw;}
        Hidden=true;Combatant=null;FocusMob=null;Warmode=false;AIObject?.AITimer.Stop();
        AssassinSentryActors.Forget(this);AssassinTrapRoster.Forget(this);
    }
    internal bool CorpseProjectileTarget(PlayerMobile owner,Mobile target)=>ReleasedProjectileOwner
        && AssassinTrapTargets.Eligible(this,owner,target,()=>!Deleted&&!IsDeadBondedPet&&target is BaseCreature{Deleted:false,Alive:true,Blessed:false,IsDeadBondedPet:false,IsInvulnerable:false}
            &&target is not Server.Factions.BaseFactionGuard&&ClassCombatHooks.TargetAllowed?.Invoke(this,target)!=false&&Region.AllowHarmful(this,target));
    internal static AssassinSentryBody CreatePrepared(PlayerMobile owner,Point3D position,DateTime at,ulong seed,CombatAbility ability=CombatAbility.ChargedBoltSentry)
        =>Create(owner,position,at,seed,false,ability);
    // Actor-phase entry at a supplied valid point. Learned CBS/Lightning do45
    // invokes this after its own placement, eligibility and resource checks.
    internal static AssassinSentryBody CreateEmerging(PlayerMobile owner,Point3D position,DateTime at,ulong seed,CombatAbility ability=CombatAbility.ChargedBoltSentry)
        =>Create(owner,position,at,seed,true,ability);
    internal static AssassinSentryBody CreateCaptured(PlayerMobile owner,Point3D position,DateTime at,ulong seed,SentryCreationStats stats)
        =>Create(owner,position,at,seed,true,stats.Ability,stats);
    private static AssassinSentryBody Create(PlayerMobile owner,Point3D position,DateTime at,ulong seed,bool emerging,CombatAbility ability,SentryCreationStats captured=null)
    {
        var stats=captured??AssassinSentryCreation.Capture(owner,ability);var map=owner.Map;
        if(stats.CasterLevel!=ClassStats.Level(owner)||stats.Difficulty!=SummonDifficulties.For(map))
        {throw new InvalidOperationException("Captured sentry needs its original owner level and room difficulty");}
        if(at.Kind!=DateTimeKind.Utc || SpellHelper.IsTown(owner.Location,owner) || SpellHelper.IsTown(position,owner))
        {throw new InvalidOperationException("Prepared sentry needs a UTC clock and non-town owner/destination");}
        // Prepared fixtures retain their explicit neutral/+25 initial state.
        // Emerging actors retain S1 ENDANIM+15 and the original AI+25 event.
        at=new DateTime(at.Ticks-at.Ticks%(40*TimeSpan.TicksPerMillisecond),DateTimeKind.Utc);
        bool wake=ability==CombatAbility.WakeOfFire,inferno=ability==CombatAbility.WakeOfInferno,death=ability==CombatAbility.DeathSentry;
        var state=new SentryBodyState(owner.Serial.Value,stats,map.MapID,position,
            wake||inferno||death?null:emerging?AssassinSentryController.StartEmerging():AssassinSentryController.Start(),seed,at.AddMilliseconds(40))
            {CachedAim=new(0,0),WakeControl=wake?AssassinWakeFire.Start(emerging):null,InfernoControl=inferno?AssassinInfernoControl.Start(emerging):null,
                DeathControl=death?AssassinDeathSentryControl.Start(unchecked((int)(Core.TickCount/40)),emerging):null};Validate(state);
        var body=new AssassinSentryBody();
        try
        {
            body.Name=SkillMechanics.For(ability).Name;
            if(inferno){body.Hue=0x489;}
            body.Store(state);body.SummonMaster=owner;body.SetHits(stats.Life256/256);body.MoveToWorld(position,map);body.AIObject?.AITimer.Stop();
            AssassinTrapRoster.Register(owner,body,checked((int)AssassinSentryCreation.Values(stats).Eval("petmax")));
            AssassinSentryActors.Track(body);return body;
        }
        catch{body.Delete();throw;}
    }
    internal bool TrapTarget(PlayerMobile owner,Mobile target)=>AssassinTrapTargets.Eligible(this,owner,target,()=>base.CanBeHarmful(target,false,true));
    internal void Flash(ushort graphic, DateTime at)
    {
        if (at < _flashAfter) { return; }
        FixedEffect(graphic, 10, 5);
        _flashAfter = at.AddMilliseconds(260);
    }

    internal void PresentFrame(DateTime at)
    {
        if (Prepared is not { Retirement: null, Corpse: null } state || Hidden || !PaladinAuraVisuals.InWorld(this)) { return; }
        ushort graphic = AssassinSentryVisuals.Model(state);
        if (_visualFrame == graphic && at < _visualRenewal) { return; }
        FixedEffect(graphic, 64, 64);
        _visualFrame = graphic;
        _visualRenewal = at.AddMilliseconds(160);
    }
    internal int Passive(string name)=>Prepared.Creation.Passive(name);
    internal void RescaleDifficulty(MonsterDifficulty difficulty)
    {
        var before=Prepared;Validate(before);if(before.Creation.Difficulty==difficulty){return;}
        int life=SkillHealth.Balance256(this),maximum=SkillHealth.Maximum256(this);
        var next=AssassinSentryCreation.Rescale(before.Creation,difficulty);Store(before with{Creation=next});
        if(next.Life256!=before.Creation.Life256){SetHits(next.Life256/256);}
        SkillHealth.SetBalance256(this,SummonDifficulties.Life256(life,maximum,SkillHealth.Maximum256(this)));
    }
    internal void AdvanceController(DateTime at,bool allowActions)
    {
        if(at.Kind!=DateTimeKind.Utc){throw new ArgumentException("Sentry clock must be UTC");}
        if(Prepared?.Corpse!=null){return;}
        if(Prepared?.Retirement is{} retirement)
        {if(at>=retirement.CompletesUtc){CompleteRetirement(retirement.CompletesUtc);}return;}
        while(!Deleted && Prepared is{} before && before.NextFrameUtc<=at)
        {
            Validate(before);
            if(World.FindMobile((Serial)before.Owner) is not PlayerMobile{Alive:true,Deleted:false} owner
                || !ClassCreation.Profiles.TryGet(owner.Serial,out var profile) || profile.Class!=DiabloClass.Assassin)
            {Delete();return;}
            if(!allowActions || before.ControllerFault!=null)
            {
                // No timed expiry is established for this shot-limited sentry.
                // Offline time advances, but no AI/RNG/shot/action is replayed.
                // Discard an unfinished windup without refunding its shot.
                // A suspended body ages here too: re-asserting the saved location
                // below would rethrow every conductor frame instead of allowing
                // recovery, pinning the source clock on one displaced actor.
                long due=(at.Ticks-before.NextFrameUtc.Ticks)/(40*TimeSpan.TicksPerMillisecond)+1;
                Store(before with
                {
                    Control=before.Control==null?null:AssassinSentryController.Inactive(before.Control,checked((int)due)),
                    WakeControl=before.WakeControl==null?null:AssassinWakeFire.Inactive(before.WakeControl,checked((int)due)),
                    InfernoControl=before.InfernoControl==null?null:AssassinInfernoControl.Inactive(before.InfernoControl,checked((int)due)),
                    DeathControl=before.DeathControl==null?null:AssassinDeathSentryControl.Inactive(before.DeathControl,checked((int)due)),
                    NextFrameUtc=before.NextFrameUtc.AddTicks(checked(due*40*TimeSpan.TicksPerMillisecond))
                });
                continue;
            }
            if(Map?.MapID!=before.Map || Location!=before.Position)
            {throw new NotSupportedException("Stationary sentry was moved outside its saved location");}
            ulong seed=before.Seed;
            uint selected=0;Point2D? cached=before.CachedAim;
            // Keep the source owner-town exit while sharing a facet. Across
            // facets, approved old-facet retention uses the trap room instead.
            bool town=owner.Map==Map?SpellHelper.IsTown(owner.Location,owner):SpellHelper.IsTown(Location,this);
            if(before.Creation.Ability==CombatAbility.DeathSentry)
            {
                var npc=SentryNpcSkills.Values(312,before.Creation.Rank,before.Creation.Level,before.Creation.Skill);
                var death=AssassinDeathSentryControl.Advance(before.DeathControl,()=>!town,true,true,before.Creation.Rank,
                    ()=>AssassinSentryCreation.Shots(before.Creation),
                    ()=>
                    {
                        var target=(AssassinSentryActors.SelectTarget??throw new NotSupportedException("Sentry source target-selection service is not connected"))(this);
                        selected=target?.Serial??0;return target;
                    },
                    ()=>
                    {
                        if(World.FindMobile((Serial)selected) is not BaseCreature enemy){return null;}
                        var choice=AssassinDeathSentryCorpses.Select(this,owner,enemy,before.Creation.Rank);
                        return choice.Corpse==null?null:new DeathCorpseTarget(choice.Corpse.Serial.Value,choice.OriginalGuid,choice.Distance);
                    },
                    ()=>SourceRandom.Limited(ref seed,100)<NecromancerSummons.Source("deathsentry","aip3"),
                    (kind,id)=>
                    {
                        if(kind==DeathSentryDecision.Lightning && World.FindMobile((Serial)id) is{Deleted:false} target)
                        {cached=AssassinSentryAim.Begin(cached,new(target.X*2,target.Y*2));Direction=GetDirectionTo(target);}
                        else if(kind==DeathSentryDecision.Explode && World.FindItem((Serial)id) is{} corpse){Direction=GetDirectionTo(corpse);}
                        return true; // NPC312/324 have no start function.
                    },
                    id=>
                    {
                        var result=AssassinDeathSentryCorpses.Explode(this,World.FindItem((Serial)id) as Server.Items.Corpse);
                        if(result.Status is DeathExplosionStatus.MissingSnapshot or DeathExplosionStatus.MissingSeed)
                        {LogFactory.GetLogger(typeof(AssassinSentryBody)).Warning("Death Sentry skipped unsupported legacy corpse {Corpse}: {Status}",id,result.Status);}
                    },
                    id=>AssassinSentryLightning.DispatchDeath(this,id),npc.Param(3),npc.Param(4),
                    NecromancerSummons.Source("deathsentry","aip4"),NecromancerSummons.Source("deathsentry","aip2"));
                Store(before with{DeathControl=death,Seed=seed,CachedAim=cached,NextFrameUtc=before.NextFrameUtc.AddMilliseconds(40),
                    ControllerFault=null});
                if(death.Mode==0){BeginRetirement(before.NextFrameUtc,"source-ai");if(Prepared.NextFrameUtc<=at){AdvanceController(at,allowActions);}return;}
                AIObject?.AITimer.Stop();continue;
            }
            if(before.Creation.Ability==CombatAbility.WakeOfInferno)
            {
                var inferno=AssassinInfernoControl.Advance(before.InfernoControl,true,true,town,true,true,before.Creation.Skill("Wake of Fire Sentry"),
                    ()=>AssassinSentryCreation.Shots(before.Creation),
                    ()=>
                    {
                        var target=(AssassinSentryActors.SelectTarget??throw new NotSupportedException("Sentry source target-selection service is not connected"))(this);
                        selected=target?.Serial??0;return target;
                    },
                    ()=>SourceRandom.Limited(ref seed,100)<100,
                    ()=>
                    {
                        if(World.FindMobile((Serial)selected) is{Deleted:false} target)
                        {
                            if(target.Map!=Map){throw new NotSupportedException("Cross-map Inferno start target is not mapped");}
                            cached=AssassinSentryAim.Begin(cached,new(target.X*2,target.Y*2));
                        }
                    },
                    (target,_)=>AssassinSentryLightning.DispatchInferno(this,target));
                Store(before with{InfernoControl=inferno,Seed=seed,CachedAim=cached,NextFrameUtc=before.NextFrameUtc.AddMilliseconds(40),
                    ControllerFault=null});
                if(inferno.Mode==0){BeginRetirement(before.NextFrameUtc,"source-ai");if(Prepared.NextFrameUtc<=at){AdvanceController(at,allowActions);}return;}
                AIObject?.AITimer.Stop();continue;
            }
            if(before.Creation.Ability==CombatAbility.WakeOfFire)
            {
                var wake=AssassinWakeFire.Advance(before.WakeControl,true,true,town,true,true,
                    ()=>AssassinSentryCreation.Shots(before.Creation),
                    ()=>(AssassinSentryActors.SelectTarget??throw new NotSupportedException("Sentry source target-selection service is not connected"))(this),
                    ()=>SourceRandom.Limited(ref seed,100)<100,
                    ()=>{}, // Actor281 has no start routine. Do not borrow mode14 path setup.
                    target=>(AssassinSentryActors.DispatchWake??throw new NotSupportedException("Wake real maker/wave factory is not connected"))(this,target));
                Store(before with{WakeControl=wake,Seed=seed,NextFrameUtc=before.NextFrameUtc.AddMilliseconds(40),ControllerFault=null});
                if(wake.Mode==0){BeginRetirement(before.NextFrameUtc,"source-ai");if(Prepared.NextFrameUtc<=at){AdvanceController(at,allowActions);}return;}
                AIObject?.AITimer.Stop();continue;
            }
            var control=AssassinSentryController.Advance(before.Control,true,true,town,true,true,
                ()=>AssassinSentryCreation.Shots(before.Creation),
                ()=>
                {
                    var target=(AssassinSentryActors.SelectTarget??throw new NotSupportedException("Sentry source target-selection service is not connected"))(this);
                    selected=target?.Serial??0;return target;
                },
                ()=>SourceRandom.Limited(ref seed,100)<100,
                ()=>
                {
                    // Mode14's unit-target path preparation runs before the
                    // start service. The zero target-lead parameter keeps the
                    // raw unit cell; it is distinct from movement velocity.
                    if(World.FindMobile((Serial)selected) is{Deleted:false} target)
                    {
                        if(target.Map!=Map){throw new NotSupportedException("Cross-map sentry start target is not mapped");}
                        cached=AssassinSentryAim.Begin(cached,new(target.X*2,target.Y*2));
                    }
                    return true; // NPC306/313 have no start function; player input remains gated.
                },
                target=>(AssassinSentryActors.Dispatch??throw new NotSupportedException("Sentry real lightning projectile factory is not connected"))(this,target));
            Store(before with{Control=control,Seed=seed,CachedAim=cached,NextFrameUtc=before.NextFrameUtc.AddMilliseconds(40),
                ControllerFault=null});
            if(control.Mode==0)
            {
                if(before.Creation.Ability is CombatAbility.ChargedBoltSentry or CombatAbility.LightningSentry or CombatAbility.WakeOfInferno or CombatAbility.DeathSentry or CombatAbility.WakeOfFire)
                {BeginRetirement(before.NextFrameUtc,"source-ai");if(Prepared.NextFrameUtc<=at){AdvanceController(at,allowActions);}}
                return;
            }
            AIObject?.AITimer.Stop();
        }
    }
    internal void SuspendController(string reason)
    {if(Prepared is{} before){Store(before with{ControllerFault=reason});}}
    public override void OnAfterDelete(){LimitedSummonCorpses.Forget(this);AssassinSentryActors.Forget(this);AssassinTrapRoster.Forget(this);base.OnAfterDelete();}
    public override void OnThink(){AIObject?.AITimer.Stop();Combatant=null;FocusMob=null;Warmode=false;}
    public override void GenerateLoot(bool spawning){}
    public override bool OnBeforeDeath(){Delete();return false;}
    [AfterDeserialization]private void AfterLoad()
    {
        AIObject?.AITimer.Stop();_prepared=JsonSerializer.Deserialize<SentryBodyState>(_saved);Validate(_prepared);
        if (Name == SkillMechanics.For(_prepared.Creation.Ability).Name + " [placeholder]")
        {
            Name = SkillMechanics.For(_prepared.Creation.Ability).Name;
        }
    }

    // Check world references only after all mobiles and the trap roster have loaded.
    internal void ReconcileAfterLoad(bool registered)
    {
        if (Deleted) { return; }
        bool active = _prepared.Corpse == null && _prepared.Retirement == null;
        if (SummonMaster?.Serial.Value != _prepared.Owner || Map?.MapID != _prepared.Map ||
            (active && !registered))
        {
            Console.WriteLine($"Discarding stale sentry {Serial}: owner {SummonMaster?.Serial.Value}/{_prepared.Owner}, map {Map?.MapID}/{_prepared.Map}, position {Location}/{_prepared.Position}, active {active}, registered {registered}");
            Delete();
            return;
        }
        // Native displacement can also affect retired bodies outside the roster.
        // The validated cast tile remains authoritative for stationary traps.
        if (Location != _prepared.Position)
        {
            Console.WriteLine($"Restoring stationary sentry {Serial} from {Location} to {_prepared.Position}, corpse={_prepared.Corpse != null}");
            Location = _prepared.Position;
        }
        if (_prepared.Corpse == null) { AssassinSentryActors.Track(this); }
    }
}

public static class AssassinSentryActors
{
    private static readonly ILogger Log=LogFactory.GetLogger(typeof(AssassinSentryActors));
    private static readonly Dictionary<Serial,AssassinSentryBody> Active=new();
    // The mapped selector and real projectile factory are bound at Initialize.
    // Orchestration fixtures can replace these explicitly scoped services.
    internal static Func<AssassinSentryBody,SentryTarget?> SelectTarget;
    internal static Action<AssassinSentryBody,uint> Dispatch;
    // Default real factory; orchestration fixtures can replace it explicitly.
    internal static Action<AssassinSentryBody,uint> DispatchWake;
    public static void Initialize()
    {
        AssassinSentryWorldTargets.PrimaryPath??=AssassinSentryUnitPath.Probe;
        SelectTarget??=AssassinSentryWorldTargets.Select;Dispatch??=DispatchLightning;DispatchWake??=AssassinWakeFireMissiles.Dispatch;
    }
    private static void DispatchLightning(AssassinSentryBody body,uint target)
    {
        if(body.Prepared.Creation.Ability==CombatAbility.LightningSentry){AssassinSentryLightning.Dispatch(body,target);}
        else if(body.Prepared.Creation.Ability==CombatAbility.ChargedBoltSentry){AssassinSentryBolts.Dispatch(body,target);}
        else{throw new NotSupportedException("Unsupported sentry sequence projectile supplier");}
    }
    internal static void Track(AssassinSentryBody body){if(body.Prepared.Corpse==null){Active[body.Serial]=body;}}
    internal static void Forget(AssassinSentryBody body)=>Active.Remove(body.Serial);
    internal static AssassinSentryBody[] Actors()=>Active.Values.Where(x=>!x.Deleted).ToArray();
    internal static void AdvanceAt(AssassinSentryBody body,DateTime at)
    {
        try{body.AdvanceController(at,AssassinTrapRoster.Fighting(body.Prepared.Owner));}
        catch(Exception e)
        {
            // Log once per fault transition. A state that cannot retain the
            // fault, or one repeating it while still pinned to this frame, is
            // disabled from the conductor so a single bad actor cannot spin
            // the source clock forever.
            try
            {
                if(body.Prepared?.ControllerFault!=e.Message)
                {
                    Log.Error(e,"Prepared sentry controller suspended: {Serial}",body.Serial);
                    body.SuspendController(e.Message);
                }
                else if(body.Prepared is{} pinned&&pinned.NextFrameUtc<=at){Forget(body);}
            }
            catch{Forget(body);}
            return;
        }
        body.PresentFrame(at);
    }
    internal static void Tick(DateTime at)
    {
        AssassinTrapRoster.SweepOwners();
        foreach(var body in Active.Values.Where(x=>!x.Deleted).OrderByDescending(x=>x.Serial.Value).ToArray())
        {
            AdvanceAt(body,at);
        }
    }
}
