using System;
using System.Collections.Generic;
using System.IO;

namespace Sanctuary;

// Native mobile life is integral. Opt-in summons retain their source maximum
// in FP256 and use the ceiling only for the native display/storage field.
internal interface ISourceLifeMaximum
{
    int MaximumLife256 { get; }
}

public sealed class SkillHealthProfiles : GenericPersistence
{
    internal readonly Dictionary<Serial, (int Fraction, int ObservedHits)> Remainders = new();
    public SkillHealthProfiles() : base("SanctuarySkillHealth", 114) { }
    public override void Serialize(IGenericWriter writer)
    {
        Prune(); writer.Write(0); writer.Write(Remainders.Count);
        foreach (var (serial, state) in Remainders) { writer.Write(serial.Value); writer.Write(state.Fraction); writer.Write(state.ObservedHits); }
    }
    public override void Deserialize(IGenericReader reader)
    {
        if (reader.ReadInt() != 0) { throw new InvalidDataException("Unknown skill-health version"); }
        int count = reader.ReadInt(); if (count is < 0 or > 1000000) { throw new InvalidDataException("Invalid skill-health count"); }
        Remainders.Clear();
        for (int i = 0; i < count; i++)
        {
            var serial = (Serial)reader.ReadUInt(); int fraction = reader.ReadInt(), hits = reader.ReadInt();
            if (!serial.IsMobile || fraction is < 0 or > 255 || hits < 0 || !Remainders.TryAdd(serial, (fraction, hits)))
            { throw new InvalidDataException("Invalid skill-health state"); }
        }
    }
    public void Prune()
    {
        var remove = new List<Serial>();
        foreach (var serial in Remainders.Keys)
        {
            var mobile=World.FindMobile(serial);
            // Retiring sentries retain their original registered NPC and stat
            // context for issued missiles. Death does not round their wounds.
            // This preserves state only; damage/healing still require Alive.
            bool retained=mobile is AssassinSentryBody{Deleted:false} sentry
                &&(sentry.Prepared?.Retirement!=null||sentry.Prepared?.Corpse!=null)
                ||mobile is BoneBarrierSegment{Deleted:false} and IBarrierRetirement{Retirement:not null};
            if(mobile is not{Alive:true,Deleted:false}&&!retained){remove.Add(serial);}
        }
        foreach (var serial in remove) { Remainders.Remove(serial); }
    }
    public override void PostDeserialize() => Prune();
}

