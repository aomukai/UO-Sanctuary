// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server;
namespace Sanctuary;

internal static class MageBasicSkills
{
    internal static CombatAbility Ability(int element)=>NecromancerSummons.CanonicalMageElement(element) switch
    {1=>CombatAbility.IceBolt,2=>CombatAbility.FireBolt,3=>CombatAbility.ChargedBolt,_=>throw new NotSupportedException("Unknown Mage basic element")};
    internal static bool Basic(CombatAbility ability)=>ability is CombatAbility.FireBolt or CombatAbility.IceBolt or CombatAbility.ChargedBolt;
    internal static MageMissilePacket Packet(NecromancerMinion actor) =>
        Packet(actor.MageElement, actor.Rank, actor.Level, actor.MageMissileRank);

    internal static MageMissilePacket Packet(int element, int rank, int level, int missileRank)
    {
        element = NecromancerSummons.CanonicalMageElement(element);
        var ability=Ability(element);var values=MagePetBuffs.Values(ability,rank,level);
        var row=SkillMechanics.For(CombatAbility.RaiseSkeletalMage);
        var without=new SkillValues(row,k=>k==row.SourceKey?rank:0,_=>0,level);
        var normal=NecromancerMageMissiles.Packet(element,checked((int)without.Eval("sumsk1calc")));
        var mastered=NecromancerMageMissiles.Packet(element,missileRank);
        // Approved flat old-Mastery increase,not old base damage or a change
        // to Sorceress spell rank. Each Charged Bolt receives the same bonus.
        int min=checked(values.Damage256(false)+mastered.Minimum256-normal.Minimum256),
            max=checked(values.Damage256(true)+mastered.Maximum256-normal.Maximum256);
        return new(ability==CombatAbility.FireBolt?"firebolt":ability==CombatAbility.IceBolt?"icebolt":"chargedbolt",
            ability==CombatAbility.FireBolt?"fire":ability==CombatAbility.IceBolt?"cold":"ltng",rank,min,max,
            ability==CombatAbility.IceBolt?values.DurationFrames:0){Spell=ability};
    }
    internal static int Frames(MageMissilePacket p)=>p.Spell switch
    {CombatAbility.GlacialSpike=>40,CombatAbility.FireBolt or CombatAbility.IceBolt=>50,CombatAbility.ChargedBolt=>ChargedBolts.Frames,_=>30};
    internal static int Velocity(MageMissilePacket p)=>p.Spell switch
    {CombatAbility.GlacialSpike=>16,CombatAbility.FireBolt=>20,CombatAbility.IceBolt or CombatAbility.ChargedBolt=>12,_=>14};
    internal static int Copies(NecromancerMinion actor) => Copies(MagePetBuffs.HardRank(actor));
    internal static int Copies(int hardRank) => hardRank >= 5 ? 3 : 1;
    internal static int Count(NecromancerMinion actor) => Count(actor.MageElement, actor.Rank, actor.Level);
    internal static int Count(int element, int rank, int level) => Ability(element) == CombatAbility.ChargedBolt
        ? checked((int)MagePetBuffs.Values(CombatAbility.ChargedBolt, rank, level).Eval("calc1")) : 1;
    internal static long Launch(NecromancerMinion actor,Mobile target,DateTime at)
    {
        if(actor is not{IsMage:true,Alive:true,Deleted:false}||target is not{Alive:true,Deleted:false}){return 0;}
        var packet=Packet(actor);int copies=Copies(actor),count=Count(actor),ordinal=0;long first=0;
        var rays=copies==1?new[]{new FanRay((target.X-actor.X)*2,(target.Y-actor.Y)*2,2080,0)}
            :FanGeometry.Create((target.X-actor.X)*2,(target.Y-actor.Y)*2,3);
        foreach(var ray in rays)for(int i=0;i<count;i++,ordinal++)
        {
            var aim=new Point2D(actor.X*2+ray.X,actor.Y*2+ray.Y);
            MageChargedMotion motion=null;ulong? initializedSeed=null;
            if(packet.Spell==CombatAbility.ChargedBolt)
            {
                // One concatenated ordinal space keeps additional volleys'
                // deterministic paths distinct,using the existing initializer.
                int ax=aim.X,dx=ray.X,dy=ray.Y;if(dx==0&&dy==0&&AmazonSlowMissiles.Capture(actor,true).VelocityPercent!=0){ax++;dx=dy=1;}
                uint seed=ChargedBolts.SeedSubtile(ax,ordinal);
                var path=ChargedBolts.Path(seed,ChargedBolts.Heading(dx,dy),ChargedBolts.Frames,out ulong finalSeed);
                motion=new(actor.X,actor.Y,path,1);initializedSeed=finalSeed;
            }
            long id=NecromancerMageMissiles.LaunchPacket(actor,target,at,packet,ray,motion,initializedSeed);if(first==0){first=id;}
        }
        if (first > 0) { actor.PlaySound(SorceressVisuals.CastSound(packet.Spell)); }
        return first;
    }
}
