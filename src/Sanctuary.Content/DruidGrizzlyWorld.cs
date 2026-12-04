// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Server;
using Server.Logging;
using Server.Mobiles;
using Server.Spells;
namespace Sanctuary;

internal sealed record GrizzlyWorldState(int Map,ActorMotionState Motion,ulong Seed,DateTime NextUtc,
    int Frame=0,int Mode=8,int NextThink=25,int ActionAt=0,int EndAt=38,uint Target=0,
    bool Teleport=false,Point2D TeleportPoint=default,int PathOverride=0,int VelocityBonus=0,int PathBudget=0,
    int StrikeRequests=0,uint PendingStrikeTarget=0,int PendingStrikeFrame=0,int PendingStrikeRank=0,string Fault=null,int MovingBonus=0,
    GrizzlyHitResult LastHit=null,int Hits=0,int AttackSpeed=0,int DeferredThinks=0,BeastAttackStats? AttackPacket=null,int RememberedOwner=0,
    GrizzlySequenceState Sequence=null,int PreparedChance=0,bool BlockMode=false,int Sequences=0,int NextRushFrame=0)
{
    public string Profile{get;init;}="grizzly-ai112-native-ground-fit-mode-sequence-v1";
    public string AttackThinkPolicy{get;init;}="grizzly-busy-continuation-provisional-v1";
}

