// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Buffers;
using System.Collections.Generic;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

public static class ClassCombat
{
    public sealed class Session
    {
        internal bool RangedEngaged;
        internal Serial WildTarget;
        internal long WildUntil;
        public Serial Target { get; internal set; }
        public CombatAbility Left { get; set; } = CombatAbility.BasicAttack;
        public CombatAbility Right { get; set; } = CombatAbility.Teeth;
        public uint Sequence { get; internal set; }
        public long NextAction { get; internal set; } = Core.TickCount;
        public CombatAbility PendingAbility { get; internal set; }
        public long EffectAt { get; internal set; } = Core.TickCount;
        public long RecoveryUntil { get; internal set; } = Core.TickCount;
        public ActionTiming Timing { get; internal set; }
        public byte Animation { get; internal set; }
        internal Serial PendingTarget, PendingWeapon;
        internal TeleportCast PendingTeleport;
        internal NamedChargeSpells.Pending PendingNamedCharge;
        internal DruidPlayerForm AttackForm;
        internal DruidFormCasting.Pending Transform;
        internal DruidVineCasting.Pending VineCast;
        internal AmazonSlowMissilesCasting.Pending SlowMissilesCast;
        internal DruidFormInterruption.Action FormAction;
        internal PaladinZeal.Series Zeal;
        internal PaladinCharge.Flight Charge;
        internal PaladinConversion.Prepared Conversion;
        internal PaladinSacrifice.Prepared SacrificeAttack;
        internal PaladinVengeance.Prepared VengeanceAttack;
        internal HolyShields.Pending HolyShieldStart;
        internal BarbarianMelee.Prepared BarbarianAttack;
        internal BarbarianDoubleThrow.Series DoubleThrow;
        internal BarbarianPairedMelee.Series PairedMelee;
        internal BarbarianPairedMelee.Series DoubleSwing=>PairedMelee?.Ability==CombatAbility.DoubleSwing?PairedMelee:null;
        internal BarbarianPairedMelee.Series Frenzy=>PairedMelee?.Ability==CombatAbility.Frenzy?PairedMelee:null;
        internal AmazonJab.Series Jab;
        internal AmazonImpale.Attack Impale;
        internal AmazonFend.Series Fend;
        internal AmazonStrafe.Series Strafe;
        internal AmazonMelee.Prepared AmazonAttack;
        internal TigerStrikes.Pending TigerAttack;
        internal DragonTails.Prepared TailAttack;
        internal DragonTalons.Series Talon;
        internal CleaveActionProposal.Action Cleave;
        internal DeathMarkCasting.Pending DeathMark;
        internal EngorgeCasting.Pending Engorge;
        internal BloodBoilCasting.Pending BloodBoil;
        internal EchoingStrikeCasting.Pending Echoing;
        internal MirroredBladesAction.Pending Mirrored;
        internal MiasmaBoltCasting.Pending Miasma;
        internal MiasmaChainCasting.Pending MiasmaChain;
        internal FlameWaveCasting.Pending FlameWave;
        internal AbyssCasting.Pending Abyss;
        internal ConsumeCasting.Pending Consume;
        internal DragonFlights.Flight Flight;
        internal DruidChargedAttacks.Pending DruidChargeAttack;
        internal PoisonDaggerCombat.Prepared PoisonDaggerAttack;
        internal DruidFireClaws.Pending FireClawAttack;
        internal DruidHunger.Pending HungerAttack;
        internal DruidRabies.Pending RabiesAttack;
        internal DruidShockWave.Pending ShockWaveAttack;
        internal DruidFury.Series Fury;
        internal string RabiesFault;
        internal AssassinClaws.Series ClawAttack;
        internal Serial FindItemTarget;
        internal Serial FindPotionTarget;
        internal Serial GrimWardTarget;
        internal BarbarianConcentrate.Mode Concentrate;
        internal BarbarianBerserk.Temporary BerserkMode;
        internal bool ZealPaid;
        internal int ZealHits;
        internal Point3D PendingPoint, ActionOrigin;
        internal Map ActionMap;
        internal bool PendingLeft;
        internal int TooltipSignature;
        internal bool TooltipKnown;
        internal long NextOverlapNotice = Core.TickCount;
        internal long NextDoorCross = Core.TickCount;
        public bool Running { get; internal set; } = true;
        internal bool RunningStep;
        internal long RunningUntil = Core.TickCount;
        internal Point3D StepPosition;
        internal Map StepMap;
        public CombatAbility HeldAbility { get; internal set; }
        public Serial CastTarget { get; internal set; }
        public bool HeldAttack { get; internal set; }
        internal Point3D CastPoint;
        internal long HoldUntil = Core.TickCount;
        internal long NextManaNotice = Core.TickCount;
        internal long LastState = Core.TickCount - CombatProtocol.StateIntervalMs;
        internal long Started = Core.TickCount;
        internal bool Handshake;
        internal Point3D LastPosition;
        internal long LastProgress = Core.TickCount;
    }
    private static readonly Dictionary<Serial, Session> _sessions = new();
    internal static Session Existing(PlayerMobile owner)=>owner!=null && _sessions.TryGetValue(owner.Serial,out var state)?state:null;
    private static readonly List<Serial> _expired = new();

