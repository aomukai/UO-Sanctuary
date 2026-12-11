// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

/// <summary>
/// Throwaway diagnostic probe (not a permanent check): measures, per mob family,
/// whether the player-facing hostility predicate accepts the mob and whether the
/// Nightwind species companion engages it. The pet/minion engagement gate shares
/// ClassCombat.IsHostile as its only family-dependent clause, so this locates the
/// boundary of the "pets will not attack roninlow" defect.
/// Coverage now spans the humanoid-hostility sweep (#37 convention): hostile humanoids are asserted
/// harmable and engaged, while beetles, the disguised kitsune and the gated vampire pin the opt-outs.
/// </summary>
public static class RoninHostilityChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(RoninHostilityChecks));

    public static void Configure() => ConsoleInputHandler.RegisterCommand("ronin-hostility-check", "Per-family hostility and companion engagement probe", _ => Core.LoopContext.Post(() =>
    {
        try
        {
            Check();
            Log.Information("{Name}: passed", "ronin-hostility-check");
        }
        catch (Exception error)
        {
            Log.Error(error, "{Name}: failed", "ronin-hostility-check");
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
        var owner = new PlayerMobile { Body = 0x190, Player = true, Name = "Hostility fixture" };
        BaseCreature companion = null;
        try
        {
            owner.AddItem(new Backpack());
            owner.Backpack.DropItem(new Gold(60000));
            ClassCreation.Profiles.Assign(owner, DiabloClass.Necromancer);
            FixtureSpace.Corridor(owner, 6300, 40);
            var origin = owner.Location;
            var map = owner.Map;
            companion = Merydwen.Hire(owner, out byte response);
            Require(companion != null, $"Could not hire the Nightwind species companion (response {response}).");
            companion.MoveToWorld(new Point3D(origin.X + 1, origin.Y, origin.Z), map);
            companion.AIObject.AITimer.Stop();

            Probe(owner, companion, "graveyard-skeleton", () => new GraveyardSkeleton { CantWalk = true, NoKillAwards = true });
            foreach (var id in new[] { "ronin-low-kensai", "ronin-low-yari", "ronin-low-kyuudouka", "ronin-low-monk", "ronin-low-ninja" })
            {
                Probe(owner, companion, id, () => new RoninLowEncounter(id));
            }
            Probe(owner, companion, YomotsuEncounter.Warrior, () => new YomotsuEncounter(YomotsuEncounter.Warrior));
            Probe(owner, companion, YomotsuEncounter.FireBeetle, () => new YomotsuEncounter(YomotsuEncounter.FireBeetle));
            // #37 convention applied to RoninHighEncounter: every species must be harmable and proactively engaged.
            foreach (var id in new[] { "ronin-high-kenshi", "ronin-high-naginata", "ronin-high-dokyuu",
                "ronin-high-kogashira", "ronin-high-kumigashira", "ronin-high-oni" })
            {
                var (hostile, initiates) = Probe(owner, companion, id, () => new RoninHighEncounter(id));
                Require(hostile, $"{id}: hostility predicate still refuses a merely hostile ronin");
                Require(initiates, $"{id}: companion did not proactively engage the hostile ronin");
            }
            // The Citadel spawn maps RoninHigh.Species through CitadelRonin.Profile; same class, Hell tier.
            var (citadelHostile, citadelInitiates) = Probe(owner, companion, "citadel-high-kenshi", () => new RoninHighEncounter("citadel-high-kenshi"));
            Require(citadelHostile && citadelInitiates, "citadel-high-kenshi: citadel ronin spawn is not hostility-clean");
            // Humanoid-hostility sweep: the derived base rule must flag every merely hostile humanoid
            // encounter (players AND pets engage proactively) without touching passive or gated forms.
            foreach (var id in new[] { YewEncounter.BlackCultist, YewEncounter.RedCultist })
            {
                var (hostile, initiates) = Probe(owner, companion, id, () => new YewEncounter(id));
                Require(hostile, $"{id}: hostility predicate still refuses a merely hostile humanoid cultist");
                Require(initiates, $"{id}: companion did not proactively engage the hostile cultist");
            }
            var (mageHostile, mageInitiates) = Probe(owner, companion, "hedge-evil-mage", () => new HedgeEncounter("hedge-evil-mage"));
            Require(mageHostile && mageInitiates, "hedge-evil-mage: humanoid hedge mage is not hostility-clean");
            // Grey/passive control: the derived rule must never flag non-humanoid or Aggressor beetles.
            var beetle = new YomotsuEncounter(YomotsuEncounter.FireBeetle);
            try
            {
                Require(!beetle.AlwaysMurderer, "yomotsu-fire-beetle: passive fire beetle was flagged (over-flagging)");
            }
            finally
            {
                beetle.Delete();
            }
            // Disguised story mobs follow #39 stealth semantics: un-harmable until revealed, harmable once hostile.
            var kitsune = new HiryuKitsune(HiryuEncounter.Kitsune);
            try
            {
                Require(!kitsune.AlwaysMurderer, "hiryu-kitsune: disguised kitsune must stay un-flagged (FightMode.None)");
                kitsune.FightMode = FightMode.Closest; // RevealTo's engagement flip; body stays 0x191 until ChangeForm.
                Require(kitsune.AlwaysMurderer, "hiryu-kitsune: revealed humanoid kitsune must derive harmable");
            }
            finally
            {
                kitsune.Delete();
            }
            // Story-gated duel NPC (#37): the opt-out keeps the derived rule off it outside its scene.
            var nightwind = new NightwindVampire();
            try
            {
                Require(!nightwind.AlwaysMurderer, "nightwind-vampire: story gate leaked - derived rule flagged a gated duel NPC");
            }
            finally
            {
                nightwind.Delete();
            }
            // Suspect families: human-bodied encounter mobs that may lack the AlwaysMurderer override.
            TryProbe(owner, companion, "ninja-low-spy", () => new NinjaLowEncounter("ninja-low-spy"));
            TryProbe(owner, companion, "ninja-high-machibuse", () => new NinjaHighEncounter(NinjaHighEncounter.Machibuse));
            TryProbe(owner, companion, "citadel-daimyo", () => new CitadelDaimyo());
            TryProbe(owner, companion, "foxpact-human-attendant", () => new FoxPactEncounter(FoxPactEncounter.HumanAttendant));
            TryProbe(owner, companion, "foxpact-elf-attendant", () => new FoxPactEncounter(FoxPactEncounter.ElfAttendant));
            TryProbe(owner, companion, "nightwind-vampire", () => new NightwindVampire());
            TryProbe(owner, companion, "dojo-fan-dancer", () => new FanDancerEncounter("dojo-fan-dancer"));
            TryProbe(owner, companion, "dojo-hinoenma", () => new FanDancerEncounter("dojo-hinoenma"));
            TryProbe(owner, companion, "west-orc-guard", () => new OrcFortEncounter("west-orc-guard"));
            TryProbe(owner, companion, "hiryu-adult", () => new HiryuEncounter("hiryu-adult"));
        }
        finally
        {
            if (companion != null)
            {
                MercenaryCare.States.Remove(companion.Serial);
                companion.Delete();
            }
            owner.Delete();
        }
    }

    private static (bool Hostile, bool Initiates) Probe(PlayerMobile owner, BaseCreature companion, string source, Func<BaseCreature> create)
    {
        var mob = create();
        try
        {
            mob.MoveToWorld(new Point3D(owner.X + 3, owner.Y, owner.Z), owner.Map);
            mob.AIObject.AITimer.Stop();

            bool hostile = ClassCombat.IsHostile(owner, mob);
            Log.Information("ronin-hostility-check: {Source} hostile={Hostile}{Refusal}", source, hostile,
                hostile ? "" : $" refusal={FirstRefusal(owner, mob)}");
            Log.Information("ronin-hostility-check: {Source} body={Body} type={Type} murder={Murderer} attackable={Attackable} innocent={Innocent} fight={Fight}",
                source, mob.Body, mob.Body.Type, mob.AlwaysMurderer, mob.AlwaysAttackable, mob.InitialInnocent, mob.FightMode);

            // Passive guard permission for the companion (null = no proactive engagement by design; false = blocked).
            bool? passive = MercenaryCare.GuardTarget(companion, mob);

            // Retaliation probe: the mob is already fighting the companion.
            mob.Combatant = companion;
            companion.Combatant = mob;
            bool? guardAfterCombat = MercenaryCare.GuardTarget(companion, mob);
            Log.Information("ronin-hostility-check: {Source} combat-state hook={Hook} says={Says} guard={Guard} order={Order}",
                source, ClassCombatHooks.GuardTarget != null,
                (ClassCombatHooks.GuardTarget?.Invoke(companion, mob)).ToString() ?? "null",
                guardAfterCombat?.ToString() ?? "null", companion.ControlOrder);
            companion.AIObject.NextMove = Core.TickCount;
            companion.AIObject.DoOrderGuard();
            bool retaliates = companion.Combatant == mob;

            // Proactive probe: combatants cleared — does the companion pick up the hostile mob on its own?
            companion.Combatant = null;
            mob.Combatant = null;
            companion.AIObject.NextMove = Core.TickCount;
            companion.AIObject.DoOrderGuard();
            bool initiates = companion.Combatant == mob;

            Log.Information("ronin-hostility-check: {Source} guard={Guard2} retaliation={Retaliation} initiates={Initiates}", source,
                passive?.ToString() ?? "null", retaliates, initiates);

            return (hostile, initiates);
        }
        finally
        {
            companion.Combatant = null;
            companion.FocusMob = null;
            mob.Combatant = null;
            mob.Delete();
        }
    }

    private static void TryProbe(PlayerMobile owner, BaseCreature companion, string source, Func<BaseCreature> create)
    {
        try
        {
            Probe(owner, companion, source, create);
        }
        catch (Exception error)
        {
            Log.Warning("{Source}: probe construction failed - {Message}", source, error.Message);
        }
    }

    private static string FirstRefusal(PlayerMobile from, BaseCreature creature)
    {
        if (!creature.Alive || creature.Deleted)
        {
            return "not-alive";
        }
        if (creature.Map != from.Map)
        {
            return "different-map";
        }
        if (creature.Blessed)
        {
            return "blessed";
        }
        if (creature.IsDeadBondedPet)
        {
            return "dead-bonded-pet";
        }
        if (PaladinConversion.Active(creature))
        {
            return "paladin-converted";
        }
        if (creature is BaseVendor)
        {
            return "vendor";
        }
        if (creature.Controlled || creature.Summoned || creature.GetMaster() != null)
        {
            return $"controlled-or-summoned master={creature.GetMaster()?.Serial}";
        }
        if (creature.InitialInnocent && !WildCurseCombat.TurnedHostile(creature))
        {
            return "innocent-not-turned";
        }
        bool fightMode = creature.FightMode is not (FightMode.None or FightMode.Aggressor or FightMode.Evil)
            && ClassCombat.IsEnemyTarget(creature, from);
        bool beetle = creature is YomotsuEncounter { IsBeetle: true } && from.CanBeHarmful(creature, false);
        if (!fightMode && !beetle)
        {
            return $"fightmode={creature.FightMode} enemyTarget={ClassCombat.IsEnemyTarget(creature, from)} beetle={beetle}";
        }
        if (!from.CanSee(creature))
        {
            return "cannot-see";
        }
        if (!RainbowFacetProcs.CanHarm(from, creature))
        {
            return "cannot-harm";
        }
        return "unknown";
    }
}