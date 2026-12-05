// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class SwampLizardLootChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(SwampLizardLootChecks));
    private static readonly Point3D _point = new(5680, 1100, 0);

    public static void Configure() => ConsoleInputHandler.RegisterCommand(
        "swamp-lizard-loot-check", "Verify swamp lizardman corpse loot resolves without crashing",
        _ => Core.LoopContext.Post(() =>
        {
            try
            {
                Check();
                Log.Information("swamp-lizard-loot-check: passed");
            }
            catch (Exception error)
            {
                Log.Error(error, "swamp-lizard-loot-check: failed");
            }
        }));

    private static void Check()
    {
        var player = new PlayerMobile { Body = 0x190, Player = true, Name = "SwampLizardLootCheck" };
        player.AddItem(new Backpack());
        ClassCreation.Profiles.Assign(player, DiabloClass.Necromancer);
        ClassCreation.Profiles.AdvanceLevel(player, 99);
        FixtureSpace.Place(player, _point, Map.Trammel);
        try
        {
            foreach (string id in new[] { SwampLizardEncounter.Warrior, SwampLizardEncounter.Hunter,
                SwampLizardEncounter.Slingshot, SwampLizardEncounter.Medic })
            {
                var lizard = new SwampLizardEncounter(id);
                lizard.MoveToWorld(player.Location, Map.Trammel);
                lizard.AIObject?.AITimer.Stop();
                lizard.LastKiller = player;
                var corpse = new Corpse(lizard, new List<Item>());
                corpse.MoveToWorld(player.Location, Map.Trammel);
                corpse.Aggressors.Add(player);
                // This is the death-time path that crashed while resolving the lizardman treasure root.
                RewardLife.Process(lizard, corpse, new Random(42));
                if (!corpse.SanctuaryNoRewards)
                { throw new InvalidOperationException("Reward claim was not set for " + id); }
                lizard.Delete();
                corpse.Delete();
            }
        }
        finally
        {
            player.Delete();
        }
    }
}