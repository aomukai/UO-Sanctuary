// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Server.Text;
using ModernUO.Serialization;
using Server;
using Server.Collections;
using Server.Gumps;
using Server.Items;
using Server.Mobiles;
using Server.Network;

[assembly: InternalsVisibleTo("Sanctuary.Integration")]

namespace Sanctuary;

public static class SkeletonStats
{
    internal static (int Min,int Max,int Percent) WeaponBase(int rank,int mastery,MonsterDifficulty difficulty)
    {
        rank=Math.Clamp(rank,1,255);mastery=Math.Clamp(mastery,0,255);
        int flat=SkillValues.Tier(0,rank,i=>new[]{0,1,2,3,4}[i-1])+2*mastery;
        return (NecromancerSummons.Source("necroskeleton","A1MinD",difficulty)+flat,
            NecromancerSummons.Source("necroskeleton","A1MaxD",difficulty)+flat,7*Math.Max(0,rank-3));
    }
    // Expansion: pinned MonStats necroskeleton, MonLvl L-AC/L-TH,
    // and Skills Raise Skeleton/Skeleton Mastery. See docs/death-and-pets.md.
    public static MonsterProfile For(int level, int rank, int mastery, int auraDamagePercent = 0, MonsterDifficulty difficulty = MonsterDifficulty.Normal)
    {
        level = Math.Clamp(level, 1, 99);
        rank = Math.Clamp(rank, 1, 255);
        mastery = Math.Clamp(mastery, 0, 255);
        int extraRanks = Math.Max(0, rank - 3);
        int life = (NecromancerSummons.Source("necroskeleton", "minHP", difficulty) + 8 * mastery) * (2 + extraRanks) / 2;
        int ratingBonus = 15 * (rank + mastery);
        int levelAttack = NecromancerSummons.Source("level-" + level, "L-TH", difficulty);
        var weapon=WeaponBase(rank,mastery,difficulty);
        int damagePercent = Math.Max(10,100 + weapon.Percent + auraDamagePercent);
        return new MonsterProfile(level, life, NecromancerSummons.Source("necroskeleton", "A1TH", difficulty) + levelAttack + ratingBonus,
            NecromancerSummons.Source("necroskeleton", "AC", difficulty) + NecromancerSummons.Source("level-" + level, "L-AC", difficulty) + ratingBonus,
            weapon.Min * damagePercent / 100,
            weapon.Max * damagePercent / 100,
            720, 240, 0, 0, 0, 0, 0);
    }
}

public static class SkeletonPets
{
    public const int Range = 8;
    public static int Rank(PlayerMobile owner) => ClassCreation.Profiles.TryGet(owner.Serial, out var profile)
        && profile.Class == DiabloClass.Necromancer ? NamedSkills.Rank(owner, "necromancer.raiseskeleton") : 0;
    public static int Limit(int rank) => rank <= 3 ? rank : 3 + (rank - 3) / 3;
    public static int Mana(PlayerMobile owner) => 5 + Rank(owner);
    public static bool Usable(PlayerMobile owner, Corpse corpse) => owner.Alive
        && corpse is { Deleted: false, Parent: null, OwnerWasBaseCreature: true, OwnerWasSummoned: false,
            Carved: false, Animated: false, SanctuaryHarvested: false, SanctuaryConsumed: false, SanctuaryRestInPeace: false, IsBones: false }
        && !CorpseSkillRules.Shattered(corpse) && !CorpseSkillRules.NoSelect(corpse) && corpse.Owner is not BaseVendor && corpse.Owner is not BaseCreature { Controlled: true }
        && corpse.Map == owner.Map && owner.InRange(corpse, Range) && Math.Abs(owner.Z - corpse.Z) < 16
        && owner.CanSee(corpse) && owner.InLOS(corpse) && corpse.CanLoot(owner, null) && !corpse.IsCriminalAction(owner);
    public static int Count(PlayerMobile owner)
    {
        int count = 0;
        foreach (var pet in owner.AllFollowers ?? [])
        {
            if (pet is SkeletonGuardian { Deleted: false, Alive: true } guardian && guardian.ControlMaster == owner && NecromancerSkeletons.Kind(guardian)==CombatAbility.RaiseSkeleton)
            {
                count++;
            }
        }
        return count;
    }
    internal static bool TrySummonPosition(PlayerMobile owner, CombatAbility ability, out Point3D point)
    {
        point = default;
        return NecromancerCastRegions.Allowed(owner, ability)
            && PersistentMinions.FindPosition(owner.Map, owner.Location,
                spot => owner.InLOS(spot) && !Server.Spells.SpellHelper.IsTown(spot, owner), out point);
    }

