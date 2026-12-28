// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Server;
using Server.Collections;
using Server.ContextMenus;
using Server.Engines.Craft;
using Server.Items;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

public sealed record RepairCost(Type Type, int Amount);
public sealed record RepairResult(bool SavedResources, int Charges);
internal sealed record RepairCharge(string Key, string Name, int Current, int Capacity, bool Ammunition = false);

public sealed class RepairRequest
{
    internal bool Claimed;
    public PlayerMobile Owner { get; init; }
    public Item Item { get; init; }
    public BaseVendor Vendor { get; init; }
    public SkillName Skill { get; init; }
    public double SkillValue { get; init; }
    public bool Durability { get; init; }
    public int RestoreCharges { get; init; }
    public int Charges { get; init; }
    public int Capacity { get; init; }
    internal RepairCharge Charge { get; init; }
    internal RepairCharge[] SpellRefills { get; init; } = [];
    public int Gold { get; init; }
    public GearTier Tier { get; init; }
    public GearRarity Rarity { get; init; }
    public NativeGearDetails Native { get; init; }
    public RepairCost[] Costs { get; init; }
    internal object Parent { get; init; }
    internal ItemOrigin Origin { get; init; }
    internal GearState State { get; init; }
    internal NetState Connection { get; init; }
}

public static class EquipmentRepairs
{
    public static RepairSettings Settings { get; private set; }
    public static RepairProfiles Profiles { get; private set; }
    public static RepairSkill Bracket(double skill) => Settings.Skills.Last(row => skill >= row.Minimum);
    public static RepairTier Tier(GearTier tier) => Settings.Tiers.Single(row => row.Tier == tier);
    public static void Load()
    {
        var rows = BalanceCatalog.Read<RepairSettings>("repairs");
        if (rows.Length != 1) { throw new InvalidDataException("One repair settings row is required."); }
        Settings = rows[0];
        if (Settings.Tiers.Length != 3 || Settings.Skills.Length != 4
            || !Settings.Tiers.Select(t => t.Tier).Order().SequenceEqual(Enum.GetValues<GearTier>())
            || !Settings.Skills.Select(s => s.Minimum).SequenceEqual(new double[] { 0, 80, 100, 120 })
            || Settings.NpcSkill is < 0 or > 120)
        { throw new InvalidDataException("Invalid repair settings."); }
        foreach (var tier in Settings.Tiers)
        {
            if (tier.Gold is < 0 or > 60000) { throw new InvalidDataException("Invalid repair tier."); }
        }
        foreach (var skill in Settings.Skills)
        {
            if (skill.SavingChance is < 0 or > 100) { throw new InvalidDataException("Invalid repair skill bracket."); }
        }
    }
    public static void Configure()
    {
        Profiles = new RepairProfiles();
        TradeSkillHooks.RepairUsed = (from, system, tool, deed) =>
        {
            if (!ClassProfessions.Affected(from)) { return false; }
            from.SendMessage("Equipment repairs are handled by vendors. Bring your gear to a blacksmith, tailor, bowyer or tinker.");
            return true;
        };
        TradeSkillHooks.WandCreated = (wand, charges) => Profiles.Capture(wand, charges);
        ClassEconomyHooks.ServiceEntries = AddEntries;
        EventSink.WorldSave += Profiles.Prune;
    }
    private static void AddEntries(BaseVendor vendor, Mobile from, ref PooledRefList<ContextMenuEntry> entries)
    {
        if (ClassProfessions.Enabled && from is PlayerMobile)
        { entries.Add(new ServiceEntry(vendor)); }
    }
    private sealed class ServiceEntry(BaseVendor vendor) : ContextMenuEntry(1044260, 3)
    {
        public override void OnClick(Mobile from, IEntity target)
        {
            if (from is PlayerMobile player) { RepairGump.Target(player, vendor); }
        }
    }

