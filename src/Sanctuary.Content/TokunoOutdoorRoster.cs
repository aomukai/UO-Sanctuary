// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Server.Mobiles;

namespace Sanctuary;

internal readonly record struct TokunoOutdoorHit(int Min, int Max, int Rating);

internal readonly record struct TokunoOutdoorLevel(int Life, int Defense, int Experience,
    TokunoOutdoorHit Primary = default, TokunoOutdoorHit Secondary = default);

internal sealed record TokunoOutdoorRole(DungeonProfile Profile, Type NativeType, int Weight,
    CreatureTraits Traits, TokunoOutdoorLevel[] Levels)
{
    internal TokunoOutdoorLevel AtLevel(int level) => Levels[level - Profile.MinimumLevel];
}

internal static class TokunoOutdoorRoster
{
    internal const string DreadSpider = "tokuno-dread-spider";
    internal const string BlackWidow = "tokuno-black-widow";
    internal const string RuneBeetle = "tokuno-rune-beetle";
    internal const string FleshBeast = "tokuno-flesh-beast";
    internal const string BoneKnight = "tokuno-bone-knight";
    internal const string BoneMagi = "tokuno-bone-magi";
    internal const string RisenVictim = "tokuno-risen-victim";
    internal const string PoisonousCorpse = "tokuno-poisonous-corpse";
    internal const string SwampTentacle = "tokuno-swamp-tentacle";
    internal const string VenomousFrog = "tokuno-venomous-frog";
    internal const string Slime = "tokuno-slime";
    internal const string BlightedSlime = "tokuno-blighted-slime";
    internal const string BogThing = "tokuno-bog-thing";
    internal const string Bogling = "tokuno-bogling";

    // Single-player Nightmare life and experience from the three spawn sheets.
    // The encounter scales those values for Players 3.
    internal static TokunoOutdoorRole[] Spider { get; } =
    [
        Create<DreadSpider>(DreadSpider, "a dread spider", "arach5", 72, 11, 0x492, 50, 2,
            new(0, 0, 0, 0, 0, 0), 23, 75, [new("Poison"), new("Poison Strike"), new("Infectious Strike", InnateVenom: true)],
            [
                new(3330, 1296, 24587, new(41, 61, 1386)),
                new(3397, 1312, 25583, new(42, 63, 1404)),
                new(3459, 1328, 26580, new(42, 64, 1422)),
            ]),
        Create<GiantBlackWidow>(BlackWidow, "a giant black widow", "arach3", 74, 157, 0x388, 30, 2,
            new(0, 0, 0, 0, 0, 0), 21, 75, [new("Mana Vampire"), new("Mass Curse"), new("Poison"), new("Mind Rot")],
            [
                new(3459, 1328, 26580, new(42, 64, 1422)),
                new(3526, 1344, 27577, new(42, 64, 1440)),
                new(3592, 1360, 28573, new(44, 66, 1458)),
            ]),
        Create<RuneBeetle>(RuneBeetle, "a rune beetle", "scarab5", 76, 244, 0x4E5, 20, 2,
            new(0, 0, 0, 0, 0, 0), 24, 75, [new("Flamestrike"), new("Lightning"), new("Death Strike"), new("Bleed Attack")],
            [
                new(2080, 1461, 32470, new(34, 69, 1749), new(34, 69, 2041)),
                new(2116, 1479, 33602, new(34, 69, 1771), new(34, 69, 2066)),
                new(2154, 1496, 34735, new(35, 70, 1792), new(35, 70, 2091)),
            ]),
    ];

    internal static TokunoOutdoorRole[] Undead { get; } =
    [
        Create<GoreFiend>(FleshBeast, "a flesh beast", "vampire4", 60, 305, 0xE0, 20, 2,
            new(45, 0, 0, 0, 50, 50), 25, 85, [new("Corpse Skin"), new("Crushing Blow")],
            [
                new(2688, 816, 17946, new(24, 49, 1404)),
                new(2758, 828, 19020, new(25, 51, 1425)),
                new(2824, 840, 20163, new(25, 51, 1447)),
            ], undead: true),
        Create<BoneKnight>(BoneKnight, "a bone knight", "skeleton4", 62, 57, 0x1C3, 20, 2,
            new(0, 0, 75, 0, 0, 75), 25, 0, [new("Block"), new("Defense Mastery"), new("Paralyzing Blow")],
            [
                new(1412, 840, 11425, new(20, 51, 1447), new(20, 53, 1507)),
                new(1447, 852, 12111, new(20, 52, 1468), new(20, 54, 1530)),
                new(1480, 864, 12838, new(20, 52, 1490), new(20, 54, 1552)),
            ], undead: true),
        Create<BoneMagi>(BoneMagi, "a bone magi", "skmage_fire2", 64, 148, 0x1C3, 20, 2,
            new(0, 0, 50, 0, 0, 60), 11, 0, [new("Energy Bolt"), new("Explosion"), new("Mana Drain"), new("Paralyze")],
            [
                new(1184, 777, 16614),
                new(1212, 788, 17611),
                new(1239, 799, 18607),
            ], undead: true, spellOnly: true),
        Create<PatchworkSkeleton>(RisenVictim, "a risen victim", "reanimatedhorde1", 63, 309, 0x48D, 20, 2,
            new(0, 0, 0, 0, 0, 70), 45, 75, [new("Double Strike")],
            [
                new(1953, 596, 14961, new(36, 57, 1652), new(31, 62, 1224)),
                new(1998, 604, 15859, new(36, 57, 1676), new(31, 62, 1242)),
                new(2045, 613, 16810, new(37, 58, 1701), new(31, 63, 1260)),
            ], undead: true, chillEffectiveness: -33),
        Create<RottingCorpse>(PoisonousCorpse, "a poisonous corpse", "zombie4", 66, 155, 0x1D7, 20, 2,
            new(50, 0, 75, 0, 0, 75), 22, 75, [new("Evasion"), new("Block"), new("Defense Mastery")],
            [
                new(2323, 710, 17761, new(33, 77, 1341), new(38, 82, 1405)),
                new(2374, 720, 18713, new(33, 77, 1360), new(38, 82, 1425)),
                new(2425, 729, 19664, new(33, 78, 1379), new(39, 84, 1445)),
            ], undead: true),
    ];

