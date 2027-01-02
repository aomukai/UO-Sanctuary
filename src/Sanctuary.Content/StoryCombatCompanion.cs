// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

public abstract class StoryCombatCompanion : UnplacedCompanion
{
    protected StoryCombatCompanion(string name, string title, NpcPortrait portrait) : base(name, title, portrait) { }
    protected StoryCombatCompanion(Serial serial) : base(serial) { }
    internal bool Recruited => MercenaryCare.States.ContainsKey(Serial);
    public override bool IsInvulnerable => !Recruited;

    [AfterDeserialization]
    private void RestoreCompanion()
    {
        // Saved before the Movable=false dressing fix: a recruited companion is
        // attackable, and a worn converted piece throws in IronGolemContact.
        // Delayed so deserialized Items are present.
        Timer.DelayCall(TimeSpan.Zero, FixLegacyClothing);
    }

    private void FixLegacyClothing()
    {
        if (Deleted)
            return;
        foreach (var item in Items)
            if (item.Movable && item.Layer is not (Layer.Invalid or Layer.Backpack or Layer.Hair or Layer.FacialHair or Layer.Mount)
                && ClassGear.Converted(item))
                item.Movable = false;
    }
    public override bool WandersWhileGuarding => false;
    public override bool CanBeRenamedBy(Mobile from) => false;

    protected bool JoinOwner(PlayerMobile player, StoryCombatCompanion ally)
    {
        ally.AI = AIType.AI_Melee;
        ally.CantWalk = false;
        ally.AddItem(new Backpack { Movable = false });
        ally.SetSpeed(0.12, ally.PassiveSpeed, isPassive: true);
        var previous = MercenaryCare.ActiveStoryCompanion(player);
        if (!ally.SetControlMaster(player) || !MercenaryCare.Register(player, ally, ClassStats.Level(player), replacing: previous))
        {
            ally.Delete();
            return false;
        }
        ally.MoveToWorld(PersistentMinions.FindPosition(player, out var point) ? point : player.Location, player.Map);
        ally.ControlTarget = player;
        ally.ControlOrder = OrderType.Guard;
        player.NetState?.SendRemoveEntity(Serial);
        ScriptedDialogue.SendStoryState(player);
        if (previous != null) player.SendMessage($"{previous.Name} will wait for you at Ayila's inn.");
        return true;
    }

    internal bool TravellingWith(PlayerMobile player) => player is { Alive: true } && Alive && !IsDeadPet
        && ControlMaster == player && MercenaryCare.ActiveStoryCompanion(player) == this && Map == player.Map
        && InRange(player, 16) && Math.Abs(Z - player.Z) < 16;

    internal static bool Knows(PlayerMobile player, StoryJournal.CompanionEntry entry) =>
        ClassCreation.Profiles.DiscoveryOrder(player.Serial).Contains((byte)entry);

    private bool CanHandleGear(Mobile from) => from is PlayerMobile owner && MercenaryCare.IsCompanion(owner, this)
        && owner.Alive && Alive && !IsDeadPet && owner.Map == Map && Math.Abs(owner.Z - Z) < 16
        && owner.InRange(this, PortraitProtocol.NpcInteractionRange) && owner.CanSee(this);
    public override bool CanPaperdollBeOpenedBy(Mobile from) => CanHandleGear(from);
    public override bool AllowEquipFrom(Mobile from) => CanHandleGear(from);
    public override bool CheckItemUse(Mobile from, Item item) => CanHandleGear(from);
    public override bool IsSnoop(Mobile from) => !CanHandleGear(from) && base.IsSnoop(from);
    public override bool CheckNonlocalLift(Mobile from, Item item) => item != Backpack && CanHandleGear(from);
    public override bool CheckNonlocalDrop(Mobile from, Item item, Item target) => CanHandleGear(from);
    public override bool OnDragDrop(Mobile from, Item dropped) => CanHandleGear(from) &&
        (dropped is BasePotion ? Backpack?.TryDropItem(from, dropped, true) == true : base.OnDragDrop(from, dropped));

    protected abstract string[] BattleLines { get; }
    protected abstract string[] HealingLines { get; }
    protected abstract string[] ResurrectionLines { get; }
    private CompanionBarks _barks;
    private bool _askedForHealing;

    protected void SayToOwner(PlayerMobile owner, string text) =>
        PrivateOverheadMessage(MessageType.Regular, 0x0021, false, text, owner.NetState);

    public override void OnThink()
    {
        base.OnThink();
        if (ControlMaster is not PlayerMobile { Alive: true, NetState.Running: true } owner || !Alive || IsDeadPet
            || owner.Map != Map || !owner.InRange(this, 12) || !MercenaryCare.IsCompanion(owner, this)) return;
        if (Hits * 2L >= HitsMax) _askedForHealing = false;
        if (Combatant is not { Alive: true } foe || !ClassCombat.IsHostile(owner, foe) || Hidden) return;
        bool needsHelp = Hits * 3L < HitsMax && MercenaryCare.Stock(this) == 0;
        if (needsHelp && _askedForHealing) return;
        if (_barks.Take(needsHelp ? HealingLines : BattleLines, Core.TickCount, immediate: needsHelp) is { } line)
        {
            SayToOwner(owner, line);
            if (needsHelp) _askedForHealing = true;
        }
    }

    public override void OnAfterResurrect()
    {
        base.OnAfterResurrect();
        _askedForHealing = false;
        if (ControlMaster is PlayerMobile { NetState.Running: true } owner && owner.Map == Map && owner.InRange(this, 12)
            && _barks.Take(ResurrectionLines, Core.TickCount, immediate: true) is { } line)
            SayToOwner(owner, line);
    }
}
