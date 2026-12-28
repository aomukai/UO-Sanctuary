// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

public static class ClassGear
{
    private static readonly HashSet<Serial> _refresh = new();
    public static GearProfiles Profiles { get; private set; }
    private static readonly HashSet<string> _implemented = new(StringComparer.Ordinal)
    {
        "str", "dex", "enr", "vit", "hp", "mana", "stam", "att", "att%", "ac", "ac%",
        "dmg%", "dmg-min", "dmg-max", "res-all", "res-fire", "res-cold", "res-ltng", "res-pois",
        "swing1", "swing2", "swing3", "cast1", "cast2", "cast3", "move1", "move2", "move3", "block",
        "balance1", "balance2", "balance3", "gold%", "mag%",
        "ac/lvl", "att%/lvl", "att-demon", "att-undead", "att/lvl", "block2", "cold-len", "cold-max", "cold-min",
        "dmg-cold", "dmg-demon", "dmg-fire", "dmg-ltng", "dmg-pois", "dmg-to-mana", "dmg-undead", "dmg/lvl", "ease",
        "fire-max", "fire-min", "half-freeze", "howl", "hp/lvl", "ignore-ac", "indestruct", "knock", "lifesteal", "light",
        "ltng-max", "ltng-min", "mana-kill", "mana/lvl", "manasteal", "noheal", "red-dmg", "red-mag", "regen", "regen-mana", "regen-stam",
        "rep-dur", "rep-quant", "res-pois-len", "stack", "stamdrain", "thorns"
    };
    public static bool Implemented(AffixDefinition affix)
    {
        foreach (var mod in affix.Modifiers)
        {
            bool wearable = affix.Id.StartsWith("Wearable:", StringComparison.Ordinal)
                && mod.Code is "return-hit" or "gethit-skill" or "hit-skill" or "wearer-aura" or "spell-uses" or "ama" or "sor" or "nec" or "pal" or "bar" or "dru" or "ass" or "war" or "skilltab";
            bool recipeProc = affix.Id.StartsWith("Imbuing:", StringComparison.Ordinal) && mod.Mode == ModifierMode.Proc;
            if ((!wearable && !recipeProc && !_implemented.Contains(mod.Code)) || !OrdinaryAffixProperties.ValidMode(mod))
            {
                return false;
            }
        }
        return true;
    }
    // Class caster wands (the three iwnd/ietm/ngmd bases) keep only caster/generic affixes; the
    // shared type-"wand" pool also covers the generic charged wands, which keep the full pool.
    internal static Func<AffixDefinition, bool> AffixFilter(NormalBase basis)
    {
        if (basis is { Type: "wand", Code: "iwnd" or "ietm" or "ngmd" })
        {
            return affix => Implemented(affix) && ClassWandAffixes.Allows(affix);
        }
        return Implemented;
    }
    public static bool Converted(Item item) => item != null && (item is not WarlockGrimoire||GrimoireEquipment.Ready(item)) && EquipmentBalance.TryGet(item, out var definition)
        && definition.Category != "Unarmed";
    public static GearDefinition Definition(Item item) => item == null ? null : GrimoireEquipment.Definition(item) ?? NamedGear.Definition(item, State(item))
        ?? (EquipmentBalance.TryGet(item, out var definition) ? definition : null);
    public static bool CosmeticClothing(Item item) => Definition(item) is { Category: "Clothing" } definition
        && State(item)?.NamedItemId == null && definition.Slot is not (GearSlot.Belt or GearSlot.Legs or GearSlot.Arms or GearSlot.Head or GearSlot.Feet)
        && EquipmentCrafting.PhysicalMaterial(item.GetType()) != GearMaterial.Leather;
    public static bool Broken(Item item) => item switch
    {
        BaseWeapon weapon => weapon.HitPoints <= 0 && (weapon.MaxHitPoints > 0 || weapon.InitMaxHits > 0),
        BaseArmor armor => armor.HitPoints <= 0 && (armor.MaxHitPoints > 0 || armor.InitMaxHits > 0),
        BaseClothing clothing => clothing.HitPoints <= 0 && (clothing.MaxHitPoints > 0 || clothing.InitMaxHits > 0),
        BaseJewel jewel => jewel.HitPoints <= 0 && (jewel.MaxHitPoints > 0 || jewel.InitMaxHits > 0),
        _ => false
    };
    public static bool KeepBroken(Item item) => Converted(item) && item.RootParent is PlayerMobile player && ClassCombat.Enabled(player);
    public static GearState State(Item item) => item == null ? null : Profiles?.Find(item.Serial);
    public static NormalBase Base(Item item)
    {
        var definition = Definition(item);
        return (State(item)?.BaseCode ?? definition?.BaseCode) is { } code ? WearableSlots.Basis(item, EquipmentBalance.Base(code)) : null;
    }
    internal static NormalBase CombatBase(Item item) => GargoyleBows.Stats(item, Base(item));

