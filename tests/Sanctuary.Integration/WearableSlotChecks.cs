// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using System.Text;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class WearableSlotChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(WearableSlotChecks));
    private static string Manifest => Path.Join(Core.BaseDirectory, "wearable-slot-check.txt");
    public static void Configure()
    {
        Register("wearable-slot-check", Check);
        Register("wearable-slot-reload-check", Reload);
    }
    private static void Register(string name, Action check) => ConsoleInputHandler.RegisterCommand(name, name,
        _ => Core.LoopContext.Post(() =>
        {
            try { check(); Log.Information("{Check}: passed", name); }
            catch (Exception ex) { Log.Error(ex, "{Check}: failed", name); }
        }));
    private static void Require(bool ok, string reason) => CraftingChecks.Require(ok, reason);
    internal static void Set(Item item, string id, int level = 99)
    {
        var before = ClassGear.Profiles.Convert(item, level);
        var basis = ClassGear.Base(item);
        var source = AffixBalance.Find(id);
        var roll = AffixBalance.Roll(basis, level, GearRarity.Magic, new Random(12), ClassGear.Implemented, source);
        ClassGear.Profiles.Store(item, before with { Roll = roll });
    }
    private static void RequireTooltip(Item item, string expected)
    {
        Require(item.PropertyList.Buffer.AsSpan().IndexOf(Encoding.Unicode.GetBytes(expected)) >= 0,
            $"Missing tooltip on {item}: {expected}");
    }
    private static void RankBoundaries()
    {
        (int Level, int Rank)[] boundaries =
        [
            (1, 1), (12, 1), (13, 2), (24, 2), (25, 3), (36, 3), (37, 4), (48, 4),
            (49, 5), (60, 5), (61, 6), (72, 6), (73, 7), (84, 7), (85, 8), (99, 8)
        ];
        foreach (var (level, rank) in boundaries)
        {
            var ears = new SilverEarrings();
            var arms = new LeatherArms();
            try
            {
                Set(ears, "Wearable:aura:Might", level);
                var auraRank = ClassGear.State(ears).Roll.Affixes.SelectMany(a => a.Modifiers)
                    .Single(m => m.Code == "wearer-aura").Value;
                Require(auraRank == rank, $"Aura rank at level {level}: expected {rank}, got {auraRank}");
                Set(arms, "Wearable:charge:Enchant", level);
                int chargeRank = NamedGear.Charges(arms).Single().Rank;
                Require(chargeRank == rank, $"Charge rank at level {level}: expected {rank}, got {chargeRank}");
            }
            finally
            {
                arms.Delete();
                ears.Delete();
            }
        }
    }

    private static void Check()
    {
        RankBoundaries();
        var p = EquipmentCraftingChecks.Player("Wearable tester", EquipmentCraftingChecks.Row(nameof(LeatherArms)));
        var random = new Random(7611);
        var recipes = JewelleryCrafting.Recipes.Where(r => r.Type == nameof(SilverEarrings)).ToArray();
        Require(recipes.Length == 5, "Earring grades");
        foreach (var row in recipes)
        {
            var crafted = new SilverEarrings();
            JewelleryCrafting.Finish(crafted, row, CraftQuality.Average, random);
            var band = JewelleryCrafting.Band(row);
            Require(ClassGear.State(crafted).Roll.ItemLevel == band.ItemLevel && TieredImbuing.Cost(crafted).Skill == band.Skill, "Earring imbuing grade");
            var aura = AffixBalance.Find("Wearable:aura:Prayer");
            var imbued = ClassGear.Profiles.PrepareImbue(crafted,GearRarity.Magic,new Random(31),aura);
            Require(imbued.Roll.ItemLevel == band.ItemLevel && imbued.Roll.Affixes[0].Modifiers[0].Value ==
                (band.ItemLevel switch { 20 => 2, 40 => 4, 60 => 5, 80 => 7, 99 => 8, _ => 0 }),"Crafted aura rank");
            crafted.Delete();
        }
        foreach (Item item in new Item[] { new LeatherArms(), new PlateLegs(), new ShortPants(), new StuddedGorget(), new SilverEarrings() })
        {
            var basis = ClassGear.Base(item);
            var donor = EquipmentBalance.Base(basis.Code);
            Require(!GearDetails.Socketable(item) && basis.MaxDefense == (item is StuddedGorget ? 3 * donor.MaxDefense / 4 : donor.MaxDefense),
                "Defence or socket limit for " + item);
            var generated = Enumerable.Range(0, 120).Select(_ => GearDrops.GenerateMagic(GearDrops.Base(basis.Code), 99, random)).ToArray();
            Require(generated.Any(drop => ClassGear.Slot(drop) == ClassGear.Slot(item) && ClassGear.State(drop).Roll.Rarity == GearRarity.Magic),
                "Missing real drop family " + basis.Type);
            if (item is SilverEarrings or StuddedGorget)
                Require(generated.Any(drop => ClassGear.Slot(drop) == ClassGear.Slot(item)
                    && ClassGear.State(drop).Roll.Affixes.SelectMany(a => a.Modifiers)
                        .Any(m => m.Code == "wearer-aura" && m.Value == 8)), "Missing level 99 aura drop " + basis.Type);
            foreach (var drop in generated) drop.Delete();
            var rolls = Enumerable.Range(0, 240).Select(_ => AffixBalance.Roll(basis, 99, GearRarity.Rare, random, ClassGear.Implemented));
            Require(rolls.Any(r => r.Affixes.Any(a => a.Modifiers.Any(m => m.Code == "mag%"))), "Missing Magic Find " + basis.Type);
            item.Delete();
        }
        CheckAbilities(p);
        Party();
        Strike();
        var ring = new GoldRing();
        var amulet = new SilverNecklace();
        var ears = new SilverEarrings();
        foreach (Item item in new Item[] { ring, amulet })
        {
            var basis = ClassGear.Base(item);
            for (int i = 0; i < 500; i++)
            {
                var roll = AffixBalance.Roll(basis, 99, i % 2 == 0 ? GearRarity.Magic : GearRarity.Rare, random, ClassGear.Implemented);
                Require(!roll.Affixes.SelectMany(a => a.Modifiers).Any(m => m.Code.StartsWith("res-") || m.Code == "allskills"), "Jewellery roll leaked");
            }
        }
        var legacy = AffixBalance.All.First(a => a.Modifiers.Any(m => m.Code == "res-all") && ClassGear.Implemented(a)
            && AffixBalance.Eligible(a, "ring", 99, GearRarity.Magic));
        // A saved historical resistance is legal to load although it cannot be freshly rolled.
        var blank = ClassGear.Profiles.Convert(ring, 99);
        var mod = legacy.Modifiers.Single();
        var persisted = new RolledAffix(legacy, [new(mod.Code, mod.Parameter, mod.Min, mod.Max, mod.Mode, mod.Min)]);
        ClassGear.Profiles.Store(ring, blank with { Roll = blank.Roll with { Rarity = GearRarity.Magic,
            RequiredLevel = Math.Max(blank.Roll.RequiredLevel, legacy.RequiredLevel), Affixes = [persisted] } });
        p.Backpack.DropItem(ring);
        foreach (var (tab, tree) in new[] { (15, "Summoning"), (16, "Shape Shifting"), (17, "Elemental") })
        {
            Set(ears, $"Wearable:skilltab:{tab}:1");
            RequireTooltip(ears, $"+1 to {tree} (Druid only)");
        }
        Set(ears, "Wearable:skilltab:7:2"); Set(amulet, "Wearable:nec::1");
        RequireTooltip(ears, "+2 to Poison and Bone Spells (Necromancer only)");
        Require(p.EquipItem(ears) && p.EquipItem(amulet), "Failed to equip skill pieces");
        Require(NamedSkills.Rank(p, "necromancer.teeth", 1) == 4 && NamedSkills.Rank(p, "necromancer.teeth", 0) == 0
            && NamedSkills.Rank(p, "necromancer.amplifydamage", 1) == 2, "Class/tree skill scope");
        var skills = AffixBalance.All.Where(a => a.Id.StartsWith("Wearable:") && a.Group == 125).ToArray();
        foreach (var type in new[] { "amul", "earrings" })
        {
            var mods = skills.Where(a => AffixBalance.Eligible(a, type, 99, GearRarity.Magic)).Select(a => a.Modifiers.Single()).ToArray();
            Require(mods.Where(m => m.Code == "skilltab").Select(m => m.Parameter).Distinct().Count() == 24
                && mods.Where(m => m.Code != "skilltab").Select(m => m.Code).Distinct().Count() == 8
                && !skills.Any(a => a.Modifiers[0].Max == 3 && AffixBalance.Eligible(a, type, 99, GearRarity.Rare)), "Skill pool bounds");
        }
        var savedAura = new SilverEarrings();
        Set(savedAura,"Wearable:aura:Prayer");
        p.Backpack.DropItem(savedAura);
        var charged = new LeatherArms();
        Set(charged, "Wearable:charge:Enchant");
        var pool = NamedGear.Charges(charged).Single();
        Require(pool.Rank == 8 && pool.Current == 100 && NamedGear.ChangeCharges(charged, pool, -1)
            && !NamedGear.ChangeCharges(charged, pool, -1), "Charge spending or stale use");
        RequireTooltip(charged, "99/100 charges");
        var copy = new LeatherArms();
        ClassGear.Profiles.Copy(charged,copy);
        Require(NamedGear.ChangeCharges(copy,NamedGear.Charges(copy).Single(),1)
            && NamedGear.Charges(charged).Single().Current == 99,"Independent copy and recharge");
        copy.Delete();
        p.Backpack.DropItem(charged);
        var arms = new LeatherArms();
        Set(arms, "Wearable:of-Enchant-2");
        RequireTooltip(arms, "on Striking");
        Require(p.EquipItem(arms), "Could not equip Enchant arms");
        var pants = new ShortPants();
        Set(pants,"Wearable:of-Frost-Nova-2");
        Require(p.EquipItem(pants), "Could not equip nova pants");
        PlayerItemProcs.Refresh(p);
        if (!PlayerItemProcs.Initialized(p)) PlayerItemProcs.InitializeActor(p, SourceRandom.InitLow(29));
        Require(PlayerItemProcs.Chance(p, 201, (44 << 6) | 5) == 8, "Missing 8% rank-five on-struck subscription");
        Require(PlayerItemProcs.Chance(p, 198, (52 << 6) | 5) == 8, "Missing Enchant on striking");
        var enemy = new Ogre(); enemy.MoveToWorld(new(p.X + 1, p.Y, p.Z), p.Map);
        using var proof = PlayerItemProcWorld.Candidate(p);
        int casts = 0;
        var previous = PlayerItemProcWorld.Observed;
        try
        {
            PlayerItemProcWorld.Observed = visit => casts += visit.Outcomes.Sum(o => o.CastAttempts);
            for (int i = 0; i < 160 && casts == 0; i++)
                PlayerItemProcWorld.ReceiveWeaponHit(enemy, p, false, TimedEffects.Now);
            Require(casts > 0, "No spell fired on incoming hits");
        }
        finally { PlayerItemProcWorld.Observed = previous; }
        var skirt = new Skirt();
        Set(skirt, "Wearable:of-Reprisal-2");
        Require(p.EquipItem(skirt) && !ClassGear.Active(p, skirt) && ClassGear.Active(p, pants), "Leg layers stacked");
        p.Backpack.DropItem(pants);
        Require(ClassGear.Active(p, skirt) && ClassGear.Bonus(p, "return-hit") >= 5, "Outer leg piece did not activate");
        int hp = SkillHealth.Balance256(enemy);
        PreparedWeaponEvents.BeforeReturn(enemy, p, 256, false);
        Require(SkillHealth.Balance256(enemy) < hp, "A landed hit did not return damage");
        p.Backpack.DropItem(skirt);
        Require(p.EquipItem(pants), "Failed to re-equip the saved proc");
        PlayerItemProcs.Refresh(p);
        enemy.Delete();
        File.WriteAllLines(Manifest, new Item[] { ring, amulet, ears, pants, charged, savedAura }.Select(i => i.Serial.Value.ToString()));
    }
    private static void CheckAbilities(PlayerMobile p)
    {
        var now = TimedEffects.Now;
        foreach (var ability in EquipmentAuras.Abilities)
        {
            var ears = new SilverEarrings();
            var neck = new LeatherGorget();
            Set(ears, $"Wearable:aura:{ability}");
            Set(neck, $"Wearable:aura:{ability}");
            int Rank(Item piece) => ClassGear.State(piece).Roll.Affixes.SelectMany(a => a.Modifiers)
                .Single(m => m.Code == "wearer-aura").Value.Value;
            int total = Rank(ears) + Rank(neck);
            RequireTooltip(ears, "when equipped");
            Require(p.EquipItem(ears) && p.EquipItem(neck), "Equip " + ability);
            EquipmentAuras.Update(p,p,now);
            if (ability == CombatAbility.Warmth)
                Require(EquipmentAuras.Warmth(p) > 0, "Personal Warmth");
            else
                Require(PaladinAuras.Effect(p,ability)?.Rank == total, "Combined " + ability);
            ears.Delete();
            EquipmentAuras.Update(p,p,now);
            if (ability != CombatAbility.Warmth)
                Require(PaladinAuras.Effect(p,ability)?.Rank == Rank(neck), "Fallback " + ability);
            neck.Delete();
            EquipmentAuras.Update(p,p,now);
            Require(PaladinAuras.Effect(p,ability) == null, "Stale " + ability);
        }
        foreach (var definition in AffixBalance.All.Where(a => a.Group == 536))
        {
            Cast(definition);
            foreach (Item piece in new Item[] { new LeatherArms(), new BodySash() })
            {
                Set(piece,definition.Id);
                Require(NamedGear.Charges(piece).Single() is { Current:100, Rank:8 }, "Charge " + definition.Id);
                piece.Delete();
            }
        }
    }

    private static void Strike()
    {
        var owner = ClassSkillChecks.Player(DiabloClass.Barbarian);
        owner.AddItem(new Backpack());
        FixtureSpace.Corridor(owner,6190,20,3430);
        var enemy = PoisonDaggerChecks.Target(owner);
        var hit = PlayerBasicContact.HitRoll;
        var block = SourceBlocking.BlockRoll;
        try
        {
            owner.RawStr = owner.RawDex = 300;
            PoisonDaggerChecks.Dagger(owner);
            var arms = new LeatherArms();
            Set(arms,"Wearable:of-Enchant-2");
            Require(owner.EquipItem(arms),"Strike equipment");
            ClassGear.Refresh(owner);
            PlayerItemProcs.InitializeActor(owner,NamedGearChecks.SuccessfulProcSeed(8));
            PlayerBasicContact.HitRoll = () => 0;
            SourceBlocking.BlockRoll = n => n - 1;
            using var enabled = PlayerItemProcWorld.Candidate(owner);
            Require(ClassCombat.Perform(owner,CombatAbility.BasicAttack,enemy,enemy.Location,Core.TickCount)
                && ClassCombat.ResolveAction(owner,ClassCombat.For(owner).EffectAt)
                && SorceressEffects.Enchantment(owner)?.Rank == 5,"Enchant on a live weapon strike");
        }
        finally
        {
            PlayerBasicContact.HitRoll = hit;
            SourceBlocking.BlockRoll = block;
            enemy.Delete();
            owner.Delete();
        }
    }

    private static void Party()
    {
        var player = SacrificeContactChecks.Owner();
        var ally = new Iolo { ControlSlots=0 };
        var now = TimedEffects.Now;
        try
        {
            Require(ally.SetControlMaster(player) && MercenaryCare.Register(player,ally,99),"Companion contract");
            ally.MoveToWorld(new(player.X+1,player.Y,player.Z),player.Map);
            var neck = new LeatherGorget();
            var ears = new SilverEarrings();
            var own = new SilverEarrings();
            foreach (var item in new Item[] { neck, ears, own }) Set(item,"Wearable:aura:Might");
            ally.AddItem(neck);
            ally.AddItem(ears);
            Require(player.EquipItem(own),"Personal Might");
            EquipmentAuras.Update(player,player,now);
            EquipmentAuras.Update(ally,player,now);
            Require(PaladinAuras.Effect(player,CombatAbility.Might)?.Rank == 16
                && PaladinAuras.Effect(ally,CombatAbility.Might)?.Rank == 16,"Companion winner");
            ears.Delete();
            neck.Delete();
            EquipmentAuras.Update(ally,player,now);
            EquipmentAuras.Update(player,player,now);
            Require(PaladinAuras.Effect(player,CombatAbility.Might)?.Rank == 8,"Party fallback");
            ClassSkillChecks.Train(player,"paladin.might",2);
            PaladinAuras.SelectionChanged(player,CombatAbility.None,CombatAbility.Might);
            Require(PaladinAuras.Effect(player,CombatAbility.Might)?.Rank == 8,"Weaker learned Might won");
            ClassSkillChecks.Train(player,"paladin.might",10);
            PaladinAuras.SelectionChanged(player,CombatAbility.None,CombatAbility.Might);
            Require(PaladinAuras.Effect(player,CombatAbility.Might)?.Rank == 10,"Stronger learned Might lost");
            PaladinAuras.SelectionChanged(player,CombatAbility.Might,CombatAbility.None);
            EquipmentAuras.Update(player,player,now);
            Require(PaladinAuras.Effect(player,CombatAbility.Might)?.Rank == 8,"Learned fallback");
            own.Delete();
            EquipmentAuras.Update(player,player,now);
            ClassSkillChecks.Train(player,"paladin.prayer",2);
            var meditation = new SilverEarrings();
            Set(meditation,"Wearable:aura:Meditation");
            Require(player.EquipItem(meditation),"Meditation gear");
            int life = SkillHealth.Balance256(player);
            player.Hits -= 10;
            int wounded = SkillHealth.Balance256(player);
            EquipmentAuras.Update(player,player,now);
            Require(wounded < life && SkillHealth.Balance256(player) > wounded,"Prayer synergy");
            meditation.Delete();
            EquipmentAuras.Update(player,player,now);
            var sword = NamedGear.Create("unique/301",99,new Random(45),identified:true);
            player.RawStr = player.RawDex = 500;
            player.Backpack.DropItem(sword);
            Require(player.EquipItem(sword),"Azurewrath");
            PaladinAuras.TrackEquipmentAura(player);
            PaladinAuras.TickEquipmentAuras(now.AddMilliseconds(100),true);
            Require(PaladinAuras.Effect(player,CombatAbility.Sanctuary) is { Rank: >= 10 and <= 13 },"Sanctuary supplier");
            player.Backpack.DropItem(sword);
            PaladinAuras.TrackEquipmentAura(player);
            Require(PaladinAuras.Effect(player,CombatAbility.Sanctuary)==null,"Sanctuary swap");
            var vigor = new SilverEarrings();
            Set(vigor,"Wearable:aura:Vigor");
            Require(player.EquipItem(vigor),"Vigor equipment");
            EquipmentAuras.Update(player,player,now);
            Require(PaladinAuras.Effect(ally,CombatAbility.Vigor)?.Rank == 8,"Vigor sharing");
            player.Kill();
            Require(!player.Alive && PaladinAuras.Effect(ally,CombatAbility.Vigor)==null,"Vigor after death");
        }
        finally
        {
            PaladinAuras.Clear(ally);
            PaladinAuras.Clear(player);
            ally.Delete();
            player.Corpse?.Delete();
            player.Delete();
        }
    }

    private static void Cast(AffixDefinition definition)
    {
        var owner = new PlayerMobile { Body=0x190, Player=true, Name="Charge tester" };
        owner.AddItem(new Backpack());
        ClassCreation.Profiles.Assign(owner,DiabloClass.Barbarian);
        ClassCreation.Profiles.AdvanceLevel(owner,99);
        owner.RawStr = owner.RawDex = owner.RawInt = 1000;
        FixtureSpace.Corridor(owner,6190,20,3430);
        NecromancerEffects.SetMana256(owner,0);
        var piece = new LeatherArms();
        Set(piece,definition.Id);
        Require(owner.EquipItem(piece),"Charge equipment");
        var pool = NamedGear.Charges(piece).Single();
        var enemy = PoisonDaggerChecks.Target(owner);
        try
        {
            if (pool.Ability == CombatAbility.PoisonDagger) PoisonDaggerChecks.Dagger(owner);
            var target = pool.Ability switch
            {
                CombatAbility.Enchant => owner.Serial,
                CombatAbility.PoisonDagger or CombatAbility.LowerResist or CombatAbility.Confuse => enemy.Serial,
                _ => Serial.Zero
            };
            var point = target == enemy.Serial ? enemy.Location : pool.Ability is CombatAbility.OakSage or CombatAbility.SpiritOfBarbs
                ? new Point3D(owner.X + 2, owner.Y, owner.Z) : owner.Location;
            var session = ClassCombat.For(owner);
            session.NextAction = Core.TickCount;
            Require(NamedChargeSpells.Begin(owner,piece,pool,target,point,Core.TickCount),"Begin " + pool.Ability);
            Require(ClassCombat.ResolveAction(owner,session.EffectAt),"Resolve " + pool.Ability);
            Require(NamedGear.Charges(piece).Single().Current == 99 && NecromancerEffects.ManaBalance256(owner) == 0,
                "Item payment " + pool.Ability);
        }
        finally { enemy.Delete(); owner.Delete(); }
    }

    private static void Reload()
    {
        var items = File.ReadAllLines(Manifest).Select(s => World.FindItem((Serial)uint.Parse(s))).ToArray();
        foreach (var item in items) GearProfiles.Validate(item, ClassGear.State(item));
        Require(NamedGear.Charges(items[4]).Single() is { Current: 99, Rank: 8 }, "Charge reload");
        RequireTooltip(items[5],"Level 8 Prayer when equipped");
        RequireTooltip(items[2], "+2 to Poison and Bone Spells (Necromancer only)");
        Require(ClassGear.Bonus(items[0], "res-all") > 0 && items[2].Parent is PlayerMobile p
            && NamedSkills.Rank(p, "necromancer.teeth", 1) == 4 && PlayerItemProcs.Chance(p, 201, (44 << 6) | 5) == 8,
            "Historical resistance, new equipment or spell subscription lost on reload");
    }
}