public static class SkillHealth
{
    private static Mobile _selfCost;
    internal static bool IsSelfCost(Mobile source,Mobile target)=>_selfCost!=null && source==target && target==_selfCost;
    internal static int PayLife(Mobile owner,int damage256)
    {
        var previous=_selfCost;
        try{_selfCost=owner;return Damage(owner,owner,damage256,SkillDamageKind.SelfCost);}
        finally{_selfCost=previous;}
    }
    public static SkillHealthProfiles Profiles { get; private set; }
    public static void Configure() { Profiles = new(); EventSink.WorldSave += Profiles.Prune; Server.Mobiles.ClassCombatHooks.ApplyDamage256=Damage; }
    public static int Remainder256(Mobile target) => Profiles.Remainders.GetValueOrDefault(target.Serial).Fraction;
    public static void Clear(Mobile target) => Profiles.Remainders.Remove(target.Serial);
    internal static int? SourceMaximum256(Mobile target)=>target is Server.Mobiles.BaseCreature && target is NecromancerMinion{IsMage:true} mage
        ?NpcEquipmentResources.LifeForRegeneration(mage):target is ISourceLifeMaximum source?source.MaximumLife256
        :target is Server.Mobiles.BaseCreature creature?BoundDemonHosts.Maximum256(creature)??ReviveLife.Maximum256(creature)??NpcEquipmentResources.Maximum256(creature,0):null;
    internal static int Maximum256(Mobile target)=>PaladinConversion.Maximum256(target)??(target is AmazonDecoy decoy?decoy.Maximum256:SourceMaximum256(target)??target.HitsMax*256);
    internal static bool Full(Mobile target)=>Balance256(target)>=Maximum256(target);
    internal static int Balance256(Mobile target)
    {
        var old=Profiles.Remainders.GetValueOrDefault(target.Serial);
        int fraction=target.Hits>old.ObservedHits && target.Hits>=target.HitsMax?0:old.Fraction;
        return target.Hits*256-fraction;
    }
    internal static int BalanceAtMaximum256(Mobile target,int previousMaximum256)
    {
        var old=Profiles.Remainders.GetValueOrDefault(target.Serial);
        int fraction=target.Hits>old.ObservedHits&&(long)target.Hits*256>=previousMaximum256?0:old.Fraction;
        return Math.Min(previousMaximum256,target.Hits*256-fraction);
    }
    internal static void SetBalance256(Mobile target,int amount256)
    {
        amount256=Math.Clamp(amount256,0,Maximum256(target));int displayed=(amount256+255)/256;
        target.Hits=displayed;int remainder=displayed*256-amount256;
        if(remainder==0){Clear(target);}else{Profiles.Remainders[target.Serial]=(remainder,displayed);}
    }
    public static int Heal(Mobile target, int healing256)
    {
        if (healing256<=0 || target is not { Alive:true,Deleted:false } || target.IsDeadBondedPet || NpcUoCombat.Mortal(target)) { return 0; }
        var old=Profiles.Remainders.GetValueOrDefault(target.Serial);
        int fraction=target.Hits>old.ObservedHits && target.Hits>=target.HitsMax ? 0 : old.Fraction;
        long before=(long)target.Hits*256-fraction;
        long after=Math.Min(Maximum256(target),before+healing256);
        int displayed=(int)((after+255)/256);target.Hits=displayed;
        int remaining=(int)(displayed*256L-after);
        if (remaining==0) { Clear(target); } else { Profiles.Remainders[target.Serial]=(remaining,displayed); }
        return (int)Math.Max(0,after-before);
    }
    public static int Damage(Mobile source, Mobile target, int damage256)
        =>Damage(source,target,damage256,SkillDamageKind.Direct);
    public static int Damage(Mobile source, Mobile target, int damage256, SkillDamageKind kind)
        =>DamageCore(source,target,damage256,kind,null);
    internal static int TypedDamage(Mobile source,Mobile target,int damage256,DirectDamageParts parts,SkillDamageKind kind=SkillDamageKind.Direct,bool notifySuppressedDirect=false)
        =>DamageCore(source,target,damage256,kind,parts,notifySuppressedDirect);
    internal static int Execute(Server.Mobiles.BaseCreature source, Mobile target) =>
        DamageCore(source, target, Balance256(target), SkillDamageKind.Direct, null, execution: true);
    private static int DamageCore(Mobile source,Mobile target,int damage256,SkillDamageKind kind,DirectDamageParts? parts,bool notifySuppressedDirect=false,bool execution=false)
    {
        if (damage256 <= 0 || target is not { Alive: true, Deleted: false } || !target.CanBeDamaged()) { return 0; }
        if (source != null && target is ShameEncounter { IsExpeditionActor: true } actor
            && !ShameExpedition.AllowsCombat(actor, source)) { return 0; }
        int incoming256 = damage256;
        damage256 = NpcUoCombat.BeforeDamage(source, target, damage256, kind, parts);
        if (execution) damage256 = incoming256;
        if (damage256 <= 0) { return 0; }
        if (parts is { } typed && damage256 != incoming256)
        {
            int Scale(int value) => (int)((long)value * damage256 / incoming256);
            parts = new(Scale(typed.Physical256), Scale(typed.Magic256), Scale(typed.Fire256),
                Scale(typed.Cold256), Scale(typed.Lightning256));
        }
        if (kind == SkillDamageKind.Direct) { ClassStats.RememberMatchup(source, target); }
        // A reaction may kill/remove the recipient or change its life. Read
        // the live fractional balance only after that reaction has completed.
        // With no reaction, preserve the original single admission check.
        if(SkillDamageEvents.Notify(source,target,damage256,kind,parts,notifySuppressedDirect)
            &&(target is not{Alive:true,Deleted:false}||!target.CanBeDamaged())){return 0;}
        if(BloodOathDamageProposal.ManagedPrepared(target))
        {
            damage256=BloodOathDamageProposal.ReducePrepared(source,(Server.Mobiles.PlayerMobile)target,damage256,kind).Remaining256;
            if(damage256<=0||target is not{Alive:true,Deleted:false}||!target.CanBeDamaged()){return 0;}
        }
        if(target is Server.Mobiles.BaseCreature original&&ReviveEquipmentIncoming.Handles(original))
        {return ReviveEquipmentIncoming.Damage(source,original,damage256);}
        if (kind != SkillDamageKind.SelfCost && TryNinjaLinkDamage(source, target, damage256, out int sharedLoss))
            return sharedLoss;
        return CommitDamage(source, target, damage256);
    }

