// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Text.Json;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
namespace Sanctuary.Integration;

// Approved succubus hard-point milestones: Frostfire at 10 and spell
// penetration at 20, frozen at birth like the other summons.
public static class TaintedUpgradeChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(TaintedUpgradeChecks));
    private sealed record Saved(uint Owner, uint Body, int Rank);
    private static string Manifest => Path.Join(Core.BaseDirectory, "tainted-upgrades-fixtures.json");
    public static void Configure() { Register("tainted-upgrades-check", Check); Register("tainted-upgrades-reload-check", Reload); }
    private static void Register(string name, Action action) => ConsoleInputHandler.RegisterCommand(name, "Succubus Frostfire and spell-penetration hard-point milestones", _ => Core.LoopContext.Post(() =>
    { try { action(); Log.Information("{Name}: passed", name); } catch (Exception e) { Log.Error(e, "{Name}: failed", name); } }));
    private static void Require(bool value, string why) { if (!value) { throw new InvalidOperationException(why); } }
    private static PlayerMobile Owner(int rank, int column)
    {
        var p = new PlayerMobile { Name = "TaintedUpgradeFixture", Player = true, Body = 0x190 };
        p.AddItem(new Backpack()); ClassCreation.Profiles.Assign(p, DiabloClass.Warlock); ClassCreation.Profiles.AdvanceLevel(p, 47);
        ClassSkillChecks.Train(p, "warlock.summontainted", rank);
        FixtureSpace.Corridor(p, column, 24, 3680); NecromancerEffects.SetMana256(p, p.ManaMax * 256); return p;
    }
    // Deliver one qualified Fire Ball copy and pin the typed 256-unit damage.
    // The expectations repeat the pipeline's integer arithmetic: each half is
    // mitigated against its own element resistance at the effective value.
    private static void Hit(WarlockTaintedBody body, PlayerMobile p, int fireResistance, int coldResistance, int expectedFire, int expectedCold)
    {
        var target = FireBoltChecks.Target(p, 5);
        try
        {
            target.SetHits(10000); SkillHealth.SetBalance256(target, 10000 * 256);
            target.SetResistance(ResistanceType.Fire, fireResistance); target.SetResistance(ResistanceType.Cold, coldResistance);
            var packet = TaintedNpcSkills.FireBall(body.Prepared.Snapshot.Birth.Suppliers); int raw = packet.Minimum256;
            int before = SkillHealth.Balance256(target);
            var result = TaintedFireBallHit.DeliverQualified(body, target, packet, raw, false, TimedEffects.Now);
            Require(before - SkillHealth.Balance256(target) == expectedFire + expectedCold
                && result.Packet.Fire256 == expectedFire && result.Packet.Cold256 == expectedCold && result.Packet.Physical256 == 0,
                $"Tainted milestone damage: raw={raw},fire={fireResistance},cold={coldResistance},loss={before - SkillHealth.Balance256(target)},expectedFire={expectedFire},expectedCold={expectedCold},packet={JsonSerializer.Serialize(result.Packet)}");
        }
        finally { target.Delete(); }
    }
    private static void Check()
    {
        // Below 10 hard points the Fire Ball stays pure fire, and later owner
        // training cannot move the birth-frozen milestone.
        var low = Owner(9, 6650); var lowBody = WarlockTaintedBody.CreatePrepared(low, new(low.X + 1, low.Y, low.Z), TimedEffects.Now.AddDays(2));
        try
        {
            Require(TaintedUpgrades.HardRank(lowBody) == 9 && !TaintedUpgrades.Frostfire(lowBody) && TaintedUpgrades.FirePenetration(lowBody) == 0,
                "Rank 9 birth leaked Frostfire or spell penetration");
            var packet = TaintedNpcSkills.FireBall(lowBody.Prepared.Snapshot.Birth.Suppliers); int raw = packet.Minimum256;
            Hit(lowBody, low, 50, 50, raw * 50 / 100, 0);
            ClassSkillChecks.Train(low, "warlock.summontainted", 20);
            Require(TaintedUpgrades.HardRank(lowBody) == 9, "Owner training moved the birth-frozen hard points");
            Hit(lowBody, low, 50, 50, raw * 50 / 100, 0);
        }
        finally { lowBody.Delete(); low.Delete(); }

        // 10 hard points add half the Fire Ball damage as cold; 20 add fire
        // penetration on top - a quarter off the target's current fire
        // resistance, so immunity falls to 75 and zero gains no bonus.
        var high = Owner(20, 6660); var highBody = WarlockTaintedBody.CreatePrepared(high, new(high.X + 1, high.Y, high.Z), TimedEffects.Now.AddDays(2));
        try
        {
            Require(TaintedUpgrades.HardRank(highBody) == 20 && TaintedUpgrades.Frostfire(highBody) && TaintedUpgrades.FirePenetration(highBody) == 25,
                "Rank 20 birth lost Frostfire or spell penetration");
            var packet = TaintedNpcSkills.FireBall(highBody.Prepared.Snapshot.Birth.Suppliers); int raw = packet.Minimum256; int cold = raw / 2;
            // fire 50 -> effective 37; 75 -> 56; immunity 100 -> 75; 0 -> 0.
            Hit(highBody, high, 50, 50, raw * 63 / 100, cold * 50 / 100);
            Hit(highBody, high, 75, 100, raw * 44 / 100, 0);
            Hit(highBody, high, 100, 100, raw * 25 / 100, 0);
            Hit(highBody, high, 0, 100, raw, 0);
        }
        finally { highBody.Delete(); high.Delete(); }

        // Historical actors without a birth snapshot keep the legacy rule: the
        // owner's current rank applies until the succubus is resummoned.
        var legacy = Owner(9, 6670); var legacyBody = WarlockTaintedBody.CreatePrepared(legacy, new(legacy.X + 1, legacy.Y, legacy.Z), TimedEffects.Now.AddDays(2));
        try
        {
            SummonUpgradeSnapshots.Forget(legacyBody);
            ClassSkillChecks.Train(legacy, "warlock.summontainted", 15);
            Require(TaintedUpgrades.HardRank(legacyBody) == 15 && TaintedUpgrades.Frostfire(legacyBody) && TaintedUpgrades.FirePenetration(legacyBody) == 0,
                "Legacy fallback ignored the owner's current rank");
            var packet = TaintedNpcSkills.FireBall(legacyBody.Prepared.Snapshot.Birth.Suppliers); int raw = packet.Minimum256; int cold = raw / 2;
            Hit(legacyBody, legacy, 50, 50, raw * 50 / 100, cold * 50 / 100);
        }
        finally { legacyBody.Delete(); legacy.Delete(); }

        // Both milestone tiers persist with their owners for the reload check.
        var retained = new Saved[2];
        for (int i = 0; i < 2; i++)
        {
            int rank = i == 0 ? 10 : 20;
            var p = Owner(rank, 6680 + i * 10); var body = WarlockTaintedBody.CreatePrepared(p, new(p.X + 1, p.Y, p.Z), TimedEffects.Now.AddDays(2));
            retained[i] = new(p.Serial.Value, body.Serial.Value, rank);
        }
        File.WriteAllText(Manifest, JsonSerializer.Serialize(retained));
    }
    private static void Reload()
    {
        foreach (var saved in JsonSerializer.Deserialize<Saved[]>(File.ReadAllText(Manifest)))
        {
            var p = World.FindMobile((Serial)saved.Owner) as PlayerMobile; var body = World.FindMobile((Serial)saved.Body) as WarlockTaintedBody;
            Require(p != null && body != null && body.ControlMaster == p, "Reloaded succubus lost its owner");
            Require(TaintedUpgrades.HardRank(body) == saved.Rank
                && TaintedUpgrades.Frostfire(body) == (saved.Rank >= 10) && TaintedUpgrades.FirePenetration(body) == (saved.Rank >= 20 ? 25 : 0)
                && ClassCreation.Profiles.GetRank(p.Serial, "warlock.summontainted") == saved.Rank,
                $"Reloaded succubus lost its frozen hard points or milestones: rank={saved.Rank}");
        }
    }
}