    public static bool Raise(PlayerMobile owner)
    {
        if (Rank(owner) <= 0 || owner.Mana < Mana(owner)
            || !TrySummonPosition(owner, CombatAbility.RaiseSkeleton, out var position))
        {
            return false;
        }
        try{NecromancerSkeletonBirth.Require(owner);}catch(NotSupportedException e){owner.SendMessage(0x22,e.Message);return false;}
        // Use the existing actor stream supplier at birth; original D2 world
        // owner/pet seed transport remains a separately documented adapter.
        int hard=ClassCreation.Profiles.GetRank(owner.Serial,"necromancer.raiseskeleton");
        var pet=SkeletonWorldBody.CreatePrepared(owner,Rank(owner),NamedSkills.Rank(owner,"necromancer.skeletonmastery"),
            position,TimedEffects.Now,SourceRandom.InitLow(NpcEquipmentRandom.SeedLow()),hard);
        if(pet==null){return false;}
        pet.IssueOrder(OrderType.Guard, null);
        if(!NecromancerEffects.Pay(owner,Mana(owner)*256)){pet.Delete();return false;}
        NecromancerSkeletons.Commit(owner,pet);
        UndeadSummonVisuals.Arrive(pet);
        return true;
    }
    public static void Dismiss(PlayerMobile owner)
    {
        using var pets = PooledRefList<SkeletonGuardian>.Create();
        foreach (var follower in owner.AllFollowers ?? [])
        {
            if (follower is SkeletonGuardian pet && pet.ControlMaster == owner)
            {
                pets.Add(pet);
            }
        }
        foreach (var pet in pets)
        {
            pet.Delete();
        }
    }
}

[SerializationGenerator(0)]
public partial class SkeletonGuardian : BaseCreature, IPersistentMinion
{
    internal SkeletonAppearance CosmeticAppearance => this switch
    {
        NecromancerMinion { Kind: CombatAbility.BloodGolem } => SkeletonAppearance.BloodGolem,
        NecromancerMinion { Kind: CombatAbility.FireGolem } => SkeletonAppearance.FireGolem,
        IronGolemBody => SkeletonAppearance.IronGolem,
        AmazonValkyrieBody valkyrie => valkyrie.ChampionAppearance,
        DruidGrizzlyBody bear => SkeletonAppearanceProtocol.Grizzly(GrizzlyUpgrades.HardRank(bear)),
        NecromancerMinion { IsMage: true } mage => SkeletonAppearanceProtocol.RaisedMage(MagePetBuffs.HardRank(mage), mage.MageElement),
        _ when NecromancerSkeletons.Kind(this) == CombatAbility.RaiseSkeleton =>
            SkeletonAppearanceProtocol.For(false, SkeletonPetUpgrades.HardRank(this)),
        _ => SkeletonAppearance.None
    };

    public override void SendAppearanceTo(NetState state)
    {
        var appearance = CosmeticAppearance;
        if (appearance == SkeletonAppearance.None && NecromancerSkeletons.Kind(this) == CombatAbility.None)
        {
            return;
        }

        SkeletonAppearancePackets.Send(state, Serial, appearance);
    }

