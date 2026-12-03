using System;
using System.Linq;
using System.Collections.Generic;
using Server;
using Server.Commands;
using Server.Engines.Spawners;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class DestardChecks
{
    private const string Patron = "Destard bounty fixture";
    private const string HatchlingCorpse = "Destard hatchling corpse fixture";
    private const string DragonCorpse = "Destard dragon corpse fixture";
    private static readonly ILogger _logger = LogFactory.GetLogger(typeof(DestardChecks));

    public static void Configure() => ConsoleInputHandler.RegisterCommand("destard-check", "Destard pool, bounty and Diablo aid checks",
        args => Core.LoopContext.Post(() =>
        {
            try
            {
                switch (args.Trim())
                {
                    case "area-damage": CheckAreaDamage(); break;
                    case "hydra": CheckHydra(false); return;
                    case "reload": Reload(); break;
                    case "paragon-loot": CheckParagonLoot(); break;
                    case "paragon-stats": CheckParagonStats(); break;
                    case "corpse-scale": CheckCorpseScale(reload: false); break;
                    case "corpse-scale-reload": CheckCorpseScale(reload: true); break;
                    case "corpse-scale-view":
                        var corpse = FindCorpse(HatchlingCorpse);
                        var viewer = ConnectedViewer();
                        corpse.Aggressors.Add(viewer);
                        viewer.MoveToWorld(new Point3D(corpse.X - 2, corpse.Y + 2, corpse.Z), corpse.Map);
                        Require(ClassLoot.CanOpen(viewer, corpse) && !ClassLoot.CanOpen(viewer, FindCorpse(DragonCorpse)));
                        break;
                    case "corpse-scale-clicked":
                        Require(ClassLoot.IsOpen(ConnectedViewer()), "Clicking the hatchling did not open loot");
                        break;
                    default: NewCourt(); break;
                }
                _logger.Information("destard-check: passed");
            }
            catch (Exception exception)
            {
                _logger.Error(exception, "destard-check: failed");
            }
        }));

    public sealed class PulseTarget : PlayerMobile
    {
        internal Action<PulseTarget> AfterHit;
        public PulseTarget() { }
        public PulseTarget(Serial serial) : base(serial) { }
        public override void Serialize(IGenericWriter writer) => base.Serialize(writer);
        public override void Deserialize(IGenericReader reader) => base.Deserialize(reader);
        public override void OnDamage(int amount, Mobile from, bool willKill)
        {
            base.OnDamage(amount, from, willKill);
            AfterHit?.Invoke(this);
        }
    }

    private static void CheckAreaDamage()
    {
        var caster = new DestardEncounter(DestardRole.Daemon);
        var targets = new[] { new PulseTarget(), new PulseTarget(), new PulseTarget() };
        try
        {
            FixtureSpace.Corridor(targets[0], 6550, 8);
            var center = targets[0].Location;
            var map = targets[0].Map;
            caster.MoveToWorld(new Point3D(center.X + 2, center.Y, center.Z), map);
            int hits = 0;
            PulseTarget escaped = null;
            foreach (var target in targets)
            {
                target.Player = true;
                target.Body = 0x190;
                target.Str = 1000;
                target.Hits = target.HitsMax;
                target.MoveToWorld(center, map);
                target.AfterHit = hit =>
                {
                    Require(hit != escaped, "A target outside the pulse was hit");
                    if (++hits == 1)
                    {
                        escaped = targets.First(other => other != hit);
                        escaped.MoveToWorld(new Point3D(center.X + 1, center.Y, center.Z), map);
                        hit.Internalize();
                    }
                };
            }
            DestardSpells.DamageAt(caster, center, 0, false, 1);
            Require(hits == 2, "A change during a pulse must preserve the other valid target");
        }
        finally
        {
            foreach (var target in targets)
                target.Delete();
            caster.Delete();
        }
    }

    private static void CheckHydra(bool paragon)
    {
        var owner = GearDropChecks.Player();
        FixtureSpace.Corridor(owner, 6850, 12, 3300);
        var aim = owner.Location;
        var map = owner.Map;
        var caster = new DestardEncounter(DestardRole.Archdaemon) { CantWalk = true };
        caster.Assign(caster.Dungeon, 63, MonsterDifficulty.Hell, EncounterGrade.Ordinary,
            ChampionKind.Champion, [], EliteAura.Conviction, "Hydra fixture", new Random(7));
        caster.MoveToWorld(new Point3D(aim.X + 6, aim.Y, aim.Z), map);
        var pets = new[] { new Skeleton(), new Skeleton() };
        var contacts = new List<(Mobile Target, int Damage, int Minimum, int Maximum, long Time)>();
        void Observe(SkillDamageContact hit)
        {
            if (hit.Source != caster)
                return;
            int minimum = NamedElements.Resolve256(caster, hit.Target, caster.Basis.MinDamage * 256 / 3, "fire").Damage256;
            int maximum = NamedElements.Resolve256(caster, hit.Target, caster.Basis.MaxDamage * 256 / 3, "fire").Damage256;
            contacts.Add((hit.Target, hit.Damage256, minimum, maximum, Core.TickCount));
        }
        void Clean()
        {
            SkillDamageEvents.BeforeDirectDamage -= Observe;
            foreach (var pet in pets)
                pet.Delete();
            caster.Delete();
            owner.Delete();
        }
        void Burn()
        {
            // Fire Wall and the lingering Meteor flames share this periodic damage route.
            for (int i = 0; i < 24; i++)
                SourceFireFields.Deliver(owner, caster, new(0, 256, 0, 0, 16385, HitClass: 32,
                    HitClassActive: true, Fire256: 256), new(0, 0, 0, 0, 0), TimedEffects.Now, 41);
        }
        try
        {
            if (paragon)
                Require(ParagonBalance.TrySpawn(caster, map, 0));
            for (int i = 0; i < pets.Length; i++)
            {
                var pet = pets[i];
                Require(pet.SetControlMaster(owner));
                pet.Frozen = true;
                pet.SetHits(1500);
                pet.MoveToWorld(new Point3D(aim.X, aim.Y + (i == 0 ? -1 : 1), aim.Z), map);
                pet.AIObject.AITimer.Stop();
            }
            caster.AIObject.AITimer.Stop();
            owner.Hits = owner.HitsMax;
            SkillDamageEvents.BeforeDirectDamage += Observe;
            Burn();
            Require(EliteBolts.Inspect(caster).Length == 0 && contacts.Count == 0, "Ground fire launched a retaliation");
            Require(caster.BeginFirebolt(owner), "Archdaemon did not start its ordinary Hydra cast");
            Burn();
            caster.AIObject.AITimer.Stop();
        }
        catch
        {
            Clean();
            throw;
        }
        Timer.DelayCall(TimeSpan.FromSeconds(5), () =>
        {
            try
            {
                Require(!caster.BeginFirebolt(owner), "A second Hydra cast overlapped the recovery window");
                Require(contacts.Count == 4 && contacts.Select(hit => hit.Target).Distinct().Count() > 1,
                    $"Expected four Hydra shots spread across the group, saw {contacts.Count} hits on {contacts.Select(h => h.Target).Distinct().Count()} targets");
                foreach (var hit in contacts)
                {
                    Require(hit.Damage >= hit.Minimum && hit.Damage <= hit.Maximum,
                        $"Hydra damage {hit.Damage} outside [{hit.Minimum}, {hit.Maximum}] on {hit.Target} (paragon {paragon})");
                }
                Require(contacts.Zip(contacts.Skip(1)).All(pair => pair.Second.Time - pair.First.Time >= 650),
                    $"Several heads hit together (paragon {paragon}): {string.Join(", ", contacts.Select(h => $"{h.Target.Serial}@{h.Time}"))}");
            }
            catch (Exception error)
            {
                _logger.Error(error, "destard-check: failed");
                return;
            }
            finally { Clean(); }

            if (paragon)
                _logger.Information("destard-check: passed");
            else
            {
                try { CheckHydra(true); }
                catch (Exception error) { _logger.Error(error, "destard-check: failed"); }
            }
        });
    }

    private static Corpse FindCorpse(string name) => World.Items.Values.OfType<Corpse>().Single(corpse => corpse.Name == name);
    private static PlayerMobile ConnectedViewer() => World.Mobiles.Values.OfType<PlayerMobile>().Single(p => p.NetState?.Running == true);

    private static void CheckCorpseScale(bool reload)
    {
        if (!reload)
        {
            var player = new PlayerMobile { Body = 0x190 };
            try
            {
                FixtureSpace.Corridor(player, 6530, 12, 3500);
                SpawnCorpse(DestardRole.CorruptedHatchling, HatchlingCorpse, player.Location);
                SpawnCorpse(DestardRole.EnslavedDragon, DragonCorpse, new Point3D(player.X + 6, player.Y, player.Z));
                var smallBody = CorpseRecoveryHooks.SmallBody;
                try
                {
                    CorpseRecoveryHooks.SmallBody = null;
                    SpawnCorpse(DestardRole.CorruptedHatchling, DestardEncounter.HatchlingName, new Point3D(player.X + 9, player.Y, player.Z));
                }
                finally { CorpseRecoveryHooks.SmallBody = smallBody; }
            }
            finally { player.Delete(); }
        }

        var hatchling = FindCorpse(HatchlingCorpse);
        var dragon = FindCorpse(DragonCorpse);
        Require(hatchling.Amount == dragon.Amount && hatchling.Amount == DestardEncounter.HatchlingBody);
        Require(hatchling.SanctuarySmallBody && SkeletonAppearancePackets.HasSmallCorpse(hatchling));
        Require(!dragon.SanctuarySmallBody && !SkeletonAppearancePackets.HasSmallCorpse(dragon));
        if (reload)
        {
            var legacy = FindCorpse(DestardEncounter.HatchlingName);
            Require(legacy.Owner == null && !legacy.SanctuarySmallBody && SkeletonAppearancePackets.HasSmallCorpse(legacy));
            legacy.Delete();
        }

        static void SpawnCorpse(DestardRole role, string name, Point3D point)
        {
            var creature = new DestardEncounter(role) { Name = name, Hue = 0x455, Direction = Direction.South };
            creature.MoveToWorld(point, Map.Trammel);
            creature.Kill();
            var corpse = (Corpse)creature.Corpse;
            corpse.DropItem(new Gold(1));
            creature.Delete();
        }
    }

    private static void NewCourt()
    {
        var arena = CampaignArenas.All.Single(entry => entry.Victory == CampaignProgress.Diablo);
        CheckPool(new DestLow(), arena.Center, [34, 33, 33]);
        CheckPool(new DestMed(), arena.Center, [50, 50]);
        CheckPool(new DestHigh(), arena.Center, [50, 50]);
        CheckPool(new DestSpawn(), arena.Center, [50, 50]);

        Require(PortraitProtocol.IsNpcPortrait((ushort)NpcPortrait.DestardQueen)
            && PortraitProtocol.IsNpcPortrait((ushort)NpcPortrait.DestardConsort));

        var player = new PlayerMobile { Body = 0x190, Player = true, Name = Patron };
        ClassCreation.Profiles.Assign(player, DiabloClass.Druid);
        int mid = DiabloCave.Midpoint;
        player.MoveToWorld(arena.Offset(mid - 10, mid), Map.Trammel);
        Require(DestardBounty.For(player) == null);
        var favor = DestardBounty.Record(player, 9);
        Require(favor is { Horns: 9, FirstAt: >= 10 and <= 19, SecondAt: >= 20 and <= 29, First: false, Second: false });
        Require(DestardBounty.Record(player, favor.FirstAt - 9) is { First: true, Second: false });
        Require(DestardBounty.Record(player, favor.SecondAt - favor.FirstAt) is { First: true, Second: true });
        Require(DestardBounty.Record(player, 100).Horns == favor.SecondAt + 100);

        CheckHorn(DestardRole.LesserDaemon, player, arena.Center, expected: true);
        CheckHorn(DestardRole.Daemon, player, arena.Center, expected: true);
        CheckHorn(DestardRole.Archdaemon, player, arena.Center, expected: true);
        CheckHorn(DestardRole.DaemonSpawn, player, arena.Center, expected: false);

        var archdaemon = new DestardEncounter(DestardRole.Archdaemon);
        var hatchling = new DestardEncounter(DestardRole.CorruptedHatchling);
        var spawn = new DestardEncounter(DestardRole.DaemonSpawn);
        archdaemon.MoveToWorld(arena.Offset(mid - 11, mid), Map.Trammel);
        hatchling.MoveToWorld(arena.Offset(mid - 11, mid + 1), Map.Trammel);
        spawn.MoveToWorld(arena.Offset(mid - 10, mid + 1), Map.Trammel);
        int archdaemonConviction = EliteAuras.SkillLevel(EliteAura.Conviction, archdaemon.Basis.Level);
        int hatchlingConviction = EliteAuras.SkillLevel(EliteAura.Conviction, hatchling.Basis.Level);
        Require(EliteAuras.SkillLevel(archdaemon) == archdaemonConviction && EliteAuras.SkillLevel(hatchling) == hatchlingConviction);
        Require(archdaemonConviction > hatchlingConviction && EliteAuras.Level(player, EliteAura.Conviction, true) == archdaemonConviction);
        EliteAuras.Refresh(player);
        double auraOnly = NamedElements.Damage(archdaemon, player, 100, "fire");
        NecromancerCurseCasts.CastEncounterCurse(spawn, player, CombatAbility.LowerResist);
        Require(NecromancerEffects.Curse(player) is { NonStackingResistance: true } curse && curse.Rank == spawn.SpellEffectRank);
        Require(Math.Abs(NamedElements.Damage(archdaemon, player, 100, "fire") - auraOnly) < 0.1);
        spawn.Delete();
        hatchling.Delete();
        archdaemon.Delete();

        CampaignArenas.EnsureBoss(arena);
        var boss = arena.Boss;
        boss.Hits = (boss.HitsMax * 3 + 3) / 4 + 1;
        boss.OnThink();
        Require(boss.DestardChampion == null);
        boss.Hits = boss.HitsMax * 3 / 4;
        boss.OnThink();
        var first = boss.DestardChampion;
        Require(DestardAid.HasPatron(boss, arena, false), $"missing patron at {player.Location}, boss {boss.Location}, {DestardBounty.For(player)}");
        Require(first is { Alive: true, Deleted: false }, $"missing consort at boss {boss.Location}, hp {boss.Hits}/{boss.HitsMax}");
        Require(boss.Combatant == first, $"boss target {boss.Combatant}, consort {first}, harmful {boss.CanBeHarmful(first, false)}");
        Require(!first.CanBeHarmful(boss, false));
        Require(first.Until > Core.Now.AddSeconds(55) && first.Until <= Core.Now.AddMinutes(1));
        Require(EliteCombat.Enemy(boss, first, 1));
        boss.Combatant = player;
        boss.Damage(1, player);
        Require(boss.Combatant == first);
        boss.Combatant = null;
        Require(boss.Combatant == first);
        int life = first.Hits;
        EliteCombat.Hit(boss, first, 50, ResistanceType.Fire);
        Require(first.Hits < life && first.Alive);
        first.Damage(first.Hits * 2, boss);
        Require(first.Alive && first.Hits == 1);
        first.Hits = 200;
        first.Heal(200);
        Require(first.Hits == 1 && !first.CanRegenHits);

        first.Until = Core.Now;
        boss.Hits = boss.HitsMax / 4;
        boss.OnThink();
        Require(first.Deleted && boss.DestardChampion is { } final && final != first && final.Until == DateTime.MaxValue);
        Require(boss.Combatant == boss.DestardChampion);
    }

    private static void CheckPool(Spawner spawner, Point3D point, int[] odds)
    {
        Require(spawner.Count == 1 && spawner.Entries.Select(entry => entry.SpawnedProbability).SequenceEqual(odds));
        spawner.MoveToWorld(point, Map.Trammel);
        spawner.Respawn();
        var creature = spawner.Spawned.Keys.OfType<DestardEncounter>().Single();
        Require(creature.Difficulty == MonsterDifficulty.Hell && creature.Basis.Level >= creature.Dungeon.MinimumLevel
            && creature.Basis.Level <= creature.Dungeon.MaximumLevel);
        Require(EncounterTreasure.Root(creature).StartsWith("Act ", StringComparison.Ordinal));
        spawner.Spawn();
        Require(spawner.Spawned.Count == 1);
        spawner.Delete();
    }

    internal static void CheckParagonStats()
    {
        var point = CampaignArenas.All.Single(arena => arena.Victory == CampaignProgress.Diablo).Offset(10, 12);
        foreach (var role in Enum.GetValues<DestardRole>())
        {
            var creature = new DestardEncounter(role);
            try
            {
                creature.MoveToWorld(point, Map.Trammel);
                creature.AIObject.AITimer.Stop();
                int level = creature.Basis.Level, rolledLife = creature.RolledLife, life = creature.HitsMax;
                int minDamage = creature.DamageMin, maxDamage = creature.DamageMax;
                int rating = CreatureProfiles.AttackRating(creature);
                Require(creature.Difficulty == MonsterDifficulty.Hell && creature.EncounterPlayers == 5
                    && life == rolledLife * 6, $"Ordinary Destard {role} lost its Hell Players-5 health");

                Require(ParagonBalance.TrySpawn(creature, creature.Map, 0), $"Could not promote Destard {role}");
                Require(creature.Grade == EncounterGrade.Champion && creature.Champion == ChampionKind.SameLevel
                    && creature.Basis.Level == level && creature.RolledLife == rolledLife,
                    $"Destard paragon {role} changed its level or life roll");
                Require(creature.HitsMax == life * 3 && creature.Hits == creature.HitsMax,
                    $"Destard paragon {role} did not spawn with triple health");
                Require(creature.DamageMin == minDamage * 166 / 100 && creature.DamageMax == maxDamage * 166 / 100
                    && CreatureProfiles.AttackRating(creature) == rating * 149 / 100,
                    $"Destard paragon {role} lost its damage or attack rating bonus");
            }
            finally { creature.Delete(); }
        }
    }

    private static void CheckParagonLoot()
    {
        var player = GearDropChecks.Player();
        try
        {
            foreach (var role in Enum.GetValues<DestardRole>())
            {
                var creature = new DestardEncounter(role);
                var corpse = GearDropChecks.Body(creature, player, player.Location);
                try
                {
                    bool brood = role is DestardRole.CorruptedHatchling or DestardRole.DaemonSpawn;
                    string ordinary = brood ? "Act 2 H2H B"
                        : creature.Dungeon.Archetype == MonsterArchetype.Caster ? "Act 1 (H) Cast A" : "Act 1 (H) H2H A";
                    Require(EncounterTreasure.Root(creature) == ordinary, $"Ordinary {role} lost its loot table");
                    Require(ParagonBalance.TrySpawn(creature, player.Map, 0), $"Could not promote {role}");
                    var drops = EncounterTreasure.Roll(creature, new GoldFirstRoll());
                    Require(drops.Count == 3 && drops[0] is { Leaf: "gld", GoldMultiplier: 1280 }
                        && drops[0].Factors[3] == 1024, $"Paragon {role} lost its reward roll and two potion rolls");

                    RewardLife.Process(creature, corpse, new GoldFirstRoll());
                    var gear = corpse.Items.Select(ClassGear.State).Where(state => state != null).ToArray();
                    Require(corpse.SanctuaryNoRewards && gear.Length == 1 && gear[0].Roll.Rarity >= GearRarity.Magic,
                        $"Paragon {role} failed to drop magic gear after its gold roll");
                    Require(corpse.GetAmount(typeof(DaemonHorn)) == (creature.DropsHorn ? 1 : 0),
                        $"Paragon {role} changed its horn reward");
                }
                finally
                {
                    corpse.Delete();
                    creature.Delete();
                }
            }
        }
        finally { player.Delete(); }
    }

    private sealed class GoldFirstRoll() : Random(17)
    {
        public override int Next(int maxValue) => maxValue == 100 ? 0 : base.Next(maxValue);
    }

    private static void CheckHorn(DestardRole role, PlayerMobile player, Point3D point, bool expected)
    {
        var creature = new DestardEncounter(role);
        var corpse = GearDropChecks.Body(creature, player, point);
        RewardLife.Process(creature, corpse, new HornRoll(9));
        Require(corpse.GetAmount(typeof(DaemonHorn)) == (expected ? 1 : 0));
        corpse.Delete();
        creature.Delete();
    }

    private sealed class HornRoll(int outcome) : Random(17)
    {
        public override int Next(int maxValue) => maxValue == 10 ? outcome : base.Next(maxValue);
    }

    private static void Reload()
    {
        var player = World.Mobiles.Values.OfType<PlayerMobile>().Single(entry => entry.Name == Patron);
        Require(DestardBounty.For(player) is { First: true, Second: true } favor
            && favor.Horns == favor.SecondAt + 100);
        var boss = CampaignArenas.All.Single(entry => entry.Victory == CampaignProgress.Diablo).Boss;
        Require(boss is { DestardFirst: true, DestardFinal: true, DestardChampion: { } tank });
        Require(boss.DestardChampion.Protecting(boss));
        var consort = boss.DestardChampion;
        boss.Delete();
        Require(consort.Deleted);
    }

    private static void Require(bool condition, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(condition))] string reason = null)
    {
        if (!condition)
            throw new InvalidOperationException(reason);
    }
}
