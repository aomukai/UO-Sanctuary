// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using ModernUO.Serialization;
using Server;
using Server.Engines.Spawners;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

[SerializationGenerator(0)]
public sealed partial class NinjaHigh : Spawner
{
    [Constructible]
    public NinjaHigh() : base(1, TimeSpan.FromSeconds(75), TimeSpan.FromMinutes(2))
    {
        Name = nameof(NinjaHigh);
        HomeRange = 0;
        WalkingRange = 4;
        SpawnLocationIsHome = true;
        foreach (var profile in NinjaHighEncounter.Species)
            AddEntry(nameof(NinjaHighEncounter), probability: 20, dotimer: false, parameters: profile.Id);
    }
}

[SerializationGenerator(0)]
public sealed partial class NinjaHighEncounter : EncounterCreature
{
    internal const string Machibuse = "ninja-high-machibuse", Kagaisha = "ninja-high-kagaisha", Kanshisha = "ninja-high-kanshisha",
        Aniki = "ninja-high-aniki", Oyakata = "ninja-high-oyakata";
    private const int SmokeCharges = 3;
    private const int SneakSteps = 8;

    internal static DungeonProfile[] Species { get; } =
    [
        Role(Machibuse, "a shinobi machibuse", 76, MonsterArchetype.Ranged,
            new("Armor Pierce", StrikeRange: NinjaLowEncounter.ShotRange), new("Double Shot")),
        Role(Kagaisha, "a shinobi kagaisha", 78, MonsterArchetype.Melee,
            new("Confidence"), new("Evasion"), new("Double Strike")),
        Role(Kanshisha, "a shinobi kanshisha", 80, MonsterArchetype.Melee,
            new("Momentum Strike"), new("Focus Attack"), new("Mirror Image"), new("Paralyzing Blow")),
        Role(Aniki, "a shinobi aniki", 82, MonsterArchetype.Melee,
            new("Evasion"), new("Lightning Strike"), new("Ki Attack")),
        Role(Oyakata, "a shinobi oyakata", 84, MonsterArchetype.Melee,
            new("Evasion"), new("Momentum Strike"), new("Death Strike"), new("Mirror Image"), new("Block")),
    ];
    internal static DungeonProfile[] DojoSpecies { get; } = Array.ConvertAll(Species, DojoNinja.Profile);

    [SerializableField(0)] private int _smokeBombsUsed;
    private TimerExecutionToken _smokeTimer;
    private EncounterCreature _smokeAlly;
    private long _nextSmoke;
    private int _stepsLeft;
    internal bool SmokeActive { get; private set; }
    internal bool UsesShuriken => RoleId == Machibuse;
    private bool IsDojo => DojoNinja.Includes(Dungeon.Id);
    private string RoleId => DojoNinja.OriginalRole(Dungeon.Id);

    internal static DungeonProfile FindSpecies(string id) =>
        Array.Find(Species, row => row.Id == id) ?? Array.Find(DojoSpecies, row => row.Id == id);
    private static DungeonProfile Role(string id, string name, int level, MonsterArchetype archetype, params NpcUoAbilityUse[] abilities) =>
        new(id, "EliteNinja", name, archetype, RoninLowEncounter.Counterpart, level, level + 2,
            0x190, -1, new(20, 0, 0, 0, 0, 0)) { UoAbilities = abilities };

    [Constructible]
    public NinjaHighEncounter(string id) : this(id, Random.Shared) { }

    internal NinjaHighEncounter(string id, Random random)
    {
        var profile = FindSpecies(id) ?? throw new ArgumentException("Unknown NinjaHigh role.", nameof(id));
        NpcUoAbilityBank.ValidateLoadout(profile.UoAbilities, profile.Id);
        int level = random.Next(profile.MinimumLevel, profile.MaximumLevel + 1);
        var difficulty = DojoNinja.Includes(id) ? MonsterDifficulty.Hell : MonsterDifficulty.Nightmare;
        Assign(profile, level, difficulty, EncounterGrade.Ordinary, ChampionKind.SameLevel,
            [], EliteAura.None, null, random);

        string role = RoleId;
        NinjaHighCombat.EquipOutfit(this, role == Oyakata ? 0x497 : 0x455);
        BaseWeapon weapon = role switch
        {
            Machibuse => null,
            Kanshisha => new Wakizashi(),
            Aniki => new Nunchaku(),
            _ => new Tekagi(),
        };
        if (weapon != null)
        {
            weapon.Movable = false;
            AddItem(weapon);
        }
    }

