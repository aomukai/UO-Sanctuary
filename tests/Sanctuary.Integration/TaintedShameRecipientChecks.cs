// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
namespace Sanctuary.Integration;

// Throwaway probe for the live Tainted Fire Ball suspension: a blast carrying an
// unadapted bystander must still resolve its admitted recipients, and a Shame
// pirate expedition crew member whose own participation guard admits the owner
// must be an ordinary ordered area recipient.
public static class TaintedShameRecipientChecks
{
    private static readonly ILogger Log=LogFactory.GetLogger(typeof(TaintedShameRecipientChecks));
    public static void Configure()=>ConsoleInputHandler.RegisterCommand("tainted-shame-recipient-check",
        "Tainted blast bystander survival and expedition crew recipient admission",_=>Core.LoopContext.Post(()=>
    {try{Check();Log.Information("tainted-shame-recipient-check: passed");}catch(Exception e){Log.Error(e,"tainted-shame-recipient-check: failed");}}));
    private static void Require(bool ok,string why){if(!ok){throw new InvalidOperationException(why);}}

    private static void Check()
    {
        Flight();
        Expedition();
    }

    private static void Flight()
    {
        var p=ClassSkillChecks.Player(DiabloClass.Warlock);p.Name="TaintedShameRecipientChecks";p.AddItem(new Backpack());
        ClassCreation.Profiles.AdvanceLevel(p,47);
        ClassSkillChecks.Train(p,"warlock.summontainted",6);ClassSkillChecks.Train(p,"warlock.demonicmastery",16);ClassSkillChecks.Train(p,"warlock.bloodboil",1);
        FixtureSpace.Corridor(p,6560,28,3660);
        DateTime at=TimedEffects.Now;
        WarlockTaintedBody b=null;GoatmanNpcContactChecks.Recipient victim=null;WrongEncounter dungeon=null;DeceitEncounter bystander=null;
        YewEncounter cultist=null;DeceitEncounter deceit=null;
        try
        {
            b=WarlockTaintedBody.CreatePrepared(p,new(p.X+1,p.Y,p.Z),at,new(1,TaintedGroundMovementChecks.PathFor));
            NpcEquipmentRandom.Set(b,SourceRandom.InitLow(743));
            victim=new(){NoKillAwards=true,Frozen=true,CantWalk=true};victim.SetHits(50000);victim.Hits=victim.HitsMax;
            victim.MoveToWorld(new(b.X+6,b.Y,b.Z),b.Map);victim.AIObject?.AITimer.Stop();
            // An ordinary dungeon encounter role (the Wrong-dungeon ogre) must be
            // an admitted blast recipient: its Damage override only re-suppresses a
            // Blessed sealed-mage role, so it takes the plain EncounterCreature path.
            dungeon=new WrongEncounter("Thug"){NoKillAwards=true,Frozen=true,CantWalk=true};dungeon.SetHits(50000);dungeon.Hits=dungeon.HitsMax;
            dungeon.MoveToWorld(new(b.X+5,b.Y,b.Z),b.Map);dungeon.AIObject?.AITimer.Stop();
            // A genuinely unadapted hostile role (a capture slave clamps incoming
            // damage to its capture threshold) must be refused without denying
            // the blast its admitted recipients.
            bystander=new DeceitEncounter(DeceitRole.Slave){NoKillAwards=true,Frozen=true,CantWalk=true};bystander.SetHits(50000);bystander.Hits=bystander.HitsMax;
            bystander.MoveToWorld(new(b.X+7,b.Y,b.Z),b.Map);bystander.AIObject?.AITimer.Stop();
            // Ordinary hostile encounter roles whose own override only layers a
            // story transition, a capture-free step, or a story-visibility gate
            // on the plain amount are admitted like the dungeon role, and still
            // take the blast.
            // Kept off the missile's flight lane so the blast still detonates on the
            // dungeon recipient's hitbox, with every fixture inside its 2-tile radius.
            deceit=new DeceitEncounter("DemonicTaskmaster"){NoKillAwards=true,Frozen=true,CantWalk=true};deceit.SetHits(50000);deceit.Hits=deceit.HitsMax;
            deceit.MoveToWorld(new(b.X+6,b.Y+1,b.Z),b.Map);deceit.AIObject?.AITimer.Stop();
            cultist=new YewEncounter{NoKillAwards=true,Frozen=true,CantWalk=true};cultist.SetHits(50000);cultist.Hits=cultist.HitsMax;
            cultist.MoveToWorld(new(b.X+5,b.Y-1,b.Z),b.Map);cultist.AIObject?.AITimer.Stop();
            Require(ClassCombat.IsHostile(p,dungeon),"Ordinary dungeon recipient is not a hostile candidate");
            Require(ClassCombat.IsHostile(p,bystander),"Unadapted blast bystander is not a hostile candidate");
            Require(ClassCombat.IsHostile(p,deceit),"Ordinary Deceit recipient is not a hostile candidate");
            Require(ClassCombat.IsHostile(p,cultist),"Yew encounter recipient is not a hostile candidate");
            TaintedFireBallMissiles.RequireOrdinaryRecipient(p,dungeon);
            TaintedFireBallMissiles.RequireOrdinaryRecipient(p,deceit);
            TaintedFireBallMissiles.RequireOrdinaryRecipient(p,cultist);
            Require(!TaintedFireBallMissiles.TryRequireOrdinaryRecipient(p,bystander),
                "The unadapted bystander stopped needing its ordered recipient adapter");
            int life=SkillHealth.Balance256(victim),dungeonLife=SkillHealth.Balance256(dungeon);
            int cultistLife=SkillHealth.Balance256(cultist),deceitLife=SkillHealth.Balance256(deceit);
            long id=TaintedFireBallMissiles.LaunchPrepared(b,victim.Location,6,TaintedNpcSkills.FireBall(b.Prepared.Snapshot.Birth.Suppliers with{FireBallRank=6}),at);
            for(int i=0;i<200;i++)
            {
                var flight=TaintedFireBallMissiles.Snapshot().Flights.FirstOrDefault(f=>f.Id==id);
                if(flight==null){break;}
                TaintedFireBallMissiles.Tick(flight.NextUtc,true,id);
            }
            var last=TaintedFireBallMissiles.Snapshot().Flights.FirstOrDefault(f=>f.Id==id);
            Require(last==null,"Fire ball stayed suspended over an unadapted bystander: "+last?.Fault);
            Require(SkillHealth.Balance256(victim)<life,"Admitted victim lost the ordered hit");
            Require(SkillHealth.Balance256(dungeon)<dungeonLife,"Ordinary dungeon recipient took no blast damage");
            Require(MonsterUninterruptibles.State(victim)?.LastAttacker==b.Serial.Value,"Admitted victim lost its NPC damage credit");
            Require(MonsterUninterruptibles.State(dungeon)?.LastAttacker==b.Serial.Value,"Ordinary dungeon recipient lost its NPC damage credit");
            Require(SkillHealth.Balance256(deceit)<deceitLife,"Ordinary Deceit recipient took no blast damage");
            Require(SkillHealth.Balance256(cultist)<cultistLife,"Yew encounter recipient took no blast damage");
            Require(MonsterUninterruptibles.State(deceit)?.LastAttacker==b.Serial.Value,"Ordinary Deceit recipient lost its NPC damage credit");
            Require(MonsterUninterruptibles.State(cultist)?.LastAttacker==b.Serial.Value,"Yew encounter recipient lost its NPC damage credit");
            Log.Information("Tainted blast:ordinary dungeon and story encounter recipients admitted and damaged;unadapted bystander refused alone;flight drained without a fault and admitted recipients kept NPC credit");
        }
        finally
        {
            TaintedFireBallMissiles.Cancel(b);victim?.Delete();dungeon?.Delete();bystander?.Delete();cultist?.Delete();deceit?.Delete();b?.Delete();p.Delete();
        }
    }