    internal static (int Min, int Max) BaseDamage(Item item, NormalBase basis, bool? sourceTwoHanded = null, bool? sourceMelee = null)
    {
        if (GargoyleBows.Matches(item))
            return (basis.TwoHandMin, basis.TwoHandMax);
        if (!(sourceMelee ?? WeaponHands.Melee(item)) && Definition(item).Category == "Throwing" && basis.MissileMax > 0)
            return (basis.MissileMin, basis.MissileMax);
        return (sourceTwoHanded ?? WeaponHands.TwoHanded(item)) && basis.TwoHandMax > 0
            ? (basis.TwoHandMin, basis.TwoHandMax) : (basis.MinDamage, basis.MaxDamage);
    }
    public static GearSlot Slot(Item item)
    {
        var definition = Definition(item);
        if (definition == null || CosmeticClothing(item))
        {
            return GearSlot.Cosmetic;
        }
        // Body armour cannot acquire a second stat slot through a UO-only layer.
        if (definition.Slot == GearSlot.Body && item is BaseArmor && item is not BaseShield && item.Layer is Layer.Arms or Layer.Neck or Layer.Pants or Layer.InnerLegs or Layer.OuterLegs)
        {
            return GearSlot.Cosmetic;
        }
        return definition.Slot;
    }
    public static bool Active(PlayerMobile player, Item item)
    {
        if (item is null) { return false; }
        var slot = Slot(item);
        if (item.Parent != player || !GargoyleBows.CanUse(item, player) || slot == GearSlot.Cosmetic || Broken(item) || State(item) is { Identified: false })
        {
            return false;
        }
        if (slot == GearSlot.Legs) return WearableSlots.ActiveLegs(player, item);
        if(WeaponHands.Member(player,item)){return true;}
        if (slot == GearSlot.Shield)
        {
            foreach (var other in player.Items)
            {
                if (Slot(other) == GearSlot.Weapon && Base(other) is { TwoHanded: true }
                    &&(Base(other).OneOrTwoHanded==false||WarlockHands.Innate(player))&&!WarlockHands.CanPair(player,item,other))
                {
                    return false;
                }
            }
        }
        foreach (var other in player.Items)
        {
            if (slot == GearSlot.Belt && other is PotionTabard && item is not PotionTabard)
            {
                return false;
            }
            if (other != item && Slot(other) == slot && other.Serial.Value < item.Serial.Value)
            {
                if (item is PotionTabard && other is not PotionTabard)
                {
                    continue;
                }
                return false;
            }
        }
        return true;
    }
    internal static int RecipientLevel(Item item) => item?.RootParent is PlayerMobile owner ? ClassStats.Level(owner) : 1;
    public static int Bonus(Item item, string code) => Bonus(item, code, RecipientLevel(item));
    // Summon equipment supplies the recipient's source level explicitly. Item
    // level and the summoner's level are independent contexts.
    internal static int Bonus(Item item, string code, int recipientLevel)
    {
        if (recipientLevel is < 1 or > 99) { throw new ArgumentOutOfRangeException(nameof(recipientLevel)); }
        if (Slot(item) == GearSlot.Cosmetic || Broken(item) || State(item) is not { Identified: true } state)
        {
            return 0;
        }
        int value = GemSockets.Bonus(item, state, code) + NamedGear.Bonus(item, code, recipientLevel);
        value+=OrdinaryAffixProperties.Bonus(state,code,recipientLevel);
        value+=GrimoireEquipment.Bonus(item,code,recipientLevel);
        foreach (var rune in state.Runes) { if (rune.Pattern.EffectCode == code) { value += rune.Percentage; } }
        string materialCode = code switch
        {
            "res-fire" => "resistance-fire", "res-cold" => "resistance-cold", "res-ltng" => "resistance-lightning",
            "res-pois" => "resistance-poison", "res-physical" => "resistance-physical", _ => null
        };
        return value + (materialCode == null ? 0 : Material(item, materialCode));
    }
    public static int Material(Item item, string code)
    {
        if (item == null || Slot(item) == GearSlot.Cosmetic || Broken(item) || State(item) is not { } state)
        {
            return 0;
        }
        int value = 0;
        foreach (var roll in state.MaterialRolls)
        {
            if (roll.Code == code) { value += roll.Value; }
        }
        return value;
    }
    public static int Material(PlayerMobile player, string code)
    {
        int value = 0;
        foreach (var item in player.Items)
        {
            if (Active(player, item)) { value += Material(item, code); }
        }
        return value;
    }
    public static int Bonus(PlayerMobile player, string code)
    {
        int value = NamedGear.SetBonus(player, code);
        foreach (var item in player.Items)
        {
            if (Active(player, item) && WeaponHands.Contributes(player,item,code))
            {
                value += Bonus(item, code);
            }
        }
        return checked(value+ConsumeEffects.StatBonus(player,code));
    }
    private static int Enhanced(Item item, string code, int recipientLevel)
    {
        int value = Bonus(item, code, recipientLevel);
        // Rune percentages apply in every permitted host slot. Local affixes stay local.
        if (item.Parent is PlayerMobile player && Active(player, item))
        {
            if (code == "ac%") { value += NamedGear.SetBonus(player, code); }
            foreach (var other in player.Items)
            {
                if (other == item || !Active(player, other) || State(other) is not { } state) { continue; }
                foreach (var rune in state.Runes) { if (rune.Pattern.EffectCode == code) { value += rune.Percentage; } }
            }
        }
        return value;
    }
    public static int Defense(Item item) => Defense(item, RecipientLevel(item));
    internal static int Defense(Item item, int recipientLevel)
    {
        if (recipientLevel is < 1 or > 99) { throw new ArgumentOutOfRangeException(nameof(recipientLevel)); }
        if (Slot(item) == GearSlot.Cosmetic || Broken(item) || Base(item) is not { } basis)
        {
            return 0;
        }
        if (basis.MaxDefense <= 0) { return Bonus(item, "ac", recipientLevel); }
        int enhanced = Enhanced(item, "ac%", recipientLevel);
        int defense = enhanced > 0 ? basis.MaxDefense + 1 : State(item)?.Defense
            ?? basis.MinDefense + (int)(item.Serial.Value % (uint)(basis.MaxDefense - basis.MinDefense + 1));
        if (NamedGear.Ethereal(item)) { defense = defense * 3 / 2; }
        return defense * (100 + enhanced) / 100 + Bonus(item, "ac", recipientLevel);
    }
    public static (int Min, int Max) Damage(Item item) => Damage(item, RecipientLevel(item));
    internal static (int Min, int Max) Damage(Item item, int recipientLevel, bool? sourceTwoHanded = null, bool? sourceMelee = null)
    {
        if (recipientLevel is < 1 or > 99) { throw new ArgumentOutOfRangeException(nameof(recipientLevel)); }
        if (item == null || !Converted(item))
        {
            return (1, 2);
        }
        if (Slot(item) != GearSlot.Weapon || Broken(item) || CombatBase(item) is not { } basis)
        {
            return (0, 0);
        }
        var (min, max) = BaseDamage(item, basis, sourceTwoHanded, sourceMelee);
        int enhanced = Enhanced(item, "dmg%", recipientLevel);
        if (NamedGear.Ethereal(item)) { min = min * 3 / 2; max = max * 3 / 2; }
        int levelMaximum = ItemDamageOperations.LevelMaximum(max, Bonus(item, "dmg-max%", recipientLevel));
        min = min * (100 + enhanced) / 100 + Bonus(item, "dmg-min", recipientLevel);
        max = max * (100 + enhanced) / 100 + Bonus(item, "dmg-max", recipientLevel) + levelMaximum;
        return (min, Math.Max(min, max));
    }
    public static int RequiredLevel(Item item)
    {
        if (Slot(item) == GearSlot.Cosmetic)
            return 0;
        var saved = State(item);
        int level = saved?.Roll.RequiredLevel ?? Base(item)?.RequiredLevel ?? 0;
        if (GargoyleBows.Matches(item))
            level = Math.Max(level, CombatBase(item)?.RequiredLevel ?? 0);
        if (saved!=null && Array.Exists(saved.Gems,gem=>gem.Facet!=null))
            level=Math.Max(level,RainbowFacetRoll.RequiredLevel);
        return Math.Max(level, RuneSockets.RequiredLevel(saved != null ? RuneSockets.Filled(saved) : 0));
    }
    public static int BlockChance(PlayerMobile player)
    {
        Item shield = null;
        foreach (var item in player.Items)
        {
            if (Slot(item) == GearSlot.Shield && Active(player, item))
            {
                shield = item;
                break;
            }
        }
        if (shield == null || ClassMovement.IsRunning(player, Core.TickCount)
            || !ClassCreation.Profiles.TryGet(player.Serial, out var profile))
        {
            return 0;
        }
        return Math.Clamp(((Base(shield)?.Block ?? 0) + ClassBlock(profile.Class) + Bonus(player, "block")+HolyShields.BlockBonus(player))
            * Math.Max(0, player.Dex - 15) / (2 * profile.Level), 0, 75);
    }
    internal static int ClassBlock(DiabloClass characterClass) => characterClass switch
    {
        DiabloClass.Paladin => 30,
        DiabloClass.Amazon or DiabloClass.Barbarian or DiabloClass.Assassin or DiabloClass.Warlock => 25,
        _ => 20
    };
    public static int? Stat(Item item, ClassGearStat stat)
    {
        if (!Converted(item))
        {
            return null;
        }
        if(stat is ClassGearStat.StrengthRequirement or ClassGearStat.DexterityRequirement
            &&DualEquip.RequirementOwner(item) is{} actor&&WarlockLevitation.TryRequirements(actor,item,out int strength,out int dexterity))
        {return stat==ClassGearStat.StrengthRequirement?strength:dexterity;}
        var basis = Slot(item) == GearSlot.Cosmetic ? null : CombatBase(item);
        return stat switch
        {
            ClassGearStat.MinDamage => Damage(item).Min,
            ClassGearStat.MaxDamage => Damage(item).Max,
            ClassGearStat.Defense => Defense(item),
            ClassGearStat.StrengthRequirement => Math.Max(0, (basis?.Strength ?? 0) - (NamedGear.Ethereal(item) ? 10 : 0)) * Math.Max(0, 100 + Bonus(item, "ease")) / 100,
            ClassGearStat.DexterityRequirement => Math.Max(0, (basis?.Dexterity ?? 0) - (NamedGear.Ethereal(item) ? 10 : 0)) * Math.Max(0, 100 + Bonus(item, "ease")) / 100,
            ClassGearStat.IntelligenceRequirement => 0,
            ClassGearStat.StrengthBonus => EffectiveBonus(item, "str"),
            ClassGearStat.DexterityBonus => EffectiveBonus(item, "dex"),
            ClassGearStat.IntelligenceBonus => EffectiveBonus(item, "enr"),
            _ => 0
        };
    }
    private static int EffectiveBonus(Item item, string code) => item.Parent is PlayerMobile player && (!Active(player, item) || !WeaponHands.Contributes(player,item,code))
        ? 0 : Bonus(item, code);
    private static string AttributeCode(AosAttribute attribute) => attribute switch
    {
        AosAttribute.BonusStr => "str", AosAttribute.BonusDex => "dex", AosAttribute.BonusInt => "enr",
        AosAttribute.BonusHits => "hp", AosAttribute.BonusMana => "mana", AosAttribute.BonusStam => "stam",
        AosAttribute.AttackChance => "att%", AosAttribute.DefendChance => "ac%", _ => null
    };
    private static int Attribute(Item item, AosAttribute attribute)
    {
        var code = AttributeCode(attribute);
        if (code != null)
        {
            return EffectiveBonus(item, code);
        }
        return attribute switch
        {
            AosAttribute.WeaponSpeed => EffectiveBonus(item, "swing1") + EffectiveBonus(item, "swing2") + EffectiveBonus(item, "swing3"),
            AosAttribute.CastSpeed => EffectiveBonus(item, "cast1") + EffectiveBonus(item, "cast2") + EffectiveBonus(item, "cast3"),
            AosAttribute.WeaponDamage => EffectiveBonus(item, "dmg%"), _ => 0
        };
    }
    public static int? MobileAttribute(Mobile mobile, AosAttribute attribute)
    {
        if (mobile is not PlayerMobile player || !ClassCombat.Enabled(player))
        {
            return null;
        }
        int value = 0;
        foreach (var item in player.Items)
        {
            if (Active(player, item))
            {
                value += Attribute(item, attribute);
            }
        }
        return value;
    }
    public static int RunBonus(PlayerMobile player)
    {
        int frw = Math.Max(0, Bonus(player, "move1") + Bonus(player, "move2") + Bonus(player, "move3"));
        return 120 * frw / (120 + frw);
    }
    public static bool? CanEquip(Item item, Mobile mobile)
    {
        if (mobile is not PlayerMobile player || !ClassCombat.Enabled(player))
        {
            // An item still worn by a Warlock may expose that owner's native
            // requirement getter. Validate the recipient's raw requirements
            // before native NPC equip so the owner's skill cannot leak.
            if(Converted(item)&&item.Parent is PlayerMobile wearer&&WarlockLevitation.Applies(wearer,item))
            {
                var npcBasis=CombatBase(item);int strength=Math.Max(0,npcBasis.Strength-(NamedGear.Ethereal(item)?10:0))*Math.Max(0,100+Bonus(item,"ease"))/100;
                int dexterity=Math.Max(0,npcBasis.Dexterity-(NamedGear.Ethereal(item)?10:0))*Math.Max(0,100+Bonus(item,"ease"))/100;
                if(mobile.Str<strength||mobile.Dex<dexterity){return false;}
            }
            return null;
        }
        if (!Converted(item))
        {
            return false;
        }
        if (State(item) is { Identified: false })
        {
            player.SendMessage("Identify this item before equipping it.");
            return false;
        }
        if (GargoyleBows.Matches(item) && !item.CheckRace(player))
            return false;
        int requiredStrength,requiredDexterity;
        if(WarlockLevitation.Applies(player,item))
        {
            if(!WarlockLevitation.TryRequirements(player,item,out requiredStrength,out requiredDexterity))
            {player.SendMessage("Levitation's requirement reduction is not supported for this item's modifiers yet.");return false;}
        }
        else
        {
            // Explicit recipient: never inherit a previous owner's mastery.
            var recipientBasis=CombatBase(item);
            requiredStrength=Math.Max(0,(recipientBasis?.Strength??0)-(NamedGear.Ethereal(item)?10:0))*Math.Max(0,100+Bonus(item,"ease"))/100;
            requiredDexterity=Math.Max(0,(recipientBasis?.Dexterity??0)-(NamedGear.Ethereal(item)?10:0))*Math.Max(0,100+Bonus(item,"ease"))/100;
        }
        if (ClassStats.Level(player) < RequiredLevel(item)
            || player.Str < requiredStrength || player.Dex < requiredDexterity)
        {
            player.SendMessage("You do not meet this item's level or attribute requirements.");
            return false;
        }
        if (Slot(item) is GearSlot.Weapon or GearSlot.Shield)
        {
            foreach (var other in player.Items)
            {
                if (other != item && Slot(other) is GearSlot.Weapon or GearSlot.Shield
                    && (WarlockHands.Forbidden(player,item,other)
                        ||!WarlockHands.CanPair(player,item,other)&&(Base(item) is { TwoHanded: true, OneOrTwoHanded: false }
                            || Base(other) is { TwoHanded: true, OneOrTwoHanded: false })))
                {
                    player.SendMessage("This weapon requires both hands.");
                    return false;
                }
            }
        }
        string required = Definition(item)?.RequiredClass ?? "";
        if (required.Length == 0 && Base(item) is { } basis) { required = EquipmentBalance.Types[basis.Type].CharacterClass; }
        if (!string.IsNullOrEmpty(required))
        {
            ClassCreation.Profiles.TryGet(player.Serial, out var profile);
            string code = profile.Class switch
            {
                DiabloClass.Amazon => "ama", DiabloClass.Sorceress => "sor", DiabloClass.Necromancer => "nec",
                DiabloClass.Paladin => "pal", DiabloClass.Barbarian => "bar", DiabloClass.Druid => "dru", DiabloClass.Warlock => "war", _ => "ass"
            };
            if (required != code)
            {
                player.SendMessage("This base is restricted to its Diablo class.");
                return false;
            }
        }
        return true;
    }
    internal static string AppearanceTitle(Item item, GearState state)
    {
        string name = EquipmentCrafting.AppearanceName(item.GetType().Name);
        if (state?.Tier is GearTier.Exceptional or GearTier.Elite)
            name = $"{state.Tier} {name}";
        if (state is { Identified: true, Roll.Affixes.Length: > 0 })
        {
            string prefix = PrimaryAffixName(state.Roll.Affixes, AffixKind.Prefix);
            string suffix = PrimaryAffixName(state.Roll.Affixes, AffixKind.Suffix);
            if (prefix != null || suffix != null)
            {
                return prefix == null ? $"{name} {suffix}" : suffix == null ? $"{prefix} {name}" : $"{prefix} {name} {suffix}";
            }
        }
        if (state?.Roll.Rarity is GearRarity.Magic or GearRarity.Rare)
            name = $"{state.Roll.Rarity} {name}";
        return name;
    }