    public static bool Enabled(PlayerMobile from) => ClassCreation.Profiles?.TryGet(from.Serial, out _) == true;
    public static Session For(PlayerMobile from)
    {
        if (!_sessions.TryGetValue(from.Serial, out var session))
        {
            _sessions[from.Serial] = session = new Session
            {
                LastPosition = from.Location,
                Left = SkillBindings.Instance.Get(from).Left,
                Right = SkillBindings.Instance.Get(from).Right
            };
        }
        return session;
    }
    public static void Configure()
    {
        ClassCombatHooks.Enabled = Enabled;
        ClassCombatHooks.Friendly = Friendly;
        ClassCombatHooks.AttackRequested = (from, target) => Begin(from, target);
        ClassCombatHooks.Moved = ClassMovement.Moved;
        ClassCombatHooks.BypassKey = (from, item) => AssassinLockpicking.CanPick(from, item) || DoorwayTraversal.HouseAccessOpens(from, item);
        ClassCombatHooks.CreatureMovementAllowed = creature => !NinjaHighCombat.Rooted(creature);
        ClassCombatHooks.MovementAllowed = from => !NinjaHighCombat.Rooted(from) && !ShameCombat.Rooted(from) && (ChargeMotion.Active(from)
            || !HitRecovery.Active(from,Core.TickCount) && !AmazonStrafe.Locked(from,Core.TickCount) && !AmazonFend.Locked(from,Core.TickCount) && !AmazonImpale.Locked(from,Core.TickCount) && !AmazonJab.Locked(from,Core.TickCount) && !PaladinZeal.Locked(from,Core.TickCount) && !PaladinCharge.Locked(from,Core.TickCount) && !BarbarianConcentrate.Locked(from,Core.TickCount) && !BarbarianLeap.Locked(from) && !BarbarianWhirlwind.Locked(from));
        ClassCombatHooks.RunningDelay = (from, delay) => ClassCombat.Enabled(from)
            ? EquipmentBalance.RunDelay(delay, EquipmentBalance.RunPenalty(from), CombatPotions.RunBonus(from) + FireGround.Speed(from) + PaladinVigor.VelocityPercent(from)+BarbarianCombat.Passive(from,CombatAbility.IncreasedSpeed)+AssassinBuffs.Velocity(from)+DruidAttackCharges.Velocity(from)+BarbarianFrenzyEffects.Velocity(from)+ConsumeEffects.Velocity(from)) : delay;
        ClassCombatHooks.WalkingDelay = (from, delay) => ClassCombat.Enabled(from) ? EquipmentBalance.RunDelay(delay, 0, FireGround.Speed(from) + PaladinVigor.VelocityPercent(from)+BarbarianCombat.Passive(from,CombatAbility.IncreasedSpeed)+AssassinBuffs.Velocity(from)+DruidAttackCharges.Velocity(from)+BarbarianFrenzyEffects.Velocity(from)+ConsumeEffects.Velocity(from)) : delay;
        ClassCombatHooks.EquipmentChanged = from =>
        {
            if (ClassCombat.Enabled(from))
            {
                if(DualEquip.Deferred(from)){return;}
                DualEquip.Changed(from);
                StatNetwork.Send(from);
                ClassGear.Changed(from);
                AmazonBow.EquipmentChanged(from);
                AmazonJavelins.EquipmentChanged(from);
                BladeFuryModes.EquipmentChanged(from);PlayerInfernoModes.EquipmentChanged(from);BindDemonChannel.EquipmentChanged(from);
                TigerStrikes.EquipmentChanged(from);DragonTails.EquipmentChanged(from);DragonTalons.EquipmentChanged(from);DragonFlights.EquipmentChanged(from);CleaveActionProposal.EquipmentChanged(from);
                DruidChargedAttacks.EquipmentChanged(from);
                PoisonDaggerCombat.EquipmentChanged(from);
                PaladinSacrifice.EquipmentChanged(from);
                PaladinVengeance.EquipmentChanged(from);
                PaladinConversion.EquipmentChanged(from);
                HolyShields.EquipmentChanged(from);
                DruidFireClaws.EquipmentChanged(from);DruidHunger.EquipmentChanged(from);DruidRabies.EquipmentChanged(from);DruidShockWave.EquipmentChanged(from);DruidFury.EquipmentChanged(from);
                AssassinClaws.EquipmentChanged(from);
            }
        };
        ClassCombatHooks.DefenseSuppressed = from => ClassMovement.IsRunning(from, Core.TickCount);
        EventSink.Disconnected += Remove;
        EventSink.Logout += Remove;
    }
    public static unsafe void Initialize()
    {
        var stockManaRegen = Mobile.ManaRegenRateHandler;
        Mobile.ManaRegenRateHandler = mobile => mobile is PlayerMobile player && Enabled(player)
            ? TimeSpan.FromSeconds(2) : stockManaRegen?.Invoke(mobile) ?? Mobile.DefaultManaRate;
        var stockStamRegen = Mobile.StamRegenRateHandler;
        Mobile.StamRegenRateHandler = mobile => mobile is PlayerMobile player && Enabled(player)
            ? TimeSpan.FromMilliseconds(ActionTiming.FrameMs) : stockStamRegen?.Invoke(mobile) ?? Mobile.DefaultStamRate;
        Mobile.StaminaRegenOverride = PlayerStamina.Regenerate;
        IncomingExtendedCommandPackets.RegisterExtended(CombatProtocol.SubCommand, true, &Receive);
        Timer.StartTimer(TimeSpan.FromMilliseconds(CombatProtocol.CombatTickMs),
            TimeSpan.FromMilliseconds(CombatProtocol.CombatTickMs), Tick);
    }
    private static void Remove(Mobile from) => _sessions.Remove(from.Serial);

    public static bool Friendly(Mobile source, Mobile target)
    {
        if(SkillHealth.IsSelfCost(source,target)){return false;}
        if(PaladinConversion.Friendly(source,target)){return true;}
        static bool Allied(Mobile mobile) => mobile is PlayerMobile player ? Enabled(player)
            : mobile is SkeletonGuardian || mobile is BaseCreature pet && pet.GetMaster() is PlayerMobile owner && Enabled(owner);
        return source != null && target != null && Allied(source) && Allied(target);
    }
    // Returning creatures still count as targets while their own AI stands down.
    internal static bool IsEnemyTarget(BaseCreature creature, Mobile from) =>
        creature is GraveyardUndead undead ? undead.IsEnemyIgnoringLeash(from) : creature.IsEnemy(from);

    public static bool IsHostile(PlayerMobile from, Mobile target) =>
        HostileMonster(from,target) && RainbowFacetProcs.CanHarm(from,target)
        || target != null && Existing(from) is { } session
            && (session.Target == target.Serial || session.CastTarget == target.Serial
                || session.WildTarget == target.Serial && Core.TickCount < session.WildUntil)
            && WildTargetAllowed(from, target);

    private static bool WildTargetAllowed(PlayerMobile from, Mobile target) =>
        target is BaseCreature && MobileNameColours.Classify(from, target) == MobileNameStyle.Neutral
        && CanTargetHostileOrWild(from, target);

    private static bool DirectTarget(PlayerMobile from, Mobile target) =>
        IsHostile(from, target) || WildTargetAllowed(from, target);

    internal static bool HostileMonster(PlayerMobile from, Mobile target) =>
        target is BaseCreature creature && target != from && target.Alive && !target.Deleted
        && target.Map == from.Map && !target.Blessed && !target.IsDeadBondedPet && !PaladinConversion.Active(target)
        && creature is not BaseVendor
        && !creature.Controlled && !creature.Summoned && creature.GetMaster() == null
        && (!creature.InitialInnocent || WildCurseCombat.TurnedHostile(creature))
        && (creature.FightMode is not (FightMode.None or FightMode.Aggressor or FightMode.Evil) && IsEnemyTarget(creature, from)
            || creature is YomotsuEncounter { IsBeetle: true } && from.CanBeHarmful(creature, false))
        && from.CanSee(target);

    internal static bool CanTargetHostileOrWild(PlayerMobile owner, Mobile target) =>
        target is BaseCreature { Alive: true, Deleted: false, Controlled: false, Summoned: false } creature
        && creature.Map == owner.Map && creature.GetMaster() == null && !PaladinConversion.Active(creature)
        && creature.CanBeDamaged() && owner.CanSee(creature) && owner.CanBeHarmful(creature, false)
        && MobileNameColours.Classify(owner, creature) is MobileNameStyle.Hostile or MobileNameStyle.Neutral;

    public static int TeethRank(PlayerMobile from) => TeethRank(from, ClassCreation.Profiles.GetRank(from.Serial, "necromancer.teeth"));

