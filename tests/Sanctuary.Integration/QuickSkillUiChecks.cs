// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Server;
using Server.Accounting;
using Server.Engines.Harvest;
using Server.Targets;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class QuickSkillUiChecks
{
    private static readonly ILogger _log = LogFactory.GetLogger(typeof(QuickSkillUiChecks));
    private static PlayerMobile _owner;
    private static string TamingOwner => Path.Join(Core.BaseDirectory, "quick-taming-owner.json");
    private static int _mana;
    private static long _action;
    private static void Require(bool value, string why) => GearDropChecks.Require(value, why);
    public static void Configure()
    {
        Command("taming-unlock", () =>
        {
            _owner = World.Mobiles.Values.OfType<PlayerMobile>().Single(p => p.NetState != null);
            var tame = SkillBindingProtocol.AnimalTaming;
            Require(!SkillBindings.QuickAvailable(_owner, tame) && !SkillBindings.Instance.AssignQuick(_owner, 4, tame),
                "Animal Taming was available before Nightwind's lesson");
            YewStory.Add(_owner, YewProgress.Taming);
            Require(SkillBindings.QuickAvailable(_owner, tame), "Learning taming did not unlock the quick binding");
            SkillBindingNetwork.Send(_owner);
        });
        Command("taming-bound", () =>
        {
            ClassCreation.Profiles.TryGet(_owner.Serial, out var profile);
            Require(SkillBindings.Instance.GetQuick(_owner.Serial, profile.Class, 4) == SkillBindingProtocol.AnimalTaming,
                "Hovering Animal Taming and pressing F5 did not bind it");
            File.WriteAllText(TamingOwner, JsonSerializer.Serialize(_owner.Serial.Value));
        });
        Command("taming-reload", () =>
        {
            _owner = (PlayerMobile)World.FindMobile((Serial)JsonSerializer.Deserialize<uint>(File.ReadAllText(TamingOwner)));
            Require(ClassCreation.Profiles.TryGet(_owner.Serial, out var profile) && SkillBindings.QuickAvailable(_owner, SkillBindingProtocol.AnimalTaming)
                && SkillBindings.Instance.GetQuick(_owner.Serial, profile.Class, 4) == SkillBindingProtocol.AnimalTaming,
                "Animal Taming unlock or F5 binding was lost on reload");
        });
        Command("taming-target", () => Require(_owner.Target?.GetType().DeclaringType == typeof(Server.SkillHandlers.AnimalTaming),
            "The assigned key did not start the animal targeting cursor"));
        Command("skinning-bound", () =>
        {
            _owner = World.Mobiles.Values.OfType<PlayerMobile>().Single(p => p.NetState != null);
            Require(ClassCreation.Profiles.TryGet(_owner.Serial, out var profile)
                && SkillBindings.Instance.GetQuick(_owner.Serial, profile.Class, 5) == SkillBindingProtocol.Skinning,
                "Hovering Skinning and pressing F6 did not bind it");
            File.WriteAllText(Path.Join(Core.BaseDirectory, "skinning-ui-owner.json"), _owner.Serial.Value.ToString());
            _owner.MoveToWorld(CombatPractice.FindFloor(Map.Trammel, 5450, 1160), Map.Trammel);
            // Isolate the test blades from the disposable character's starting equipment.
            foreach (var hand in new[] { Layer.OneHanded, Layer.TwoHanded })
                if (_owner.FindItemOnLayer(hand) is BaseWeapon equipped) _owner.BankBox.DropItem(equipped);
            while (_owner.Backpack.FindItemByType<BaseWeapon>() is { } weapon) _owner.BankBox.DropItem(weapon);
            _owner.Backpack.DropItem(new Pickaxe());
            Require(!CorpseSkinning.UseBlade(_owner) && _owner.Target == null, "Mining pick started a carving cursor");
            var bag = new Bag();
            _owner.Backpack.DropItem(bag);
            bag.DropItem(new Dagger());
        });
        Command("skinning-corpse", () =>
        {
            Require(_owner.Target is BladedItemTarget, "Packed dagger did not open the native blade cursor");
            var chicken = new Chicken();
            var corpse = GearDropChecks.Body(chicken, _owner, _owner.Location);
            CorpseSkillRules.Capture(chicken, corpse);
            _owner.Target.Invoke(_owner, corpse);
            Require(corpse.Carved && corpse.Items.OfType<Feather>().Any() && corpse.Items.OfType<RawBird>().Any(),
                "Skinning did not leave feathers and meat on the corpse");
            corpse.Delete();
            chicken.Delete();
            _owner.AddItem(new Hatchet());
        });
        Command("skinning-equipped", () =>
        {
            Require(_owner.Target is HarvestTarget, $"Equipped axe cursor was {_owner.Target?.GetType().Name ?? "missing"}, weapon was {_owner.Weapon?.GetType().Name}");
            var cow = new Cow();
            var corpse = GearDropChecks.Body(cow, _owner, _owner.Location);
            CorpseSkillRules.Capture(cow, corpse);
            _owner.Target.Invoke(_owner, corpse);
            Require(corpse.Carved && corpse.Items.OfType<Hides>().Any() && corpse.Items.OfType<RawRibs>().Any(),
                "The equipped blade did not leave hides and meat on the corpse");
            corpse.Delete();
            cow.Delete();
        });
        Command("skinning-reload", () =>
        {
            _owner = (PlayerMobile)World.FindMobile((Serial)uint.Parse(File.ReadAllText(Path.Join(Core.BaseDirectory, "skinning-ui-owner.json"))));
            Require(ClassCreation.Profiles.TryGet(_owner.Serial, out var profile)
                && SkillBindings.Instance.GetQuick(_owner.Serial, profile.Class, 5) == SkillBindingProtocol.Skinning,
                "Skinning binding did not survive reload");
        });
        Command("setup", () =>
        {
            _owner = (PlayerMobile)Accounts.GetAccount("combatui")[0]; ClassCombat.Stop(_owner); _owner.Target = null;
            _owner.Blessed = true; _owner.Frozen = _owner.Paralyzed = false; ClassCreation.Profiles.AdvanceLevel(_owner, 30);
            foreach (var item in _owner.Items.ToArray())
            { if (item.Layer is not (Layer.Backpack or Layer.Bank or Layer.Hair or Layer.FacialHair) && item is not PotionBeltStorage) { _owner.Backpack.DropItem(item); } }
            Require(ClassCreation.Profiles.TryTrain(_owner.Serial, "necromancer.teeth", out _)
                && ClassCreation.Profiles.TryTrain(_owner.Serial, "necromancer.raiseskeleton", out _), "Quick-cast skill training failed");
            _owner.MoveToWorld(CombatPractice.FindFloor(Map.Trammel, 5450, 1160), Map.Trammel);
            _owner.Mana = _owner.ManaMax;
            SkillBindings.Instance.Assign(_owner, true, CombatAbility.BasicAttack); SkillBindings.Instance.Assign(_owner, false, CombatAbility.Teeth);
            Require(SkeletonPets.TrySummonPosition(_owner, CombatAbility.RaiseSkeleton, out _), "No open ground for the summon fixture");
            foreach (var corpse in _owner.Map.GetItemsInRange<Corpse>(_owner.Location, SkeletonPets.Range))
                throw new InvalidOperationException($"Unexpected corpse near the summon fixture at {corpse.Location}");
        });
        Command("assigned", () =>
        {
            Require(SkillBindings.Instance.GetQuick(_owner.Serial, DiabloClass.Necromancer, 0) == CombatAbility.Teeth
                && SkillBindings.Instance.GetQuick(_owner.Serial, DiabloClass.Necromancer, 1) == CombatAbility.RaiseSkeleton
                && SkillBindings.Instance.GetQuick(_owner.Serial, DiabloClass.Necromancer, 11) == CombatAbility.Teeth
                && SkillBindings.Instance.Get(_owner) == (CombatAbility.Teeth, CombatAbility.RaiseSkeleton), "Hover F1/F2/F12 or mouse assignment failed");
            _mana = _owner.Mana; _action = ClassCombat.For(_owner).NextAction;
        });
        Command("chat", () => Require(_owner.Mana >= _mana && ClassCombat.For(_owner).NextAction == _action,
            "Quick casting consumed chat input"));
        Command("teeth", () =>
        {
            Require(_owner.Mana < _mana && ClassCombat.For(_owner).NextAction > _action
                && SkillBindings.Instance.Get(_owner) == (CombatAbility.Teeth, CombatAbility.RaiseSkeleton), "Quick Teeth did not cast at cursor or changed mouse pair");
            _owner.Mana = _owner.ManaMax; _mana = _owner.Mana;
        });
        Command("invalid", () => Require(SkeletonPets.Count(_owner) == 0 && _owner.Mana >= _mana,
            "A quick cast over the UI summoned or spent mana"));
        Command("raised", () =>
        {
            Require(SkeletonPets.Count(_owner) == 1 && _owner.Mana < _mana
                && SkillBindings.Instance.GetQuick(_owner.Serial, DiabloClass.Necromancer, 1) == CombatAbility.RaiseSkeleton, $"Quick Raise Skeleton failed: count={SkeletonPets.Count(_owner)} pending={ClassCombat.For(_owner).PendingAbility} mana={_owner.Mana}/{_mana}");
            SkeletonPets.Dismiss(_owner); ClassCreation.Profiles.TryGet(_owner.Serial, out var profile);
            ClassCreation.Profiles.ResetAllocatedPoints(_owner, profile); _owner.Mana = _owner.ManaMax;
            _mana = _owner.Mana; _action = ClassCombat.For(_owner).NextAction;
        });
        Command("unavailable", () => Require(_owner.Mana >= _mana && ClassCombat.For(_owner).NextAction == _action
            && SkillBindings.Instance.GetQuick(_owner.Serial, DiabloClass.Necromancer, 0) == CombatAbility.Teeth, "Unavailable saved quick binding cast or disappeared"));
        Command("cleared", () => Require(SkillBindings.Instance.GetQuick(_owner.Serial, DiabloClass.Necromancer, 11) == CombatAbility.None,
            "Clear-binding hover did not clear F12"));
        Command("final", () => Require(SkillBindings.Instance.GetQuick(_owner.Serial, DiabloClass.Necromancer, 0) == CombatAbility.Teeth
            && SkillBindings.Instance.GetQuick(_owner.Serial, DiabloClass.Necromancer, 1) == CombatAbility.RaiseSkeleton
            && SkillBindings.Instance.GetQuick(_owner.Serial, DiabloClass.Necromancer, 11) == CombatAbility.None, "Final quick bar lost bindings"));
    }
    private static object Position(IEntity entity) => new { x = entity.X, y = entity.Y, z = entity.Z, serial = entity.Serial.Value };
    private static void Command(string suffix, Action action)
    {
        string name = "quick-skill-ui-" + suffix;
        ConsoleInputHandler.RegisterCommand(name, "Actual S panel, hover quick bindings, mouse assignment and cursor casting", _ => Core.LoopContext.Post(() =>
        {
            try
            {
                action(); File.WriteAllText(Environment.GetEnvironmentVariable("SANCTUARY_TEST_UI_STATE"),
                    JsonSerializer.Serialize(new { player = Position(_owner), mana = _owner.Mana, itemDelayMs = Math.Max(0, _owner.NextActionTime - Core.TickCount) }));
                _log.Information("{Command}: passed", name);
            }
            catch (Exception error) { _log.Error(error, "{Command}: failed", name); }
        }));
    }
}