    // Diablo-style naming promotes the strongest real affix on each side; Imbuing gems
    // render as their own property lines and never join the item name.
    private static string PrimaryAffixName(RolledAffix[] affixes, AffixKind kind)
    {
        string best = null;
        int level = -1;
        foreach (var affix in affixes)
        {
            var definition = affix.Definition;
            if (definition.Kind != kind || definition.Id.StartsWith("Imbuing:", StringComparison.Ordinal)) { continue; }
            if (definition.RequiredLevel > level) { level = definition.RequiredLevel; best = definition.Name; }
        }
        return best;
    }

    public static bool AddProperties(Item item, IPropertyList list)
    {
        if (ClassProfessions.Enabled && SocketGems.Legacy(item.GetType()))
        { list.Add($"{"Decorative legacy gem — not for crafting or sockets."}"); return true; }
        if (!Converted(item))
        {
            return false;
        }
        var basis = Base(item);
        var saved = State(item);
        var roll = saved?.Roll;
        bool useAppearance = saved is { NamedItemId: not null, Identified: false }
            || item.Origin == ItemOrigin.Drop && saved?.NamedItemId == null && basis != null;
        string name = useAppearance ? AppearanceTitle(item, saved)
            : item.Name ?? (basis != null ? AppearanceTitle(item, saved) : null);
        if (name == null)
            item.AddNameProperty(list);
        else
        {
            string color = roll?.Rarity switch
            {
                GearRarity.Magic => "899DFF",
                GearRarity.Rare => "FFEB62",
                GearRarity.Unique => "C7A25C",
                GearRarity.Set => "63D66F",
                _ => null
            };
            list.Add(color == null ? name : $"<basefont color=#{color}>{name}</basefont>");
            if (item is BaseWeapon { EngravedText: { Length: > 0 } engraving })
                list.Add(1062613, engraving);
        }

        if (!IgnoreAppearanceRestrictions(item))
        {
            if (item.RequiredRaces == Race.AllowGargoylesOnly)
                list.Add(1111709); // Gargoyles Only
            else if (item.RequiredRaces == Race.AllowElvesOnly)
                list.Add(1075086); // Elves Only
        }

        if (saved is { Identified: false })
        {
            list.Add("Unidentified");
            return true;
        }
        if (Slot(item) == GearSlot.Cosmetic)
        {
            list.Add($"{"Cosmetic — no combat stats, material effects or active sockets"}");
            return true;
        }
        if (Slot(item) == GearSlot.Weapon && item is BaseWeapon weapon)
        {
            var damage = Damage(item);
            string label = basis.TwoHanded ? "Two-handed damage" : "Weapon damage";
            list.Add($"{label}: {damage.Min}–{damage.Max}");
            CombatTiming.AddSpeedProperties(weapon, list);
            if (GargoyleBows.Matches(weapon))
                list.Add($"{"Range: "}{CombatTiming.WeaponRange(weapon)}{" tiles"}");
        }
        if (basis.MaxDefense > 0)
            list.Add($"Defense: {Defense(item)}");
        if (Slot(item) == GearSlot.Shield && item.Parent is PlayerMobile player)
            list.Add($"Chance to block: {BlockChance(player)}%");
        var requirements = new List<string>(3);
        if (RequiredLevel(item) is > 0 and var level) { requirements.Add($"level {level}"); }
        if (Stat(item, ClassGearStat.StrengthRequirement) is > 0 and var strength) { requirements.Add($"Strength {strength}"); }
        if (Stat(item, ClassGearStat.DexterityRequirement) is > 0 and var dexterity) { requirements.Add($"Dexterity {dexterity}"); }
        if (requirements.Count > 0) { list.Add("Requires " + string.Join(", ", requirements)); }
        if (ClassItemGrants.ClassOf(item) is { } grantClass && saved?.ClassSkills is { Length: > 0 } grants)
        {
            string display = DiabloClasses.DisplayName(grantClass, false);
            foreach (var grant in grants)
            {
                string talent = ClassItemGrants.FixedLabel(grantClass, grant.TalentId)
                    ?? (TalentCatalog.TryGet(grantClass, grant.TalentId, out var definition)
                        ? definition.Name : grant.TalentId);
                list.Add($"+{grant.Rank} to {talent} ({display} only)");
            }
        }

        if (saved?.NamedItemId != null) { NamedGear.Properties(item, saved, list); }
        GrimoireEquipment.AddProperties(item,list);
        if (saved != null)
        {
            if (saved.SocketCount > 0) { list.Add($"{"Empty sockets: "}{saved.SocketCount - RuneSockets.Filled(saved)}{"; filled: "}{RuneSockets.Filled(saved)}"); }
            GemSockets.Properties(item, saved, list);
            foreach (var rune in saved.Runes)
            { list.Add($"{"Installed "}{rune.Pattern.Name}{": "}{rune.Pattern.StatLabel}{" +"}{rune.Percentage}{"%"}"); }
            if (saved.CraftedEquipment)
            {
                list.Add($"{saved.Tier} · {CraftTransactions.QualityName(saved.Quality)}");
                var native = GearDetails.Read(item);
                list.Add($"{"Durability: "}{native.Durability}{" / "}{native.MaximumDurability}");
                if (native.Creator is { Length: > 0 } maker) { list.Add($"{"Crafted by "}{maker}"); }
                if (Broken(item)) { list.Add($"{"Broken — combat effects inactive"}"); }
                foreach (var material in saved.MaterialRolls)
                {
                    if (material.Code == "magic-find")
                    { list.Add($"{"Better chance of finding magic items: +"}{material.Value}{"%"}"); }
                    else if (material.Code == "gold-find")
                    { list.Add($"{"Extra gold from monsters: +"}{material.Value}{"%"}"); }
                    else if (material.Code is "life-per-five" or "mana-per-five")
                    {
                        string resource = material.Code == "life-per-five" ? "Life" : "Mana";
                        list.Add($"{resource}{" regeneration: +"}{material.Value}{" per 5 seconds"}");
                    }
                    else
                    {
                        string element = material.Code[(material.Code.IndexOf('-') + 1)..];
                        if (material.Code.StartsWith("resistance-", StringComparison.Ordinal))
                        { list.Add($"{element}{" resistance: +"}{material.Value}{" percentage points"}"); }
                        else
                        {
                            list.Add($"{"Added "}{element}{" damage: "}{material.Value}{"% of reference weapon damage"}");
                            if (element == "cold") { list.Add($"{"Chills attacks and movement (base 2 seconds)"}"); }
                            if (element == "poison") { list.Add($"{"Poison damage is delivered over 3 seconds"}"); }
                        }
                    }
                }
            }
        }
        WarlockLevitation.Properties(item,list);
        if (roll != null)
        {
            foreach (var affix in roll.Affixes)
            {
                if (affix.Definition.Id.StartsWith("Imbuing:", StringComparison.Ordinal))
                    list.Add($"{affix.Definition.Name} imbuement");
                foreach (var modifier in affix.Modifiers)
                {
                    if (modifier.Code is "rep-quant" or "stack")
                        continue;
                    if (modifier.Code == "wearer-aura")
                    {
                        list.Add($"Level {modifier.Value} {ClassAbilities.Label(Enum.Parse<CombatAbility>(modifier.Parameter))} when equipped");
                        continue;
                    }
                    if (modifier.Code == "spell-uses")
                    {
                        var charge = NamedGear.WearableCharge(affix,roll.ItemLevel);
                        list.Add($"Level {charge.Rank} {ClassAbilities.Label(charge.Ability)} ({charge.Current}/{charge.Capacity} charges)");
                        continue;
                    }
                    var source=new AffixModifier(modifier.Code,modifier.Parameter,modifier.Min,modifier.Max,modifier.Mode);
                    list.Add(NamedGear.PropertyText(OrdinaryAffixProperties.Template(source),
                        OrdinaryAffixProperties.Projection(source,modifier.Value),item.RootParent is PlayerMobile wearer?ClassStats.Level(wearer):1));
                }
            }
        }
        if (item is BaseThrown thrown && !GargoyleBows.Matches(item))
            list.Add($"{"Minimum throw range: "}{thrown.MinThrowRange}");
        return true;
    }
    public static void Changed(PlayerMobile player)
    {
        if (!_refresh.Add(player.Serial))
        {
            return;
        }
        Timer.DelayCall(() =>
        {
            _refresh.Remove(player.Serial);
            if (player.Deleted || !ClassCombat.Enabled(player))
            {
                return;
            }
            Refresh(player);
            NecromancerArmyLimits.Enforce(player);
            foreach (var item in player.Items)
            {
                if (State(item) is { NamedItemId: not null }) { item.InvalidateProperties(); }
            }
            StatNetwork.Send(player);
            if (player.NetState != null)
            { player.CheckLightLevels(false); ClassCombat.SendState(player, ClassCombat.For(player)); SkillBindingNetwork.Send(player); }
        });
    }
    private static void RefreshStatMod(PlayerMobile player,StatType stat,string name,int value)
    {
        var current=player.GetStatMod(name);
        // Native removal clamps resource pools immediately. Retain unchanged
        // permanent equipment mods so an ordinary refresh cannot spend mana.
        if(current!=null&&current.Type==stat&&current.Offset==value){return;}
        player.RemoveStatMod(name);
        if(value!=0){player.AddStatMod(new StatMod(stat,name,value,TimeSpan.Zero));}
    }
    public static void Refresh(PlayerMobile player)
    {
        DruidPlayerForms.EquipmentChanged(player);
        foreach (var item in player.Items)
        {
            if (!Converted(item))
            {
                continue;
            }
            foreach (var (stat, code, suffix) in new[] { (StatType.Str, "str", "Str"), (StatType.Dex, "dex", "Dex"), (StatType.Int, "enr", "Int") })
            {
                string name = $"{item.Serial}{suffix}";
                int value = Active(player, item) ? Bonus(item, code) : 0;
                RefreshStatMod(player,stat,name,value);
            }
        }
        foreach (var (stat, code) in new[] { (StatType.Str, "str"), (StatType.Dex, "dex"), (StatType.Int, "enr") })
        {
            string name = "SanctuaryNamedSet/" + code;
            int value = NamedGear.SetBonus(player, code);
            RefreshStatMod(player,stat,name,value);
        }
        player.UpdateResistances();
        ClassStats.Refresh(player);
        player.Hits = Math.Min(player.Hits, player.HitsMax);
        player.Mana = Math.Min(player.Mana, player.ManaMax);
        player.Stam = Math.Min(player.Stam, player.StamMax);
        NamedSetVisuals.Track(player);
        TrangOulForm.Refresh(player);
        PaladinAuras.TrackEquipmentAura(player);
        WarlockLevitation.InvalidateProperties(player);
        PlayerItemProcs.Refresh(player);
    }
    private static bool IgnoreAppearanceRestrictions(Item item) => !GargoyleBows.Matches(item)
        && (State(item)?.NamedItemId != null || Converted(item) && Definition(item)?.Category == "Throwing"
            && Base(item) is { } basis && ClassItemTypes.Is(basis.Type, "thro"));