    internal static bool TryNinjaLinkDamage(Mobile source, Mobile target, int damage256, out int loss,
        bool informMount = true, bool ignoreEvilOmen = false)
    {
        loss = 0;
        if (damage256 <= 0 || source == target || target is not EncounterCreature ninja
            || NinjaHighCombat.LinkedPartner(ninja) is not { } ally || source == ally)
            return false;

        int firstLife = Balance256(ninja);
        int secondLife = Balance256(ally);
        bool survives = (long)firstLife + secondLife - damage256 >= 2;
        // Share the cost evenly until one side runs out. Leave both creatures alive while
        // the combined pool can still represent positive life for each participant.
        int first = survives ? Math.Clamp(damage256 - damage256 / 2, Math.Max(0, damage256 - secondLife + 1),
            Math.Min(damage256, firstLife - 1)) : firstLife;
        int second = survives ? damage256 - first : secondLife;
        loss = CommitDamage(source, ninja, first, survives, informMount, ignoreEvilOmen);
        CommitDamage(source, ally, second, survives, informMount, ignoreEvilOmen);
        if (survives)
        {
            if (first > 0)
                NinjaEmergencyEscape.TryStart(ninja, source);
            if (second > 0)
                NinjaEmergencyEscape.TryStart(ally, source);
        }
        return true;
    }

    private static int CommitDamage(Mobile source, Mobile target, int damage256, bool keepAlive = false,
        bool informMount = true, bool ignoreEvilOmen = false)
    {
        if (damage256 <= 0 || target is not { Alive: true, Deleted: false })
            return 0;
        var old = Profiles.Remainders.GetValueOrDefault(target.Serial);
        int fraction = target.Hits > old.ObservedHits && target.Hits >= target.HitsMax ? 0 : old.Fraction;
        long total = (long)fraction + damage256;
        int before = target.Hits;
        bool lethal=(long)before*256-total<(keepAlive ? 1 : 256);
        int whole=lethal?before:(int)Math.Min(total/256,int.MaxValue);
        var cultist = target is YewEncounter { HumanForm: true } human ? human : null;
        var daimyo = target is CitadelDaimyo { HumanForm: true } lord ? lord : null;
        if (whole > 0)
        {
            if (target is NinjaLowEncounter or NinjaHighEncounter)
                ((EncounterCreature)target).DamageWithoutNinjaLink(whole, source, informMount, ignoreEvilOmen);
            else
                target.Damage(whole, source);
            CombatDamage.Finish(target, source);
        }
        // A cultist that just changed form starts at full health, including its fractional balance.
        if (cultist is { HumanForm: false } || daimyo is { HumanForm: false }) { return 0; }
        if (!lethal && target is { Alive: true, Deleted: false } && total % 256 != 0) { Profiles.Remainders[target.Serial] = ((int)(total % 256), target.Hits); }
        else { Clear(target); }
        cultist?.TryTransform();
        daimyo?.TryReveal();
        return Math.Max(0, before - target.Hits);
    }
}
