using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text;
using System.Security.Cryptography;
using Server;
using Server.Items;
using Server.Accounting;
using Server.Engines.Craft;
using Server.Logging;
using Server.Mobiles;
using Server.Network;
using Server.Targeting;

namespace Sanctuary.Integration;

public static class NamedGearChecks
{
    private static readonly ILogger _log = LogFactory.GetLogger(typeof(NamedGearChecks));
    private static string Manifest => Path.Join(Core.BaseDirectory, "named-gear-checks.json");
    private sealed record SavedItem(uint Serial, string State, string Name);
    private sealed record SavedSummon(uint Serial, string Type, int Rank, DateTime? Expires = null);
    private sealed record SavedWolf(uint Owner, uint Pet, int Rank);
    private sealed record Saved(uint Owner, SavedItem[] Items, uint Summoner, SavedSummon[] Summons, SavedWolf Wolf, uint Lich);
    private sealed class FirstRoll(int quality = 0) : Random
    {
        public override int Next(int max) => max == 100000 ? quality : 0;
        public override int Next(int min, int max) => min;
    }
    private sealed class SetDropRoll : Random
    {
        private int _draw;
        public override int Next(int max) => ++_draw == 2 ? max - 1 : 0; // Skip Unique, then take Set.
        public override int Next(int min, int max) => min;
    }
    private sealed class SetTicket(int ticket) : Random
    {
        public override int Next(int max) => Math.Min(ticket, max - 1);
    }
    public static void Configure()
    {
        Register("named-gear-check", Check); Register("named-gear-reload-check", Reload);
        Register("named-streams-check", () => FixtureNetwork.Connected("named-streams-result", network =>
        {
            try { GrantedStreams(network); _log.Information("named-streams-result: passed"); }
            catch (Exception error) { _log.Error(error,"named-streams-result: failed"); }
        }));
    }
    private static void Register(string command, Action action) => ConsoleInputHandler.RegisterCommand(command,
        "Disposable named gear eligibility, effect and persistence checks", _ => Core.LoopContext.Post(() =>
        { try { action(); _log.Information("{Command}: passed", command); } catch (Exception e) { _log.Error(e, "{Command}: failed", command); } }));
    private static void Require(bool condition, string message)
    { if (!condition) { throw new InvalidOperationException(message); } }
    private static PlayerMobile Player()
    {
        var player = InsuranceChecks.Player();
        FixtureSpace.Place(player, new Point3D(5550, 1151, 0), Map.Trammel);
        return player;
    }
    private static string State(Item item) => JsonSerializer.Serialize(ClassGear.State(item));
    private static void Check()
    {
        var p = Player(); p.Name = "NamedGearCheck";
        p.Backpack.MaxItems = 2000;
        var saved = new List<SavedItem>();
        var report = new List<object>();
        var wearers = new Dictionary<string, PlayerMobile>();
        foreach (var definition in NamedGear.Catalog.Items)
        {
            bool ready = NamedGear.Available(definition.Id);
            report.Add(new { definition.Id, definition.Name, definition.Rarity, definition.BaseCode, definition.SetId,
                definition.SourceAvailability, Available = ready,
                Reasons = NamedGear.Unavailable.GetValueOrDefault(definition.Id) ?? [] });
            if (!ready) { continue; }
            var item = NamedGear.Create(definition.Id, 99, new Random(definition.SourceId + 731));
            p.Backpack.DropItem(item);
            var state = ClassGear.State(item);
            Require(state.NamedItemId == definition.Id && state.Roll.Affixes.Length == 0 && item.Origin == ItemOrigin.Drop,
                "Named factory lost identity/origin: " + definition.Id);
            Require(item.Name == definition.Name && state.Roll.RequiredLevel >= NamedGear.Catalog.SourceRequiredLevel(definition.Id),
                "Named identity/requirements changed: " + definition.Id);
            var wearer = WearerFor(item, wearers);
            EquipAppearance(item, wearer, definition.Id);
            p.Backpack.DropItem(item);
            foreach (string appearance in NamedGear.Appearances(definition.Id))
            {
                if (appearance == item.GetType().Name) { continue; }
                var alternate = NamedGear.Create(definition.Id, 99, new Random(183), true, appearance);
                EquipAppearance(alternate, WearerFor(alternate, wearers), definition.Id); alternate.Delete();
            }
            ClassGear.Profiles.Store(item, state);
            var copy = ItemOrigins.Create(ItemOrigin.Drop, () => item.GetType().CreateInstance<Item>());
            ClassGear.Profiles.Copy(item, copy);
            Require(State(copy) == State(item) && !ReferenceEquals(ClassGear.State(copy).NamedProperties, state.NamedProperties),
                "Named state copy changed or shared rolls: " + definition.Id);
            copy.Delete();
            Require(EquipmentEconomy.EssenceRange(state.Roll.Rarity) is { }, "No named salvage range");
            Require(EquipmentInsurance.Cost(item) > 0, "No named insurance price: " + definition.Id + " " + item.GetType().Name + " " + item.LootType);
            if (definition.Id == "unique/135")
            {
                var charge = NamedGear.Charges(item).First();
                Require(NamedGear.ChangeCharges(item, charge, -1), "Could not consume a saved Spellsteel charge");
            }
            saved.Add(new(item.Serial.Value, State(item), item.Name));
        }
        Require(saved.Count > 0, "No named items available");
        SetEffects(); PairedSet(); CompletedSets(); SetLoot(); uint lich = TrangOul(); SkillRanks(); DirectGrants(); RandomSkillGrant(); ChargedSpells(); ExpandedItemEffects();
        WarlockItemProcs(); GrimoireDrops(); var wolf = Wolfhowl(); Sling(); Medusa(); AmplifyOnStriking(); EnchantWhenStruck();
        Insurance(); Upkeep(); Statuses(); SharedStatuses(); Maintenance(); DamageToMana(); ThrowingWithoutAmmo(); Control(); StaminaDrain(); RestInPeace(); FireRanks(); Projectiles(); SetVisuals(); FadeVisual(); BloodVisual(); Combat(); Elements(); MagicPierce(); NamedLifecycleChecks.Check(); LegacyMigration(); Acquisition();
        File.WriteAllText(Path.Join(Core.BaseDirectory, "named-availability.json"), JsonSerializer.Serialize(report));
        string destination = Environment.GetEnvironmentVariable("SANCTUARY_NAMED_AVAILABILITY");
        if (!string.IsNullOrEmpty(destination)) { File.WriteAllText(destination, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true })); }
        string audit = Environment.GetEnvironmentVariable("SANCTUARY_NAMED_AUDIT");
        if (!string.IsNullOrEmpty(audit))
        {
            string root = Environment.GetEnvironmentVariable("SANCTUARY_PROJECT_ROOT")
                ?? throw new InvalidOperationException("Named runtime audit requires SANCTUARY_PROJECT_ROOT");
            string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
            var inputs = new[] { "src/Sanctuary.Content", "shared", "data/Sanctuary/Balance" }
                .SelectMany(dir => Directory.GetFiles(Path.Join(root, dir), "*", SearchOption.TopDirectoryOnly))
                .Where(p => p.EndsWith(".cs", StringComparison.Ordinal) || p.EndsWith(".json", StringComparison.Ordinal))
                .Concat(Directory.GetFiles(Path.Join(root, "patches/ModernUO"), "*.patch"))
                .Concat(Directory.GetFiles(Path.Join(root, "patches/ClassicUO"), "*.patch"))
                .Concat(new[] { Path.Join(root, "tests/Sanctuary.Integration/NamedGearChecks.cs"), Path.Join(root, "tests/Sanctuary.Integration/NamedLifecycleChecks.cs"), Path.Join(root, "tests/Sanctuary.Integration/NamedVisualUiChecks.cs") })
                .OrderBy(p => p, StringComparer.Ordinal).ToDictionary(p => Path.GetRelativePath(root, p).Replace('\\', '/'), Hash);
            File.WriteAllText(audit, JsonSerializer.Serialize(new
            {
                SchemaVersion = 1, ContentAssemblySha256 = Hash(typeof(NamedGear).Assembly.Location),
                NativeAssemblySha256 = Hash(typeof(BaseWeapon).Assembly.Location),
                InputHashes = inputs, Definitions = report
            }, new JsonSerializerOptions { WriteIndented = true }) + "\n");
        }
        var summons = ChargedSummons();
        File.WriteAllText(Manifest, JsonSerializer.Serialize(new Saved(p.Serial.Value, saved.ToArray(), summons.Owner, summons.Pets, wolf, lich)));
        _log.Information("Named factory checked {Count} available definitions", saved.Count);
    }
    // Mirror ClassGear.CanEquip's gate derivation so each item equips on a wearer matching its own class gate.
    private static PlayerMobile WearerFor(Item item, Dictionary<string, PlayerMobile> wearers)
    {
        string requiredClass = ClassGear.Definition(item)?.RequiredClass ?? "";
        if (requiredClass.Length == 0 && ClassGear.Base(item) is { } gearBasis && EquipmentBalance.Types[gearBasis.Type].CharacterClass is { } gateClass) { requiredClass = gateClass; }
        if (!wearers.TryGetValue(requiredClass, out var wearer))
        {
            wearer = new PlayerMobile { Body = 0x190, Player = true, Name = "NamedAppearance" };
            new Account("named-equip-" + Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"))[0] = wearer;
            wearer.AddItem(new Backpack());
            var characterClass = requiredClass switch
            { "ama" => DiabloClass.Amazon, "sor" => DiabloClass.Sorceress, "pal" => DiabloClass.Paladin,
                "bar" => DiabloClass.Barbarian, "dru" => DiabloClass.Druid, "ass" => DiabloClass.Assassin,
                "war" => DiabloClass.Warlock, _ => DiabloClass.Necromancer };
            ClassCreation.Profiles.Assign(wearer, characterClass); ClassCreation.Profiles.AdvanceLevel(wearer, 99);
            FixtureSpace.Place(wearer, new Point3D(5550, 1151, 0), Map.Trammel);
            wearer.RawStr = wearer.RawDex = wearer.RawInt = 1000; wearers.Add(requiredClass, wearer);
        }
        return wearer;
    }
    private static void EquipAppearance(Item item, PlayerMobile wearer, string id)
    {
        wearer.Backpack.DropItem(item);
        bool equipped = wearer.EquipItem(item);
        Require(equipped && ClassGear.Active(wearer, item),
            $"Named appearance could not equip actively: {id}/{item.GetType().Name}, equipped={equipped}, classAllowed={ClassGear.CanEquip(item, wearer)}, nativeAllowed={item.CanEquip(wearer)}, checkAllowed={wearer.CheckEquip(item)}, stats={wearer.Str}/{wearer.Dex}/{wearer.Int}, slot={ClassGear.Slot(item)}, broken={ClassGear.Broken(item)}, layer={item.Layer}, conflict={wearer.FindItemOnLayer(item.Layer)?.GetType().Name}");
        BaseArmor.ValidateMobile(wearer); BaseClothing.ValidateMobile(wearer);
        Require(item.Parent == wearer, "Native appearance validation removed named gear: " + id + "/" + item.GetType().Name);
        using var opl = new ObjectPropertyList(item); item.GetProperties(opl); opl.Terminate();
        string text = Encoding.Unicode.GetString(opl.Buffer.AsSpan(1));
        Require(!text.Contains("[Skill]", StringComparison.Ordinal) && !text.Contains("[Class]", StringComparison.Ordinal),
            "Named tooltip leaked unresolved skill/class placeholders: " + id);
        wearer.Backpack.DropItem(item);
    }
    private static Item Named(string sourceKey, PlayerMobile owner, bool identified = true)
    {
        var definition = NamedGear.Catalog.Items.Single(r => r.SourceKey == sourceKey);
        var item = NamedGear.Create(definition.Id, 99, new Random(317), identified);
        owner.Backpack.DropItem(item); return item;
    }
    private static void SetEffects()
    {
        var p = Player(); p.RawStr = 1000; p.RawDex = 1000;
        var items = new[] { "Civerb's Ward", "Civerb's Icon", "Civerb's Cudgel" }.Select(n => Named(n, p)).ToArray();
        var ward = items[0];
        int bonusMana = ClassGear.State(ward).NamedProperties.Single(r => r.Key == "a/1a").Value;
        int bonusPoison = ClassGear.State(ward).NamedProperties.Single(r => r.Key == "a/2a").Value;
        int mana = ClassGear.Bonus(ward, "mana"), poison = ClassGear.Bonus(ward, "res-pois");
        Require(p.EquipItem(ward), "Cannot equip Civerb shield");
        Require(ClassGear.Bonus(ward, "mana") == mana, "Inactive specific-piece bonus applied");
        Require(p.EquipItem(items[1]) && ClassGear.Bonus(ward, "mana") == mana + bonusMana,
            "Civerb's Icon did not activate its exact partner bonus");
        Require(p.EquipItem(items[2]) && ClassGear.Bonus(ward, "res-pois") == poison + bonusPoison,
            "Civerb's Cudgel did not activate its exact partner bonus");
        Require(NamedGear.SetBonus(p, "str") == 15 && NamedGear.SetBonus(p, "dmg-undead%") == 200,
            "Complete Civerb bonuses are missing or repeated per piece");
        var state = ClassGear.State(items[2]);
        ClassGear.Profiles.Store(items[2], state with { Identified = false });
        Require(ClassGear.Bonus(ward, "res-pois") == poison && NamedGear.SetBonus(p, "str") == 0,
            "Unidentified set piece enabled set bonuses or cache remained stale");
        ClassGear.Profiles.Store(items[2], state);
        var weapon = (BaseWeapon)items[2]; int hits = weapon.HitPoints; weapon.HitPoints = 0;
        Require(NamedGear.SetBonus(p, "str") == 0 && ClassGear.Bonus(ward, "res-pois") == poison,
            "Broken piece enabled its set bonuses");
        weapon.HitPoints = hits;
        Require(NamedGear.SetBonus(p, "str") == 15, "Repair did not restore set eligibility");
        p.Backpack.DropItem(items[1]);
        Require(ClassGear.Bonus(ward, "mana") == mana && NamedGear.SetBonus(p, "str") == 0,
            "Unequip retained set stats");
        foreach (var item in items) { item.Delete(); }
    }
    private static void PairedSet()
    {
        var player = GearWearer(DiabloClass.Barbarian);
        try
        {
            var first = (BaseWeapon)Named("Bul-Kathos' Sacred Charge", player);
            var second = (BaseWeapon)Named("Bul-Kathos' Tribal Guardian", player);
            Require(player.EquipItem(first) && NamedGear.SetBonus(player, "allskills") == 0, "Single Bul-Kathos piece");
            Require(player.EquipItem(second) && WeaponHands.Pair(player) == new WeaponPair(first, second)
                && NamedGear.SetBonus(player, "allskills") == 2 && !WeaponHands.TwoHanded(first),
                "Both Bul-Kathos swords should be active as a Barbarian pair");
            player.Backpack.DropItem(second);
            Require(NamedGear.SetBonus(player, "allskills") == 0 && WeaponHands.TwoHanded(first),
                "Taking off one sword should remove the full-set bonus and restore two-handed damage");
        }
        finally { player.Delete(); }
    }

    private static Item SetPiece(PlayerMobile owner, int id, bool equip = true)
    {
        var item = NamedGear.Create($"piece/{id}", 99, new FirstRoll(), true);
        owner.Backpack.DropItem(item);
        if (equip)
            Require(owner.EquipItem(item), $"Set piece {id} would not equip");
        return item;
    }

    private static void SetLoot()
    {
        var mapped = NamedGear.Catalog.Item("piece/88");
        var missing = NamedGear.Catalog.Items.Where(item => item.Rarity == "Set" && NamedGear.Available(item.Id)
            && !GearDrops.HasEquipment(item.BaseCode)).ToArray();
        Require(missing.Any(item => item.Id == "piece/139"), "Horazon's Secrets unexpectedly has a direct base loot route");
        var drawn = Enumerable.Range(0, missing.Sum(item => item.SelectionWeight))
            .Select(ticket => GearDrops.FromSetRoll(mapped, 99, new SetTicket(ticket))).Distinct().ToArray();
        Require(drawn.ToHashSet().SetEquals(missing), "Some set pieces had no regular loot route");
        Require(GearDrops.FromSetRoll(mapped, 99, new SetTicket(int.MaxValue)) == mapped,
            "The direct base's set item was displaced on every roll");
        int lowLevel = mapped.QualityLevel;
        Require(missing.Any(item => item.QualityLevel > lowLevel) && Enumerable.Range(0, missing.Sum(item => item.SelectionWeight))
            .All(ticket => GearDrops.FromSetRoll(mapped, lowLevel, new SetTicket(ticket)).QualityLevel <= lowLevel),
            "The set pool ignored the drop level");

        var drop = GearDrops.Generate(GearDrops.Base(mapped.BaseCode), 99, 0, new SetDropRoll(), [0, 1024, 0, 0]);
        Require(drop != null && ClassGear.State(drop) is { Roll.Rarity: GearRarity.Set, Identified: false } state
            && missing.Any(item => item.Id == state.NamedItemId), "A normal Set roll did not deliver an unmapped piece");
        drop.Delete();
    }

    private static void CompletedSets()
    {
        var amazon = GearWearer(DiabloClass.Amazon);
        var cow = GearWearer(DiabloClass.Barbarian);
        var warlock = GearWearer(DiabloClass.Warlock);
        var attacker = new SolenEncounter("RedWorker") { CantWalk = true };
        try
        {
            FixtureSpace.Corridor(amazon, 6190, 20, 3380);
            FixtureSpace.Corridor(cow, 6190, 20, 3390);
            FixtureSpace.Corridor(warlock, 6190, 20, 3400);

            SetPiece(amazon, 94);
            SetPiece(amazon, 91);
            Require(!NamedGear.SetProcFields(amazon).Any(), "M'avina's Nova unlocked on two pieces");
            var third = SetPiece(amazon, 90);
            SetPiece(amazon, 92);
            SetPiece(amazon, 93);
            var nova = NamedGear.SetProcFields(amazon).Single();
            Require(nova.Stat == 198 && nova.Value == 10 && (nova.Packed & ushort.MaxValue) == (48 << 6) + 15,
                "M'avina's three-piece Nova lost its trigger, chance or level");
            ClassGear.Refresh(amazon);
            PlayerItemProcs.InitializeActor(amazon, SuccessfulProcSeed(10, 10));
            NecromancerEffects.SetMana256(amazon, 0);
            using (PlayerItemProcWorld.Candidate(amazon))
            {
                attacker.MoveToWorld(new(amazon.X + 2, amazon.Y, amazon.Z), amazon.Map);
                var at = TimedEffects.Now;
                PlayerItemProcWorld.ReceiveWeaponHit(attacker, amazon, false, at);
                var ticket = PlayerItemProcWorld.CaptureMissile(amazon, attacker, at);
                Require(ticket != null, "M'avina's set did not subscribe to missile damage");
                ticket.Dispatch("domissiledamage", new(0, 0, 0, 0, ResultFlags: 4, HitFlags: 32));
                var flights = SorceressSpellMissiles.Snapshot().Flights.Where(flight => flight.Owner == amazon.Serial.Value).ToArray();
                Require(flights.Any(flight => flight.Ability == CombatAbility.GlacialSpike && flight.Rank == 3)
                    && flights.Count(flight => flight.Ability == CombatAbility.Nova && flight.Rank == 15) == 64
                    && NecromancerEffects.ManaBalance256(amazon) == 0, "M'avina's on-hit and when-struck spells failed");
            }
            amazon.Backpack.DropItem(third);
            amazon.Backpack.DropItem(amazon.Items.Single(item => ClassGear.State(item)?.NamedItemId == "piece/92"));
            amazon.Backpack.DropItem(amazon.Items.Single(item => ClassGear.State(item)?.NamedItemId == "piece/93"));
            Require(!NamedGear.SetProcFields(amazon).Any(), "M'avina's Nova survived below three pieces");

            SetPiece(cow, 117);
            SetPiece(cow, 118);
            Require(!NamedGear.SetProcFields(cow).Any(), "Cow King's Static Field unlocked early");
            var hooves = SetPiece(cow, 119);
            ClassGear.Refresh(cow);
            PlayerItemProcs.InitializeActor(cow, SuccessfulProcSeed(18, 25));
            attacker.MoveToWorld(new(cow.X + 2, cow.Y, cow.Z), cow.Map);
            int before = SkillHealth.Balance256(attacker);
            using (PlayerItemProcWorld.Candidate(cow))
                PlayerItemProcWorld.ReceiveWeaponHit(attacker, cow, true, TimedEffects.Now);
            Require(SkillHealth.Balance256(attacker) < before, "Cow King's full set did not cast Static Field when struck");
            cow.Backpack.DropItem(hooves);
            Require(!NamedGear.SetProcFields(cow).Any(), "Cow King's Static Field survived losing a piece");

            var countenance = SetPiece(warlock, 135);
            for (int id = 136; id <= 138; id++)
                SetPiece(warlock, id);
            Require(!NamedGear.SetSpells(warlock, countenance).Any(), "Horazon granted Enchant early");
            var secrets = SetPiece(warlock, 139);
            var enchant = NamedGear.SetSpells(warlock, countenance).Single();
            Require(enchant is { Ability: CombatAbility.Enchant, Rank: 30, UsesMana: true }, "Wrong Horazon Enchant grant");
            NecromancerEffects.SetMana256(warlock, warlock.ManaMax * 256);
            CastCharge(warlock, countenance, enchant, warlock.Serial, warlock.Location);
            Require(SorceressEffects.Enchantment(warlock)?.Rank == 30, "Horazon did not cast level 30 Enchant");
            warlock.Backpack.DropItem(secrets);
            Require(!NamedGear.SetSpells(warlock, countenance).Any(), "Horazon still granted Enchant after unequip");
        }
        finally
        {
            attacker.Delete();
            amazon.Delete();
            cow.Delete();
            warlock.Delete();
        }
    }

    private static uint TrangOul()
    {
        var owner = GearWearer(DiabloClass.Necromancer);
        FixtureSpace.Corridor(owner, 6190, 20, 3410);
        var guise = SetPiece(owner, 85);
        Require(!NamedGear.SetSpells(owner, guise).Any(), "Trang-Oul granted a spell from only one piece");
        var aim = new Point3D(owner.X + 2, owner.Y, owner.Z);
        foreach (var (id, ability, rank) in new[] { (86, CombatAbility.Fireball, 18), (87, CombatAbility.FireWall, 13), (88, CombatAbility.Meteor, 10) })
        {
            SetPiece(owner, id);
            var spell = NamedGear.SetSpells(owner, guise).Last();
            Require(spell.Ability == ability && spell.Rank == rank, "Wrong Trang-Oul partial grant");
            NecromancerEffects.SetMana256(owner, owner.ManaMax * 256);
            CastCharge(owner, guise, spell, Serial.Zero, aim);
        }
        Require(NamedElements.MasteryPercent(owner, "fire") == 0 && owner.BodyMod == 0, "Trang-Oul's full bonus activated early");
        var girdle = SetPiece(owner, 89);
        ClassGear.Refresh(owner);
        Require(owner.BodyMod == 749 && SkillMechanics.Rank(owner, CombatAbility.FireMastery) == 3
            && NamedElements.MasteryPercent(owner, "fire") > 0, "Trang-Oul's complete form or Fire Mastery did not apply");

        owner.Backpack.DropItem(girdle);
        ClassGear.Refresh(owner);
        Require(owner.BodyMod == 0 && owner.HueMod == -1 && NamedElements.MasteryPercent(owner, "fire") == 0,
            "Trang-Oul's full bonus survived unequip");
        Require(owner.EquipItem(girdle), "Trang-Oul could not re-equip its final piece");
        ClassGear.Refresh(owner);
        owner.Kill();
        Require(!owner.Alive && owner.Body.IsGhost && owner.BodyMod == 0, "Trang-Oul prevented the native ghost form");
        owner.Delete();

        var saved = GearWearer(DiabloClass.Necromancer);
        new Account("trang-oul-" + Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"))[0] = saved;
        for (int id = 85; id <= 89; id++)
            SetPiece(saved, id);
        ClassGear.Refresh(saved);
        Require(saved.BodyMod == 749, "Trang-Oul save fixture did not transform");
        return saved.Serial.Value;
    }

    private static PlayerMobile GearWearer(DiabloClass characterClass)
    {
        var wearer = new PlayerMobile { Body = 0x190, Player = true, Name = "NamedGearWearer" };
        wearer.AddItem(new Backpack());
        ClassCreation.Profiles.Assign(wearer, characterClass);
        ClassCreation.Profiles.AdvanceLevel(wearer, 99);
        FixtureSpace.Place(wearer, new(5550, 1151, 0), Map.Trammel);
        wearer.RawStr = wearer.RawDex = wearer.RawInt = 1000;
        return wearer;
    }

    private static void ChargedSpells()
    {
        var owner = GearWearer(DiabloClass.Barbarian);
        FixtureSpace.Corridor(owner, 6190, 20, 3430);
        var target = PoisonDaggerChecks.Target(owner);
        target.MoveToWorld(new(owner.X + 5, owner.Y, owner.Z), owner.Map);
        try
        {
            NecromancerEffects.SetMana256(owner, 0);
            int mana = NecromancerEffects.ManaBalance256(owner);
            var enchant = Named("Demonlimb", owner);
            owner.Use(enchant);
            Require(owner.Target == null, "An unequipped Unique opened its spell target");
            Require(owner.EquipItem(enchant), "Demon Limb did not equip");
            var enchantCharge = NamedGear.Charges(enchant).Single();
            owner.Use(enchant);
            Require(owner.Target != null, "Double-clicking equipped Demon Limb did not open its spell target");
            owner.Target.Invoke(owner, owner);
            var session = ClassCombat.For(owner);
            Require(session.PendingNamedCharge != null && ClassCombat.ResolveAction(owner, session.EffectAt)
                && NamedGear.Charges(enchant).Single().Current == enchantCharge.Current - 1,
                "Demon Limb Enchant did not spend one charge through normal use");
            enchant.Delete();

            var steel = Named("Spellsteel", owner);
            Require(owner.EquipItem(steel), "Spellsteel did not equip");
            var starting = NamedGear.Charges(steel).ToDictionary(charge => charge.Ability);
            Require(starting.Count == 4 && starting[CombatAbility.Teleport].Capacity == 20
                && starting[CombatAbility.Firestorm].Rank == 12, "Spellsteel source charge capacities/ranks changed");

            var teleport = starting[CombatAbility.Teleport];
            session.NextAction = Core.TickCount;
            Require(!NamedChargeSpells.Begin(owner, steel, teleport, Serial.Zero, owner.Location, Core.TickCount),
                "An invalid Teleport started");
            var landing = new Point3D(owner.X + 2, owner.Y, owner.Z);
            Require(NamedChargeSpells.Begin(owner, steel, teleport, Serial.Zero, landing, Core.TickCount),
                "Spellsteel Teleport did not start");
            ClassCombat.Stop(owner);
            Require(!ClassCombat.ResolveAction(owner, session.EffectAt) && NamedGear.Charges(steel).Contains(teleport),
                "Interrupting Teleport consumed a charge");
            CastCharge(owner, steel, teleport, Serial.Zero, landing);
            Require(owner.Location == landing, "Spellsteel did not teleport the wearer");
            CastCharge(owner, steel, starting[CombatAbility.Decrepify], target.Serial, target.Location);
            CastCharge(owner, steel, starting[CombatAbility.HolyBolt], target.Serial, target.Location);
            CastCharge(owner, steel, starting[CombatAbility.Firestorm], Serial.Zero, target.Location);
            var bolt = HolyBolts.Snapshot().Single(flight => flight.Owner == owner.Serial.Value);
            HolyBoltFlights.Tick(bolt.NextUtc, true);
            Require(HolyBolts.Snapshot().Any(flight => flight.Id == bolt.Id && flight.Frame == 1
                && flight.ItemClass == DiabloClass.Barbarian), "Holy Bolt did not travel for a non-Paladin");
            var emitter = DruidFirestorm.Snapshot().Emitters.First(flight => flight.Owner == owner.Serial.Value);
            DruidFirestorm.Tick(emitter.NextUtc, true);
            Require(DruidFirestorm.Snapshot().Emitters.Any(flight => flight.Id == emitter.Id && flight.Frame == 1
                && flight.ItemClass == DiabloClass.Barbarian), "Firestorm did not advance for a non-Druid");
            Require(NamedGear.Charges(steel).All(charge => charge.Current == starting[charge.Ability].Current - 1),
                "Spellsteel did not spend one independent charge from each cast");

            owner.Backpack.DropItem(steel);
            var skill = EquipmentRepairs.Skill(steel).Value;
            owner.Skills[skill].Cap = 120;
            owner.Skills[skill].Base = 80;
            ClassProfessions.Profiles.Confirm(owner, skill);
            RepairChecks.Workshop(owner);
            var smithVendor = TownMarkets.Profiles.At("Trammel/Britain/Smith"); RepairChecks.Approach(owner, smithVendor);
            var quote = EquipmentRepairs.Quote(owner, steel, smithVendor, durability: false, charges: 1, chargeKey: teleport.Key);
            Require(quote is { RestoreCharges: 1 } && quote.Costs.Single().Type == typeof(MagicEssence),
                "Charged Unique did not use the wand recharge cost");
            foreach (var cost in quote.Costs.Append(new RepairCost(typeof(Gold), quote.Gold)))
            {
                var resource = cost.Type.CreateInstance<Item>();
                resource.Amount = cost.Amount;
                owner.Backpack.DropItem(resource);
            }
            Require(EquipmentRepairs.Commit(quote, out _) && !EquipmentRepairs.Commit(quote, out _)
                && NamedGear.Charges(steel).All(charge => charge.Current == starting[charge.Ability].Current
                    - (charge.Ability == CombatAbility.Teleport ? 0 : 1)), "Recharge changed a different spell or accepted a stale quote");
            owner.MoveToWorld(landing, target.Map);
            session.NextAction = Core.TickCount;
            var remaining = NamedGear.Charges(steel).Single(charge => charge.Ability == CombatAbility.Teleport);
            Require(NamedGear.ChangeCharges(steel, remaining, -remaining.Current) && owner.EquipItem(steel)
                && !NamedChargeSpells.Begin(owner, steel, remaining with { Current = 0 }, Serial.Zero, new(landing.X + 1, landing.Y, landing.Z), Core.TickCount),
                "An exhausted charge pool allowed a cast");
            steel.Delete();

            foreach (var name in new[] { "Sureshrill Frost", "Nord's Tenderizer", "Hexfire" })
            {
                var item = Named(name, owner);
                Require(owner.EquipItem(item), $"Charged {name} did not equip");
                var charge = NamedGear.Charges(item).Single();
                CastCharge(owner, item, charge, Serial.Zero, target.Location);
                Require(NamedGear.Charges(item).Single().Current == charge.Current - 1,
                    $"{name} did not consume its charge");
                item.Delete();
            }
            var orb = FrozenOrbs.Snapshot().Single(projectile => projectile.Owner == owner.Serial.Value);
            FrozenOrbs.Advance(owner, orb.NextUtc, true);
            Require(FrozenOrbs.Snapshot().Any(projectile => projectile.Owner == owner.Serial.Value
                && projectile.Kind == FrozenKind.Bolt && projectile.ItemClass == DiabloClass.Barbarian),
                "Charged Frozen Orb did not emit its bolts");
            var storm = Blizzards.Snapshot().Storms.Single(effect => effect.Owner == owner.Serial.Value);
            Blizzards.Advance(owner, storm.NextUtc, true);
            Require(Blizzards.Snapshot().Storms.Any(effect => effect.Id == storm.Id && effect.Frame == 1
                && effect.ItemClass == DiabloClass.Barbarian), "Charged Blizzard did not advance");
            var heads = Hydras.Snapshot().Heads.Where(head => head.Owner == owner.Serial.Value).ToArray();
            Require(heads.Length > 0, "Charged Hydra did not spawn");
            Hydras.Advance(owner, heads[0].Source.NextUtc, true);
            Require(Hydras.Snapshot().Heads.Any(head => head.Owner == owner.Serial.Value
                && head.Source.ItemClass == DiabloClass.Barbarian), "Charged Hydra could not retain its non-Sorceress caster");
            var mesh = Named("Arachnid Mesh", owner);
            Require(owner.EquipItem(mesh), "Arachnid Mesh did not equip");
            CastCharge(owner, mesh, NamedGear.Charges(mesh).Single(), Serial.Zero, owner.Location);
            Venoms.Prune();
            Require(Venoms.State(owner) is { ItemClass: DiabloClass.Barbarian, Rank: 3 },
                "Charged Venom did not stay active on a non-Assassin");
            Require(NecromancerEffects.ManaBalance256(owner) == mana, "A charged spell spent player mana");
        }
        finally { target.Delete(); owner.Delete(); }
    }

    private static void CastCharge(PlayerMobile owner, Item item, NamedCharge charge, Serial selected, Point3D point)
    {
        var session = ClassCombat.For(owner);
        session.NextAction = Core.TickCount;
        Require(NamedChargeSpells.Begin(owner, item, charge, selected, point, Core.TickCount)
            && ClassCombat.ResolveAction(owner, session.EffectAt), $"Could not cast charged {charge.Ability}");
    }

    private static (uint Owner, SavedSummon[] Pets) ChargedSummons()
    {
        var owner = GearWearer(DiabloClass.Amazon);
        new Account("named-charged-summons", Guid.NewGuid().ToString("N"))[0] = owner;
        FixtureSpace.Corridor(owner, 6210, 28, 3530);
        NecromancerEffects.SetMana256(owner, 0);
        var start = owner.Location;
        Point3D Spot(int dx) => new(start.X + dx,start.Y,start.Z);
        Item Equip(string name)
        {
            var item = Named(name, owner);
            Require(owner.EquipItem(item), $"Could not equip {name} for its summon charge");
            return item;
        }
        void Summon(Item item, CombatAbility ability, Point3D point, Serial target=default)
        {
            var charge = NamedGear.Charges(item).Single(pool=>pool.Ability==ability);
            CastCharge(owner,item,charge,target,point);
            Require(NamedGear.Charges(item).Single(pool=>pool.Ability==ability).Current==charge.Current-1,
                $"{ability} did not spend one charge");
        }

        var metalgrid = Equip("Metalgrid");
        var original = new Longsword();
        ClassGear.Profiles.Convert(original,99,GearRarity.Normal,new Random(441));
        original.MoveToWorld(Spot(2),owner.Map);
        var ironCharge = NamedGear.Charges(metalgrid).Single(pool=>pool.Ability==CombatAbility.IronGolem);
        var action = ClassCombat.For(owner);
        action.NextAction = Core.TickCount;
        Require(NamedChargeSpells.Begin(owner,metalgrid,ironCharge,original.Serial,original.Location,Core.TickCount),
            "Metalgrid would not target a metal item on the ground");
        owner.Backpack.DropItem(original);
        Require(!ClassCombat.ResolveAction(owner,action.EffectAt) && NamedGear.Charges(metalgrid).Contains(ironCharge)
            && original.Parent==owner.Backpack,"Metalgrid consumed an item or charge after the target was moved");
        original.MoveToWorld(Spot(2),owner.Map);
        Summon(metalgrid,CombatAbility.IronGolem,original.Location,original.Serial);
        var iron = NecromancerGolems.For(owner).OfType<IronGolemBody>().Single();
        Require(original.Parent==iron && iron.Prepared.Recipe.Rank==22 && iron.Permitted(owner)
            && PersistentMinions.Active(owner,iron),"Metalgrid did not keep the exact metal original or its charged owner and rank");

        var bloodmoon = Equip("Bloodmoon");
        Summon(bloodmoon,CombatAbility.BloodGolem,Spot(4));
        var blood = NecromancerGolems.For(owner).OfType<BloodGolemWorldBody>().Single();
        Require(iron.Deleted && original.Deleted && blood.CapturedValues.Rank==15 && blood.CapturedHardRank==0
            && blood.Permitted(owner) && PersistentMinions.Active(owner,blood),"Bloodmoon failed to replace the golem or granted hard points");
        owner.Backpack.DropItem(bloodmoon);
        Require(blood.Permitted(owner) && PersistentMinions.Active(owner,blood),"Blood Golem disappeared when Bloodmoon was unequipped");

        var peace = Equip("Nature's Peace");
        Summon(peace,CombatAbility.OakSage,Spot(2));
        var oak = DruidSpirits.Oaks(owner).Single();
        Require(oak.Prepared.Birth.Rank==5 && DruidOakAuras.Pulse(oak,TimedEffects.Now),"Nature's Peace did not summon an active Oak Sage");
        owner.Backpack.DropItem(peace);
        var wisp = Equip("Wisp");
        Summon(wisp,CombatAbility.HeartOfWolverine,Spot(3));
        var heart = DruidSpirits.Hearts(owner).Single();
        Require(oak.Deleted && DruidWolverineAuras.Pulse(heart,TimedEffects.Now),"Wisp did not replace the prior spirit or apply its aura");
        Summon(wisp,CombatAbility.SpiritOfBarbs,Spot(3));
        var barbs = DruidSpirits.Barbs(owner).Single();
        Require(heart.Deleted && barbs.Prepared.Birth.Rank==7,"Wisp's Spirit of Barbs used the wrong roster slot or skill rank");
        owner.Backpack.DropItem(wisp);

        var carrion = Equip("Carrion Wind");
        Summon(carrion,CombatAbility.PoisonCreeper,Spot(5));
        var vine = owner.AllFollowers.OfType<DruidCreeperBody>().Single();
        Require(vine.Prepared.Snapshot.Birth.Rank==21 && PersistentMinions.Active(owner,vine),"Carrion Wind lost its charged Poison Creeper rank or owner");
        var cranebeak = Equip("Cranebeak");
        Summon(cranebeak,CombatAbility.Raven,Spot(7));
        var raven = DruidRavens.For(owner).Single();
        Require(raven.Location==Spot(7) && raven.Prepared.Birth.Rank==8 && PersistentMinions.Active(owner,raven),
            "Cranebeak lost the Raven aim, birth rank or owner");
        Summon(cranebeak,CombatAbility.Raven,Spot(8));
        var recast = DruidRavens.For(owner).Single();
        Require(raven.Deleted && recast.Location==Spot(8) && recast.Prepared.Birth.Rank==8,
            "Cranebeak failed to replace the flock at the new aim point");
        raven = recast;
        owner.Backpack.DropItem(cranebeak);

        var bow = Equip("Bloodraven's Charge");
        var corpse = ReviveCastChecks.Die(owner);
        var revived = ReviveOriginals.Find(corpse);
        Summon(bow,CombatAbility.Revive,corpse.Location,corpse.Serial);
        Require(ReviveNativeActivation.State(revived)?.Setup.Rank==5 && revived.ControlMaster==owner
            && PersistentMinions.Active(owner,revived), "Blood Raven's Charge did not revive the original monster");
        Require(NecromancerEffects.ManaBalance256(owner)==0,"A charged summon spent mana");
        owner.Backpack.DropItem(bow);
        var returned = TombReaver(owner);

        return (owner.Serial.Value, new[]
        {
            new SavedSummon(blood.Serial.Value,blood.GetType().Name,15),
            new SavedSummon(barbs.Serial.Value,barbs.GetType().Name,7),
            new SavedSummon(vine.Serial.Value,vine.GetType().Name,21),
            new SavedSummon(raven.Serial.Value,raven.GetType().Name,8),
            new SavedSummon(revived.Serial.Value,revived.GetType().Name,5),
            new SavedSummon(returned.Serial.Value,returned.GetType().Name,1,PersistentMinions.Profiles.Find(returned).ExpiresUtc)
        });
    }

    private static ReturnedSkeleton TombReaver(PlayerMobile owner)
    {
        var weapon = Named("Tomb Reaver", owner);
        Require(owner.EquipItem(weapon) && ClassGear.Bonus(owner,"reanimate") == 10,
            "Tomb Reaver did not supply its equipped reanimation chance");
        var victim = new Skeleton();
        victim.MoveToWorld(new(owner.X+1,owner.Y,owner.Z),owner.Map);
        victim.AIObject?.AITimer.Stop();
        Corpse corpse = null;
        var hook = ClassLootHooks.CreatureDied;
        ClassLootHooks.CreatureDied = (actor, container) =>
        {
            if (actor == victim && container is Corpse body)
            {
                corpse = body;
                CorpseSkillRules.Capture(actor, corpse);
                RewardLife.Process(actor, corpse, new FirstRoll());
                corpse.DropItem(new Gold(1));
            }
            hook?.Invoke(actor, container);
        };
        try
        {
            owner.DoHarmful(victim,true);
            victim.Damage(victim.Hits+1,owner);
            CombatDamage.Finish(victim,owner);
        }
        finally { ClassLootHooks.CreatureDied = hook; }
        var returned = owner.AllFollowers.OfType<ReturnedSkeleton>().SingleOrDefault();
        Require(corpse is { SanctuaryConsumed: true } && corpse.GetAmount(typeof(Gold)) >= 1
            && returned is { Alive: true, NoKillAwards: true } && returned.ControlMaster == owner
            && PersistentMinions.Profiles.Find(returned)?.ExpiresUtc > TimedEffects.Now.AddSeconds(50)
            && PersistentMinions.Active(owner,returned),
            "Tomb Reaver's kill did not leave loot and one temporary allied Returned");
        Require(ReturnedSkeleton.TryRaise(new(victim,corpse,owner,1,0,0), new FirstRoll()) == null,
            "Tomb Reaver raised the same corpse twice");
        owner.Backpack.DropItem(weapon);
        Require(ClassGear.Bonus(owner,"reanimate") == 0 && returned.Permitted(owner),
            "Tomb Reaver still triggered out of the backpack or retired an existing Returned");
        return returned;
    }

    private static void ExpandedItemEffects()
    {
        var owner = GearWearer(DiabloClass.Barbarian);
        FixtureSpace.Corridor(owner, 6180, 20, 3540);
        var enemy = new SolenEncounter("RedWorker") { CantWalk = true };
        enemy.MoveToWorld(new(owner.X + 1, owner.Y, owner.Z), owner.Map);
        var hit = PlayerBasicContact.HitRoll;
        var block = SourceBlocking.BlockRoll;
        try
        {
            foreach (int id in BalanceCatalog.Read<int>("named-combat-proc-skills"))
                Require(NamedItemProcs.RequireSkill(id).Id == id, "Invalid item spell route " + id);
            NecromancerEffects.SetMana256(owner, 0);

            foreach (var (name, ability, rank) in new[]
            {
                ("Witherstring", CombatAbility.MagicArrow, 3),
                ("Rimeraven", CombatAbility.ExplodingArrow, 3)
            })
            {
                var bow = Named(name, owner);
                Require(owner.EquipItem(bow), $"Could not equip {name}");
                var point = new Point3D(owner.X + 4, owner.Y, owner.Z);
                var action = ClassCombat.For(owner);
                action.NextAction = Core.TickCount;
                Require(ClassCombat.Perform(owner, CombatAbility.BasicAttack, null, point, Core.TickCount)
                    && ClassCombat.ResolveAction(owner, action.EffectAt),
                    $"{name} did not launch its intrinsic arrow from Basic Attack.");
                Require(WeaponMissiles.Snapshot().Flights.Any(flight => flight.Owner == owner.Serial.Value
                    && flight.Ability == ability && flight.SkillRank == rank), $"Wrong intrinsic missile for {name}.");
                WeaponMissiles.Cancel(owner);
                bow.Delete();
            }

            var moonfall = Named("Moonfall", owner);
            Require(owner.EquipItem(moonfall), "Moonfall did not equip");
            var meteorCharge = NamedGear.Charges(moonfall).Single();
            CastCharge(owner, moonfall, meteorCharge, Serial.Zero, new(owner.X + 4, owner.Y, owner.Z));
            Require(FireGround.Snapshot().Meteors.Any(m => m.Owner == owner.Serial.Value
                && m.ItemClass == DiabloClass.Barbarian && m.Rank == meteorCharge.Rank)
                && NamedGear.Charges(moonfall).Single().Current == meteorCharge.Current - 1,
                "Charged Meteor lost its rank, owner, or charge count");
            moonfall.Delete();

            var axe = Named("Coldkill", owner);
            Require(owner.EquipItem(axe), "Coldkill did not equip");
            PlayerItemProcs.InitializeActor(owner, SuccessfulProcSeed(10, 10));
            PlayerBasicContact.HitRoll = () => 0;
            SourceBlocking.BlockRoll = n => n - 1;
            using var enabled = PlayerItemProcWorld.Candidate(owner);
            var session = ClassCombat.For(owner);
            session.NextAction = Core.TickCount;
            Require(ClassCombat.Perform(owner, CombatAbility.BasicAttack, enemy, enemy.Location, Core.TickCount)
                && ClassCombat.ResolveAction(owner, session.EffectAt), "Coldkill attack failed");
            Require(SorceressSpellMissiles.Snapshot().Flights.Any(flight => flight.Owner == owner.Serial.Value
                && flight.Ability == CombatAbility.IceBlast && flight.Rank == 10
                && flight.PlayerItemClass == DiabloClass.Barbarian), "On-striking Ice Blast did not fire at the saved rank");
            Require(EliteCombat.Damage(enemy, owner, physical: 12, weapon: true) > 0
                && SorceressSpellMissiles.Snapshot().Flights.Count(flight => flight.Owner == owner.Serial.Value
                    && flight.Ability == CombatAbility.FrostNova && flight.Rank == 5
                    && flight.PlayerItemClass == DiabloClass.Barbarian) == 64,
                "When-struck Frost Nova did not emit its full ring");
            axe.Delete();

            var azurewrath = NamedGear.Create("unique/301", 99, new FirstRoll(), identified: true);
            owner.Backpack.DropItem(azurewrath);
            Require(owner.EquipItem(azurewrath), "Azurewrath did not equip");
            PaladinAuras.TrackEquipmentAura(owner);
            PaladinAuras.TickEquipmentAuras(TimedEffects.Now, true);
            Require(PaladinAuras.Effect(owner, CombatAbility.Sanctuary) is { Rank: >= 10 and <= 13 }
                && NecromancerEffects.ManaBalance256(owner) == 0,
                "Azurewrath did not supply its rolled Sanctuary aura without mana");
            owner.Backpack.DropItem(azurewrath);
            ClassGear.Refresh(owner);
            Require(PaladinAuras.Effect(owner, CombatAbility.Sanctuary) == null, "Azurewrath aura remained after unequip");

            var widowmaker = NamedGear.Create("unique/331",99,new FirstRoll(),identified:true);
            owner.Backpack.DropItem(widowmaker);
            Require(owner.EquipItem(widowmaker), "Widowmaker did not equip");
            var grant = NamedChargeSpells.Activations(widowmaker).Single();
            Require(grant is { Ability: CombatAbility.GuidedArrow, UsesMana: true }
                && !NamedGear.Charges(widowmaker).Any(), "Widowmaker's granted arrow was treated as a charge pool");
            var aim = new Point3D(owner.X+4,owner.Y,owner.Z);
            session.NextAction = Core.TickCount;
            Require(!NamedChargeSpells.Begin(owner,widowmaker,grant,Serial.Zero,aim,Core.TickCount),
                "Widowmaker used Guided Arrow without enough mana");
            NecromancerEffects.SetMana256(owner,owner.ManaMax*256);
            int before = NecromancerEffects.ManaBalance256(owner);
            owner.Use(widowmaker);
            Require(owner.Target != null,"Widowmaker did not offer Guided Arrow through item use");
            owner.Target.Invoke(owner,enemy);
            Require(session.PendingNamedCharge != null, "Widowmaker's target did not start the cast");
            Require(ClassCombat.ResolveAction(owner,session.EffectAt), "Widowmaker's cast did not release");
            Require(WeaponMissiles.Snapshot().Flights.Any(flight => flight.Owner == owner.Serial.Value
                    && flight.Ability == CombatAbility.GuidedArrow && flight.SkillRank == grant.Rank)
                && NecromancerEffects.ManaBalance256(owner) == before-SkillMechanics.Values(owner,CombatAbility.GuidedArrow,grant.Rank).Mana256,
                "Widowmaker failed to cast the granted Guided Arrow at its rolled rank and mana cost");
        }
        finally
        {
            PlayerBasicContact.HitRoll = hit;
            SourceBlocking.BlockRoll = block;
            WeaponMissiles.Cancel(owner);
            SorceressSpellMissiles.Cancel(owner);
            FireGround.Cancel(owner);
            enemy.Delete();
            owner.Delete();
        }
    }

    private static void WarlockItemProcs()
    {
        var owner = GearWearer(DiabloClass.Barbarian);
        FixtureSpace.Corridor(owner, 6180, 20, 3540);
        var enemy = new GoatmanNpcContactChecks.Recipient { CantWalk = true, NoKillAwards = true };
        enemy.SetHits(30000);
        enemy.Hits = enemy.HitsMax;
        enemy.MoveToWorld(new(owner.X + 1, owner.Y, owner.Z), owner.Map);
        enemy.AIObject?.AITimer.Stop();
        var hit = PlayerBasicContact.HitRoll;
        var block = SourceBlocking.BlockRoll;
        var observed = PlayerItemProcWorld.Observed;
        var visits = new List<PlayerProcWorldVisit>();
        try
        {
            var ring = NamedGear.Create("unique/416", 99, new FirstRoll(), true);
            var amulet = NamedGear.Create("unique/417", 99, new FirstRoll(), true);
            var dagger = new Dagger();
            ClassGear.Profiles.Convert(dagger, 99, GearRarity.Normal, new Random(173));
            owner.Backpack.DropItem(dagger);
            Require(owner.EquipItem(dagger), "Could not equip Warlock proc fixture weapon");
            string[] codes = ["extra-mag", "dmg%", "extra-fire", "extra-cold", "extra-ltng", "extra-pois"];
            var definition = NamedGear.Catalog.Item("unique/416");
            var (key, property) = NamedPropertyRuntime.Templates(definition).Single(p => p.Property.Code == "magdam-rand");
            var roll = ClassGear.State(ring).NamedProperties.Single(p => p.Key == key);
            Require(roll is { Maximum: 0, Value: 3 } && NamedGear.Bonus(ring, "extra-mag") == 3,
                "Opalvein's first random damage bonus did not reach normal equipment bonuses");
            for (int choice = 0; choice < codes.Length; choice++)
            {
                var selected = roll with { Maximum = choice, Value = choice == 1 ? 20 : 3 };
                NamedPropertyRuntime.Validate(property, selected);
                Require(codes.Count(code => NamedPropertyRuntime.Bonus(property, selected, code, 99) != 0) == 1
                    && NamedPropertyRuntime.Bonus(property, selected, codes[choice], 99) == selected.Value,
                    "Opalvein projected a damage bonus from the wrong saved branch");
            }

            NecromancerEffects.SetMana256(owner, 0);
            PlayerBasicContact.HitRoll = () => 0;
            SourceBlocking.BlockRoll = n => n - 1;
            using var enabled = PlayerItemProcWorld.Candidate(owner);
            PlayerItemProcWorld.Observed = visit =>
            {
                if (visit.Owner == owner.Serial.Value) { visits.Add(visit); }
            };
            var session = ClassCombat.For(owner);
            PlayerItemProcs.InitializeActor(owner, SuccessfulProcSeed(2, 4));
            foreach (var item in new[] { ring, amulet })
            {
                owner.Backpack.DropItem(item);
                Require(owner.EquipItem(item), "Warlock proc item did not equip");
                ClassGear.Refresh(owner);
                Require(PlayerItemProcs.Provider(item.Serial.Value) != null, $"{item.Name} did not enroll");
                session.NextAction = Core.TickCount;
                Require(ClassCombat.Perform(owner, CombatAbility.BasicAttack, enemy, enemy.Location, Core.TickCount)
                    && ClassCombat.ResolveAction(owner, session.EffectAt), "Warlock item proc attack failed");
                owner.Backpack.DropItem(item);
            }
            Require(FlameWaveWorld.For(owner).Length == 1 && MiasmaChainWorld.For(owner).Length == 1,
                $"Expected one Flame Wave and one Miasma Chain from attacks: {JsonSerializer.Serialize(visits)}");
            var wave = FlameWaveWorld.For(owner).Single();
            var chain = MiasmaChainWorld.For(owner).Single();
            Require(wave.Birth is { ItemCasterClass: DiabloClass.Barbarian, Numbers.Rank: 15 }
                && chain.Birth is { ItemCasterClass: DiabloClass.Barbarian, Numbers.Rank: 19 }
                && NecromancerEffects.ManaBalance256(owner) == 0,
                "Warlock item proc did not use its saved rank and caster class without mana");
            var waveAdvance = FlameWaveWorld.TickPrepared(wave.CreatedUtc.AddMilliseconds(1000), true, owner.Serial.Value);
            var chainAdvance = MiasmaChainWorld.TickPrepared(chain.CreatedUtc.AddMilliseconds(540), true, owner.Serial.Value);
            var cloudAdvance = MiasmaChainWorld.TickPrepared(chain.CreatedUtc.AddMilliseconds(580), true, owner.Serial.Value);
            Require(waveAdvance is { Fault: null, HeadContacts: > 0 }
                && chainAdvance is { Fault: null, DirectDamaged: > 0 } && cloudAdvance is { Fault: null, Clouds: > 0 },
                $"Warlock item effects lost damage or cloud generation: {waveAdvance} {chainAdvance} {cloudAdvance}");
        }
        finally
        {
            PlayerBasicContact.HitRoll = hit;
            SourceBlocking.BlockRoll = block;
            PlayerItemProcWorld.Observed = observed;
            FlameWaveWorld.Clear(owner);
            MiasmaWorld.Clear(owner);
            enemy.Delete();
            owner.Delete();
        }
    }

    private static SavedWolf Wolfhowl()
    {
        var owner = GearWearer(DiabloClass.Barbarian);
        FixtureSpace.Corridor(owner, 6180, 20, 3540);
        var enemy = new SolenEncounter("RedWorker") { CantWalk = true };
        enemy.MoveToWorld(new(owner.X+1,owner.Y,owner.Z),owner.Map);
        enemy.AIObject?.AITimer.Stop();
        var hit = DruidChargedAttacks.HitRoll;
        var block = SourceBlocking.BlockRoll;
        bool keep = false;
        try
        {
            var helm = Named("Wolfhowl", owner);
            Require(owner.EquipItem(helm), "Wolfhowl did not equip on a Barbarian");
            var activations = NamedChargeSpells.Activations(helm).ToArray();
            var wolf = activations.Single(a => a.Ability == CombatAbility.SummonDireWolf);
            var form = activations.Single(a => a.Ability == CombatAbility.Werewolf);
            var rage = activations.Single(a => a.Ability == CombatAbility.FeralRage);
            int lycan = NamedChargeSpells.GrantRank(owner,CombatAbility.Lycanthropy);
            Require(activations.Length == 3 && lycan is >= 3 and <= 6
                && ClassCreation.Profiles.GetRank(owner.Serial,"druid.werewolf") == 0
                && SkillMechanics.Rank(owner,CombatAbility.Werewolf) == form.Rank,
                "Wolfhowl grants did not expose the two active abilities and the passive");
            NecromancerEffects.SetMana256(owner,0);
            CastCharge(owner,helm,wolf,Serial.Zero,new(owner.X+3,owner.Y,owner.Z));
            var body = DruidDireWolves.For(owner).Single();
            Require(body.Prepared.Snapshot.Birth.Rank == wolf.Rank && body.Permitted(owner)
                && PersistentMinions.Active(owner,body) && NecromancerEffects.ManaBalance256(owner) == 0
                && NamedGear.Charges(helm).Single().Current == wolf.Current-1,
                "Wolfhowl Dire Wolf did not keep the charged rank/ownership or consumed mana");
            NecromancerEffects.SetMana256(owner,owner.ManaMax * 256);
            CastCharge(owner,helm,form,Serial.Zero,owner.Location);
            Require(DruidPlayerForms.State(owner) is { ItemClass: DiabloClass.Barbarian } state
                && state.Form.Rank == form.Rank && state.Form.LycanthropyRank == lycan,
                "Wolfhowl did not shift or use the Lycanthropy bonus");
            var weapon = new Dagger();
            ClassGear.Profiles.Convert(weapon,99,GearRarity.Normal,new Random(173));
            owner.Backpack.DropItem(weapon);
            Require(owner.EquipItem(weapon), "Wolfhowl fixture weapon");
            DruidChargedAttacks.HitRoll = () => 0;
            SourceBlocking.BlockRoll = count => count-1;
            CastCharge(owner,helm,rage,enemy.Serial,enemy.Location);
            Require(DruidAttackCharges.State(owner,CombatAbility.FeralRage) != null,
                "Feral Rage did not apply its on-hit build-up outside the Druid class");
            owner.Backpack.DropItem(helm);
            ClassGear.Refresh(owner);
            Require(DruidPlayerForms.State(owner) == null && DruidAttackCharges.State(owner,CombatAbility.FeralRage) == null
                && SkillMechanics.Rank(owner,CombatAbility.Werewolf) == 0 && !body.Deleted,
                "Unequipping Wolfhowl did not remove its form and skills or caused the paid wolf to disappear");
            new Account("named-wolfhowl",Guid.NewGuid().ToString("N"))[0] = owner;
            keep = true;
            return new(owner.Serial.Value,body.Serial.Value,wolf.Rank);
        }
        finally
        {
            DruidChargedAttacks.HitRoll = hit;
            SourceBlocking.BlockRoll = block;
            DruidPlayerForms.Clear(owner);
            enemy.Delete();
            if (!keep) { owner.Delete(); }
        }
    }

    private static void Sling()
    {
        var owner = GearWearer(DiabloClass.Amazon);
        try
        {
            owner.MoveToWorld(CombatPractice.FindFloor(Map.Trammel,1382,1495),Map.Trammel);
            var ring = Named("Sling",owner);
            owner.Use(ring);
            Require(TownPortals.For(owner) == null && owner.EquipItem(ring), "Sling opened a portal in the backpack or did not equip");
            int mana=NecromancerEffects.ManaBalance256(owner);
            owner.Use(ring);
            var pair=TownPortals.For(owner);
            Require(pair != null && ring.Parent == owner && NecromancerEffects.ManaBalance256(owner) == mana
                && !NamedGear.Charges(ring).Any(), "Sling did not use the normal two-way portal as a reusable spell");
            owner.MoveToWorld(pair.Field.Location,pair.Field.Map);
            Require(TownPortals.Travel(owner,pair.Field) && TownPortals.Travel(owner,pair.Town)
                && TownPortals.For(owner) == null && pair.Field.Deleted && pair.Town.Deleted, "Sling did not follow the standard return trip");
        }
        finally { TownPortals.Close(owner.Serial); owner.Delete(); }
    }

    private static void Medusa()
    {
        var owner=GearWearer(DiabloClass.Barbarian);
        FixtureSpace.Corridor(owner,6180,20,3540);
        var enemy=new GoatmanNpcContactChecks.Recipient { CantWalk=true, NoKillAwards=true };
        enemy.SetHits(30000);
        enemy.Hits=enemy.HitsMax;
        enemy.MoveToWorld(new(owner.X+2,owner.Y,owner.Z),owner.Map);
        enemy.AIObject?.AITimer.Stop();
        try
        {
            var shield=Named("Medusa's Gaze",owner);
            Require(owner.EquipItem(shield), "Medusa's Gaze did not equip");
            int health=SkillHealth.Balance256(enemy);
            owner.Kill();
            var flights=SorceressSpellMissiles.Snapshot().Flights.Where(f => f.Owner==owner.Serial.Value).ToArray();
            Require(!owner.Alive && flights.Length==64 && flights.All(f => f is
                { PlayerDeathNova:true, PlayerItemClass:DiabloClass.Barbarian, Ability:CombatAbility.Nova, Rank:44 }),
                "Medusa's Gaze did not release its level 44 Nova on death");
            SorceressSpellMissiles.Tick(flights[0].NextUtc.AddMilliseconds(600),true);
            Require(SkillHealth.Balance256(enemy)<health, "Medusa's death Nova did not damage the nearby enemy");
        }
        finally { SorceressSpellMissiles.Cancel(owner); enemy.Delete(); owner.Delete(); }
    }

    private static void GrantedStreams(NetState network)
    {
        var owner=GearWearer(DiabloClass.Barbarian);
        FixtureSpace.Corridor(owner,6180,20,3540);
        var account=FixtureNetwork.Authenticate(network,owner,"named-streams-");
        try
        {
            foreach(var (name, ability) in new[] { ("Flamebellow",CombatAbility.Inferno), ("Frostwind",CombatAbility.ArcticBlast) })
            {
                var item=Named(name,owner);
                Require(owner.EquipItem(item), $"{name} did not equip");
                NecromancerEffects.SetMana256(owner,owner.ManaMax*256);
                int mana=NecromancerEffects.ManaBalance256(owner);
                var point=new Point3D(owner.X+5,owner.Y,owner.Z);
                owner.Use(item);
                Require(owner.Target != null, $"{name} did not prompt for aim through item use");
                owner.Target.Invoke(owner,new LandTarget(point,owner.Map));
                var cast=PlayerInfernoModes.State(owner);
                Require(cast is { } && cast.Ability==ability && cast.Grant==item && NecromancerEffects.ManaBalance256(owner)<mana,
                    $"{name} did not begin its mana-funded channel");
                PlayerInfernoModes.Advance(owner,cast.EpochUtc.AddMilliseconds(760));
                int rank=SkillMechanics.Rank(owner,ability);
                bool emitted=ability==CombatAbility.Inferno
                    ? SorceressSpellMissiles.Snapshot().Flights.Any(f => f.Owner==owner.Serial.Value
                        && f.Ability==ability && f.PlayerItemClass==DiabloClass.Barbarian && f.Rank==rank)
                    : DruidArcticStream.Snapshot().Missiles.Any(f => f.Owner==owner.Serial.Value
                        && f.ItemClass==DiabloClass.Barbarian && f.Rank==rank);
                Require(emitted, $"{name} did not emit the granted stream");
                owner.Backpack.DropItem(item);
                PlayerInfernoModes.Advance(owner,cast.EpochUtc.AddMilliseconds(800));
                Require(PlayerInfernoModes.State(owner)==null && SkillMechanics.Rank(owner,ability)==0,
                    $"{name} retained its channel or skill after unequip");
            }
        }
        finally
        {
            PlayerInfernoModes.Cancel(owner);
            SorceressSpellMissiles.Cancel(owner);
            network.Mobile=null; owner.NetState=null;
            account.Delete();
            owner.Delete();
        }
    }

    private static void DirectGrants()
    {
        int[] ids = [16, 17, 20, 35, 66, 108, 111, 131, 152, 154, 169, 172, 191, 194, 310, 350, 361, 368, 389, 414];
        foreach (int id in ids)
        {
            var definition = NamedGear.Catalog.Item($"unique/{id}");
            var skills = NamedPropertyRuntime.Templates(definition).Where(template => template.Property.Code == "skill")
                .Select(template => (template.Key, Skill: SkillMechanics.All.Single(skill =>
                    string.Equals(skill.SourceKey, template.Property.Parameter?.ToString(), StringComparison.OrdinalIgnoreCase)
                    || skill.SourceId.ToString() == template.Property.Parameter?.ToString()))).ToArray();
            var wearer = GearWearer(skills[0].Skill.CharacterClass);
            try
            {
                var item = NamedGear.Create(definition.Id, 99, new Random(id), true);
                EquipAppearance(item, wearer, definition.Id);
                Require(wearer.EquipItem(item), $"Could not wear {definition.Name} on its skill's class");
                var rolls = ClassGear.State(item).NamedProperties;
                foreach (var (key, skill) in skills)
                {
                    Require(ClassCreation.Profiles.GetRank(wearer.Serial, skill.TalentId) == 0
                        && SkillMechanics.Rank(wearer, skill.Ability) >= rolls.Single(roll => roll.Key == key).Value,
                        $"Missing unlearned {skill.TalentId} from {definition.Name}");
                }
                if (id == 414)
                    Require(WarlockCombat.Available(wearer, CombatAbility.BindDemon) && BindDemonPrepared.Capture(wearer).HardRank == 0,
                        "Bloodpact Shard should enable Bind Demon without allocating hard points");
                wearer.Backpack.DropItem(item);
                foreach (var (_, skill) in skills)
                    Require(SkillMechanics.Rank(wearer, skill.Ability) == 0, $"{definition.Name} kept granting {skill.TalentId} after removal");
            }
            finally { wearer.Delete(); }
        }
    }

    private static void GrimoireDrops()
    {
        var lazarus=new ArchbishopLazarus(CampaignArenas.All.Single(arena=>arena.IsLazarus));
        var queen=new SolenEncounter(SolenRole.RedQueen);
        var wrong=new WrongEncounter("Glokurg");
        var warlock=GearWearer(DiabloClass.Warlock);
        var outsider=GearWearer(DiabloClass.Barbarian);
        try
        {
            Require(GrimoireEquipment.Eligible(lazarus,50)&&!GrimoireEquipment.Eligible(lazarus,49)
                &&!GrimoireEquipment.Eligible(queen,50)&&!GrimoireEquipment.Eligible(wrong,58),
                "Grimoire loot did not honor Super Unique and level boundaries");
            var normal=NamedGear.Catalog.Item("unique/135");
            var basis=GearDrops.Base(normal.BaseCode);
            int[] unique=[1024,0,0,0];
            var book=GearDrops.Generate(basis,50,0,new FirstRoll(),unique,includeGrimoires:true);
            Require(book is WarlockGrimoire && ClassGear.State(book) is { Identified:false, Roll.ItemLevel:50 },
                "The eligible existing Unique roll did not produce a Grimoire at level 50");
            book?.Delete();
            var normalItem=GearDrops.Generate(basis,50,0,new FirstRoll(),unique);
            Require(normalItem is not WarlockGrimoire,"Grimoires escaped the boss pool");
            normalItem?.Delete();

            var wrath=Named("Measured Wrath",warlock);
            outsider.Backpack.DropItem(wrath);
            Require(!outsider.EquipItem(wrath),"Another class could equip a Warlock book");
            warlock.Backpack.DropItem(wrath);
            Require(warlock.EquipItem(wrath)&&SkillMechanics.Rank(warlock,CombatAbility.RingOfFire)>0,
                "Measured Wrath failed to grant Ring of Fire to a Warlock");
            FixtureSpace.Corridor(warlock,6180,20,3540);
            var enemy=new SolenEncounter("RedWorker"){CantWalk=true};
            enemy.MoveToWorld(new(warlock.X+1,warlock.Y,warlock.Z),warlock.Map);
            try
            {
                NecromancerEffects.SetMana256(warlock,0);
                ClassGear.Refresh(warlock);
                using var candidate=PlayerItemProcWorld.Candidate(warlock);
                PlayerItemProcs.InitializeActor(warlock,SuccessfulProcSeed(5));
                PlayerItemProcWorld.ReceiveWeaponHit(enemy,warlock,false,TimedEffects.Now);
                Require(RingOfFireWorld.Snapshot().Flights.Any(f=>f.Owner==warlock.Serial.Value)
                    &&NecromancerEffects.ManaBalance256(warlock)==0,"Measured Wrath's reactive Ring of Fire did not cast for free");
            }
            finally { RingOfFireWorld.Clear(warlock); enemy.Delete(); }
        }
        finally { lazarus.Delete(); queen.Delete(); wrong.Delete(); warlock.Delete(); outsider.Delete(); }
    }

    private static void RandomSkillGrant()
    {
        var wearer = GearWearer(DiabloClass.Sorceress);
        try
        {
            var robe = NamedGear.Create("unique/358", 99, new FirstRoll(), true);
            var template = NamedGear.Catalog.Item("unique/358").Properties.Single(p => p.Code == "skill-rand");
            var roll = ClassGear.State(robe).NamedProperties.Single(p => p.Key == "p/" + template.Slot);
            Require(roll.Value == 3 && roll.Maximum == SkillMechanics.For(CombatAbility.FireBolt).SourceId
                && NamedGear.PropertyText(template, roll, 99) == "+3 to Fire Bolt (Sorceress only)",
                "Ormus' Robes lost its random skill choice or tooltip");
            wearer.Backpack.DropItem(robe);
            Require(wearer.EquipItem(robe) && SkillMechanics.Rank(wearer, CombatAbility.FireBolt) == 3
                && SkillMechanics.Rank(wearer, CombatAbility.Warmth) == 0, "Ormus' Robes did not grant only the saved skill");
        }
        finally { wearer.Delete(); }

        var warlock = GearWearer(DiabloClass.Warlock);
        try
        {
            var boots = NamedGear.Create("unique/413", 99, new FirstRoll(), true);
            var tree = ClassGear.State(boots).NamedProperties.Single(p => p.Key == "p/1");
            var skills = BalanceCatalog.Read<NamedSkillBinding>("named-skill-bindings");
            string selected = skills.First(skill => skill.SourceTab == tree.Maximum).TalentId;
            Require(tree.Value == 1 && tree.Maximum == 21 && ClassCreation.Profiles.TryTrain(warlock.Serial, selected, out _),
                "Wraithstep tree or trained skill fixture");
            Require(NamedSkills.Rank(warlock, selected) == 1, "Unequipped Wraithstep granted a rank");
            warlock.Backpack.DropItem(boots);
            Require(warlock.EquipItem(boots) && NamedSkills.Rank(warlock, selected) == 2,
                "Wraithstep did not increase the learned skill in its rolled tree");
            string unlearned = skills.First(skill => skill.SourceTab == tree.Maximum && skill.TalentId != selected).TalentId;
            Require(NamedSkills.Rank(warlock, unlearned) == 0, "Wraithstep unlocked an unlearned skill");
        }
        finally { warlock.Delete(); }
    }

    private static void AmplifyOnStriking()
    {
        var wearer = HellslayerChecks.Owner(DiabloClass.Barbarian, 3450);
        var target = HellslayerChecks.Target(wearer);
        var neighbor = HellslayerChecks.Target(wearer, 2);
        var rabbit = new Rabbit();
        rabbit.MoveToWorld(new(wearer.X + 1, wearer.Y + 1, wearer.Z), wearer.Map);
        var hit = PlayerBasicContact.HitRoll;
        var block = SourceBlocking.BlockRoll;
        try
        {
            var dagger = new Dagger();
            ClassGear.Profiles.Convert(dagger, 99, GearRarity.Normal, new Random(173));
            wearer.Backpack.DropItem(dagger);
            Require(wearer.EquipItem(dagger), "Could not equip the striking fixture's weapon");
            var item = Named("Atma's Scarab", wearer);
            Require(wearer.EquipItem(item), "Could not equip Atma's Scarab");
            ClassGear.Refresh(wearer);
            Require(PlayerItemProcs.Provider(item.Serial.Value) != null, "Atma's Scarab did not enroll");
            PlayerItemProcs.InitializeActor(wearer, SuccessfulProcSeed(5));
            PlayerBasicContact.HitRoll = () => 0;
            SourceBlocking.BlockRoll = n => n - 1;
            NecromancerEffects.SetMana256(wearer, 0);
            using var enabled = PlayerItemProcWorld.Candidate(wearer);
            Require(ClassCombat.Perform(wearer, CombatAbility.BasicAttack, target, target.Location, Core.TickCount)
                && ClassCombat.ResolveAction(wearer, ClassCombat.For(wearer).EffectAt), "Atma's Scarab strike");
            Require(NecromancerEffects.Curse(target) is { Ability: CombatAbility.AmplifyDamage, Rank: 2 }
                && NecromancerEffects.Curse(neighbor) is { Ability: CombatAbility.AmplifyDamage, Rank: 2 }
                && NecromancerEffects.Curse(rabbit) == null && NecromancerEffects.ManaBalance256(wearer) == 0,
                "Atma's Scarab did not use its actual rank, hostile area, or free cast");
        }
        finally
        {
            PlayerBasicContact.HitRoll = hit;
            SourceBlocking.BlockRoll = block;
            ClassCombat.Stop(wearer);
            rabbit.Delete();
            neighbor.Delete();
            target.Delete();
            wearer.Delete();
        }
    }

    internal static ulong SuccessfulProcSeed(params int[] chances)
    {
        for (int n = 0; n < 10000; n++)
        {
            ulong seed = SourceRandom.InitLow(n), sample = seed;
            if (chances.All(chance => SourceRandom.Roll(ref sample) % 100 < chance))
                return seed;
        }
        throw new InvalidOperationException("No successful item proc from the fixture seed range");
    }

    private static void EnchantWhenStruck()
    {
        var wearer = HellslayerChecks.Owner(DiabloClass.Barbarian, 3470);
        wearer.RawStr = 1000;
        var attacker = new SolenEncounter("RedWorker") { CantWalk = true };
        attacker.MoveToWorld(new(wearer.X + 1, wearer.Y, wearer.Z), wearer.Map);
        try
        {
            var armor = Named("Immortal King's Soul Cage", wearer);
            Require(wearer.EquipItem(armor), "Could not equip Soul Cage");
            ClassGear.Refresh(wearer);
            PlayerItemProcs.InitializeActor(wearer, SuccessfulProcSeed(5, 12));
            NecromancerEffects.SetMana256(wearer, 0);
            using var enabled = PlayerItemProcWorld.Candidate(wearer);
            Require(EliteCombat.Damage(attacker, wearer, fire: 12) > 0 && SorceressEffects.Enchantment(wearer) == null,
                "A non-weapon spell triggered Soul Cage's Enchant");
            Require(EliteCombat.Damage(attacker, wearer, physical: 12, weapon: true) > 0
                && SorceressEffects.Enchantment(wearer) is { Rank: 5, Max256: > 0 } effect
                && effect.Caster == wearer.Serial.Value && NecromancerEffects.ManaBalance256(wearer) == 0,
                "A weapon hit did not trigger Soul Cage's self Enchant at its saved rank");

            wearer.Backpack.DropItem(armor);
            var gloves = Named("Immortal King's Forge", wearer);
            Require(wearer.EquipItem(gloves), "Could not equip Forge");
            ClassGear.Refresh(wearer);
            Require(EliteCombat.Damage(attacker, wearer, physical: 12, weapon: true, ranged: true) > 0,
                "Charged Bolt when struck ranged fixture");
            var bolts = SorceressSpellMissiles.Snapshot().Flights.Where(f => f.Owner == wearer.Serial.Value).ToArray();
            int count = (int)SkillMechanics.Values(wearer, CombatAbility.ChargedBolt, 4).Eval("calc1");
            Require(bolts.Length == count && bolts.All(f => f is { Ability: CombatAbility.ChargedBolt, Rank: 4, PlayerItemClass: DiabloClass.Barbarian })
                && NecromancerEffects.ManaBalance256(wearer) == 0, "Forge did not fire the saved-rank Charged Bolts for a Barbarian");
        }
        finally
        {
            SorceressSpellMissiles.Cancel(wearer);
            attacker.Delete();
            wearer.Delete();
        }
    }

    private static void SkillRanks()
    {
        var p = Player();
        Require(ClassCreation.Profiles.TryTrain(p.Serial, "necromancer.teeth", out _), "Cannot allocate base Teeth rank");
        int hard = ClassCreation.Profiles.GetRank(p.Serial, "necromancer.teeth");
        var ring = Named("The Stone of Jordan", p, false);
        Require(ring.Name != "The Stone of Jordan" && ClassGear.Bonus(ring, "allskills") == 0,
            "Unidentified item exposed its identity or effects");
        ClassGear.Profiles.Store(ring, ClassGear.State(ring) with { Identified = true });
        Require(ring.Name == "The Stone of Jordan" && p.EquipItem(ring), "Identification did not reveal/equip named item");
        Require(NamedSkills.Rank(p, "necromancer.teeth") == hard + 1
            && ClassCreation.Profiles.GetRank(p.Serial, "necromancer.teeth") == hard
            && NamedSkills.Rank(p, "necromancer.bonearmor") == 0, "Gear ranks spent points or granted unlearned skills");
        p.Backpack.DropItem(ring);
        Require(NamedSkills.Rank(p, "necromancer.teeth") == hard, "Unequip retained skill ranks");
        var state = ClassGear.State(ring);
        bool rejected = false;
        try { ClassGear.Profiles.Store(ring, state with { NamedProperties = [new("p/999", 1, 1)] }); }
        catch (InvalidDataException) { rejected = true; }
        Require(rejected && ReferenceEquals(ClassGear.State(ring), state), "Forged named roll accepted or changed saved state");
        ring.Delete();
    }
    private static void Insurance()
    {
        var p = Player(); var receiver = Player();
        foreach (var rarity in new[] { "Unique", "Set" })
        {
            var definition = NamedGear.Catalog.Items.First(d => d.Rarity == rarity && NamedGear.Available(d.Id));
            var item = NamedGear.Create(definition.Id, 99, new Random(714)); p.Backpack.DropItem(item);
            string state = State(item); int cost = EquipmentInsurance.Cost(item);
            Require(Banker.Deposit(p, cost) && EquipmentInsurance.Apply(p, [EquipmentInsurance.Quote(item)], [true])
                && Banker.GetBalance(p) == 0 && item.Insured, "Named insurance failed to prepay exact premium");
            receiver.Backpack.DropItem(item);
            Require(!item.Insured && !item.PaidInsurance && State(item) == state,
                "Named transfer retained policy credit or changed item rolls");
            item.Delete();
        }
    }
    private static void LegacyMigration()
    {
        var p = Player(); var item = InsuranceChecks.Gear(p);
        var state = ClassGear.State(item);
        var w = new BufferWriter(new byte[65536], true);
        w.Write(5); w.Write(0); w.Write(1); w.Write(item.Serial.Value);
        w.Write(state.BaseCode); w.Write(state.Defense); w.Write(false); w.Write((byte)GearRarity.Normal);
        w.Write(state.Roll.ItemLevel); w.Write(state.Roll.AffixLevel); w.Write(state.Roll.RequiredLevel); w.Write(0);
        w.Write((byte)state.Tier); w.Write((byte)state.Quality); w.Write(0); w.Write(0); w.Write(true); w.Write(0);
        w.Write(false); w.Write(0); w.Write(0); w.Write(-1);
        RuneSockets.Write(w, []); GemSockets.Write(w, []);
        var old = new GearProfiles(); old.Unregister();
        old.Deserialize(new BufferReader(w.Buffer[..(int)w.Position]));
        Require(JsonSerializer.Serialize(old.Find(item.Serial)) == State(item), "Version5 migration changed an ordinary item");
        item.Delete();
    }
    private static void Acquisition()
    {
        var item = GamblingChecks.Generate(GamblingChecks.Offer(), new FirstRoll());
        Require(item != null && ClassGear.State(item) is { NamedItemId: not null, Identified: true, Roll.Rarity: GearRarity.Unique },
            "Gambling failed to create an eligible source-weighted named item");
        item.Delete();
    }
    private static void Upkeep()
    {
        var p = Player();
        foreach (var rarity in new[] { GearRarity.Set, GearRarity.Unique })
        {
            var definition = NamedGear.Catalog.Items.First(d => d.Rarity == rarity.ToString() && NamedGear.Available(d.Id)
                && NamedGear.Catalog.Base(d.BaseCode).SourceTable == "weapons");
            var item = (BaseWeapon)NamedGear.Create(definition.Id, 99, new Random(77)); p.Backpack.DropItem(item);
            var skill = EquipmentRepairs.Skill(item).Value; p.Skills[skill].Cap = 120; p.Skills[skill].Base = 80;
            ClassProfessions.Profiles.Confirm(p, skill); RepairChecks.Workshop(p);
            var smithVendor = TownMarkets.Profiles.At("Trammel/Britain/Smith"); RepairChecks.Approach(p, smithVendor);
            BaseTool salvage = skill == SkillName.Fletching ? new FletcherTools() : new SmithHammer();
            p.Backpack.DropItem(salvage);
            string original = State(item);
            item.MaxHitPoints = 40; item.HitPoints = 20;
            var quote = EquipmentRepairs.Quote(p, item, smithVendor, random: new FirstRoll());
            Require(quote != null && quote.Costs.Length == 0
                && quote.Gold == (int)((long)TradePrices.Quote(item, item.ItemData.Value) * (item.MaxHitPoints - item.HitPoints) / item.MaxHitPoints),
                "Named repair fee differs from approved formula: " + definition.Id + " " + item.GetType().Name + " " + skill);
            foreach (var cost in quote.Costs.Append(new RepairCost(typeof(Gold), quote.Gold)))
            { var resource = cost.Type.CreateInstance<Item>(); resource.Amount = cost.Amount; p.Backpack.DropItem(resource); }
            Require(EquipmentRepairs.Commit(quote, out _, new FirstRoll()) && item.HitPoints == item.MaxHitPoints && State(item) == original,
                "Named repair failed or rerolled the item");
            var range = EquipmentEconomy.EssenceRange(rarity);
            Require(range.ChancePercent == (rarity == GearRarity.Set ? 90 : 95) && range.Min == (rarity == GearRarity.Set ? 2 : 5)
                && range.Max == (rarity == GearRarity.Set ? 5 : 12), "Named salvage rates differ from approved values");
            var recovery = EquipmentEconomy.Quote(p, item, EssenceAction.Salvage, salvage);
            Require(recovery != null && EquipmentEconomy.Commit(p, recovery, out var result, new FirstRoll())
                && item.Deleted && result.Essence == range.Min, "Named salvage did not use its approved yield");
            salvage.Delete();
        }
        var host = NamedGear.Catalog.Items.First(d => NamedGear.Available(d.Id) && d.Properties.Any(a => a.Code == "sock"));
        var socketed = NamedGear.Create(host.Id, 99, new Random(87)); p.Backpack.DropItem(socketed);
        string id = ClassGear.State(socketed).NamedItemId;
        var rune = RuneSocketChecks.Rune(p);
        Require(RuneSockets.Commit(RuneSockets.Quote(p, rune, socketed)) && ClassGear.State(socketed).NamedItemId == id
            && ClassGear.State(socketed).Runes.Length == 1 && ClassGear.State(socketed).NamedSockets > 0,
            "Named sockets failed permanent rune insertion or lost provenance");
        socketed.Delete();
    }
    private static void Statuses()
    {
        var p = Player(); p.Hits = p.HitsMax - 50;
        var attacker = new TimedEffectDummy(); attacker.MoveToWorld(p.Location, p.Map);
        Require(TimedEffects.CanRegenerateHits(p) && p.CanRegenHits, "Clean fixture cannot regenerate");
        var now = TimedEffects.Now;
        Require(GearEffects.ApplyPoison(attacker, p, 10, Core.TickCount, 1000)
            && !TimedEffects.CanRegenerateHits(p) && !p.CanRegenHits, "Active poison did not suppress natural regeneration");
        TimedEffects.Profiles.Capture(); var writer = new BufferWriter(new byte[1048576], true);
        TimedEffects.Profiles.Serialize(writer); TimedEffects.Profiles.Deserialize(new BufferReader(writer.Buffer[..(int)writer.Position]));
        Require(!p.CanRegenHits, "Poison regeneration suppression vanished on reload");
        TimedEffects.Settle(p, now.AddMilliseconds(1100));
        Require(TimedEffects.CanRegenerateHits(p) && p.CanRegenHits, "Poison expiry retained regeneration suppression");
        TimedEffects.Clear(p);
        now = TimedEffects.Now; int before = p.Hits;
        Require(TimedEffects.Bleed(attacker, p, 32, now) && !p.CanRegenHits, "Bleed failed to suppress regeneration");
        TimedEffects.Settle(p, now.AddSeconds(4));
        int remaining = TimedEffects.Snapshot().Single(r => r.Owner == p.Serial.Value).BleedMs;
        Require(p.Hits == before - 16 && remaining == 4000,
            $"Bleed failed exact partial damage/remaining time: before={before}, after={p.Hits}, remaining={remaining}");
        TimedEffects.Settle(p, now.AddSeconds(8));
        Require(p.Hits == before - 32 && p.CanRegenHits, "Bleed expired incorrectly or kept regeneration disabled");
        TimedEffects.PreventHealing(p, TimedEffects.Now);
        Require(!p.CanRegenHits, "Prevent Heal did not disable regeneration");
        TimedEffects.ClearGear(p);
        Require(p.CanRegenHits, "Clearing gear statuses retained the regeneration block");
        Regeneration(attacker, p);
        attacker.Delete();
    }
    private static void Regeneration(Mobile attacker, PlayerMobile owner)
    {
        var native = new Zombie(); native.MoveToWorld(owner.Location, owner.Map); native.AIObject.AITimer.Stop();
        var poisonAt = TimedEffects.Now;
        Require(native.CanRegenHits && TimedEffects.Poison(attacker, native, .001, 1000, poisonAt)
            && !native.CanRegenHits, "Native creature regeneration bypassed poison");
        TimedEffects.Settle(native, poisonAt.AddMilliseconds(1100));
        Require(native.CanRegenHits, "Native creature regeneration stayed disabled after poison expiry");
        TimedEffects.Clear(native); native.Delete();
        var zombie = new GraveyardZombie(); zombie.SetHits(32);
        var pet = new SkeletonGuardian();
        foreach (var target in new BaseCreature[] { zombie, pet })
        {
            target.MoveToWorld(owner.Location, owner.Map); target.AIObject.AITimer.Stop();
            target.Hits = target.HitsMax / 2;
            int before = target.Hits;
            void Recover(long tick)
            {
                if (target is GraveyardUndead undead) { undead.RecoverLife(tick); }
                else { ((SkeletonGuardian)target).RecoverLife(tick); }
            }
            var now = TimedEffects.Now;
            Require(TimedEffects.Poison(attacker, target, .001, 60000, now), "Creature poison fixture failed");
            Recover(1000);
            for (int i = 1; i <= 20; i++) { Recover(1000 + 1000 * i); }
            Require(target.Hits == before, "Poison allowed custom creature regeneration");
            TimedEffects.Settle(target, now.AddSeconds(61));
            Recover(21001);
            Require(target.Hits == before, "Poison expiry banked suppressed regeneration");
            for (int i = 1; i <= 20; i++) { Recover(21001 + 1000 * i); }
            Require(target.Hits > before, "Custom creature regeneration did not resume after poison");
            TimedEffects.PreventHealing(target, TimedEffects.Now);
            before = target.Hits;
            for (int i = 1; i <= 20; i++) { Recover(41001 + 1000 * i); }
            Require(target.Hits == before, "Prevent Heal allowed custom creature regeneration");
            TimedEffects.Clear(target); target.Delete();
        }
    }
    private static void SharedStatuses()
    {
        var p = Player(); p.RawStr = p.RawDex = 1000;
        var mace = NamedGear.Create("unique/21", 99, new FirstRoll()); p.Backpack.DropItem(mace);
        Require(p.EquipItem(mace), "Cannot equip source slow weapon"); ClassGear.Refresh(p);
        var target = new Zombie(); target.MoveToWorld(new Point3D(p.X + 2, p.Y, p.Z), p.Map); target.AIObject.AITimer.Stop();
        var at = TimedEffects.Now;
        NamedCombat.AfterStrike(p, target, false, new FirstRoll());
        Require(TimedEffects.Slow(target, TimedEffects.Now) == 50, "Source slow weapon did not apply its on-hit state");
        double movement = ClassGearHooks.MovementDelay(target, 1);
        Require(movement == 2 && ClassGearHooks.AttackDelay(target, TimeSpan.FromSeconds(1)) == TimeSpan.FromSeconds(2),
            "Native movement/attack consumers missed item slow");
        TimedEffects.Slow(target, 100, at); Require(TimedEffects.Slow(target, at) == 90, "Normal target slow cap failed");
        Require(GearEffects.MovementSlow(target) == 75 && GearEffects.AttackSlow(target) == 85, "Combined slow speed floors failed");
        TimedEffects.Slow(target, 20, at.AddSeconds(1)); Require(TimedEffects.Slow(target, at.AddSeconds(1)) == 20,
            "Repeated source slow incorrectly stacked");
        TimedEffects.ReduceDefense(target, 5, at); TimedEffects.ReduceDefense(target, 7, at);
        Require(ClassStats.Defense(target) == Math.Max(0, CreatureProfiles.Defense(target) - 12), "Cumulative target defence loss was not consumed");
        TimedEffects.Profiles.Capture(); var writer = new BufferWriter(new byte[1048576], true);
        TimedEffects.Profiles.Serialize(writer); TimedEffects.Profiles.Deserialize(new BufferReader(writer.Buffer[..(int)writer.Position]));
        Require(TimedEffects.Slow(target, at.AddSeconds(2)) == 20 && TimedEffects.DefenseLoss(target) == Math.Min(12, CreatureProfiles.Defense(target)),
            "Slow/target defence loss disappeared on reload");
        TimedEffects.Settle(target, at.AddSeconds(32));
        Require(TimedEffects.Slow(target, at.AddSeconds(32)) == 0 && TimedEffects.DefenseLoss(target) > 0,
            "Slow expiry retained slowing or discarded permanent defence loss");
        TimedEffects.ReduceDefense(target, int.MaxValue, at.AddSeconds(33));
        Require(ClassStats.Defense(target) == 0, "Target defence reduction fell below zero or overflowed");
        TimedEffects.Clear(target); target.Delete(); p.Backpack.DropItem(mace); mace.Delete();
        var sword = NamedGear.Create("unique/162", 99, new FirstRoll()); p.Backpack.DropItem(sword);
        Require(p.EquipItem(sword), "Cannot equip source defence-reduction weapon"); ClassGear.Refresh(p);
        target = new Zombie(); target.MoveToWorld(new Point3D(p.X + 2, p.Y, p.Z), p.Map); target.AIObject.AITimer.Stop();
        NamedCombat.AfterStrike(p, target, false, new FirstRoll());
        Require(TimedEffects.DefenseLoss(target) == Math.Min(CreatureProfiles.Defense(target), -ClassGear.Bonus(p, "dmg-ac")),
            "Source weapon failed to reduce target defence on hit");
        TimedEffects.Clear(target); target.Delete(); p.Backpack.DropItem(sword); sword.Delete();
        var raven = NamedGear.Create("unique/275", 99, new FirstRoll()); p.Backpack.DropItem(raven);
        Require(p.EquipItem(raven), "Cannot equip nofreeze fixture"); ClassGear.Refresh(p);
        at = TimedEffects.Now; TimedEffects.Slow(p, 75, at);
        Require(TimedEffects.Slow(p, at) == 50 && GearEffects.MovementSlow(p) == 50
            && !GearEffects.ApplyChill(p, Core.TickCount), "Cannot Be Frozen incorrectly removed non-cold slow");
        TimedEffects.Clear(p); p.Backpack.DropItem(raven); raven.Delete();
    }
    private static void Maintenance()
    {
        var item = (BaseWeapon)NamedGear.Create("unique/134", 99, new FirstRoll(), false);
        int maximum = item.MaxHitPoints; item.HitPoints = maximum - 4;
        var now = TimedEffects.Now; int period = NamedMaintenance.PeriodMs(NamedMaintenance.Rate(ClassGear.State(item)));
        var due = NamedMaintenance.Clocks[item.Serial];
        NamedMaintenance.Settle(item, due.AddMilliseconds(-1)); Require(item.HitPoints == maximum - 4, "Self-repair ran before its source interval");
        NamedMaintenance.Settle(item, due); Require(item.HitPoints == maximum - 3, "Self-repair missed unidentified stored item");
        var writer = new BufferWriter(new byte[1048576], true); NamedMaintenance.Profiles.Capture();
        NamedMaintenance.Profiles.Serialize(writer); NamedMaintenance.Profiles.Deserialize(new BufferReader(writer.Buffer[..(int)writer.Position]));
        Require(NamedMaintenance.Clocks[item.Serial] == due.AddMilliseconds(period), "Self-repair clock reset on reload");
        NamedMaintenance.Settle(item, due.AddMilliseconds(period * 2));
        Require(item.HitPoints == maximum - 1 && item.MaxHitPoints == maximum, "Self-repair catch-up changed its rate or maximum durability");
        var owner = Player(); owner.Backpack.DropItem(item);
        var nextOwner = Player(); nextOwner.Backpack.DropItem(item);
        Require(NamedMaintenance.Clocks[item.Serial] == due.AddMilliseconds(period * 3), "Storage/trade reset self-repair clock");
        NamedMaintenance.Settle(item, due.AddDays(10)); Require(item.HitPoints == maximum, "Self-repair exceeded maximum or lost long elapsed catch-up");
        item.HitPoints = 0; NamedMaintenance.Settle(item, due.AddDays(20));
        Require(item.HitPoints == 0, "Source self-repair incorrectly revived a broken item");
        item.HitPoints = maximum - 1;
        Require(NamedMaintenance.Clocks[item.Serial] < now.AddMinutes(3), "Repaired item did not resume its repair timer");
        item.Delete(); NamedMaintenance.Tick(TimedEffects.Now);
        Require(!NamedMaintenance.Clocks.ContainsKey(item.Serial), "Self-repair retained a deleted item");
    }
    private static void DamageToMana()
    {
        var p = Player(); p.RawStr = p.RawDex = 1000;
        var definition = NamedGear.Catalog.Items.First(d => NamedGear.Available(d.Id) && d.Properties.Any(v => v.Code == "dmg-to-mana"));
        var item = NamedGear.Create(definition.Id, 99, new FirstRoll()); p.Backpack.DropItem(item);
        Require(p.EquipItem(item), "Cannot equip damage-to-mana source fixture"); ClassGear.Refresh(p);
        int percent = ClassGear.Bonus(p, "dmg-to-mana");
        var attacker = new TimedEffectDummy { Body = 3 }; attacker.Hits = attacker.HitsMax;
        attacker.MoveToWorld(new Point3D(p.X + 2, p.Y, p.Z), p.Map);
        p.Hits = p.HitsMax; p.Mana = 0; int before = p.Hits;
        AOS.Damage(p, attacker, 40, false, 100, 0, 0, 0, 0, weaponDamage: true);
        Require(p.Mana == (before - p.Hits) * percent / 100, "Damage-to-mana missed final mitigated melee loss or ran twice");
        p.Hits = p.HitsMax; p.Mana = 0; before = p.Hits;
        AOS.Damage(p, attacker, 40, false, 100, 0, 0, 0, 0, archer: true, weaponDamage: true);
        Require(p.Mana == (before - p.Hits) * percent / 100, "Damage-to-mana missed ranged weapon loss");
        p.Hits = p.HitsMax; p.Mana = 0;
        var at = TimedEffects.Now; GearEffects.ApplyPoison(attacker, p, 20, Core.TickCount, 1000);
        TimedEffects.Settle(p, at.AddSeconds(2));
        Require(p.Mana == 0, "Poison damage incorrectly regenerated mana from weapon-only item event"); TimedEffects.Clear(p);
        p.Hits = p.HitsMax; p.Mana = 0; before = p.Hits;
        TimedEffects.ApplyBuff(p, TimedEffectCategory.Potion, "protection", 5);
        AOS.Damage(p, attacker, 40, false, 100, 0, 0, 0, 0, weaponDamage: true);
        Require(p.Mana == (before - p.Hits) * percent / 100, "Damage-to-mana ignored final Protection mitigation");
        p.Mana = p.ManaMax - 1; GemCombat.WeaponHit(attacker, p, 1000, true);
        Require(p.Mana == p.ManaMax, "Damage-to-mana exceeded maximum mana");
        TimedEffects.Clear(p); attacker.Delete(); p.Backpack.DropItem(item); item.Delete();
    }
    private static void ThrowingWithoutAmmo()
    {
        var owner = Player();
        owner.RawStr = owner.RawDex = 1000;
        var scalper = (BaseWeapon)NamedGear.Create("unique/288", 99, new FirstRoll());
        owner.Backpack.DropItem(scalper);
        Require(owner.EquipItem(scalper), "Cannot equip a named throwing axe");
        ClassGear.Refresh(owner);

        // A pre-ammo-removal save can still have a depleted throwing ledger.
        NamedAmmunition.Quantities[scalper.Serial] = new(0, DateTime.MaxValue);
        var target = new Zombie();
        target.MoveToWorld(new Point3D(owner.X + 1, owner.Y, owner.Z), owner.Map);
        target.AIObject.AITimer.Stop();
        Require(ClassCombat.Available(owner, CombatAbility.BasicAttack)
            && ClassCombat.Perform(owner, CombatAbility.BasicAttack, target, target.Location, Core.TickCount)
            && ClassCombat.ResolveAction(owner, ClassCombat.For(owner).EffectAt),
            "A depleted throwing ledger blocked a real named weapon attack");
        Require(NamedAmmunition.Remaining(scalper) == 0 && scalper.Parent == owner,
            "A named throwing attack altered the old quantity ledger or removed the weapon");

        var knife = NamedGear.Create("unique/291", 99, new FirstRoll());
        owner.Backpack.DropItem(knife);
        Require(knife is NamedThrowingKnife && CombatTiming.Weapon((BaseWeapon)knife).Family == AttackFamily.Throw,
            "Deathbit did not receive its throwing-knife appearance and attack family");
        target.Delete();
        owner.Delete();
    }
    private static void Control()
    {
        Require(NamedControl.FreezeFrames(50, 50, 1, false, 0) == 125
            && NamedControl.FreezeFrames(50, 50, 1, true, 0) == 37
            && NamedControl.FreezeFrames(1, 99, 1, false, 0) == 0, "Source freeze chance/length/ranged penalty changed");
        Require(NamedControl.BlindLevel(50, 50, 1, false, 0) == 11
            && NamedControl.BlindLevel(50, 50, 1, true, 0) == 4, "Source blind level/ranged penalty changed");
        var p = Player(); p.RawStr = p.RawDex = 1000;
        var ground = CombatPractice.FindFloor(Map.Felucca, 1387, 1495);
        p.MoveToWorld(new Point3D(ground.X - 3, ground.Y, ground.Z), Map.Felucca);
        var axe = NamedGear.Create("unique/5", 99, new FirstRoll()); p.Backpack.DropItem(axe);
        Require(p.EquipItem(axe), "Cannot equip source freeze weapon"); ClassGear.Refresh(p);
        var target = new Zombie(); target.MoveToWorld(CombatPractice.FindFloor(p.Map, p.X + 3, p.Y), p.Map); target.AIObject.AITimer.Stop();
        target.Direction = Direction.East; Require(target.Move(Direction.East), "Freeze fixture has no open baseline movement tile");
        NamedCombat.AfterStrike(p, target, false, new FirstRoll());
        int frozen = NamedControl.FrozenRemaining(target);
        Require(frozen > 0 && !target.Frozen && !target.Paralyzed && CreatureHitRecovery.Remaining(target) >= frozen - 5,
            "Freeze did not own its independent AI/movement gate");
        Require(!target.Move(Direction.East) && !CombatDisplacement.TryStep(target, Direction.East), "Native movement/knockback bypassed freeze");
        var writer = new BufferWriter(new byte[1048576], true); TimedEffects.Profiles.Capture(); TimedEffects.Profiles.Serialize(writer);
        TimedEffects.Profiles.Deserialize(new BufferReader(writer.Buffer[..(int)writer.Position]));
        Require(NamedControl.FrozenRemaining(target) > 0, "Freeze disappeared after persistence reload");
        target.Frozen = true; TimedEffects.Settle(target, TimedEffects.Now.AddMinutes(1));
        Require(NamedControl.FrozenRemaining(target) == 0 && target.Frozen, "Freeze expiry cleared another system's root");
        target.Frozen = false; TimedEffects.Clear(target);
        p.Backpack.DropItem(axe); axe.Delete();
        var blind = NamedGear.Create("unique/1", 99, new FirstRoll()); p.Backpack.DropItem(blind);
        Require(p.EquipItem(blind), "Cannot equip source blind weapon"); ClassGear.Refresh(p);
        target.MoveToWorld(new Point3D(p.X + 3, p.Y, p.Z), p.Map); target.Combatant = p;
        NamedCombat.AfterStrike(p, target, false, new FirstRoll());
        Require(NamedControl.Blind(target) && !target.CanBeHarmful(p, false), "Blind did not restrict native distant targeting");
        var before = target.Location; Require(target.AIObject.Think() && target.Location == before && target.Combatant == null,
            "Blinded native AI continued pursuing a distant target");
        target.MoveToWorld(new Point3D(p.X + 1, p.Y, p.Z), p.Map);
        Require(target.CanBeHarmful(p, false), "Blind incorrectly prevented adjacent melee targeting");
        var lich = new GraveyardLich(); lich.MoveToWorld(new Point3D(p.X + 1, p.Y + 1, p.Z), p.Map); lich.AIObject.AITimer.Stop();
        Require(NamedControl.ApplyBlind(p, lich, 1, false, new FirstRoll()) && !lich.BeginFirebolt(p),
            "Blinded custom caster started a queued firebolt");
        target.MoveToWorld(new Point3D(p.X + 3, p.Y, p.Z), p.Map);
        writer = new BufferWriter(new byte[1048576], true); TimedEffects.Profiles.Capture(); TimedEffects.Profiles.Serialize(writer);
        TimedEffects.Profiles.Deserialize(new BufferReader(writer.Buffer[..(int)writer.Position]));
        Require(NamedControl.Blind(target) && !target.CanBeHarmful(p, false),
            "Blind targeting gate disappeared on reload");
        TimedEffects.Settle(target, TimedEffects.Now.AddMinutes(1)); Require(!NamedControl.Blind(target), "Blind did not expire");
        TimedEffects.Clear(lich); lich.Delete(); p.Backpack.DropItem(blind); blind.Delete();
        var fear = NamedGear.Create("unique/49", 99, new FirstRoll()); p.Backpack.DropItem(fear);
        Require(p.EquipItem(fear), "Cannot equip source flee weapon"); ClassGear.Refresh(p);
        NamedCombat.AfterStrike(p, target, false, new FirstRoll());
        Require(NamedControl.Fear(target) && !target.CanBeHarmful(p, false), "Flee failed source trigger or attack suppression");
        double distance = target.GetDistanceToSqrt(p);
        target.AIObject.NextMove = Core.TickCount; Require(target.AIObject.Think(), "Flee failed to override native AI");
        Require(target.GetDistanceToSqrt(p) > distance, "Flee did not move away through native movement validation");
        Require(!NamedControl.Blind(target), "Flee retained the replaced vision curse");
        TimedEffects.Settle(target, TimedEffects.Now.AddSeconds(2)); Require(!NamedControl.Fear(target), "Flee did not expire");
        var pet = new Zombie { Controlled = true, ControlMaster = p };
        Require(!NamedControl.ApplyBlind(p, pet, 1, false, new FirstRoll()) && !NamedControl.ApplyFear(p, pet, 128, new FirstRoll()),
            "AI curses affected a controlled companion"); pet.Delete();
        TimedEffects.Clear(target); target.Delete(); p.Backpack.DropItem(fear); fear.Delete();
    }
    private static void StaminaDrain()
    {
        var p = Player(); p.RawStr = p.RawDex = 1000;
        var boots = NamedGear.Create("unique/109", 99, new FirstRoll()); p.Backpack.DropItem(boots);
        Require(p.EquipItem(boots), "Cannot equip source reduced-stamina-drain boots"); ClassGear.Refresh(p);
        Require(ClassGear.Bonus(p, "stamdrain") == 50, "Source stamina drain reduction was not projected");
        p.Stam = p.StamMax;
        var method = typeof(Server.Misc.StaminaSystem).GetMethod("ProcessPlayerMovement", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        var movement = new MovementEventArgs(p, Direction.East | Direction.Running);
        for (int i = 0; i < 2 * (p.StepsMax + 1); i++) { method.Invoke(null, [0, movement]); }
        Require(p.Stam == p.StamMax - 1, "Actual native running drain did not consume the source percentage");
        TimedEffects.Clear(p); Require(NamedControl.RunningCost(p, 1) == 0, "Fractional running drain was rounded up");
        var writer = new BufferWriter(new byte[1048576], true); TimedEffects.Profiles.Capture(); TimedEffects.Profiles.Serialize(writer);
        TimedEffects.Profiles.Deserialize(new BufferReader(writer.Buffer[..(int)writer.Position]));
        Require(NamedControl.RunningCost(p, 1) == 1, "Fractional running drain was lost on reload");
        p.Backpack.DropItem(boots); boots.Delete(); TimedEffects.Clear(p);
    }
    private static void RestInPeace()
    {
        var p = Player(); p.RawStr = p.RawDex = 1000;
        var armor = NamedGear.Create("unique/311", 99, new FirstRoll()); p.Backpack.DropItem(armor);
        Require(p.EquipItem(armor), "Cannot equip source Rest in Peace armor"); ClassGear.Refresh(p);
        var target = new GraveyardSkeleton { Frozen = true }; target.MoveToWorld(new Point3D(p.X + 1, p.Y, p.Z), p.Map);
        p.DoHarmful(target); target.Damage(target.HitsMax + 1, p); CombatDamage.Finish(target, p);
        var corpse = target.Corpse as Corpse;
        Require(corpse is { SanctuaryRestInPeace: true }, "Actual player kill did not mark the corpse Rest in Peace");
        // The three-boot regression can exceed ordinary seven-minute corpse decay.
        // Hold only this inspection fixture; runtime corpse policy is unchanged.
        corpse.BeginDecay(TimeSpan.FromHours(1));
        var gold = new Gold(17); corpse.DropItem(gold);
        Require(!SkeletonPets.Usable(p, corpse), "Rest in Peace allowed the player to consume its corpse");
        var lich = new GraveyardLich(); lich.MoveToWorld(new Point3D(p.X, p.Y + 1, p.Z), p.Map); lich.AIObject.AITimer.Stop();
        Require(!lich.CanRaise(corpse), "Rest in Peace allowed a monster to revive its corpse");
        new Server.Spells.Necromancy.AnimateDeadSpell(p).Target(corpse);
        Require(!corpse.Animated && !corpse.Deleted && gold.Parent == corpse && gold.Amount == 17, "Rest in Peace altered ordinary corpse loot");
        File.WriteAllText(Path.Join(Core.BaseDirectory, "named-corpse-checks.json"), JsonSerializer.Serialize(new[] { corpse.Serial.Value, gold.Serial.Value }));
        lich.Delete(); p.Backpack.DropItem(armor); armor.Delete();
    }
    private static void ReloadCorpse()
    {
        var serials = JsonSerializer.Deserialize<uint[]>(File.ReadAllText(Path.Join(Core.BaseDirectory, "named-corpse-checks.json")));
        var corpse = World.FindItem((Serial)serials[0]) as Corpse; var gold = World.FindItem((Serial)serials[1]);
        Require(corpse is { SanctuaryRestInPeace: true, Deleted: false, Animated: false } && gold?.Parent == corpse && gold.Amount == 17,
            $"Rest in Peace flag/ordinary loot changed across real restart: corpse={corpse?.Serial}, deleted={corpse?.Deleted}, flag={corpse?.SanctuaryRestInPeace}, animated={corpse?.Animated}, gold={gold?.Serial}, parent={gold?.Parent}, amount={gold?.Amount}");
    }
    private static void FireRanks()
    {
        var p = new PlayerMobile { Body = 0x190, Player = true, Name = "NamedFireRanks" };
        new Account("named-fire-" + Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"))[0] = p;
        p.AddItem(new Backpack()); ClassCreation.Profiles.Assign(p, DiabloClass.Sorceress); ClassCreation.Profiles.AdvanceLevel(p, 99);
        FixtureSpace.Place(p, new Point3D(5550, 1151, 0), Map.Trammel); p.RawStr = p.RawDex = 1000;
        var gloves = Named("Magefist", p); Require(p.EquipItem(gloves), "Cannot equip fire-skill rank fixture"); ClassGear.Refresh(p);
        Require(NamedSkills.Rank(p, "sorceress.firebolt") == 0, "Fire skills bonus granted an unlearned skill");
        Require(ClassCreation.Profiles.TryTrain(p.Serial, "sorceress.firebolt", out _), "Cannot learn fire rank fixture");
        Require(NamedSkills.Rank(p, "sorceress.firebolt") == 2 && NamedSkills.Rank(p, "sorceress.firemastery", 1) == 2
            && NamedSkills.Rank(p, "sorceress.icebolt", 1) == 1 && NamedSkills.Rank(p, "sorceress.teleport", 1) == 1,
            "Fire skill bonus missed source elemental tags or affected a non-fire skill");
        Require(ClassCreation.Profiles.GetRank(p.Serial, "sorceress.firebolt") == 1, "Fire skill gear spent hard points");
        p.Backpack.DropItem(gloves); Require(NamedSkills.Rank(p, "sorceress.firebolt") == 1, "Fire rank bonus survived unequip"); gloves.Delete();
    }
    private static void Projectiles()
    {
        using var random = new CombatRandom();
        Require(NamedProjectiles.PierceBudget(0, new FirstRoll()) == 0
            && NamedProjectiles.PierceBudget(100, new FirstRoll()) == 4, "Projectile pierce budget lost source cap/chance");
        var p = Player(); p.RawStr = p.RawDex = 1000;
        var map = Map.Trammel; bool placed = false;
        for (int x = 5430; x < 5490 && !placed; x++)
        {
            for (int y = 1130; y < 1190 && !placed; y++)
            {
                int z = map.GetAverageZ(x, y); bool clear = true;
                for (int i = 0; i <= 9; i++) { if (!map.CanSpawnMobile(x + i, y, z)) { clear = false; break; } }
                if (!clear) { continue; }
                p.MoveToWorld(new Point3D(x, y, z), map);
                if (p.InLOS(new Point3D(x + 9, y, z + 14))) { placed = true; }
            }
        }
        Require(placed, "No clear projectile fixture strip");
        var crossbow = (BaseWeapon)NamedGear.Create("unique/198", 99, new FirstRoll()); p.Backpack.DropItem(crossbow);
        Require(p.EquipItem(crossbow), "Cannot equip source piercing crossbow"); ClassGear.Refresh(p);
        Require(NamedProjectiles.Budget(p, new FirstRoll()) == 4, "Buriza did not supply its 100% pierce budget");
        var targets = new Zombie[6];
        for (int i = 0; i < targets.Length; i++)
        {
            targets[i] = new Zombie(); targets[i].SetHits(65000); targets[i].MoveToWorld(new Point3D(p.X + 2 + i, p.Y, p.Z), map);
            targets[i].AIObject.AITimer.Stop();
        }
        var friendly = new Zombie { Controlled = true, ControlMaster = p }; friendly.SetHits(65000);
        friendly.MoveToWorld(new Point3D(p.X + 3, p.Y, p.Z), map); friendly.AIObject.AITimer.Stop();
        var offRay = new Zombie(); offRay.SetHits(65000); offRay.MoveToWorld(new Point3D(p.X + 4, p.Y + 2, p.Z), map); offRay.AIObject.AITimer.Stop();
        int durability = crossbow.HitPoints;
        Require(ClassCombat.Perform(p, CombatAbility.BasicAttack, targets[0], targets[0].Location, Core.TickCount)
            && ClassCombat.ResolveAction(p, ClassCombat.For(p).EffectAt), "Could not release the real piercing projectile");
        Require(targets.Take(5).All(t => t.Hits < 65000) && targets[5].Hits == 65000
            && friendly.Hits == 65000 && offRay.Hits == 65000,
            "Pierce lost its ray, friendly exclusion, range or five-target cap");
        Require(crossbow.HitPoints == durability - 1, "One piercing shot multiplied weapon wear");
        var first = targets[0]; int before = first.Hits;
        NamedProjectiles.Continue(p, first, first.Location, 4, new FirstRoll());
        Require(first.Hits == before, "Piercing projectile repeated its first target");
        var wall = new Static(0x80); wall.MoveToWorld(new Point3D(p.X + 4, p.Y, p.Z), map);
        int far = targets[3].Hits;
        NamedProjectiles.Continue(p, first, first.Location, 4, new FirstRoll());
        Require(targets[3].Hits == far, "Piercing projectile crossed native terrain/LOS obstruction"); wall.Delete();
        foreach (var target in targets) { TimedEffects.Clear(target); target.Delete(); }
        friendly.Delete(); offRay.Delete(); p.Backpack.DropItem(crossbow); crossbow.Delete();
    }
    private static void SetVisuals()
    {
        var p = new PlayerMobile { Body = 0x190, Player = true, Name = "NamedSetAura" };
        new Account("named-aura-" + Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"))[0] = p;
        p.AddItem(new Backpack()); ClassCreation.Profiles.Assign(p, DiabloClass.Druid); ClassCreation.Profiles.AdvanceLevel(p, 99);
        FixtureSpace.Place(p, new Point3D(5550, 1151, 0), Map.Trammel); p.RawStr = p.RawDex = 1000;
        var items = new List<Item>();
        foreach (int number in new[] { 66, 67, 68, 69 })
        {
            var item = NamedGear.Create("piece/" + number, 99, new FirstRoll()); p.Backpack.DropItem(item);
            Require(p.EquipItem(item), "Cannot equip full-set aura fixture"); items.Add(item); ClassGear.Refresh(p);
            Require(NamedSetVisuals.Active(p) == (items.Count == 4), "Partial set activated its complete-set aura");
        }
        var weapon = items.OfType<BaseWeapon>().Single(); int durability = weapon.HitPoints;
        weapon.HitPoints = 0; Require(!NamedSetVisuals.Active(p), "Broken set piece retained golden aura"); weapon.HitPoints = durability;
        var state = ClassGear.State(weapon); ClassGear.Profiles.Store(weapon, state with { Identified = false });
        Require(!NamedSetVisuals.Active(p), "Unidentified piece activated golden aura"); ClassGear.Profiles.Store(weapon, state);
        p.Backpack.DropItem(weapon); Require(!NamedSetVisuals.Active(p), "Stored set piece retained golden aura");
        Require(p.EquipItem(weapon), "Cannot restore full-set aura fixture"); ClassGear.Refresh(p);
        Require(NamedSetVisuals.Active(p) && p.Body == 0x190 && p.Hue == 0 && !p.Hidden, "Golden aura altered body/hue/visibility ownership");
        File.WriteAllText(Path.Join(Core.BaseDirectory, "named-aura-checks.json"), p.Serial.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
    private static void FadeVisual()
    {
        var p = new PlayerMobile { Body = 0x190, Player = true, Name = "NamedSetFade" };
        new Account("named-fade-" + Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"))[0] = p;
        p.AddItem(new Backpack()); ClassCreation.Profiles.Assign(p, DiabloClass.Assassin); ClassCreation.Profiles.AdvanceLevel(p, 99);
        FixtureSpace.Place(p, new Point3D(5550, 1151, 0), Map.Trammel); p.RawStr = p.RawDex = 1000;
        Item last = null;
        for (int i = 62; i <= 65; i++)
        {
            var item = NamedGear.Create("piece/" + i, 99, new FirstRoll()); p.Backpack.DropItem(item);
            Require(p.EquipItem(item), "Cannot equip Natalya fade fixture"); ClassGear.Refresh(p); last = item;
            Require(NamedSetVisuals.Faded(p) == (i == 65), "Partial Natalya set activated fade");
        }
        var observer = new Zombie(); observer.MoveToWorld(new Point3D(p.X + 1, p.Y, p.Z), p.Map); observer.AIObject.AITimer.Stop();
        Require(NamedSetVisuals.Opacity(p) == 128 && !p.Hidden && p.Body == 0x190 && observer.CanSee(p) && observer.CanBeHarmful(p, false),
            "Fade changed visibility, targeting or body ownership");
        byte[] packet = new byte[NamedVisualProtocol.Length]; NamedSetVisuals.WriteOpacity(packet, p.Serial, NamedSetVisuals.Opacity(p));
        Require(packet[0] == 0xBF && System.Buffers.Binary.BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(1, 2)) == 11
            && System.Buffers.Binary.BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(3, 2)) == NamedVisualProtocol.SubCommand
            && packet[5] == NamedVisualProtocol.Version && System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(6, 4)) == p.Serial.Value
            && packet[10] == 128, "Fade packet lost its version, bounds, entity or opacity");
        var original = ClassGear.State(last); ClassGear.Profiles.Store(last, original with { Identified = false });
        Require(!NamedSetVisuals.Faded(p), "Unidentified Natalya piece retained fade"); ClassGear.Profiles.Store(last, original);
        p.Backpack.DropItem(last); Require(NamedSetVisuals.Opacity(p) == 255 && !p.Hidden, "Unequip did not remove fade");
        Require(p.EquipItem(last), "Cannot restore Natalya set"); ClassGear.Refresh(p);
        File.WriteAllText(Path.Join(Core.BaseDirectory, "named-fade-checks.json"), p.Serial.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        observer.Delete();
    }
    private static void ReloadFade()
    {
        uint serial = uint.Parse(File.ReadAllText(Path.Join(Core.BaseDirectory, "named-fade-checks.json")), System.Globalization.CultureInfo.InvariantCulture);
        var p = World.FindMobile((Serial)serial) as PlayerMobile;
        Require(p != null && NamedSetVisuals.Opacity(p) == 128 && !p.Hidden && p.Body == 0x190,
            "Natalya fade did not derive correctly across real restart");
    }
    private static void BloodVisual()
    {
        var p = Player(); p.RawStr = p.RawDex = 1000;
        var shield = NamedGear.Create("unique/98", 99, new FirstRoll()); p.Backpack.DropItem(shield);
        var weapon = new Dagger(); p.Backpack.DropItem(weapon);
        Require(p.EquipItem(shield) && p.EquipItem(weapon), "Cannot equip cosmetic blood fixture"); ClassGear.Refresh(p);
        var target = new Zombie(); target.SetHits(10000); target.MoveToWorld(new Point3D(p.X + 2, p.Y, p.Z), p.Map); target.AIObject.AITimer.Stop();
        int before = 0; foreach (var blood in target.Map.GetItemsInRange<Blood>(target.Location, 0)) { before++; }
        GearEffects.Strike(p, target, 0, new FirstRoll());
        var decals = new List<Blood>(); foreach (var blood in target.Map.GetItemsInRange<Blood>(target.Location, 0)) { decals.Add(blood); }
        Require(decals.Count == before + 1, "Source extra-blood property did not create its native cosmetic decal");
        foreach (var blood in decals) { blood.Delete(); }
        TimedEffects.Clear(target); target.Delete(); p.Backpack.DropItem(shield); shield.Delete(); p.Backpack.DropItem(weapon); weapon.Delete();
    }
    private static void ReloadSetVisuals()
    {
        uint serial = uint.Parse(File.ReadAllText(Path.Join(Core.BaseDirectory, "named-aura-checks.json")), System.Globalization.CultureInfo.InvariantCulture);
        var player = World.FindMobile((Serial)serial) as PlayerMobile;
        Require(player != null && NamedSetVisuals.Active(player) && player.Body == 0x190 && !player.Hidden,
            "Complete-set aura eligibility or appearance ownership failed real restart");
    }
    private static void Combat()
    {
        var classes = Enum.GetValues<DiabloClass>();
        foreach (var c in classes)
        {
            int expected = c switch
            { DiabloClass.Amazon or DiabloClass.Paladin or DiabloClass.Assassin => 5,
                DiabloClass.Barbarian => 7, DiabloClass.Sorceress => 9, _ => 11 };
            Require(HitRecovery.BlockFrames(c, 0) == expected && HitRecovery.BlockFrames(c, 100) < expected,
                "Block timing diverged from source human animation metadata: " + c);
        }
        var sword = new Longsword(); var dagger = new Dagger();
        Require(HitRecovery.BlockFrames(DiabloClass.Amazon, 0, sword) == 17
            && HitRecovery.BlockFrames(DiabloClass.Amazon, 0, dagger) == 5
            && HitRecovery.BlockFrames(DiabloClass.Paladin, 12) == 5
            && HitRecovery.BlockFrames(DiabloClass.Paladin, 13) == 4,
            "Weapon-specific blocking or its first breakpoint is wrong");
        sword.Delete(); dagger.Delete();
        var p = Player(); p.RawStr = p.RawDex = 1000;
        long now = Core.TickCount; var session = ClassCombat.For(p);
        session.PendingAbility = CombatAbility.Teeth; session.NextAction = now + 1000;
        long previousRecovery=session.RecoveryUntil;
        HitRecovery.Block(p,now);
        Require(session.PendingAbility==CombatAbility.Teeth && session.RecoveryUntil==previousRecovery && session.NextAction==now+1000,
            "Released2.4 block interrupted an active spell or changed its deadlines");
        session.PendingAbility=CombatAbility.None;
        HitRecovery.Block(p,now);
        Require(session.RecoveryUntil==previousRecovery && session.NextAction==now+1000,
            "Released2.4 block interrupted a post-event attack/skill animation");
        session.NextAction=now;
        HitRecovery.Block(p, now); long deadline = session.RecoveryUntil;
        HitRecovery.Block(p, now + 10);
        Require(deadline == now + 440 && session.RecoveryUntil == deadline
            && session.PendingAbility == CombatAbility.None && session.NextAction == now,
            "Idle blocking refreshed recovery or changed the action deadline");
        var definition = NamedGear.Catalog.Items.First(d => NamedGear.Available(d.Id)
            && d.Properties.Any(e => e.SourceEnabled && e.Code == "knock"));
        var weapon = NamedGear.Create(definition.Id, 99, new FirstRoll());
        p.Backpack.DropItem(weapon); Require(p.EquipItem(weapon), "Knockback gear could not be equipped");
        var point = CombatPractice.FindFloor(Map.Felucca, 1387, 1495);
        p.MoveToWorld(new Point3D(point.X - 1, point.Y, point.Z), Map.Felucca);
        var target = new Zombie(); target.MoveToWorld(point, p.Map); target.AIObject.AITimer.Stop(); target.Direction = Direction.North;
        var state = CreatureProfiles.Session(target); state.RecoveryUntil = Core.TickCount + 1000;
        long recovery = state.RecoveryUntil;
        Require(!target.Move(Direction.East), "Knockback fixture lacked voluntary recovery lock");
        NamedCombat.AfterStrike(p, target, true, new FirstRoll());
        Require(target.X == point.X + 1 && target.Y == point.Y && target.Direction == Direction.North
            && state.RecoveryUntil == recovery && CreatureHitRecovery.Remaining(target) > 0,
            "Knockback failed to displace during recovery or changed facing/deadline");
        var wall = new Static(0x80); wall.MoveToWorld(new Point3D(target.X + 1, target.Y, target.Z), target.Map);
        var stopped = target.Location;
        NamedCombat.AfterStrike(p, target, true, new FirstRoll());
        Require(target.Location == stopped && target.Direction == Direction.North && state.RecoveryUntil == recovery,
            "Knockback bypassed a wall or mutated recovery/facing on failure");
        wall.Delete(); TimedEffects.Clear(target); target.Delete(); weapon.Delete();
    }
    private static void Elements()
    {
        var p = Player(); p.RawStr = p.RawDex = 1000;
        var attacker = new TimedEffectDummy(); attacker.MoveToWorld(p.Location, p.Map);
        var raven = NamedGear.Create("unique/275", 99, new FirstRoll()); p.Backpack.DropItem(raven);
        Require(p.EquipItem(raven), "Raven Frost could not equip");
        p.Hits = p.HitsMax - 100; int before = p.Hits;
        AOS.Damage(p, attacker, 100, 0, 0, 100, 0, 0);
        Require(p.Hits == before - 60, "Cold absorb did not reduce and heal its share before damage");
        p.Hits = p.HitsMax;
        AOS.Damage(p, attacker, 100, 0, 0, 100, 0, 0);
        Require(p.Hits == p.HitsMax - 80, "Full-health absorb healed after damage instead of before it");
        p.Backpack.DropItem(raven); raven.Delete();
        var dwarf = NamedGear.Create("unique/274", 99, new FirstRoll()); p.Backpack.DropItem(dwarf);
        Require(p.EquipItem(dwarf), "Dwarf Star could not equip");
        int reduced = 100 - GemCombat.Reduction(p);
        p.Hits = p.HitsMax - 100;SkillHealth.Clear(p);int before256=p.Hits*256;
        AOS.Damage(p, attacker, 100, 0, 100, 0, 0, 0);
        int absorbed256=reduced*256*15/100;
        Require(before256-(p.Hits*256-SkillHealth.Remainder256(p))==reduced*256-2*absorbed256,
            "Fire absorb ran before flat magic reduction or twice through native mitigation");
        p.Backpack.DropItem(dwarf); dwarf.Delete();
        var helmDefinition = NamedGear.Catalog.Items.First(d => NamedGear.Available(d.Id)
            && NamedGear.Catalog.Base(d.BaseCode).ItemType == "circ"
            && d.Properties.Any(e => e.Code == "pierce-ltng") && d.Properties.Any(e => e.Code == "extra-ltng"));
        var helm = NamedGear.Create(helmDefinition.Id, 99, new FirstRoll()); p.Backpack.DropItem(helm);
        Require(p.EquipItem(helm), $"Pierce/elemental-damage named helm could not equip: {helm.GetType().Name}, allowed={ClassGear.CanEquip(helm, p)}, str={p.Str}, dex={p.Dex}, level={ClassStats.Level(p)}, req={ClassGear.RequiredLevel(helm)}");
        var target = new Zombie(); target.SetHits(10000); target.MoveToWorld(p.Location, p.Map); target.AIObject.AITimer.Stop();
        double expected = (100 + ClassGear.Bonus(p, "extra-ltng")) * (50 + ClassGear.Bonus(p, "pierce-ltng")) / 100.0;
        Require(Math.Abs(NamedElements.Damage(p, target, 100, "ltng", 50) - expected) < 1e-9
            && NamedElements.Damage(p, target, 100, "ltng", 100) == 0
            && NamedElements.Resistance(p, target, "ltng", -99) == -100,
            "Elemental enhancement/pierce order, immunity guard or negative resistance cap failed");
        var magicDefinition = NamedGear.Catalog.Items.First(d => NamedGear.Available(d.Id)
            && NamedGear.Catalog.Base(d.BaseCode).RequiredClass is null or "nec"
            && d.Properties.Any(e => e.Code == "dmg-mag"));
        var weapon = NamedGear.Create(magicDefinition.Id, 99, new FirstRoll()); p.Backpack.DropItem(weapon);
        Require(p.EquipItem(weapon), "Magic-damage named weapon could not equip: " + magicDefinition.Id);
        Require(GearEffects.Damage(p, 0, target).Magic > 0, "Named magic damage was lost from the weapon packet");
        target.Delete(); attacker.Delete(); weapon.Delete(); helm.Delete();
    }
    private static void MagicPierce()
    {
        var p = Player(); p.RawStr = p.RawDex = 1000;
        var item = NamedGear.Create("unique/418", 99, new FirstRoll()); p.Backpack.DropItem(item);
        Require(p.EquipItem(item), "Cannot equip source magic-pierce belt"); ClassGear.Refresh(p);
        var target = new TimedEffectDummy(); target.MoveToWorld(new Point3D(p.X + 2, p.Y, p.Z), p.Map);
        int pierce = ClassGear.Bonus(p, "pierce-mag");
        Require(pierce == 3 && NamedElements.Attack(p)
            && Math.Abs(CombatPotions.TeethDamage(p, target, 100, 50) - 53) < 1e-9,
            "Source magic pierce did not reach actual Teeth damage");
        var monster = new Zombie();
        Require(NamedElements.Damage(p, monster, 100, "mag", 100) == 0
            && NamedElements.Damage(p, monster, 100, "mag", -100) == 200,
            "Magic pierce broke immunity or exceeded the resistance floor");
        monster.Delete(); target.Delete(); p.Backpack.DropItem(item); item.Delete();
    }
    private static void Reload()
    {
        NamedLifecycleChecks.Reload(); ReloadCorpse(); ReloadSetVisuals(); ReloadFade();
        var saved = JsonSerializer.Deserialize<Saved>(File.ReadAllText(Manifest));
        Require(World.FindMobile((Serial)saved.Owner) is PlayerMobile, "Named owner vanished");
        var lich = World.FindMobile((Serial)saved.Lich) as PlayerMobile;
        Require(lich != null, "Trang-Oul wearer vanished");
        ClassGear.Refresh(lich);
        Require(lich.BodyMod == 749 && NamedElements.MasteryPercent(lich, "fire") > 0,
            "Trang-Oul did not restore its complete-set bonuses from saved equipment");
        Require(World.FindMobile((Serial)saved.Wolf.Owner) is PlayerMobile wolfOwner
            && World.FindMobile((Serial)saved.Wolf.Pet) is DruidDireWolfBody wolf && wolf.ControlMaster==wolfOwner
            && wolf.Prepared.Snapshot.Birth.Rank == saved.Wolf.Rank && wolf.Permitted(wolfOwner)
            && PersistentMinions.Active(wolfOwner,wolf), "Wolfhowl's Dire Wolf lost its rank or Barbarian owner on reload");
        var summoner = World.FindMobile((Serial)saved.Summoner) as PlayerMobile;
        Require(summoner != null, "Charged summon owner vanished");
        foreach (var expected in saved.Summons)
        {
            var pet = World.FindMobile((Serial)expected.Serial) as BaseCreature;
            int rank = pet is SkeletonGuardian guardian ? guardian.Rank : ReviveNativeActivation.State(pet)?.Setup.Rank ?? 0;
            Require(pet != null && pet.GetType().Name==expected.Type && rank==expected.Rank && pet.ControlMaster==summoner
                && PersistentMinions.Profiles.Find(pet)?.ExpiresUtc == expected.Expires
                && PersistentMinions.Active(summoner,pet) && PersistentMinions.Permitted(summoner,pet,DiabloClass.Amazon),
                $"Saved minion {expected.Type} lost its ownership, rank, expiry, or class");
        }
        foreach (var row in saved.Items)
        {
            var item = World.FindItem((Serial)row.Serial);
            Require(item != null && !item.Deleted && State(item) == row.State && item.Name == row.Name,
                "Named state changed after real save/reload: " + row.Serial);
            ClassGear.Profiles.Store(item, ClassGear.State(item));
        }
    }
}
