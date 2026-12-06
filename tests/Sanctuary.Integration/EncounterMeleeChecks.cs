// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
using Server.Spells;
namespace Sanctuary.Integration;

// Ordinary melee must reach every encounter role whose Damage override is the
// transparent EncounterCreature pass-through. The frontier/destard wyverns
// regressed when the ninja link override landed; pin the admitted roles and
// the still-unadapted linked ninja pair.
public static class EncounterMeleeChecks
{
    private static readonly ILogger Log=LogFactory.GetLogger(typeof(EncounterMeleeChecks));
    private static void Require(bool ok,string why){if(!ok){throw new InvalidOperationException(why);}}
    public static void Configure()=>ConsoleInputHandler.RegisterCommand("encounter-melee-check","Ordinary melee against transparent encounter roles",_=>
        Core.LoopContext.Post(()=>
        {
            try{Check();Log.Information("encounter-melee-check: passed");}
            catch(Exception e){Log.Error(e,"encounter-melee-check: failed");}
        }));
    private static void Check()
    {
        var avatar=new PlayerMobile{Body=0x190,Player=true,Name="EncounterMeleeChecks"};
        avatar.AddItem(new Backpack());
        ClassCreation.Profiles.Assign(avatar,DiabloClass.Necromancer);
        FixtureSpace.Corridor(avatar,6560,14,3475);
        var origin=avatar.Location;
        BaseCreature current=null;
        try
        {
            var ninja=new NinjaLowEncounter(NinjaLowEncounter.Species[0].Id){NoKillAwards=true};
            bool refused=false;
            try{PreparedMonsterNativeDamage.RequireBaseModifiers(avatar,ninja);}
            catch(NotSupportedException){refused=true;}
            finally{ninja.Delete();}
            Require(refused,"The linked ninja pair still needs its ordered damage adapter");
            var dagger=new Dagger();
            avatar.AddToBackpack(dagger);
            Require(avatar.EquipItem(dagger),"Could not equip the check dagger");
            var hitRoll=PlayerBasicContact.HitRoll;
            PlayerBasicContact.HitRoll=()=>0;
            try
            {
                foreach(BaseCreature target in new BaseCreature[]
                {
                    new FrontierEncounter(FrontierEncounter.Wyvern,18,0){NoKillAwards=true},
                    new DestardEncounter("Wyvern"){NoKillAwards=true}
                })
                {
                    current=target;
                    target.MoveToWorld(origin,avatar.Map);
                    target.AIObject.AITimer.Stop();
                    var role=target.GetType().Name;
                    Require(ClassCombat.IsHostile(avatar,target),$"{role} was not a hostile melee recipient");
                    Require(!SpellHelper.IsTown(target.Location,avatar),$"{role} fixture landed in a town");
                    PreparedMonsterNativeDamage.RequireBaseModifiers(avatar,target);
                    int before=SkillHealth.Balance256(target);
                    // Blocks remain random; every admitted attempt must land or the gate refuses.
                    for(int attempt=0;attempt<64&&SkillHealth.Balance256(target)==before;attempt++)
                    {PlayerBasicContact.Release(avatar,target,()=>true,TimedEffects.Now);}
                    Require(SkillHealth.Balance256(target)<before,$"{role} took no ordinary melee damage");
                    target.Delete();current=null;
                }
            }
            finally{PlayerBasicContact.HitRoll=hitRoll;}
        }
        finally
        {
            if(current is{Alive:true,Deleted:false}){current.Delete();}
            avatar.Delete();
        }
    }
}