// SPDX-License-Identifier: GPL-3.0-or-later
using System.Buffers;
using Server;
using Server.Items;
using Server.Network;

namespace Sanctuary;

internal static class SkeletonAppearancePackets
{
    public static void Configure()
    {
        CorpseRecoveryHooks.SmallBody = owner => owner is DestardEncounter { Role: DestardRole.CorruptedHatchling };
        CorpseRecoveryHooks.SendAppearance = (corpse, state) =>
        {
            if (HasSmallCorpse(corpse))
                Send(state, corpse.Serial, SkeletonAppearance.SmallCorpse);
        };
    }

    internal static bool HasSmallCorpse(Corpse corpse) => corpse.ItemID == 0x2006 && (corpse.SanctuarySmallBody
        || corpse.Owner is DestardEncounter { Role: DestardRole.CorruptedHatchling }
        // Older corpses may already have lost their original mobile on load.
        || corpse.Owner == null && corpse.OwnerWasBaseCreature && corpse.Amount == DestardEncounter.HatchlingBody
            && corpse.Name is DestardEncounter.HatchlingName or (DestardEncounter.HatchlingName + " (" + EncounterProfiles.ParagonLabel + ")"));

    internal static void Send(NetState state, Serial actor, SkeletonAppearance appearance)
    {
        var packet = new SpanWriter(stackalloc byte[SkeletonAppearanceProtocol.Length]);
        packet.Write((byte)0xBF);
        packet.Write((ushort)SkeletonAppearanceProtocol.Length);
        packet.Write(SkeletonAppearanceProtocol.SubCommand);
        packet.Write(SkeletonAppearanceProtocol.Version);
        packet.Write(actor.Value);
        packet.Write((byte)appearance);
        state.Send(packet.Span);
    }
}
