// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server;
using Server.ContextMenus;
using Server.Gumps;
using Server.Misc;
using Server.Mobiles;
using Server.Multis;
using Server.Network;

namespace Sanctuary;

internal static class KeptAnimals
{
    internal const string Pending = "Awaiting adoption";
    internal const string AtHome = "At home";
    internal static bool Eligible(BaseCreature animal) => animal is Cat or Dog;

    internal static bool Following(BaseCreature animal) => Eligible(animal) && MountTravel.Find(animal) is { } record
        && MountTravel.IsActive(record) && animal.Controlled;

    internal static void Offer(PlayerMobile owner, BaseCreature animal)
    {
        animal.Blessed = true;
        animal.Tamable = false;
        animal.CantWalk = true;
        var offer = new MountRecord(owner.Serial, Pending, 0, Core.Now.AddSeconds(60), DateTime.MinValue);
        MountTravel.Profiles.Mounts[animal.Serial] = offer;
        owner.SendGump(new AdoptionOffer(owner, animal, offer));
        Timer.DelayCall(TimeSpan.FromMinutes(1), () => Resolve(owner, animal, offer, false));
    }

    internal static void Resolve(PlayerMobile owner, BaseCreature animal, MountRecord offer, bool keep)
    {
        if (animal.Deleted || MountTravel.Find(animal) != offer || offer.Stable != Pending || offer.Owner != owner.Serial)
            return;
        if (keep && Core.Now < offer.AbandonAt && owner.Skills.AnimalTaming.Base >= 100
            && owner.Alive && MountTravel.Nearby(owner, animal, 8) && !animal.Controlled)
        {
            animal.ControlSlots = 0;
            if (animal.SetControlMaster(owner))
            {
                animal.Owners.Add(owner);
                animal.CantWalk = false;
                animal.NoKillAwards = true;
                animal.FightMode = FightMode.None;
                animal.Combatant = null;
                animal.FocusMob = null;
                animal.IssueOrder(OrderType.Follow, owner, owner);
                MountTravel.Profiles.Mounts[animal.Serial] = offer with { Stable = null, AbandonAt = DateTime.MinValue };
                owner.SendMessage($"{animal.Name} will follow you. You may give it a name once.");
                return;
            }
        }
        MountTravel.Profiles.Mounts.Remove(animal.Serial);
        MountTaming.Release(owner, animal);
    }

    internal static bool CanManage(PlayerMobile owner, BaseCreature animal) =>
        MountTravel.Nearby(owner, animal) && animal.ControlMaster == owner && MountTravel.Find(animal) is { Price: 0 } record
        && record.Owner == owner.Serial && (record.Stable == null || record.Stable == AtHome);

    internal sealed class RenameEntry() : ContextMenuEntry(3006098, 3)
    {
        public override void OnClick(Mobile from, IEntity target)
        {
            if (from is PlayerMobile owner && target is BaseCreature animal && CanManage(owner, animal) && animal.CanBeRenamedBy(owner))
                owner.SendGump(new NameAnimal(owner, animal));
        }
    }

    private sealed class NameAnimal(PlayerMobile owner, BaseCreature animal) : DynamicGump(100, 75)
    {
        public override bool Singleton => true;
        protected override void BuildLayout(ref DynamicGumpBuilder b)
        {
            b.AddPage();
            b.AddBackground(0, 0, 410, 145, 5054);
            b.AddLabel(22, 18, 0x481, "Choose a permanent name");
            b.AddBackground(20, 48, 300, 32, 3000);
            b.AddTextEntry(28, 54, 282, 22, 0, 0, "");
            b.AddButton(22, 98, 4005, 4007, 1);
            b.AddLabel(60, 98, 0x481, "Name animal");
        }
        public override void OnResponse(NetState sender, in RelayInfo info)
        {
            if (sender.Mobile == owner && info.ButtonID == 1 && CanManage(owner, animal))
                RenameRequests.RenameRequest(owner, animal, info.GetTextEntry(0) ?? "");
        }
    }

    internal sealed class HomeEntry(bool home) : ContextMenuEntry(home ? 6108 : 6114, 3)
    {
        public override void OnClick(Mobile from, IEntity target)
        {
            if (from is not PlayerMobile owner || target is not BaseCreature animal || !CanManage(owner, animal)
                || MountTravel.Find(animal) is not { } record)
                return;
            if (home && record.Stable == AtHome)
            {
                MountTravel.Profiles.Mounts[animal.Serial] = record with { Stable = null };
                animal.IssueOrder(OrderType.Follow, owner, owner);
            }
            else if (!home && record.Stable == null && BaseHouse.FindHouseAt(owner) is { } house
                && house.IsOwner(owner) && house.IsInside(animal))
            {
                animal.IssueOrder(OrderType.Stay, owner);
                MountTravel.Profiles.Mounts[animal.Serial] = record with { Stable = AtHome };
                owner.SendMessage($"{animal.Name} will live here until you ask it to follow you.");
            }
        }
    }

    private sealed class AdoptionOffer(PlayerMobile owner, BaseCreature animal, MountRecord offer) : DynamicGump(100, 75)
    {
        public override bool Singleton => true;
        protected override void BuildLayout(ref DynamicGumpBuilder b)
        {
            b.AddPage();
            b.AddBackground(0, 0, 440, 145, 5054);
            b.AddLabel(22, 25, 0x481, $"Would you like to keep {animal.Name}?");
            b.AddButton(22, 86, 4005, 4007, 1);
            b.AddLabel(58, 86, 0x481, "Keep");
            b.AddButton(235, 86, 4017, 4019, 0);
            b.AddLabel(271, 86, 0x481, "Release");
        }
        public override void OnResponse(NetState sender, in RelayInfo info)
        {
            if (sender.Mobile == owner)
                Resolve(owner, animal, offer, info.ButtonID == 1);
        }
        public override void OnServerClose(NetState state) => Resolve(owner, animal, offer, false);
    }
}
