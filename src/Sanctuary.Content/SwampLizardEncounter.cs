// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using ModernUO.Serialization;
using Server;
using Server.Engines.Spawners;
using Server.Items;
using Server.Misc;
using Server.Mobiles;

namespace Sanctuary;

[SerializationGenerator(0)]
public sealed partial class SwampLiz : Spawner
{
    [Constructible]
    public SwampLiz() : base(1, TimeSpan.FromSeconds(75), TimeSpan.FromMinutes(2))
    {
        Name = "SwampLiz";
        SpawnLocationIsHome = true;
        AddEntry(nameof(SwampLizardEncounter), probability: 30, dotimer: false, parameters: SwampLizardEncounter.Warrior);
        AddEntry(nameof(SwampLizardEncounter), probability: 30, dotimer: false, parameters: SwampLizardEncounter.Hunter);
        AddEntry(nameof(SwampLizardEncounter), probability: 30, dotimer: false, parameters: SwampLizardEncounter.Slingshot);
        AddEntry(nameof(SwampLizardEncounter), probability: 10, dotimer: false, parameters: SwampLizardEncounter.Medic);
    }
}

[SerializationGenerator(0)]
public sealed partial class SwampLizardEncounter : EncounterCreature
{
    internal const string Warrior = "swamp-lizard-warrior", Hunter = "swamp-lizard-hunter",
        Slingshot = "swamp-lizard-slingshot", Medic = "swamp-lizard-medic";
    private const string Counterpart = "goatman3";
    private const int HealRange = 8, HealPercent = 25, ShotRange = 10;
    private static readonly TimeSpan _healCooldown = TimeSpan.FromSeconds(30);

    private static readonly DungeonProfile _warrior = Species(Warrior, "a lizard man", "lizardman-warrior", 55,
        MonsterArchetype.Melee, new("Infectious Strike"));
    private static readonly DungeonProfile _hunter = Species(Hunter, "a lizardman hunter", "lizardman-archer", 57,
        MonsterArchetype.Melee, new("Bleed Attack"));
    private static readonly DungeonProfile _slingshot = Species(Slingshot, "a lizardman slingshot", "lizardman-rogue", 57,
        MonsterArchetype.Ranged, new("Dismount", StrikeRange: ShotRange));
    private static readonly DungeonProfile _medic = Species(Medic, "a lizardman medic", "lizardman-caster", 57,
        MonsterArchetype.Melee, new("Block"));

    private static readonly Lazy<MonsterLevel> _warriorStats = Stats(_warrior, 493, 548, 168, 27, 54, 2581);
    private static readonly Lazy<MonsterLevel> _meleeStats = Stats(_hunter, 522, 569, 174, 28, 56, 2770);
    private static readonly Lazy<MonsterLevel> _rangedStats = Stats(_slingshot, 522, 569, 174, 28, 56, 2770);

    [SerializableField(0, setter: "private")] private DateTime _nextHeal;

    internal static DungeonProfile FindSpecies(string id) => id switch
    {
        Warrior => _warrior,
        Hunter => _hunter,
        Slingshot => _slingshot,
        Medic => _medic,
        _ => null
    };

    private static DungeonProfile Species(string id, string name, string appearance, int level, MonsterArchetype archetype, NpcUoAbilityUse ability) =>
        new(id, "Lizardman", name, archetype, Counterpart, level, level, MonsterVariants.FindAppearance(appearance).Body,
            417, new(0, 0, 0, 0, 0, 0))
        { UoAbilities = [ability] };

    // Keep the standard combat timing and use the sheet's Normal stat rolls.
    private static Lazy<MonsterLevel> Stats(DungeonProfile profile, int life, int rating, int defense,
        int minDamage, int maxDamage, int experience) => new(() =>
        MonsterBalance.For(profile.Archetype, profile.MinimumLevel) with
        {
            SourceBand = nameof(MonsterDifficulty.Normal), Reference = Counterpart,
            Life = new(life, life), AttackRating = new(rating, rating), Defense = new(defense, defense),
            MinDamage = minDamage, MaxDamage = maxDamage, Experience = experience
        });

    [Constructible]
    public SwampLizardEncounter(string id)
    {
        var profile = FindSpecies(id) ?? throw new ArgumentException("Unknown swamp lizardman.", nameof(id));
        Assign(profile, profile.MinimumLevel, MonsterDifficulty.Normal, EncounterGrade.Ordinary, ChampionKind.SameLevel,
            [], EliteAura.None, null, Random.Shared);

        if (id == Warrior)
            AddItem(new Kryss { Movable = false, Poison = Poison.Greater, PoisonCharges = 30 });
        else if (id == Slingshot)
            AddItem(new MagicalShortbow { Movable = false });
    }

    [AfterDeserialization]
    private void RestoreRoleAppearance()
    {
        if (Body.BodyID is 35 or 36)
            Body = Dungeon.Body;
    }

    public override MonsterLevel Basis => Dungeon.Id switch
    {
        Warrior => _warriorStats.Value,
        Hunter or Medic => _meleeStats.Value,
        Slingshot => _rangedStats.Value,
        _ => base.Basis
    };

    public override OppositionGroup OppositionGroup => null;
    public override InhumanSpeech SpeechType => InhumanSpeech.Lizardman;
    public override string CorpseName => "a lizardman corpse";
    internal override int EncounterPlayers => 1;
    protected override bool UsesBuiltInRangedAttack => Dungeon.Id == Slingshot;
    protected override int EncounterBoltRange => ShotRange;
    protected override CreatureTraits EncounterTraits(DungeonProfile dungeon) => new(dungeon.Family,
        Undead: false, Demon: false, Boss: false, LeavesCorpse: true, Size: 1, DrainEffectiveness: 100,
        ChillEffectiveness: -50, BlockChance: 8);

    public override void OnThink()
    {
        if (Dungeon.Id == Medic && Core.Now >= NextHeal && ActionReady && !Controlled && !Summoned && !ReturningHome
            && Map != null && Map != Map.Internal && EliteCombat.CanAct(this) && NamedControl.SpecialAllowed(this)
            && CreatureHitRecovery.Remaining(this) == 0 && FindWoundedAlly<SwampLizardEncounter>(HealRange) is { } ally)
        {
            NextHeal = Core.Now + _healCooldown;
            StartAction(ally, harmful: false);
            HealAlly(ally, HealPercent);
            return;
        }
        base.OnThink();
    }
}
