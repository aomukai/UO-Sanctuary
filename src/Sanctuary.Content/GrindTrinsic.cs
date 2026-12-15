// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Regions;
using Server.Spells;

namespace Sanctuary;

internal static partial class GrindQuest
{
    internal static readonly Point3D Cell = new(1844, 2769, 0);
    private static readonly Point3D _jailer = new(1850, 2778, 0);
    private static readonly Point3D _watchPost = new(1852, 2778, 0);
    private static readonly Point3D _ward = new(1845, 2770, 0);
    private static readonly Point3D _cellDoor = new(1844, 2770, 0);
    private static readonly Point3D _captain = new(1938, 2793, 0);
    private static readonly Point3D _keeper = new(1939, 2792, 0);
    private static readonly Point3D _outsideTrinsic = new(1814, 2778, 0);
    private static readonly Rectangle3D _jail = new(1841, 2755, -8, 22, 22, 45);
    private static readonly Rectangle3D _cell = new(1843, 2769, -3, 2, 1, 12);
    private const string Exclusion = "Grind Hrodisson is barred from Trinsic. You may enter without him.";
    private const string KeeperComplaint = "Fights are nothing new here, but Peregrine and his rich friends have been plaguing this place for months. I filed a complaint with the watch. I've had enough of waiting for it to do any good. I'm barring the lot of them from my tavern.";
    private const string KeeperParents = "They’re welcome to entertain their sons in their own dining rooms.";

    private static void InstallTrinsic()
    {
        var map = Map.Trammel;
        var town = Region.Find(Cell, map).GetRegion("Trinsic");
        int watchAreas = 0;
        if (town != null)
        {
            WatchTown(town);
            new TrinsicJail(town, _jail, cell: false).Register();
            new TrinsicJail(town, _cell, cell: true).Register();
        }

        Place(GrindTrinsicRole.Jailer, _jailer);
        Place(GrindTrinsicRole.Watch, _watchPost);
        Place(GrindTrinsicRole.Captain, _captain);
        Place(GrindTrinsicRole.Keeper, _keeper);
        if (!World.Mobiles.Values.OfType<GrindHrodisson>().Any(actor => !actor.Deleted && !actor.Recruited))
            new GrindHrodisson().MoveToWorld(Cell, map);
        if (!World.Items.Values.OfType<GrindCellDoor>().Any(door => !door.Deleted && door.Map == map))
            new GrindCellDoor().MoveToWorld(_cellDoor, map);

        void WatchTown(Region area)
        {
            string name = watchAreas++ == 0 ? "Trinsic watch" : $"Trinsic watch ({watchAreas})";
            foreach (var child in area.Children.ToArray())
                WatchTown(child);
            new TrinsicExclusion(area, name) { NoLogoutDelay = area is BaseRegion { NoLogoutDelay: true } }.Register();
        }

        void Place(GrindTrinsicRole role, Point3D post)
        {
            if (!World.Mobiles.Values.OfType<GrindTrinsicActor>().Any(actor => !actor.Deleted && actor.Role == role))
                new GrindTrinsicActor(role).MoveToWorld(post, map);
        }
    }

    private static bool Excluded(PlayerMobile player) => player.AccessLevel == AccessLevel.Player
        && Stage(player) is >= GrindStage.Recruited and < GrindStage.Complete && Active(player) != null;

    internal static bool EnforceTrinsic(PlayerMobile player)
    {
        if (player.Map != Map.Trammel || !player.Region.IsPartOf("Trinsic") || !Excluded(player))
            return false;
        SendOutside(player, _outsideTrinsic);
        player.SendMessage(Exclusion);
        return true;
    }

    private static void SendOutside(PlayerMobile player, Point3D point)
    {
        ClassCombat.Stop(player);
        BaseCreature.TeleportPets(player, point, Map.Trammel);
        player.MoveToWorld(point, Map.Trammel);
        if (Active(player) is { } grind && (grind.Map != player.Map || !grind.InRange(player, 3)))
            grind.MoveToWorld(PersistentMinions.FindPosition(player, out var near) ? near : player.Location, player.Map);
    }

    private static bool Arrival(TravelCheckType travel) =>
        travel is TravelCheckType.RecallTo or TravelCheckType.GateTo or TravelCheckType.TeleportTo;

