// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using ModernUO.Serialization;
using Server;
using Server.Engines.Spawners;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

[SerializationGenerator(0)]
public sealed partial class NinjaLow : Spawner
{
    [Constructible]
    public NinjaLow() : base(1, TimeSpan.FromSeconds(75), TimeSpan.FromMinutes(2))
    {
        Name = nameof(NinjaLow);
        HomeRange = 0;
        WalkingRange = 4;
        SpawnLocationIsHome = true;
        foreach (var profile in NinjaLowEncounter.Species)
            AddEntry(nameof(NinjaLowEncounter), probability: 20, dotimer: false, parameters: profile.Id);
    }
}

[SerializationGenerator(0)]
public sealed partial class NinjaLowEncounter : EncounterCreature
{
    private const string Spy = "ninja-low-spy", Scout = "ninja-low-scout", Assaulter = "ninja-low-assaulter";
    internal const string Ambusher = "ninja-low-ambusher", Medic = "ninja-low-eiseihei";
    internal const int ShotRange = 10;
    internal const int ShurikenGraphic = 0x27AC;
    private const int HealRange = 8;
    private const int SmokeCharges = 3;
    private static readonly int[] _awayTurns = [0, -1, 1, -2, 2, -3, 3, 4];

    internal static DungeonProfile[] Species { get; } =
    [
        Role(Spy, "a ninja spy", 65, new("Mirror Image"), new("Concussion Blow")),
        Role(Scout, "a ninja scout", 67, new("Focus Attack"), new("Feint")),
        Role(Assaulter, "a ninja assaulter", 69, new("Lightning Strike"), new("Infectious Strike")),
        Role(Ambusher, "a ninja ambusher", 71, new("Death Strike"), new("Armor Pierce", StrikeRange: ShotRange)),
        Role(Medic, "a ninja eiseihei", 70, new("Evasion"), new("Mirror Image"), new("Defense Mastery")),
    ];
    internal static DungeonProfile[] DojoSpecies { get; } = Array.ConvertAll(Species, DojoNinja.Profile);

    [SerializableField(0)] private bool _usingShuriken;
    [SerializableField(1)] private int _smokeBombsUsed;
    [SerializableField(2)] private DateTime _nextHealUtc;
    private TimerExecutionToken _smokeTimer;
    private Point3D? _retreatGoal;
    internal bool SmokeActive { get; private set; }
    internal bool ShurikenMode => UsingShuriken && !SmokeActive;
    internal bool IsMedic => RoleId == Medic;
    private bool IsDojo => DojoNinja.Includes(Dungeon.Id);
    private string RoleId => DojoNinja.OriginalRole(Dungeon.Id);

    internal static DungeonProfile FindSpecies(string id) =>
        Array.Find(Species, row => row.Id == id) ?? Array.Find(DojoSpecies, row => row.Id == id);

    private static DungeonProfile Role(string id, string name, int level, params NpcUoAbilityUse[] abilities) =>
        new(id, "EliteNinja", name, MonsterArchetype.Melee, RoninLowEncounter.Counterpart, level, level + 2,
            0x190, -1, new(20, 0, 0, 0, 0, 0)) { UoAbilities = abilities };

    [Constructible]
    public NinjaLowEncounter(string id) : this(id, Random.Shared) { }

    internal NinjaLowEncounter(string id, Random random)
    {
        var profile = FindSpecies(id) ?? throw new ArgumentException("Unknown NinjaLow role.", nameof(id));
        NpcUoAbilityBank.ValidateLoadout(profile.UoAbilities, profile.Id);
        int level = random.Next(profile.MinimumLevel, profile.MaximumLevel + 1);
        var difficulty = DojoNinja.Includes(id) ? MonsterDifficulty.Hell : MonsterDifficulty.Nightmare;
        Assign(profile, level, difficulty, EncounterGrade.Ordinary, ChampionKind.SameLevel,
            [], EliteAura.None, null, random);

        NinjaHighCombat.EquipOutfit(this, 0x455);
        BaseWeapon weapon = RoleId switch
        {
            Spy => new Nunchaku(),
            Scout => new Sai(),
            Assaulter => new Kama { Poison = Poison.Greater, PoisonCharges = 30 },
            Ambusher => new Tekagi(),
            _ => new Dagger(),
        };
        weapon.Movable = false;
        AddItem(weapon);
    }

