using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Server;
using Server.Accounting;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class RainbowFacetChecks
{
    private static readonly ILogger Log=LogFactory.GetLogger(typeof(RainbowFacetChecks));
    private static string Manifest=>Path.Join(Core.BaseDirectory,"rainbow-facet-fixtures.json");
    private sealed record Saved(uint Owner,uint Host,uint Loose,RainbowFacetRoll Installed,RainbowFacetRoll Spare);
    public static void Configure()
    {
        Register("rainbow-facet-check",Check);
        Register("rainbow-facet-reload-check",Reload);
    }
    private static void Register(string command,Action action)=>ConsoleInputHandler.RegisterCommand(command,
        "Rune-craft Facet sockets, spell triggers, and persistence",_=>Core.LoopContext.Post(()=>
        {
            try { action(); Log.Information("{Command}: passed",command); }
            catch(Exception e) { Log.Error(e,"{Command}: failed",command); }
        }));
    private static void Require(bool ok,string message)=>RuneChecks.Require(ok,message);

    private static Item Install(PlayerMobile owner,int variant)
    {
        var host=RuneSocketChecks.Host(owner,typeof(PlateHelm),sockets:1);
        var facet=ItemOrigins.Create(ItemOrigin.Crafted,()=>new RainbowFacet(new RainbowFacetRoll(variant,4,5)));
        owner.Backpack.DropItem(facet);
        var quote=GemSockets.Quote(owner,facet,host);
        Require(quote!=null&&GemSockets.Commit(quote)&&facet.Deleted&&!GemSockets.Commit(quote)
            &&RuneSockets.Filled(ClassGear.State(host))==1&&ClassGear.RequiredLevel(host)==49,
            $"Facet {variant} did not occupy a single permanent level-49 socket");
        owner.AddItem(host);
        return host;
    }

    private static PlayerMobile Wearer(int variant)
    {
        var player=new PlayerMobile { Body=0x190, Player=true, Name="RainbowFacetCheck" };
        player.AddItem(new Backpack());
        ClassCreation.Profiles.Assign(player,DiabloClass.Barbarian);
        ClassCreation.Profiles.AdvanceLevel(player,80);
        player.RawStr=player.RawDex=player.RawInt=1000;
        FixtureSpace.Corridor(player,6180,20,3540);
        Install(player,variant);
        return player;
    }

    private static void Check()
    {
        foreach(int variant in Enumerable.Range(392,8))
        {
            var owner=Wearer(variant);
            var enemy=new GoatmanNpcContactChecks.Recipient { CantWalk=true, NoKillAwards=true };
            enemy.SetHits(30000); enemy.Hits=enemy.HitsMax;
            enemy.MoveToWorld(new(owner.X+1,owner.Y,owner.Z),owner.Map);
            if (variant==393)
            {
                var shard=Enumerable.Range(0,25).Select(i=>GroundMissileScatter.Sample(owner.X*2,i*4,7))
                    .Select(offset=>new Point3D((int)Math.Round(owner.X+offset.X/2.0),
                        (int)Math.Round(owner.Y+offset.Y/2.0),owner.Z))
                    .First(point=>point!=owner.Location&&owner.InLOS(point)&&owner.Map.CanFit(point,1,false,false,false));
                enemy.MoveToWorld(shard,owner.Map);
            }
            enemy.AIObject?.AITimer.Stop();
            var harmless=new Rabbit { CantWalk=true };
            harmless.MoveToWorld(new(owner.X-1,owner.Y,owner.Z),owner.Map);
            harmless.AIObject?.AITimer.Stop();
            try
            {
                string element=(variant%4) switch{0=>"ltng",1=>"cold",2=>"fire",_=>"pois"};
                Require(ClassGear.Bonus(owner,"extra-"+element)==4 && ClassGear.Bonus(owner,"pierce-"+element)==5,
                    $"Equipped Facet {variant} did not supply the rolled mastery and pierce");

                if(variant<396)
                {
                    int health=SkillHealth.Balance256(enemy), rabbit=SkillHealth.Balance256(harmless);
                    owner.Kill();
                    var at=TimedEffects.Now;
                    Require(!owner.Alive && variant switch
                    {
                        392=>ChainLightning.Snapshot().Any(f=>f.Owner==owner.Serial.Value&&f.DeathFacet.HasValue&&f.Rank==47),
                        393=>Blizzards.Snapshot().Storms.Any(f=>f.Owner==owner.Serial.Value&&f.DeathFacet.HasValue&&f.Rank==37),
                        394=>FireGround.Snapshot().Meteors.Any(f=>f.Owner==owner.Serial.Value&&f.DeathFacet.HasValue&&f.Rank==31),
                        395=>NecromancerSpellMissiles.Snapshot().Flights.Count(f=>f.Owner==owner.Serial.Value&&f.DeathFacet.HasValue&&f.Rank==51)==64,
                        _=>false
                    },$"Facet {variant} did not start its death spell");
                    if(variant==392)
                        for(int frame=1;frame<=25;frame++) { ChainLightning.Tick(at.AddMilliseconds(frame*40+10),true); }
                    if(variant==393){Blizzards.Advance(owner,at.AddMilliseconds(3900),true);}
                    if(variant==394){FireGround.Tick(at.AddMilliseconds(3000),true);}
                    if(variant==395){NecromancerSpellMissiles.Tick(at.AddMilliseconds(800),true);}
                    Require(SkillHealth.Balance256(enemy)<health || variant==395&&enemy.Poisoned,
                        $"Death Facet {variant} did not affect the hostile enemy");
                    Require(SkillHealth.Balance256(harmless)==rabbit&&!harmless.Poisoned,
                        $"Death Facet {variant} targeted a neutral animal");
                }
                else
                {
                    Require(ClassCreation.Profiles.AdvanceLevel(owner,81)&&variant switch
                    {
                        396=>SorceressSpellMissiles.Snapshot().Flights.Count(f=>f.Owner==owner.Serial.Value&&f.Ability==CombatAbility.Nova&&f.Rank==41)==64,
                        397=>SorceressSpellMissiles.Snapshot().Flights.Count(f=>f.Owner==owner.Serial.Value&&f.Ability==CombatAbility.FrostNova&&f.Rank==43)==64,
                        398=>FireGround.Blaze(owner) is { Rank:29,ItemClass:DiabloClass.Barbarian },
                        399=>Venoms.State(owner) is { Rank:23,ItemClass:DiabloClass.Barbarian },
                        _=>false
                    },$"Facet {variant} did not fire at level-up");
                }
            }
            finally
            {
                FireGround.Cancel(owner); ChainLightning.Cancel(owner); Blizzards.Cancel(owner);
                SorceressSpellMissiles.Cancel(owner); NecromancerSpellMissiles.Cancel(owner);
                enemy.Delete(); harmless.Delete(); owner.Delete();
            }
        }
        var player=Wearer(396);
        new Account("rainbow-facet-save",Guid.NewGuid().ToString("N"))[0]=player;
        var equipped=player.FindItemOnLayer(Layer.Helm);
        var loose=ItemOrigins.Create(ItemOrigin.Crafted,()=>new RainbowFacet(new RainbowFacetRoll(395,5,3)));
        player.Backpack.DropItem(loose);
        File.WriteAllText(Manifest,JsonSerializer.Serialize(new Saved(player.Serial.Value,equipped.Serial.Value,loose.Serial.Value,
            ClassGear.State(equipped).Gems.Single().Facet,loose.Roll)));
    }

    private static void Reload()
    {
        var saved=JsonSerializer.Deserialize<Saved>(File.ReadAllText(Manifest));
        var owner=World.FindMobile((Serial)saved.Owner) as PlayerMobile;
        var host=World.FindItem((Serial)saved.Host);
        Require(owner!=null&&host?.Parent==owner&&ClassGear.State(host).Gems.Single().Facet==saved.Installed
            &&World.FindItem((Serial)saved.Loose) is RainbowFacet loose&&loose.Roll==saved.Spare&&loose.IsChildOf(owner.Backpack)
            &&ClassGear.Bonus(owner,"pierce-ltng")==5,"Loose or socketed Facet did not survive the world reload");
    }
}
