using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using Server;
using Server.Accounting;
using Server.Collections;
using Server.ContextMenus;
using Server.Gumps;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary.Integration;

public static class RepairUiChecks
{
    private static readonly ILogger _logger = LogFactory.GetLogger(typeof(RepairUiChecks));
    private static PlayerMobile _player;
    private static BaseVendor _vendor;
    private static Longsword _sword;
    private static PlateChest _worn;
    private static HealWand _wand;
    private static int _capacity;
    private static int _tabFees, _tabGold;
    public static void Configure()
    {
        Register("setup", Setup);
        Register("target", () =>
        {
            ContextMenuEntry service = Service();
            Require(service != null, "Town context menu has no repair service");
            service.OnClick(_player, _vendor);
            Require(_player.Target != null, "NPC service did not start target");
            Require(_player.Target.GetType().DeclaringType == typeof(RepairGump), "Repair target is not owned by RepairGump");
            _player.Target.Invoke(_player, _sword);
            Require(_player.FindGump<RepairGump>() != null, "Repair gump did not open");
        });
        Register("cancelled", () =>
        {
            var gump = _player.FindGump<RepairGump>();
            Require(gump != null, "No repair gump open");
            int gold = _player.Backpack.GetAmount(typeof(Gold));
            gump.OnResponse(_player.NetState, new RelayInfo(0, [], [], [], []));
            Require(_sword.HitPoints == 0 && _player.Backpack.GetAmount(typeof(Gold)) == gold
                && _player.Backpack.GetAmount(typeof(CopperIngot)) == 20 && _player.Backpack.GetAmount(typeof(MetalScraps)) == 20,
                "Cancel consumed resources or repaired");
        });
        Register("repaired", () =>
        {
            RepairGump.DisplayTo(_player, _sword, _vendor);
            var gump = _player.FindGump<RepairGump>();
            Require(gump != null, "Repair gump did not reopen");
            int gold = _player.Backpack.GetAmount(typeof(Gold));
            int fee = (int)((long)TradePrices.Quote(_sword, _sword.ItemData.Value) * (_sword.MaxHitPoints - _sword.HitPoints) / _sword.MaxHitPoints);
            gump.OnResponse(_player.NetState, new RelayInfo(1, [], [], [], []));
            var confirm = _player.FindGump<RepairGump>();
            Require(confirm != null, "Cost confirmation did not open");
            confirm.OnResponse(_player.NetState, new RelayInfo(6, [], [], [], []));
            Require(_sword.HitPoints == 20 && _sword.MaxHitPoints == 20
                && _player.Backpack.GetAmount(typeof(Gold)) == gold - fee,
                $"Actual repair confirmation failed: hits={_sword.HitPoints}/{_sword.MaxHitPoints}, gold={_player.Backpack.GetAmount(typeof(Gold))}, expected={gold - fee}");
        });
        Register("npc", () =>
        {
            _vendor = TownMarkets.Profiles.At("Felucca/Britain/Bowyer");
            Approach(_vendor);
            _wand = new HealWand(); _capacity = EquipmentRepairs.Capacity(_wand); _wand.Charges = 0;
            _wand.MaxHitPoints = 20; _wand.HitPoints = 5;
            _player.Backpack.DropItem(_wand);
            _player.Backpack.DropItem(new MagicEssence(500)); _player.Backpack.DropItem(new Gold(1000));
            ContextMenuEntry service = Service();
            Require(service != null, "Town context menu has no repair service");
            service.OnClick(_player, _vendor);
            Require(_player.Target != null, "NPC service did not start target");
            _player.Target.Invoke(_player, _wand);
            Require(_player.FindGump<RepairGump>() != null, "Wand repair gump did not open");
        });
        Register("quantity", () =>
        {
            var gump = _player.FindGump<RepairGump>();
            Require(gump != null, "Wand repair gump did not open");
            int gold = _player.Backpack.GetAmount(typeof(Gold));
            gump.OnResponse(_player.NetState, new RelayInfo(5, [], [], [], []));
            Require(_wand.Charges == 0 && _wand.HitPoints == 5 && _wand.MaxHitPoints == 20
                && _player.Backpack.GetAmount(typeof(Gold)) == gold,
                "NPC selection consumed or billed before confirmation");
        });
        Register("final", () =>
        {
            var gump = _player.FindGump<RepairGump>();
            Require(gump != null, "Cost confirmation did not open");
            int gold = _player.Backpack.GetAmount(typeof(Gold));
            int fee = (int)((long)TradePrices.Quote(_wand, _wand.ItemData.Value) * (_wand.MaxHitPoints - _wand.HitPoints) / _wand.MaxHitPoints);
            gump.OnResponse(_player.NetState, new RelayInfo(6, [], [], [], []));
            Require(_wand.Charges == _capacity && _wand.HitPoints == 20 && _wand.MaxHitPoints == 20
                && _player.Backpack.GetAmount(typeof(Gold)) == gold - fee - EquipmentRepairs.Tier(GearTier.Normal).Gold,
                $"NPC combined repair/fill failed or charged twice: charges={_wand.Charges}/{_capacity}, hits={_wand.HitPoints}/{_wand.MaxHitPoints}, gold={_player.Backpack.GetAmount(typeof(Gold))}");
        });
        Register("tab", () =>
        {
            foreach (var item in _player.Backpack.Items.ToArray()) { item.Delete(); }
            foreach (var worn in _player.Items.ToArray())
            {
                if (worn.Layer is not (Layer.Backpack or Layer.Bank or Layer.Hair or Layer.FacialHair or Layer.Mount))
                { worn.Delete(); }
            }
            _vendor = TownMarkets.Profiles.At("dagger-isle-smith");
            _sword = ItemOrigins.Create(ItemOrigin.Vendor,
                () => new Longsword { Resource = CraftResource.Copper, MaxHitPoints = 20, HitPoints = 0 });
            ClassGear.Profiles.Ensure(_sword);
            _player.Backpack.DropItem(_sword);
            _worn = ItemOrigins.Create(ItemOrigin.Vendor,
                () => new PlateChest { Resource = CraftResource.Copper, MaxHitPoints = 30, HitPoints = 0 });
            ClassGear.Profiles.Ensure(_worn);
            _player.AddToBackpack(_worn);
            Require(_player.EquipItem(_worn), "The worn armour would not equip");
            _player.Backpack.DropItem(new CopperIngot(20));
            _player.Backpack.DropItem(new MetalScraps(20));
            _player.Backpack.DropItem(new Gold(1000));
            _wand = null;
            _capacity = 0;
            Approach(_vendor);
            Require(ScriptedDialogue.SendVendorShop(_vendor, _player, VendorShopTabs.Repair),
                "The Dagger Isle smith does not advertise a repair tab");
            var provisioner = TownMarkets.Profiles.At("dagger-isle-provisioner");
            Require(provisioner != null, "The provisioner fixture is missing");
            Approach(provisioner);
            Require(ScriptedDialogue.SendVendorShop(provisioner, _player, VendorShopTabs.Repair),
                "The provisioner does not advertise a repair tab");
            Approach(_vendor);
            System.Collections.Generic.List<(Item Item, int Fee)> lines = EquipmentRepairs.RepairLines(_player, _vendor);
            Require(lines.Count == 2
                && lines.Any(line => line.Item == _sword && line.Fee > 0)
                && lines.Any(line => line.Item == _worn && line.Fee > 0),
                "The repair list does not hold the damaged sword and the worn armour");
            _tabFees = lines.Sum(line => line.Fee);
            _tabGold = _player.Backpack.GetAmount(typeof(Gold));
            byte[] packet = EquipmentRepairs.RepairListBytes(_player, _vendor);
            int at = 0;
            Require(packet[at] == 0xBF, "Repair list is not an extended command"); at += 1;
            Require(BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(at)) == packet.Length,
                "Repair list declares the wrong length"); at += 2;
            Require(BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(at)) == PortraitProtocol.SubCommand,
                "Repair list carries the wrong subcommand"); at += 2;
            Require(packet[at] == PortraitProtocol.Version, "Repair list carries the wrong version"); at += 1;
            Require(packet[at] == PortraitProtocol.RepairList, "Repair list carries the wrong kind"); at += 1;
            Require(BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(at)) == _vendor.Serial.Value,
                "Repair list names the wrong vendor"); at += 4;
            Require(packet[at] == lines.Count, "Repair list entry count is wrong"); at += 1;
            for (int i = 0; i < lines.Count; i++)
            {
                Item entry = lines[i].Item;
                Require(BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(at)) == entry.Serial.Value,
                    "Repair entry serial is wrong"); at += 4;
                Require(BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(at)) == entry.ItemID,
                    "Repair entry graphic is wrong"); at += 2;
                Require(BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(at)) == (ushort)entry.Hue,
                    "Repair entry hue is wrong"); at += 2;
                Require(BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(at)) == 1,
                    "Repair entry amount is wrong"); at += 2;
                Require(BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(at)) == (uint)lines[i].Fee,
                    "Repair entry fee is wrong"); at += 4;
                int nameLength = BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(at)); at += 2;
                Require(Encoding.UTF8.GetString(packet, at, nameLength) == EquipmentRepairs.ItemName(entry),
                    "Repair entry name is wrong"); at += nameLength;
            }
            Require(at == packet.Length, "Repair list has trailing bytes");
            File.WriteAllText(Environment.GetEnvironmentVariable("SANCTUARY_TEST_TAB_STATE"), JsonSerializer.Serialize(new
            {
                vendor = _vendor.Serial.Value, count = lines.Count,
                entries = lines.Select(line => new
                {
                    item = line.Item.Serial.Value, graphic = line.Item.ItemID, hue = line.Item.Hue,
                    amount = 1, fee = line.Fee, name = EquipmentRepairs.ItemName(line.Item)
                }).ToArray()
            }));
        });
        Register("tab-final", () =>
        {
            Require(_sword.HitPoints == 20 && _sword.MaxHitPoints == 20
                && _worn.HitPoints == _worn.MaxHitPoints && _worn.HitPoints > 0
                && _player.Backpack.GetAmount(typeof(Gold)) == _tabGold - _tabFees,
                $"Repair tab commit failed: sword={_sword.HitPoints}/{_sword.MaxHitPoints}, worn={_worn.HitPoints}/{_worn.MaxHitPoints}, gold={_player.Backpack.GetAmount(typeof(Gold))}, expected={_tabGold - _tabFees}");
        });
    }
    private static ContextMenuEntry Service()
    {
        var entries = PooledRefList<ContextMenuEntry>.Create();
        ContextMenuEntry service = null;
        try
        {
            _vendor.AddCustomContextEntries(_player, ref entries);
            foreach (var entry in entries) { if (entry.Number == 1044260) { service = entry; break; } }
        }
        finally { entries.Dispose(); }
        return service;
    }
    private static void Approach(BaseVendor vendor)
    {
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                var point = new Point3D(vendor.X + x, vendor.Y + y, vendor.Z);
                if (vendor.Map.CanFit(point, 16, false, false, true))
                { _player.MoveToWorld(point, vendor.Map); return; }
            }
        }
        _player.MoveToWorld(vendor.Location, vendor.Map);
    }
    private static void Setup()
    {
        var account = Accounts.GetAccount("combatui");
        if (account == null) { account = new Account("combatui", Guid.NewGuid().ToString("N")); }
        _player = account[0] as PlayerMobile;
        if (_player == null)
        {
            _player = new PlayerMobile { Body = 0x190, Player = true, Name = "combatui" };
            _player.AddItem(new Backpack());
            account[0] = _player;
            var network = NetState.Instances.FirstOrDefault(x => x.Running && x.Mobile == null && IPAddress.IsLoopback(x.Address));
            if (network != null) { FixtureNetwork.Authenticate(network, _player, "combatui-fixture-"); }
        }
        ClassCreation.Profiles.Assign(_player, DiabloClass.Necromancer);
        ClassCombat.Stop(_player);
        ClassCreation.Profiles.AdvanceLevel(_player, 99); _player.RawStr = 200; _player.RawDex = 200;
        ClassProfessions.Profiles.Confirm(_player, SkillName.Blacksmith);
        _player.Skills[SkillName.Blacksmith].Base = 80;
        _player.MoveToWorld(new Point3D(5450, 1161, 0), Map.Trammel);
        new Static(0xFAF).MoveToWorld(new Point3D(5451, 1160, 0), Map.Trammel);
        new Static(0xFB1).MoveToWorld(new Point3D(5451, 1161, 0), Map.Trammel);
        var removed = _player.Backpack.Items.ToArray(); foreach (var item in removed) { item.Delete(); }
        _sword = ItemOrigins.Create(ItemOrigin.Vendor, () => new Longsword { Resource = CraftResource.Copper, MaxHitPoints = 20, HitPoints = 0 });
        ClassGear.Profiles.Ensure(_sword); _player.Backpack.DropItem(_sword);
        _player.Backpack.DropItem(new CopperIngot(20)); _player.Backpack.DropItem(new MetalScraps(20));
        _player.Backpack.DropItem(new Gold(1000));
        _vendor = TownMarkets.Profiles.At("Felucca/Britain/Smith");
        Approach(_vendor);
    }
    private static void Register(string command, Action action)
    {
        string name = "repair-ui-" + command;
        ConsoleInputHandler.RegisterCommand(name, "Disposable actual repair UI assertions", _ => Core.LoopContext.Post(() =>
        {
            try
            {
                action();
                File.WriteAllText(Environment.GetEnvironmentVariable("SANCTUARY_TEST_UI_STATE"), JsonSerializer.Serialize(new
                { player = _player.Serial.Value, item = _sword.Serial.Value, wand = _wand?.Serial.Value, capacity = _capacity }));
                _logger.Information("{Command}: passed", name);
            }
            catch (Exception error) { _logger.Error(error, "{Command}: failed", name); }
        }));
    }
    private static void Require(bool value, string message)
    {
        if (!value) { throw new InvalidOperationException(message); }
    }
}