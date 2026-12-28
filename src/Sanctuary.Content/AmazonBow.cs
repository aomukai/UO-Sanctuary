// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Spells;

namespace Sanctuary;

public static class AmazonBow
{
    internal static Random LaunchRandom=Random.Shared;
    public static bool Handles(CombatAbility ability)=>ability is CombatAbility.MagicArrow or CombatAbility.MultipleShot or CombatAbility.FireArrow or CombatAbility.ColdArrow or CombatAbility.ExplodingArrow or CombatAbility.IceArrow or CombatAbility.GuidedArrow or CombatAbility.FreezingArrow or CombatAbility.ImmolationArrow;
    internal static ActionTiming Timing(AttackFamily family,int advance,int start=0)
    {
        advance=Math.Max(1,advance);
        // Ordinary Amazon A1 has no bow/xbow starting-frame bonus. Cached
        // legacy AnimData is supplementary; current animation acceptance is open.
        // The original modern IAS calculator uses the ordinary repeat-cycle
        // minus-one; the old isolated scheduler ENDANIM event is a later clock.
        int frames=family==AttackFamily.Crossbow?20:14,action=family==AttackFamily.Crossbow?9:6;
        return new(Math.Max(1,((frames-start)*256+advance-1)/advance-1),Math.Max(1,((action-start)*256+advance-1)/advance));
    }
    internal static ActionTiming Timing(PlayerMobile owner)=>Timing(CombatTiming.Weapon(CombatTiming.Equipped(owner)).Family,CombatTiming.WeaponSequenceAdvance(owner));
    internal static void Cancel(PlayerMobile owner)
    {if(ClassCombat.Existing(owner) is{} session && Handles(session.PendingAbility)){session.PendingAbility=CombatAbility.None;}}
    internal static void EquipmentChanged(PlayerMobile owner)
    {
        if(ClassCombat.Existing(owner) is{} session && Handles(session.PendingAbility)
            && (!BowLaunch.WeaponAllowed(owner) || CombatTiming.Equipped(owner)?.Serial!=session.PendingWeapon)){Cancel(owner);}
    }
    internal static bool Aim(PlayerMobile owner,Point3D point)=>owner.Map!=null && owner.Map!=Map.Internal
        && point.X>=0 && point.Y>=0 && point.X<owner.Map.Width && point.Y<owner.Map.Height
        && (point.X!=owner.X || point.Y!=owner.Y) && owner.InRange(point,CombatProtocol.SightRange)
        && Math.Abs(point.Z-owner.Z)<16 && owner.InLOS(new Point3D(point.X,point.Y,point.Z+12))
        && !SpellHelper.IsTown(owner.Location,owner) && !SpellHelper.IsTown(point,owner);
    public static bool Begin(PlayerMobile owner,CombatAbility ability,Serial selected,Point3D point,long now)
    {
        if(!Handles(ability) || !AmazonCombat.Available(owner,ability)){return false;}
        if(BowMissileContact.Handles(ability)){try{BowMissileContact.Require(owner,ability);}catch(NotSupportedException e){owner.SendMessage(0x22,e.Message);return false;}}
        if(selected!=Serial.Zero)
        {
            var target=World.FindMobile(selected);if(!ClassCombat.IsHostile(owner,target)){return false;}point=target.Location;
        }
        if(!SkillCombat.Begin(owner,ability,selected,point,now,(p,_,_,aim)=>Aim(p,aim))){return false;}
        var session=ClassCombat.For(owner);session.PendingLeft=session.HeldAbility==ability && session.HeldAttack;
        // start4 has a successful server start function, so its ordinary
        // wrapper pays here. Cancellation retains this paid cost.
        if(ability!=CombatAbility.MagicArrow && !NecromancerEffects.Pay(owner,SkillMechanics.Values(owner,ability).Mana256))
        {session.PendingAbility=CombatAbility.None;return false;}
        return true;
    }
    public static bool Release(PlayerMobile owner,CombatAbility ability)
    {
        if(!Handles(ability) || !AmazonCombat.Available(owner,ability) || !FireGround.Ready(owner,ability)){return false;}
        var session=ClassCombat.For(owner);var target=World.FindMobile(session.PendingTarget);
        var point=ClassCombat.IsHostile(owner,target)?target.Location:session.PendingPoint;
        if(!Aim(owner,point)){return false;}
        return Launch(owner, target, point, SkillMechanics.Values(owner, ability), learned: true);
    }
    internal static bool IntrinsicArrow(PlayerMobile owner, out CombatAbility ability, out int rank)
    {
        ability = CombatAbility.None;
        rank = 0;
        var weapon = CombatTiming.Equipped(owner);
        if (!BowAmmunition.WeaponAllowed(owner, weapon))
            return false;

        rank = NamedGear.Bonus(weapon, "explosivearrow", ClassStats.Level(owner));
        if (rank > 0)
            ability = CombatAbility.ExplodingArrow;
        else if ((rank = NamedGear.Bonus(weapon, "magicarrow", ClassStats.Level(owner))) > 0)
            ability = CombatAbility.MagicArrow;
        return rank > 0;
    }
    internal static bool ReleaseIntrinsic(PlayerMobile owner, Mobile target, Point3D point, CombatAbility ability, int rank)
    {
        if (!Aim(owner, point))
            return false;
        try { BowMissileContact.Require(owner, ability); }
        catch (NotSupportedException error) { owner.SendMessage(0x22, error.Message); return false; }
        return Launch(owner, target, point, SkillMechanics.UnsynergizedValues(ability, rank, ClassStats.Level(owner)), learned: false);
    }
    internal static bool ReleaseCharge(PlayerMobile owner, Mobile target, Point3D point, SkillValues values, Func<bool> spend)
    {
        if (!BowLaunch.WeaponAllowed(owner) || !Aim(owner,point) || !FireGround.Ready(owner,values.Ability))
            return false;
        return Launch(owner,target,point,values,learned:false,spendCharge:spend);
    }
    private static bool Launch(PlayerMobile owner, Mobile target, Point3D point, SkillValues values, bool learned, Func<bool> spendCharge=null)
    {
        var ability = values.Ability;
        bool multiple=ability==CombatAbility.MultipleShot;
        if(learned && ability==CombatAbility.MagicArrow && !NecromancerEffects.CanPay(owner,values.Mana256)){return false;}
        int dx=(int)((point.X-owner.X)*SkillGeometry.SubtilesPerTile),dy=(int)((point.Y-owner.Y)*SkillGeometry.SubtilesPerTile);
        string missile=multiple?(BowAmmunition.AmmoType(owner,CombatTiming.Equipped(owner))==typeof(Arrow)?"multipleshotarrow":"multipleshotbolt"):ability==CombatAbility.ExplodingArrow?"explodingarrow":ability==CombatAbility.IceArrow?"icearrow":ability==CombatAbility.FreezingArrow?"freezingarrow":ability==CombatAbility.ImmolationArrow?"immolationarrow":ability==CombatAbility.GuidedArrow?"guidedarrow":ability==CombatAbility.FireArrow?"firearrow":ability==CombatAbility.ColdArrow?"coldarrow":"magicarrow";
        var rays=multiple?FanGeometry.Create(dx,dy,(int)values.Eval("calc1"),(int)values.Eval("calc3"),(int)values.Eval("calc2"))
            :new[]{new FanRay(dx,dy,33,NecromancerSummons.Source(missile,"Activate"))};
        long cast=WeaponMissiles.NewCast();int created=0;var pierce=PlayerPierceActions.Capture(owner);
        foreach(var ray in rays)
        {
            // Critical stays per missile. The explicit index candidate shares
            // its Pierce seed;ordinary callers retain the previous adapter
            // until the new-protocol mapping is approved.
            bool critical=NamedCombat.ProjectileCritical(owner,LaunchRandom);
            var damage=BowLaunch.Capture(owner,ability,critical,preparedValues:values);
            bool guided=ability==CombatAbility.GuidedArrow;
            int pierces=guided?0:PlayerPierceActions.Budget(pierce,WeaponMissiles.CurrentPierce(owner),LaunchRandom);
            var guidance=guided?GuidedArrows.Capture(owner,ClassCombat.IsHostile(owner,target)?target:null,point,dx,dy):null;
            var launchRay=guided?ray with{Flags=guidance.Mode==1?0x20u:0x420u}:ray;
            int frames=guided?Math.Max(1,guidance.Remaining):NecromancerSummons.Source(missile,"Range");
            if(WeaponMissiles.Launch(owner,ability,launchRay,damage,cast,pierces,NecromancerSummons.Source(missile,"Vel"),frames,
                NecromancerSummons.Source(missile,"NextHit")!=0?NecromancerSummons.Source(missile,"NextDelay"):0,missile,values.Rank,guidance)>0){created++;}
        }
        if(created==0){return false;}
        pierce?.Commit();
        if(learned && ability==CombatAbility.MagicArrow && !NecromancerEffects.Pay(owner,values.Mana256)){throw new InvalidOperationException("Bow release lost validated mana within one event");}
        if (spendCharge != null && !spendCharge())
            throw new InvalidOperationException("Bow charge changed during synchronous release.");
        if (learned || spendCharge != null) { FireGround.Delay(owner,ability); }
        AmazonBowEffects.Release(owner, ability);
        return true;
    }
}