    internal static int TeethRank(PlayerMobile from, int learned)
    {
        if (!ClassCreation.Profiles.TryGet(from.Serial, out var profile) || profile.Class != DiabloClass.Necromancer)
        {
            return 0;
        }
        return NamedSkills.Rank(from, "necromancer.teeth", learned);
    }
    public static bool Available(PlayerMobile from, CombatAbility ability) => ShapeRestrictions.Allowed(from,ability)&&(ability switch
    {
        CombatAbility.BasicAttack => Enabled(from) && (!DruidFormAttacks.Active(from) || DruidFormAttacks.Supported(from)),
        CombatAbility.Teeth => TeethRank(from) > 0,
        CombatAbility.RaiseSkeleton => SkeletonPets.Rank(from) > 0,
        CombatAbility.Teleport => Teleportation.Rank(from) > 0,
        _ => NecromancerCombat.Available(from, ability) || SorceressCombat.Available(from, ability) || PaladinCombat.Available(from, ability) || BarbarianCombat.Available(from,ability) || AmazonCombat.Available(from,ability) || AssassinCombat.Available(from,ability) || DruidCombat.Available(from,ability)||WarlockCombat.Available(from,ability)
    });
    public static bool CastSummon(PlayerMobile from, long now)
    {
        if (MountTravel.RefuseCombat(from))
            return false;

        if(!NecromancerCastRegions.Allowed(from,CombatAbility.RaiseSkeleton)){return false;}
        if (!Enabled(from) || !from.Alive || !AlliedOverlap.Allowed(from) || from.Frozen || from.Paralyzed || from.Spell != null
            || HitRecovery.Active(from, now))
        {
            return false;
        }
        var session = For(from);
        session.Target = Serial.Zero;
        ReleaseCast(from);
        if (now - session.NextAction < 0 || session.PendingAbility != CombatAbility.None)
        {
            return false;
        }
        if (SkeletonPets.Rank(from) <= 0 || !NecromancerEffects.CheckMana(from, SkeletonPets.Mana(from) * 256)
            || !SkeletonPets.TrySummonPosition(from, CombatAbility.RaiseSkeleton, out _))
        {
            return false;
        }
        session.Timing = CombatTiming.For(from, CombatAbility.RaiseSkeleton);
        session.NextAction = now + session.Timing.DurationMs;
        session.EffectAt = now + session.Timing.EffectMs;
        session.PendingAbility = CombatAbility.RaiseSkeleton;
        session.PendingTarget = Serial.Zero;
        session.PendingWeapon = CombatTiming.Equipped(from)?.Serial ?? Serial.Zero;
        session.ActionOrigin = from.Location;
        session.ActionMap = from.Map;
        session.Animation = 16;
        from.RevealingAction();
        SendState(from, session);
        SendAnimation(from, session);
        from.Animate(16, 5, 1, true, false, 0);
        return true;
    }
    public static bool Begin(PlayerMobile from, Mobile target)
    {
        if (MountTravel.RefuseCombat(from))
            return false;

        var session = For(from);
        Stop(from);
        if (!Enabled(from) || !from.Alive || !AlliedOverlap.Allowed(from) || !Available(from, session.Left) || !DirectTarget(from, target)
            || !from.InRange(target, CombatProtocol.SightRange))
        {
            return false;
        }
        session.RangedEngaged = false;
        session.Target = target.Serial;
        session.Started = session.LastProgress = Core.TickCount;
        session.LastPosition = from.Location;
        return true;
    }
    public static void ReleaseCast(PlayerMobile from)
    {
        var session = For(from);
        session.HeldAbility = CombatAbility.None;
        session.HeldAttack = false;
        session.CastTarget = Serial.Zero;
    }
    public static void Stop(PlayerMobile from)
    {
        if(AmazonStrafe.Locked(from,Core.TickCount) || AmazonFend.Locked(from,Core.TickCount) || AmazonImpale.Locked(from,Core.TickCount) || AmazonJab.Locked(from,Core.TickCount) || PaladinZeal.Locked(from,Core.TickCount) || PaladinCharge.Locked(from,Core.TickCount) || BarbarianConcentrate.Locked(from,Core.TickCount) || BarbarianLeap.Locked(from) || BarbarianWhirlwind.Locked(from)){For(from).Target=Serial.Zero;ReleaseCast(from);return;}
        BarbarianConcentrate.Cancel(from);
        BarbarianDoubleThrow.Cancel(from);
        BarbarianPairedMelee.Cancel(from);
        CleaveActionProposal.Cancel(from);
        AmazonJab.Cancel(from);
        AmazonImpale.Cancel(from);
        AmazonStrafe.Cancel(from);
        AmazonFend.Cancel(from);
        AmazonMelee.Cancel(from);
        TigerStrikes.Cancel(from);DragonTails.Cancel(from);DragonTalons.Cancel(from);DragonFlights.Cancel(from);
        DruidChargedAttacks.Cancel(from);
        PoisonDaggerCombat.Cancel(from);
        PaladinSacrifice.Cancel(from);
        PaladinVengeance.Cancel(from);
        DruidFireClaws.Cancel(from);DruidHunger.Cancel(from);DruidRabies.Cancel(from);DruidShockWave.Cancel(from);DruidFury.Cancel(from);
        AssassinClaws.Cancel(from);
        BarbarianBerserk.CancelMode(from);
        BladeShields.Cancel(from);
        BladeFuryModes.Interrupt(from);PlayerInfernoModes.Interrupt(from);BindDemonChannel.Cancel(from);
        DruidVineCasting.Cancel(from);
        AmazonSlowMissilesCasting.Cancel(from);
        DeathMarkCasting.Cancel(from);
        EngorgeCasting.Cancel(from);
        BloodBoilCasting.Cancel(from);
        EchoingStrikeCasting.Cancel(from);
        MirroredBladesAction.Cancel(from);
        MiasmaBoltCasting.Cancel(from);
        MiasmaChainCasting.Cancel(from);
        FlameWaveCasting.Cancel(from);
        AbyssCasting.Cancel(from);
        ConsumeCasting.Cancel(from);
        PaladinCharge.Cancel(from);
        For(from).Target = Serial.Zero;
        For(from).PendingAbility = CombatAbility.None;
        For(from).AttackForm = null;
        For(from).Transform = null;
        For(from).FormAction = null;
        For(from).Conversion = null;
        For(from).HolyShieldStart = null;
        For(from).BarbarianAttack = null;
        For(from).FindItemTarget = Serial.Zero;
        For(from).FindPotionTarget = Serial.Zero;
        For(from).GrimWardTarget = Serial.Zero;
        For(from).PendingTeleport = null;
        For(from).PendingNamedCharge = null;
        For(from).Zeal = null;
        For(from).ZealPaid = false;
        For(from).ZealHits = 0;
        ReleaseCast(from);
    }
    public static int ActionInterval(PlayerMobile from, CombatAbility ability) => PaladinCombat.IsAura(ability)||ability==CombatAbility.DragonClaw&&!DragonClawPreparation.WeaponAllowed(from) ? 0 : CombatTiming.For(from, ability).DurationMs;
    public static bool ContinueCast(PlayerMobile from, CombatAbility ability, Mobile target, Point3D point, long now)
        => ContinueHold(from, ability, target, point, now, false);

    public static bool ContinueAttack(PlayerMobile from, CombatAbility ability, Mobile target, Point3D point, long now)
        => ContinueHold(from, ability, target, point, now, true);

    private static bool CastTargetAllowed(PlayerMobile from, CombatAbility ability, Mobile target) =>
        ClassAbilities.NecromancerCurse(ability) ? CanTargetHostileOrWild(from, target)
        : DirectTarget(from, target)
        || BoneBarrierCasts.Handles(ability)&&BoneBarrierCasts.MobileTarget(from,target)
        || ability is (CombatAbility.Valkyrie or CombatAbility.Raven or CombatAbility.SummonSpiritWolf or CombatAbility.SummonDireWolf or CombatAbility.SummonGrizzly or CombatAbility.OakSage or CombatAbility.HeartOfWolverine or CombatAbility.SpiritOfBarbs or CombatAbility.PoisonCreeper or CombatAbility.CarrionVine or CombatAbility.SolarCreeper) && target is { Deleted: false } && target.Map==from.Map
        || ClassAbilities.AllyTarget(ability) && target is { Alive: true, Deleted: false } && target.Map == from.Map
            && (target == from || Friendly(from, target));