    public virtual DiabloClass SummonClass => DiabloClass.Necromancer;
    public virtual bool Permitted(PlayerMobile owner)
    {
        foreach(var history in ClassCreation.Profiles.Histories(owner.Serial))
        {if(history.Profile.Class==SummonClass){return history.Ranks.TryGetValue("necromancer.raiseskeleton",out var rank) && rank>0;}}
        return false;
    }
    public MonsterDifficulty SummonDifficulty => SummonDifficulties.For(this);
    [SerializableField(0, setter: "private")]
    private int _level = 1;
    [SerializableField(1, setter: "private")]
    private int _rank = 1;
    [SerializableField(2, setter: "private")]
    private int _mastery;
    private TimerExecutionToken _attackTimer, _restoreTimer;
    private Mobile _target;
    private Point3D _origin;
    private Map _originMap;
    private long _nextAttack = Core.TickCount;
    private long _lastRecovery, _recoveryFraction;
    private MonsterProfile _profile;
    // Explicit owner-facet difficulty; action/movement periods are project balance values.
    public virtual MonsterProfile CombatProfile
    {
        get
        {
            var basis=_profile??=CreateProfile();int bonus=SkeletonPetUpgrades.MovementPercent(this);
            return bonus==0?basis:basis with{MoveMs=EncounterProfiles.MovementInterval(basis.MoveMs,bonus)};
        }
    }
    public virtual (int Min,int Max) SkillWeaponDamage
    {
        get { var profile=SkeletonStats.For(Level,Rank,Mastery,CombatAuras.DamagePercent(this)+NecromancerEffects.DamageStatPercent(this),SummonDifficulty); return (profile.MinDamage,profile.MaxDamage); }
    }
    internal virtual (int Min,int Max,int Percent) SourceWeaponBase=>SkeletonStats.WeaponBase(Rank,Mastery,SummonDifficulty);
    private MonsterProfile CreateProfile() => SkeletonStats.For(Level, Rank, Mastery, difficulty: SummonDifficulty);
    // Summon creation writes this FP256 result into its base life before BO.
    public virtual long SourceLife256=>((long)NecromancerSummons.Source("necroskeleton","minHP",SummonDifficulty)+8*Math.Clamp(Mastery,0,255))*256*(2+Math.Max(0,Math.Clamp(Rank,1,255)-3))/2;
    internal virtual string SourceMonsterId=>this is NecromancerMinion{Kind:not CombatAbility.None} minion?SkillMechanics.For(minion.Kind).Text("summon"):"necroskeleton";
    internal virtual int SourceRegeneration256=>5;
    internal virtual int SourceDefensePercent=>0;
    private bool IsDruidSpiritOrVine => this is DruidOakBody or DruidCreeperBody or DruidRecyclerBody;
    public override bool CanTarget => !IsDruidSpiritOrVine && base.CanTarget;

