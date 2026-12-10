// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using ModernUO.Serialization;
using Server;
using Server.Engines.Spawners;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

[SerializationGenerator(0)]
public sealed partial class RoninLow : Spawner
{
    [Constructible]
    public RoninLow() : base(1, TimeSpan.FromSeconds(75), TimeSpan.FromMinutes(2))
    {
        Name = nameof(RoninLow);
        HomeRange = 0;
        WalkingRange = 4;
        SpawnLocationIsHome = true;
        foreach (var species in RoninLowEncounter.Species)
            AddEntry(nameof(RoninLowEncounter), probability: 20, dotimer: false, parameters: species.Id);
    }
}

[SerializationGenerator(0)]
public sealed partial class RoninLowEncounter : EncounterCreature
{
    internal const string Counterpart = "cr_lancer5";
    private const string Kensai = "ronin-low-kensai", Ashigaru = "ronin-low-yari", Archer = "ronin-low-kyuudouka",
        Monk = "ronin-low-monk", Scout = "ronin-low-ninja";
    private const int ShotRange = 10;

    internal static DungeonProfile[] Species { get; } =
    [
        Role(Kensai, "a kensai", 64, MonsterArchetype.Melee, new("Confidence"), new("Evasion")),
        Role(Ashigaru, "a yari ashigaru", 65, MonsterArchetype.Melee, new NpcUoAbilityUse("Lightning Strike")),
        Role(Archer, "a kyuudouka", 65, MonsterArchetype.Ranged,
            new("Confidence"), new("Armor Pierce", StrikeRange: ShotRange), new("Double Shot")),
        Role(Monk, "a warrior monk", 65, MonsterArchetype.Melee, new("Lightning Strike"), new("Frenzied Whirlwind")),
        Role(Scout, "a ninja scout", 68, MonsterArchetype.Melee, new("Surprise Attack"), new("Block"), new("Double Strike")),
    ];
    internal static DungeonProfile[] CitadelSpecies { get; } = Array.ConvertAll(Species, CitadelRonin.Profile);

    // Single-player Nightmare cr_lancer5 values shared by RoninLow and NinjaLow.
    private static readonly (int Life, int Defense, int Rating, int Min, int Max, int Experience)[] _stats =
    [
        (1702, 820, 1738, 33, 67, 12838),
        (1742, 832, 1764, 34, 68, 13608),
        (1781, 843, 1789, 35, 71, 14378),
        (1820, 855, 1814, 35, 71, 15148),
        (1859, 866, 1839, 36, 72, 15918),
        (1898, 877, 1864, 37, 74, 16688),
        (1937, 889, 1890, 37, 74, 17459),
        (1978, 900, 1915, 38, 76, 18229),
        (2015, 912, 1940, 38, 76, 18999),
        (2056, 923, 1965, 39, 78, 19769),
    ];

    [SerializableField(0)] private DateTime _nextSmokeUtc;
    [SerializableField(1)] private bool _smokeActive;
    private TimerExecutionToken _smoke;

    internal static DungeonProfile FindSpecies(string id) => Array.Find(Species, row => row.Id == id)
        ?? Array.Find(CitadelSpecies, row => row.Id == id);
    private bool IsCitadel => CitadelRonin.Includes(Dungeon.Id);
    private string RoleId => CitadelRonin.OriginalRole(Dungeon.Id);
    internal bool IsRonin => RoleId != Scout;

    private static DungeonProfile Role(string id, string name, int level, MonsterArchetype archetype, params NpcUoAbilityUse[] skills) =>
        new(id, id == Scout ? "EliteNinja" : "Ronin", name, archetype, Counterpart, level, level + 2, 0x190, -1,
            new(20, 0, 0, 0, 0, 0)) { UoAbilities = skills };

    [Constructible]
    public RoninLowEncounter(string id) : this(id, Random.Shared) { }

    internal RoninLowEncounter(string id, Random random)
    {
        var role = FindSpecies(id) ?? throw new ArgumentException("Unknown RoninLow role.", nameof(id));
        NpcUoAbilityBank.ValidateLoadout(role.UoAbilities, role.Id);
        var level = random.Next(role.MinimumLevel, role.MaximumLevel + 1);
        Assign(role, level, CitadelRonin.Includes(id) ? MonsterDifficulty.Hell : MonsterDifficulty.Nightmare,
            EncounterGrade.Ordinary, ChampionKind.SameLevel,
            [], EliteAura.None, null, random);
        Female = Utility.RandomBool();
        Body = Female ? 0x191 : 0x190;
        Hue = Race.Human.RandomSkinHue();
        Utility.AssignRandomHair(this);

        var roleId = RoleId;
        BaseWeapon weapon = roleId switch
        {
            Ashigaru => new BladedStaff(),
            Archer => new Yumi(),
            Monk => new Lajatang(),
            Scout => new Nunchaku(),
            _ => new NoDachi()
        };
        EquipCostume(weapon);
        EquipCostume(new SamuraiTabi());
        if (roleId == Scout)
        {
            EquipCostume(0x2798, 0x497); // Kasa
            EquipCostume(new HakamaShita { Hue = 0x497 });
            EquipCostume(new Hakama { Hue = 0x497 });
        }
        else if (roleId == Monk)
        {
            EquipCostume(new HakamaShita { Hue = 0x6A1 });
            EquipCostume(new Hakama { Hue = 0x455 });
        }
        else
            EquipArmour(this);
    }