// Saved AI112movement,ordinary physical hit and prepared BearSmite backend. This factory
// also serves learned casting; remaining exact current event/geometry limits are explicit.
// Native fit/LOS and facet-wide room projection remain geometry adapters.
internal static class DruidGrizzlyWorld
{
    internal static GrizzlyWorldState Copy(GrizzlyWorldState s)=>s with{Motion=s.Motion with{Points=[..s.Motion.Points],SavedSteps=[..s.Motion.SavedSteps]}};
    internal static void Validate(GrizzlyWorldState s)
    {
        if(s?.Motion?.Points==null||s.Motion.SavedSteps==null||s.Map<0||s.Map>=Map.Maps.Length||Map.Maps[s.Map]==null||Map.Maps[s.Map]==Map.Internal
            ||s.NextUtc.Kind!=DateTimeKind.Utc||s.Frame<0||s.Frame>int.MaxValue-100||s.Mode is not(1 or 2 or 4 or 8 or 14 or 15)
            ||s.NextRushFrame<0||s.Mode==15&&(s.Target==0||s.NextRushFrame<=s.Frame)
            ||s.NextThink<0||s.NextThink!=0&&s.NextThink<=s.Frame||s.ActionAt<0||s.ActionAt!=0&&s.ActionAt<=s.Frame
            ||s.EndAt<0||s.EndAt!=0&&s.EndAt<=s.Frame||s.PathOverride is not(0 or 1 or 7 or 13 or 15)
            ||s.VelocityBonus is <-126 or >126||s.MovingBonus is <-126 or >126||s.PathBudget is <0 or >77||s.StrikeRequests<0
            ||s.PendingStrikeRank is <0 or >255||s.Profile!="grizzly-ai112-native-ground-fit-mode-sequence-v1"
            ||s.Hits<0||s.Hits>s.StrikeRequests||s.AttackSpeed is <0 or >32767||s.Sequences<0||s.RememberedOwner<0
            ||s.AttackPacket is{} packet&&(packet.Rank is <0 or >255||packet.Minimum<0||packet.Maximum<packet.Minimum||packet.Attack<0)
            ||s.DeferredThinks<0||s.DeferredThinks>s.Frame||s.AttackThinkPolicy!="grizzly-busy-continuation-provisional-v1"
            ||s.PreparedChance is <0 or >95
            ||s.LastHit is{} hit&&(!Enum.IsDefined(hit.Outcome)||hit.Chance is <0 or >95||hit.Physical256<0||hit.Total256<0||hit.Cold256<0||hit.Fire256<0||hit.Lightning256<0||hit.LifeLost<0)
            ||s.Mode==1&&(s.ActionAt!=0||s.EndAt!=0||s.Teleport)
            ||s.Mode is 2 or 15&&((s.Motion.Flags&0x20)==0||s.ActionAt!=0||s.EndAt!=0)
            ||s.Mode==4&&(s.EndAt==0||s.Target==0||s.AttackPacket==null)
            ||s.Mode==14&&(s.Sequence==null||s.Target==0||s.Sequence.Target!=s.Target||s.AttackPacket==null||s.ActionAt!=0||s.EndAt!=0||s.NextThink!=0)
            ||s.Mode!=14&&s.Sequence!=null||s.Teleport&&s.Mode!=8)
        {throw new InvalidDataException("Invalid saved Grizzly world state");}
        if(s.Sequence!=null){DruidGrizzlySequence.Validate(s.Sequence);if(s.Sequence.Mode!=14){throw new InvalidDataException("Completed sequence retained in Grizzly world");}}
        var p=Cell(s);var map=Map.Maps[s.Map];
        if(p.X<=0||p.Y<=0||p.X>=map.Width*2||p.Y>=map.Height*2){throw new InvalidDataException("Grizzly source pose outside its world facet");}
        SourceActorMotion.Advance(s.Motion with{Flags=s.Motion.Flags&~0x20},(_,_)=>throw new InvalidOperationException());
    }
    internal static DruidGrizzlyBody Create(PlayerMobile owner,Point3D point,DateTime at,ulong seed)
    {
        var body=DruidGrizzlyBody.CreatePrepared(owner,point,at);
        try
        {
            var state=new GrizzlyWorldState(owner.Map.MapID,DruidRavenMotion.Center(point.X*2,point.Y*2),seed,at.AddMilliseconds(40),EndAt:DruidWolfGeometry.Clock("S1",source:"druidbear-animation").End);
            body.RestorePrepared(body.Prepared with{Controller=state});PetOwnerRoutes.For(owner,at);DruidGrizzlies.Track(body);return body;
        }
        catch{body.Delete();throw;}
    }
    internal static Point2D Cell(GrizzlyWorldState s)=>DruidRavenMotion.Cell(s.Motion);
    private static GrizzlyWorldState Neutral(GrizzlyWorldState s,int delay=15)=>s with{Mode=1,NextThink=checked(s.Frame+Math.Max(1,delay)),
        ActionAt=0,EndAt=0,Teleport=false,AttackPacket=null,Sequence=null,PreparedChance=0,BlockMode=false,Motion=DruidWolfGeometry.Stop(s.Motion)};
    internal static GrizzlyWorldState Park(GrizzlyWorldState s)=>Neutral(s,1) with{PathOverride=0,VelocityBonus=0,PathBudget=0};
    private static void Store(DruidGrizzlyBody body,GrizzlyWorldState s)
    {body.RestorePrepared(body.Prepared with{Controller=s,NextRecoveryUtc=s.NextUtc});}
    private static bool Point(DruidGrizzlyBody body,Point2D cell,out Point3D point)=>PetGroundWorld.Point(body,cell,out point);
    private static int Collision(DruidGrizzlyBody body,int x,int y)=>Point(body,new(x,y),out _)?0:0x3c01;
    internal static bool Eligible(DruidGrizzlyBody body,PlayerMobile owner,Mobile target)=>target is BaseCreature creature
        && target is{Alive:true,Deleted:false} && target.Map==body.Map && !target.Blessed && target.CanBeDamaged()
        && creature is not BaseVendor && CreatureProfiles.For(creature).Traits.Size is >=0 and <=3 && Math.Abs(target.Z-body.Z)<16
        && ClassCombat.IsHostile(owner,target) && !SpellHelper.IsTown(target.Location,owner) && body.CanBeHarmful(target,false);
    private static bool Visible(DruidGrizzlyBody body,Mobile target)=>body.CanSee(target) && body.InLOS(target);
    private static bool Melee(DruidGrizzlyBody body,GrizzlyWorldState s,Mobile target)=>target is BaseCreature creature
        && DruidWolfGeometry.MeleeDistance(Cell(s),PetOwnerRoutes.Cell(target),2,CreatureProfiles.For(creature).Traits.Size.Value)<=2 && Visible(body,target);
    private static Mobile Primary(DruidGrizzlyBody body,PlayerMobile owner,GrizzlyWorldState s)
    {
        var prior=World.FindMobile((Serial)s.Target);
        if(Eligible(body,owner,prior) && DruidWolfGeometry.Full(Cell(s),PetOwnerRoutes.Cell(prior))<=24+PetCombatRanges.BonusSourceCells && Visible(body,prior)){return prior;}
        Mobile chosen=null;int best=25+PetCombatRanges.BonusSourceCells;
        foreach(var candidate in body.Map.GetMobilesInRange<BaseCreature>(body.Location,12+PetCombatRanges.BonusTiles))
        {
            if(!Eligible(body,owner,candidate)){continue;}
            int distance=DruidWolfGeometry.Full(Cell(s),PetOwnerRoutes.Cell(candidate));
            if((distance<best || distance==best && chosen!=null && candidate.Serial.Value<chosen.Serial.Value) && Visible(body,candidate))
            {chosen=candidate;best=distance;}
        }
        return chosen;
    }
    private static GrizzlyWorldState Relocate(DruidGrizzlyBody body,GrizzlyWorldState s,Point3D point,Map map)
    {
        body.MoveToWorld(point,map);body.AIObject?.AITimer.Stop();
        return s with{Map=map.MapID,Motion=DruidRavenMotion.Center(point.X*2,point.Y*2)};
    }
    private static bool Path(DruidGrizzlyBody body,ref GrizzlyWorldState s,Point2D target,bool run,bool deleteOnFailure=false)
    {
        if(target.X<=0 || target.Y<=0 || target.X>=body.Map.Width*2 || target.Y>=body.Map.Height*2)
        {if(deleteOnFailure){s=s with{NextThink=0};}return false;}
        int type=s.PathOverride==0?13:s.PathOverride,budget=s.PathBudget==0?5:s.PathBudget,bonus=s.VelocityBonus;
        s=s with{PathOverride=0,VelocityBonus=0,PathBudget=0};
        int speed=MovementSpeed(body,run,bonus);
        int flags=type==13?0x100:type==15?0x800:0;
        var motion=s.Motion with{PathType=type,Flags=flags,Velocity=speed,MaximumVelocity=speed,Acceleration=0,AccelerationCounter=0,Points=[],Index=0,Distance=budget};
        var path=SourceActorPath.Initialize(new(motion,target,motion.FinalTarget),budget,new(1,1,body.Map.Width*2-1,body.Map.Height*2-1),(x,y)=>Collision(body,x,y));
        if(path.Motion.Points.Length==0 || (path.Motion.Flags&0x20)==0)
        {
            if(type is 2 or 7 or 13)
            {s=s with{PathOverride=15,PathBudget=budget,VelocityBonus=bonus};return Path(body,ref s,target,run,deleteOnFailure);}
            if(deleteOnFailure){s=s with{NextThink=0};}return false;
        }
        body.Direction=body.GetDirectionTo(new Point3D((target.X+1)/2,(target.Y+1)/2,body.Z));
        s=s with{Mode=run?15:2,NextThink=0,ActionAt=0,EndAt=0,Teleport=false,AttackPacket=null,Sequence=null,PreparedChance=0,BlockMode=false,Motion=path.Motion,MovingBonus=bonus};return true;
    }
    private static int MovementSpeed(DruidGrizzlyBody body,bool rush,int bonus)
    {
        // The bear has one ground gait. Its run velocity supplies the burst.
        int pace=NecromancerSummons.Source("druidbear",rush?"Run":"Velocity");
        return SourceActorMotion.Speed(pace,NecromancerSummons.Source("druidbear-animation","WLSpeed"),
            100+bonus+PaladinVigor.VelocityPercent(body)-GearEffects.MovementSlow(body),0).Velocity;
    }

