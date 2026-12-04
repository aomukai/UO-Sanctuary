// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using ModernUO.Serialization;
using Server;
using Server.Engines.Spawners;

namespace Sanctuary;

[SerializationGenerator(0)]
public sealed partial class CitadelLow : Spawner
{
    [Constructible]
    public CitadelLow() : base(1, TimeSpan.FromSeconds(75), TimeSpan.FromMinutes(2))
    {
        Name = nameof(CitadelLow);
        HomeRange = 0;
        WalkingRange = 4;
        SpawnLocationIsHome = true;
        foreach (var profile in RoninLowEncounter.CitadelSpecies)
            AddEntry(nameof(RoninLowEncounter), probability: 20, dotimer: false, parameters: profile.Id);
    }
}

[SerializationGenerator(0)]
public sealed partial class CitadelHigh : Spawner
{
    [Constructible]
    public CitadelHigh() : base(1, TimeSpan.FromSeconds(75), TimeSpan.FromMinutes(2))
    {
        Name = nameof(CitadelHigh);
        HomeRange = 0;
        WalkingRange = 4;
        SpawnLocationIsHome = true;
        foreach (var (profile, weight) in RoninHighEncounter.CitadelSpecies)
            AddEntry(nameof(RoninHighEncounter), probability: weight, dotimer: false, parameters: profile.Id);
    }
}

internal static class CitadelRonin
{
    private const string CitadelPrefix = "citadel-", RoninPrefix = "ronin-";

    internal static bool Includes(string id) => id.StartsWith(CitadelPrefix, StringComparison.Ordinal);
    internal static string OriginalRole(string id) => Includes(id) ? RoninPrefix + id[CitadelPrefix.Length..] : id;

    internal static DungeonProfile Profile(DungeonProfile source) => HellProfile(source, CitadelPrefix + source.Id[RoninPrefix.Length..]);

    internal static DungeonProfile HellProfile(DungeonProfile source, string id) => source with
    {
        Id = id,
        MinimumLevel = source.MinimumLevel + 10,
        MaximumLevel = source.MaximumLevel + 10,
        Resistances = source.Family == "Oni" ? new(55, 0, 50, 100, 50, 0) : new(45, 0, 25, 100, 130, 25),
    };

    // Baked single-player Hell values for the Citadel's and Dojo's shared cr_lancer5 counterpart, and the Citadel Oni.
    private static readonly (int Life, int Defense, int Rating, int Min, int Max, int Experience)[] _low =
    [
        (5654, 1385, 4186, 55, 110, 30809), (5786, 1401, 4239, 55, 110, 31964),
        (5919, 1418, 4292, 56, 113, 33119), (6051, 1434, 4345, 56, 113, 34274),
        (6183, 1451, 4398, 57, 115, 35429), (6315, 1468, 4452, 59, 118, 36584),
        (6448, 1484, 4505, 59, 118, 37740),
        (6580, 1501, 4558, 60, 120, 38895), (6712, 1518, 4611, 60, 120, 40050),
        (6844, 1535, 4664, 61, 122, 41205),
    ];
    private static readonly (int Life, int Defense, int Rating, int Min, int Max, int Experience)[] _high =
    [
        (7241, 1585, 4824, 63, 127, 44670), (7373, 1601, 4877, 63, 127, 45826),
        (7506, 1618, 4930, 65, 130, 46981), (7638, 1635, 4984, 66, 132, 48136),
        (7770, 1652, 5037, 66, 132, 49291), (7902, 1669, 5090, 67, 135, 50446),
        (8035, 1685, 5143, 67, 135, 51601), (8167, 1702, 5196, 68, 136, 52756),
        (8299, 1719, 5250, 69, 139, 53912), (8431, 1735, 5303, 69, 139, 55067),
        (8564, 1752, 5356, 70, 141, 56222),
    ];
    private static readonly (int Life, int Defense, int Rating, int Min, int Max, int Experience)[] _oni =
    [
        (14865, 1391, 3957, 91, 142, 75387), (15118, 1405, 3999, 93, 145, 77153),
        (15371, 1419, 4041, 93, 145, 78920),
    ];
    internal static (int Min, int Max, int Rating)[] OniSecondAttack { get; } =
    [
        (122, 158, 3598), (124, 161, 3636), (124, 161, 3674),
    ];

    internal static MonsterLevel Basis(MonsterLevel basis, DungeonProfile profile)
    {
        var (life, defense, rating, min, max, xp) = profile.Family == "Oni" ? _oni[basis.Level - 90]
            : basis.Level >= 86 ? _high[basis.Level - 86] : _low[basis.Level - 74];
        return basis with
        {
            SourceBand = nameof(MonsterDifficulty.Hell), Reference = profile.Reference,
            Life = new(life, life), Defense = new(defense, defense), AttackRating = new(rating, rating),
            MinDamage = min, MaxDamage = max, Experience = xp,
        };
    }
}
