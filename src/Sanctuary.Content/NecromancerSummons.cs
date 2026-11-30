// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Spells;

namespace Sanctuary;

public sealed record SummonSource(string Key, Dictionary<string, System.Text.Json.JsonElement> Fields);
public static class NecromancerSummons
{
    internal static Func<int> ElementRoll=()=>MageElementFromSlot(Utility.Random(3));
    internal static int MageElementFromSlot(int slot)=>slot is >=0 and <3?slot+1:throw new ArgumentOutOfRangeException(nameof(slot));
    internal static int CanonicalMageElement(int element)=>element==0?1:element is >=1 and <=3?element:throw new NotSupportedException("Unsupported saved Mage element: "+element);
    private static readonly Dictionary<string, Dictionary<string, System.Text.Json.JsonElement>> _sources = new(StringComparer.OrdinalIgnoreCase);
    public static void Load()
    {
        _sources.Clear();
        foreach (var row in BalanceCatalog.Read<SummonSource>("necromancer-summons")) { _sources.Add(row.Key, row.Fields); }
    }
    public static int Source(string key, string field, int fallback = 0) => _sources[key].TryGetValue(field, out var value)
        && value.ValueKind == System.Text.Json.JsonValueKind.Number && value.TryGetInt32(out int number) ? number : fallback;
    public static int Source(string key, string field, MonsterDifficulty difficulty)
        => Source(key, difficulty == MonsterDifficulty.Normal ? field
            : (field == "minHP" ? "MinHP" : field == "maxHP" ? "MaxHP" : field)
                + (difficulty == MonsterDifficulty.Nightmare ? "(N)" : "(H)"));
    internal static IReadOnlyDictionary<string,JsonElement> Fields(string key)=>_sources[key];
    internal static bool TryFields(string key, out Dictionary<string, JsonElement> fields) =>
        _sources.TryGetValue(key, out fields);
    public static int Formula(string key, string field, SkillValues values)
    {
        if (!_sources[key].TryGetValue(field, out var value)) { return 0; }
        return (int)values.Formula(value.ValueKind == System.Text.Json.JsonValueKind.String ? value.GetString() : value.GetRawText());
    }
    public static int Resistance(PlayerMobile owner) => SkillMechanics.Rank(owner, CombatAbility.SummonResist) is > 0
        ? SkillMechanics.Values(owner, CombatAbility.SummonResist).Diminishing(1, 2) : 0;
    public static bool Create(PlayerMobile owner,CombatAbility ability,Serial _,Point3D point)
        =>Create(owner,ability,point,null);
    internal static bool CreatePaid(PlayerMobile owner,CombatAbility ability,Point3D point,int cost)
        =>Create(owner,ability,point,()=>owner is{Alive:true,Deleted:false}&&NecromancerEffects.Pay(owner,cost));
    internal static bool BloodGolemTarget(PlayerMobile owner, Point3D point)
        => owner.Map != null && owner.Map != Map.Internal && owner.InRange(point, CombatProtocol.TeethRange)
        && owner.InLOS(point) && SpellHelper.CheckTown(owner.Location, owner) && SpellHelper.CheckTown(point, owner)
        && owner.Map.CanSpawnMobile(point);
    internal static bool CreateChargedBloodGolem(PlayerMobile owner, Point3D point, SkillValues values, Func<bool> spend)
        => BloodGolemTarget(owner, point) && Create(owner, CombatAbility.BloodGolem, point, spend, values);
    private static bool Create(PlayerMobile owner,CombatAbility ability,Point3D point,Func<bool> payment,SkillValues itemValues=null)
    {
        if(ability is not(CombatAbility.ClayGolem or CombatAbility.BloodGolem or CombatAbility.FireGolem or CombatAbility.RaiseSkeletalMage)){return false;}
        bool mage = ability == CombatAbility.RaiseSkeletalMage;
        if(mage){try{NecromancerMageBirth.Require(owner);}catch(NotSupportedException e){owner.SendMessage(0x22,e.Message);return false;}}
        if(ability==CombatAbility.ClayGolem){try{NecromancerClayBirth.Require(owner);}catch(NotSupportedException e){owner.SendMessage(0x22,e.Message);return false;}}
        if(ability==CombatAbility.BloodGolem){try{NecromancerBloodBirth.Require(owner,itemValues);}catch(NotSupportedException e){owner.SendMessage(0x22,e.Message);return false;}}
        if(ability==CombatAbility.FireGolem){try{NecromancerFireBirth.Require(owner);}catch(NotSupportedException e){owner.SendMessage(0x22,e.Message);return false;}}
        if (mage ? !SkeletonPets.TrySummonPosition(owner, ability, out point) : !owner.Map.CanSpawnMobile(point))
            return false;
        NecromancerMinion pet=ability switch{CombatAbility.ClayGolem=>new ClayGolemWorldBody(),CombatAbility.BloodGolem=>new BloodGolemWorldBody(),CombatAbility.FireGolem=>new FireGolemWorldBody(),_=>new MageWorldBody()};
        bool committed=false;
        try
        {
            if (itemValues != null && pet is BloodGolemBody charged)
                charged.PrepareFromItem(owner, itemValues);
            else
                pet.Prepare(owner, ability);
            if (!pet.SetControlMaster(owner)) { pet.Delete(); return false; }
            SummonUpgradeSnapshots.Capture(owner,pet,ability,pet.CapturedHardRank);
            pet.MoveToWorld(point, owner.Map);pet.IssueOrder(OrderType.Guard,null);
            if(pet is ClayGolemWorldBody clay){clay.BeginWorld(owner,TimedEffects.Now,SourceRandom.InitLow(NpcEquipmentRandom.SeedLow()));}
            if(pet is BloodGolemWorldBody blood){blood.BeginWorld(owner,TimedEffects.Now,SourceRandom.InitLow(NpcEquipmentRandom.SeedLow()));}
            if(pet is FireGolemWorldBody fire){fire.BeginWorld(owner,TimedEffects.Now,SourceRandom.InitLow(NpcEquipmentRandom.SeedLow()));}
            if(pet is MageWorldBody caster){caster.BeginWorld(owner,TimedEffects.Now,SourceRandom.InitLow(NecromancerMageMissiles.SeedLow()));}
            PersistentMinions.Profiles.Track(pet);
            // Debit after complete allocation, before replacing the paid old
            // pet. Reentrant mana loss rejects only
            // this candidate; its birth supplement is removed on deletion.
            if(payment!=null&&!payment()){return false;}
            if(!mage)
                NecromancerGolems.Commit(owner,pet);
            else
                NecromancerSkeletons.Commit(owner,pet);
            UndeadSummonVisuals.Arrive(pet);
            committed=true;return true;
        }
        finally{if(!committed&&!pet.Deleted){pet.Delete();}}
    }
}