    [Constructible]
    public SkeletonGuardian() : base(AIType.AI_Melee, FightMode.Closest, 14)
    {
        Blessed = IsDruidSpiritOrVine;
        Name = "a skeleton guardian";
        Body = 50;
        BaseSoundID = 0x48D;
        Summoned = true;
        ControlSlots = 0;
        NoKillAwards = true;
        RangeFight = 1;
        SetStr(20);
        SetDex(20);
        SetInt(0);
        SetMana(0);
        SetStam(100);
        SetHits(21);
        SetDamage(1, 2);
    }
    public void Initialize(PlayerMobile owner, int rank, int mastery)
    {
        _level = ClassStats.Level(owner);
        _rank = rank;
        _mastery = mastery;
        SummonDifficulties.Created(this, owner);
        _profile = null;
        SetHits(CombatProfile.Life);
        SetDamage(CombatProfile.MinDamage, CombatProfile.MaxDamage);
        int resist = NecromancerSummons.Resistance(owner);
        SetResistance(ResistanceType.Fire, resist); SetResistance(ResistanceType.Cold, resist);
        SetResistance(ResistanceType.Energy, resist); SetResistance(ResistanceType.Poison, resist);
    }
    internal virtual void RefreshDifficulty()
    {
        _profile = null;
        SetHits(CombatProfile.Life); SetDamage(CombatProfile.MinDamage, CombatProfile.MaxDamage);
    }
    public override bool Commandable => false;
    public override bool IsBondable => false;
    public override bool DeleteCorpseOnDeath => true;
    public override bool CanRegenHits => false;
    public override bool CanRegenMana => false;
    public override bool BardImmune => true;
    public override bool BleedImmune => true;
    public override Poison PoisonImmune => Poison.Lethal;
    public override bool ReduceSpeedWithDamage => false;
    public override bool IsEnemy(Mobile mobile) => ControlMaster is PlayerMobile owner && ClassCombat.IsHostile(owner, mobile);
    public override Mobile Combatant
    {
        get => base.Combatant;
        set
        {
            // Item casts have a separate explicit target frame. Keep native
            // retaliation from replacing ordinary combat targeting mid-cast;
            // dead/deleted cleanup and all changes outside that scope proceed.
            if (Alive && !Deleted && NpcItemSpellCasts.KeepsCombatTarget(this)) { return; }
            base.Combatant = value;
        }
    }
    public override bool CanBeHarmful(Mobile target, bool message, bool ignoreOurBlessedness) => IsEnemy(target)
        && base.CanBeHarmful(target, message, ignoreOurBlessedness || IsDruidSpiritOrVine);
    public override void GenerateLoot(bool spawning) { }
    public override void GetSpeeds(out double activeSpeed, out double passiveSpeed)
    {
        activeSpeed = 0.1;
        passiveSpeed = 0.2;
    }
    public override void GetMoveSpeeds(out double activeMoveSpeed, out double passiveMoveSpeed)
    {
        activeMoveSpeed = passiveMoveSpeed = CombatProfile.MoveMs / 1000.0;
    }
    public override void OnThink()
    {
        if (!PersistentMinions.CanThink(this))
        {
            return;
        }
        RecoverLife(Core.TickCount);
        if (Combatant != null && !IsEnemy(Combatant))
        {
            Combatant = null;
            FocusMob = null;
        }
        if (ControlOrder != OrderType.Guard)
        {
            IssueOrder(OrderType.Guard, null);
        }
        base.OnThink();
    }
    internal void RecoverLife(long now)
    {
        if(this is RaisedSkeleton or ClayGolemBody or BloodGolemBody or FireGolemBody or NecromancerMinion{IsMage:true}||NpcEquipmentRegeneration.Handles(this)){NpcEquipmentRegeneration.Recover(this,now);return;}
        NpcEquipmentRegeneration.Reset(this);
        if (_lastRecovery == 0 || !Alive || Deleted || Poisoned || !TimedEffects.CanRegenerateHits(this)
            || Map == null || Map == Map.Internal || Hits >= HitsMax)
        {
            _lastRecovery = now;
            _recoveryFraction = 0;
            return;
        }
        // D2MOO initializes HPRegen from base life: ((21 << 8) * 4) >> 12 = 5.
        // At 25 frames/sec this is 125/256 life/sec, independent of skill life bonuses.
        _recoveryFraction += Math.Max(0, now - _lastRecovery) * (BattleOrders.Regeneration256(this)*25L);
        _lastRecovery = now;
        int heal = (int)Math.Min(HitsMax - Hits, _recoveryFraction / 256000);
        _recoveryFraction %= 256000;
        if (heal > 0)
        {
            Hits += heal;
            if (Hits >= HitsMax)
            {
                _recoveryFraction = 0;
            }
        }
    }
    protected virtual bool CanHit(Mobile target) => Alive && !Deleted && AlliedOverlap.Allowed(this) && !Frozen && !Paralyzed && Map != Map.Internal && CreatureHitRecovery.Remaining(this) == 0
        && IsEnemy(target) && target.Map == Map && InRange(target, RangeFight) && Math.Abs(target.Z - Z) < 16 && InLOS(target);
    protected virtual (int Cycle,int Action) MeleeClock()
    {int cycle=PaladinOffense.CreatureCycle(this,CombatProfile.AttackMs);return(cycle,cycle/2);}
    protected virtual bool PrepareMeleeContact(Mobile target)=>true;
    protected virtual bool CanReleaseMeleeContact(Mobile target)=>CanHit(target);
    protected virtual void DiscardMeleeContact(){}
    protected virtual void ResolveMeleeContact(Mobile target)
    {
        using var attemptedMelee=PaladinThorns.Attempt(this,target,this is NecromancerMinion{IsMage:true});
        if(CheckAttackHit(target)){Strike(target);}
    }
    public virtual TimeSpan BeginMelee(Mobile target)
    {
        var clock=MeleeClock();int milliseconds=clock.Cycle;
        var cycle = TimeSpan.FromMilliseconds(milliseconds);
        if (!CanHit(target) || _attackTimer.Running || Core.TickCount - _nextAttack < 0)
        {
            return cycle;
        }
        if(!PrepareMeleeContact(target)){return cycle;}
        _target = target;
        _origin = Location;
        _originMap = Map;
        _nextAttack = Core.TickCount + milliseconds;
        Direction = GetDirectionTo(target);
        Animate(4, 5, 1, true, false, 0);
        DoHarmful(target);
        Timer.StartTimer(TimeSpan.FromMilliseconds(clock.Action), ResolveMelee, out _attackTimer);
        return cycle;
    }
    private void ResolveMelee()
    {
        var target = _target;
        _target = null;
        if (Map == _originMap && Location == _origin && CanReleaseMeleeContact(target)){ResolveMeleeContact(target);}
        else{DiscardMeleeContact();}
        _originMap = null;
        DiscardMeleeContact();
    }
    protected virtual bool CheckAttackHit(Mobile target) => ClassStats.CheckHit(this, target) == true;
    protected virtual void Strike(Mobile target)
    {
        if(NpcEquipmentDamage.TryStrike(this,target)){return;}
        SkillCombat.HitParts(this, target,
            new(Utility.RandomMinMax(SkillWeaponDamage.Min, SkillWeaponDamage.Max), 0, 0, 0, 0), true, true);
    }
    internal virtual void InterruptForRecovery()
    {
        DiscardMeleeContact();
        _attackTimer.Cancel();
        _target = null;
        _originMap = null;
    }
    public override void Damage(int amount, Mobile from = null, bool informMount = true, bool ignoreEvilOmen = false)
    {
        if (!ClassCombat.Friendly(from, this))
        {
            base.Damage(amount, from, informMount, ignoreEvilOmen);
        }
    }
    public override void OnDoubleClick(Mobile from)
    {
        if (from == ControlMaster)
        {
            PetStatsGump.DisplayTo(from);
        }
        else
        {
            base.OnDoubleClick(from);
        }
    }
    public override void OnDelete()
    {
        UndeadSummonVisuals.Depart(this);
        DruidSummonVisuals.Depart(this);
        WarlockDemonVisuals.Depart(this);
        NpcItemProcs.Forget(this);
        SummonUpgradeSnapshots.Forget(this);
        SuspendActions();
        _restoreTimer.Cancel();
        base.OnDelete();
    }
    internal void ResetLifeRecovery()
    {
        _lastRecovery = _recoveryFraction = 0;NpcEquipmentRegeneration.Reset(this);
    }
    public virtual void SuspendActions()
    {
        DiscardMeleeContact();
        ResetLifeRecovery();
        _attackTimer.Cancel();
        _target = null;
        _originMap = null;
        _nextAttack = Core.TickCount + CombatProfile.AttackMs;
    }
    [AfterDeserialization]
    private void AfterLoad()
    {
        if (IsDruidSpiritOrVine)
            Blessed = true;
        _profile = null;
        // Recalculate corrected derived stats, preserving saved current life.
        if (GetType() == typeof(SkeletonGuardian))
        {
            int life = Hits;
            SetHits(CombatProfile.Life);
            Hits = Math.Min(life, HitsMax);
            SetDamage(CombatProfile.MinDamage, CombatProfile.MaxDamage);
        }
        _nextAttack = Core.TickCount + CombatProfile.AttackMs;
        Timer.StartTimer(TimeSpan.Zero, () => PersistentMinions.Restore(this), out _restoreTimer);
    }
}

