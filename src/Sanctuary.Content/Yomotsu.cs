// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using ModernUO.Serialization;
using Server;
using Server.Engines.Spawners;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

[SerializationGenerator(0)]
public sealed partial class Yomotsu : Spawner
{
    [Constructible]
    public Yomotsu() : base(1, TimeSpan.FromSeconds(75), TimeSpan.FromMinutes(2))
    {
        Name = nameof(Yomotsu);
        HomeRange = 0;
        WalkingRange = 4;
        SpawnLocationIsHome = true;
        foreach (var (profile, weight) in YomotsuEncounter.Species)
            AddEntry(nameof(YomotsuEncounter), probability: weight, dotimer: false, parameters: profile.Id);
    }
}

[SerializationGenerator(0)]
public sealed partial class YomotsuEncounter : EncounterCreature
{
    internal const string Warrior = "yomotsu-warrior", Priest = "yomotsu-priest", Elder = "yomotsu-elder",
        Miner = "yomotsu-miner", FireBeetle = "yomotsu-fire-beetle";
    internal const int PriestInvisibilityMs = 10000;
    private const int AssistRange = 5;
    private static readonly CreatureResistances _zealotResistances = new(10, 0, 25, 100, 33, 20);

    internal static (DungeonProfile Profile, int Weight)[] Species { get; } =
    [
        (new(Warrior, "Yomotsu", "a yomotsu warrior", MonsterArchetype.Melee, "zealot3", 65, 70, 245, 0x452, _zealotResistances)
        { UoAbilities = [new("Evasion"), new("Block"), new("Crushing Blow")] }, 20),
        (new(Priest, "Yomotsu", "a yomotsu priest", MonsterArchetype.Caster, "cantor3", 68, 73, 253, 0x452, new(10, 0, 25, 100, 160, 20))
        { UoAbilities = [new("Invisibility"), new("Greater Heal"), new("Arch Protection")] }, 15),
        (new(Elder, "Yomotsu", "a yomotsu elder", MonsterArchetype.Caster, "overseer3", 70, 75, 255, 0x452, new(40, 0, 33, 100, 140, 0))
        { UoAbilities = [new("Flamestrike"), new("Lightning"), new("Mass Curse")] }, 15),
        (new(Miner, "Yomotsu", "a yomotsu miner", MonsterArchetype.Melee, "zealot3", 65, 70, TokunoAppearance.YomotsuMiner, 0x452, _zealotResistances)
        { UoAbilities = [new("Armor Pierce"), new("Bleed Attack")] }, 40),
        (new(FireBeetle, "FireBeetle", "a fire beetle", MonsterArchetype.Melee, "scarab3", 65, 70, 0xA9, -1, new(50, 0, 100, 110, 0, 0)), 10),
    ];

    // Single-player Hell values from the spawn sheet, before Players 5 life and XP scaling.
    private readonly record struct AttackStats(int Min, int Max, int Rating);
    private readonly record struct Stats(int Life, int Defense, int Experience, AttackStats A1, AttackStats A2 = default);

    private static readonly Stats[] _zealot =
    [
        new(5823, 1039, 19212, new(44, 74, 2648), new(44, 77, 3045)),
        new(5995, 1053, 20299, new(45, 76, 2686), new(45, 79, 3088)),
        new(6168, 1067, 21386, new(45, 76, 2724), new(45, 79, 3132)),
        new(6340, 1081, 22473, new(46, 78, 2762), new(46, 81, 3176)),
        new(6513, 1096, 23560, new(48, 80, 2800), new(48, 84, 3220)),
        new(6685, 1109, 24648, new(48, 80, 2838), new(48, 84, 3263)),
    ];
    private static readonly Stats[] _cantor =
    [
        new(5495, 1014, 36519, new(31, 66, 2485)), new(5644, 1027, 38286, new(32, 68, 2520)),
        new(5794, 1040, 40053, new(32, 68, 2554)), new(5943, 1053, 41819, new(32, 68, 2588)),
        new(6093, 1066, 43586, new(32, 68, 2622)), new(6242, 1080, 45353, new(33, 70, 2656)),
    ];
    private static readonly Stats[] _overseer =
    [
        new(8468, 1248, 38512, new(48, 88, 3831), new(72, 128, 9478)),
        new(8686, 1264, 40211, new(48, 89, 3882), new(72, 129, 9605)),
        new(8905, 1279, 41910, new(48, 89, 3933), new(72, 129, 9732)),
        new(9123, 1296, 43608, new(49, 91, 3985), new(74, 132, 9859)),
        new(9342, 1312, 45307, new(51, 93, 4036), new(76, 136, 9986)),
        new(9560, 1327, 47006, new(51, 93, 4087), new(76, 136, 10113)),
    ];
    private static readonly Stats[] _scarab =
    [
        new(4270, 1883, 30018, new(40, 81, 3177), new(40, 81, 3707)),
        new(4396, 1909, 31717, new(41, 83, 3223), new(41, 83, 3760)),
        new(4523, 1934, 33416, new(41, 83, 3268), new(41, 83, 3813)),
        new(4649, 1960, 35115, new(42, 85, 3314), new(42, 85, 3866)),
        new(4776, 1986, 36813, new(44, 88, 3360), new(44, 88, 3920)),
        new(4902, 2011, 38512, new(44, 88, 3405), new(44, 88, 3973)),
    ];

    private long _nextAssist;
    internal bool IsPriest => Dungeon.Id == Priest;
    internal bool IsBeetle => Dungeon.Id == FireBeetle;
    internal static DungeonProfile FindSpecies(string id) => Array.Find(Species, row => row.Profile.Id == id).Profile;

