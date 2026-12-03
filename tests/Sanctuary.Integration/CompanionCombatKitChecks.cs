// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class CompanionCombatKitChecks
{
    private const string Command = "companion-combat-kits-check";
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(CompanionCombatKitChecks));

    public static void Configure() => ConsoleInputHandler.RegisterCommand(Command, "Exercise companion combat kits",
        _ => Core.LoopContext.Post(() => Step(Check().GetEnumerator())));

    private static void Step(IEnumerator<TimeSpan> checks)
    {
        try
        {
            if (checks.MoveNext()) Timer.DelayCall(checks.Current, () => Step(checks));
            else { checks.Dispose(); Log.Information("{Command}: passed", Command); }
        }
        catch (Exception e) { checks.Dispose(); Log.Error(e, "{Command}: failed", Command); }
    }

    private static void Require(bool pass, string why)
    {
        if (!pass) throw new InvalidOperationException(why);
    }

    private static IEnumerable<TimeSpan> Check()
    {
        var owner = ClassSkillChecks.Player(DiabloClass.Druid);
        FixtureSpace.Corridor(owner, 6000, 10);
        var ronin = new Fujimoto();
        var guard = new Wolfgang { Recruited = true, ControlSlots = 0 };
        var scout = new Nightwind { ControlSlots = 0 };
        var target = new HythlothEncounter(HythlothRole.RoyalSoldier);
        var second = new Ogre();
        void Place(BaseCreature creature, int x, int y = 0)
        {
            creature.MoveToWorld(new(owner.X + x, owner.Y + y, owner.Z), owner.Map);
            creature.CantWalk = true;
            creature.NextCombatTime = Core.TickCount + 60000;
            creature.AIObject?.AITimer.Stop();
        }
        void Join(BaseCreature who)
        {
            Require(who.SetControlMaster(owner) && MercenaryCare.Register(owner, who, 99), "Cannot register " + who.Name);
            Place(who, 1);
        }
        TimeSpan After(TimeSpan swing) => swing + TimeSpan.FromMilliseconds(90);
        try
        {
            Join(ronin);
            Place(target, 2);
            Place(second, 1, 1);
            target.SetHits(20000);
            second.SetHits(10000);
            target.Hits = target.HitsMax;
            second.Hits = second.HitsMax;
            second.Combatant = ronin;
            ronin.Combatant = target;
            var sword = (BaseSword)ronin.Weapon;
            var rows = CompanionCharacterStats.Skills(ronin, 99);
            Require(rows.Length == 6 && rows.Select(r => r.Ability).Distinct().Count() == 6 && sword is NoDachi
                && ronin.ParryChance == rows[0].First && ronin.ParryChance > 0, "Two-handed parry or six Bushido rows missing");
            bool Hits(bool projectile) => ClassStats.CheckHit(target, ronin, 0, () => 0, projectile, guaranteed: true) == true;
            Require(Hits(true) && !Hits(false), "Parry must stop melee hits and allow projectiles");
            using (new CombatRandom())
            {
                yield return TimeSpan.FromMilliseconds(160);
                Require(target.Hits < target.HitsMax, "Counter Attack failed to riposte");
                SkillHealth.SetBalance256(ronin, SkillHealth.Maximum256(ronin) / 2);
                int wounded = ronin.Hits;
                ronin.OnThink();
                int healed = ronin.Hits;
                Require(healed > wounded && !Hits(false) && ronin.Hits > healed, "Confidence regeneration or parry healing missing");

                int tenPercent = SkillHealth.Maximum256(target) / 10;
                SkillHealth.SetBalance256(target, tenPercent);
                int otherLife = second.Hits;
                yield return After(ronin.BeginMelee(target));
                Require(target.Alive && target.Hits > 0 && SkillHealth.Balance256(target) < tenPercent && ronin.ExecutionAttackRate == 0,
                    "Exactly ten percent life should receive a normal swing");
                Require(second.Hits < otherLife && ronin.Combatant == target, "Momentum Strike missed its second opponent or switched targets");
                var before = CompanionBuild.Timing(ronin, DiabloClass.Barbarian, CombatAbility.BasicAttack, sword);
                SkillHealth.SetBalance256(target, tenPercent - 1);
                var finisher = ronin.BeginMelee(target);
                yield return After(finisher);
                Require((target.Deleted || !target.Alive) && ronin.ExecutionAttackRate == 25 &&
                    CompanionBuild.Timing(ronin, DiabloClass.Barbarian, CombatAbility.BasicAttack, sword).DurationMs < before.DurationMs,
                    $"Execution at {tenPercent - 1}/256: target life {target.Hits}, alive {target.Alive}, deleted {target.Deleted}, haste {ronin.ExecutionAttackRate}, swing {finisher}, target selected {ronin.Combatant == target}, recovery {CreatureHitRecovery.Remaining(ronin)}, before {before}, after {CompanionBuild.Timing(ronin, DiabloClass.Barbarian, CombatAbility.BasicAttack, sword)}");
                if (ronin.Backpack == null) ronin.AddItem(new Backpack());
                ronin.Backpack.DropItem(sword);
                Require(ronin.ParryChance == 0, "Swordless ronin retained parry");
                var single = new Katana();
                ronin.Backpack.DropItem(single);
                Require(!ronin.EquipItem(single) && single.Parent == ronin.Backpack, "A single katana equipped as a two-hander");
                var pair = new Daisho();
                ronin.Backpack.DropItem(pair);
                Require(ronin.EquipItem(pair) && ronin.Weapon == pair && ronin.ParryChance == rows[0].First,
                    "Daisho did not occupy both hands and activate Sword Parry");
            }
            Require(MercenaryCare.Retire(owner, ronin), "Could not retire fixture");
            ronin.Delete();
            second.Delete();

            Join(guard);
            guard.PrepareForDuty();
            var foe = new HythlothEncounter(HythlothRole.RoyalSoldier);
            try
            {
                Place(foe, 2);
                foe.SetHits(20000);
                foe.Hits = foe.HitsMax;
                guard.Combatant = foe;
                using var rolls = new CombatRandom();
                yield return After(guard.BeginMelee(foe));
                Require(CombatStuns.Remaining(foe) > 0, "Wolfgang failed to stun with his sword");
                int defense = guard.DefenseBonus;
                var swing = guard.BeginMelee(foe);
                Require(guard.Concentrating && guard.DefenseBonus > defense, "Concentrate did not raise defense during the swing");
                CreatureHitRecovery.Apply(guard, foe, guard.HitsMax / 2);
                int life = foe.Hits;
                Require(CreatureHitRecovery.Remaining(guard) == 0, "Ordinary damage interrupted Concentrate");
                yield return After(swing);
                Require(foe.Hits < life && !guard.Concentrating && guard.DefenseBonus == defense,
                    $"Concentrate: foe {life} -> {foe.Hits}, stance {guard.Concentrating}, defense {defense} -> {guard.DefenseBonus}, target {guard.Combatant == foe}, range {guard.InRange(foe, 1)}, recovery {CreatureHitRecovery.Remaining(guard)}, swing {swing}");
            }
            finally { foe.Delete(); }
            Require(MercenaryCare.Retire(owner, guard), "Could not retire fixture");
            guard.Delete();

            Join(scout);
            var dummy = new Ogre();
            try
            {
                Place(dummy, 4);
                dummy.SetHits(20000);
                dummy.Hits = dummy.HitsMax;
                scout.Combatant = dummy;
                var bow = (BaseRanged)scout.Weapon;
                int maximum = SkillHealth.Balance256(dummy);
                using (new CombatRandom(0.99))
                    yield return After(scout.BeginShot(dummy, bow));
                int normal = maximum - SkillHealth.Balance256(dummy);
                Require(normal > 0, "Nightwind failed to land Guided Arrow");
                yield return TimeSpan.FromMilliseconds(3300);
                SkillHealth.SetBalance256(dummy, maximum);
                using (new CombatRandom(0))
                    yield return After(scout.BeginShot(dummy, bow));
                int critical = maximum - SkillHealth.Balance256(dummy);
                Require(Math.Abs(critical - 2 * normal) <= 2, $"Nightwind damage differed from double: {normal} / {critical}");
            }
            finally { dummy.Delete(); }
        }
        finally
        {
            foreach (var mobile in new Mobile[] { second, target, scout, guard, ronin, owner })
                if (!mobile.Deleted) mobile.Delete();
        }
    }
}