    private static bool ContinueHold(PlayerMobile from, CombatAbility ability, Mobile target, Point3D point, long now, bool attack)
    {
        if(ability is CombatAbility.Inferno or CombatAbility.ArcticBlast or CombatAbility.BladeFury or CombatAbility.BindDemon){return false;} // Requires explicit channel press/aim/release.
        if(ability==CombatAbility.CloakOfShadows){CloakShadows.Face(from,point);target=null;point=from.Location;}
        if(ClassAbilities.SelfTarget(ability)){target=null;point=from.Location;}
        if (!attack && PaladinCombat.IsAura(ability)) { return ability==For(from).Right && PaladinCombat.Begin(from,ability); }
        var session = For(from);
        session.Target = Serial.Zero;
        if (!Enabled(from) || !from.Alive || ability != (attack ? session.Left : session.Right) || !Available(from, ability)
            || target != null && !CastTargetAllowed(from, ability, target))
        {
            ReleaseCast(from);
            return false;
        }
        session.HeldAbility = ability;
        session.HeldAttack = attack;
        session.CastTarget = target?.Serial ?? Serial.Zero;
        session.CastPoint = point;
        session.HoldUntil = now + CombatProtocol.HoldLeaseMs;
        if (ability != CombatAbility.Teleport && session.PendingAbility == ability && session.PendingLeft == attack)
        {
            // Ground FoH/Psychic Hammer/Bone Prison already acquired a primary. Held empty-ground input
            // must not erase that identity before the cast event.
            if(ability!=CombatAbility.DragonFlight && ability!=CombatAbility.Conversion && ability!=CombatAbility.Zeal && ability!=CombatAbility.Vengeance && ability!=CombatAbility.Sacrifice && ability!=CombatAbility.Strafe && ability!=CombatAbility.Fend && ability!=CombatAbility.Impale && !AssassinClaws.Handles(ability) && !AmazonMelee.Handles(ability) && !BarbarianMelee.Handles(ability) && (ability is not (CombatAbility.FistOfTheHeavens or CombatAbility.PsychicHammer or CombatAbility.BonePrison) || session.CastTarget!=Serial.Zero)){session.PendingTarget = session.CastTarget;}
            session.PendingPoint = point;
        }
        UpdateHeldCast(from, now);
        return true;
    }
    private static void UpdateHeldCast(PlayerMobile from, long now)
    {
        var session = For(from);
        if (now - session.HoldUntil >= 0 || !from.Alive || !Available(from, session.HeldAbility)
            || session.HeldAbility != (session.HeldAttack ? session.Left : session.Right))
        {
            ReleaseCast(from);
            return;
        }
        var target = World.FindMobile(session.CastTarget);
        if (session.CastTarget != Serial.Zero && (target == null || !CastTargetAllowed(from, session.HeldAbility, target)))
        {
            ReleaseCast(from);
            return;
        }
        Perform(from, session.HeldAbility, target, session.CastPoint, now, session.HeldAttack);
        if (target != null && (target.Deleted || !target.Alive))
        {
            ReleaseCast(from);
        }
    }
    public static void UpdateCombat(PlayerMobile from, long now)
    {
        if(BarbarianLeap.Locked(from) || BarbarianWhirlwind.Locked(from)){return;}
        var session = For(from);
        if (AlliedOverlap.Blocked(from, selectedAttack: session.Target != Serial.Zero))
        {
            if(session.Charge!=null){ResolveAction(from,now);return;}
            if (session.Target != Serial.Zero || session.PendingAbility != CombatAbility.None || session.HeldAbility != CombatAbility.None)
                WarnOverlap(from, session, now);
            // Cancel an interrupted windup, but keep pursuit and the attack cooldown.
            var selected = session.Target;
            bool resume = selected != Serial.Zero && from.Alive && World.FindMobile(selected) is { } enemy
                && IsHostile(from, enemy) && from.InRange(enemy, session.RangedEngaged
                    ? CombatTiming.Range(from, session.Left) : CombatProtocol.SightRange);
            Stop(from);
            if (resume)
            {
                session.Target = selected;
                session.Started = session.LastProgress = now;
            }
            return;
        }
        ResolveAction(from, now);
        // Resolve a due weapon event before expiring its animation state, including
        // a delayed server tick that crosses both the impact and recovery deadline.
        BarbarianConcentrate.Tick(from,now);
        BarbarianBerserk.Tick(from,now);
        if(session.Flight!=null || session.Talon!=null || session.ClawAttack!=null || session.PairedMelee!=null || session.DoubleThrow!=null || session.Jab!=null || session.Fend!=null || session.Strafe!=null || session.Fury!=null){return;}
        if (session.HeldAbility != CombatAbility.None)
        {
            UpdateHeldCast(from, now);
            return;
        }
        if (session.Target == Serial.Zero)
        {
            return;
        }
        var target = World.FindMobile(session.Target);
        if (!from.Alive || !IsHostile(from, target) || !from.InRange(target, CombatProtocol.SightRange)
            || !Available(from, session.Left))
        {
            Stop(from);
            return;
        }
        if (from.Location != session.LastPosition)
        {
            session.LastPosition = from.Location;
            session.LastProgress = now;
        }
        var range = CombatTiming.Range(from, session.Left);
        if (range > 2)
        {
            if (from.InRange(target, range))
                session.RangedEngaged = true;
            else if (session.RangedEngaged)
            {
                Stop(from);
                return;
            }
            if (ClassMovement.IsMoving(from, now))
                return;
        }
        if (!from.InRange(target, range) || !from.InLOS(target))
        {
            if (now - session.LastProgress >= 8000 || now - session.Started >= 30000)
            {
                Stop(from);
            }
            return;
        }
        Perform(from, session.Left, target, target.Location, now);
        if (!target.Alive || target.Deleted)
        {
            Stop(from);
        }
    }
    internal static bool CorpseCast(CombatAbility ability)=>ClassAbilities.CorpseTarget(ability);
    internal static bool BeginCorpse(PlayerMobile owner,CombatAbility ability,Serial selected,Point3D point,long now)=>ability==CombatAbility.Engorge?WarlockCombat.Begin(owner,ability,selected,point,now):ability==CombatAbility.GrimWard?BarbarianGrimWard.Begin(owner,selected,point,now):ability==CombatAbility.FindPotion?BarbarianFindPotion.Begin(owner,selected,point,now):ability==CombatAbility.FindItem
        ?BarbarianFindItem.Begin(owner,selected,point,now):NecromancerCombat.CorpseTarget(ability) && NecromancerCombat.Begin(owner,ability,selected,point,now);
    public static bool Perform(PlayerMobile from, CombatAbility ability, Mobile target, Point3D point, long now)
        => Perform(from, ability, target, point, now, false);

    private static bool Perform(PlayerMobile from, CombatAbility ability, Mobile target, Point3D point, long now, bool attackInPlace)
    {
        // Keep only the chosen animal eligible through windup and missile flight.
        if (!WildTargetAllowed(from, target) || !from.InRange(target, CombatProtocol.SightRange))
            return StartAction(from, ability, target, point, now, attackInPlace);

        var session = For(from);
        var previous = (session.WildTarget, session.WildUntil);
        session.WildTarget = target.Serial;
        session.WildUntil = Core.TickCount + 5000;
        if (StartAction(from, ability, target, point, now, attackInPlace))
            return true;

        (session.WildTarget, session.WildUntil) = previous;
        return false;
    }

