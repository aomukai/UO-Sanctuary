using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
using Server.Spells;

namespace Sanctuary.Integration;

public static class NpcUoAbilityChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(NpcUoAbilityChecks));
    private static string Manifest => Path.Join(Core.BaseDirectory, "npc-uo-bank-fixtures.json");
    private sealed record Saved(uint Ninja, uint Mirror);

    public static void Configure()
    {
        Register("npc-uo-bank-check", Start);
        Register("npc-uo-bank-reload-check", Reload);
        Register("npc-uo-sweep-check", CheckSweeps);
        Register("npc-uo-control-check", CheckControl);
    }

    private static void Register(string name, Action action) =>
        ConsoleInputHandler.RegisterCommand(name, "Disposable NPC UO ability checks", _ => Core.LoopContext.Post(() =>
        {
            try { action(); }
            catch (Exception error) { Log.Error(error, "{Command}: failed", name); }
        }));

    private static void Require(bool okay, string message)
    {
        if (!okay)
            throw new InvalidOperationException(message);
    }

    private static void Start()
    {
        Require(NpcUoAbilityBank.All.Count >= 100 && NpcUoAbilityBank.All.Select(x => x.School).Distinct().Count() == 7
            && new[] { "Summon Creature", "Animate Dead", "Rising Colossus", "Energy Vortex", "Gift of Life" }
                .All(name => NpcUoAbilityBank.Find(name) == null), "Wrong NPC ability catalogue or spawn policy");
        Require(NpcUoAbilityBank.Damage(80, 100) > NpcUoAbilityBank.Damage(20, 100)
            && NpcUoAbilityBank.ScalePercent(18, 80) > NpcUoAbilityBank.ScalePercent(18, 20), "Scaling ignored levels");
        foreach (var (amount, expected) in new[] { (2, new[] { 1, 0, 1, 0 }), (10, new[] { 3, 2, 3, 2 }), (8, new[] { 2, 2, 2, 2 }) })
            Require(Enumerable.Range(1, expected.Length).Select(tick => NpcUoCombat.PulseAmount(amount, expected.Length, tick))
                .SequenceEqual(expected), $"Periodic effect spent the wrong budget for {amount} over {expected.Length} ticks");

        var player = new PlayerMobile { Body = 0x190, Player = true, Name = "NPC spell target" };
        player.AddItem(new Backpack());
        ClassCreation.Profiles.Assign(player, DiabloClass.Barbarian);
        ClassCreation.Profiles.AdvanceLevel(player, 80);
        player.RawStr = player.RawDex = player.RawInt = 300;
        FixtureSpace.Corridor(player, 6190, 24, 3410);
        SkillHealth.SetBalance256(player, SkillHealth.Maximum256(player));
        var caster = new Zombie { Team = 41 };
        var ally = new Zombie { Team = 41 };
        var ninja = new Ninja { Team = 41 };
        Place(caster, 3);
        Place(ally, 1, 1);
        Place(ninja, 5);
        caster.Mana = ninja.Mana = 0;
        bool retain = false;

        Require(NpcUoCombat.Loadout(caster)?.Select(row => row.Ability).SequenceEqual(["Bless", "Mass Curse", "Bleed Attack"]) == true,
            "Temporary JSON creature loadout did not reach the actual actor");
        Require(NpcUoCombat.Loadout(ninja)?.Select(row => row.Ability).SequenceEqual(["Backstab", "Mirror Image"]) == true,
            "Temporary Ninja loadout did not reach the actual actor");

        int playerStrength = player.Str, allyStrength = ally.Str, sourceStrength = caster.Str;
        int manaSeed = caster.ManaMaxSeed;
        caster.Combatant = player;
        Require(ClassCombatHooks.ControlThink(caster) && caster.Spell is { IsCasting: true }, "AI did not begin Bless");

        Require(caster.Mana == 0 && caster.ManaMaxSeed == manaSeed, "AI created a mana reserve to cast Bless");
        Later(1700, BlessReleased);

        void Place(BaseCreature creature, int x, int y = 0)
        {
            creature.MoveToWorld(new(player.X + x, player.Y + y, player.Z), player.Map);
            creature.Home = creature.Location;
            creature.HomeMap = creature.Map;
            creature.AIObject.AITimer.Stop();
            creature.Warmode = false;
        }

        void Later(int ms, Action action) => Timer.StartTimer(TimeSpan.FromMilliseconds(ms), () =>
        {
            try { action(); }
            catch (Exception error)
            {
                Log.Error(error, "npc-uo-bank-check: failed");
                Clean();
            }
        });

        void BlessReleased()
        {
            Require(caster.Spell == null && caster.Str > sourceStrength && player.Str == playerStrength,
                "Bless missed its caster or buffed the opponent");
            caster.NextSpellTime = Core.TickCount;
            Require(ClassCombatHooks.ControlThink(caster) && caster.Spell is { IsCasting: true }, "AI did not pick Mass Curse");
            Later(2450, CurseReleased);
        }

        void CurseReleased()
        {
            Require(player.Str < playerStrength && ally.Str == allyStrength, $"Mass Curse missed or cursed a friendly creature ({player.Str}/{ally.Str})");
            var entries = new List<SanctuaryStatusEffects.Entry>();
            SanctuaryStatusEffects.Collect(entries, player, TimedEffects.Now, false);
            Require(entries.Any(entry => entry.Name == "Mass Curse"), "Mass Curse was missing in the Buffs list");

            caster.NextSpellTime = Core.TickCount;
            var fireball = NpcUoAbilityBank.Find("Fireball");
            Require(NpcUoCombat.TryCast(caster, player, fireball), "Fireball setup refused");
            ((Spell)caster.Spell).OnCasterHurt();
            Require(caster.Spell == null, "An NPC cast ignored damage interruption");

            Place(caster, 1);
            int hits = player.Hits;
            PreparedWeaponEvents.BeforeReturn(caster, player, 512, false);
            entries.Clear();
            SanctuaryStatusEffects.Collect(entries, player, TimedEffects.Now, false);
            Require(entries.Any(entry => entry.Name == "Bleed Attack"), "A landed melee hit did not activate the configured weapon special");
            Later(1200, () =>
            {
                Require(player.Hits < hits || SkillHealth.Balance256(player) < hits * 256, "Bleed remained cosmetic");
                VerifyPlayerMana();
            });
        }

        void VerifyPlayerMana()
        {
            NecromancerEffects.SetMana256(player, 2 * 256);
            Require(NecromancerEffects.Pay(player, 2 * 256) && !NecromancerEffects.CanPay(player, 256),
                "The player's Diablo skill payment did not exhaust two mana");
            player.Mana = player.ManaMax;
            int balance = player.Mana;
            caster.Mana = 0;
            caster.NextSpellTime = Core.TickCount;
            Require(NpcUoCombat.TryCast(caster, player, NpcUoAbilityBank.Find("Mana Vampire")),
                "Mana Vampire could not start at zero mana");
            Later(2550, () =>
            {
                Require(player.Mana < balance, "Mana Vampire failed to drain the player's mana");
                CheckWards();
            });
        }

        void CheckWards()
        {
            caster.Hits = Math.Max(1, caster.HitsMax / 4);
            caster.NextSpellTime = Core.TickCount;
            var renewal = NpcUoAbilityBank.Find("Gift of Renewal");
            Require(NpcUoCombat.TryCast(caster, caster, renewal), "Gift of Renewal did not start");
            Later(3300, () =>
            {
                caster.NextSpellTime = Core.TickCount;
                Require(!NpcUoCombat.TryCast(caster, caster, renewal), "Gift of Renewal restarted an active heal");
                var reflection = NpcUoAbilityBank.Find("Magic Reflection");
                Require(NpcUoCombat.TryCast(caster, caster, reflection), "Magic Reflection did not start");
                Later(2000, () =>
                {
                    ally.Team = 42;
                    caster.Combatant = ally;
                    ally.Combatant = caster;
                    var statuses = new List<SanctuaryStatusEffects.Entry>();
                    NpcUoCombat.CollectStatuses(statuses, caster, TimedEffects.Now, false);
                    Require(statuses.Any(row => row.Name == "Magic Reflection"), "Reflection ward was missing before impact");
                    int life = caster.Hits, attackerLife = ally.Hits;
                    NpcUoCombat.FireballImpact(ally, caster, NpcUoAbilityBank.Find("Fireball"), 100);
                    statuses.Clear();
                    NpcUoCombat.CollectStatuses(statuses, caster, TimedEffects.Now, false);
                    Require(caster.Hits == life && ally.Hits < attackerLife && statuses.All(row => row.Name != "Magic Reflection"),
                        "An exhausted ward lingered or failed to reflect a hit");
                    Sneak();
                });
            });
        }

        void Sneak()
        {
            ninja.Mana = 0;
            ninja.Combatant = player;
            Require(ClassCombatHooks.ControlThink(ninja) && ninja.Hidden && ninja.AllowedStealthSteps > 0,
                "Backstab loadout did not enter real stealth");
            var start = ninja.Location;
            Later(950, () =>
            {
                Require(ClassCombatHooks.ControlThink(ninja) && ninja.Hidden && ninja.Location != start,
                    "The ninja could not move while hidden");
                Place(ninja, -1);
                ninja.Combatant = player;
                Require(ClassCombatHooks.ControlThink(ninja) && ninja.Spell is { IsCasting: true },
                    "The ninja did not start an ambush from stealth");
                Later(640, AfterAmbush);
            });
        }

        void AfterAmbush()
        {
            Require(!ninja.Hidden && ninja.Spell == null, "An ambush failed to reveal its attacker");
            ninja.NextSpellTime = Core.TickCount;
            var mirror = NpcUoAbilityBank.Find("Mirror Image");
            Require(NpcUoCombat.TryCast(ninja, ninja, mirror), "Mirror Image refused");
            Later(1350, AfterImage);
        }

        void AfterImage()
        {
            var images = World.Mobiles.Values.OfType<Clone>().Where(image => image.SummonMaster == ninja).ToArray();
            Require(images.Length == 1 && images[0].NoKillAwards && images[0].Combatant == null,
                $"Wrong Mirror Image state ({images.Length} clones, {ninja.Followers}/{ninja.FollowersMax} followers, " +
                $"casting {(ninja.Spell as Spell)?.Name ?? "none"}, {ninja.Mana} mana, " +
                string.Join(", ", images.Select(image => $"{image.Name} rewards={!image.NoKillAwards} combatant={image.Combatant}")) + ")");
            ninja.NextSpellTime = Core.TickCount;
            Require(!NpcUoCombat.TryCast(ninja, ninja, NpcUoAbilityBank.Find("Mirror Image")), "Mirror Image could be repeated while active");
            var veil = NpcUoAbilityBank.Find("Invisibility");
            ninja.Hits = Math.Max(1, ninja.HitsMax / 3);
            Require(NpcUoCombat.TryCast(ninja, ninja, veil), "Invisibility setup refused");
            Later(2300, () =>
            {
                Require(ninja.Hidden, "Invisibility did not hide the caster");
                retain = true;
                File.WriteAllText(Manifest, JsonSerializer.Serialize(new Saved(ninja.Serial.Value, images[0].Serial.Value)));
                Clean();
                Log.Information("npc-uo-bank-check: passed");
            });
        }

        void Clean()
        {
            NpcUoCombat.EndEffects(player);
            player.Delete();
            caster.Delete();
            ally.Delete();
            if (!retain)
                ninja.Delete();
        }
    }

    private static void Reload()
    {
        var saved = JsonSerializer.Deserialize<Saved>(File.ReadAllText(Manifest));
        Require(World.FindMobile((Serial)saved.Ninja) is Ninja { Hidden: false }
            && World.FindMobile((Serial)saved.Mirror) is not { Deleted: false }, "Expired NPC stealth or clone survived reload");
        Log.Information("npc-uo-bank-reload-check: passed");
    }

    private static void CheckControl()
    {
        var anchor = new PlayerMobile { Body = 0x190, Player = true };
        var ettin = new Ettin { Team = 41 };
        var replacement = new Ettin { Team = 41 };
        var ratman = new Ratman { Team = 41 };
        var victim = new Zombie { Team = 42 };
        var second = new Zombie { Team = 42 };
        var healer = new Zombie { Team = 42 };
        var wounded = new Zombie { Team = 42 };
        int woundedLife = 0, secondAfterHit = 0;
        var cleanse = NpcUoAbilityBank.Find("Cleansing Winds");
        BaseCreature[] creatures = [ettin, replacement, ratman, victim, second, healer, wounded];
        try
        {
            FixtureSpace.Corridor(anchor, 6190, 12, 3620);
            for (int i = 0; i < creatures.Length; ++i)
            {
                var creature = creatures[i];
                creature.MoveToWorld(new Point3D(anchor.X + i % 3, anchor.Y + i / 3, anchor.Z), anchor.Map);
                creature.AIObject.AITimer.Stop();
                creature.NextCombatTime = long.MaxValue;
                creature.Hits = creature.HitsMax;
                creature.Mana = 0;
            }
            second.Hits = second.HitsMax / 2;
            Require(NpcUoCombat.TryCast(healer, second, cleanse), "Wounded ally failed to draw Cleansing Winds");
            Timer.DelayCall(TimeSpan.FromMilliseconds(850), WeaponHits);
        }
        catch
        {
            Clean();
            throw;
        }

        void WeaponHits()
        {
            try
            {
                int firstLife = victim.Hits, secondLife = second.Hits;
                AOS.Damage(victim, ettin, 4, false, 100, 0, 0, 0, 0, weaponDamage: true);
                SkillCombat.HitParts(ratman, second, new GearDamage(4, 0, 0, 0, 0), false, weapon: true);
                secondAfterHit = second.Hits;
                Require(victim.Hits < firstLife && secondAfterHit < secondLife, "Control fixture weapon hits did no damage");
                wounded.Hits = wounded.HitsMax / 2;
                PreparedWeaponEvents.BeforeReturn(ratman, wounded, 256, false);
                woundedLife = SkillHealth.Balance256(wounded);
                Require(NpcUoCombat.Mortal(wounded), "Mortal Strike failed to wound the nearby ally");
                AfterWeaponHits();
            }
            catch (Exception error) { Fail(error); }
        }

        void AfterWeaponHits()
        {
            try
            {
                Require(victim.Paralyzed && Status(victim, "Nerve Strike")
                    && second.Paralyzed && Status(second, "Paralyzing Blow"),
                    "A paralysis strike was broken by its own weapon damage");
                // Break the bank effect and immediately replace it with native paralysis.
                victim.Damage(1, ettin);
                victim.Paralyze(TimeSpan.FromSeconds(8));
                victim.Hits = victim.HitsMax;
                Require(!Status(victim, "Nerve Strike") && !NpcUoCombat.TryCast(wounded, victim, cleanse),
                    "A later native paralysis inherited the broken weapon effect");
                Timer.DelayCall(TimeSpan.FromMilliseconds(1100), AfterCleanse);
            }
            catch (Exception error) { Fail(error); }
        }

        void AfterCleanse()
        {
            try
            {
                Require(!second.Paralyzed && !Status(second, "Paralyzing Blow") && victim.Paralyzed,
                    "Cleansing Winds or expiry cleared the wrong paralysis");
                Require(second.Hits > secondAfterHit && !NpcUoCombat.Mortal(wounded)
                    && SkillHealth.Balance256(wounded) == woundedLife, "Cleansing Winds healed through Mortal Strike or missed the eligible ally");
                PreparedWeaponEvents.BeforeReturn(replacement, second, 256, false);
                Require(Status(second, "Bleed Attack"), "Nerve Strike consumed a contact during control immunity");
                Log.Information("npc-uo-control-check: passed");
            }
            catch (Exception error) { Log.Error(error, "npc-uo-control-check: failed"); }
            finally { Clean(); }
        }

        static bool Status(Mobile mobile, string name)
        {
            List<SanctuaryStatusEffects.Entry> statuses = [];
            NpcUoCombat.CollectStatuses(statuses, mobile, TimedEffects.Now, false);
            return statuses.Any(row => row.Name == name);
        }

        void Fail(Exception error)
        {
            Log.Error(error, "npc-uo-control-check: failed");
            Clean();
        }

        void Clean()
        {
            foreach (var creature in creatures)
                creature.Delete();
            anchor.Delete();
        }
    }

    private static void CheckSweeps()
    {
        var victims = Enumerable.Range(0, 4).Select(_ => new DestardChecks.PulseTarget
            { Body = 0x190, Player = true, RawStr = 1000 }).ToArray();
        var primary = victims[0];
        var contacts = new int[victims.Length];
        BaseCreature[] attackers = [new Orc(), new Ogre(), new Troll(), new Skeleton()];
        void Clean()
        {
            foreach (var mob in attackers) mob.Delete();
            foreach (var victim in victims) victim.Delete();
        }
        try
        {
            FixtureSpace.Corridor(primary, 6190, 12, 3500);
            var origin = new Point3D(primary.X - 1, primary.Y, primary.Z);
            var map = primary.Map;
            (int X, int Y)[] offsets = [(1, 0), (-2, 0), (0, 1), (3, 0)];
            for (int i = 0; i < victims.Length; i++)
            {
                int index = i;
                victims[i].MoveToWorld(new Point3D(origin.X + offsets[i].X, origin.Y + offsets[i].Y, origin.Z), map);
                victims[i].Hits = victims[i].HitsMax;
                victims[i].AfterHit = _ => contacts[index]++;
            }
            void Place(BaseCreature mob)
            {
                mob.MoveToWorld(origin, map);
                mob.AIObject.AITimer.Stop();
                mob.NextCombatTime = long.MaxValue;
                mob.Mana = 0;
            }
            void Contact(BaseCreature mob, bool ranged = false) =>
                PreparedWeaponEvents.BeforeReturn(mob, primary, 512, ranged);

            foreach (var stanceName in new[] { "Evasion", "Confidence", "Counter Attack" })
            {
                var fighter = new Zombie();
                try
                {
                    Place(fighter);
                    var stance = NpcUoAbilityBank.Find(stanceName);
                    Require(!NpcUoCombat.TryCast(fighter, fighter, stance), $"Unarmed fighter could arm {stanceName}");
                    var bow = new Bow();
                    fighter.AddItem(bow);
                    Require(fighter.Weapon == bow && !NpcUoCombat.TryCast(fighter, fighter, stance),
                        $"A bow qualified for {stanceName}");
                    bow.Delete();
                    fighter.AddItem(stanceName == "Confidence" ? new Buckler() : new Dagger());
                    Require(NpcUoCombat.TryCast(fighter, fighter, stance), $"Parry equipment did not qualify for {stanceName}");
                }
                finally { fighter.Delete(); }
            }

            var samurai = attackers[0];
            Place(samurai);
            var stockSpell = new Server.Spells.Third.FireballSpell(samurai);
            var stockMove = new Server.Spells.Bushido.LightningStrike();
            Require(stockSpell.ScaleMana(stockSpell.GetMana()) == 0 && WeaponAbility.Block.CheckMana(samurai, true)
                && stockMove.CheckMana(samurai, true) && samurai.Mana == 0,
                "Native UO spell, weapon special or Bushido move required mana");
            Require(NpcUoCombat.AccuracyBonus(samurai, primary, false) > 0
                && NpcUoCombat.AccuracyBonus(samurai, primary, false) == 0, "Lightning Strike ignored zero mana or its cooldown");
            Contact(samurai);
            Require(contacts.All(n => n == 0), "Momentum hit an unengaged bystander");
            victims[1].Combatant = samurai;
            victims[1].NextCombatTime = long.MaxValue;
            Contact(samurai);
            Require(contacts.SequenceEqual([0, 1, 0, 0]),
                "Momentum missed the engaged opponent behind the attacker");
            samurai.Internalize();

            var spinner = attackers[1];
            Place(spinner);
            Contact(spinner, ranged: true);
            Require(contacts.SequenceEqual([0, 1, 0, 0]), "A ranged contact triggered Whirlwind Attack");
            Contact(spinner);
            Require(contacts.SequenceEqual([0, 2, 1, 0]), "Whirlwind missed a secondary enemy or struck outside its radius");
            spinner.Internalize();

            var guard = attackers[3];
            Place(guard);
            guard.Hits = guard.HitsMax;
            Contact(guard);
            List<SanctuaryStatusEffects.Entry> statuses = [];
            NpcUoCombat.CollectStatuses(statuses, guard, TimedEffects.Now, false);
            Require(statuses.Any(row => row.Name == "Block" && (row.Flags & StatusEffectProtocol.Harmful) == 0)
                && !NpcUoCombat.TryCast(guard, guard, NpcUoAbilityBank.Find("Cleansing Winds")),
                "Block did not register as a beneficial defense on its user");

            var frenzied = attackers[2];
            Place(frenzied);
            Array.Clear(contacts);
            Contact(frenzied);
            Require(contacts.All(n => n == 0), "Frenzied Whirlwind delivered an instant weapon hit");
            Timer.DelayCall(TimeSpan.FromMilliseconds(3300), () =>
            {
                try
                {
                    Require(contacts[0] == 0 && contacts[1] > 1 && contacts[2] > 1 && contacts[3] == 0,
                        $"Wrong Frenzied Whirlwind pulses by target: {string.Join(", ", contacts)}");
                    Contact(guard);
                    statuses.Clear();
                    NpcUoCombat.CollectStatuses(statuses, guard, TimedEffects.Now, false);
                    Require(statuses.Any(row => row.Name == "Block") && statuses.Any(row => row.Name == "Defense Mastery"),
                        "An active Block prevented the next defensive move from triggering");
                    Log.Information("npc-uo-sweep-check: passed");
                }
                catch (Exception error) { Log.Error(error, "npc-uo-sweep-check: failed"); }
                finally { Clean(); }
            });
        }
        catch
        {
            Clean();
            throw;
        }
    }
}
