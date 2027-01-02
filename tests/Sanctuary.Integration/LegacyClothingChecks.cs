// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class LegacyClothingChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(LegacyClothingChecks));
    private static string Manifest => Path.Join(Core.BaseDirectory, "legacy-clothing.txt");

    public static void Configure()
    {
        Register("legacy-clothing-check", false);
        Register("legacy-clothing-reload-check", true);
    }

    private static void Register(string name, bool reload) =>
        ConsoleInputHandler.RegisterCommand(name, "Check encounter clothing is fixed for player melee", _ => Core.LoopContext.Post(() =>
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

    private static bool MovableConvertedWorn(BaseCreature creature) =>
        creature.Items.Any(i => i.Movable
            && i.Layer is not (Layer.Invalid or Layer.Backpack or Layer.Hair or Layer.FacialHair or Layer.Mount)
            && ClassGear.Converted(i));

    private static void Attack(PlayerMobile owner, BaseCreature target)
    {
        target.MoveToWorld(new Point3D(owner.X + 1, owner.Y, owner.Z), owner.Map);
        for (int attempt = 0; attempt < 5; attempt++)
        {
            // hitRoll () => 0 lands; the guard's NotSupportedException is the
            // clothing signal, not an HP drop (Daimyo resistance absorbs all).
            var prepared = PlayerWeaponContact.PrepareOrdinary(owner, target, 0, 0, () => true, () => 0,
                PlayerBasicContact.ElementRoll, PlayerBasicContact.PhysicalRoll, PlayerBasicContact.PoisonRoll,
                PlayerBasicContact.Effects, true) with { AttemptScoped = true, RangeCheck = bonus => bonus == 1 };
            var result = PlayerWeaponContact.Release(owner, target, prepared, TimedEffects.Now, true);
            if ((result.Packet.ResultFlags & 1) != 0)
                return;
        }
        throw new InvalidOperationException($"No successful melee hit on {target.GetType().Name} in 5 attempts");
    }

    private static void Check(bool reload)
    {
        var owner = ChargedStrikeChecks.Fresh();
        try
        {
            FixtureSpace.Corridor(owner, 6500, 20);
            ChargedStrikeChecks.Equip(owner, new Spear());
            if (!reload)
            {
                EncounterCreature[] factories =
                [
                    new NinjaLowEncounter(NinjaLowEncounter.Species[0].Id),
                    new NinjaHighEncounter(NinjaHighEncounter.Species[0].Id),
                    new RoninLowEncounter(RoninLowEncounter.Species[0].Id),
                    new RoninHighEncounter(RoninHighEncounter.Species[0].Profile.Id),
                    new CitadelDaimyo(),
                    new FoxPactEncounter(FoxPactEncounter.Incubus),
                    new YewVampire(),
                ];
                var saved = new System.Collections.Generic.List<uint>();
                foreach (var target in factories)
                {
                    bool savedInstance = false;
                    try
                    {
                        if (MovableConvertedWorn(target))
                            throw new InvalidOperationException($"Fresh spawn has movable converted gear: {target.GetType().Name}");
                        if (target is CitadelDaimyo)
                            Attack(owner, target);
                        target.MoveToWorld(new Point3D(owner.X + 1, owner.Y, owner.Z), owner.Map);
                        foreach (var item in target.Items)
                            item.Movable = true;
                        target.Internalize();
                        savedInstance = true;
                        saved.Add(target.Serial.Value);
                    }
                    finally { if (!savedInstance) target.Delete(); }
                }
                var control = new ShameEncounter(ShameRole.Pirate);
                try { Attack(owner, control); } finally { control.Delete(); }
                File.WriteAllText(Manifest, string.Join(",", saved));
            }
            else
            {
                foreach (var serial in File.ReadAllText(Manifest).Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    var target = World.FindMobile((Serial)uint.Parse(serial)) as BaseCreature
                        ?? throw new InvalidOperationException($"Reload lost internalized target {serial}");
                    try
                    {
                        if (MovableConvertedWorn(target))
                            throw new InvalidOperationException($"Reload left movable converted gear: {target.GetType().Name}");
                        if (target is CitadelDaimyo)
                            Attack(owner, target);
                    }
                    finally { target.Delete(); }
                }
            }
        }
        finally { owner.Delete(); }
    }
}