    private static bool StartAction(PlayerMobile from, CombatAbility ability, Mobile target, Point3D point, long now, bool attackInPlace)
    {
        if (MountTravel.RefuseCombat(from))
            return false;
        if(ability==CombatAbility.BindDemon){return false;} // Requires explicit channel press/aim/release.
        if(!ShapeRestrictions.Allowed(from,ability)){return false;}
        var previous=For(from);
        if(previous.Zeal is{Remaining:<=0} && now-previous.NextAction>=0){previous.Zeal=null;}
        if (AmazonCombat.Handles(ability)) { return AmazonCombat.Begin(from,ability,target?.Serial ?? Serial.Zero,point,now); }
        if (BarbarianCombat.Handles(ability)) { return BarbarianCombat.Begin(from,ability,target?.Serial ?? Serial.Zero,point,now); }
        if (PaladinCombat.Handles(ability)) { return PaladinCombat.Begin(from,ability,target?.Serial ?? Serial.Zero,point,now); }
        if (SorceressCombat.Handles(ability)) { return SorceressCombat.Begin(from, ability, target?.Serial ?? Serial.Zero, point, now); }
        if (AssassinCombat.Handles(ability)) { return AssassinCombat.Begin(from,ability,target?.Serial ?? Serial.Zero,point,now); }
        if (DruidCombat.Handles(ability)) { return DruidCombat.Begin(from,ability,target?.Serial ?? Serial.Zero,point,now); }
        if (WarlockCombat.Handles(ability)) { return WarlockCombat.Begin(from,ability,target?.Serial ?? Serial.Zero,point,now); }
        if (NecromancerCombat.Handles(ability))
        {
            return NecromancerCombat.Begin(from, ability, target?.Serial ?? Serial.Zero, point, now);
        }
        if (ability == CombatAbility.Teleport)
        {
            return Teleportation.Begin(from, point, now);
        }
        if (ability == CombatAbility.RaiseSkeleton)
        {
            return CastSummon(from, now);
        }
        var session = For(from);
        if (!Enabled(from) || !from.Alive || !AlliedOverlap.Allowed(from) || from.Frozen || from.Paralyzed || from.Spell != null
            || HitRecovery.Active(from, now) || !Available(from, ability) || now - session.NextAction < 0 || session.PendingAbility != CombatAbility.None)
        {
            return false;
        }
        if (target != null)
        {
            if (!IsHostile(from, target))
            {
                return false;
            }
            point = target.Location;
        }
        if (ability != CombatAbility.BasicAttack && (point.X < 0 || point.Y < 0 || point.X >= from.Map.Width || point.Y >= from.Map.Height
            || target == null && point.X == from.X && point.Y == from.Y || !NecromancerEffects.CheckMana(from, 256)))
        {
            return false;
        }
        var weapon = CombatTiming.Equipped(from);
        session.Timing = CombatTiming.For(from, ability, weapon);
        session.NextAction = now + session.Timing.DurationMs;
        session.EffectAt = now + session.Timing.EffectMs;
        session.PendingAbility = ability;
        session.AttackForm = ability==CombatAbility.BasicAttack?DruidPlayerForms.State(from):null;
        session.PendingTarget = target?.Serial ?? Serial.Zero;
        session.PendingPoint = point;
        session.PendingWeapon = weapon?.Serial ?? Serial.Zero;
        session.PendingLeft = attackInPlace;
        session.ActionOrigin = from.Location;
        session.ActionMap = from.Map;
        session.Animation = AnimationFor(from, ability, weapon);
        DruidFormInterruption.Capture(from,now);
        if (point.X != from.X || point.Y != from.Y)
        {
            from.Direction = from.GetDirectionTo(point);
        }
        from.RevealingAction();
        SendState(from, session);
        SendAnimation(from, session);
        from.Animate(session.Animation, ability == CombatAbility.Teeth ? 5 : 7, 1, true, false, 0);
        return true;
    }
    private static void SendAnimation(PlayerMobile from, Session session)
        => SendAnimation(from, session.Animation, session.Timing.DurationMs);
    internal static void SendAnimation(Mobile from, byte animation, int durationMs)
    {
        Span<byte> data = stackalloc byte[13];
        var writer = new SpanWriter(data);
        writer.Write((byte)0xBF);
        writer.Write((ushort)data.Length);
        writer.Write(CombatProtocol.AnimationSubCommand);
        writer.Write(CombatProtocol.Version);
        writer.Write(from.Serial.Value);
        writer.Write(animation);
        writer.Write((ushort)durationMs);
        foreach (var state in from.Map.GetClientsInRange(from.Location))
        {
            state.Send(data);
        }
    }
    internal static byte AnimationFor(PlayerMobile from, CombatAbility ability, BaseWeapon weapon)
    {
        if(ability is CombatAbility.DragonFlight or CombatAbility.DragonTail or CombatAbility.DragonTalon){return (byte)WeaponAnimation.Wrestle;} // Identified unarmed pose until final kick art.
        if((DruidFormAttacks.SingleA1(ability)||ability is (CombatAbility.Hunger or CombatAbility.Rabies or CombatAbility.Fury))&&DruidFormAttacks.Active(from)){return (byte)WeaponAnimation.Wrestle;} // Identified human melee pose until final form bodies.
        if (ability is CombatAbility.WakeOfFire or CombatAbility.DeathSentry or CombatAbility.WakeOfInferno or CombatAbility.LightningSentry or CombatAbility.ChargedBoltSentry or CombatAbility.BladeSentinel or CombatAbility.FireBlast or CombatAbility.ShockWeb){return from.Mounted?(byte)26:(byte)9;} // Identified throw animation placeholder.
        if (ability == CombatAbility.Teeth)
        {
            return 16;
        }
        var animation = CombatTiming.Animation(weapon);
        if (!from.Mounted)
        {
            return (byte)animation;
        }
        return animation switch
        {
            WeaponAnimation.ShootBow => 27,
            WeaponAnimation.ShootXBow => 28,
            WeaponAnimation.Slash2H or WeaponAnimation.Bash2H or WeaponAnimation.Pierce2H => 29,
            _ => 26
        };
    }
    private static bool MeleeReach(PlayerMobile from, Mobile target) => target is BaseCreature creature&&PlayerMeleeGeometry.WarlockMelee(from)
        ?PlayerMeleeGeometry.Within(from,creature,1)
        :target != null&&from.InRange(target,PlayerMeleeGeometry.WarlockMelee(from)?CombatTiming.WeaponRange(CombatTiming.Equipped(from)):CombatTiming.Range(from,CombatAbility.BasicAttack))&&from.InLOS(target)&&Math.Abs(from.Z-target.Z)<16;

    // Input release ends repetition; an already-started action can still finish.
    // Stop/movement/incapacitation can cancel its effect without refunding its cycle.
    public static bool ResolveAction(PlayerMobile from, long now)
    {
        var session = For(from);
        var ability = session.Zeal != null ? CombatAbility.Zeal : session.PendingAbility;
        bool released = ResolveActionCore(from, now);
        if (released && ability is not (CombatAbility.None or CombatAbility.BasicAttack))
            WrongBossSite.ObserveAction(from, ability);
        return released;
    }

