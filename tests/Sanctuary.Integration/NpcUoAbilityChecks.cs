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
        caster.SetMana(400);
        ninja.SetMana(400);
        bool retain = false;

        Require(NpcUoCombat.Loadout(caster)?.Select(row => row.Ability).SequenceEqual(["Bless", "Mass Curse", "Bleed Attack"]) == true,
            "Temporary JSON creature loadout did not reach the actual actor");
        Require(NpcUoCombat.Loadout(ninja)?.Select(row => row.Ability).SequenceEqual(["Backstab", "Mirror Image"]) == true,
            "Temporary Ninja loadout did not reach the actual actor");

        int playerStrength = player.Str, allyStrength = ally.Str, sourceStrength = caster.Str;
        int mana = caster.Mana;
        caster.Combatant = player;
        Require(ClassCombatHooks.ControlThink(caster) && caster.Spell is { IsCasting: true }, "AI did not begin Bless");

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
            Require(caster.Spell == null && caster.Str > sourceStrength && caster.Mana < mana && player.Str == playerStrength,
                "Bless missed itself, used the target, or failed to spend mana");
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
                Sneak();
            });
        }

        void Sneak()
        {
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
}
