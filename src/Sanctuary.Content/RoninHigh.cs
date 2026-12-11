// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using ModernUO.Serialization;
using Server;
using Server.Engines.Spawners;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

[SerializationGenerator(0)]
public sealed partial class RoninHigh : Spawner
{
    [Constructible]
    public RoninHigh() : base(1, TimeSpan.FromSeconds(75), TimeSpan.FromMinutes(2))
    {
        Name = nameof(RoninHigh);
        HomeRange = 0;
        WalkingRange = 4;
        SpawnLocationIsHome = true;
        foreach (var (profile, weight) in RoninHighEncounter.Species)
            AddEntry(nameof(RoninHighEncounter), probability: weight, dotimer: false, parameters: profile.Id);
    }
}

[SerializationGenerator(0)]
public sealed partial class RoninHighEncounter : EncounterCreature
{
    private const string Kenshi = "ronin-high-kenshi", Naginata = "ronin-high-naginata", Dokyuu = "ronin-high-dokyuu",
        Kogashira = "ronin-high-kogashira", Kumigashira = "ronin-high-kumigashira", Oni = "ronin-high-oni";
    private const int ShotRange = 10;
    private const int OniSound = 0x4E0;

    internal static (DungeonProfile Profile, int Weight)[] Species { get; } =
    [
        (RoninRole(Kenshi, "a nodachi kenshi", 76, 78, MonsterArchetype.Melee,
            new("Evasion"), new("Momentum Strike"), new("Nerve Strike")), 20),
        (RoninRole(Naginata, "a naginata ashigaru", 78, 80, MonsterArchetype.Melee,
            new("Confidence"), new("Honorable Execution"), new("Block"), new("Mortal Strike")), 20),
        (RoninRole(Dokyuu, "a dokyuu ashigaru", 80, 82, MonsterArchetype.Ranged,
            new("Evasion"), new("Armor Pierce", StrikeRange: ShotRange), new("Dismount", StrikeRange: ShotRange)), 20),
        (RoninRole(Kogashira, "a kogashira", 82, 84, MonsterArchetype.Melee,
            new("Confidence"), new("Honorable Execution"), new("Block"), new("Double Strike")), 5),
        (RoninRole(Kumigashira, "a kumigashira", 83, 85, MonsterArchetype.Melee,
            new("Confidence"), new("Lightning Strike"), new("Bleed Attack"), new("Block")), 5),
        (new DungeonProfile(Oni, "Oni", "an oni", MonsterArchetype.Melee, "blunderbore3", 80, 82,
            TokunoAppearance.TetsuboOni, OniSound, new(0, 0, 0, 0, 0, 0))
        {
            UoAbilities = [new("Curse"), new("Pain Spike"), new("Concussion Blow"), new("Crushing Blow")]
        }, 30),
    ];
    internal static (DungeonProfile Profile, int Weight)[] CitadelSpecies { get; } =
        Array.ConvertAll(Species, row => (CitadelRonin.Profile(row.Profile), row.Weight));

    // Single-player Nightmare values baked from RoninHigh.md.
    private static readonly (int Life, int Defense, int Rating, int Min, int Max, int Experience)[] _roninStats =
    [
        (2174, 957, 2041, 40, 81, 22079),
        (2212, 969, 2066, 40, 81, 22849),
        (2252, 980, 2091, 41, 83, 23619),
        (2290, 991, 2116, 42, 84, 24389),
        (2331, 1003, 2142, 42, 84, 25160),
        (2370, 1014, 2167, 43, 87, 25930),
        (2409, 1026, 2192, 43, 87, 26700),
        (2448, 1037, 2217, 44, 88, 27470),
        (2487, 1048, 2242, 44, 88, 28240),
        (2526, 1060, 2268, 44, 89, 29010),
        (2566, 1071, 2293, 45, 91, 29780),
    ];
    private static readonly (int Life, int Defense, int Rating, int Min, int Max, int Experience)[] _oniStats =
    [
        (4459, 844, 1683, 58, 91, 38480),
        (4534, 854, 1702, 60, 93, 39657),
        (4609, 864, 1722, 60, 93, 40835),
    ];
    private static readonly (int Min, int Max, int Rating)[] _oniSecondAttack =
    [
        (78, 100, 1530), (80, 103, 1548), (80, 103, 1566),
    ];

    internal static DungeonProfile FindSpecies(string id) => Array.Find(Species, row => row.Profile.Id == id).Profile
        ?? Array.Find(CitadelSpecies, row => row.Profile.Id == id).Profile;
    private bool IsCitadel => CitadelRonin.Includes(Dungeon.Id);
    private string RoleId => CitadelRonin.OriginalRole(Dungeon.Id);
    internal bool IsRonin => RoleId != Oni;
    internal bool IsCrossbowman => RoleId == Dokyuu;

