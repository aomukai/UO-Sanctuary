// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Spells;

namespace Sanctuary;

internal static class RainbowFacetProcs
{
    private sealed record DeathCast(PlayerMobile Player,Map Map,Point3D Origin,DiabloClass Class,
        HashSet<Serial> Targets,FirestormModifiers Modifiers,Dictionary<string,int> Pierce,Action<Guid>[] Casts);
    private static readonly ConditionalWeakTable<PlayerMobile,DeathCast> Pending = new();
    private static readonly Dictionary<Guid,DeathCast> Active = new();
    [ThreadStatic] private static DeathCast _current;

    private static IEnumerable<(int Skill,int Rank)> Effects(PlayerMobile player,string trigger) =>
        player.Items.Where(item=>ClassGear.Active(player,item)).SelectMany(item=>ClassGear.State(item)?.Gems??[])
            .Where(gem=>gem.Facet!=null).SelectMany(gem=>gem.Facet.Properties())
            .Where(entry=>entry.Property.Code==trigger)
            .Select(entry=>(ItemSkillProperties.Parameter(entry.Property),entry.Roll.Maximum)).Distinct();

    internal static void LevelUp(PlayerMobile player)
    {
        if (player is not { Alive:true, Deleted:false, Map:not null } || player.Map==Map.Internal
            || !ClassCombat.Enabled(player))
            return;
        foreach(var (skill,rank) in Effects(player,"levelup-skill"))
        {
            if(skill==278)
                Venoms.Release(player,SkillMechanics.Values(player,CombatAbility.Venom,rank),()=>true);
            else
                NamedItemSpellEffects.Cast(player,skill,rank,player.Location,null,TimedEffects.Now);
        }
    }

    internal static void PrepareDeath(PlayerMobile player,bool allowed)
    {
        Pending.Remove(player);
        if(!allowed||player is not { Alive:true, Deleted:false, Map:not null }||player.Map==Map.Internal
            || !ClassCombat.Enabled(player)||SpellHelper.IsTown(player.Location,player)
            || NamedChargeSpells.CasterClass(player) is not {} characterClass)
            return;

        var effects=Effects(player,"death-skill").ToArray();
        if(effects.Length==0){return;}
        var at=TimedEffects.Now;
        var origin=player.Location;
        var targets=SkillCombat.NearbySnapshot<BaseCreature>(player.Map,origin,24)
            .Where(target=>ClassCombat.IsHostile(player,target)).ToArray();
        var aim=targets.Where(target=>player.InLOS(target)&&!SpellHelper.IsTown(target.Location,player))
            .OrderBy(target=>player.GetDistanceToSqrt(target)).ThenBy(target=>target.Serial.Value).FirstOrDefault()?.Location??origin;
        var casts=new List<Action<Guid>>();
        foreach(var (skill,rank) in effects)
        {
            var ability=SkillMechanics.All.Single(row=>row.SourceId==skill).Ability;
            var values=SkillMechanics.Values(player,ability,rank);
            switch(ability)
            {
                case CombatAbility.ChainLightning:
                    var chain=ChainLightning.PreparePlayer(player,aim,values,at);
                    casts.Add(token=>ChainLightning.CommitDeath(chain,characterClass,token,TimedEffects.Now));
                    break;
                case CombatAbility.Blizzard:
                    if(!PlayerBlizzards.ValidAim(player,Serial.Zero,origin,out var snow)){break;}
                    var storm=PlayerBlizzards.Prepare(player,snow,values,at);
                    casts.Add(token=>
                    {
                        var now=TimedEffects.Now;
                        Blizzards.Commit(storm with { ItemClass=characterClass, DeathFacet=token,
                            NextUtc=now.AddMilliseconds(40), UntilUtc=now.AddMilliseconds(4000) });
                        EffectsAt(origin,player.Map,SpellEffectSounds.BlizzardRelease);
                    });
                    break;
                case CombatAbility.Meteor:
                    if(!Meteors.ValidAim(player,Serial.Zero,origin,out var impact)){break;}
                    var meteor=Meteors.Prepare(player,impact,values,at);
                    casts.Add(token=>FireGround.CommitMeteor(player,meteor with
                    { ItemClass=characterClass, DeathFacet=token, ImpactUtc=TimedEffects.Now.AddMilliseconds(2400) }));
                    break;
                case CombatAbility.PoisonNova:
                    var ring=NecromancerSpellMissiles.PrepareRing(player,values,at,characterClass);
                    casts.Add(token=>NecromancerSpellMissiles.CommitDeathRing(player,ring,origin,token,TimedEffects.Now));
                    break;
            }
        }
        if(casts.Count==0){return;}
        var pierce=new[] {"fire","cold","ltng","pois","mag"}.ToDictionary(element=>element,
            element=>ClassGear.Bonus(player,"pierce-"+element),StringComparer.Ordinal);
        Pending.Add(player,new(player,player.Map,origin,characterClass,targets.Select(target=>target.Serial).ToHashSet(),
            DruidFirestorm.Modifiers(player),pierce,casts.ToArray()));
    }

    internal static void OnDeath(PlayerMobile player,Corpse corpse)
    {
        if(!Pending.TryGetValue(player,out var cast)){return;}
        Pending.Remove(player);
        if(player.Alive||player.Deleted||corpse.Map!=cast.Map||corpse.Location!=cast.Origin||player.Map!=cast.Map){return;}
        var token=Guid.NewGuid();
        Active.Add(token,cast);
        Timer.StartTimer(TimeSpan.FromSeconds(30),()=>Active.Remove(token));
        foreach(var action in cast.Casts){action(token);}
    }

    private static void EffectsAt(Point3D origin,Map map,int sound)=>Server.Effects.PlaySound(origin,map,sound);

    private sealed class Context(DeathCast previous):IDisposable
    {
        public void Dispose()=>_current=previous;
    }

    internal static IDisposable Enter(Guid? token)
    {
        if(!token.HasValue){return null;}
        var guard=new Context(_current);
        _current=Active.GetValueOrDefault(token.Value);
        return guard;
    }

    internal static PlayerMobile Owner(uint serial,int map,DiabloClass? characterClass) =>
        _current?.Player is { Alive:false, Deleted:false, Map:not null } owner
        && owner.Serial.Value==serial && owner.Map==_current.Map && owner.Map.MapID==map
        && characterClass==_current.Class && NamedChargeSpells.CasterClass(owner)==characterClass ? owner : null;

    internal static bool RetainedSource(Mobile source)=>source is PlayerMobile { Alive:false, Deleted:false }
        && ReferenceEquals(source,_current?.Player) && source.Map==_current.Map;
    internal static bool CanHarm(PlayerMobile source,Mobile target) => source.Alive ? source.CanBeHarmful(target,false)
        : RetainedSource(source)&&_current.Targets.Contains(target.Serial);
    internal static FirestormModifiers Modifiers(PlayerMobile source)=>RetainedSource(source)?_current.Modifiers:DruidFirestorm.Modifiers(source);
    internal static int? Pierce(Mobile source,string code) => RetainedSource(source)&&code.StartsWith("pierce-",StringComparison.Ordinal)
        && _current.Pierce.TryGetValue(code[7..],out int value)?value:null;
}
