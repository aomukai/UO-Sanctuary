// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Server;
using Server.Gumps;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
using Server.Network;
using Server.Spells;

namespace Sanctuary.Integration;

public static class GrindQuestChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(GrindQuestChecks));
    private const string Result = "grind-quest-check";
    private const string SwordResult = "grind-swords-check";
    private const string SwordReloadResult = "grind-swords-reload-check";

    public static void Configure()
    {
        ConsoleInputHandler.RegisterCommand(Result, "Exercise Grind's personal quest",
            _ => Core.LoopContext.Post(() => FixtureNetwork.Connected(Result, Check)));
        ConsoleInputHandler.RegisterCommand(SwordResult, "Exercise Grind's paired two-handed swords",
            _ => Core.LoopContext.Post(() => Run(SwordResult, SwordCheck)));
        ConsoleInputHandler.RegisterCommand(SwordReloadResult, "Recheck Grind's paired two-handed swords after reload",
            _ => Core.LoopContext.Post(() => Run(SwordReloadResult, SwordReloadCheck)));
    }

    private static void Run(string result, Action action)
    {
        try
        {
            action();
            Log.Information("{Result}: passed", result);
        }
        catch (Exception exception)
        {
            Log.Error(exception, "{Result}: failed", result);
        }
    }

    private static void SwordCheck()
    {
        var player = new PlayerMobile { Body = 0x190, Player = true, Name = "Grind sword fixture" };
        player.AddItem(new Backpack());
        ClassCreation.Profiles.Assign(player, DiabloClass.Barbarian);
        FixtureSpace.Corridor(player, 6913, 12, 3400);
        var grind = GrindHrodisson.Join(player) ?? throw new InvalidOperationException("Grind did not join the sword fixture");
        var level = ClassStats.Level(player);
        var main = grind.FindItemOnLayer(Layer.OneHanded) as BaseWeapon;
        var off = grind.FindItemOnLayer(Layer.TwoHanded) as BaseWeapon;
        Require(main is CrescentBlade && off is CrescentBlade, "Grind did not start with two two-handed swords");
        Require(((IClassCompanion)grind).EquipmentStyle == CompanionEquipmentStyle.DualTwoHandedSwords,
            "Grind's equipment style is not dual two-handed swords");
        Require(GrindHrodisson.CanPair(main) && GrindHrodisson.CanPair(off), "Grind's starter swords are not a valid pair");
        var basis = ClassGear.Base(main);
        Require(grind.WeaponDamage(main, level, 0).Min == basis.MinDamage
            && grind.WeaponDamage(main, level, 0).Max == basis.MaxDamage
            && grind.WeaponDamage(off, level, 0).Min == basis.MinDamage
            && grind.WeaponDamage(off, level, 0).Max == basis.MaxDamage,
            "A paired sword did not use the one-handed damage endpoints");

        grind.Backpack.DropItem(main);
        grind.Backpack.DropItem(off);
        Require(main.Parent != grind && off.Parent != grind, "Grind's starter swords could not be unequipped");
        Require(grind.EquipItem(main) && main.Layer == Layer.TwoHanded, "A solo sword did not take the two-handed layer");
        var solo = grind.WeaponDamage(main, level, 0);
        Require(solo.Min == basis.TwoHandMin && solo.Max == basis.TwoHandMax,
            $"A solo sword did not use the two-handed damage endpoints ({solo.Min}-{solo.Max})");
        Require(grind.EquipItem(off) && main.Layer == Layer.OneHanded && off.Layer == Layer.TwoHanded,
            "A second sword could not pair with a solo two-handed sword");
        Require(grind.WeaponDamage(main, level, 0).Min == basis.MinDamage && grind.WeaponDamage(off, level, 0).Min == basis.MinDamage,
            "A sword pair did not switch both hands to one-handed damage");

        grind.Backpack.DropItem(main);
        Require(off.Layer == Layer.TwoHanded && main.Parent != grind, "The remaining paired sword did not become solo");
        Require(grind.EquipItem(main) && off.Layer == Layer.OneHanded && main.Layer == Layer.TwoHanded,
            "The reverse equip order did not pair the swords");
        Require(grind.WeaponDamage(main, level, 0).Min == basis.MinDamage && grind.WeaponDamage(off, level, 0).Min == basis.MinDamage,
            "The reverse pair did not use one-handed damage");

        var katana = new Katana();
        var axe = new TwoHandedAxe();
        var shield = new HeaterShield();
        var third = new CrescentBlade();
        var plate = new PlateChest();
        Require(!grind.EquipItem(katana) && katana.Parent != grind, "Grind accepted a one-handed sword");
        Require(!grind.EquipItem(axe) && axe.Parent != grind, "Grind accepted a pure two-handed axe");
        Require(!grind.EquipItem(shield) && shield.Parent != grind, "Grind accepted a shield");
        Require(!grind.EquipItem(third) && third.Parent != grind, "Grind accepted a third sword");
        Require(!grind.EquipItem(plate), "Grind could equip heavy armour");
        katana.Delete();
        axe.Delete();
        shield.Delete();
        third.Delete();
        plate.Delete();
        Require(main.Parent == grind && off.Parent == grind && main.Layer == Layer.TwoHanded && off.Layer == Layer.OneHanded,
            "A refused item changed Grind's sword pair");
    }

    private static void SwordReloadCheck()
    {
        var grind = World.Mobiles.Values.OfType<GrindHrodisson>().Single(actor => actor.Recruited && !actor.Deleted);
        var state = MercenaryCare.States.TryGetValue(grind.Serial, out var saved)
            ? saved : throw new InvalidOperationException("Grind lost his mercenary state across the reload");
        var player = World.FindMobile(state.Owner) as PlayerMobile
            ?? throw new InvalidOperationException("Grind's owner did not survive the reload");
        var main = grind.FindItemOnLayer(Layer.TwoHanded) as BaseWeapon;
        var off = grind.FindItemOnLayer(Layer.OneHanded) as BaseWeapon;
        Require(main is CrescentBlade && off is CrescentBlade, "Grind's sword pair did not survive the reload");
        Require(GrindHrodisson.CanPair(main) && GrindHrodisson.CanPair(off), "The reloaded swords are not a valid pair");
        Require(((IClassCompanion)grind).EquipmentStyle == CompanionEquipmentStyle.DualTwoHandedSwords,
            "Grind's equipment style changed across the reload");
        var basis = ClassGear.Base(main);
        var level = ClassStats.Level(player);
        Require(grind.WeaponDamage(main, level, 0).Min == basis.MinDamage
            && grind.WeaponDamage(main, level, 0).Max == basis.MaxDamage
            && grind.WeaponDamage(off, level, 0).Min == basis.MinDamage
            && grind.WeaponDamage(off, level, 0).Max == basis.MaxDamage,
            "The reloaded sword pair did not keep one-handed damage endpoints");
    }

    private static void Check(NetState network)
    {
        var player = new PlayerMobile { Body = 0x190, Player = true, Name = "Grind quest fixture" };
        player.AddItem(new Backpack());
        player.Backpack.DropItem(new Gold(60_000));
        ClassCreation.Profiles.Assign(player, DiabloClass.Barbarian);
        FixtureNetwork.Authenticate(network, player, "grind-quest-");

        var jailer = World.Mobiles.Values.OfType<GrindTrinsicActor>().Single(actor => actor.Role == GrindTrinsicRole.Jailer);
        var captain = World.Mobiles.Values.OfType<GrindTrinsicActor>().Single(actor => actor.Role == GrindTrinsicRole.Captain);
        var prisoner = World.Mobiles.Values.OfType<GrindHrodisson>().Single(actor => !actor.Recruited);
        var map = Map.Trammel;
        var jail = Region.Find(prisoner.Location, map);
        Require(prisoner.Location == new Point3D(1844, 2769, 0) && captain.Location == new Point3D(1938, 2793, 0),
            "Prison and tavern actors are out of place");
        Require(!jail.OnMoveInto(player, Direction.North, prisoner.Location, jailer.Location), "The jail admitted a visitor who had not paid");
        Require(!ScriptedDialogue.CanTalk(player, prisoner), "The prisoner was available before visiting hours");

        Approach(player, jailer);
        jailer.BeginConversation(player);
        Reply(player, 0);
        Require(GrindQuest.Stage(player) == GrindStage.JailAccess && player.Backpack.GetAmount(typeof(Gold)) == 59_000,
            "Visitor payment was not recorded once");
        Reply(player, 0);
        Require(ScriptedDialogue.CanTalk(player, prisoner), $"Cannot speak to Grind from the visitor landing {player.Location}");
        prisoner.BeginConversation(player);
        Require(GrindQuest.Stage(player) == GrindStage.Met, "Speaking to the prisoner did not record the meeting");
        Reply(player, 1);
        Approach(player, jailer);
        jailer.BeginConversation(player);
        Reply(player, 0);
        Reply(player, 0);
        Require(GrindQuest.Stage(player) == GrindStage.Charges, "Asking about parole did not reveal the captain lead");

        Approach(player, captain);
        captain.BeginConversation(player);
        for (int i = 0; i < 3; ++i)
            Reply(player, 0);
        var complaint = CurrentLine(player);
        Require(complaint.Contains("filed a complaint") && complaint.Contains("barring the lot of them"),
            "Marta did not tell the captain about her earlier complaint and the tavern ban");
        Reply(player, 1);
        Require(CurrentLine(player) == "They’re welcome to entertain their sons in their own dining rooms.",
            "Marta's reply about their parents changed");
        for (int i = 0; i < 2; ++i)
            Reply(player, 0);
        var fine = CurrentLine(player);
        Require(fine.Contains("official fine") && fine.Contains("while you bring him along") && fine.Contains("without him"),
            "The fine screen did not explain Grind's exclusion before payment");
        Reply(player, 0);
        Require(GrindQuest.Stage(player) == GrindStage.Writ && player.Backpack.GetAmount(typeof(Gold)) == 9_000
            && player.Backpack.FindItemByType<GrindReleaseWrit>() is { QuestItem: true }, "The official fine or sealed writ was incorrect");

        Approach(player, jailer);
        jailer.BeginConversation(player);
        Reply(player, 0);
        Require(GrindQuest.Stage(player) == GrindStage.CellOpen && player.Backpack.FindItemByType<GrindReleaseWrit>() == null,
            "The jailer did not exchange the writ for release");
        Require(ScriptedDialogue.CanTalk(player, prisoner), $"The open cell cannot be reached from {player.Location}");
        prisoner.BeginConversation(player);
        Reply(player, 0);
        var grind = GrindQuest.Active(player);
        Require(grind != null && GrindQuest.Stage(player) == GrindStage.Recruited && !player.Region.IsPartOf("Trinsic")
            && grind.Map == map && player.InRange(grind, 12), "Grind did not join and leave Trinsic with the player");
        Require(map.CanFit(player.X, player.Y, player.Z, 16, checkMobiles: false), "The watch ejected the player onto a blocked tile");
        Require(grind.FindItemOnLayer(Layer.OneHanded) is CrescentBlade && grind.FindItemOnLayer(Layer.TwoHanded) is CrescentBlade
            && ((IClassCompanion)grind).EquipmentStyle == CompanionEquipmentStyle.DualTwoHandedSwords,
            "Grind did not start with two paired two-handed swords");

        var town = Region.Find(captain.Location, map);
        Require(!town.OnMoveInto(player, Direction.East, captain.Location, player.Location), "The watch admitted Grind");
        Require(town is Server.Regions.BaseRegion region
            && !region.CheckTravel(player, captain.Location, TravelCheckType.RecallTo, out _), "Recall could bypass the exclusion");
        player.MoveToWorld(captain.Location, map);
        Require(!player.Region.IsPartOf("Trinsic"), "A direct arrival bypassed the exclusion");
        GrindQuestLocation(player, grind, player.Location);
        grind.OnThink();
        Require(BattleOrders.State(grind)?.Supplier == grind.Serial.Value && BattleOrders.State(player)?.Supplier == grind.Serial.Value,
            "Battle Orders was not supplied without a cast");

        int level = ClassStats.Level(player);
        var destination = new Point3D(5243, 1004, 0);
        var foe = new DestardEncounter(nameof(DestardRole.Daemon));
        GrindQuestLocation(player, grind, destination);
        var corpse = GearDropChecks.Body(foe, player, destination);
        Require(!GrindQuest.TryDropTotem(foe, corpse, _ => 0), "The totem could drop before Grind told the player about Bragi");
        ClassCreation.Profiles.AdvanceLevel(player, level + 2);
        Require(GrindQuest.Stage(player) == GrindStage.Recruited, "Grind mentioned Bragi before three levels");
        ClassCreation.Profiles.AdvanceLevel(player, level + 3);
        grind.BeginConversation(player);
        Require(GrindQuest.Stage(player) == GrindStage.Searching && CurrentLine(player).Contains("Bragi Asbjornsson"),
            "The trust conversation did not start the search");

        Require(!GrindQuest.TryDropTotem(foe, corpse, count => count == 100 ? 1 : throw new InvalidOperationException("Wrong totem roll size")),
            "A miss on the one percent roll dropped a totem");
        Require(GrindQuest.TryDropTotem(foe, corpse, _ => 0), "An eligible Destard kill did not drop a totem");
        Require(GrindQuest.Stage(player) == GrindStage.Searching, "A totem on a corpse was treated as collected");
        corpse.Delete();
        Require(GrindQuest.Stage(player) == GrindStage.Searching, "An abandoned corpse exhausted the search");
        corpse = GearDropChecks.Body(foe, player, destination);
        Require(GrindQuest.TryDropTotem(foe, corpse, _ => 0), "The abandoned totem could not be replaced");
        var replacement = (BragiTotem)corpse.Items.Single();
        Require(ClassLoot.Take(player, replacement), "The corpse loot action could not transfer the totem");
        Require(GrindQuest.Stage(player) == GrindStage.TotemFound && replacement.QuestItem
            && !GrindQuest.CanDiscussTotem(player), "Totem custody or the dungeon conversation boundary failed");
        Require(!GrindQuest.TryDropTotem(foe, corpse, _ => 0), "Another totem dropped after the first was collected");
        foe.Delete();

        GrindQuestLocation(player, grind, new(1176, 2635, 0));
        grind.BeginConversation(player);
        Reply(player, 1);
        Require(GrindQuest.Stage(player) == GrindStage.TotemFound, "'Not yet' changed the quest");
        grind.BeginConversation(player);
        Reply(player, 2);
        Require(player.HasGump<GrindAbandonmentConfirmation>() && GrindQuest.Stage(player) == GrindStage.TotemFound,
            "The irreversible reply did not wait for confirmation");
        Require(MercenaryCare.ParkAtInn(player, grind) && town.OnMoveInto(player, Direction.East, captain.Location, player.Location),
            "The Trinsic exclusion followed the player after dismissing Grind");
        var reunion = player.Location;
        Require(MercenaryCare.CallFromInn(player, grind, map, reunion, reunion, 0), "Grind could not return from the inn");
        grind.BeginConversation(player);
        Reply(player, 0);
        Require(GrindQuest.Stage(player) == GrindStage.ReturnToDestard, "Agreeing to return did not advance the search");

        var consort = World.Mobiles.Values.OfType<DestardConsort>().FirstOrDefault() ?? new DestardConsort();
        if (consort.Map == Map.Internal)
            consort.MoveToWorld(destination, map);
        Approach(player, consort);
        grind.MoveToWorld(player.Location, map);
        consort.BeginConversation(player);
        for (int i = 0; i < 3; ++i)
            Reply(player, 0);
        Require(GrindQuest.Stage(player) == GrindStage.Witness && CampaignActors.FerryUnlocked(player, dagger: true),
            "Rhazek did not confirm Bragi's death or open the passage to Fjellheim");
        Require(!GrindQuest.ThingAdmits(player), "Fjellheim skipped the guard encounter");

        var guard = World.Mobiles.Values.OfType<DaggerThingResident>().Single(actor => actor.Role == ThingRole.Sten);
        Approach(player, guard);
        grind.MoveToWorld(player.Location, map);
        FjellheimGuards.Open(player, guard);
        for (int i = 0; i < 3; ++i)
            Reply(player, 0);
        Require(GrindQuest.ThingAdmits(player), "The Thing guards did not admit Grind and the player");
        var seer = World.Mobiles.Values.OfType<DaggerThingResident>().Single(actor => actor.Role == ThingRole.Seer);
        Approach(player, seer);
        grind.MoveToWorld(player.Location, map);
        GrindQuest.OpenThing(player, seer);
        Reply(player, 0);
        Require(CurrentLine(player) == "He asked me to hear him. I told him what had already been decided.", "Herkja's line changed");
        for (int i = 0; i < 3; ++i)
            Reply(player, 0);
        Require(GrindQuest.Stage(player) == GrindStage.Complete && GrindQuest.Active(player) == grind
            && replacement.Deleted && town.OnMoveInto(player, Direction.East, captain.Location, player.Location),
            "The ending did not close the quest and restore Trinsic access");

        CheckCombat(player, grind);
    }

    private static void CheckCombat(PlayerMobile player, GrindHrodisson grind)
    {
        FixtureSpace.Corridor(player, 6907, 10, 3300);
        var origin = new Point3D(player.X + 1, player.Y, player.Z);
        grind.MoveToWorld(origin, player.Map);
        grind.AIObject.AITimer.Stop();
        ClassCreation.Profiles.AdvanceLevel(player, 25);
        var offhand = grind.FindItemOnLayer(Layer.TwoHanded);
        grind.Backpack.DropItem(offhand);
        Require(grind.EquipItem(offhand) && offhand.Layer == Layer.TwoHanded, "A second sword could not be re-equipped");
        var plate = new PlateChest();
        Require(!grind.EquipItem(plate), "Grind could equip heavy armour");
        plate.Delete();

        var arms = grind.FindItemOnLayer(Layer.Arms);
        grind.Backpack.DropItem(arms);
        int unarmoredArms = ClassStats.Defense(grind);
        Require(grind.EquipItem(arms) && ClassStats.Defense(grind) > unarmoredArms,
            "Equipped arm armor did not raise Grind's combat defense");
        var ring = NamedGear.Create(NamedGear.Catalog.Items.Single(x => x.SourceKey == "Cathan's Seal").Id, 99, new Random(73), true);
        Require(grind.EquipItem(ring) && CompanionBuild.Bonus(grind, "life-steal%") == 6,
            "Grind could not equip a life-steal ring");
        var ogre = new Ogre { CantWalk = true, NoKillAwards = true };
        ogre.MoveToWorld(new(origin.X + 1, origin.Y, origin.Z), player.Map);
        ogre.AIObject.AITimer.Stop();
        try
        {
            var parts = new DirectDamageParts(10 * 256, 0, 0, 0, 0);
            SkillHealth.SetBalance256(grind, 10 * 256);
            CompanionBuild.MeleeHit(grind, ogre, null, parts);
            Require(SkillHealth.Balance256(grind) == 10 * 256, "Leap splash leeched life");
            SkillHealth.SetBalance256(ogre, 5 * 256);
            CompanionBuild.MeleeHit(grind, ogre, (BaseWeapon)grind.Weapon, parts);
            Require(!ogre.Alive && SkillHealth.Balance256(grind) == 10 * 256 + 76,
                "Six percent life steal did not respect remaining life and fractional healing");
        }
        finally { if (!ogre.Deleted) ogre.Delete(); }
        SkillHealth.SetBalance256(grind, SkillHealth.Maximum256(grind));
        var target = new HythlothEncounter(HythlothRole.RoyalSoldier) { CantWalk = true };
        target.SetHits(3000);
        target.NextCombatTime = Core.TickCount + 60_000;
        target.MoveToWorld(new(player.X + 6, player.Y, player.Z), player.Map);
        target.AIObject.AITimer.Stop();
        grind.Combatant = target;
        int initialLife = target.Hits;
        var rolls = new CombatRandom(0);

        void Later(int milliseconds, Action action) => Timer.DelayCall(TimeSpan.FromMilliseconds(milliseconds), () =>
        {
            try { action(); }
            catch (Exception exception)
            {
                rolls.Dispose();
                Log.Error(exception, "grind-quest-check: failed");
            }
        });

        grind.OnThink();
        Later(540, () =>
        {
            Require(grind.Location != origin && grind.InRange(target, 1) && target.Hits < initialLife,
                $"Leap Attack did not land and deal damage, Grind={grind.Location}, target={target.Location}");
            var stun = CompanionBuild.Timing(grind, DiabloClass.Barbarian, CombatAbility.Stun, (BaseWeapon)grind.Weapon);
            grind.BeginMelee(target);
            Later(stun.EffectMs + 100, () =>
            {
                Require(CombatStuns.Remaining(target) > 0, "Grind's Stun strike failed to stun an eligible target");
                target.Delete();
                var livingTarget = new Ogre { CantWalk = true, NoKillAwards = true };
                livingTarget.SetHits(3000);
                livingTarget.NextCombatTime = Core.TickCount + 60_000;
                livingTarget.MoveToWorld(new(grind.X, grind.Y + 1, grind.Z), grind.Map);
                livingTarget.AIObject.AITimer.Stop();
                grind.Combatant = livingTarget;
                SkillHealth.SetBalance256(grind, 20 * 256);
                var frenzy = CompanionBuild.Timing(grind, DiabloClass.Barbarian, CombatAbility.BasicAttack, (BaseWeapon)grind.Weapon);
                grind.BeginMelee(livingTarget);
                Later(frenzy.EffectMs + 300, () =>
                {
                    Require(BarbarianFrenzyEffects.State(grind) is { Charges: >= 2 }, "Frenzy did not register both sword hits");
                    Require(SkillHealth.Balance256(grind) > 20 * 256 && livingTarget.Hits < livingTarget.HitsMax,
                        $"Frenzy recovery: Grind life {SkillHealth.Balance256(grind)}/256, ogre HP {livingTarget.Hits}/{livingTarget.HitsMax}, drain {GemCombat.Drain(livingTarget)}");
                    livingTarget.Delete();
                    rolls.Dispose();
                    Log.Information("grind-quest-check: passed");
                });
            });
        });
    }

    private static void GrindQuestLocation(PlayerMobile player, GrindHrodisson grind, Point3D point)
    {
        player.MoveToWorld(point, Map.Trammel);
        grind.MoveToWorld(player.Location, player.Map);
    }

    private static void Approach(PlayerMobile player, Mobile speaker)
    {
        var map = speaker.Map;
        for (int radius = 1; radius <= 3; ++radius)
        for (int dx = -radius; dx <= radius; ++dx)
        for (int dy = -radius; dy <= radius; ++dy)
        {
            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius)
                continue;
            var point = new Point3D(speaker.X + dx, speaker.Y + dy, speaker.Z);
            if (!map.CanSpawnMobile(point))
                continue;
            player.MoveToWorld(point, map);
            if (ScriptedDialogue.CanTalk(player, speaker))
                return;
        }
        throw new InvalidOperationException($"No walkable speaking position near {speaker.Name} at {speaker.Location}");
    }

    private static object Session(PlayerMobile player)
    {
        var sessions = (IDictionary)typeof(ScriptedDialogue).GetField("_sessions", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        return sessions[player.Serial] ?? throw new InvalidOperationException("Expected a dialogue session");
    }

    private static void Reply(PlayerMobile player, byte choice)
    {
        var session = Session(player);
        ScriptedDialogue.ReplyTo(player, (uint)session.GetType().GetProperty("Token").GetValue(session), choice);
    }

    private static string CurrentLine(PlayerMobile player)
    {
        var session = Session(player);
        var type = session.GetType();
        var script = (System.Collections.Generic.IReadOnlyList<ScriptedDialogue.Node>)type.GetProperty("Script").GetValue(session);
        return script[(byte)type.GetProperty("Node").GetValue(session)].Line;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
