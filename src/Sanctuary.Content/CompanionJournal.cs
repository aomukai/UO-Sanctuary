// SPDX-License-Identifier: GPL-3.0-or-later
using Server;
using Server.Mobiles;

namespace Sanctuary;

internal static class CompanionJournal
{
    private const StoryDiscoveries Meetings = StoryDiscoveries.MetMerydwen | StoryDiscoveries.MetWolfgang
        | StoryDiscoveries.MetCeleste | StoryDiscoveries.MetNightwind;

    internal static StoryDiscoveries Meeting(Mobile companion) => companion switch
    {
        Nightwind => StoryDiscoveries.MetNightwind,
        Merydwen => StoryDiscoveries.MetMerydwen,
        Wolfgang => StoryDiscoveries.MetWolfgang,
        Celeste => StoryDiscoveries.MetCeleste,
        _ => StoryDiscoveries.None
    };

    internal static void RestoreMeetings(PlayerMobile player)
    {
        var profiles = ClassCreation.Profiles;
        var known = profiles.Discoveries(player.Serial);
        if ((known & Meetings) == Meetings)
            return;

        // The old saves did not record the first conversation. Restore it from evidence of a later meeting.
        var met = StoryDiscoveries.None;
        if (MerydwenQuest.Stage(player) != MerydwenStage.None)
            met |= StoryDiscoveries.MetMerydwen;
        if (profiles.WolfgangOpenedUp(player.Serial))
            met |= StoryDiscoveries.MetWolfgang;
        if ((known & StoryJournal.CelesteMilestones) != 0)
            met |= StoryDiscoveries.MetCeleste;
        if (YewStory.Has(player, YewProgress.ReturnedRing))
            met |= StoryDiscoveries.MetNightwind;

        foreach (var (serial, contract) in MercenaryCare.States)
            if (contract.Owner == player.Serial && World.FindMobile(serial) is { Deleted: false } companion)
                met |= Meeting(companion);

        profiles.Discover(player.Serial, met);
    }
}
