using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Server;
using Server.Accounting;
using Server.Engines.Craft;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class RepairChecks
{
    private static readonly ILogger _logger = LogFactory.GetLogger(typeof(RepairChecks));
    private sealed class Rolls(bool save, bool lose, bool saveTool = false) : Random
    {
        private int _roll;
        public override int Next(int maximum) => (_roll++ switch { 0 => save, 1 => lose, _ => saveTool }) ? 0 : maximum - 1;
        public override int Next(int minimum, int maximum) => maximum - 1;
    }
    private sealed record Saved(uint Player, uint Item, uint Wand, string Quote, int Capacity, uint Tool, uint Repaired, int RepairedMaximum,
        uint ThrowingWeapon, int ThrowingQuantity, uint Fletcher, string ThrowingQuote);
    private static string Pathname => Path.Join(Core.BaseDirectory, "repair-check.json");
    public static void Configure()
    {
        Register("repair-check", Check);
        Register("repair-reload-check", Reload);
    }
    private static void Register(string command, Action action) => ConsoleInputHandler.RegisterCommand(command,
        "Disposable T12 repair/recharge checks", _ => Core.LoopContext.Post(() =>
        {
            try { action(); _logger.Information("{Command}: passed", command); }
            catch (Exception error) { _logger.Error(error, "{Command}: failed", command); }
        }));
    private static void Require(bool value, string message)
    {
        if (!value) { throw new InvalidOperationException(message); }
    }
    private static PlayerMobile Player(SkillName skill)
    {
        var player = new PlayerMobile { Body = 0x190, Player = true, Name = "RepairCheck" };
        player.AddItem(new Backpack());
        new Account("repair-" + skill, Guid.NewGuid().ToString("N"))[0] = player;
        ClassCreation.Profiles.Assign(player, DiabloClass.Necromancer);
        ClassCreation.Profiles.AdvanceLevel(player, 99);
        player.RawStr = 200; player.RawDex = 200;
        ClassProfessions.Profiles.Confirm(player, skill);
        player.Skills[skill].Cap = 120; player.Skills[skill].Base = 80;
        Workshop(player);
        return player;
    }
    internal static void Workshop(PlayerMobile player)
    {
        FixtureSpace.Place(player,new Point3D(5550,1151,0),Map.Trammel);
        var skill=ClassProfessions.Profiles.Find(player).Craft;
        CraftFacilities.Register(new(skill,player.Map.Name,player.X+1,player.Y,player.Z,0xFAF));
        if(skill==SkillName.Blacksmith)
        { new Static(0xFAF).MoveToWorld(new Point3D(player.X+1,player.Y,player.Z),player.Map);
          new Static(0xFB1).MoveToWorld(new Point3D(player.X+1,player.Y+1,player.Z),player.Map); }
    }
    private static void Fund(PlayerMobile player, RepairRequest request)
    {
        foreach (var cost in request.Costs.Append(new(typeof(Gold), request.Gold)))
        {
            if (cost.Amount == 0) { continue; }
            var item = cost.Type.CreateInstance<Item>(); item.Amount = cost.Amount;
            player.Backpack.DropItem(item);
        }
    }
    private static string Inventory(PlayerMobile player)
    {
        var items = new List<Item>();
        foreach (var item in player.Backpack.FindItemsByType<Item>(true)) { items.Add(item); }
        return JsonSerializer.Serialize(items.Select(i => new { i.Serial, i.Amount, i.Hue }).OrderBy(i => i.Serial.Value));
    }
    private static void ClearResources(PlayerMobile player)
    {
        var removed = new List<Item>();
        foreach (var item in player.Backpack.FindItemsByType<Item>(true))
        {
            if (item is BaseIngot or Board or BaseLeather or Bone or Cloth or MetalScraps or LeatherStrips or ClothScraps or MagicEssence or Gold)
            { removed.Add(item); }
        }
        foreach (var item in removed) { item.Delete(); }
    }
    private static void Damage(Item item, int hits, int maximum = 20)
    {
        switch (item)
        {
            case BaseWeapon weapon: weapon.MaxHitPoints = maximum; weapon.HitPoints = hits; break;
            case BaseArmor armor: armor.MaxHitPoints = maximum; armor.HitPoints = hits; break;
            case BaseClothing clothing: clothing.MaxHitPoints = maximum; clothing.HitPoints = hits; break;
            case BaseJewel jewel: jewel.MaxHitPoints = maximum; jewel.HitPoints = hits; break;
        }
    }
    // Mirrors EquipmentRepairs.Quote's fee formula exactly, after the engine quote has stored any sale offer.
    private static int Fee(Item item)
    {
        var native = GearDetails.Read(item);
        int maximum = native.MaximumDurability ?? 0; int hits = native.Durability ?? -1;
        return (int)((long)TradePrices.Quote(item, item.ItemData.Value) * (maximum - hits) / maximum);
    }
    private static string QuoteJson(RepairRequest request, int goldAdjustment = 0) =>
        JsonSerializer.Serialize(new { Gold = request.Gold + goldAdjustment, Costs = request.Costs.Select(c => new { Type = c.Type.Name, c.Amount }) });
    internal static void Approach(PlayerMobile player, BaseVendor vendor)
    {
        for (int x = -3; x <= 3; x++)
        {
            for (int y = -3; y <= 3; y++)
            {
                var point = new Point3D(vendor.X + x, vendor.Y + y, vendor.Z);
                if (vendor.Map.CanFit(point,16,false,false,true) && FixtureSpace.ClearOfAllies(player,point,vendor.Map))
                { player.MoveToWorld(point, vendor.Map); return; }
            }
        }
        player.MoveToWorld(vendor.Location, vendor.Map);
    }
    private static void ChargedWearables(PlayerMobile player)
    {
        var vendor = TownMarkets.Profiles.At("Felucca/Britain/Tailor");
        Approach(player, vendor);
        foreach (Item item in new Item[] { new LeatherArms(), new BodySash() })
        {
            player.Backpack.DropItem(item);
            WearableSlotChecks.Set(item, "Wearable:charge:Enchant");
            NamedCharge Pool() => NamedGear.Charges(item).Single();
            RepairRequest Quote() => EquipmentRepairs.Quote(player, item, vendor);
            Require(NamedGear.ChangeCharges(item, Pool(), -50), "Spend half");
            var half = Quote();
            int price = TradePrices.Quote(item, item.ItemData.Value);
            Require(half is { RestoreCharges: 50, Costs.Length: 0 } && half.Gold == Math.Max(1, price / 2),
                "Charge-only repair fee " + item);
            Fund(player, half);
            Require(NamedGear.ChangeCharges(item, Pool(), -50), "Spend remainder");
            string before = Inventory(player);
            Require(!EquipmentRepairs.Commit(half, out _) && Inventory(player) == before, "Stale recharge");
            Damage(item, 10);
            var full = Quote();
            Require(full is { RestoreCharges: 100, Durability: true, Costs.Length: 0 }
                && full.Gold == Fee(item) + Math.Max(1, price), "Combined repair price " + item);
            Fund(player, full);
            int gold = player.Backpack.GetAmount(typeof(Gold));
            Require(EquipmentRepairs.Commit(full, out var result) && result.Charges == 100
                && Pool().Current == 100 && GearDetails.Read(item).Durability == 20
                && player.Backpack.GetAmount(typeof(Gold)) == gold - full.Gold && Quote() == null
                && !EquipmentRepairs.Commit(full, out _), "Combined repair payment " + item);
            item.Delete();
            ClearResources(player);
        }
    }

    private static void Check()
    {
        foreach (var mask in new[] { nameof(DeerMask), nameof(BearMask) })
        {
            var row = EquipmentCrafting.Recipes.First(r => r.Type == mask);
            var stock = TownMarkets.Equipment(row, 99, GearRarity.Normal, new Random(21));
            Require(ClassGear.State(stock).ClassSkills.Length == 3, "Vendor grants " + mask);
            stock.Delete();
        }
        new Static(0xFAF).MoveToWorld(new Point3D(5551, 1150, 0), Map.Trammel);
        new Static(0xFB1).MoveToWorld(new Point3D(5551, 1151, 0), Map.Trammel);
        var smithVendor = TownMarkets.Profiles.At("Felucca/Britain/Smith");
        var npcBowyer = TownMarkets.Profiles.At("Felucca/Britain/Bowyer");
        var players = new Dictionary<SkillName, PlayerMobile>();
        foreach (var skill in new[] { SkillName.Blacksmith, SkillName.Tailoring, SkillName.Fletching, SkillName.Tinkering })
        { var player = Player(skill); players.Add(skill, player); Approach(player, smithVendor); }

        ChargedWearables(players[SkillName.Tailoring]);
        var steel = NamedGear.Create("unique/135", 99, new Random(317), identified:true);
        var buyer = players[SkillName.Blacksmith];
        buyer.Backpack.DropItem(steel);
        foreach (var pool in NamedGear.Charges(steel).ToArray())
            Require(NamedGear.ChangeCharges(steel,pool,-pool.Current),"Drain Spellsteel");
        var refill = EquipmentRepairs.Quote(buyer,steel,smithVendor);
        Require(refill is { SpellRefills.Length: > 1, Costs.Length: 0 }
            && refill.Gold == TradePrices.Quote(steel,steel.ItemData.Value),"Full recharge price");
        Fund(buyer,refill);
        Require(EquipmentRepairs.Commit(refill,out _) && NamedGear.Charges(steel).All(c => c.Current == c.Capacity),
            "Normal repair did not recharge every spell");
        steel.Delete();
        ClearResources(buyer);
        Approach(players[SkillName.Tailoring], smithVendor);
        int repaired = 0;
        foreach (var row in EquipmentCrafting.Recipes)
        {
            var player = players[row.Skill];
            var item = ItemOrigins.Create(ItemOrigin.Crafted, () => EquipmentCrafting.Resolve(row.Type).CreateInstance<Item>());
            var material = EquipmentCrafting.PhysicalMaterial(item.GetType());
            var resource = material switch
            {
                GearMaterial.Metal => CraftResource.Copper, GearMaterial.Wood => CraftResource.YewWood,
                GearMaterial.Leather => CraftResource.BarbedLeather, _ => CraftResource.None
            };
            EquipmentCrafting.Finish(item, player, row, resource, 0, CraftQuality.Average, new Random(17));
            player.Backpack.DropItem(item);
            // Natural non-wearing footwear and cosmetic cloth remain non-wearing/cosmetic.
            if (GearDetails.Read(item).MaximumDurability is not > 0 || ClassGear.CosmeticClothing(item))
            { item.Delete(); continue; }
            Damage(item, 0);
            var request = EquipmentRepairs.Quote(player, item, smithVendor);
            Require(request != null && request.Costs.Length == 0, "No gold-only repair route: " + row.Id);
            Fund(player, request);
            Require(EquipmentRepairs.Commit(request, out var result, new Rolls(false, false)) && result.Charges == 0
                && GearDetails.Read(item) is { Durability: 20, MaximumDurability: 20 }, "Recipe repair failed: " + row.Id);
            Require(!EquipmentRepairs.Commit(request, out _), "Repair replay succeeded");
            ClearResources(player); item.Delete(); repaired++;
        }
        Require(repaired > 300, "Repair cohort unexpectedly small");

        var smith = players[SkillName.Blacksmith];
        var sword = ItemOrigins.Create(ItemOrigin.Crafted, () => new Longsword { Resource = CraftResource.Copper }); smith.Backpack.DropItem(sword);
        ClassGear.Profiles.Ensure(sword); Damage(sword, 3);
        var first = EquipmentRepairs.Quote(smith, sword, smithVendor);
        Require(first != null && first.Costs.Length == 0 && first.Gold == Fee(sword), "Durability-only fee wrong");
        var reopened = EquipmentRepairs.Quote(smith, sword, smithVendor, random: new Random(999));
        Require(reopened.Gold == first.Gold && reopened.Costs.SequenceEqual(first.Costs), "Reopen rerolled repair cost");
        string before = Inventory(smith);
        Require(!EquipmentRepairs.Commit(first, out _, new Rolls(true, false)) && Inventory(smith) == before,
            "Missing gold permitted saving-roll fishing");
        var rejected = EquipmentRepairs.Quote(smith, sword, smithVendor); Fund(smith, rejected);
        sword.HitPoints--;
        before = Inventory(smith);
        Require(!EquipmentRepairs.Commit(rejected, out _) && before == Inventory(smith), "Stale damage consumed resources");
        rejected = EquipmentRepairs.Quote(smith, sword, smithVendor); var parent = sword.Parent;
        var bag = new Bag(); smith.Backpack.DropItem(bag); bag.DropItem(sword);
        Require(!EquipmentRepairs.Commit(rejected, out _), "Moved item accepted stale request");
        smith.Backpack.DropItem(sword); bag.Delete();
        ClearResources(smith);
        var changed = EquipmentRepairs.Quote(smith, sword, smithVendor); Fund(smith, changed);
        ClassGear.Profiles.Convert(sword, 99, GearRarity.Magic, new Random(17));
        before = Inventory(smith);
        Require(!EquipmentRepairs.Commit(changed, out _) && Inventory(smith) == before, "Changed gear state accepted");
        var moved = EquipmentRepairs.Quote(smith, sword, smithVendor);
        smith.MoveToWorld(new Point3D(5570, 1151, 0), Map.Trammel);
        Require(!EquipmentRepairs.Commit(moved, out _) && EquipmentRepairs.Quote(smith, sword, smithVendor) == null, "Remote workshop accepted");
        Approach(smith, smithVendor);
        var tailor = players[SkillName.Tailoring]; var foreign = new Longsword(); Damage(foreign, 5); tailor.Backpack.DropItem(foreign);
        Approach(tailor, smithVendor); tailor.Skills[SkillName.Blacksmith].Base = 0;
        var foreignQuote = EquipmentRepairs.Quote(tailor, foreign, smithVendor);
        Require(foreignQuote != null && foreignQuote.Skill == SkillName.Blacksmith, "Foreign item blocked by public service");
        Fund(tailor, foreignQuote);
        Require(EquipmentRepairs.Commit(foreignQuote, out _, new Rolls(false, false))
            && GearDetails.Read(foreign).Durability == GearDetails.Read(foreign).MaximumDurability,
            "Vendor refused a foreign item from an unskilled player");
        foreign.Delete(); ClearResources(tailor);
        var nativeTool = new SmithHammer(); smith.Backpack.DropItem(nativeTool);
        Repair.Do(smith, DefBlacksmithy.CraftSystem, nativeTool);
        Require(smith.Target == null, "Native smithing hammer bypassed separate repair tool");
        Repair.Do(smith, DefBlacksmithy.CraftSystem, new RepairDeed());
        Require(smith.Target == null, "Repair deed bypassed repair resources"); nativeTool.Delete();
        ClearResources(smith);
        foreach (double skill in new[] { 0d, 79d, 120d })
        {
            smith.Skills[SkillName.Blacksmith].Base = skill; Damage(sword, 0);
            var request = EquipmentRepairs.Quote(smith, sword, smithVendor); Fund(smith, request);
            Require(EquipmentRepairs.Commit(request, out _, new Rolls(false, false))
                && GearDetails.Read(sword).Durability == GearDetails.Read(sword).MaximumDurability,
                "Skill base gated the repair: " + skill);
            ClearResources(smith);
        }
        foreach (var tier in Enum.GetValues<GearTier>())
        {
            var row = EquipmentCrafting.Recipes.First(r => r.Type == nameof(Longsword) && r.Tier == tier);
            EquipmentCrafting.Finish(sword, smith, row, CraftResource.Copper, 0, CraftQuality.Average, new Random(17));
            ClassGear.Profiles.Convert(sword, 99, GearRarity.Rare, new Random(17)); Damage(sword, 0);
            var request = EquipmentRepairs.Quote(smith, sword, smithVendor, random: new Random(11));
            Require(request.Costs.Length == 0 && request.Gold == Fee(sword) && request.Tier == tier, "Tier repair route/fee wrong");
            Fund(smith, request);
            Require(EquipmentRepairs.Commit(request, out var result, new Rolls(false, false)) && result.Charges == 0
                && GearDetails.Read(sword).Durability == GearDetails.Read(sword).MaximumDurability, "Tier repair did not restore the maximum");
            ClearResources(smith);
        }
        // Public services accept the same resources without selecting that profession.
        foreach (var (role, skill, item) in new (MarketRole, SkillName, Item)[]
        {
            (MarketRole.Smith, SkillName.Blacksmith, new Longsword()),
            (MarketRole.Tailor, SkillName.Tailoring, new LeatherCap()),
            (MarketRole.Bowyer, SkillName.Fletching, new Bow()),
            (MarketRole.Jeweller, SkillName.Tinkering, new GoldRing())
        })
        {
            var vendor = TownMarkets.Profiles.At($"Felucca/Britain/{role}");
            if (role is MarketRole.Smith or MarketRole.Tailor)
            {
                var market = TownMarkets.Market(vendor);
                var gear = market.Offers.Where(o => o.Equipment).ToArray(); var deadline = market.NextRefresh;
                TownMarkets.Market(vendor);
                Require(market.NextRefresh == deadline && market.Offers.Where(o => o.Equipment).SequenceEqual(gear)
                    && !market.Offers.Any(o => !o.Equipment && World.FindItem(o.Item) is RepairHammer or TailoringRepairKit),
                    "Existing shop rerolled saved gear or still stocks repair tools");
            }
            var worker = players[skill];
            Approach(worker, vendor); worker.Backpack.DropItem(item); Damage(item, 0);
            var request = EquipmentRepairs.Quote(worker, item, vendor: vendor);
            Require(request != null && request.Skill == skill && request.SkillValue == 80
                && request.Costs.Length == 0 && request.Gold == Fee(item), "NPC repair route/skill/fee wrong: " + role);
            Fund(worker, request); before = Inventory(worker);
            worker.MoveToWorld(new Point3D(vendor.X + 10, vendor.Y, vendor.Z), vendor.Map);
            Require(!EquipmentRepairs.Commit(request, out _) && before == Inventory(worker), "Distant NPC charged");
            Approach(worker, vendor); request = EquipmentRepairs.Quote(worker, item, vendor: vendor);
            int goldBefore = worker.Backpack.GetAmount(typeof(Gold));
            Fund(worker, request);
            Require(EquipmentRepairs.Commit(request, out var result, new Rolls(true, false)) && result.SavedResources
                && worker.Backpack.GetAmount(typeof(Gold)) == goldBefore
                && GearDetails.Read(item).Durability == GearDetails.Read(item).MaximumDurability, "NPC durability repair wrong: " + role);
            item.Delete(); ClearResources(worker);
        }
        var wood = players[SkillName.Fletching];
        Approach(wood, npcBowyer);
        var throwing = ThrowingRefills(wood, npcBowyer);
        var wand = new HealWand(); wood.Backpack.DropItem(wand);
        int capacity = EquipmentRepairs.Capacity(wand); wand.ConsumeCharge(wood);
        Require(wand.Charges == capacity - 1, "Native charge consumer did not spend charge");
        Damage(wand, 0);
        var combined = EquipmentRepairs.Quote(wood, wand, npcBowyer, charges: -1);
        Require(combined.RestoreCharges == 1 && combined.Costs.Length == 0
            && combined.Gold == Fee(wand) + Math.Max(1, TradePrices.Quote(wand, wand.ItemData.Value) / capacity), "Combined wand work billed wrongly");
        Fund(wood, combined);
        Require(EquipmentRepairs.Commit(combined, out _, new Rolls(false, false)) && wand.Charges == capacity
            && wand.HitPoints == wand.MaxHitPoints, "Combined wand work failed");
        ClearResources(wood); wand.Charges = Math.Max(0, capacity - 2);
        int maximumBefore = wand.MaxHitPoints;
        var recharge = EquipmentRepairs.Quote(wood, wand, npcBowyer, durability: false, charges: 1);
        Require(recharge.Costs.Length == 0, "Charge-only billed materials");
        Fund(wood, recharge);
        int essenceBefore = wood.Backpack.GetAmount(typeof(MagicEssence)); int goldBeforeWand = wood.Backpack.GetAmount(typeof(Gold));
        Require(EquipmentRepairs.Commit(recharge, out var savedResult, new Rolls(true, false)) && savedResult.SavedResources
            && wood.Backpack.GetAmount(typeof(MagicEssence)) == essenceBefore
            && wood.Backpack.GetAmount(typeof(Gold)) == goldBeforeWand - recharge.Gold
            && wand.Charges == capacity - 1 && wand.MaxHitPoints == maximumBefore, "Saved recharge changed resources or durability");
        var insufficientFee = EquipmentRepairs.Quote(wood, wand, vendor: npcBowyer, durability: false, charges: -1);
        foreach (var cost in insufficientFee.Costs)
        { var input = cost.Type.CreateInstance<Item>(); input.Amount = cost.Amount; wood.Backpack.DropItem(input); }
        before = Inventory(wood);
        Require(!EquipmentRepairs.Commit(insufficientFee, out _, new Rolls(true, false)) && Inventory(wood) == before,
            "Insufficient NPC fee consumed essence");
        Require(EquipmentRepairs.Quote(wood, wand, npcBowyer, durability: false, charges: 60001) == null, "Over-cap recharge accepted");
        var copy = new HealWand(); EquipmentRepairs.Profiles.Copy(wand, copy);
        Require(EquipmentRepairs.Capacity(copy) == capacity && copy.Charges == wand.Charges, "Charge copy lost capacity/count"); copy.Delete();
        ClearResources(wood);
        var retained = new WoodenShield(); wood.Backpack.DropItem(retained); Damage(retained, 5);
        var shieldRequest = EquipmentRepairs.Quote(wood, retained, npcBowyer);
        Require(shieldRequest != null && shieldRequest.Durability, "Wooden shield lost its durability route");
        Fund(wood, shieldRequest);
        Require(EquipmentRepairs.Commit(shieldRequest, out _, new Rolls(false, true)) && GearDetails.Read(retained).Durability == 20 && GearDetails.Read(retained).MaximumDurability == 20,
            "Shield repair did not restore deterministically");
        Require(DefTinkering.CraftSystem.CraftItems.SearchFor(typeof(RepairHammer)) == null
            && DefTinkering.CraftSystem.CraftItems.SearchFor(typeof(TailoringRepairKit)) == null,
            "Obsolete repair tool recipes still registered");
        var companion = new Iolo();
        var frozenWeapon = new Longsword { Resource = CraftResource.Copper, MaxHitPoints = 20, HitPoints = 20 };
        frozenWeapon.Parent = companion;
        Require(ClassGearHooks.WearAllowed?.Invoke(frozenWeapon) == false, "Companion gear remained wearable");
        for (int i = 0; i < 300; i++) { frozenWeapon.WearOnHit(companion, smith); }
        Require(frozenWeapon.HitPoints == 20 && frozenWeapon.MaxHitPoints == 20, "Companion weapon lost durability");
        var control = new Longsword { Resource = CraftResource.Copper, MaxHitPoints = 20, HitPoints = 20 };
        for (int i = 0; i < 300; i++) { control.WearOnHit(smith, smith); }
        Require(control.HitPoints + control.MaxHitPoints < 40, "Unbound weapon never wore down");
        // Save an unaccepted quote and partially spent wand for all later boots.
        Approach(smith, smithVendor);
        Damage(sword, 4, 15);
        var persisted = EquipmentRepairs.Quote(smith, sword, smithVendor);
        Require(persisted != null, "Persisted quote unavailable");
        Damage(wand, 0, 12); wand.Charges = Math.Max(0, capacity - 2);
        var throwingQuote = EquipmentRepairs.Quote(wood, throwing, npcBowyer, durability: false, charges: -1);
        Require(throwingQuote is { RestoreCharges: 1 } && throwing.HitPoints == throwing.MaxHitPoints,
            "Could not quote a refill for an undamaged throwing weapon");
        // The next boot uses the increased tier fee below for throwing refills only.
        File.WriteAllText(Pathname, JsonSerializer.Serialize(new Saved(smith.Serial.Value, sword.Serial.Value, wand.Serial.Value,
            QuoteJson(persisted), capacity, smithVendor.Serial.Value, retained.Serial.Value, 20, throwing.Serial.Value,
            NamedAmmunition.Remaining(throwing), wood.Serial.Value, QuoteJson(throwingQuote, goldAdjustment: 10))));
        File.WriteAllText(Path.Join(Core.BaseDirectory, "Data/Sanctuary/Balance/repairs.json"),
            JsonSerializer.Serialize(new[] { EquipmentRepairs.Settings with
            { Tiers = EquipmentRepairs.Settings.Tiers.Select(t => t with { Gold = t.Gold + 10 }).ToArray() } }));
        _logger.Information("Repair cohort: {Count} durable recipe identities; all tiers, skill boundaries, NPC routes and charge transactions passed", repaired);
    }
    private static BaseWeapon ThrowingRefills(PlayerMobile worker, BaseVendor bowyer)
    {
        ClearResources(worker);
        var item = (BaseWeapon)NamedGear.Create("unique/335", 99, new Random(43)); worker.Backpack.DropItem(item);
        int capacity = NamedAmmunition.Maximum(item), hits = item.HitPoints, maximum = item.MaxHitPoints;
        var state = ClassGear.State(item); var now = TimedEffects.Now;
        for (int i = 0; i < capacity; i++) { Require(NamedAmmunition.Consume(item, now), "Could not empty refill fixture"); }
        var native = GearDetails.Read(item);
        Type scrap = native.Material switch
        {
            GearMaterial.Metal => typeof(MetalScraps), GearMaterial.Leather => typeof(LeatherStrips),
            GearMaterial.Cloth => typeof(ClothScraps), _ => null
        };
        var bundle = new List<RepairCost> { new(EquipmentRepairs.Processed(native), 2) };
        if (scrap != null) { bundle.Add(new(scrap, 1)); }
        var quote = EquipmentRepairs.Quote(worker, item, bowyer, durability: false, charges: -1);
        Require(quote is { Durability: false } && quote.RestoreCharges == capacity
            && quote.Costs.SequenceEqual(bundle) && !quote.Costs.Any(c => c.Type == typeof(MagicEssence)),
            "Throwing refill bypassed the fixed resource bundle");
        var before = Inventory(worker);
        Require(!EquipmentRepairs.Commit(quote, out _) && Inventory(worker) == before && NamedAmmunition.Remaining(item) == 0,
            "Insufficient refill resources consumed or restored anything");
        quote = EquipmentRepairs.Quote(worker, item, bowyer, durability: false, charges: 2); Fund(worker, quote);
        Require(EquipmentRepairs.Commit(quote, out var result, new Rolls(false, true)) && result.Charges == 2
            && NamedAmmunition.Remaining(item) == 2 && item.HitPoints == hits && item.MaxHitPoints == maximum
            && ReferenceEquals(ClassGear.State(item), state) && !EquipmentRepairs.Commit(quote, out _),
            "Partial refill changed durability/identity or allowed replay");
        ClearResources(worker);
        quote = EquipmentRepairs.Quote(worker, item, bowyer, durability: false, charges: -1); Fund(worker, quote);
        NamedAmmunition.Consume(item, now); before = Inventory(worker);
        Require(!EquipmentRepairs.Commit(quote, out _) && Inventory(worker) == before, "Changed throwing quantity accepted stale refill");
        ClearResources(worker);
        quote = EquipmentRepairs.Quote(worker, item, bowyer, durability: false, charges: -1); Fund(worker, quote);
        Require(quote.Gold == EquipmentRepairs.Tier(state.Tier).Gold
            && EquipmentRepairs.Commit(quote, out result, new Rolls(false, true)) && NamedAmmunition.Remaining(item) == capacity
            && item.HitPoints == hits && item.MaxHitPoints == maximum, "NPC refill failed or changed durability");
        Require(EquipmentRepairs.Quote(worker, item, bowyer, durability: false, charges: -1) == null, "Full throwing weapon accepted refill");
        ClearResources(worker);
        Damage(item, maximum - 1, maximum);
        Require(NamedAmmunition.Consume(item, now) && NamedAmmunition.Consume(item, now), "Could not prepare combined refill");
        var repairOnly = EquipmentRepairs.Quote(worker, item, bowyer);
        Require(repairOnly is { Costs.Length: 0 } && repairOnly.Gold == Fee(item), "Durability-only refill billed materials or band fee");
        var combined = EquipmentRepairs.Quote(worker, item, bowyer, charges: 1);
        Require(combined is { Durability: true, RestoreCharges: 1 } && combined.Costs.SequenceEqual(bundle)
            && combined.Gold == repairOnly.Gold + EquipmentRepairs.Tier(state.Tier).Gold, "Combined throwing repair and refill billed wrongly");
        Fund(worker, combined);
        Require(EquipmentRepairs.Commit(combined, out _, new Rolls(false, false)) && item.HitPoints == maximum
            && NamedAmmunition.Remaining(item) == capacity - 1, "Combined throwing repair and refill failed");
        ClearResources(worker);
        var ethereal = NamedGear.Create("unique/386", 99, new Random(2)); worker.Backpack.DropItem(ethereal);
        Require(NamedGear.Ethereal(ethereal), "Ethereal refill fixture changed");
        NamedAmmunition.Consume(ethereal, now);
        Require(EquipmentRepairs.Quote(worker, ethereal, bowyer, durability: false, charges: -1) == null,
            "Ethereal throwing weapon bypassed ordinary repair restrictions"); ethereal.Delete();
        return item;
    }
    private static void Reload()
    {
        var saved = JsonSerializer.Deserialize<Saved>(File.ReadAllText(Pathname));
        var player = (PlayerMobile)World.FindMobile((Serial)saved.Player);
        var item = World.FindItem((Serial)saved.Item);
        var smithVendor = TownMarkets.Profiles.At("Felucca/Britain/Smith");
        Workshop(player);
        Approach(player, smithVendor);
        var quote = EquipmentRepairs.Quote(player, item, smithVendor, random: new Random(54321));
        Require(quote != null && QuoteJson(quote) == saved.Quote,
            $"Unaccepted quote changed after reboot: quote={quote != null}; map={player.Map}; ready={EquipmentRepairs.Ready(player)}; skill={player.Skills[SkillName.Blacksmith].Base}; active={ClassProfessions.Active(player, SkillName.Blacksmith)}; native={GearDetails.Read(item)}; price={EquipmentRepairs.Profiles.Price(item)}");
        var wand = (BaseWand)World.FindItem((Serial)saved.Wand);
        Require(EquipmentRepairs.Capacity(wand) == saved.Capacity && wand.Charges == saved.Capacity - 2
            && GearDetails.Read(World.FindItem((Serial)saved.Repaired)).MaximumDurability == saved.RepairedMaximum
            && GearDetails.Read(World.FindItem((Serial)saved.Repaired)).Durability == saved.RepairedMaximum,
            "Saved charge capacity/durability changed");
        var throwing = World.FindItem((Serial)saved.ThrowingWeapon);
        var wood = (PlayerMobile)World.FindMobile((Serial)saved.Fletcher);
        var bowyer = TownMarkets.Profiles.At("Felucca/Britain/Bowyer");
        Workshop(wood);
        Approach(wood, bowyer);
        var throwingQuote = EquipmentRepairs.Quote(wood, throwing, bowyer, durability: false, charges: -1);
        Require(NamedAmmunition.Remaining(throwing) == saved.ThrowingQuantity && throwingQuote is { RestoreCharges: 1 }
            && QuoteJson(throwingQuote) == saved.ThrowingQuote,
            "Saved throwing quantity or full-durability refill quote changed");
    }
}