    public override MonsterLevel Basis => FindSpecies(Dungeon.Id) is { } profile
        ? IsDojo ? CitadelRonin.Basis(base.Basis, profile) : RoninLowEncounter.NightmareBasis(base.Basis)
        : base.Basis;
    protected override bool BasisIncludesDifficulty => FindSpecies(Dungeon.Id) != null;
    internal override int EncounterPlayers => IsDojo ? 5 : 3;
    protected override int[] AdjustResistances(int[] resistances) => TokunoSpawnLightning.AdjustOutdoor(resistances, Basis.Level, IsDojo);
    public override OppositionGroup OppositionGroup => null;
    public override bool AlwaysMurderer => true;
    public override string CorpseName => "a ninja corpse";
    protected override BaseAI ForcedAI => new NinjaLowAI(this);
    protected override bool BusyWithSpecial => SmokeActive || NinjaEmergencyEscape.Active(this);
    protected override bool UsesBuiltInRangedAttack => ShurikenMode;
    protected override bool CanCastEncounterBolt => ShurikenMode && !BusyWithSpecial;
    protected override int EncounterBoltRange => ShotRange;
    protected override int EncounterCastAnimation => IsMedic ? 16 : 9;
    protected override byte MeleeAnimation => Weapon is BaseWeapon weapon ? (byte)weapon.DefAnimation : base.MeleeAnimation;

    protected override CreatureTraits EncounterTraits(DungeonProfile profile) => new(profile.Family,
        Undead: false, Demon: false, LeavesCorpse: true, Size: 2, DrainEffectiveness: 100,
        ChillEffectiveness: IsDojo ? -33 : -40, BlockChance: 24);

    private bool CanUseSpecial => Map is { } map && map != Map.Internal && !Controlled && !Summoned
        && !BardPacified && !ReturningHome && ActionReady && !NpcUoCombat.OwnsAction(this)
        && EliteCombat.CanAct(this) && NamedControl.SpecialAllowed(this) && CreatureHitRecovery.Remaining(this) == 0;

    public override void OnThink()
    {
        if (NinjaEmergencyEscape.Advance(this))
            return;
        if (SmokeActive)
        {
            if (!Hidden)
                RevealingAction();
            else if (IsMedic)
                TryHealAlly(Core.Now);
            else
                FollowRetreat();
            return;
        }

        if (CanUseSpecial)
        {
            var foe = Combatant;
            if (IsMedic)
            {
                if (SmokeBombsUsed < SmokeCharges && EliteCombat.Enemy(this, foe, 3) && FindSmokeSpot() is { } spot)
                {
                    SmokeBombsUsed++;
                    StartSmoke(TimeSpan.FromSeconds(10));
                    MoveToWorld(spot, Map);
                    return;
                }

                if (TryHealAlly(Core.Now))
                    return;
            }
            else if (RoleId == Ambusher && !UsingShuriken && Hits * 2L <= HitsMax
                && EliteCombat.Enemy(this, foe, ShotRange))
            {
                UsingShuriken = true;
                _retreatGoal = NinjaHighCombat.FindRetreat(this, foe);
                StartSmoke(TimeSpan.FromSeconds(6));
                FollowRetreat();
                return;
            }
        }
        base.OnThink();
    }

    internal bool TryHealAlly(DateTime now)
    {
        if (!IsMedic || !CanUseSpecial || now < NextHealUtc
            || FindWoundedAlly<NinjaLowEncounter>(HealRange, ally => !NpcUoCombat.Mortal(ally) && CanBeBeneficial(ally, false)) is not { } target)
            return false;

        if (Hidden)
            RevealingAction();
        NextHealUtc = now.AddSeconds(10);
        StartAction(target, harmful: false);
        HealAlly(target, 100);
        return true;
    }

    protected override void ReleaseEncounterBolt(Mobile target)
    {
        PlaySound(0x23A);
        base.ReleaseEncounterBolt(target);
    }

    private void StartSmoke(TimeSpan duration)
    {
        SmokeActive = true;
        ClearMovement();
        NinjaHighCombat.ThrowSmoke(this);
        AllowedStealthSteps = 40;
        Timer.StartTimer(duration, RevealingAction, out _smokeTimer);
    }