public sealed class PetStatsGump : DynamicGump
{
    private readonly PlayerMobile _owner;
    public override bool Singleton => true;
    internal PetStatsGump(PlayerMobile owner) : base(60, 40) => _owner = owner;
    public static void DisplayTo(Mobile mobile)
    {
        if (mobile is PlayerMobile { NetState: not null } player && ClassCombat.Enabled(player))
        {
            player.SendGump(new PetStatsGump(player));
        }
    }
    internal static string DamageText(SkeletonGuardian pet)
    {
        if(pet is not NecromancerMinion{IsMage:true} mage)
        {var profile=pet.CombatProfile;return $"Damage {profile.MinDamage}–{profile.MaxDamage}";}
        var packet=MageBasicSkills.Packet(mage);
        string spell=packet.Spell switch{CombatAbility.FireBolt=>"Fire Bolt",CombatAbility.IceBolt=>"Ice Bolt",CombatAbility.ChargedBolt=>"Charged Bolt",_=>throw new NotSupportedException("Unknown Mage basic spell")};
        string element=packet.Element switch{"fire"=>"Fire","cold"=>"Cold","ltng"=>"Lightning",_=>throw new NotSupportedException("Unknown Mage basic element")};
        return FormattableString.Invariant($"{spell} rank {packet.Rank}: {element} damage {packet.Minimum256/256.0:0.##}–{packet.Maximum256/256.0:0.##} per bolt<BR>Bolts per volley {MageBasicSkills.Count(mage)*MageBasicSkills.Copies(mage)} (before critical hits and target resistances)");
    }
    protected override void BuildLayout(ref DynamicGumpBuilder builder)
    {
        if (!ClassCreation.Profiles.TryGet(_owner.Serial, out var profile))
            return;

        var pets = (_owner.AllFollowers ?? []).OfType<BaseCreature>()
            .Where(pet => pet is { Alive: true, Deleted: false, IsDeadBondedPet: false }
                && pet.ControlMaster == _owner && PersistentMinions.Active(_owner, pet))
            .OrderBy(pet => pet.Name, StringComparer.OrdinalIgnoreCase).ThenBy(pet => pet.Serial.Value).ToArray();
        bool necromancer = profile.Class == DiabloClass.Necromancer;
        int height = pets.Length == 0 ? (necromancer ? 193 : 163) : 410;
        builder.AddBackground(0, 0, 510, height, 5054);
        builder.AddLabel(20, 14, 0x481, $"Pets — {DiabloClasses.DisplayName(profile.Class, _owner.Female)}");
        int top = 56;
        if (necromancer)
        {
            var counts = SkillBindingNetwork.CountSummons(_owner);
            builder.AddLabel(20, top, 0x47E, $"Skeletons {counts.Warriors}/{SkeletonPets.Limit(SkeletonPets.Rank(_owner))}"
                + $"    Mages {counts.Mages}/{NecromancerArmyLimits.For(_owner, CombatAbility.RaiseSkeletalMage)}"
                + $"    Revives {counts.Revives}/{NecromancerArmyLimits.For(_owner, CombatAbility.Revive)}");
            top += 30;
        }

        using var text = ValueStringBuilder.Create();
        if (pets.Length == 0)
            text.Append("You have no pets summoned for this class.");
        foreach (var pet in pets)
        {
            string name = System.Net.WebUtility.HtmlEncode(pet.Name);
            bool raised = pet is SkeletonGuardian guardian && NecromancerSkeletons.Kind(guardian) != CombatAbility.None;
            string heading = pet switch
            {
                NecromancerMinion { IsMage: true } => "Skeletal Mage",
                DruidRavenBody { FlockSize: > 1 } raven => $"{name} ({raven.FlockSize} ravens)",
                _ => name
            };
            text.Append($"<BASEFONT COLOR=#FFD37A>{heading}");
            if (pet is SkeletonGuardian summon)
                text.Append($" — Level {summon.CombatProfile.Level}, {(raised ? "Raise rank" : "Summon rank")} {summon.Rank}");
            text.Append("</BASEFONT><BR>");
            if (MinionSafeAreas.Parked(pet))
                text.Append("Waiting to return<BR>");
            text.Append($"Life {pet.Hits}/{pet.HitsMax}");
            if (pet is SkeletonGuardian fighter)
            {
                var stats = fighter.CombatProfile;
                if (fighter is NecromancerMinion { IsMage: true } || stats.MaxDamage > 0)
                    text.Append($" | {DamageText(fighter)}");
                if (fighter is AssassinShadowBody { Training: > 0 } shadow)
                {
                    bool master = shadow.Prepared.Capture.Ability == CombatAbility.ShadowMaster;
                    if (shadow.Training >= 5) text.Append("<BR>Extra Fast");
                    if (shadow.Training >= 10) text.Append(master ? " | Iron Skin" : " | Dodge");
                    if (shadow.Training >= 15) text.Append(master ? " | Natural Resistance" : " | Avoid");
                    if (shadow.Training >= 20) text.Append(master ? " | Mirrored Blades" : " | Evade");
                }
                if (fighter is AmazonValkyrieBody { Kit: {} kit })
                {
                    text.Append($"<BR>{CraftResources.GetName(kit.Metal)} plate and lance");
                    if (kit.Points >= 5) text.Append(" | Extra Fast");
                    if (kit.Points >= 10) text.Append($" | Jab {fighter.Rank}");
                    if (kit.Points >= 15) text.Append($" | Impale {fighter.Rank}");
                    if (kit.Points >= 20) text.Append(" | Stone Skin");
                    foreach (var bonus in kit.Rolls.GroupBy(r => r.Code))
                    {
                        string label = bonus.Key.Replace('-', ' ');
                        string unit = bonus.Key.EndsWith("-per-five") ? "" : "%";
                        text.Append($"<BR>+{bonus.Sum(r => r.Value)}{unit} {label}");
                    }
                }
                if (raised || fighter is NecromancerMinion)
                {
                    text.Append($"<BR>Attack rating {stats.AttackRating} | Defense {stats.Defense}");
                    text.Append($"<BR>Attack {stats.AttackMs} ms | Movement {stats.MoveMs} ms/tile");
                }
            }
            text.Append($"<BR>Resists: Physical {pet.PhysicalResistance}, Fire {pet.FireResistance}, Cold {pet.ColdResistance}, Poison {pet.PoisonResistance}, Lightning {pet.EnergyResistance}<BR><BR>");
        }
        builder.AddHtml(20, top, 470, height - 65 - top, text.ToString(), background: false, scrollbar: true);
        builder.AddButton(20, height - 45, 4005, 4007, 1);
        builder.AddLabel(55, height - 45, 0x481, "Refresh");
        builder.AddButton(405, height - 45, 4017, 4019, 0);
        builder.AddLabel(440, height - 45, 0x481, "Close");
    }
    public override void OnResponse(NetState sender, in RelayInfo info)
    {
        if (sender.Mobile == _owner && info.ButtonID == 1)
        {
            DisplayTo(_owner);
        }
    }
}
