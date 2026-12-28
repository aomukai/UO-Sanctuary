// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Commands;
using Server.Gumps;
using Server.Items;
using Server.Mobiles;
using Server.Network;
using Server.Targeting;

namespace Sanctuary;

public sealed class RepairGump : DynamicGump
{
    private readonly PlayerMobile _owner;
    private readonly Item _item;
    private readonly BaseVendor _vendor;
    private readonly RepairRequest _request;
    private readonly RepairCharge[] _pools;
    private bool _answered;
    public override bool Singleton => true;
    private RepairGump(PlayerMobile owner, Item item, BaseVendor vendor, RepairRequest request) : base(35, 25)
    {
        _owner = owner; _item = item; _vendor = vendor; _request = request;
        _pools = request == null ? EquipmentRepairs.ChargePools(item).ToArray() : [];
    }
    public static void Initialize()
    {
        CommandSystem.Register("Repair", AccessLevel.Player, e =>
        {
            if (e.Mobile is not PlayerMobile player || !EquipmentRepairs.Ready(player)) { return; }
            player.SendMessage("Equipment repairs are handled by vendors. Bring your gear to a blacksmith, tailor, bowyer or tinker.");
        });
    }
    public static void Target(PlayerMobile player, BaseVendor vendor)
    {
        if (!EquipmentRepairs.Ready(player) || player.Target != null || !EquipmentRepairs.ServiceReady(player, vendor)) { return; }
        player.SendMessage("Select equipment in your backpack to repair or recharge. A cost confirmation follows.");
        player.Target = new ItemTarget(vendor, player.NetState);
    }
    private sealed class ItemTarget(BaseVendor vendor, NetState connection) : Target(2, false, TargetFlags.None)
    {
        protected override void OnTarget(Mobile from, object selected)
        {
            if (from is PlayerMobile player && ReferenceEquals(player.NetState, connection) && selected is Item item)
            { DisplayTo(player, item, vendor); }
        }
    }
    public static void DisplayTo(PlayerMobile player, Item item, BaseVendor vendor = null)
    {
        if (player.NetState == null) { return; }
        if (ClassGear.State(item) is { Identified: false })
        { player.SendMessage("Identify this item before repairing or recharging it."); return; }
        var check = EquipmentRepairs.Quote(player, item, vendor, true, -1);
        if (check == null)
        {
            player.SendMessage("That item needs no supported work, or the merchant is unsuitable. Keep it in your backpack.");
            return;
        }
        player.SendGump(new RepairGump(player, item, vendor, null));
    }
    private string Name => _item.Name ?? ClassGear.Base(_item)?.Name ?? _item.GetType().Name;
    protected override void BuildLayout(ref DynamicGumpBuilder b)
    {
        int extra = Math.Max(0, _pools.Length - 1) * 26;
        bool ammunition = _request?.Charge?.Ammunition == true || _pools is [{ Ammunition: true }];
        b.AddPage(); b.AddBackground(0, 0, 570, 440 + extra, 5054);
        b.AddLabel(22, 18, 0x481, "Repair / recharge service");
        b.AddLabel(22, 50, 0x481, $"{Name}");
        b.AddItem(510, 55, _item.ItemID, _item.Hue); b.AddItemProperty(_item.Serial);
        var native = GearDetails.Read(_item);
        b.AddLabel(22, 80, 0x47E, $"Durability: {native.Durability ?? 0} / {native.MaximumDurability ?? 0}");
        if (_request == null)
        {
            bool damaged = native.Durability < native.MaximumDurability && native.MaximumDurability > 0;
            bool recharge = _pools.Any(pool => !pool.Ammunition && pool.Current < pool.Capacity);
            if (damaged || recharge)
            {
                b.AddButton(22, 135, 4005, 4007, 1); b.AddLabel(57, 135, 0x481, recharge ? "Repair and refill spell charges" : "Repair durability");
            }
            if (_pools.Length > 0)
            {
                int firstMissing = Array.FindIndex(_pools, pool => pool.Current < pool.Capacity);
                for (int i = 0; i < _pools.Length; i++)
                {
                    var pool = _pools[i];
                    int y = 175 + i * 26;
                    if (_pools.Length > 1)
                        b.AddRadio(22, y, 210, 211, i == Math.Max(0, firstMissing), 100 + i);
                    string name = pool.Ammunition ? pool.Name : $"{pool.Name} charges";
                    b.AddLabel(_pools.Length == 1 ? 22 : 51, y, 0x481, $"{name}: {pool.Current} / {pool.Capacity}");
                }
                bool mixed = !ammunition && _pools.Any(pool => pool.Ammunition);
                b.AddLabel(22, 210 + extra, 0x47E, ammunition || mixed ? "Amount to restore:" : "Charges to restore:");
                b.AddBackground(205, 204 + extra, 100, 30, 3000); b.AddTextEntry(215, 210 + extra, 80, 22, 0, 0, "1");
                b.AddButton(22, 250 + extra, 4005, 4007, 2); b.AddLabel(57, 250 + extra, 0x481, ammunition ? "Refill quantity" : mixed ? "Restore amount" : "Recharge charges");
                b.AddButton(300, 250 + extra, 4005, 4007, 3); b.AddLabel(335, 250 + extra, 0x481, ammunition ? "Fill stack" : mixed ? "Fill selected" : "Fill charges");
                if (damaged)
                {
                    b.AddButton(22, 290 + extra, 4005, 4007, 4); b.AddLabel(57, 290 + extra, 0x481, ammunition || mixed ? "Repair + refill" : "Repair + recharge charges");
                    b.AddButton(300, 290 + extra, 4005, 4007, 5); b.AddLabel(335, 290 + extra, 0x481, "Repair + fill");
                }
            }
            b.AddLabel(22, 325 + extra, 0x47E, "Repairs restore durability to its remaining maximum.");
            b.AddLabel(22, 375 + extra, 0x47E, "The next screen shows the cost before you commit.");
        }
        else
        {
            int y = 120;
            foreach (var cost in _request.Costs)
            {
                b.AddLabel(22, y, 0x481, $"{cost.Amount} x {ResourceName(cost.Type)}"); y += 26;
            }
            string restored = ammunition ? "Throwing quantity" : _request.SpellRefills.Length > 1 ? "Spell charges" : $"{_request.Charge?.Name} charges";
            b.AddLabel(22, 235, 0x481, _request.RestoreCharges > 0
                ? $"Gold fee: {_request.Gold}. {restored} to restore: {_request.RestoreCharges}."
                : $"Gold fee: {_request.Gold}.");
            var bracket = EquipmentRepairs.Bracket(_request.SkillValue);
            if (!_request.Durability)
            {
                b.AddLabel(22, 275, 0x47E, ammunition ? "No durability loss." : "No durability loss or physical material cost.");
            }
            if (_request.Costs.Length > 0) b.AddLabel(22, 310, 0x47E, $"{bracket.SavingChance}% chance to save materials.");
            b.AddLabel(22, 345, 0x47E, "Resources come from your backpack. No personal tool needed.");
            b.AddLabel(22, 375, 0x47E, "Have the full quoted resources available before confirming.");
            b.AddButton(22, 400, 4005, 4007, 6); b.AddLabel(57, 400, 0x481, "Confirm");
        }
        b.AddButton(385, 400 + extra, 4017, 4019, 0); b.AddLabel(420, 400 + extra, 0x481, "Cancel");
    }
    public static string ResourceName(Type type) => type == typeof(MagicEssence) ? "Magic Essence"
        : type == typeof(MetalScraps) ? "Metal Scraps" : type == typeof(LeatherStrips) ? "Leather Strips"
        : type == typeof(ClothScraps) ? "Cloth Scraps"
        : System.Text.RegularExpressions.Regex.Replace(type.Name, "([a-z])([A-Z])", "$1 $2");
    public override void OnResponse(NetState sender, in RelayInfo info)
    {
        if (_answered || sender.Mobile != _owner || !EquipmentRepairs.Ready(_owner)) { return; }
        _answered = true;
        if (_request != null)
        {
            if (info.ButtonID != 6) { return; }
            if (EquipmentRepairs.Commit(_request, out var result))
            {
                string restored = _request.Charge?.Ammunition == true ? "Throwing quantity" : "Charges";
                string amount = result.Charges > 0 ? $" {restored} restored: {result.Charges}." : "";
                _owner.SendMessage(_request.Durability ? $"Work complete. Durability restored.{amount}" : $"Work complete.{amount}");
                if (result.SavedResources && _request.Costs.Length > 0) { _owner.SendMessage("Your materials were saved."); }
                if (_request.Durability && _vendor is LongWinfeng longWinfeng)
                    longWinfeng.AfterRepair(_owner);
            }
            else { _owner.SendMessage("Nothing was consumed. Check the item, resources, tool/workshop or merchant, then try again."); }
            return;
        }
        bool durability = info.ButtonID is 1 or 4 or 5;
        int charges;
        if (info.ButtonID == 1) { charges = 0; }
        else if (info.ButtonID is 3 or 5) { charges = -1; }
        else if (info.ButtonID is 2 or 4 && int.TryParse(info.GetTextEntry(0), out int quantity) && quantity > 0) { charges = quantity; }
        else { return; }
        string key = null;
        if (charges != 0 && _pools.Length > 1)
        {
            int selection = -1;
            foreach (int id in info.Switches)
            {
                if (id < 100 || id - 100 >= _pools.Length || selection >= 0) { return; }
                selection = id - 100;
            }
            if (selection < 0) { return; }
            key = _pools[selection].Key;
        }
        var request = EquipmentRepairs.Quote(_owner, _item, _vendor, durability, charges, chargeKey: key);
        if (request != null) { _owner.SendGump(new RepairGump(_owner, _item, _vendor, request)); }
        else { _owner.SendMessage("The item or service has changed, or that quantity is invalid. Nothing was consumed."); }
    }
}
