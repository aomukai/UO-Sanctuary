// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using Server;
using Server.Mobiles;
namespace Sanctuary;

internal sealed record ValkyrieGroundMotionState(int WalkVelocityPercent,int RunVelocityPercent,SkeletonWorldState World,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]int? AttackRate=null)
{
    public string Profile{get;init;}="valkyrie-original-ground-motion-v1";
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string StartupProfile{get;init;}
}

// Saved actual source-mode ownership on the shared ground conductor. Rate
// bases are explicit captured inputs;modern initializer/run-list defaults and
// original item-event/contact delivery are not inferred by this admission.
internal static class ValkyrieGroundMotion
{
    internal const string Profile="valkyrie-original-ground-motion-v1";
    internal static ValkyrieGroundMotionState Copy(ValkyrieGroundMotionState state)=>state==null?null:state with{
        World=state.World with{Controller=state.World.Controller with{Motion=state.World.Controller.Motion with{
            Points=(Point2D[])state.World.Controller.Motion.Points.Clone(),SavedSteps=(Point2D[])state.World.Controller.Motion.SavedSteps.Clone()}}}};
    internal static void Validate(ValkyrieGroundMotionState state,uint owner)
    {
        if(state is not{Profile:Profile,World.Controller:not null}||state.World.Owner!=owner
            ||state.WalkVelocityPercent is <-10000 or >10000||state.RunVelocityPercent is <-10000 or >10000
            ||state.AttackRate is <-10000 or >10000||state.StartupProfile is not(null or ValkyrieStartup.Profile)||state.World.Controller.Profile!=Profile
            ||(state.AttackRate==null&&(state.World.Controller.Mode is not(1 or 2 or 15)||state.World.Controller.Attempts!=0||state.World.Controller.Hits!=0))
            ||(state.AttackRate!=null&&state.World.Controller.Mode is not(1 or 2 or 4 or 15)))
        {throw new InvalidDataException("Invalid supplied Valkyrie ground motion context");}
        IronGolemWorld.Validate(state.World.Controller with{Profile="prepared-necropet-ground-fit-equipment-clock-v1"},run:true);
    }
    internal static void Activate(AmazonValkyrieBody body,int walkVelocityPercent,int runVelocityPercent,DateTime at)
        =>Activate(body,walkVelocityPercent,runVelocityPercent,at,null,null);
    internal static void ActivateCombat(AmazonValkyrieBody body,int attackRate,int walkVelocityPercent,int runVelocityPercent,DateTime at)
        =>Activate(body,walkVelocityPercent,runVelocityPercent,at,attackRate,null);
    internal static void ActivateInitialized(AmazonValkyrieBody body,DateTime at)
    {
        ValkyrieStartup.Require(body?.Prepared);var rates=ValkyrieStartup.Rates;
        Activate(body,rates.Walk,rates.Run,at,rates.Attack,ValkyrieStartup.Profile);
    }
    private static void Activate(AmazonValkyrieBody body,int walkVelocityPercent,int runVelocityPercent,DateTime at,int? attackRate,string startupProfile)
    {
        if(body?.Prepared is not{GroundMotion:null,EquipmentDefenseProfile:ValkyrieEquipmentDefense.Profile} old
            ||body.ControlMaster is not PlayerMobile{Alive:true,Deleted:false} owner||owner.Serial.Value!=old.Owner
            ||body.Map!=owner.Map||body.Map==null||body.Map==Map.Internal||!body.CantWalk||at.Kind!=DateTimeKind.Utc||at>DateTime.MaxValue.AddMilliseconds(-40))
        {throw new NotSupportedException("Valkyrie motion needs its original immobile recipient,world owner and UTC context");}
        RequireResources(body);
        ValkyrieEquipmentDefense.Require(body);var controller=new IronGolemWorldState(body.Map.MapID,DruidRavenMotion.Center(body.X*2,body.Y*2),at.AddMilliseconds(40),Mode:1,NextThink:20){Profile=Profile};
        var state=new ValkyrieGroundMotionState(walkVelocityPercent,runVelocityPercent,new(old.Owner,controller),attackRate){StartupProfile=startupProfile};Validate(state,old.Owner);
        if(attackRate!=null)
        {
            if(old.EquipmentContactProfile!=ValkyrieEquipmentContact.OriginalProfile)
            {throw new NotSupportedException("Valkyrie ground combat needs its full original item-event/contact binding");}
            if(startupProfile==ValkyrieStartup.Profile){ValkyrieEquipmentContact.RequireRegistration(body);}
            else{_=ValkyrieEquipmentContact.Registry(body);}
            _=ValkyrieEquipmentAnimation.Plan(body,4,attackRate.Value,0);
        }
        // Validate original transformed row/graph before changing admission.
        _=ValkyrieEquipmentAnimation.Plan(body,2,0,walkVelocityPercent);_=ValkyrieEquipmentAnimation.Plan(body,15,0,runVelocityPercent);
        try
        {
            body.RestorePrepared(old with{GroundMotion=state});body.Ground.Initialize(owner,at,()=>NpcEquipmentRandom.Require(body),adopt:true,initialThink:20);
            body.CantWalk=false;body.AIObject?.AITimer.Stop();
        }
        catch{IronGolems.Forget(body);body.RestorePrepared(old);body.CantWalk=true;throw;}
    }
    internal static int Mode(AmazonValkyrieBody body)
    {
        if(body?.Prepared?.GroundMotion is not{} state||body.CantWalk||body.Ground.State?.Controller is not{} controller)
        {throw new NotSupportedException("Moving Valkyrie lacks its source mode owner");}
        RequireResources(body);
        Validate(state with{World=body.Ground.State},body.Prepared.Owner);
        // A mob can hit a displaced summon before its next 40 ms ground tick.
        if (body.Map != Map.Internal)
        {
            var repaired = IronGolemWorld.RepairPose(body, controller);
            if (!ReferenceEquals(repaired, controller))
            {
                if (body.Kit == null)
                    throw new NotSupportedException("Valkyrie native pose changed before source controller repair");
                body.Ground.Store(repaired);
                controller = repaired;
            }
        }
        return controller.Mode;
    }
    internal static (int Velocity,int Animation) Speed(AmazonValkyrieBody body,int bonus,bool run)
    {
        if(body.CantWalk){throw new NotSupportedException("Original Valkyrie ground motion is suspended by an external native walk flag");}
        RequireResources(body);
        var state=body.Prepared?.GroundMotion??throw new NotSupportedException("Missing original Valkyrie movement rates");
        int percent=checked((run?state.RunVelocityPercent:state.WalkVelocityPercent)+bonus+body.ExtraSpeed+PaladinVigor.VelocityPercent(body)-GearEffects.MovementSlowTotal(body));
        var plan=ValkyrieEquipmentAnimation.Plan(body,run?15:2,0,percent);return(plan.Velocity,plan.Speed);
    }
    private static void RequireResources(AmazonValkyrieBody body)
    {
        if(GeneratedNpcLiveResources.State(body)is not{Valkyrie:not null} resources)
        {throw new NotSupportedException("Original Valkyrie movement requires its explicit source resource/regen context");}
        ValkyrieEquipmentResources.Require(body,resources);
    }
}