    public static SkillName? Skill(Item item) => item is BaseJewel ? SkillName.Tinkering : GearDetails.Read(item).Material switch
    {
        GearMaterial.Metal => SkillName.Blacksmith, GearMaterial.Wood => SkillName.Fletching,
        GearMaterial.Leather or GearMaterial.Cloth or GearMaterial.Bone => SkillName.Tailoring, _ => null
    };
    public static bool Ready(PlayerMobile player) => ClassProfessions.Enabled && EquipmentEconomy.Ready(player)
        && player.CanBeginAction<CraftSystem>();
    public static bool ServiceReady(PlayerMobile player, BaseVendor vendor) => Ready(player)
        && vendor is { Deleted: false, Alive: true, IsActiveVendor: true }
        && player.Map == vendor.Map && player.InRange(vendor, PortraitProtocol.NpcInteractionRange) && vendor.CheckVendorAccess(player);
    // Repairable gear is cargo the player carries: in the backpack or worn on the player's own layers.
    private static bool Carried(PlayerMobile player, Item item) => item.IsChildOf(player.Backpack)
        || item.Parent == player && item.Layer is not (Layer.Backpack or Layer.Bank or Layer.Hair or Layer.FacialHair or Layer.Mount);
    private static bool ItemReady(PlayerMobile player, Item item) => Ready(player)
        && item is { Deleted: false, Movable: true, Amount: 1, IsLockedDown: false, IsSecure: false }
        && Carried(player, item) && item.IsAccessibleTo(player) && item.VerifyMove(player)
        && (item.BlessedFor == null || item.BlessedFor == player)
        && (ClassGear.Converted(item) || item is BaseWand) && !ClassGear.CosmeticClothing(item)
        && ClassGear.State(item) is not { Identified: false };
    // Legacy wands lack an original capacity. Preserve current charges and use
    // the native type's constructor ceiling; newly created wands save their roll.
    public static int Capacity(BaseWand wand) => Profiles.Capacity(wand) ?? Math.Max(wand.Charges, wand.WandEffect switch
    {
        WandEffect.Identification => 175,
        WandEffect.Clumsiness or WandEffect.Feeblemindedness or WandEffect.Weakness or WandEffect.ManaDraining => 30,
        _ when Core.ML => 109,
        WandEffect.GreaterHealing => 5, WandEffect.Fireball => 15, WandEffect.Healing => 25,
        WandEffect.Lightning => 20, _ => 30
    });
    internal static IEnumerable<RepairCharge> ChargePools(Item item)
    {
        if (item is BaseWand wand && ClassItemGrants.ClassOf(item) == null)
            yield return new(null, "Spell", wand.Charges, Capacity(wand));
        else
        {
            int capacity = NamedAmmunition.Maximum(item);
            if (capacity > 0)
                yield return new("quantity", "Throwing quantity", NamedAmmunition.Remaining(item), capacity, Ammunition: true);
            foreach (var pool in NamedGear.Charges(item))
                yield return new(pool.Key, ClassAbilities.Label(pool.Ability), pool.Current, pool.Capacity);
        }
    }