    private static bool ResolveActionCore(PlayerMobile from, long now)
    {
        if(BarbarianLeap.State(from)!=null || BarbarianWhirlwind.State(from)!=null){return false;}
        if(For(from).Flight!=null){return DragonFlights.Resolve(from,now);}
        if(For(from).Talon!=null){return DragonTalons.Resolve(from,now);}
        if(For(from).ClawAttack!=null){return AssassinClaws.Resolve(from,now);}
        if(For(from).Jab!=null){return AmazonJab.Resolve(from,now);}
        if(For(from).Impale!=null){return AmazonImpale.Resolve(from,now);}
        if(For(from).Strafe!=null){return AmazonStrafe.Resolve(from,now);}
        if(For(from).Fend!=null){return AmazonFend.Resolve(from,now);}
        if(For(from).Fury!=null){return DruidFury.Resolve(from,now);}
        if(For(from).PairedMelee!=null){return BarbarianPairedMelee.Resolve(from,now);}
        if(For(from).DoubleThrow!=null){return BarbarianDoubleThrow.Resolve(from,now);}
        var session = For(from);
        if(session.VineCast!=null){return DruidVineCasting.ResolvePrepared(from,now);}
        if(session.Cleave!=null){return CleaveActionProposal.Advance(session.Cleave,now);}
        if(session.SlowMissilesCast!=null){return AmazonSlowMissilesCasting.ResolvePrepared(from,now);}
        if(session.DeathMark!=null){return DeathMarkCasting.ResolvePrepared(from,now);}
        if(session.Engorge!=null){return EngorgeCasting.ResolvePrepared(from,now);}
        if(session.BloodBoil!=null){return BloodBoilCasting.ResolvePrepared(from,now);}
        if(session.MiasmaChain!=null){return MiasmaChainCasting.ResolvePrepared(from,now);}
        if(session.FlameWave!=null){return FlameWaveCasting.ResolvePrepared(from,now);}
        if(session.Abyss!=null){return AbyssCasting.ResolvePrepared(from,now);}
        if(session.Miasma!=null){return MiasmaBoltCasting.ResolvePrepared(from,now);}
        if(session.Mirrored!=null){return MirroredBladesAction.Resolve(from,now);}
        if(session.Echoing!=null){return EchoingStrikeCasting.ResolvePrepared(from,now);}
        if(session.Consume!=null){return ConsumeCasting.ResolvePrepared(from,now);}
        if(session.Charge!=null){return PaladinCharge.Resolve(from,now);}
        if(session.Zeal!=null){return PaladinZeal.Resolve(from,now);}
        if (session.PendingNamedCharge != null) { return NamedChargeSpells.Resolve(from, now); }
        var ability = session.PendingAbility;
        if (ability == CombatAbility.None)
        {
            return false;
        }
        if(!ShapeRestrictions.Allowed(from,ability)||ability==CombatAbility.BasicAttack&&!ReferenceEquals(session.AttackForm,DruidPlayerForms.State(from)))
        {session.PendingAbility=CombatAbility.None;session.AttackForm=null;session.HolyShieldStart=null;return false;}
        if (ability == CombatAbility.Teleport) { return Teleportation.Resolve(from, now); }
        if (!Enabled(from) || !from.Alive || !AlliedOverlap.Allowed(from) || from.Frozen || from.Paralyzed || from.Spell != null
            || (!(ability == CombatAbility.PoisonDagger && session.PoisonDaggerAttack is { ItemCast:true }) && !Available(from, ability))
            || from.Location != session.ActionOrigin || from.Map != session.ActionMap
            || (CombatTiming.Equipped(from)?.Serial ?? Serial.Zero) != session.PendingWeapon)
        {
            session.PendingAbility = CombatAbility.None;
            if(DruidFormCasting.Handles(ability)){session.Transform=null;}
            if(ability==CombatAbility.BladeShield){BladeShields.Cancel(from);}
            if(ability==CombatAbility.FindItem){session.FindItemTarget=Serial.Zero;}
            if(ability==CombatAbility.FindPotion){session.FindPotionTarget=Serial.Zero;}
            if(ability==CombatAbility.GrimWard){session.GrimWardTarget=Serial.Zero;}
            if(ability==CombatAbility.Conversion){session.Conversion=null;}
            if(ability==CombatAbility.HolyShield){session.HolyShieldStart=null;}
            if(ability==CombatAbility.Sacrifice){session.SacrificeAttack=null;}
            if(ability==CombatAbility.Vengeance){session.VengeanceAttack=null;}
            if(BarbarianMelee.Handles(ability)){session.BarbarianAttack=null;}
            if(AmazonMelee.Handles(ability)){session.AmazonAttack=null;}
            if(TigerStrikes.Handles(ability)){session.TigerAttack=null;}
            if(ability==CombatAbility.DragonTail){session.TailAttack=null;}
            if(DruidChargedAttacks.Handles(ability)){session.DruidChargeAttack=null;}
            if(ability==CombatAbility.PoisonDagger){session.PoisonDaggerAttack=null;}
            if(ability==CombatAbility.FireClaws){session.FireClawAttack=null;}
            if(ability==CombatAbility.Hunger){session.HungerAttack=null;}
            if(ability==CombatAbility.Rabies){session.RabiesAttack=null;}
            if(ability==CombatAbility.ShockWave){session.ShockWaveAttack=null;}
            if(ability==CombatAbility.Concentrate){BarbarianConcentrate.Cancel(from);}
            if(ability==CombatAbility.Berserk){BarbarianBerserk.CancelMode(from);}
            if(ability==CombatAbility.Zeal){session.ZealPaid=false;session.ZealHits=0;}
            return false;
        }
        if (now - session.EffectAt < 0)
        {
            return false;
        }
        session.PendingAbility = CombatAbility.None;
        if (ability == CombatAbility.RaiseSkeleton)
        {
            return SkeletonPets.Raise(from);
        }
        if (AmazonCombat.Handles(ability)) { return AmazonCombat.Release(from,ability,now); }
        if (BarbarianCombat.Handles(ability)) { return BarbarianCombat.Release(from,ability,session.PendingTarget,now); }
        if (AssassinCombat.Handles(ability)) { return AssassinCombat.Release(from,ability,session.PendingTarget,now); }
        if (DruidCombat.Handles(ability)) { return DruidCombat.Release(from,ability,now); }
        if (WarlockCombat.Handles(ability)) { return WarlockCombat.Release(from,ability,session.PendingTarget); }
        if (SorceressCombat.Handles(ability))
        {
            var aimed = World.FindEntity(session.PendingTarget);
            return SorceressCombat.Release(from, ability, session.PendingTarget, aimed?.Location ?? session.PendingPoint);
        }
        if (PaladinCombat.Handles(ability))
        {
            var aimed=World.FindEntity(session.PendingTarget);
            return PaladinCombat.Release(from,ability,session.PendingTarget,aimed?.Location ?? session.PendingPoint,now);
        }
        if (NecromancerCombat.Handles(ability))
        {
            if(ability==CombatAbility.PoisonDagger){return PoisonDaggerCombat.Release(from,session.PendingTarget,now);}
            var aimed = World.FindEntity(session.PendingTarget);
            return NecromancerCombat.Release(from, ability, session.PendingTarget, aimed?.Location ?? session.PendingPoint);
        }
        bool formMelee=ability==CombatAbility.BasicAttack&&DruidFormAttacks.Active(from);
        using var formWeapon=formMelee&&CombatTiming.Equipped(from) is{} formItem?WeaponHands.UseMelee(from,formItem):null;
        var target = World.FindMobile(session.PendingTarget);
        if (session.PendingTarget != Serial.Zero && (!IsHostile(from, target) || !from.InRange(target, CombatProtocol.SightRange)))
        {
            Stop(from);
            return false;
        }
        var point = target?.Location ?? session.PendingPoint;
        if (ability == CombatAbility.BasicAttack && !formMelee && AmazonBow.IntrinsicArrow(from, out var arrow, out int rank))
            return AmazonBow.ReleaseIntrinsic(from, target, point, arrow, rank);
        ThrowRelease? throwing=null;
        if (ability == CombatAbility.Teeth)
        {
            if (!NecromancerEffects.CheckMana(from, 256))
            {
                return false;
            }
            from.Mana--;
            var endpoint = TeethEndpoint(from, point);
            target = FindRayTarget(from, endpoint);
            IEntity destination = target ?? (IEntity)new Entity(Serial.Zero, endpoint, from.Map);
            from.MovingEffect(destination, 0x36E4, 5, 0, false, false);
            from.PlaySound(0x1E5);
        }
        else
        {
            from.PlaySound(0x238);
            bool emptyThrow=target==null && ability==CombatAbility.BasicAttack && BarbarianThrowing.Supported(from)
                && point.X>=0 && point.Y>=0 && point.X<from.Map.Width && point.Y<from.Map.Height
                && from.InRange(point,CombatTiming.Range(from,ability)) && from.InLOS(new Point3D(point.X,point.Y,point.Z+14)) && Math.Abs(from.Z-point.Z)<16;
            if (!MeleeReach(from, target) && !emptyThrow)
            {
                return true;
            }
            if(ability==CombatAbility.BasicAttack && BarbarianThrowing.Supported(from))
            {throwing=BarbarianThrowing.Release(from);if(throwing==null){return false;}}
            var shotWeapon = CombatTiming.Equipped(from);
            if (CombatTiming.Weapon(shotWeapon).Family is AttackFamily.Bow or AttackFamily.Crossbow or AttackFamily.Throw)
            {
                bool gargoyleThrow = GargoyleBows.Matches(shotWeapon);
                from.MovingEffect(target ?? (IEntity)new Entity(Serial.Zero,point,from.Map), gargoyleThrow ? shotWeapon.ItemID : 0xF42,
                    5, 0, false, false, gargoyleThrow ? shotWeapon.Hue : 0, 0);
            }
        }
        int pierces = throwing?.Pierces ?? (ability == CombatAbility.BasicAttack ? NamedProjectiles.Budget(from) : 0);
        bool weaponHit = false;
        if (target != null)
        {
            using var attemptedMelee=ability==CombatAbility.BasicAttack?PaladinThorns.Attempt(from,target,
                CombatTiming.Weapon(CombatTiming.Equipped(from)).Family is AttackFamily.Bow or AttackFamily.Crossbow or AttackFamily.Throw):null;
            from.DoHarmful(target, true);
            if (ability == CombatAbility.Teeth)
            {
                int before = target.Hits;
                int resistance = target is BaseCreature creature && CreatureProfiles.For(creature) is { ApplyStats: true } creatureProfile
                    ? creatureProfile.Resistances.Magic ?? 0 : 0;
                target.Damage((int)CombatPotions.TeethDamage(from, target, 4 + TeethRank(from) * 2, resistance), from);
                if (target is BaseCreature victim)
                {
                    CreatureHitRecovery.Apply(victim, from, Math.Max(0, before - target.Hits));
                }
            }
            else if (ability==CombatAbility.BasicAttack && AssassinCharges.Any(from) && PaladinVengeance.WeaponAllowed(from))
            {
                weaponHit=TigerStrikes.BasicStrike(from,target);
            }
            else if(ability==CombatAbility.BasicAttack&&PlayerBasicContact.Handles(from,target))
            {
                weaponHit=PlayerBasicContact.Release(from,(BaseCreature)target,()=>MeleeReach(from,target),TimedEffects.Now);
            }
            else if ((formMelee?ClassStats.CheckHit(from,target,0,DruidFormAttacks.HitRoll,projectile:false):ClassStats.CheckHit(from,target)) == true)
            {
                bool blocked=formMelee&&target is BaseCreature defender&&SourceBlocking.TryBlock(defender,true,out bool shielded)&&shielded;
                if(!blocked){GearEffects.Strike(from, target, Utility.RandomDouble(), wearWeapon: pierces == 0,projectileCritical:throwing?.Critical); weaponHit = true;}
            }
            else
            {
                from.PlaySound(0x238);
            }
            CombatDamage.Finish(target, from);
            if (pierces > 0)
            {
                var releasedWeapon = CombatTiming.Equipped(from);
                NamedProjectiles.Continue(from, target, point, pierces,projectileCritical:throwing?.Critical);
                if (weaponHit && releasedWeapon != null)
                { releasedWeapon.WearOnHit(from, target); }
            }
            if (session.PendingTarget == target.Serial && (!target.Alive || target.Deleted))
            {
                Stop(from);
            }
        }
        return true;
    }
    public static Point3D TeethEndpoint(PlayerMobile from, Point3D aim)
    {
        var dx = aim.X - from.X;
        var dy = aim.Y - from.Y;
        var distance = Math.Max(Math.Abs(dx), Math.Abs(dy));
        if (distance == 0)
        {
            return from.Location;
        }
        var result = from.Location;
        for (var step = 1; step <= CombatProtocol.TeethRange; step++)
        {
            var next = new Point3D(from.X + (int)Math.Round((double)dx * step / distance),
                from.Y + (int)Math.Round((double)dy * step / distance), from.Z);
            if (next.X < 0 || next.Y < 0 || next.X >= from.Map.Width || next.Y >= from.Map.Height || !from.InLOS(new Point3D(next.X, next.Y, next.Z + 14)))
            {
                break;
            }
            result = next;
        }
        return result;
    }
    internal static Mobile FindRayTarget(PlayerMobile from, Point3D point,int range=CombatProtocol.TeethRange)
    {
        Mobile result = null;
        var best = double.MaxValue;
        foreach (var candidate in from.Map.GetMobilesInRange<Mobile>(from.Location, range))
        {
            if (!IsHostile(from, candidate) || !from.InLOS(candidate)
                || !CombatHitboxes.Intersect(from.Location, point, candidate.Location, out var entry))
            {
                continue;
            }
            if (entry < best || entry == best && (result == null || candidate.Serial.Value < result.Serial.Value))
            {
                best = entry;
                result = candidate;
            }
        }
        return result;
    }
    private static void Receive(NetState state, SpanReader reader)
    {
        if (state.Mobile is not PlayerMobile from || !Enabled(from) || reader.Remaining < 6)
        {
            return;
        }
        var version = reader.ReadByte();
        var action = (CombatRequest)reader.ReadByte();
        var sequence = reader.ReadUInt32();
        var session = For(from);
        if (version != CombatProtocol.Version || unchecked((int)(sequence - session.Sequence)) <= 0
            || reader.Remaining != CombatProtocol.PayloadLength(action))
        {
            return;
        }
        session.Sequence = sequence;
        if (action is CombatRequest.Attack or CombatRequest.Cast or CombatRequest.HoldCast or CombatRequest.HoldAttack or CombatRequest.ChannelStart
            && MountTravel.RefuseCombat(from))
            return;
        if (action is CombatRequest.Attack or CombatRequest.Cast or CombatRequest.HoldCast or CombatRequest.HoldAttack or CombatRequest.ChannelStart
            && !AlliedOverlap.Allowed(from))
        {
            WarnOverlap(from, session, Core.TickCount);
        }
        switch (action)
        {
            case CombatRequest.CrossDoor:
                var door = (Serial)reader.ReadUInt32();
                var crossing = reader.ReadByte();
                if (session.Handshake && Core.TickCount - session.NextDoorCross >= 0)
                {
                    session.NextDoorCross = Core.TickCount + 400;
                    if (World.FindItem(door) is BaseDoor targetDoor)
                    {
                        if (crossing == CombatProtocol.DoorDoubleClick)
                            DoorwayTraversal.TryDoubleClick(from, targetDoor);
                        else
                            DoorwayTraversal.TryCross(from, targetDoor, (Direction)crossing);
                    }
                }
                break;
            case CombatRequest.ChannelStart:
            case CombatRequest.ChannelAim:
                int channelSource=reader.ReadByte();
                var channelAbility=(CombatAbility)reader.ReadByte();
                var channelTarget=(Serial)reader.ReadUInt32();
                var channelPoint=new Point3D(reader.ReadUInt16(),reader.ReadUInt16(),reader.ReadSByte());
                PlayerInfernoInput.Apply(from,action,channelSource,channelAbility,channelTarget,channelPoint,TimedEffects.Now);
                break;
            case CombatRequest.ChannelEnd:
                PlayerInfernoInput.EndHeld(from,reader.ReadByte());
                break;
            case CombatRequest.MovementMode:
                var mode = reader.ReadByte();
                if (mode > 1)
                {
                    return;
                }
                session.Running = mode != 0;
                break;
            case CombatRequest.Hello:
                session.Handshake = true;
                Stop(from);
                ClassEquipment.Prepare(from);
                from.Warmode = false;
                from.Combatant = null;
                LunaDarkness.Refresh(from, resend: true);
                break;
            case CombatRequest.Attack:
                Begin(from, World.FindMobile((Serial)reader.ReadUInt32()));
                break;
            case CombatRequest.Stop:
                Stop(from);
                break;
            case CombatRequest.ReleaseCast:
            case CombatRequest.ReleaseAttack:
                if (session.HeldAttack == (action == CombatRequest.ReleaseAttack))
                {
                    ReleaseCast(from);
                }
                break;
            case CombatRequest.Cast:
            case CombatRequest.HoldCast:
            case CombatRequest.HoldAttack:
                var ability = (CombatAbility)reader.ReadByte();
                var target = (Serial)reader.ReadUInt32();
                var point = new Point3D(reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadSByte());
                if(ability==CombatAbility.Telekinesis)
                {
                    if(action==CombatRequest.Cast||ability==(action==CombatRequest.HoldAttack?session.Left:session.Right))
                    {
                        if(action==CombatRequest.Cast){Stop(from);}
                        SorceressCombat.Begin(from,ability,target,World.FindEntity(target)?.Location??point,Core.TickCount);
                    }
                    break;
                }
                if(ClassAbilities.ItemTarget(ability))
                {
                    if(action==CombatRequest.Cast||ability==(action==CombatRequest.HoldAttack?session.Left:session.Right))
                    {NecromancerCombat.Begin(from,ability,target,point,Core.TickCount);}
                    break;
                }
                if (CorpseCast(ability))
                {
                    if (action == CombatRequest.Cast || ability == (action == CombatRequest.HoldAttack ? session.Left : session.Right))
                    { BeginCorpse(from, ability, target, point, Core.TickCount); }
                    break;
                }
                if (ability == CombatAbility.Teleport)
                {
                    if (action == CombatRequest.Cast) { Teleportation.Begin(from, point, Core.TickCount); }
                    else if (ability == (action == CombatRequest.HoldAttack ? session.Left : session.Right))
                    { ContinueHold(from, ability, null, point, Core.TickCount, action == CombatRequest.HoldAttack); }
                    break;
                }
                if (ClassAbilities.SkeletonSummon(ability)
                    && (action == CombatRequest.Cast || ability == (action == CombatRequest.HoldAttack ? session.Left : session.Right)))
                {
                    if (ability == CombatAbility.RaiseSkeleton)
                        CastSummon(from, Core.TickCount);
                    else
                        NecromancerCombat.Begin(from, ability, Serial.Zero, from.Location, Core.TickCount);
                    break;
                }
                if ((action == CombatRequest.Cast || ability == (action == CombatRequest.HoldAttack ? session.Left : session.Right))
                    && (target == Serial.Zero || World.FindMobile(target) != null))
                {
                    if (action == CombatRequest.HoldAttack)
                    {
                        ContinueAttack(from, ability, World.FindMobile(target), point, Core.TickCount);
                    }
                    else if (action == CombatRequest.HoldCast)
                    {
                        ContinueCast(from, ability, World.FindMobile(target), point, Core.TickCount);
                    }
                    else
                    {
                        Stop(from);
                        Perform(from, ability, World.FindMobile(target), point, Core.TickCount);
                    }
                }
                break;
        }
        if (action is CombatRequest.Hello or CombatRequest.MovementMode || Core.TickCount - session.LastState >= CombatProtocol.StateIntervalMs)
        {
            session.LastState = Core.TickCount;
            SendState(from, session);
        }
    }