    private sealed class TrinsicExclusion(Region town, string name) :
        BaseRegion(name, town.Map, town, town.Priority + 1, town.Area)
    {
        public override bool OnMoveInto(Mobile mobile, Direction d, Point3D next, Point3D previous)
        {
            if (mobile is PlayerMobile player && !Contains(previous) && Excluded(player))
            {
                player.SendMessage(Exclusion);
                return false;
            }
            return base.OnMoveInto(mobile, d, next, previous);
        }

        public override bool CheckTravel(Mobile mobile, Point3D destination, TravelCheckType travel, out TextDefinition message)
        {
            if (mobile is PlayerMobile player && Contains(destination) && Arrival(travel) && Excluded(player))
            {
                message = Exclusion;
                return false;
            }
            return base.CheckTravel(mobile, destination, travel, out message);
        }
    }

    private sealed class TrinsicJail(Region town, Rectangle3D area, bool cell) :
        BaseRegion(cell ? "Grind's cell" : "Trinsic jail", town.Map, town, town.Priority + (cell ? 3 : 2), area)
    {
        private static bool Allowed(PlayerMobile player, bool cell) => player.AccessLevel != AccessLevel.Player
            || Stage(player) >= (cell ? GrindStage.CellOpen : GrindStage.JailAccess);

        public override bool OnMoveInto(Mobile mobile, Direction d, Point3D next, Point3D previous)
        {
            if (mobile is PlayerMobile player && !Contains(previous) && (!Allowed(player, cell) || Excluded(player)))
            {
                player.SendMessage(Excluded(player) ? Exclusion : cell ? "Grind's cell is locked." : "The watch bars your way into the jail.");
                return false;
            }
            return base.OnMoveInto(mobile, d, next, previous);
        }

        public override bool CheckTravel(Mobile mobile, Point3D destination, TravelCheckType travel, out TextDefinition message)
        {
            if (mobile is PlayerMobile player && Contains(destination) && Arrival(travel) && (!Allowed(player, cell) || Excluded(player)))
            {
                message = Excluded(player) ? Exclusion : "The watch bars your way.";
                return false;
            }
            return base.CheckTravel(mobile, destination, travel, out message);
        }
    }

    internal static void LeaveJail(PlayerMobile player) => SendOutside(player, new(_jailer.X + 1, _jailer.Y, _jailer.Z));

    internal static void OpenJailer(PlayerMobile player, Mobile jailer)
    {
        ScriptedDialogue.Reply enter = new("Enter the jail", 0, (owner, _) => SendOutside(owner, _ward));
        switch (Stage(player))
        {
            case GrindStage.None:
                ScriptedDialogue.Show(player, jailer,
                [
                    new("Hold there. The jail is closed to visitors. Make it a thousand gold and I could let you through.",
                        [new("Pay 1,000 gold", 0, (owner, speaker) =>
                        {
                            if (Stage(owner) != GrindStage.None || !SanctuaryBanking.TryPay(owner, 1_000))
                            {
                                owner.SendMessage("You need 1,000 gold to pay the jailer.");
                                return;
                            }
                            Advance(owner, GrindStage.None, GrindStage.JailAccess);
                            OpenJailer(owner, speaker);
                        })])
                ]);
                break;
            case GrindStage.JailAccess:
                ScriptedDialogue.Show(player, jailer, [new("One inmate. He's dangerous, so mind yourself around him.", [enter])]);
                break;
            case GrindStage.Met:
            case GrindStage.Charges:
                ScriptedDialogue.Show(player, jailer,
                [
                    new("You're back. Was there something you wanted to ask about the inmate?", [new("What did Grind do?", 1), enter]),
                    new("He beat Peregrine, the son of a rich citizen. Then he resisted arrest and hurt one of our own.",
                        [new("Is parole possible?", 0, (owner, speaker) =>
                        {
                            Advance(owner, GrindStage.Met, GrindStage.Charges);
                            ScriptedDialogue.Show(owner, speaker,
                                [new("Parole? For him? Ha! Speak to the captain if you like. I've no idea where he is, and I wouldn't hold my breath.", [enter])]);
                        })])
                ]);
                break;
            case GrindStage.Writ:
                ScriptedDialogue.Show(player, jailer,
                [
                    new("That's the captain's seal, all right. His fine is paid. I'll unlock the cell. Get him out of Trinsic, or else.",
                        [new("Hand over the writ", 0, (owner, _) => UnlockCell(owner)), enter])
                ]);
                break;
            case GrindStage.CellOpen:
                ScriptedDialogue.Show(player, jailer, [new("The cell is open. Go fetch him.", [enter])]);
                break;
            default:
                ScriptedDialogue.Show(player, jailer,
                    [new(Stage(player) == GrindStage.Complete ? "The captain has lifted Grind's exclusion." : "Grind's cell is empty.", [])]);
                break;
        }
    }