    public static RepairRequest Quote(PlayerMobile player, Item item, BaseVendor vendor = null,
        bool durability = true, int charges = 0, Random random = null, string chargeKey = null)
    {
        if (!ItemReady(player, item) || NamedGear.Ethereal(item) || Skill(item) is not { } skill
            || vendor is null || !ServiceReady(player, vendor)) { return null; }
        var native = GearDetails.Read(item);
        bool damaged = native.MaximumDurability > 0 && native.Durability >= 0 && native.Durability < native.MaximumDurability;
        bool normalRepair = durability && chargeKey == null && charges is 0 or -1;
        durability &= damaged;
        NamedAmmunition.Settle(item, TimedEffects.Now);
        var pools = ChargePools(item).ToArray();
        var charge = chargeKey != null ? pools.FirstOrDefault(pool => pool.Key == chargeKey)
            : pools.FirstOrDefault(pool => pool.Current < pool.Capacity) ?? pools.FirstOrDefault();
        if (chargeKey != null && charge == null) { return null; }
        int capacity = charge?.Capacity ?? 0;
        int current = charge?.Current ?? 0;
        if (charges < -1 || capacity > 60000 || current < 0 || current > capacity) { return null; }
        var spells = pools.Where(p => !p.Ammunition).ToArray();
        bool refillAll = normalRepair && spells.Length > 0 && charge is { Ammunition:false };
        int restore = refillAll || charges == -1 ? capacity - current : charges;
        if (restore > capacity - current || !durability && restore == 0) { return null; }
        RepairCharge[] refills = refillAll ? spells.Where(p => p.Current < p.Capacity).ToArray() : [];
        if (refillAll) restore = refills.Sum(p => p.Capacity - p.Current);
        // Vendor durability work costs gold only: a value-proportional fee, truncated to whole pieces.
        int maximum = native.MaximumDurability ?? 0;
        int hits = native.Durability ?? -1;
        bool refilling = restore > 0 && charge.Ammunition;
        bool recharging = restore > 0 && !refilling;
        int price = durability || recharging ? TradePrices.Quote(item, item.ItemData.Value) : 0;
        int fee = durability ? (int)((long)price * (maximum - hits) / maximum) : 0;
        // All spell pools together cost one full repair when empty.
        if (recharging)
            fee += Math.Max(1, (int)((long)price * restore / spells.Sum(p => p.Capacity)));
        // The quote may replace the gear state with its sale offer; capture it afterwards.
        var state = ClassGear.State(item);
        var tier = state?.Tier ?? GearTier.Normal;
        var rarity = state?.Roll.Rarity ?? GearRarity.Normal;
        var band = Tier(tier);
        var costs = new List<RepairCost>();
        if (refilling)
        {
            Type processed = Processed(native);
            // Refill constants are fixed: no roll, no band scaling. The item-5 record shape has no fields to hold them.
            const int refillProcessed = 2;
            const int refillScraps = 1;
            if (processed == null || maximum is not > 0 || hits < 0 || hits > maximum) { return null; }
            costs.Add(new(processed, refillProcessed));
            Type scrap = native.Material switch
            {
                GearMaterial.Metal => typeof(MetalScraps), GearMaterial.Leather => typeof(LeatherStrips),
                GearMaterial.Cloth => typeof(ClothScraps), _ => null
            };
            if (scrap != null) { costs.Add(new(scrap, refillScraps)); }
        }
        if (item is BaseWand capture && Profiles.Capacity(item) == null) { Profiles.Capture(capture, capacity); }
        // Throwing stacks retain their material and service costs.
        int serviceFee = refilling ? vendor is LongWinfeng ? band.Gold * LongWinfeng.FeeMultiplier : band.Gold : 0;
        return new()
        {
            Owner = player, Item = item, Vendor = vendor, Skill = skill,
            SkillValue = Settings.NpcSkill,
            Durability = durability, RestoreCharges = restore, Charges = current, Capacity = capacity, Charge = charge,
            SpellRefills = refills, Gold = fee + serviceFee,
            Native = native, Tier = tier, Rarity = rarity,
            Costs = costs.ToArray(), Parent = item.Parent,
            Origin = item.Origin, State = state, Connection = player.NetState
        };
    }
    public static Type Processed(NativeGearDetails native) => native.Material switch
    {
        GearMaterial.Cloth => typeof(Cloth), GearMaterial.Bone => typeof(Bone),
        GearMaterial.Metal => CraftResources.GetInfo(native.Resource)?.ResourceTypes.FirstOrDefault(t => typeof(BaseIngot).IsAssignableFrom(t)),
        GearMaterial.Leather => CraftResources.GetInfo(native.Resource)?.ResourceTypes.FirstOrDefault(t => typeof(BaseLeather).IsAssignableFrom(t)),
        GearMaterial.Wood => CraftResources.GetInfo(native.Resource)?.ResourceTypes.FirstOrDefault(t => typeof(Board).IsAssignableFrom(t)),
        _ => null
    };
    public static bool Commit(RepairRequest request, out RepairResult result, Random random = null)
    {
        result = null;
        if (request == null || request.Claimed) { return false; }
        request.Claimed = true;
        var player = request.Owner; var item = request.Item;
        if (!ItemReady(player, item) || !ReferenceEquals(player.NetState, request.Connection)
            || !ReferenceEquals(item.Parent, request.Parent) || item.Origin != request.Origin
            || !ReferenceEquals(ClassGear.State(item), request.State) || GearDetails.Read(item) != request.Native
            || request.Vendor == null || !ServiceReady(player, request.Vendor))
        { return false; }
        NamedAmmunition.Settle(item, TimedEffects.Now);
        if (request.Charge != null && (request.RestoreCharges > 0 || !request.Charge.Ammunition)
            && !ChargePools(item).Contains(request.Charge))
        { return false; }
        var consumes = new List<(Item Item, int Amount)>();
        foreach (var cost in request.Costs.Append(new(typeof(Gold), request.Gold)))
        {
            int remaining = cost.Amount;
            foreach (var input in player.Backpack.FindItemsByType(cost.Type, true))
            {
                // Coloured types and resource properties must both match.
                if (input.GetType() != cost.Type || !input.IsAccessibleTo(player) || !input.VerifyMove(player)
                    || input.IsLockedDown || input.IsSecure || input is BaseIngot or Board or BaseLeather
                        && EquipmentCrafting.Resource(input) != request.Native.Resource) { continue; }
                int take = Math.Min(remaining, input.Amount);
                if (take > 0) { consumes.Add((input, take)); remaining -= take; }
                if (remaining == 0) { break; }
            }
            if (remaining != 0) { return false; }
        }
        random ??= Random.Shared;
        bool saved = random.Next(100) < Bracket(request.SkillValue).SavingChance;
        foreach (var (input, count) in consumes)
        {
            if (!saved || input is Gold) { input.Consume(count); }
        }
        if (request.Durability)
        {
            SetDurability(item, request.Native.MaximumDurability.Value);
            Profiles.Forget(item);
        }
        if (request.RestoreCharges > 0)
        {
            if (request.Charge.Ammunition)
            {
                NamedAmmunition.Restore(item, request.RestoreCharges);
                Profiles.Forget(item);
            }
            else if (item is BaseWand wand && request.Charge.Key == null)
                wand.Charges += request.RestoreCharges;
            else
            {
                foreach (var pool in request.SpellRefills.Length == 0 ? new[] { request.Charge } : request.SpellRefills)
                {
                    var charge = NamedGear.Charges(item).Single(c => c.Key == pool.Key);
                    int amount = request.SpellRefills.Length == 0 ? request.RestoreCharges : pool.Capacity - pool.Current;
                    if (!NamedGear.ChangeCharges(item, charge, amount))
                        throw new InvalidOperationException("The validated recharge could not be applied.");
                }
            }
        }
        item.InvalidateProperties();
        ClassGear.Changed(player);
        result = new(saved, request.RestoreCharges);
        return true;
    }
    internal const int MaxRepairEntries = 250;
    internal static string ItemName(Item item) => item.Name ?? ClassGear.Base(item)?.Name ?? item.GetType().Name;
    internal static List<(Item Item, int Fee)> RepairLines(PlayerMobile player, BaseVendor vendor)
    {
        var lines = new List<(Item Item, int Fee)>();
        if (player.Backpack == null) { return lines; }
        AddRepairLines(lines, player.Backpack.Items, player, vendor);
        AddRepairLines(lines, player.Items, player, vendor);
        lines.Sort((left, right) => string.CompareOrdinal(ItemName(left.Item), ItemName(right.Item)));
        return lines;
    }
    private static void AddRepairLines(List<(Item Item, int Fee)> lines, List<Item> items, PlayerMobile player, BaseVendor vendor)
    {
        foreach (var item in items)
        {
            if (lines.Count >= MaxRepairEntries) { return; }
            if (!Carried(player, item)) { continue; }
            if (Quote(player, item, vendor, durability: true, charges: -1) is { } quote)
            { lines.Add((item, quote.Gold)); }
        }
    }
    internal static byte[] RepairListBytes(PlayerMobile player, BaseVendor vendor)
    {
        var lines = RepairLines(player, vendor);
        var names = new byte[lines.Count][];
        int length = 12;
        for (int i = 0; i < lines.Count; i++)
        {
            names[i] = Encoding.UTF8.GetBytes(ItemName(lines[i].Item));
            length += 16 + names[i].Length;
        }
        var writer = new SpanWriter(length);
        writer.Write((byte)0xBF);
        writer.Write((ushort)length);
        writer.Write(PortraitProtocol.SubCommand);
        writer.Write(PortraitProtocol.Version);
        writer.Write(PortraitProtocol.RepairList);
        writer.Write(vendor.Serial);
        writer.Write((byte)lines.Count);
        for (int i = 0; i < lines.Count; i++)
        {
            var item = lines[i].Item;
            writer.Write(item.Serial);
            writer.Write((ushort)item.ItemID);
            writer.Write((ushort)item.Hue);
            writer.Write((ushort)1);
            writer.Write((uint)lines[i].Fee);
            writer.Write((ushort)names[i].Length);
            writer.Write(names[i]);
        }
        var packet = writer.Span.ToArray();
        writer.Dispose();
        return packet;
    }
    internal static void SendRepairList(PlayerMobile player, BaseVendor vendor)
    {
        if (!ServiceReady(player, vendor) || player.NetState is not { } connection) { return; }
        if (!ScriptedDialogue.SendVendorShop(vendor, player, VendorShopTabs.Repair)) { return; }
        connection.Send(RepairListBytes(player, vendor));
    }
    internal static void CommitRepairTab(PlayerMobile player, SpanReader reader)
    {
        if (player.Backpack == null) { return; }
        var vendor = World.FindMobile((Serial)reader.ReadUInt32()) as BaseVendor;
        byte count = reader.ReadByte();
        if (vendor == null || reader.Remaining != count * 4 || !ServiceReady(player, vendor)) { return; }
        for (int i = 0; i < count; i++)
        {
            var serial = (Serial)reader.ReadUInt32();
            var item = World.FindItem(serial);
            var request = item != null && Carried(player, item)
                ? Quote(player, item, vendor, durability: true, charges: -1) : null;
            if (request == null)
            { player.SendMessage("That item or the merchant has changed. Nothing was consumed for it."); continue; }
            if (!Commit(request, out var result))
            { player.SendMessage("Nothing was consumed. Check the item, resources or merchant, then try again."); continue; }
            string amount = result.Charges > 0 ? $" Charges restored: {result.Charges}." : "";
            player.SendMessage(request.Durability ? $"Work complete. Durability restored.{amount}" : $"Work complete.{amount}");
            if (result.SavedResources && request.Costs.Length > 0) { player.SendMessage("Your materials were saved."); }
            if (request.Durability && vendor is LongWinfeng longWinfeng) { longWinfeng.AfterRepair(player); }
        }
    }
    private static void SetDurability(Item item, int maximum)
    {
        switch (item)
        {
            case BaseWeapon weapon: weapon.MaxHitPoints = maximum; weapon.HitPoints = maximum; break;
            case BaseArmor armor: armor.MaxHitPoints = maximum; armor.HitPoints = maximum; break;
            case BaseClothing clothing: clothing.MaxHitPoints = maximum; clothing.HitPoints = maximum; break;
            case BaseJewel jewel: jewel.MaxHitPoints = maximum; jewel.HitPoints = maximum; break;
        }
    }
}