[SerializationGenerator(0)]
public partial class NecromancerMinion : SkeletonGuardian
{
    private const int BloodDripIntervalMs = 10_000;
    private const int BloodDripDuration = 60; // Location effects use 50 ms units.
    private const int BloodSpecks = 0x122E;

    [SerializableField(0, setter: "private")] private CombatAbility _kind;
    [SerializableField(1, setter: "private")] private string _ranks = "{}";
    [SerializableField(2, setter: "private")] private int _element;
    [SerializableField(3, setter: "private")] private int _resistance;
    private long _nextBloodDrip = Core.TickCount + BloodDripIntervalMs;
    private MageWorld _legacyMageWorld;
    internal MageWorld LegacyMageWorld=>_legacyMageWorld??=new(this,()=>NecromancerMageMissiles.LegacyWorld(this),s=>NecromancerMageMissiles.StoreLegacyWorld(this,s));
    internal void InvalidateLegacyMageWorld()=>_legacyMageWorld?.World.Invalidate();
    public override bool UsesNativeSummonTimer=>!IsMage&&base.UsesNativeSummonTimer;
    internal void RetireNativeMageActions()
    {base.SuspendActions();AIObject?.AITimer.Stop();CantWalk=true;Combatant=null;FocusMob=null;Warmode=false;}
    public override TimeSpan BeginMelee(Mobile target)=>IsMage?TimeSpan.FromMilliseconds(MageAttackClock.End*40):base.BeginMelee(target);
    public override void SuspendActions(){base.SuspendActions();if(IsMage&&!Deleted&&MageWorld.For(this) is{} mage){mage.World.Suspend();mage.ObserveCombatTarget(false);}}
    internal override void InterruptForRecovery(){base.InterruptForRecovery();if(IsMage&&!Deleted){MageWorld.For(this)?.World.Suspend();}}
    public override void OnAfterDelete(){if(IsMage){IronGolems.Forget(this);NecromancerMageMissiles.ForgetActor(this);}if(Kind==CombatAbility.FireGolem){PaladinAuras.Clear(this);}base.OnAfterDelete();}
    private MonsterProfile _summonProfile;
    private MageBirthStats _mageBirth;
    private MageBirthStats MageBirth=>_mageBirth??=NecromancerMageBirth.Prepare(Values(Kind),Level,SummonDifficulty);
    internal override int SourceRegeneration256=>IsMage?MageBirth.Regeneration256:base.SourceRegeneration256;
    private Dictionary<string, int> _snapshot;
    private long _nextAura = Core.TickCount;
    public int SummonMagicResistance => Kind == CombatAbility.None ? 0 : NecromancerSummons.Source(SkillMechanics.For(Kind).Text("summon"), "ResMa", SummonDifficulty);
    public int FireAbsorb => Kind == CombatAbility.FireGolem ? Values(Kind).Diminishing(1, 2) : 0;
    public int VelocityPercent => Kind==CombatAbility.None?0:Passive("velocitypercent");
    public bool IsMage => Kind == CombatAbility.RaiseSkeletalMage;
    internal int MageElement=>_element;
    // Element is independent of captured birth resources, ranks, ownership,
    // actor clocks and already-created spell packets. Preserve those in place.
    internal bool MigrateMageElement()
    {
        if(!IsMage){return false;}int next=NecromancerSummons.CanonicalMageElement(_element);
        if(next==_element){return false;}_element=next;return true;
    }
    internal int MageMissileRank=>IsMage?checked((int)Values(Kind).Eval("sumsk1calc")):0;
    private Dictionary<string, int> Snapshot => _snapshot ??= JsonSerializer.Deserialize<Dictionary<string, int>>(_ranks);
    internal SkillValues CapturedValues=>Values(Kind);
    internal int CapturedHardRank=>Snapshot.GetValueOrDefault("base:"+SkillMechanics.For(Kind).SourceKey);
    private SkillValues Values(CombatAbility ability) => new(SkillMechanics.For(ability),
        key => Snapshot.GetValueOrDefault(key), key => Snapshot.GetValueOrDefault("base:" + key), Level);
    private int Passive(string stat)
    {
        var source = SkillMechanics.For(Kind);
        for (int i = 1; i <= 5; i++)
        {
            if (source.Text("passivestat" + i) == stat) { return (int)Values(Kind).Eval("passivecalc" + i); }
        }
        return 0;
    }
    public override (int Min,int Max) SkillWeaponDamage
    {
        get
        {
            if (Kind==CombatAbility.None) { return base.SkillWeaponDamage; }
            if (IsMage) { return (CombatProfile.MinDamage,CombatProfile.MaxDamage); }
            if(Kind is CombatAbility.ClayGolem or CombatAbility.BloodGolem or CombatAbility.IronGolem or CombatAbility.FireGolem){return GolemPetDamage.Damage(this);}
            string key=SkillMechanics.For(Kind).Text("summon"); int percent=Math.Max(10,100+Passive("damagepercent")+CombatAuras.DamagePercent(this)+NecromancerEffects.DamageStatPercent(this));
            int min=Math.Max(1,NecromancerSummons.Source(key,"A1MinD",SummonDifficulty)*percent/100);
            return (min,Math.Max(min,NecromancerSummons.Source(key,"A1MaxD",SummonDifficulty)*percent/100));
        }
    }
    internal override (int Min,int Max,int Percent) SourceWeaponBase
    {
        get
        {
            if(Kind==CombatAbility.None){return base.SourceWeaponBase;}
            if(IsMage){throw new NotSupportedException("Mage missiles do not use an equipment weapon packet");}
            if(Kind is CombatAbility.ClayGolem or CombatAbility.BloodGolem or CombatAbility.IronGolem or CombatAbility.FireGolem){return GolemPetDamage.Weapon(this);}
            string key=SkillMechanics.For(Kind).Text("summon");
            return (NecromancerSummons.Source(key,"A1MinD",SummonDifficulty),NecromancerSummons.Source(key,"A1MaxD",SummonDifficulty),Passive("damagepercent"));
        }
    }
    public override MonsterProfile CombatProfile
    {
        get{var profile=_summonProfile??=BuildProfile();return Kind==CombatAbility.ClayGolem?profile with{Defense=ClayGolemUpgrades.Defense(this,profile.Defense)}:profile;}
    }
    public override int GetResistance(ResistanceType type)=>Kind==CombatAbility.ClayGolem
        ?ClayGolemUpgrades.Resistance(this,type,t=>base.GetResistance(t)):Kind==CombatAbility.IronGolem
            ?IronGolemUpgrades.Resistance(this,type,t=>base.GetResistance(t)):FireGolemUpgrades.Resistance(this,type,base.GetResistance(type));
    public override long SourceLife256
    {
        get
        {
            if(Kind==CombatAbility.None){return base.SourceLife256;}
            if(IsMage){return MageBirth.Life256;}
            long basis=(long)(NecromancerSummons.Source(SkillMechanics.For(Kind).Text("summon"),"minHP",SummonDifficulty)+(IsMage?Mastery*8:0))*256;
            return basis+basis*(long)Values(Kind).Eval("calc1")/100;
        }
    }
    [Constructible] public NecromancerMinion() { }

