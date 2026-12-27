// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using Server;
using Server.Items;
using Server.Logging;

namespace Sanctuary.Integration;

public static class ShameCostumeChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(ShameCostumeChecks));
    private static string Manifest => Path.Join(Core.BaseDirectory, "shame-costume.txt");

    public static void Configure()
    {
        Register("shame-costume-check", false);
        Register("shame-costume-reload-check", true);
    }

    private static void Register(string name, bool reload) =>
        ConsoleInputHandler.RegisterCommand(name, "Check Shame costume and player melee", _ => Core.LoopContext.Post(() =>
        {
            try
            {
                Check(reload);
                Log.Information("{Name}: passed", name);
            }
            catch (Exception error)
            {
                Log.Error(error, "{Name}: failed", name);
            }
        }));

    private static void Check(bool reload)
    {
        var owner = ChargedStrikeChecks.Fresh();
        try
        {
            FixtureSpace.Corridor(owner, 6400, 20);
            ChargedStrikeChecks.Equip(owner, new Spear());
            if (!reload)
            {
                var legacy = new ShameEncounter(ShameRole.Pirate);
                foreach (var item in legacy.Items.OfType<BaseClothing>())
                    item.Movable = true;
                legacy.Internalize();
                File.WriteAllText(Manifest, legacy.Serial.Value.ToString());
            }

            foreach (var role in new[] { ShameRole.Pirate, ShameRole.Tidesinger, ShameRole.Stormcaller, ShameRole.Corsair })
            {
                var target = reload && role == ShameRole.Pirate
                    ? (ShameEncounter)World.FindMobile((Serial)uint.Parse(File.ReadAllText(Manifest)))
                    : new ShameEncounter(role);
                try
                {
                    target.MoveToWorld(new Point3D(owner.X + 1, owner.Y, owner.Z), owner.Map);
                    if (target.Items.OfType<BaseClothing>().Count(i => !i.Movable) < 4)
                        throw new InvalidOperationException($"Missing fixed costume for {role}");
                    int before = target.Hits;
                    var prepared = PlayerWeaponContact.PrepareOrdinary(owner, target, 0, 0, () => true, () => 0,
                        PlayerBasicContact.ElementRoll, PlayerBasicContact.PhysicalRoll, PlayerBasicContact.PoisonRoll,
                        PlayerBasicContact.Effects, true) with { AttemptScoped = true, RangeCheck = bonus => bonus == 1 };
                    PlayerWeaponContact.Release(owner, target, prepared, TimedEffects.Now, true);
                    if (target.Hits >= before)
                        throw new InvalidOperationException($"No melee damage to {role}");
                    Log.Information("Shame {Role} hits {Before} to {After}", role, before, target.Hits);
                }
                finally { target.Delete(); }
            }
        }
        finally { owner.Delete(); }
    }
}