    private static void UnlockCell(PlayerMobile player)
    {
        if (Stage(player) != GrindStage.Writ || player.Backpack?.FindItemByType<GrindReleaseWrit>() is not { } writ)
        {
            player.SendMessage("Bring the captain's sealed writ. He can replace it at the Keg and Anchor.");
            return;
        }
        Advance(player, GrindStage.Writ, GrindStage.CellOpen);
        writ.Delete();
        foreach (var door in Map.Trammel.GetItemsAt<GrindCellDoor>(_cellDoor))
            if (!door.Open)
                door.Use(player);
        SendOutside(player, _ward);
    }

    internal static void Release(PlayerMobile player)
    {
        if (Stage(player) != GrindStage.CellOpen)
            return;
        if (GrindHrodisson.Join(player) is not { } grind)
        {
            player.SendMessage("Grind could not join you. The sealed writ is still valid.");
            return;
        }
        Advance(player, GrindStage.CellOpen, GrindStage.Recruited);
        EnforceTrinsic(player);
        ScriptedDialogue.SendStoryState(player);
        ScriptedDialogue.Show(player, grind, [new("Come on. I've had enough of their hospitality. My swords are yours while we travel together.", [])]);
    }

    internal static void OpenTavern(PlayerMobile player, GrindTrinsicActor speaker)
    {
        ScriptedDialogue.Voice captain = new(GrindTrinsicActor.CaptainName, (ushort)NpcPortrait.TrinsicGuardCaptain);
        ScriptedDialogue.Voice keeper = new(GrindTrinsicActor.KeeperName, (ushort)NpcPortrait.KegKeeper);
        if (Stage(player) == GrindStage.Writ && speaker.Role == GrindTrinsicRole.Captain)
        {
            ScriptedDialogue.Show(player, speaker,
            [
                new("Take my sealed writ to the jailers. That is all they need.",
                    [new("Replace my sealed writ", 0, (owner, _) =>
                    {
                        if (Stage(owner) == GrindStage.Writ && owner.Backpack is { } pack && pack.FindItemByType<GrindReleaseWrit>() == null)
                        {
                            var replacement = new GrindReleaseWrit();
                            if (!pack.TryDropItem(owner, replacement, false))
                                replacement.Delete();
                        }
                    })], captain)
            ]);
            return;
        }
        if (Stage(player) != GrindStage.Charges)
        {
            if (speaker.Role == GrindTrinsicRole.Keeper)
                ScriptedDialogue.Show(player, speaker,
                [
                    new("Welcome to the Keg and Anchor.", [new("Has there been trouble here?", 1)], keeper),
                    new(KeeperComplaint, [new("Will their parents object?", 2)], keeper),
                    new(KeeperParents, [], keeper)
                ]);
            else
                ScriptedDialogue.Show(player, speaker, [new("I'm off duty. What is it?", [], captain)]);
            return;
        }

        ScriptedDialogue.Show(player, speaker,
        [
            new("Peregrine kept at him, Captain. Dirty, uneducated, bad-mannered. He was a fine one to lecture anyone on manners.",
                [new("Listen", 1)], keeper),
            new("And what turned it into a fight?", [new("Listen", 2)], captain),
            new("Peregrine groped the serving woman. Grind snapped. His two bodyguards brought him to the healer, and they could barely walk themselves.",
                [new("Listen", 3)], keeper),
            new(KeeperComplaint, [new("Ask the captain about Grind", 4), new("Will their parents object?", 6)], keeper),
            new("His father sits on the city council and has friends there. It was Peregrine's own damn fault he got beaten. But resisting arrest is still a crime in Trinsic.",
                [new("What will it cost to release him?", 5)], captain),
            new("Fifty thousand gold, an official fine entered in the watch ledger. I'll seal a writ for the jailers. Once he is free, Grind is barred from Trinsic. The watch will turn you away while you bring him along. Dismiss him to the inn, and you may enter without him.",
                [new("Pay the official fine of 50,000 gold", 0, (owner, actor) => PayFine(owner, actor))], captain),
            new(KeeperParents, [new("Ask the captain about Grind", 4)], keeper)
        ]);
    }

