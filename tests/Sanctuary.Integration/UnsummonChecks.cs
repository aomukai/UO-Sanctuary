// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server;
using Server.Engines.Harvest;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
using Server.Targets;

namespace Sanctuary.Integration;

public static class UnsummonChecks
{
    private static readonly ILogger _logger = LogFactory.GetLogger(typeof(UnsummonChecks));
    private static void Require(bool value, string why) => ImbuingChecks.Require(value, why);
    public static void Configure() => ConsoleInputHandler.RegisterCommand("unsummon-check", "Unsummon dismissal and gathering quick-slot fixtures", _ => Core.LoopContext.Post(() =>
    { try { Check(); _logger.Information("unsummon-check: passed"); } catch (Exception e) { _logger.Error(e, "unsummon-check: failed"); } }));

    private static bool Cast(PlayerMobile p, int slot, CombatAbility ability)
    {
        // Scenarios run back-to-back on one thread; clear the previous tool's action delay.
        p.NextActionTime = 0;
        return SkillBindings.QuickAvailable(p, ability) && SkillBindings.Instance.AssignQuick(p, slot, ability)
            && SkillBindingNetwork.Use(p, DiabloClass.Necromancer, slot, ability, Serial.Zero, p.Location);
    }

    private static void Check()
    {
        var p = AlliedOverlapChecks.Player();
        BaseCreature pet = null; Mobile enemy = null; Item pick = null; Item axe = null; Item chop = null;
        try
        {
            // Unsummon dismisses your own persistent minion and clears the cursor.
            Require(Cast(p, 0, SkillBindingProtocol.Unsummon) && p.Target != null, "Unsummon did not arm a dismissal cursor");
            pet = AlliedOverlapChecks.Pet(p, new Point3D(p.X + 1, p.Y, p.Z));
            p.Target.Invoke(p, pet);
            Require(pet.Deleted && p.Target == null, "The summon was not dismissed");

            // Anything that is not your persistent minion survives and the cursor clears.
            enemy = new GraveyardSkeleton { Frozen = true };
            enemy.MoveToWorld(new Point3D(p.X + 2, p.Y, p.Z), p.Map);
            Require(Cast(p, 0, SkillBindingProtocol.Unsummon) && p.Target != null, "Unsummon did not re-arm");
            p.Target.Invoke(p, enemy);
            Require(!enemy.Deleted && p.Target == null, "A non-summon was dismissed or the cursor stuck");

            // Mining refuses without a pick, then arms the harvest cursor with one.
            p.ClearTarget();
            Require(!Cast(p, 1, SkillBindingProtocol.Mining) && p.Target == null, "Mining proceeded without a mining pick");
            pick = new Pickaxe(); p.Backpack.DropItem(pick);
            Require(Cast(p, 1, SkillBindingProtocol.Mining) && p.Target is HarvestTarget && ((IUsesRemaining)pick).UsesRemaining == 50,
                "A mining pick did not arm the harvest cursor");

            // Lumberjacking refuses without an axe; a backpack axe carves and an equipped one chops.
            p.ClearTarget();
            Require(!Cast(p, 2, SkillBindingProtocol.Lumberjacking) && p.Target == null, "Lumberjacking proceeded without a hatchet");
            axe = new Hatchet(); p.Backpack.DropItem(axe);
            Require(Cast(p, 2, SkillBindingProtocol.Lumberjacking) && p.Target is BladedItemTarget,
                "A backpack hatchet did not arm a carving cursor");
            p.ClearTarget();
            chop = new Hatchet(); p.AddItem(chop);
            Require(Cast(p, 2, SkillBindingProtocol.Lumberjacking) && p.Target is HarvestTarget,
                "An equipped hatchet did not arm the chopping cursor");
        }
        finally
        {
            if (pet is { Deleted: false }) pet.Delete();
            if (enemy is { Deleted: false }) enemy.Delete();
            foreach (var item in new[] { pick, axe, chop }) if (item is { Deleted: false }) item.Delete();
            p.Delete();
        }
    }
}