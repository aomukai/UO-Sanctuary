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
    private readonly BaseTool _tool;
    private readonly BaseVendor _vendor;
    private readonly RepairRequest _request;
    private readonly RepairCharge[] _pools;
    private bool _answered;
    public override bool Singleton => true;
    private RepairGump(PlayerMobile owner, Item item, BaseTool tool, BaseVendor vendor, RepairRequest request) : base(35, 25)
    {
        _owner = owner; _item = item; _tool = tool; _vendor = vendor; _request = request;
        _pools = request == null ? EquipmentRepairs.ChargePools(item).ToArray() : [];
    }
    public static void Initialize()
    {
        CommandSystem.Register("Repair", AccessLevel.Player, e =>
        {
            if (e.Mobile is PlayerMobile player)
            {
                if (!EquipmentRepairs.Ready(player)) { return; }
                foreach (var tool in player.Backpack.FindItemsByType<BaseTool>(true))
                {
                    if (EquipmentRepairs.RepairTool(tool) && ClassProfessions.Active(player, tool.CraftSystem.MainSkill))
                    { Target(player, tool, null); return; }
                }
                player.SendMessage("Use a repair tool at your public workshop, or choose Repair on the appropriate town merchant.");
            }
        });
    }
    public static void Target(PlayerMobile player, BaseTool tool, BaseVendor vendor)
    {
        if (!EquipmentRepairs.Ready(player) || player.Target != null
            || (vendor != null ? !EquipmentRepairs.ServiceReady(player, vendor)
                : !EquipmentRepairs.RepairTool(tool) || !ClassProfessions.Request(player, tool.CraftSystem.MainSkill, tool, true)))
        { return; }
        player.SendMessage("Select equipment in your backpack to repair or recharge. A cost confirmation follows.");
        player.Target = new ItemTarget(tool, vendor, player.NetState);
    }
    private sealed class ItemTarget(BaseTool tool, BaseVendor vendor, NetState connection) : Target(2, false, TargetFlags.None)
    {
        protected override void OnTarget(Mobile from, object selected)
        {
            if (from is PlayerMobile player && ReferenceEquals(player.NetState, connection) && selected is Item item)
            { DisplayTo(player, item, tool, vendor); }
        }
    }
    public static void DisplayTo(PlayerMobile player, Item item, BaseTool tool = null, BaseVendor vendor = null)
    {
        if (player.NetState == null) { return; }
        if (ClassGear.State(item) is { Identified: false })
        { player.SendMessage("Identify this item before repairing or recharging it."); return; }
        var check = EquipmentRepairs.Quote(player, item, tool, vendor, true, -1);
        if (check == null)
        {
            player.SendMessage("That item needs no supported work, or the tool, active profession, workshop or NPC is unsuitable. Keep it in your backpack.");
            return;
        }
        player.SendGump(new RepairGump(player, item, tool, vendor, null));
    }
    private string Name => _item.Name ?? ClassGear.Base(_item)?.Name ?? _item.GetType().Name;
    protected override void BuildLayout(ref DynamicGumpBuilder b)
    {
        int extra = Math.Max(0, _pools.Length - 1) * 26;
        bool ammunition = _request?.Charge?.Ammunition == true || _pools is [{ Ammunition: true }];
        b.AddPage(); b.AddBackground(0, 0, 570, 440 + extra, 5054);
        b.AddLabel(22, 18, 0x481, ammunition ? "Repair / refill throwing weapon"
            : _vendor == null ? "Repair / recharge equipment" : "Town repair / recharge service");
        b.AddLabel(22, 50, 0x481, $"{Name}");
        b.AddItem(510, 55, _item.ItemID, _item.Hue); b.AddItemProperty(_item.Serial);
        var native = GearDetails.Read(_item);
        b.AddLabel(22, 80, 0x47E, $"Durability: {native.Durability ?? 0} / {native.MaximumDurability ?? 0}");
        if (_request == null)
        {
            bool damaged = native.Durability < native.MaximumDurability && native.MaximumDurability > 0;
            if (damaged)
            {
                b.AddButton(22, 135, 4005, 4007, 1); b.AddLabel(57, 135, 0x481, "Repair durability");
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
            b.AddLabel(22, 350 + extra, 0x47E, "Only durability repairs can lower maximum durability.");
            b.AddLabel(22, 375 + extra, 0x47E, "The next screen shows the cost before you commit.");
        }
        else
        {
            int y = 120;
            foreach (var cost in _request.Costs)
            {
                b.AddLabel(22, y, 0x481, $"{cost.Amount} x {ResourceName(cost.Type)}"); y += 26;
            }
            string restored = ammunition ? "Throwing quantity" : $"{_request.Charge?.Name} charges";
            b.AddLabel(22, 235, 0x481, _request.RestoreCharges > 0
                ? $"Gold fee: {_request.Gold}. {restored} to restore: {_request.RestoreCharges}."
                : $"Gold fee: {_request.Gold}.");
            var bracket = EquipmentRepairs.Bracket(_request.SkillValue);
            if (_request.Durability)
            {
                b.AddLabel(22, 275, 0x21, $"Maximum durability: {bracket.LossChance}% chance to lose {bracket.LossMin}-{bracket.LossMax}, floor 1.");
            }
            else { b.AddLabel(22, 275, 0x47E, ammunition ? "No durability loss." : "No durability loss or physical material cost."); }
            b.AddLabel(22, 310, 0x47E, $"{bracket.SavingChance}% chance to save all materials and essence.");
            b.AddLabel(22, 345, 0x47E, _vendor == null ? "One tool use; crafted tools may save the use." : "Resources come from your backpack. No personal tool needed.");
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
                _owner.SendMessage($"Work complete. Maximum durability lost: {result.LostMaximum}.{amount}");
                if (result.SavedResources) { _owner.SendMessage("Your materials and essence were saved."); }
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
        var request = EquipmentRepairs.Quote(_owner, _item, _tool, _vendor, durability, charges, chargeKey: key);
        if (request != null) { _owner.SendGump(new RepairGump(_owner, _item, _tool, _vendor, request)); }
        else { _owner.SendMessage("The item or service has changed, or that quantity is invalid. Nothing was consumed."); }
    }
}
