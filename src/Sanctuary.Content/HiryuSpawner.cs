// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using ModernUO.Serialization;
using Server;
using Server.Engines.Spawners;
using Server.Mobiles;

namespace Sanctuary;

[SerializationGenerator(0)]
public sealed partial class HiryuSpawner : Spawner
{
    [Constructible]
    public HiryuSpawner() : base(1, TimeSpan.FromSeconds(75), TimeSpan.FromMinutes(2))
    {
        Name = nameof(HiryuSpawner);
        HomeRange = 0;
        WalkingRange = 4;
        SpawnLocationIsHome = true;
        AddEntry(nameof(HiryuEncounter), probability: 45, dotimer: false, parameters: HiryuEncounter.Adult);
        AddEntry(nameof(HiryuEncounter), probability: 35, dotimer: false, parameters: HiryuEncounter.Lesser);
        AddEntry(nameof(HiryuFledgeling), probability: 10, dotimer: false);
        AddEntry(nameof(HiryuKitsune), probability: 10, dotimer: false, parameters: HiryuEncounter.Kitsune);
    }
}

[SerializationGenerator(0)]
public partial class HiryuEncounter : EncounterCreature
{
    internal const string Adult = "hiryu-adult", Lesser = "hiryu-lesser", Fledgeling = "hiryu-fledgeling", Kitsune = "hiryu-kitsune";
    private static readonly CreatureResistances _hiryuResistances = new(0, 0, 80, 0, 0, 0);
    private static readonly DungeonProfile[] _species =
    [
        new(Adult, "Hiryu", "a hiryu", MonsterArchetype.Melee, "megademon2", 80, 82, 243, 0x4FB, _hiryuResistances)
        { UoAbilities = [new("Momentum Strike"), new("Bleed Attack"), new("Crushing Blow")] },
        new(Lesser, "LesserHiryu", "a lesser hiryu", MonsterArchetype.Melee, "megademon1", 75, 77, 243, 0x4FB, _hiryuResistances)
        { UoAbilities = [new("Evasion"), new("Bleed Attack")] },
        new(Fledgeling, "LesserHiryu", "a hiryu fledgeling", MonsterArchetype.Melee, "megademon1", 70, 72, 243, 0x4FB, _hiryuResistances)
        { UoAbilities = [new("Bleed Attack")] },
        new(Kitsune, "BakeKitsune", "a bake kitsune", MonsterArchetype.Caster, "succubuswitch1", 75, 77, 246, 0x4DB, new(0, 0, 0, 0, 0, 0))
        { UoAbilities = [new("Curse"), new("Flamestrike"), new("Lightning"), new("Nerve Strike", StrikeRange: 2)] },
    ];

    // Single-player Nightmare life and experience. The encounter applies Players 3 scaling.
    private static readonly (int Life, int Defense, int Rating, int Min, int Max, int Experience)[][] _stats =
    [
        [(5067, 1214, 2448, 65, 104, 38480), (5152, 1228, 2476, 67, 107, 39657), (5237, 1242, 2505, 67, 107, 40835)],
        [(4640, 1145, 2304, 61, 97, 32591), (4727, 1159, 2332, 63, 100, 33768), (4810, 1173, 2361, 63, 100, 34946)],
        [(4212, 1076, 2160, 57, 91, 26702), (4300, 1090, 2188, 59, 94, 27879), (4382, 1104, 2217, 59, 94, 29057)],
        [(1670, 1145, 1728, 30, 54, 36351), (1701, 1159, 1749, 31, 56, 37665), (1731, 1173, 1771, 31, 56, 38978)],
    ];

    internal static DungeonProfile FindSpecies(string id) => Array.Find(_species, profile => profile.Id == id);

    private protected HiryuEncounter(DungeonProfile profile, Random random)
    {
        NpcUoAbilityBank.ValidateLoadout(profile.UoAbilities, profile.Id);
        Assign(profile, random.Next(profile.MinimumLevel, profile.MaximumLevel + 1), MonsterDifficulty.Nightmare,
            EncounterGrade.Ordinary, ChampionKind.SameLevel, [], EliteAura.None, null, random);
    }

    [Constructible]
    public HiryuEncounter(string id) : this(id, Random.Shared) { }

