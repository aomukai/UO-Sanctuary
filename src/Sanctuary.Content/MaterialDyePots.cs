// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using ModernUO.Serialization;
using Server;
using Server.Engines.Craft;
using Server.Items;
using Server.Multis;
using Server.Targeting;

namespace Sanctuary;

[SerializationGenerator(0)]
public abstract partial class MaterialDyePot : DyeTub
{
    internal const double RequiredAlchemy = 100;
    protected MaterialDyePot() { }
    protected abstract SalvageMaterial Material { get; }

    [CallPriority(101)]
    public static void Initialize()
    {
        if (!ClassProfessions.Enabled) return;
        AddRecipe(typeof(LeatherDyePot), "Leather dye pot", typeof(Leather), "Leather");
        AddRecipe(typeof(MetalDyePot), "Metal dye pot", typeof(IronIngot), "Iron ingot");
        AddRecipe(typeof(WoodDyePot), "Wood dye pot", typeof(Board), "Board");
    }

    private static void AddRecipe(Type pot, string name, Type material, string materialName)
    {
        var system = DefAlchemy.CraftSystem;
        int index = system.AddCraft(pot, "Dye pots", name, RequiredAlchemy, 120, typeof(Dyes), "Dyes", 1, "You need dyes.");
        system.AddRes(index, typeof(Bottle), "Empty bottle", 1, "You need an empty bottle.");
        system.AddRes(index, material, materialName, 1, $"Missing material: {materialName}.");
        system.CraftItems[index].ForceNonExceptional = true;
    }

    private static bool InReach(Mobile from, Item item) => !item.Deleted && item.Map == from.Map
        && from.InRange(item.GetWorldLocation(), 1) && from.InLOS(item);

    private bool CanUsePot(Mobile from) => from.Alive && InReach(from, this) && IsAccessibleTo(from)
        && (Parent == null || IsChildOf(from.Backpack));

    public override void OnDoubleClick(Mobile from)
    {
        if (!CanUsePot(from)) { from.SendLocalizedMessage(500446); return; }
        from.SendMessage(Material == SalvageMaterial.Wood ? "Select wooden equipment, leaf armour or furniture to dye."
            : $"Select a {Material.ToString().ToLowerInvariant()} item to dye.");
        from.Target = new DyeTarget(this);
    }

    private sealed class DyeTarget(MaterialDyePot pot) : Target(1, false, TargetFlags.None)
    {
        protected override void OnTarget(Mobile from, object targeted)
        {
            if (targeted is Item item) pot.Apply(from, item);
        }

        protected override void OnTargetNotAccessible(Mobile from, object targeted)
        {
            // House regions block ordinary interactions with locked-down chairs and tables.
            if (targeted is Item { Parent: null, IsLockedDown: true } item && item is not Container
                && item.CheckTarget(from, this, item) && from.Region.OnTarget(from, this, item))
                pot.Apply(from, item);
            else
                base.OnTargetNotAccessible(from, targeted);
        }
    }

    private static bool IsBed(Item item) => item is SmallBedEastAddon or SmallBedSouthAddon or LargeBedEastAddon or LargeBedSouthAddon
        or ElvenBedEastAddon or ElvenBedSouthAddon;

    private static SalvageMaterial DyeMaterial(Item item)
    {
        if (item is LeafArms or LeafChest or LeafGloves or LeafGorget or LeafLegs or LeafTonlet)
            return SalvageMaterial.Wood;
        if (item is SanctuaryQuiver or Pouch or Bag or Backpack)
            return SalvageMaterial.Leather;
        return EquipmentEconomy.Material(item);
    }

    internal bool Apply(Mobile from, Item target)
    {
        if (!CanUsePot(from) || !InReach(from, target)) { from.SendLocalizedMessage(500446); return false; }
        if (target.Parent is Mobile) { from.SendLocalizedMessage(500861); return false; }
        var item = target is AddonComponent component ? (Item)component.Addon ?? target : target;
        bool furniture = FurnitureAttribute.Check(item) || item is PotionKeg or SanctuaryPotionKeg || IsBed(item)
            || CarpentryCrafting.IsFurniture(item.GetType());
        if (item.QuestItem || (furniture ? SalvageMaterial.Wood : DyeMaterial(item)) != Material)
        { from.SendLocalizedMessage(FailMessage); return false; }

        if (!target.IsAccessibleTo(from) && !(furniture && target.Parent == null && target.IsLockedDown && target is not Container))
        { from.SendLocalizedMessage(500447); return false; }
        if (!item.IsChildOf(from.Backpack))
        {
            var house = furniture && item.Parent == null ? BaseHouse.FindHouseAt(target) : null;
            if (house == null || !house.IsCoOwner(from)
                || !(house.HasLockedDownItem(item) || house.HasSecureItem(item) || house.Addons.Contains(item)))
            {
                from.SendMessage("Put the item in your backpack, or secure the furniture in your home.");
                return false;
            }
        }
        item.Hue = DyedHue;
        from.PlaySound(0x23E);
        return true;
    }
}

[SerializationGenerator(0)]
public partial class LeatherDyePot : MaterialDyePot
{
    [Constructible] public LeatherDyePot() => Name = "leather dye pot";
    protected override SalvageMaterial Material => SalvageMaterial.Leather;
}

[SerializationGenerator(0)]
public partial class MetalDyePot : MaterialDyePot
{
    [Constructible] public MetalDyePot() => Name = "metal dye pot";
    protected override SalvageMaterial Material => SalvageMaterial.Metal;
}

[SerializationGenerator(0)]
public partial class WoodDyePot : MaterialDyePot
{
    [Constructible] public WoodDyePot() => Name = "wood dye pot";
    protected override SalvageMaterial Material => SalvageMaterial.Wood;
}
