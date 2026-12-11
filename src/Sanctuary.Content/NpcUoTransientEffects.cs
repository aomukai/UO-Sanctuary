// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Mobiles;

namespace Sanctuary;

// Mobile.Hidden and native clones are saved by the engine. Interrupted casts
// and their short-lived summons do not carry across a server restart.
public sealed class NpcUoTransientEffects : GenericPersistence
{
    private static readonly HashSet<Serial> _hidden = [];
    private static readonly HashSet<Serial> _images = [];

    public NpcUoTransientEffects() : base("SanctuaryNpcUoTransientEffects", 266) { }
    public static void Configure()
    {
        _ = new NpcUoTransientEffects();
        Mobile.StealthTracked = IsStealthTracked;
    }

    // Combat models keep tracking registered stealth: hidden NPCs stay valid targets
    // (visibility, control orders, threat model) while the damage layer refuses harm
    // until they reveal.
    internal static bool IsStealthTracked(Mobile m) => m is BaseCreature { Deleted: false } && _hidden.Contains(m.Serial);
    internal static void Hide(BaseCreature creature) => _hidden.Add(creature.Serial);
    internal static bool Reveal(BaseCreature creature) => _hidden.Remove(creature.Serial);
    internal static void Track(Clone image) => _images.Add(image.Serial);
    internal static void Forget(Clone image) => _images.Remove(image.Serial);

    public override void Serialize(IGenericWriter writer)
    {
        writer.Write(0);
        WriteActors(writer, _hidden);
        WriteActors(writer, _images);
    }

    private static void WriteActors(IGenericWriter writer, HashSet<Serial> actors)
    {
        var live = actors.Where(serial => World.FindMobile(serial) is { Deleted: false }).ToArray();
        writer.Write(live.Length);
        foreach (var serial in live)
            writer.Write(serial.Value);
    }

    public override void Deserialize(IGenericReader reader)
    {
        if (reader.ReadInt() != 0)
            throw new InvalidOperationException("Unknown NPC ability transient state version.");
        ReadActors(reader, _hidden);
        ReadActors(reader, _images);
    }

    private static void ReadActors(IGenericReader reader, HashSet<Serial> actors)
    {
        actors.Clear();
        int count = reader.ReadInt();
        if (count is < 0 or > 100000)
            throw new InvalidOperationException("Invalid NPC ability transient actor count.");
        for (int i = 0; i < count; i++)
            actors.Add((Serial)reader.ReadUInt());
    }

    public override void PostDeserialize()
    {
        foreach (var serial in _hidden)
            if (World.FindMobile(serial) is BaseCreature creature)
            {
                creature.AllowedStealthSteps = 0;
                creature.RevealingAction();
            }
        foreach (var serial in _images)
            if (World.FindMobile(serial) is Clone image)
                image.Delete();
        _hidden.Clear();
        _images.Clear();
    }
}
