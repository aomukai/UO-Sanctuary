// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using ModernUO.Serialization;
using Server;
using Server.Engines.Spawners;
using Server.Items;
using Server.Spells;

namespace Sanctuary;

[SerializationGenerator(0)]
public sealed partial class DojoFanDancer : Spawner
{
    [Constructible]
    public DojoFanDancer() : base(1, TimeSpan.FromSeconds(75), TimeSpan.FromMinutes(2))
    {
        Name = nameof(DojoFanDancer);
        HomeRange = 0;
        WalkingRange = 4;
        SpawnLocationIsHome = true;
        foreach (var (profile, weight) in FanDancerEncounter.Species)
            AddEntry(nameof(FanDancerEncounter), probability: weight, dotimer: false, parameters: profile.Id);
    }
}

[SerializationGenerator(0)]
public sealed partial class FanDancerEncounter : EncounterCreature
{
    internal const string Dancer = "dojo-fan-dancer", Hinoenma = "dojo-hinoenma", YukiOnna = "dojo-yuki-onna", Ubume = "dojo-ubume";

    internal static (DungeonProfile Profile, int Weight)[] Species { get; } =
    [
        (new(Dancer, "FanDancer", "a fan dancer", MonsterArchetype.Melee, "succubus1", 90, 95,
            247, 0x372, new(10, 0, 120, 100, 50, 25))
        { UoAbilities = [new("Evasion"), new("Frenzied Whirlwind"), new("Whirlwind Attack")] }, 70),
        (new(Hinoenma, "Succubus", "a hinoenma", MonsterArchetype.Caster, "succubus3", 90, 95,
            149, 0x4B0, new(10, 0, 66, 100, 50, 25))
        { UoAbilities = [new("Mass Curse")] }, 10),
        (new(YukiOnna, "Succubus", "a yuki onna", MonsterArchetype.Caster, "succubus3", 90, 95,
            149, 0x4B0, new(10, 0, 66, 100, 100, 25))
        { UoAbilities = [new("Mass Sleep")] }, 10),
        (new(Ubume, "Wraith", "an ubume", MonsterArchetype.Melee, "succubus3", 90, 95,
            26, 0x482, new(10, 0, 66, 100, 50, 25))
        { UoAbilities = [new("Paralyze"), new("Spell Plague"), new("Wither")] }, 10),
    ];

    // The two Hell counterparts share these single-player values at levels 90–95.
    private static readonly (int Life, int Defense, int Rating, int Min, int Max, int Experience)[] _stats =
    [
        (6081, 1999, 5576, 51, 91, 52191), (6184, 2020, 5635, 52, 93, 53414),
        (6288, 2040, 5694, 52, 93, 54637), (6391, 2060, 5753, 52, 94, 55860),
        (6495, 2081, 5812, 53, 96, 57083), (6598, 2101, 5871, 53, 96, 58306),
    ];

    internal static DungeonProfile FindSpecies(string id) => Array.Find(Species, row => row.Profile.Id == id).Profile;

    [Constructible]
    public FanDancerEncounter(string id) : this(id, Random.Shared) { }

    internal FanDancerEncounter(string id, Random random)
    {
        var profile = FindSpecies(id) ?? throw new ArgumentException("Unknown DojoFanDancer role.", nameof(id));
        NpcUoAbilityBank.ValidateLoadout(profile.UoAbilities, profile.Id);
        Assign(profile, random.Next(profile.MinimumLevel, profile.MaximumLevel + 1), MonsterDifficulty.Hell,
            EncounterGrade.Ordinary, ChampionKind.SameLevel, [], EliteAura.None, null, random);
        if (id == Dancer)
            AddItem(new Tessen { Movable = false });
        else if (id == Ubume)
            Hue = 0x4000;
    }

    public override MonsterLevel Basis
    {
        get
        {
            var basis = base.Basis;
            if (FindSpecies(Dungeon.Id) is not { } profile)
                return basis;

            var (life, defense, rating, min, max, xp) = _stats[basis.Level - profile.MinimumLevel];
            return basis with
            {
                SourceBand = nameof(MonsterDifficulty.Hell), Reference = profile.Reference,
                Life = new(life, life), Defense = new(defense, defense), AttackRating = new(rating, rating),
                MinDamage = min, MaxDamage = max, Experience = xp,
            };
        }
    }

    internal override int EncounterPlayers => 5;
    protected override bool BasisIncludesDifficulty => FindSpecies(Dungeon.Id) != null;
    public override OppositionGroup OppositionGroup => null;
    public override string CorpseName => $"{Dungeon.Name} corpse";
    protected override bool UsesBuiltInRangedAttack => CanCastEncounterBolt;
    protected override ResistanceType EncounterAttackElement => Dungeon.Id == YukiOnna ? ResistanceType.Cold : base.EncounterAttackElement;
    protected override string EncounterCastSkill => Dungeon.Id == YukiOnna ? "IceBlast" : base.EncounterCastSkill;

    protected override CreatureTraits EncounterTraits(DungeonProfile profile) => new(profile.Family,
        Undead: profile.Id == Ubume, Demon: profile.Id is Hinoenma or YukiOnna, LeavesCorpse: true, Size: 2,
        DrainEffectiveness: 75, ChillEffectiveness: -33, BlockChance: profile.Id == Dancer ? 42 : 46);

    internal ushort? BoltGraphic => Dungeon.Id switch
    {
        Hinoenma => FlareGraphics.RedFlight,
        YukiOnna => FlareGraphics.BlueFlight,
        _ => null,
    };

    protected override void ReleaseEncounterBolt(Mobile target) =>
        EliteBolts.Cast(this, target, Dungeon.Id == YukiOnna ? CombatAbility.IceBlast : CombatAbility.FireBolt);

    public override void OnDamage(int amount, Mobile from, bool willKill)
    {
        base.OnDamage(amount, from, willKill);
        if (Dungeon.Id == Dancer && amount > 0 && !willKill && Map is { } map && map != Map.Internal
            && from is { Deleted: false } && from.Map == map && IsEnemyIgnoringLeash(from)
            && !Controlled && !Summoned && !ReturningHome && Utility.Random(2) == 0)
            ShameCombat.Sidestep(this, 2, point => !RepelledByRefuge(point) && !SpellHelper.IsTown(point, this));
    }
}
