// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

// The Iron Reed daimyo is a citadel boss whose Damage override only layers the
// reveal; CommitDamage and OnBeforeDeath still run. Ordered player melee must
// reach it: the recipient guards admit the plain path once the encounter return
// traits are configured on the profile.
public static class CitadelDaimyoHarmChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(CitadelDaimyoHarmChecks));

    public static void Configure() => ConsoleInputHandler.RegisterCommand("citadel-daimyo-harm-check", "Ordered melee reaches the Iron Reed daimyo probe", _ => Core.LoopContext.Post(() =>
    {
        try
        {
            Check();
            Log.Information("{Name}: passed", "citadel-daimyo-harm-check");
        }
        catch (Exception error)
        {
            Log.Error(error, "{Name}: failed", "citadel-daimyo-harm-check");
        }
    }));

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void Check()
    {
        var owner = ChargedStrikeChecks.Fresh();
        var lord = new CitadelDaimyo();
        try
        {
            FixtureSpace.Corridor(owner, 6400, 20);
            lord.MoveToWorld(new Point3D(owner.X + 1, owner.Y, owner.Z), owner.Map);

            // Both guards refused the recipient before the fix; they must admit it now.
            PreparedMonsterNativeDamage.RequireIncoming(owner, lord);
            NativeMonsterReturn.Metadata(lord);

            ChargedStrikeChecks.Equip(owner, new Spear());

            Require(PlayerBasicContact.Handles(owner, lord), "Handles refused the equipped melee producer");
            int before = lord.Hits;
            var savedRoll = PlayerBasicContact.HitRoll;
            PlayerBasicContact.HitRoll = () => 0.0;
            try
            {
                var prepared = PlayerWeaponContact.PrepareOrdinary(owner, lord, 0, 0, () => true, PlayerBasicContact.HitRoll,
                    PlayerBasicContact.ElementRoll, PlayerBasicContact.PhysicalRoll, PlayerBasicContact.PoisonRoll,
                    PlayerBasicContact.Effects, true) with { AttemptScoped = true, RangeCheck = bonus => bonus == 1 };
                var result = PlayerWeaponContact.Release(owner, lord, prepared, TimedEffects.Now, true);
                Require(result.Commit != null && (result.Packet.ResultFlags & 1) != 0,
                    $"Swing did not land: flags={result.Packet.ResultFlags} commitNull={result.Commit == null}");
            }
            finally
            {
                PlayerBasicContact.HitRoll = savedRoll;
            }

            // The profile keeps fire and lightning immune; physical must stay harmable.
            int physical = CreatureProfiles.For(lord).Resistances.Physical ?? lord.PhysicalResistance;
            if (physical < 100)
            {
                Require(lord.Hits < before, "Ordered melee dealt no damage to the daimyo");
            }
        }
        finally
        {
            lord.Delete();
            owner.Delete();
        }
    }
}