    public override void RevealingAction()
    {
        NinjaEmergencyEscape.End(this);
        if (SmokeActive)
        {
            SmokeActive = false;
            _smokeTimer.Cancel();
            _retreatGoal = null;
            NpcUoTransientEffects.Reveal(this);
            RangeFight = UsingShuriken ? ShotRange : 1;
            ClearMovement();
        }
        base.RevealingAction();
    }

    private void ClearMovement() => AIObject?.ResetApproachState();

    private void FollowRetreat()
    {
        if (!Hidden || _retreatGoal is not { } goal)
        {
            RevealingAction();
            return;
        }
        if (!CanUseSpecial)
        {
            ClearMovement();
            return;
        }
        if (AIObject?.MoveToPoint(goal, 0) != true && SmokeActive)
            RevealingAction();
    }

    public override bool Move(Direction direction) =>
        base.Move(SmokeActive && !IsMedic || NinjaEmergencyEscape.Active(this) ? direction & Direction.Mask : direction);

    public override void OnAfterMove(Point3D oldLocation)
    {
        base.OnAfterMove(oldLocation);
        NinjaEmergencyEscape.OnMove(this);
        if (SmokeActive && _retreatGoal == Location)
            RevealingAction();
    }

    internal static Direction AwayFrom(Mobile self, Mobile foe, int turn) => (Direction)(((int)self.GetDirectionTo(foe) + 4 + turn) & 7);

    private Point3D? FindSmokeSpot()
    {
        const int diameter = 2 * HealRange + 1;
        Span<int> spots = stackalloc int[diameter * diameter];
        for (int i = 0; i < spots.Length; i++)
            spots[i] = i;
        Random.Shared.Shuffle(spots);

        foreach (int index in spots)
        {
            int x = X + index % diameter - HealRange;
            int y = Y + index / diameter - HealRange;
            if ((x != X || y != Y) && NinjaHighCombat.TryFit(this, x, y, out var spot))
                return spot;
        }
        return null;
    }

    [AfterDeserialization]
    private void RestoreWeaponMode() => RangeFight = UsingShuriken ? ShotRange : 1;

    protected override void OnMapChange(Map oldMap)
    {
        base.OnMapChange(oldMap);
        NinjaHighCombat.Unlink(this);
        if (BusyWithSpecial)
            RevealingAction();
    }

    public override bool OnBeforeDeath()
    {
        NinjaHighCombat.Unlink(this);
        if (BusyWithSpecial)
            RevealingAction();
        return base.OnBeforeDeath();
    }

    public override void OnDelete()
    {
        NinjaHighCombat.Unlink(this);
        if (BusyWithSpecial)
            RevealingAction();
        base.OnDelete();
    }

    private sealed class NinjaLowAI(NinjaLowEncounter ninja) : LeashedMeleeAI(ninja)
    {
        public override bool Think() => ninja.BusyWithSpecial || base.Think();

        public override bool DoActionCombat()
        {
            var foe = ninja.Combatant;
            if ((!ninja.IsMedic && !ninja.ShurikenMode) || !EliteCombat.Enemy(ninja, foe, ninja.RangePerception))
                return base.DoActionCombat();

            int keepAway = ninja.IsMedic ? 4 : 2;
            if (!ninja.InRange(foe, keepAway))
                return ninja.IsMedic || base.DoActionCombat();

            ClearMoveIntent();
            if (!CanMoveNow(out _))
                return true;

            var origin = ninja.Location;
            foreach (int turn in _awayTurns.AsSpan(0, 3))
            {
                var direction = AwayFrom(ninja, foe, turn);
                var next = origin;
                Server.Movement.Movement.Offset(direction, ref next);
                if ((ninja.Home == Point3D.Zero || Utility.InRange(ninja.Home, next, ninja.HomeLeashRadius))
                    && DoMoveDirect(direction) is MoveResult.Success or MoveResult.SuccessAutoTurn
                    && ninja.Location != origin)
                    return true;
            }

            return !ninja.IsMedic || !ninja.InRange(foe, 1) || base.DoActionCombat();
        }
    }
}