    internal HiryuEncounter(string id, Random random) : this(id is Adult or Lesser ? FindSpecies(id)
        : throw new ArgumentException("Unknown hostile hiryu role.", nameof(id)), random) { }

    internal static MonsterLevel Stats(DungeonProfile profile, MonsterLevel basis)
    {
        var (life, defense, rating, min, max, xp) = _stats[Array.IndexOf(_species, profile)][basis.Level - profile.MinimumLevel];
        return basis with
        {
            SourceBand = nameof(MonsterDifficulty.Nightmare), Reference = profile.Reference,
            Life = new(life, life), Defense = new(defense, defense), AttackRating = new(rating, rating),
            MinDamage = min, MaxDamage = max, Experience = xp,
        };
    }

    public override MonsterLevel Basis => FindSpecies(Dungeon.Id) is { } profile ? Stats(profile, base.Basis) : base.Basis;
    internal override int EncounterPlayers => 3;
    protected override bool BasisIncludesDifficulty => FindSpecies(Dungeon.Id) != null;
    protected override int[] AdjustResistances(int[] values) => FindSpecies(Dungeon.Id) != null
        ? TokunoSpawnLightning.AdjustOutdoor(values, Basis.Level) : values;
    protected override bool UsesBuiltInRangedAttack => false;
    protected override bool Caster => false;
    protected override ResistanceType EncounterAttackElement => ResistanceType.Physical;
    public override OppositionGroup OppositionGroup => null;
    public override bool BleedImmune => false;
    public override Poison PoisonImmune => null;
    public override string CorpseName => $"{Dungeon.Name} corpse";
    public override int GetDeathSound() => Dungeon.Sound;
    public override int GetAttackSound() => Dungeon.Sound + 1;
    public override int GetIdleSound() => Dungeon.Sound + 2;
    public override int GetAngerSound() => Dungeon.Sound + 3;
    public override int GetHurtSound() => Dungeon.Sound + 4;

    protected override CreatureTraits EncounterTraits(DungeonProfile profile) => Traits(profile);

    internal static CreatureTraits Traits(DungeonProfile profile) => new(profile.Family, Undead: false, Demon: false,
        LeavesCorpse: true, Size: profile.Id == Fledgeling ? 2 : 3, DrainEffectiveness: 85, ChillEffectiveness: -40,
        BlockChance: profile.Id switch { Adult => 36, Kitsune => 46, _ => 32 });
}

[SerializationGenerator(0)]
public sealed partial class HiryuFledgeling : LesserHiryu
{
    internal const int TamingSkill = 110;
    internal static DungeonProfile Species => HiryuEncounter.FindSpecies(HiryuEncounter.Fledgeling);
    [SerializableField(0)] private int _fledgelingLevel;

    [Constructible]
    public HiryuFledgeling() : this(Random.Shared) { }

    internal HiryuFledgeling(Random random)
    {
        _fledgelingLevel = random.Next(Species.MinimumLevel, Species.MaximumLevel + 1);
        FightMode = FightMode.None;
        MinTameSkill = TamingSkill;
        CreatureProfiles.Initialize(this);
        Hits = HitsMax;
    }

    public override string DefaultName => Species.Name;
    public override bool CanAngerOnTame => false;
    public override bool CanBeHarmful(Mobile target, bool message, bool ignoreOurBlessedness) => false;
    public override int TreasureMapLevel => 0;

    internal CreatureVariant SpawnProfile(CreatureVariant template)
    {
        int level = _fledgelingLevel == 0 ? Species.MinimumLevel : _fledgelingLevel;
        var stats = HiryuEncounter.Stats(Species, MonsterBalance.For(Species.Archetype, level));
        var attack = new CreatureAttack(stats.MinDamage, stats.MaxDamage, stats.AttackRating.Min, Range: 1, Physical: 100, Fire: 0);
        return template with
        {
            Enabled = true, ApplyStats = true, Level = stats.Level,
            Life = DungeonPlayerScaling.Scale(stats.Life.Min, 3), Defense = stats.Defense.Min,
            Resistances = Species.Resistances, Attack1 = attack, Attack2 = attack,
            Traits = HiryuEncounter.Traits(Species), Rewards = new(DungeonPlayerScaling.Scale(stats.Experience, 3),
                Enabled: true, Level: stats.Level, Reference: Species.Reference),
        };
    }
}