    private static DungeonProfile RoninRole(string id, string name, int minimum, int maximum, MonsterArchetype archetype,
        params NpcUoAbilityUse[] abilities) =>
        new(id, "Ronin", name, archetype, "cr_lancer5", minimum, maximum, 0x190, -1, new(20, 0, 0, 0, 0, 0))
        { UoAbilities = abilities };

    [Constructible]
    public RoninHighEncounter(string id) : this(id, Random.Shared) { }

    internal RoninHighEncounter(string id, Random random)
    {
        var profile = FindSpecies(id) ?? throw new ArgumentException("Unknown RoninHigh role.", nameof(id));
        NpcUoAbilityBank.ValidateLoadout(profile.UoAbilities, profile.Id);
        int level = random.Next(profile.MinimumLevel, profile.MaximumLevel + 1);
        Assign(profile, level, CitadelRonin.Includes(id) ? MonsterDifficulty.Hell : MonsterDifficulty.Nightmare,
            EncounterGrade.Ordinary, ChampionKind.SameLevel,
            [], EliteAura.None, null, random);

        var roleId = RoleId;
        BaseWeapon weapon = roleId switch
        {
            Naginata => new BladedStaff(),
            Dokyuu => new HeavyCrossbow(),
            Kogashira => new Daisho(),
            Kumigashira => new Katana(),
            Oni => new Tetsubo(),
            _ => new NoDachi(),
        };
        weapon.Movable = false;
        AddItem(weapon);
        if (roleId == Oni)
            return;

        Female = Utility.RandomBool();
        Body = Female ? 0x191 : 0x190;
        Hue = Race.Human.RandomSkinHue();
        Utility.AssignRandomHair(this);
        AddItem(new SamuraiTabi { Movable = false });
        RoninLowEncounter.EquipArmour(this, roleId switch { Kogashira => 0x489, Kumigashira => 0x497, _ => 0x59A });
    }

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
            return NightmareBasis(basis, profile);
        }
    }

    internal static MonsterLevel NightmareBasis(MonsterLevel basis, DungeonProfile profile)
    {
        var (life, defense, rating, min, max, experience) = profile.Id == Oni
            ? _oniStats[basis.Level - 80] : _roninStats[basis.Level - 76];
        return basis with
        {
            SourceBand = nameof(MonsterDifficulty.Nightmare), Reference = profile.Reference,
            Life = new(life, life), Defense = new(defense, defense), AttackRating = new(rating, rating),
            MinDamage = min, MaxDamage = max, Experience = experience
        };
    }

    protected override CreatureAttack SecondaryAttack(CreatureAttack primary, int level, int damagePercent, int ratingPercent)
    {
        if (IsRonin)
            return primary;

        var (min, max, rating) = IsCitadel ? CitadelRonin.OniSecondAttack[level - 90] : _oniSecondAttack[level - 80];
        return primary with
        {
            MinDamage = min * damagePercent / 100, MaxDamage = max * damagePercent / 100,
            AttackRating = rating * ratingPercent / 100
        };
    }

    internal override int EncounterPlayers => IsCitadel ? 5 : 3;
    protected override int[] AdjustResistances(int[] resistances) => TokunoSpawnLightning.AdjustOutdoor(resistances, Basis.Level, IsCitadel);
    protected override bool BasisIncludesDifficulty => FindSpecies(Dungeon.Id) != null;
    public override OppositionGroup OppositionGroup => null;
    public override bool AlwaysMurderer => true;
    public override string CorpseName => IsRonin ? "a ronin corpse" : "an oni corpse";
    protected override bool UsesBuiltInRangedAttack => IsCrossbowman;
    protected override int EncounterBoltRange => ShotRange;
    protected override int EncounterCastAnimation => (int)WeaponAnimation.ShootXBow;
    protected override byte MeleeAnimation => IsRonin && Weapon is BaseWeapon weapon ? (byte)weapon.DefAnimation : base.MeleeAnimation;

    public override int GetDeathSound() => IsRonin ? base.GetDeathSound() : OniSound;
    public override int GetAttackSound() => IsRonin ? base.GetAttackSound() : OniSound + 1;
    public override int GetIdleSound() => IsRonin ? base.GetIdleSound() : OniSound + 2;
    public override int GetAngerSound() => IsRonin ? base.GetAngerSound() : OniSound + 3;
    public override int GetHurtSound() => IsRonin ? base.GetHurtSound() : OniSound + 4;

    protected override CreatureTraits EncounterTraits(DungeonProfile profile) => new(profile.Family,
        Undead: false, Demon: !IsRonin, LeavesCorpse: true, Size: IsRonin ? 2 : 3,
        DrainEffectiveness: 100, ChillEffectiveness: IsCitadel ? -33 : -40, BlockChance: IsRonin ? 24 : 33);
}