    internal static void WarnOverlap(PlayerMobile player, Session session, long now)
    {
        if (now < session.NextOverlapNotice)
            return;

        session.NextOverlapNotice = now + 5000;
        player.SendMessage("You are sharing a tile with an ally. Walk clear before taking another action.");
    }
    private static void Tick()
    {
        BindDemonChannel.Tick(TimedEffects.Now);
        _expired.Clear();
        foreach (var (serial, session) in _sessions)
        {
            if (World.FindMobile(serial) is not PlayerMobile { Deleted: false, NetState: { } } from)
            {
                _expired.Add(serial);
                continue;
            }
            UpdateCombat(from, Core.TickCount);
            if (session.Handshake && Core.TickCount - session.LastState >= CombatProtocol.StateIntervalMs)
            {
                session.LastState = Core.TickCount;
                SendState(from, session);
            }
        }
        foreach (var serial in _expired)
        {
            _sessions.Remove(serial);
        }
    }
    internal static void SendState(PlayerMobile from, Session session)
    {
        if (!session.Handshake || from.NetState?.Running != true)
        {
            return;
        }
        Span<uint> hostiles = stackalloc uint[CombatProtocol.MaxHostiles];
        var count = 0;
        Span<uint> allies = stackalloc uint[CombatProtocol.MaxAllies]; int allyCount = 0;
        foreach (var candidate in from.Map.GetMobilesInRange<Mobile>(from.Location, CombatProtocol.SightRange))
        {
            if (allyCount < allies.Length && AlliedOverlap.PassThrough(from, candidate)) { allies[allyCount++] = candidate.Serial.Value; }
            if (count < hostiles.Length && DirectTarget(from, candidate))
            {
                hostiles[count++] = candidate.Serial.Value;
            }
        }
        var weapon = CombatTiming.Equipped(from);
        var signature = HashCode.Combine(weapon?.Serial, CombatTiming.Ias(from), CombatTiming.Fcr(from),PaladinOffense.AttackRate(from),DruidPlayerForms.State(from)?.Form,DruidAttackCharges.State(from,CombatAbility.Maul));
        if (!session.TooltipKnown || signature != session.TooltipSignature)
        {
            session.TooltipKnown = true;
            session.TooltipSignature = signature;
            weapon?.InvalidateProperties();
        }
        var length = 33 + (count + allyCount) * 4;
        Span<byte> data = stackalloc byte[length];
        var writer = new SpanWriter(data);
        writer.Write((byte)0xBF);
        writer.Write((ushort)length);
        writer.Write(CombatProtocol.SubCommand);
        writer.Write(CombatProtocol.Version);
        writer.Write(session.Sequence);
        writer.Write((byte)session.Left);
        writer.Write((byte)session.Right);
        writer.Write((byte)Math.Min(255, TeethRank(from)));
        writer.Write(session.Target.Value);
        writer.Write((byte)count);
        writer.Write((byte)(session.Running ? 1 : 0));
        writer.Write((byte)CombatTiming.Range(from, session.Left));
        writer.Write((ushort)ActionInterval(from, session.Left));
        writer.Write((ushort)ActionInterval(from, session.Right));
        writer.Write(session.Animation);
        writer.Write((ushort)session.Timing.DurationMs);
        writer.Write((ushort)Math.Clamp(session.NextAction - Core.TickCount, 0, session.Timing.DurationMs));
        writer.Write((ushort)Math.Clamp(session.RecoveryUntil - Core.TickCount, 0, 2000));
        writer.Write((byte)(AlliedOverlap.Blocked(from) ? 1 : 0));
        for (var i = 0; i < count; i++)
        {
            writer.Write(hostiles[i]);
        }
        writer.Write((byte)allyCount);
        for (int i = 0; i < allyCount; i++) { writer.Write(allies[i]); }
        from.NetState.Send(data);
    }
}