    public static void Configure()
    {
        Profiles = new GearProfiles();
        EventSink.Connected += owner =>
        {
            if (owner is PlayerMobile player)
                TrangOulForm.Refresh(player);
        };
        ClassGearHooks.IgnoreAppearanceRestrictions = IgnoreAppearanceRestrictions;
        ItemStateHooks.Copied = (source, copy) =>
        {
            RuneMould.Copy(source, copy);
            Runebark.Copy(source, copy);
            InscribedRune.Copy(source, copy);
            SocketGem.Copy(source, copy);
            if(source is WarlockGrimoire{HasCapture:true} original&&copy is WarlockGrimoire duplicate){duplicate.RestorePrepared(original.Capture);}
            Profiles.Copy(source, copy);
            CraftTransactions.Profiles?.Copy(source, copy);
            EquipmentRepairs.Profiles?.Copy(source, copy);
        };
        ItemStateHooks.CanStack = (first, second) => !Converted(first) && !Converted(second);
        ClassGearHooks.PersistResource = item => State(item)?.CraftedEquipment == true;
        ClassGearHooks.CanEnhance = item => State(item)?.CraftedEquipment != true;
        ClassGearHooks.NativeDurabilityBonus = item => State(item)?.CraftedEquipment == true ? 0 : null;
        ClassGearHooks.KeepBroken = KeepBroken;
        ClassGearHooks.WearAllowed = item => !NamedGear.Indestructible(item) && item.Parent is not IClassCompanion;
        ClassGearHooks.LightBonus = player => ClassCombat.Enabled(player) && player.Alive ? Bonus(player, "light") : 0;
        ClassGearHooks.DurabilityChanged = item =>
        {
            NamedMaintenance.Track(item);
            NpcEquipmentResources.Clamp(item);
            if (item.Parent is PlayerMobile player && ClassCombat.Enabled(player))
            {
                Refresh(player);
                Changed(player);
            }
        };
        ClassGearHooks.Stat = Stat;
        ClassGearHooks.CanEquip = CanEquip;
        ClassGearHooks.Properties = AddProperties;
        ClassGearHooks.Unidentified = item => State(item) is { Identified: false };
        ClassGearHooks.Attribute = (attributes, mask) => attributes.Owner is Item item && Converted(item)
            ? attributes is AosAttributes ? Attribute(item, (AosAttribute)mask) : 0 : null;
        ClassGearHooks.MobileAttribute = MobileAttribute;
        ClassGearHooks.Resistance = (player, type) => !ClassCombat.Enabled(player) ? null
            : Math.Clamp(RawResistance(player,type),-100,NamedCombat.ResistanceCap(player,type));
        EventSink.WorldSave += Profiles.Prune;
    }
    public static int RawResistance(PlayerMobile player,ResistanceType type) => EliteAuras.PlayerResistanceRaw(player,type,
        Bonus(player,type switch
        {
            ResistanceType.Fire=>"res-fire",ResistanceType.Cold=>"res-cold",ResistanceType.Poison=>"res-pois",
            ResistanceType.Energy=>"res-ltng",_=>"res-physical"
        })+(type==ResistanceType.Physical?DruidPlayerForms.WerebearRank(player):Bonus(player,"res-all"))+PaladinResistance.Bonus(player,type)+BarbarianCombat.Resistance(player,type)+AssassinBuffs.Resistance(player,type));
}