    private static void PayFine(PlayerMobile player, Mobile speaker)
    {
        if (Stage(player) != GrindStage.Charges || player.Backpack is not { } pack)
            return;
        var writ = new GrindReleaseWrit();
        if (!pack.TryDropItem(player, writ, false) || !SanctuaryBanking.TryPay(player, 50_000))
        {
            writ.Delete();
            player.SendMessage("You need room in your pack and 50,000 gold for the official fine.");
            return;
        }
        Advance(player, GrindStage.Charges, GrindStage.Writ);
        ScriptedDialogue.Show(player, speaker,
            [new("The fine is recorded. Here is my letter and seal. Give it to the watch at the jail.",
                [], new(GrindTrinsicActor.CaptainName, (ushort)NpcPortrait.TrinsicGuardCaptain))]);
    }
}

public enum GrindTrinsicRole : byte { Jailer, Captain, Keeper, Watch }

[SerializationGenerator(0)]
public partial class GrindTrinsicActor : ConversationNpc
{
    internal const string CaptainName = "Captain Marius";
    internal const string KeeperName = "Marta Venn";
    [SerializableField(0)] private GrindTrinsicRole _role;

    internal GrindTrinsicActor(GrindTrinsicRole role)
    {
        _role = role;
        Name = role switch
        {
            GrindTrinsicRole.Captain => CaptainName,
            GrindTrinsicRole.Keeper => KeeperName,
            GrindTrinsicRole.Watch => "Corvin",
            _ => "Sergeant Alban"
        };
        Title = role switch
        {
            GrindTrinsicRole.Captain or GrindTrinsicRole.Watch => "of the Trinsic watch",
            GrindTrinsicRole.Keeper => "the tavern keeper",
            _ => "the jailer"
        };
        Female = role == GrindTrinsicRole.Keeper;
        Body = Female ? 0x191 : 0x190;
        Hue = 0x83EF;
        CantWalk = true;
        HairItemID = Hair.Shor;
        HairHue = 0x463;
        AddItem(new Boots());
        AddItem(new LongPants());
        if (Female)
            AddItem(new FancyShirt());
        else
            AddItem(new RingmailChest());
    }

    internal override ushort Portrait => (ushort)(Role switch
    {
        GrindTrinsicRole.Captain => NpcPortrait.TrinsicGuardCaptain,
        GrindTrinsicRole.Keeper => NpcPortrait.KegKeeper,
        _ => NpcPortrait.TrinsicJailer
    });

    internal override System.Collections.Generic.IReadOnlyList<ScriptedDialogue.Node> Script => [];
    internal override bool CanTalkTo(PlayerMobile player) => Role != GrindTrinsicRole.Watch;
    internal override void BeginConversation(PlayerMobile player)
    {
        if (Role == GrindTrinsicRole.Jailer)
            GrindQuest.OpenJailer(player, this);
        else
            GrindQuest.OpenTavern(player, this);
    }
}

[SerializationGenerator(0)]
public partial class GrindReleaseWrit : Item
{
    internal GrindReleaseWrit() : base(0x14ED)
    {
        Name = "sealed writ of release for Grind Hrodisson";
        LootType = LootType.Blessed;
        QuestItem = true;
        Weight = 1;
    }
}

[SerializationGenerator(0, false)]
public partial class GrindCellDoor : BarredMetalDoor
{
    internal GrindCellDoor() : base(DoorFacing.WestCW) { }

    public override void Use(Mobile from)
    {
        if (from is PlayerMobile player && (player.AccessLevel > AccessLevel.Player || GrindQuest.Stage(player) >= GrindStage.CellOpen))
            base.Use(from);
        else
            from.SendMessage("Grind's cell is locked.");
    }
}