    public override MonsterLevel Basis => FindSpecies(Dungeon.Id) is { } profile
        ? IsDojo ? CitadelRonin.Basis(base.Basis, profile) : RoninHighEncounter.NightmareBasis(base.Basis, profile)
        : base.Basis;
    protected override bool BasisIncludesDifficulty => FindSpecies(Dungeon.Id) != null;
    internal override int EncounterPlayers => IsDojo ? 5 : 3;
    protected override int[] AdjustResistances(int[] resistances) => TokunoSpawnLightning.AdjustOutdoor(resistances, Basis.Level, IsDojo);
    public override OppositionGroup OppositionGroup => null;
    public override bool AlwaysMurderer => true;
    public override string CorpseName => "a ninja corpse";
    protected override BaseAI ForcedAI => new NinjaHighAI(this);
    protected override bool BusyWithSpecial => SmokeActive || NinjaEmergencyEscape.Active(this);
    protected override bool UsesBuiltInRangedAttack => UsesShuriken;
    protected override bool CanCastEncounterBolt => UsesShuriken && !BusyWithSpecial;
    protected override int EncounterBoltRange => NinjaLowEncounter.ShotRange;
    protected override int EncounterCastAnimation => 9;
    protected override byte MeleeAnimation => Weapon is BaseWeapon weapon ? (byte)weapon.DefAnimation : base.MeleeAnimation;
    protected override CreatureTraits EncounterTraits(DungeonProfile profile) => new(profile.Family,
        Undead: false, Demon: false, LeavesCorpse: true, Size: 2, DrainEffectiveness: 100,
        ChillEffectiveness: IsDojo ? -33 : -40, BlockChance: 24);

    public override void OnThink()
    {
        if (NinjaEmergencyEscape.Advance(this))
            return;
        if (SmokeActive)
        {
            AdvanceSmoke();
            return;
        }
        if (!Controlled && !Summoned && Alive && !ReturningHome)
        {
            if (RoleId == Kanshisha)
                NinjaHighCombat.RefreshLink(this);
            if (UsesShuriken && SmokeBombsUsed < SmokeCharges && Core.TickCount >= _nextSmoke && !Hidden && ActionReady
                && !NpcUoCombat.OwnsAction(this) && MayMoveInSmoke && EliteCombat.Enemy(this, Combatant, 1))
            {
                BeginSmoke();
                return;
            }
        }
        base.OnThink();
    }

    private bool MayMoveInSmoke => EliteCombat.CanAct(this) && !BardPacified
        && NamedControl.SpecialAllowed(this) && CreatureHitRecovery.Remaining(this) == 0;

    private void BeginSmoke()
    {
        SmokeBombsUsed++;
        _smokeAlly = NinjaHighCombat.NearestNinja(this, RangePerception, CanSee);
        _stepsLeft = SneakSteps;
        SmokeActive = true;
        AIObject?.ResetApproachState();
        NinjaHighCombat.ThrowSmoke(this);
        AllowedStealthSteps = SneakSteps;
        Timer.StartTimer(TimeSpan.FromSeconds(_smokeAlly == null || InRange(_smokeAlly, 1) ? 2 : 6), RevealingAction, out _smokeTimer);
        AdvanceSmoke();
    }

    private void AdvanceSmoke()
    {
        if (!Hidden)
        {
            RevealingAction();
            return;
        }
        if (!MayMoveInSmoke || _smokeAlly is not { Alive: true, Deleted: false } ally || ally.Map != Map || InRange(ally, 1))
        {
            AIObject?.ClearMoveIntent();
            return;
        }
        AIObject?.MoveToPoint(ally.Location, 1);
    }

    public override bool Move(Direction direction) => base.Move(BusyWithSpecial ? direction & Direction.Mask : direction);

    public override void OnAfterMove(Point3D oldLocation)
    {
        base.OnAfterMove(oldLocation);
        NinjaEmergencyEscape.OnMove(this);
        if (SmokeActive && (oldLocation.X != X || oldLocation.Y != Y)
            && (--_stepsLeft <= 0 || _smokeAlly != null && InRange(_smokeAlly, 1)))
            RevealingAction();
    }

    public override void RevealingAction()
    {
        NinjaEmergencyEscape.End(this);
        if (SmokeActive)
        {
            SmokeActive = false;
            _smokeAlly = null;
            _nextSmoke = Core.TickCount + 2000;
            _smokeTimer.Cancel();
            NpcUoTransientEffects.Reveal(this);
            AIObject?.ResetApproachState();
        }
        base.RevealingAction();
    }

    protected override void ReleaseEncounterBolt(Mobile target)
    {
        PlaySound(0x23A);
        base.ReleaseEncounterBolt(target);
    }

    internal void OnLandedAttack(Mobile target, bool ranged, int damage256, Func<int, int> roll = null)
    {
        if (ranged && UsesShuriken && target is { Alive: true, Deleted: false })
            NinjaHighCombat.ShurikenRoot(target);
        else if (!ranged && RoleId == Aniki && target is { Alive: true, Deleted: false } && (roll ?? Utility.Random)(100) < 20)
            CombatStuns.ApplyEncounter(target, 50);
        else if (!ranged && RoleId == Oyakata)
            SkillHealth.Heal(this, damage256 / 5);
    }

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

    private sealed class NinjaHighAI(NinjaHighEncounter ninja) : LeashedMeleeAI(ninja)
    {
        public override bool Think() => ninja.BusyWithSpecial || base.Think();
    }
}