    public override void SetLocation(Point3D newLocation, bool isTeleport)
    {
        var previous = Location;
        base.SetLocation(newLocation, isTeleport);
        if (!isTeleport)
            DripBlood(previous);
    }

    internal void DripBlood(Point3D previous)
    {
        if (Kind != CombatAbility.BloodGolem || World.Loading || Deleted || !Alive || Hidden
            || Map is not { } map || map == Map.Internal || previous.X == X && previous.Y == Y
            || !Utility.InRange(previous, Location, 1))
            return;

        long now = Core.TickCount;
        if (now - _nextBloodDrip < 0)
            return;

        _nextBloodDrip = now + BloodDripIntervalMs;
        Effects.SendLocationEffect(previous, map, BloodSpecks, BloodDripDuration);
    }

    public override bool Permitted(PlayerMobile owner)
    {
        if (ItemCasterClass is { } casterClass)
            return ClassCreation.Profiles.HasHistory(owner.Serial, casterClass);
        foreach (var history in ClassCreation.Profiles.Histories(owner.Serial))
        {
            if (history.Profile.Class == DiabloClass.Necromancer)
            { return history.Ranks.GetValueOrDefault(SkillMechanics.For(Kind).TalentId) > 0; }
        }
        return false;
    }
    private const string ItemClassKey = "item:caster-class";
    private DiabloClass? ItemCasterClass
    {
        get
        {
            if (Kind != CombatAbility.BloodGolem || !Snapshot.TryGetValue(ItemClassKey, out int value))
                return null;
            var characterClass = (DiabloClass)value;
            if (!Enum.IsDefined(characterClass))
                throw new System.IO.InvalidDataException("Invalid charged Blood Golem caster class.");
            return characterClass;
        }
    }
    public override DiabloClass SummonClass => ItemCasterClass ?? base.SummonClass;
    public virtual void Prepare(PlayerMobile owner, CombatAbility ability)
        => PrepareCore(owner, ability, null);
    protected void PrepareCore(PlayerMobile owner, CombatAbility ability, SkillValues itemValues)
    {
        if(ability==CombatAbility.RaiseSkeletalMage){NecromancerMageBirth.Require(owner);}
        _kind = ability; _summonProfile = null; _mageBirth=null; _snapshot = new(StringComparer.OrdinalIgnoreCase);
        foreach (var row in SkillMechanics.All)
        {
            if (row.CharacterClass != DiabloClass.Necromancer) { continue; }
            _snapshot[row.SourceKey] = NamedSkills.Rank(owner, row.TalentId);
            _snapshot["base:" + row.SourceKey] = ClassCreation.Profiles.GetRank(owner.Serial, row.TalentId);
        }
        int rank = itemValues?.Rank ?? SkillMechanics.Rank(owner, ability);
        if (itemValues != null)
        {
            _snapshot[SkillMechanics.For(ability).SourceKey] = rank;
            _snapshot[ItemClassKey] = (int)NamedChargeSpells.CasterClass(owner).Value;
        }
        _ranks = JsonSerializer.Serialize(_snapshot); _element = IsMage?NecromancerSummons.CanonicalMageElement(NecromancerSummons.ElementRoll()):Utility.Random(4); _resistance = NecromancerSummons.Resistance(owner);
        Initialize(owner, rank, NamedSkills.Rank(owner, "necromancer.skeletonmastery"));
        Appearance(); _summonProfile = null; SetHits(CombatProfile.Life); SetDamage(CombatProfile.MinDamage, CombatProfile.MaxDamage);
        RefreshResistances();
        if(IsMage){SkillHealth.SetBalance256(this,SkillHealth.Maximum256(this));}
    }
    protected virtual void RefreshResistances()
    {
        if (Kind == CombatAbility.None) { return; }
        string key = SkillMechanics.For(Kind).Text("summon");
        SetResistance(ResistanceType.Physical, NecromancerSummons.Source(key, "ResDm", SummonDifficulty));
        SetResistance(ResistanceType.Fire, NecromancerSummons.Source(key, "ResFi", SummonDifficulty) - FireAbsorb + _resistance);
        SetResistance(ResistanceType.Cold, NecromancerSummons.Source(key, "ResCo", SummonDifficulty) + _resistance);
        SetResistance(ResistanceType.Energy, NecromancerSummons.Source(key, "ResLi", SummonDifficulty) + _resistance);
        SetResistance(ResistanceType.Poison, NecromancerSummons.Source(key, "ResPo", SummonDifficulty) + _resistance);
    }
    internal override void RefreshDifficulty()
    {
        _summonProfile = null; _mageBirth=null; base.RefreshDifficulty(); RefreshResistances();
    }
    private void Appearance()
    {
        // Preserve the native bodies and their movement and combat animations.
        Name = IsMage ? "a skeletal mage" : Kind == CombatAbility.ClayGolem ? "a clay golem"
            : Kind == CombatAbility.BloodGolem ? "a blood golem" : "a fire golem";
        Body = IsMage ? 56 : 14; Hue = Kind switch { CombatAbility.ClayGolem => 0x96D, CombatAbility.BloodGolem => 0x21, CombatAbility.FireGolem => 0x489, _ => 0 };
        RangeFight = IsMage ? 10 : 1;
    }
    private MonsterProfile BuildProfile()
    {
        if (Kind == CombatAbility.None) { return SkeletonStats.For(Level, Rank, Mastery, difficulty: SummonDifficulty); }
        string key = SkillMechanics.For(Kind).Text("summon"); var values = Values(Kind);
        int life = NecromancerSummons.Source(key, "minHP", SummonDifficulty), min = NecromancerSummons.Source(key, "A1MinD", SummonDifficulty), max = NecromancerSummons.Source(key, "A1MaxD", SummonDifficulty);
        int defense = NecromancerSummons.Source(key, "AC", SummonDifficulty), attack = NecromancerSummons.Source(key, "A1TH", SummonDifficulty);
        if (IsMage)
        {
            var birth=MageBirth;
            return new(birth.Level,Math.Max(1,birth.Life256/256),birth.Attack,birth.Armor,Math.Max(1,min),Math.Max(min,max),DruidWolfGeometry.Clock("A1",source:"necromage-animation").End*40,
                720*8/Math.Max(1,NecromancerSummons.Source(key,"Velocity",8)),0,0,0,0,0);
        }
        else
        {
            life = life * (100 + (int)values.Eval("calc1")) / 100;
            attack += Passive("tohit"); defense += Passive("armorclass");
            int damageBonus = Passive("damagepercent");
            min = min * (100 + damageBonus) / 100; max = max * (100 + damageBonus) / 100;
            if(Kind is CombatAbility.ClayGolem or CombatAbility.BloodGolem or CombatAbility.IronGolem or CombatAbility.FireGolem){(min,max)=GolemPetDamage.Damage(this,false);}
        }
        int petLevel = Math.Clamp(Rank + 3 * Level / 4, 1, Level);
        attack += NecromancerSummons.Source("level-" + petLevel, "L-TH", SummonDifficulty);
        defense += NecromancerSummons.Source("level-" + petLevel, "L-AC", SummonDifficulty);
        int movement = 720 * 8 / Math.Max(1, NecromancerSummons.Source(key, "Velocity", 8));
        movement = movement * 100 / (100 + Passive("velocitypercent"));
        return new(petLevel, Math.Max(1, life), attack, defense, Math.Max(1, min), Math.Max(min, max), IsMage ? 1000 : 720, movement, 0, 0, 0, 0, 0);
    }
    internal (int Action,int End) MageAttackClock=>IsMage?DruidWolfGeometry.Clock("A1",
        SourceAttackRate.Speed(NecromancerSummons.Source("necromage-animation","A1Speed"),0,SourceAttackRate.WolfRate(this)),"necromage-animation")
        :throw new InvalidOperationException("Only skeletal mages use the SK hth skill clock");
    protected override (int Cycle,int Action) MeleeClock()
    {
        if(!IsMage){return base.MeleeClock();}
        var clock=MageAttackClock;return(checked(clock.End*40),checked(clock.Action*40));
    }
    protected override bool CheckAttackHit(Mobile target) => IsMage || base.CheckAttackHit(target);
    protected override void Strike(Mobile target)
    {
        if (IsMage)
        {
            NecromancerMageMissiles.Launch(this,target,TimedEffects.Now);
            return;
        }
        SkillHitResult hit;
        var point = target.Location;
        var map = target.Map;
        if(NpcEquipmentDamage.TryResolve(this,target,out var equippedHit)){hit=equippedHit;}
        else
        {
            int physical=Utility.RandomMinMax(SkillWeaponDamage.Min,SkillWeaponDamage.Max);
            var spectral=NpcSpectralHit.Capture(this,bound=>Utility.Random(bound));
            hit=SkillCombat.ResolveHitParts(this,target,SpectralHit.Direct(new(physical,0,0,0,0),spectral?.Roll),true,true);
            NpcSpectralHit.After(this,target,spectral,TimedEffects.Now);
        }
        if (Kind == CombatAbility.BloodGolem) { HealFromBloodHit(target, hit.Physical, hit.LifeBefore); }
        if (NecromancerGolems.Ability(Kind)) { UndeadSummonVisuals.MeleeContact(this, map, point); }
    }
    public static int BloodHealingBudget(int physical, int lifeBefore, int drain, int conversion)
        => (int)Math.Clamp(Math.Min((long)Math.Max(0, physical) * Math.Clamp(drain, 0, 100) / 100,
            Math.Max(0, lifeBefore)) * Math.Max(0, conversion) / 100, 0, int.MaxValue);
    public void HealFromBloodHit(Mobile target, int physical, int lifeBefore = int.MaxValue)
    {
        if (Kind != CombatAbility.BloodGolem || !Alive || Deleted || physical <= 0
            || target is not BaseCreature creature || ControlMaster is not { Alive: true, Deleted: false } owner) { return; }
        var values = Values(Kind);
        int healing = BloodHealingBudget(physical, lifeBefore, GemCombat.Drain(creature), (int)values.Eval("calc2"));
        // EventFunc23 allocates the owner's share first, then redirects either recipient's unused healing.
        int ownerShare = (int)((long)healing * values.Param(3) / 100);
        int ownerRestored = Heal(owner, ownerShare);
        int remaining = healing - ownerRestored;
        int restored = Heal(this, remaining);
        remaining -= restored;
        int overflow = Heal(owner, remaining);
        if (restored > 0) { GolemEffects.Heal(this); }
        if (ownerRestored > 0 || overflow > 0) { GolemEffects.Heal(owner); }
    }
    private static int Heal(Mobile recipient, int amount)
    {
        int accepted = Math.Min(Math.Max(0, recipient.HitsMax - recipient.Hits), amount);
        recipient.Hits += accepted; return accepted;
    }
    public override void OnThink()
    {
        if(IsMage){AIObject?.AITimer.Stop();Combatant=null;FocusMob=null;Warmode=false;MageWorld.TryAdopt(this,TimedEffects.Now);return;}
        base.OnThink();
        if (Kind != CombatAbility.FireGolem || Deleted || !Alive || Map == Map.Internal || ControlMaster is not PlayerMobile owner
            || Core.TickCount - _nextAura < 0) { return; }
        _nextAura = Core.TickCount + 2000;
        PulseFireAura(owner);
    }
    protected virtual void PulseFireAura(PlayerMobile owner)
        =>FireGolemUpgrades.Pulse(this,owner,TimedEffects.Now,n=>Utility.Random(n));
    public virtual void Explode()
    {
        if (Kind == CombatAbility.FireGolem && Alive && !Deleted && ControlMaster is PlayerMobile owner && Map != Map.Internal)
        {
            var values = Values(Kind);
            foreach (var target in SkillCombat.Targets(owner, Location, SkillGeometry.Tiles(values.Eval("calc4"))))
            { SkillCombat.HitParts(this, target, new(values.Eval("calc2"), values.Eval("calc3"), 0, 0, 0), true); }
            GolemEffects.FireDeath(Location, Map);
        }
    }
    public override bool OnBeforeDeath()
    {
        if(this is not FireGolemDeathBody){Explode();}
        return base.OnBeforeDeath();
    }
    [AfterDeserialization] private void AfterSummonLoad()
    {
        _snapshot = null; _summonProfile = null; _mageBirth=null; _nextAura = Core.TickCount + 2000; MigrateMageElement(); Appearance();
        int life = Hits; SetHits(CombatProfile.Life); Hits = Math.Min(life, HitsMax);
        SetDamage(CombatProfile.MinDamage, CombatProfile.MaxDamage);if(IsMage){RetireNativeMageActions();}
    }
}
