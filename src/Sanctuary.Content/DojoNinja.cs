// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using ModernUO.Serialization;
using Server;
using Server.Engines.Spawners;

namespace Sanctuary;

[SerializationGenerator(0)]
public sealed partial class DojoLow : Spawner
{
    [Constructible]
    public DojoLow() : base(1, TimeSpan.FromSeconds(75), TimeSpan.FromMinutes(2))
    {
        Name = nameof(DojoLow);
        HomeRange = 0;
        WalkingRange = 4;
        SpawnLocationIsHome = true;
        foreach (var profile in NinjaLowEncounter.DojoSpecies)
            AddEntry(nameof(NinjaLowEncounter), probability: 20, dotimer: false, parameters: profile.Id);
    }
}

[SerializationGenerator(0)]
public sealed partial class DojoHigh : Spawner
{
    [Constructible]
    public DojoHigh() : base(1, TimeSpan.FromSeconds(75), TimeSpan.FromMinutes(2))
    {
        Name = nameof(DojoHigh);
        HomeRange = 0;
        WalkingRange = 4;
        SpawnLocationIsHome = true;
        foreach (var profile in NinjaHighEncounter.DojoSpecies)
            AddEntry(nameof(NinjaHighEncounter), probability: 20, dotimer: false, parameters: profile.Id);
    }
}

internal static class DojoNinja
{
    private const string DojoPrefix = "dojo-", NinjaPrefix = "ninja-";

    internal static bool Includes(string id) => id.StartsWith(DojoPrefix, StringComparison.Ordinal);
    internal static string OriginalRole(string id) => Includes(id) ? NinjaPrefix + id[DojoPrefix.Length..] : id;
    internal static DungeonProfile Profile(DungeonProfile source) =>
        CitadelRonin.HellProfile(source, DojoPrefix + source.Id[NinjaPrefix.Length..]);
}