    private void EquipCostume(Item item)
    {
        item.Movable = false;
        AddItem(item);
    }

    // The outfit uses armour artwork. Combat resistance comes from the encounter profile.
    private void EquipCostume(int itemId, int hue = 0) =>
        AddItem(Costume(itemId, hue));

    internal static void EquipArmour(Mobile wearer, int hue = 0)
    {
        wearer.AddItem(Costume(0x27C6, hue)); // Leather Do
        wearer.AddItem(Costume(0x277E, hue)); // Leather Hiro Sode
        wearer.AddItem(Costume(0x2776, hue)); // Leather Jingasa
        wearer.AddItem(Costume(0x278B, hue)); // Studded Haidate
    }

    internal static Item Costume(int itemId, int hue) =>
        new(itemId) { Hue = hue, Layer = (Layer)TileData.ItemTable[itemId].Quality, Movable = false };

    public override MonsterLevel Basis
    {
        get
        {
            var basis = base.Basis;
            var profile = FindSpecies(Dungeon.Id);
            if (profile == null)
                return basis;
            if (IsCitadel)
                return CitadelRonin.Basis(basis, profile);
            return NightmareBasis(basis);
        }
    }

    internal static MonsterLevel NightmareBasis(MonsterLevel basis)
    {
        var (life, defense, rating, min, max, experience) = _stats[basis.Level - 64];
        return basis with
        {
            SourceBand = nameof(MonsterDifficulty.Nightmare), Reference = Counterpart,
            Life = new(life, life), Defense = new(defense, defense), AttackRating = new(rating, rating),
            MinDamage = min, MaxDamage = max, Experience = experience
        };
    }

    internal override int EncounterPlayers => IsCitadel ? 5 : 3;
    protected override int[] AdjustResistances(int[] resistances) => TokunoSpawnLightning.AdjustOutdoor(resistances, Basis.Level, IsCitadel);
    protected override bool BasisIncludesDifficulty => FindSpecies(Dungeon.Id) != null;
    public override OppositionGroup OppositionGroup => null;
    public override bool AlwaysMurderer => true;
    public override string CorpseName => IsRonin ? "a ronin corpse" : "a ninja corpse";
    protected override bool UsesBuiltInRangedAttack => RoleId == Archer;
    protected override int EncounterBoltRange => ShotRange;
    protected override int EncounterCastAnimation => 18; // Bow shot on a human body.
    protected override CreatureTraits EncounterTraits(DungeonProfile profile) => new(profile.Family,
        Undead: false, Demon: false, Boss: false, LeavesCorpse: true, Size: 2, DrainEffectiveness: 100,
        ChillEffectiveness: IsCitadel ? -33 : -40, BlockChance: 24);

    public override void OnThink()
    {
        if (SmokeActive)
            return;

        if (RoleId == Scout && Core.Now >= NextSmokeUtc && Hits * 2L <= HitsMax && !Hidden
            && !Controlled && !Summoned && !ReturningHome && ActionReady && !NpcUoCombat.OwnsAction(this)
            && EliteCombat.CanAct(this) && NamedControl.SpecialAllowed(this)
            && EliteCombat.Enemy(this, Combatant, 3))
        {
            BeginSmoke();
            return;
        }
        base.OnThink();
    }

    private void BeginSmoke()
    {
        NextSmokeUtc = Core.Now.AddSeconds(15);
        SmokeActive = true;
        AIObject?.ClearMoveIntent();
        NextCombatTime = Math.Max(NextCombatTime, Core.TickCount + 2000);
        FixedParticles(0x3709, 1, 30, 9904, 1108, 6, EffectLayer.RightFoot);
        PlaySound(0x22F);
        NpcUoTransientEffects.Hide(this);
        Hidden = true;
        Timer.StartTimer(TimeSpan.FromSeconds(2), EndSmoke, out _smoke);
    }

    private void EndSmoke()
    {
        if (!SmokeActive)
            return;
        _smoke.Cancel();
        SmokeActive = false;
        NpcUoTransientEffects.Reveal(this);
        RevealingAction();
    }

    [AfterDeserialization]
    private void ClearSavedSmoke()
    {
        if (SmokeActive)
            Timer.DelayCall(EndSmoke);
    }

    protected override void OnMapChange(Map oldMap)
    {
        base.OnMapChange(oldMap);
        EndSmoke();
    }

    public override bool OnBeforeDeath()
    {
        EndSmoke();
        return base.OnBeforeDeath();
    }

    public override void OnAfterDelete()
    {
        EndSmoke();
        base.OnAfterDelete();
    }
}
