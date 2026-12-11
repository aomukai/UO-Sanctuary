// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server;
using Server.Mobiles;
using Server.Spells.Necromancy;
namespace Sanctuary;

// Notification/bookkeeping portion of native Mobile.Damage, in native order.
// Incoming mitigation and UO BaseCreature.Damage modifiers are NOT replayed.
// The actor consumer must validate its modifier/event capabilities separately.
// Source HP and death remain owned by the ordered commitment/return phases.
internal static class PreparedMonsterNativeDamage
{
    internal static void RequireIncoming(PlayerMobile source,BaseCreature target,Mobile attacker=null)
    {
        var method=target.GetType().GetMethod(nameof(BaseCreature.Damage))?.DeclaringType;
        bool demonGuard=(target is WarlockGoatmanBody or WarlockTaintedBody or WarlockDefilerBody||NpcOriginalItemProcs.Active(target))&&method==typeof(SkeletonGuardian);
        // These demons and qualified original Valkyries inherit only the
        // guardian's friendship wrapper.
        // Preserve its refusal before the ordered path bypasses Damage; the
        // actual emitter,not its credit owner,determines that relationship.
        if(demonGuard&&ClassCombat.Friendly(attacker??source,target))
        {throw new NotSupportedException("Friendly demon recipient rejected before ordered damage");}
        RequireBaseModifiers(source,target,demonGuard);
    }
    internal static void RequireBaseModifiers(Mobile source,BaseCreature target,bool demonGuard=false,bool controlledIdentity=false)
    {
        var method=target.GetType().GetMethod(nameof(BaseCreature.Damage))?.DeclaringType;
        // Ordinary contact performs hostility qualification before HP. Its
        // explicit original Valkyrie profile supplies the same known guardian
        // wrapper; spell callers check friendship in RequireIncoming above.
        demonGuard|=NpcOriginalItemProcs.Active(target)&&method==typeof(SkeletonGuardian);
        bool incoming=ReviveEquipmentIncoming.Handles(target);
        if(incoming){ReviveEquipmentIncoming.RequireBody(target);}
        // Only an explicitly qualified original bound NPC may retain the
        // native controlled-pet branch with an identity multiplier. Its RNG
        // branch remains native;this is not permission to skip a real scalar.
        bool boundIdentity=controlledIdentity&&BoundDemonHosts.Active(target)&&target.BonusPetDamageScalar==1.0;
        // Shame's Damage override only guards pirate expedition participation.
        bool ordinaryShame=method==typeof(ShameEncounter)&&target is ShameEncounter{IsExpeditionActor:false};
        // An expedition member's override admits exactly the combatants its own
        // participation window allows, and then takes the same plain base path.
        bool expeditionShame=target is ShameEncounter{IsExpeditionActor:true} crew&&method==typeof(ShameEncounter)
            &&ShameExpedition.AllowsCombat(crew,source);
        // EncounterCreature's override only adds the ninja link split; every
        // other encounter role - the outdoor Tokuno included - takes the plain
        // base damage path through it. The linked pair still needs its adapter.
        bool encounterBase=method==typeof(EncounterCreature)&&target is not (NinjaLowEncounter or NinjaHighEncounter);
        // WrongEncounter's override only re-suppresses its sealed-mage role,
        // which is Blessed and already excluded from hostile-area selection;
        // every other role takes the plain EncounterCreature pass-through.
        bool wrongEncounter=method==typeof(WrongEncounter)&&target is WrongEncounter{WaitingMage:false};
        // A living cultist only layers its transform on the plain base amount, and
        // the ordered path still runs that transform from OnBeforeDeath, so it
        // needs only the plain path here. The daimyo likewise only layers its
        // reveal, which CommitDamage and OnBeforeDeath still run for it, so it
        // takes the same plain path now that its return traits are configured.
        // The story vampires stay refused: their override admits only the scene
        // avatar's damage, which bypassing the override cannot express.
        bool yewEncounter=method==typeof(YewEncounter)&&target is YewEncounter;
        bool daimyoReveal=method==typeof(CitadelDaimyo)&&target is CitadelDaimyo;
        // A Deceit slave clamps incoming damage to its capture threshold and
        // keeps its ordered adapter; every other living role takes the plain
        // path, and a freed resident ignores damage in the override itself.
        bool deceitRole=method==typeof(DeceitEncounter)&&target is DeceitEncounter{Role:not DeceitRole.Slave,Freed:false};
        if(target.GetSkillMod("EvilOmen")!=null||source!=null&&BloodOathSpell.GetBloodOath(source)==target
            ||target.Controlled&&!target.Summoned&&!incoming&&!boundIdentity
            ||target.SubdueBeforeTame||method!=typeof(BaseCreature)&&!demonGuard&&!ordinaryShame&&!encounterBase&&!expeditionShame&&!wrongEncounter
            &&!yewEncounter&&!deceitRole&&!daimyoReveal)
        {throw new NotSupportedException("This recipient's native incoming damage modifier needs an ordered adapter.");}
        if(target.IsParagon){throw new NotSupportedException("Paragon damage/recovery needs its ordered actor adapter.");}
    }
    internal static void Notify(Mobile attacker,BaseCreature target,int after256)
    {ArgumentNullException.ThrowIfNull(attacker);NotifyCore(attacker,target,after256);}
    internal static void NotifyAnonymous(BaseCreature target,int after256)=>NotifyCore(null,target,after256);
    private static void NotifyCore(Mobile attacker,BaseCreature target,int after256)
    {
        int amount=PreparedMonsterCredit.Amount(target,after256);
        if(amount==0){return;} // SkillHealth also skips native Damage here.
        int before=SkillHealth.Balance256(target),displayed=target.Hits;
        void Unchanged()
        {
            if(target is not{Alive:true,Deleted:false}||SkillHealth.Balance256(target)!=before||target.Hits!=displayed)
            {throw new NotSupportedException("Native damage callback changed life/deleted recipient before ordered HP commitment");}
        }
        if(!target.CanBeDamaged()){throw new NotSupportedException("Native recipient became invulnerable before ordered HP commitment");}
        int regional=amount;bool accepted=target.Region.OnDamage(target,ref regional);Unchanged();
        if(!accepted||regional!=amount)
        {throw new NotSupportedException("Native region veto/damage modification needs an explicit prepared damage adapter");}
        // The projected native amount is capped to displayed life, just like
        // SkillHealth.Damage. Native willKill is therefore false even for an
        // exact-zero source result; actual death is deferred to source return.
        bool willKill=displayed-amount<0;
        target.Spell?.OnCasterHurt();Unchanged();
        if(attacker!=null){PreparedMonsterCredit.Register(attacker,target,after256);}
        target.DisruptiveAction();Unchanged();
        target.Paralyzed=false;Unchanged();
        switch(Mobile.VisibleDamageType)
        {
            case VisibleDamageType.Related:target.SendVisibleDamageRelated(attacker,amount);break;
            case VisibleDamageType.Everyone:target.SendVisibleDamageEveryone(amount);break;
            case VisibleDamageType.Selective:target.SendVisibleDamageSelective(attacker,amount);break;
        }
        target.OnDamage(amount,attacker,willKill);Unchanged();
        target.Mount?.OnRiderDamaged(amount,attacker,willKill);Unchanged();
    }
}