    private static void Expedition()
    {
        ShameExpedition.Install(Map.Trammel,ShamePopulation.Wheel);
        ShameExpedition.ShoreElementalDied(null);
        var owner=new PlayerMobile{Body=0x190,Player=true,Name="TaintedShameRecipientCrew"};
        ClassCreation.Profiles.Assign(owner,DiabloClass.Warlock);
        var wheel=new ShameExpedition();
        var crew=new ShameEncounter(ShameRole.Deckhand,wheel);
        try
        {
            var bank=Bank();
            owner.MoveToWorld(bank,Map.Trammel);
            crew.Home=bank;crew.HomeMap=Map.Trammel;crew.MoveToWorld(bank,Map.Trammel);
            Require(ShameExpedition.AllowsCombat(crew,owner),"Expedition crew window never opened for the fixture");
            TaintedFireBallMissiles.RequireOrdinaryRecipient(owner,crew);
            int life=SkillHealth.Balance256(crew);
            crew.Damage(64,owner);
            Require(SkillHealth.Balance256(crew)<life,"Admitted expedition crew did not take the plain base path");
            crew.Home=Point3D.Zero;crew.HomeMap=Map.Internal;
            Require(!ShameExpedition.AllowsCombat(crew,owner),"Expedition crew window never closed for the fixture");
            bool refused=false;
            try{TaintedFireBallMissiles.RequireOrdinaryRecipient(owner,crew);}catch(NotSupportedException){refused=true;}
            Require(refused,"Closed expedition window lost its participation refusal");
            Log.Information("Expedition crew:admitted recipient passed the ordered policy and took plain base damage;closed window still refused");
        }
        finally{crew.Delete();wheel.Delete();owner.Delete();}
    }

    private static Point3D Bank()
    {
        for(int x=ShamePopulation.BoardingShore.X-1;x<=ShamePopulation.BoardingShore.X+12;x++)
            for(int y=ShamePopulation.BoardingShore.Y-12;y<=ShamePopulation.BoardingShore.Y+12;y++)
            {
                var point=new Point3D(x,y,ShamePopulation.BoardingShore.Z);
                if(ShamePopulation.OnBoardingBank(point,Map.Trammel)){return point;}
            }
        throw new InvalidOperationException("No shore landing on the Trammel boarding bank");
    }
}
