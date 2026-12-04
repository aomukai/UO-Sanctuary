// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using ModernUO.Serialization;
using Server;
using Server.Engines.Spawners;
using Server.Mobiles;

namespace Sanctuary;

[SerializationGenerator(0)]
public sealed partial class Tsuki : Spawner
{
    [Constructible]
    public Tsuki() : base(1, TimeSpan.FromSeconds(75), TimeSpan.FromMinutes(2))
    {
        Name = nameof(Tsuki);
        HomeRange = 0;
        WalkingRange = 4;
        SpawnLocationIsHome = true;
        AddEntry(nameof(TsukiEncounter), probability: 80, dotimer: false, parameters: TsukiEncounter.Wolf);
        AddEntry(nameof(TsukiEncounter), probability: 20, dotimer: false, parameters: TsukiEncounter.Kappa);
    }
}

[SerializationGenerator(0)]
public sealed partial class TsukiEncounter : EncounterCreature
{
    internal const string Wolf = "tsuki-okami-otoko", Kappa = "tsuki-kappa";

    private static readonly DungeonProfile _wolf = new(Wolf, "TsukiWolf", "an okami otoko", MonsterArchetype.Melee,
        "bloodlord1", 70, 72, 250, 0x52A, new(0, 0, 0, 0, 0, 0))
    {
        UoAbilities = [new("Momentum Strike"), new("Blood Oath"), new("Whirlwind Attack")]
    };
    private static readonly DungeonProfile _kappa = new(Kappa, "Kappa", "a kappa", MonsterArchetype.Melee,
        "frogdemon1", 70, 72, 240, 0x508, new(0, 0, 0, 0, 0, 0))
    {
        UoAbilities = [new("Poison"), new("Poison Strike"), new("Infectious Strike", InnateVenom: true)]
    };

    // Single-player Nightmare values baked at each level from the sheet's counterpart.
    private static readonly (int Life, int Defense, int Rating, int Min, int Max, int Experience)[] _wolfStats =
    [
        (5055, 1216, 2430, 45, 85, 43134),
        (5160, 1232, 2462, 47, 88, 45036),
        (5259, 1248, 2494, 47, 88, 46939),
    ];
    private static readonly (int Life, int Defense, int Rating, int Min, int Max, int Experience)[] _kappaStats =
    [
        (2359, 889, 1350, 37, 54, 18486),
        (2408, 900, 1368, 38, 56, 19301),
        (2454, 912, 1386, 38, 56, 20116),
    ];

    internal static DungeonProfile FindSpecies(string id) => id switch { Wolf => _wolf, Kappa => _kappa, _ => null };

    [Constructible]
    public TsukiEncounter(string id) : this(id, Random.Shared) { }

    internal TsukiEncounter(string id, Random random)
    {
        var profile = FindSpecies(id) ?? throw new ArgumentException("Unknown Tsuki role.", nameof(id));
        NpcUoAbilityBank.ValidateLoadout(profile.UoAbilities, profile.Id);
        int level = random.Next(profile.MinimumLevel, profile.MaximumLevel + 1);
        Assign(profile, level, MonsterDifficulty.Nightmare, EncounterGrade.Ordinary, ChampionKind.SameLevel,
            [], EliteAura.None, null, random);
    }

    public override MonsterLevel Basis
    {
        get
        {
            var basis = base.Basis;
            var profile = FindSpecies(Dungeon.Id);
            if (profile == null)
                return basis;

            var stats = profile.Id == Wolf ? _wolfStats : _kappaStats;
            var (life, defense, rating, min, max, experience) = stats[basis.Level - profile.MinimumLevel];
            return basis with
            {
                SourceBand = nameof(MonsterDifficulty.Nightmare), Reference = profile.Reference,
                Life = new(life, life), Defense = new(defense, defense), AttackRating = new(rating, rating),
                MinDamage = min, MaxDamage = max, Experience = experience
            };
        }
    }

    internal override int EncounterPlayers => 3;
    protected override int[] AdjustResistances(int[] resistances) => TokunoSpawnLightning.AdjustOutdoor(resistances, Basis.Level);
    protected override bool BasisIncludesDifficulty => FindSpecies(Dungeon.Id) != null;
    public override OppositionGroup OppositionGroup => null;
    public override string CorpseName => $"{Dungeon.Name} corpse";
    public override int GetDeathSound() => Dungeon.Sound;
    public override int GetHurtSound() => Dungeon.Id == Wolf ? Dungeon.Sound + 4 : base.GetHurtSound();
    public override int GetAttackSound() => Dungeon.Id == Wolf ? Dungeon.Sound + 1 : Dungeon.Sound + 2;
    public override int GetIdleSound() => Dungeon.Id == Wolf ? Dungeon.Sound + 2 : Dungeon.Sound + 1;
    public override int GetAngerSound() => Dungeon.Sound + 3;

    protected override CreatureTraits EncounterTraits(DungeonProfile profile) => new(profile.Family,
        Undead: false, Demon: profile.Id == Kappa, LeavesCorpse: true, Size: 2,
        DrainEffectiveness: 85, ChillEffectiveness: -40, BlockChance: profile.Id == Wolf ? 50 : 21);
}
