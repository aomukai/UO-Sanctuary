// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Server;
using Server.Engines.Craft;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
using Server.Multis;

namespace Sanctuary.Integration;

public static class MaterialDyePotChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(MaterialDyePotChecks));
    private static string Manifest => Path.Join(Core.BaseDirectory, "material-dye-test.json");
    public static void Configure()
    {
        Register("dye-pot-check", Check);
        Register("dye-pot-reload-check", Reload);
    }

    private static void Register(string command, Action action) => ConsoleInputHandler.RegisterCommand(command,
        "Verify Grandmaster dye pots and colour persistence in a disposable world", _ => Core.LoopContext.Post(() =>
        {
            try { action(); Log.Information("{Command}: passed", command); }
            catch (Exception e) { Log.Error(e, "{Command}: failed", command); }
        }));

    private static void Check()
    {
        var player = ImbuingChecks.Player(SkillName.Alchemy);
        var mortar = SocketChecks.Put(player, new MortarPestle(50));
        var system = mortar.CraftSystem;
        var recipes = TradeSkillHooks.CatalogueGroups(player, system).Single(g => g.NameString == "Dye pots").CraftItems;
        CraftingChecks.Require(recipes.Count == 3, "Dye pots missing from the mortar");
        foreach (var recipe in recipes)
        {
            player.Skills.Alchemy.Base = 99.9;
            CraftingChecks.Require(!TradeSkillHooks.CheckRecipe(player, system, recipe, mortar), "Dye pot allowed below Grandmaster");
            player.Skills.Alchemy.Base = 100;
            CraftingChecks.Require(TradeSkillHooks.OffersRecipe(player, recipe) && TradeSkillHooks.CheckRecipe(player, system, recipe, mortar)
                && recipe.GetSuccessChance(player, null, system, false, out bool meets) > 0 && meets, "Dye pot unavailable at Grandmaster");
            player.Skills.Alchemy.Base = 120;
            foreach (var ingredient in recipe.Resources)
                SocketChecks.Put(player, ingredient.ItemType.CreateInstance<Item>());
            recipe.CompleteCraft(1, false, player, system, null, mortar, null);
            CraftingChecks.Require(player.Backpack.Items.Any(i => i.GetType() == recipe.ItemType && i.Origin == ItemOrigin.Crafted),
                $"Failed to craft {recipe.ItemType.Name}");
        }
        var leather = player.Backpack.Items.OfType<LeatherDyePot>().Single();
        var metal = player.Backpack.Items.OfType<MetalDyePot>().Single();
        var wood = player.Backpack.Items.OfType<WoodDyePot>().Single();
        var helmet = SocketChecks.Put(player, new Helmet());
        ClassGear.Profiles.Ensure(helmet);
        var state = ClassGear.State(helmet);
        var other = ImbuingChecks.Player(SkillName.Tinkering);
        var chair = SocketChecks.Put(player, new WoodenChair());
        foreach (var pot in new MaterialDyePot[] { leather, metal, wood })
        {
            CraftingChecks.Require(pot.Redyable && !pot.MetallicHues && pot.CustomHuePicker == null, "Pot did not use the standard dye palette");
            pot.DyedHue = 88;
        }
        var legs = SocketChecks.Put(player, new LeatherLegs());
        var leaf = SocketChecks.Put(player, new LeafChest());
        var ancestralWood = SocketChecks.Put(player, new WoodlandChest());
        CraftingChecks.Require(leather.Apply(player, legs) && !metal.Apply(player, legs) && !leather.Apply(player, leaf)
            && wood.Apply(player, leaf) && wood.Apply(player, ancestralWood) && wood.Apply(player, chair), "Material targeting mismatch");
        metal.OnDoubleClick(player);
        player.Target.Invoke(player, helmet);
        CraftingChecks.Require(helmet.Hue == metal.DyedHue && ClassGear.State(helmet) == state, "Pot target changed equipment stats or failed to colour");
        metal.DyedHue = 121;
        CraftingChecks.Require(player.EquipItem(helmet) && !metal.Apply(player, helmet) && helmet.Hue == 88, "Worn helmet was dyed");
        other.Backpack.DropItem(helmet);
        CraftingChecks.Require(!metal.Apply(player, helmet), "Dyed an item in someone else's backpack");
        player.Backpack.DropItem(helmet);
        CraftingChecks.Require(metal.Apply(player, helmet) && helmet.Hue == 121, "Pot could not be recoloured and reused");
        var house = new SmallOldHouse(player, 0x64);
        house.MoveToWorld(new Point3D(5820, 1200, 0), Map.Trammel);
        player.MoveToWorld(new Point3D(5819, 1200, 7), house.Map);
        chair.MoveToWorld(new Point3D(5820, 1200, 7), house.Map);
        CraftingChecks.Require(!wood.Apply(player, chair), "Loose furniture was recoloured");
        CraftingChecks.Require(house.LockDown(player, chair), "Furniture fixture could not be locked down");
        chair.Hue = 0;
        wood.OnDoubleClick(player);
        player.Target.Invoke(player, chair);
        CraftingChecks.Require(chair.Hue == 88, "House owner could not dye locked-down furniture");
        File.WriteAllText(Manifest, JsonSerializer.Serialize(new[] { metal.Serial.Value, helmet.Serial.Value, chair.Serial.Value }));
    }

    private static void Reload()
    {
        var ids = JsonSerializer.Deserialize<uint[]>(File.ReadAllText(Manifest));
        CraftingChecks.Require(World.FindItem((Serial)ids[0]) is MetalDyePot { DyedHue: 121, Hue: 121 }
            && World.FindItem((Serial)ids[1]) is Helmet { Hue: 121 } && World.FindItem((Serial)ids[2]) is WoodenChair { Hue: 88 },
            "Dye pot, helmet or furniture lost its colour on reload");
    }
}