    private static void Approach(DruidGrizzlyBody body,ref GrizzlyWorldState s,Mobile target)
    {
        s=s with{Target=target.Serial.Value};
        bool rush=s.Frame>=s.NextRushFrame && body.InRange(target,Celeste.ChargeRange)
            && NecromancerEffects.Curse(body)?.Ability!=CombatAbility.Decrepify;
        if(rush){s=s with{VelocityBonus=0,PathBudget=40};}
        if(!Path(body,ref s,PetOwnerRoutes.Cell(target),rush)){s=Neutral(s,5);return;}
        if(rush){s=s with{NextRushFrame=s.Frame+Celeste.ChargeCooldownFrames};}
        else{s=s with{NextThink=s.Frame+5};}
    }

    private static void Velocity(ref GrizzlyWorldState s,int type,int speed,int budget)
    {
        // The source setter preserves existing fields when passed zero.
        s=s with{PathOverride=type==0?s.PathOverride:type,VelocityBonus=speed==0?s.VelocityBonus:speed,PathBudget=budget==0?s.PathBudget:Math.Min(77,budget)};
    }
    private static uint Draw(ref GrizzlyWorldState s)
    {ulong seed=s.Seed;uint result=SourceRandom.Roll(ref seed);s=s with{Seed=seed};return result;}
    private static Point2D Wander(ref GrizzlyWorldState s,Point2D target,int distance)
    {
        bool first=(Draw(ref s)&1)!=0;int small=distance<=0?0:(int)(Draw(ref s)%(uint)distance);
        int x=first?distance:small,y=first?small:distance;
        if((Draw(ref s)&1)!=0){x=-x;}if((Draw(ref s)&1)!=0){y=-y;}
        return new(target.X+x,target.Y+y);
    }
    private static int Room(DruidGrizzlyBody body,Point2D p)=>PetGroundWorld.Room(body,p);
    private static GrizzlyWorldState Think(DruidGrizzlyBody body,PlayerMobile owner,GrizzlyWorldState initial,DateTime at)
    {
        var s=initial with{NextThink=0};var primary=Primary(body,owner,s);Mobile potential=owner.Combatant;
        if(!Eligible(body,owner,potential)){potential=World.FindMobile(ClassCombat.For(owner).Target);}
        if(!Eligible(body,owner,potential)){potential=null;}
        var route=PetOwnerRoutes.For(owner,at);var ownerCell=PetOwnerRoutes.Cell(owner);
        bool ownerMoving=ClassMovement.IsMoving(owner,Core.TickCount);int mode=ownerMoving?(ClassMovement.IsRunning(owner,Core.TickCount)?3:2):1;
        int heading=DruidWolfGeometry.NativeHeading(owner.Direction);var offset=DruidWolfGeometry.Offset(heading);
        var end=ownerMoving?new Point2D(ownerCell.X+offset.X*2,ownerCell.Y+offset.Y*2):ownerCell;
        PetMoveContext Context()=>new(Cell(s),ownerCell,end,end,mode,DruidWolfGeometry.Full(Cell(s),ownerCell),
            (owner.AllFollowers??[]).OfType<BaseCreature>().Count(x=>x is{Alive:true,Deleted:false}&&PersistentMinions.Active(owner,x)),
            ownerMoving?heading:0,route.Cursor,route.Trail,route.LastTeleport);
        int Action(PetMoveRequest request)
        {
            var point=new Point2D(request.A,request.B);
            switch(request.Kind)
            {
                case PetMoveKind.Velocity:Velocity(ref s,request.A==1?7:request.A,request.B,request.C);return 0;
                case PetMoveKind.VelocityParameters:Velocity(ref s,request.A,request.B,request.C);return 0;
                case PetMoveKind.WalkDelete:return Path(body,ref s,point,false,true)?1:0;
                case PetMoveKind.RunDelete:return Path(body,ref s,point,true,true)?1:0;
                case PetMoveKind.Walk:return Path(body,ref s,point,false)?1:0;
                case PetMoveKind.Run:return Path(body,ref s,point,true)?1:0;
                case PetMoveKind.Wander:return Path(body,ref s,Wander(ref s,ownerCell,request.A),false)?1:0;
                case PetMoveKind.DeleteThink:s=s with{NextThink=0};return 0;
                case PetMoveKind.Idle:s=Neutral(s,request.A);return 0;
                case PetMoveKind.MoveUnit:
                    if(Point(body,point,out var native)){s=Relocate(body,s,native,body.Map);return 1;}return 0;
                case PetMoveKind.Refresh:case PetMoveKind.MarkTeleported:return 0;
                case PetMoveKind.CountOthers:
                    return (owner.AllFollowers??[]).OfType<BaseCreature>().Count(x=>x!=body&&x is{Alive:true,Deleted:false}&&x.Map==body.Map&&DruidWolfGeometry.Full(Cell(s),PetOwnerRoutes.Cell(x))<=1);
                case PetMoveKind.Escape:
                    if(request.A>5){Velocity(ref s,0,0,request.A);}var cell=Cell(s);
                    return Path(body,ref s,new(cell.X+request.A*Math.Sign(cell.X-ownerCell.X),cell.Y+request.A*Math.Sign(cell.Y-ownerCell.Y)),false,request.B!=0)?1:0;
                case PetMoveKind.WalkOwner:return Path(body,ref s,Wander(ref s,ownerCell,request.A),false)?1:0;
                default:throw new NotSupportedException("Unsupported Grizzly movement tactic");
            }
        }
        uint Random()=>Draw(ref s);int Percent()=>(int)(Draw(ref s)%100);
        var services=new PetMoveServices(Action,p=>Room(body,p),p=>DruidWolfGeometry.NoSize(Cell(s),p),DruidWolfGeometry.Offset,Random,Percent,
            ()=>Point(body,ownerCell,out _)?ownerCell:null,p=>Room(body,p)!=0);
        bool Move(int kind,bool run,int speed,int leash)=>SourcePetMovement.Move(Context(),services,kind,run,speed,leash);
        void Request(SpiritWolfAiRequest request)
        {
            switch(request.Kind)
            {
                case 0:s=Neutral(s,request.A);break;
                case 4:s=s with{NextThink=s.Frame+Math.Max(1,request.A)};break;
                case 6:
                    var enemy=World.FindMobile((Serial)(uint)request.B);if(enemy!=null){body.Direction=body.GetDirectionTo(enemy);}
                    body.Animate(5, 4, 1, true, false, 0);
                    int attackSpeed=SourceAttackRate.Speed(NecromancerSummons.Source("druidbear-animation","A1Speed"),0,SourceAttackRate.WolfRate(body));
                    var attack=DruidWolfGeometry.Clock("A1",attackSpeed,"druidbear-animation");
                    var packet=DruidBeastAttackStats.Capture(DruidBeastAttackStats.Values(body,owner,CombatAbility.SummonGrizzly),body.SummonDifficulty,4);
                    s=s with{Mode=4,ActionAt=attack.Action==0?0:s.Frame+attack.Action,EndAt=s.Frame+attack.End,NextThink=0,AttackSpeed=attackSpeed,
                        Target=(uint)request.B,Teleport=false,AttackPacket=packet,Sequence=null,PreparedChance=0,BlockMode=false,Motion=DruidWolfGeometry.Stop(s.Motion)};break;
                case 8:Velocity(ref s,request.A,request.B,request.C);break;
                case 14:
                    var target=World.FindMobile((Serial)(uint)request.A);
                    if(target!=null){Approach(body,ref s,target);}break;
                case 15:
                    if(request.A!=326){throw new NotSupportedException("Unmapped Grizzly sequence skill");}
                    var selected=World.FindMobile((Serial)(uint)request.B) as BaseCreature;
                    if(selected!=null){body.Direction=body.GetDirectionTo(selected);}
                    int speed=SourceAttackRate.Speed(NecromancerSummons.Source("druidbear-animation","A2Speed"),0,SourceAttackRate.WolfRate(body));
                    s=s with{Mode=14,NextThink=0,ActionAt=0,EndAt=0,AttackSpeed=speed,Target=(uint)request.B,Teleport=false,
                        AttackPacket=DruidBeastAttackStats.Capture(DruidBeastAttackStats.Values(body,owner,CombatAbility.SummonGrizzly),body.SummonDifficulty,14),Motion=DruidWolfGeometry.Stop(s.Motion)};
                    ulong seed=s.Seed;int chance=0;bool blockMode=false;int npcRank=checked(1+BattleCommand.Bonus(body));
                    var sequence=DruidGrizzlySequence.Enter(npcRank,speed,s.Target,()=>DruidGrizzlyHit.Prepare(body,owner,s,selected,true,npcRank,ref seed,out chance,out blockMode));
                    s=s with{Seed=seed};
                    if(sequence==null){s=Neutral(s,1);}
                    else
                    {
                        body.Animate(5, 4, 1, true, false, 0);
                        s=s with{Sequence=sequence,PreparedChance=chance,BlockMode=blockMode,Sequences=checked(s.Sequences+1)};
                    }
                    break;
                default:throw new NotSupportedException("Unsupported Grizzly AI112 request");
            }
        }
        var context=new SpiritWolfAiContext(true,s.RememberedOwner,true,(int)owner.Serial.Value,ownerCell.X,ownerCell.Y,SpellHelper.IsTown(body.Location,owner),
            primary==null?0:(int)primary.Serial.Value,potential==null?0:(int)potential.Serial.Value,primary!=null,potential!=null&&Visible(body,potential),
            potential==null?0:DruidWolfGeometry.NoSize(ownerCell,PetOwnerRoutes.Cell(potential)),DruidWolfGeometry.UnitDistance(ownerCell,Cell(s),2,2),mode,true,
            Melee(body,s,primary??potential),body.SummonDifficulty,primary==null?0:DruidWolfGeometry.UnitDistance(ownerCell,PetOwnerRoutes.Cell(primary),2,CreatureProfiles.For((BaseCreature)primary).Traits.Size.Value),
            NecromancerSummons.Source("druidbear","Velocity"),NecromancerSummons.Source("druidbear","Run"),PetCombatRanges.BonusSourceCells);
        try
        {
            int remembered=DruidGrizzlyAi.Think(context,new(Request,Move,_=>(int)(Draw(ref s)%100)));
            s=s with{RememberedOwner=remembered};
        }
        catch(Exception e){Store(body,Park(s) with{Fault=e.Message});throw;}
        if(s.NextThink==0 && s.Mode is not(2 or 4 or 8 or 14 or 15)){s=s with{NextThink=s.Frame+15};}
        return s;
    }
    internal static void Advance(DruidGrizzlyBody body,DateTime at,bool actions)
    {
        if(at.Kind!=DateTimeKind.Utc){throw new ArgumentException("Grizzly world clock must be UTC");}
        if(body.Deleted || body.Prepared is not{Controller:{} s} prepared || s.Fault!=null || s.NextUtc>at){return;}
        if(body.ControlMaster is not PlayerMobile{Alive:true,Deleted:false} owner || owner.Serial.Value!=prepared.Owner){body.Delete();return;}
        if(body.ControllerLoaded)
        {
            body.ControllerLoaded=false;long skipped=(at-s.NextUtc).Ticks/TimeSpan.FromMilliseconds(40).Ticks+1;
            Store(body,Park(s with{Frame=checked(s.Frame+(int)skipped),NextUtc=s.NextUtc.AddMilliseconds(skipped*40)}));return;
        }
        if(!PersistentMinions.Active(owner,body) || !body.Permitted(owner) || !actions || owner.Map==null || owner.Map==Map.Internal)
        {
            if(!PersistentMinions.Active(owner,body)||!body.Permitted(owner)){PersistentMinions.ParkClass(owner,DiabloClass.Druid);}else{PersistentMinions.Suspend(owner);}
            s=body.Prepared.Controller;long count=(at-s.NextUtc).Ticks/TimeSpan.FromMilliseconds(40).Ticks+1;
            s=Park(s with{Frame=checked(s.Frame+(int)count),NextUtc=s.NextUtc.AddMilliseconds(count*40)});Store(body,s);return;
        }
        if(body.Map==Map.Internal){PersistentMinions.Resume(owner);if(body.Map==Map.Internal){return;}}
        if(body.Map!=owner.Map)
        {
            if(!Teleportation.Space(owner.Map,owner.Location,body,true)){return;}
            s=Neutral(Relocate(body,s,owner.Location,owner.Map),1);
        }
        if(s.Map!=body.Map.MapID || body.X!=(Cell(s).X+1)/2 || body.Y!=(Cell(s).Y+1)/2)
        {s=Neutral(s with{Map=body.Map.MapID,Motion=DruidRavenMotion.Center(body.X*2,body.Y*2)},1);}
        while(!body.Deleted && s.NextUtc<=at)
        {
            var frameAt=s.NextUtc;s=s with{Frame=checked(s.Frame+1),NextUtc=s.NextUtc.AddMilliseconds(40)};
            if(body.Poisoned==false && TimedEffects.CanRegenerateHits(body) && !SkillHealth.Full(body))
            {SkillHealth.Heal(body,BattleOrders.Regeneration256(body));}
            if(body.Frozen || body.Paralyzed || CreatureHitRecovery.Remaining(body)>0||SourceKnockbacks.Remaining(body)>0)
            {s=Park(s);Store(body,s);continue;}
            if(s.Mode==15)
            {
                var target=World.FindMobile((Serial)s.Target);
                if(s.Frame>=s.NextRushFrame-Celeste.ChargeCooldownFrames+Celeste.ChargeDurationFrames
                    || !Eligible(body,owner,target) || !Visible(body,target) || Melee(body,s,target)
                    || NecromancerEffects.Curse(body)?.Ability==CombatAbility.Decrepify
                    || !body.InRange(owner,18+PetCombatRanges.BonusTiles))
                    s=Neutral(s,1);
                else if(s.Motion.FinalTarget!=PetOwnerRoutes.Cell(target))
                {
                    s=s with{PathBudget=40};
                    if(!Path(body,ref s,PetOwnerRoutes.Cell(target),true)){s=Neutral(s,1);}
                }
            }
            if(s.Mode is 2 or 15)
            {
                int speed=MovementSpeed(body,s.Mode==15,s.MovingBonus);
                s=s with{Motion=s.Motion with{Velocity=speed,MaximumVelocity=speed}};
                var moved=SourceActorMotion.Advance(s.Motion,(x,y)=>Collision(body,x,y));s=s with{Motion=moved.State};
                if(!moved.Moving){s=Neutral(s,1);}
                if(Point(body,Cell(s),out var position) && body.Location!=position){body.MoveToWorld(position,body.Map);}
            }
            if(s.ActionAt==s.Frame)
            {
                if(s.Mode==8 && s.Teleport)
                {if(Point(body,s.TeleportPoint,out var destination)){s=Relocate(body,s,destination,body.Map);}s=s with{ActionAt=0,Teleport=false};}
                else if(s.Mode==4)
                {
                    var prior=body.Prepared.Controller;ulong seed=s.Seed;
                    var hit=DruidGrizzlyHit.Ordinary(body,owner,s,World.FindMobile((Serial)s.Target) as BaseCreature,ref seed);
                    if(body.Deleted){return;}
                    s=s with{ActionAt=0,StrikeRequests=checked(s.StrikeRequests+1),PendingStrikeTarget=s.Target,PendingStrikeFrame=s.Frame,
                        PendingStrikeRank=s.AttackPacket.Value.Rank,Seed=seed,LastHit=hit,Hits=checked(s.Hits+(hit.Outcome==GrizzlyHitOutcome.Hit?1:0))};
                    if(!ReferenceEquals(body.Prepared.Controller,prior)){s=Park(s);}
                }
            }
            if(s.Mode==14)
            {
                var prior=body.Prepared.Controller;
                var sequence=DruidGrizzlySequence.Advance(s.Sequence,(target,packet)=>
                {
                    ulong seed=s.Seed;
                    var hit=DruidGrizzlyHit.Release(body,owner,s,World.FindMobile((Serial)target) as BaseCreature,packet,s.PreparedChance,s.BlockMode,true,ref seed);
                    if(body.Deleted){return true;}
                    s=s with{StrikeRequests=checked(s.StrikeRequests+1),PendingStrikeTarget=target,PendingStrikeFrame=s.Frame,
                        PendingStrikeRank=s.AttackPacket.Value.Rank,Seed=seed,LastHit=hit,Hits=checked(s.Hits+(hit.Outcome==GrizzlyHitOutcome.Hit?1:0))};
                    return true;
                });
                if(body.Deleted){return;}
                if(!ReferenceEquals(body.Prepared.Controller,prior)){s=Park(s);}
                else{s=sequence.Mode==1?Neutral(s):s with{Sequence=sequence};}
            }
            if(s.Mode is 4 or 8 && s.EndAt==s.Frame)
            {int next=s.NextThink>s.Frame?s.NextThink:s.Frame+15;s=Neutral(s) with{NextThink=next};}
            if(s.NextThink==s.Frame)
            {
                if(s.Mode==4 && s.EndAt>s.Frame)
                {
                    // Use the provisional shared-beast busy continuation;
                    // the direct observation was Spirit Wolf. Exact modern
                    // Grizzly busy/neutral cadence remains unverified.
                    s=s with{NextThink=0,DeferredThinks=checked(s.DeferredThinks+1)};
                }
                else{s=Think(body,owner,s.Mode==2?Neutral(s,1):s,frameAt);}
            }
            Store(body,s);body.AIObject?.AITimer.Stop();
        }
    }
    internal static void Fault(DruidGrizzlyBody body,string reason)
    {if(body.Prepared?.Controller is{} s){Store(body,Park(s) with{Fault=reason});}}
}