    internal static TokunoOutdoorRole[] Swamp { get; } =
    [
        Create<SwampTentacle>(SwampTentacle, "a swamp tentacle", "tentacle1", 65, 66, 0x160, 20, 2,
            new(0, 0, 0, 0, 0, 0), 18, 85, [new("Concussion Blow"), new("Crushing Blow")],
            [
                new(1515, 876, 12007, new(37, 63, 1134)),
                new(1549, 888, 12687, new(38, 66, 1150)),
                new(1583, 900, 13366, new(38, 66, 1166)),
            ]),
        Create<BullFrog>(VenomousFrog, "a venomous frog", "frogdemon1", 67, 81, 0x266, 20, 1,
            new(0, 0, 0, 0, 0, 0), 21, 85, [new("Poison Strike"), new("Double Strike")],
            [
                new(2216, 855, 16039, new(35, 52, 1296)),
                new(2263, 866, 16855, new(36, 53, 1314)),
                new(2311, 877, 17670, new(37, 54, 1332)),
            ]),
        Create<Slime>(Slime, "a slime", "swarm1", 71, 51, 0x1C8, 20, 1,
            new(70, 0, 0, 0, 0, 0), 17, 0, [new("Bleed Attack"), new("Infectious Strike", InnateVenom: true), new("Paralyzing Blow")],
            [
                new(688, 1137, 12867, new(26, 35, 957)),
                new(701, 1152, 13411, new(26, 35, 970)),
                new(715, 1166, 13954, new(27, 36, 982)),
            ]),
        Create<CorrosiveSlime>(BlightedSlime, "a blighted slime", "swarm4", 71, 51, 0x1C8, 20, 1,
            new(90, 0, 0, 70, 0, 0), 22, 0, [new("Curse"), new("Harm"), new("Pain Spike"), new("Feint")],
            [
                new(688, 1137, 12867, new(26, 35, 957)),
                new(701, 1152, 13411, new(26, 35, 970)),
                new(715, 1166, 13954, new(27, 36, 982)),
            ]),
        Create<BogThing>(BogThing, "a bog thing", "thornhulk2", 73, 780, 0x0, 20, 3,
            new(0, 0, 0, 0, 0, 0), 22, 85, [new("Confidence")],
            [
                new(4112, 1360, 30235, new(54, 96, 1474), new(45, 90, 1684)),
                new(4188, 1377, 31413, new(54, 97, 1493), new(45, 91, 1706)),
                new(4268, 1394, 32591, new(54, 97, 1512), new(45, 91, 1728)),
            ]),
    ];

    // Boglings use the existing catalogue counterpart baked at level 60.
    private static readonly TokunoOutdoorRole _bogling = Create<Bogling>(Bogling, "a bogling", "vilechild1", 60, 779, 0x1A6, 0, 2,
        new(0, 0, 0, 0, 0, 0), 38, 75, [],
        [
            new(940, 571, 4785, new(19, 34, 994)),
        ]);

    private static readonly Dictionary<string, TokunoOutdoorRole> _roles =
        Spider.Concat(Undead).Concat(Swamp).Append(_bogling).ToDictionary(role => role.Profile.Id, StringComparer.Ordinal);

    internal static TokunoOutdoorRole Find(string id) => _roles.GetValueOrDefault(id);

    private static TokunoOutdoorRole Create<T>(string id, string name, string reference, int minimumLevel,
        int body, int sound, int weight, int size, CreatureResistances resistances, int blockChance, int drainEffectiveness,
        NpcUoAbilityUse[] abilities, TokunoOutdoorLevel[] levels, bool undead = false, bool spellOnly = false,
        int chillEffectiveness = -40) where T : BaseCreature
    {
        var family = typeof(T).Name;
        var traits = new CreatureTraits(family, Undead: undead, Demon: false, LeavesCorpse: true, Size: size,
            DrainEffectiveness: drainEffectiveness, ChillEffectiveness: chillEffectiveness, BlockChance: blockChance);
        var profile = new DungeonProfile(id, family, name, spellOnly ? MonsterArchetype.Caster : MonsterArchetype.Melee,
            reference, minimumLevel, minimumLevel + levels.Length - 1, body, sound, resistances) { UoAbilities = abilities };
        return new(profile, typeof(T), weight, traits, levels);
    }
}