    [Constructible]
    public YomotsuEncounter(string id) : this(id, Random.Shared) { }

    internal YomotsuEncounter(string id, Random random)
    {
        var profile = FindSpecies(id) ?? throw new ArgumentException("Unknown Yomotsu role.", nameof(id));
        NpcUoAbilityBank.ValidateLoadout(profile.UoAbilities, profile.Id);
        Assign(profile, random.Next(profile.MinimumLevel, profile.MaximumLevel + 1), MonsterDifficulty.Hell,
            EncounterGrade.Ordinary, ChampionKind.SameLevel, [], EliteAura.None, null, random);

        if (id == Warrior)
            AddItem(new ExecutionersAxe { Movable = false });
        else if (id == Miner)
            AddItem(new Pickaxe { Movable = false });
        else if (IsBeetle)
        {
            Hue = 0x489;
            FightMode = FightMode.Aggressor;
        }
    }

    private static Stats BakedStats(DungeonProfile role, int level)
    {
        var rows = role.Id switch { Priest => _cantor, Elder => _overseer, FireBeetle => _scarab, _ => _zealot };
        return rows[level - role.MinimumLevel];
    }

    public override MonsterLevel Basis
    {
        get
        {
            var basis = base.Basis;
            if (FindSpecies(Dungeon.Id) is not { } role)
                return basis;

            var stats = BakedStats(role, basis.Level);
            return basis with
            {
                SourceBand = nameof(MonsterDifficulty.Hell), Reference = role.Reference,
                Life = new(stats.Life, stats.Life), Defense = new(stats.Defense, stats.Defense),
                AttackRating = new(stats.A1.Rating, stats.A1.Rating), MinDamage = stats.A1.Min, MaxDamage = stats.A1.Max,
                Experience = stats.Experience,
            };
        }
    }

    protected override CreatureAttack SecondaryAttack(CreatureAttack primary, int level, int damagePercent, int ratingPercent)
    {
        if (FindSpecies(Dungeon.Id) is not { } role || BakedStats(role, level).A2 is not { Rating: > 0 } second)
            return primary;

        return primary with
        {
            MinDamage = second.Min * damagePercent / 100, MaxDamage = second.Max * damagePercent / 100,
            AttackRating = second.Rating * ratingPercent / 100,
        };
    }

    protected override bool BasisIncludesDifficulty => FindSpecies(Dungeon.Id) != null;
    internal override int EncounterPlayers => 5;
    protected override ResistanceType MeleeElement => IsBeetle ? ResistanceType.Fire : ResistanceType.Physical;
    protected override bool CanCastEncounterBolt => false;
    public override OppositionGroup OppositionGroup => null;
    public override bool BleedImmune => false;
    public override Poison PoisonImmune => null;
    public override string CorpseName => $"{Dungeon.Name} corpse";

    protected override CreatureTraits EncounterTraits(DungeonProfile profile) => new(profile.Family,
        Undead: false, Demon: false, LeavesCorpse: true, Size: 2,
        DrainEffectiveness: profile.Id == FireBeetle ? 50 : 100, ChillEffectiveness: profile.Id == FireBeetle ? -25 : -33,
        BlockChance: profile.Id switch { Elder => 47, FireBeetle => 17, _ => 24 });

    internal bool IsTargeted(int range)
    {
        foreach (var attacker in Map.GetMobilesInRange<Mobile>(Location, range))
        {
            bool targeting = attacker.Combatant == this;
            if (!targeting && attacker is PlayerMobile player && ClassCombat.Enabled(player))
            {
                var action = ClassCombat.For(player);
                targeting = action.Target == Serial
                    || action.HeldAbility != CombatAbility.None && action.CastTarget == Serial
                    || action.PendingAbility != CombatAbility.None && action.PendingTarget == Serial;
            }
            if (targeting && NpcUoCombat.Enemy(this, attacker, range))
                return true;
        }
        return false;
    }

    internal override bool IsEnemyIgnoringLeash(Mobile mobile) => base.IsEnemyIgnoringLeash(mobile)
        && (!IsBeetle || mobile == Combatant || Aggressors.Exists(attack => !attack.Expired && attack.Attacker == mobile));

    public override void OnThink()
    {
        if (IsBeetle && Combatant == null && !Controlled && !Summoned && !ReturningHome && EliteCombat.CanAct(this)
            && Core.TickCount >= _nextAssist && Map is { } map && map != Map.Internal)
        {
            _nextAssist = Core.TickCount + 800;
            JoinNearbyFight(map);
        }
        base.OnThink();
    }

    private void JoinNearbyFight(Map map)
    {
        foreach (var ally in map.GetMobilesInRange<YomotsuEncounter>(Location, AssistRange))
        {
            if (ally == this || !ally.Alive || ally.Controlled || ally.Summoned || !IsFriend(ally)
                || Math.Abs(ally.Z - Z) >= 16 || !InLOS(ally))
                continue;

            foreach (var fight in ally.Aggressors)
            {
                var attacker = fight.Attacker;
                if (fight.Expired || attacker is not { Alive: true, Deleted: false, Blessed: false } || attacker.Map != map
                    || !InRange(attacker, RangePerception) || Math.Abs(attacker.Z - Z) >= 16 || !CanSee(attacker) || !InLOS(attacker)
                    || !base.IsEnemyIgnoringLeash(attacker) || !CanBeHarmful(attacker, false))
                    continue;

                Combatant = attacker;
                if (Combatant == attacker)
                    return;
            }
        }
    }
}