internal static class DruidGrizzlies
{
    private static readonly ILogger Log=LogFactory.GetLogger(typeof(DruidGrizzlies));
    private static readonly HashSet<DruidGrizzlyBody> Bodies=new();
    internal static void Track(DruidGrizzlyBody body)=>Bodies.Add(body);
    internal static void Forget(DruidGrizzlyBody body)=>Bodies.Remove(body);
    internal static DruidGrizzlyBody[] For(PlayerMobile p)=>(p.AllFollowers??[]).OfType<DruidGrizzlyBody>().Where(x=>x is{Alive:true,Deleted:false}&&x.ControlMaster==p).ToArray();
    internal static void Enforce(PlayerMobile owner)
    {
        var bodies=For(owner).Where(b=>b.Prepared.LearnedCast).OrderBy(BattleCommand.PetOrder).ThenBy(b=>b.Serial.Value).ToArray();
        int limit=DruidGrizzlyStats.Limit(SkillMechanics.Values(owner,CombatAbility.SummonGrizzly));
        foreach(var body in bodies.Take(Math.Max(0,bodies.Length-limit))){body.Delete();}
    }
    public static void Initialize()=>Timer.StartTimer(TimeSpan.FromMilliseconds(40),TimeSpan.FromMilliseconds(40),()=>Tick(TimedEffects.Now));
    internal static void Tick(DateTime at,bool? actions=null)
    {
        var active=new List<DruidGrizzlyBody>();var owners=new HashSet<PlayerMobile>();
        foreach(var body in Bodies.ToArray())
        {
            if(body.Deleted){Forget(body);continue;}
            try
            {
                if(body.Prepared.LearnedCast && body.ControlMaster is PlayerMobile owner && owners.Add(owner)
                    && PersistentMinions.Active(owner,body) && body.Permitted(owner)){Enforce(owner);}
                if(body.Deleted){continue;}
                bool allowed=actions??body.ControlMaster?.NetState is{Running:true};
                if(allowed){active.Add(body);}else{DruidGrizzlyWorld.Advance(body,at,false);}
            }
            catch(Exception e){DruidGrizzlyWorld.Fault(body,e.Message);Log.Error(e,"Grizzly world controller refused unsupported context for {Serial}",body.Serial);}
        }
        // Consume due actors in shared frame order so one pet cannot expire
        // the owner's teleport marker before another pet's earlier frame.
        var stalled=new HashSet<DruidGrizzlyBody>();
        while(true)
        {
            var due=active.Where(b=>!b.Deleted&&!stalled.Contains(b)&&b.Prepared.Controller is{Fault:null} c&&c.NextUtc<=at)
                .OrderBy(b=>b.Prepared.Controller.NextUtc).ThenBy(b=>b.Serial.Value).FirstOrDefault();
            if(due==null){break;}var before=due.Prepared.Controller.NextUtc;
            try{DruidGrizzlyWorld.Advance(due,before,true);if(!due.Deleted&&due.Prepared.Controller.NextUtc==before){stalled.Add(due);}}
            catch(Exception e){DruidGrizzlyWorld.Fault(due,e.Message);Log.Error(e,"Grizzly world controller refused unsupported context for {Serial}",due.Serial);}
        }
    }
}
