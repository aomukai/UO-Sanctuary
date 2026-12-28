// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Server;
using Server.Gumps;
using Server.Items;
using Server.Mobiles;
using Server.Network;
using Server.Spells;
using Server.Targeting;

namespace Sanctuary;

internal sealed record NamedCharge(string Key, CombatAbility Ability, int Rank, int Current, int Capacity, bool UsesMana = false);

internal static class NamedChargeSpells
{
    internal sealed record Pending(Item Item, NamedCharge Charge, NetState Connection);

    private static readonly Lazy<Dictionary<int, CombatAbility>> _abilities = new(() => Load("named-charged-skills"));
    private static readonly Lazy<Dictionary<int, CombatAbility>> _grants = new(() => Load("named-activated-grants"));

    private static Dictionary<int, CombatAbility> Load(string file)
    {
        var skills = SkillMechanics.All.ToDictionary(skill => skill.SourceId, skill => skill.Ability);
        if (file == "named-activated-grants")
            skills.Add(411,CombatAbility.TownPortal);
        return BalanceCatalog.Read<int>(file).ToDictionary(id => id,
            id => skills.TryGetValue(id, out var ability) ? ability
                : throw new InvalidDataException("Unknown named item skill: " + id));
    }

    internal static CombatAbility Ability(NamedProperty property) =>
        (property.Code == "oskill" ? _grants.Value : _abilities.Value).GetValueOrDefault(ItemSkillProperties.Parameter(property));

    internal static IEnumerable<NamedCharge> Activations(Item item)
    {
        foreach (var charge in NamedGear.Charges(item))
            yield return charge;
        foreach (var (property,roll) in NamedGear.IntrinsicProperties(item))
        {
            if (property.Code == "oskill" && Ability(property) != CombatAbility.Lycanthropy)
                yield return new(roll.Key, Ability(property), roll.Value, 0, 0, UsesMana: true);
        }
    }

    internal static bool Supports(NamedProperty property)
    {
        try { return Ability(property) != CombatAbility.None; }
        catch (NotSupportedException) { return false; }
    }

    internal static bool RankedGrant(CombatAbility ability) => ability is CombatAbility.Werewolf or CombatAbility.Lycanthropy
        or CombatAbility.FeralRage or CombatAbility.Inferno or CombatAbility.ArcticBlast
        or CombatAbility.Fireball or CombatAbility.FireWall or CombatAbility.Meteor or CombatAbility.Enchant or CombatAbility.FireMastery;

    internal static int GrantRank(PlayerMobile owner, CombatAbility ability) =>
        RankedGrant(ability) ? NamedGear.ActiveProperties(owner).Where(entry =>
            entry.Property.Code == "oskill" && Ability(entry.Property) == ability).Sum(entry => entry.Roll.Value) : 0;

    internal static Item GrantItem(PlayerMobile owner, CombatAbility ability) => owner.Items.FirstOrDefault(item =>
        HasGrant(owner, item, ability));

    internal static bool HasGrant(PlayerMobile owner, Item item, CombatAbility ability) =>
        item is { Deleted:false } && item.Parent == owner && ClassGear.Active(owner,item)
        && NamedGear.IntrinsicProperties(item).Any(entry => entry.Property.Code == "oskill" && Ability(entry.Property) == ability);

    internal static DiabloClass? CasterClass(PlayerMobile owner) =>
        ClassCreation.Profiles.TryGet(owner.Serial, out var profile) ? profile.Class : null;

    public static void Configure() => ItemStateHooks.Use = Use;

    private static bool Use(Mobile from, Item item)
    {
        if (from is PlayerMobile player && item is Server.Multis.HouseSign sign)
        {
            HomeRunebook.OnSignUse(player, sign);
            return false; // Keep the normal house management/purchase window.
        }

        if (from is not PlayerMobile owner || item.RootParent != owner)
            return false;

        var pools = Activations(item).Concat(NamedGear.SetSpells(owner, item)).ToArray();
        if (pools.Length == 0)
            return false;

        if (item.Parent != owner || !ClassGear.Active(owner, item))
        {
            owner.SendMessage("Equip this item before using its spells.");
            return true;
        }

        if (PlayerInfernoModes.State(owner)?.Grant == item)
        {
            PlayerInfernoModes.Cancel(owner);
            return true;
        }

        if (pools.Length == 1)
            Choose(owner, item, pools[0]);
        else if (owner.NetState != null)
            owner.SendGump(new ChargeGump(owner, item, pools));
        return true;
    }

    private static bool Equipped(PlayerMobile owner, Item item, NamedCharge charge) =>
        item is { Deleted: false } && item.Parent == owner && ClassGear.Active(owner, item)
        && (charge.UsesMana || charge.Current > 0)
        && (Activations(item).Contains(charge) || NamedGear.SetSpells(owner, item).Contains(charge));

    private static bool Ready(PlayerMobile owner, long now) =>
        EquipmentEconomy.Ready(owner) && owner.Map != null && owner.Map != Map.Internal
        && owner.Spell == null && !HitRecovery.Active(owner, now);

    private static void Choose(PlayerMobile owner, Item item, NamedCharge charge)
    {
        if (!charge.UsesMana && charge.Current == 0)
        {
            owner.SendMessage("That spell is out of charges. Use a repair service to recharge it.");
            return;
        }
        if (owner.Target != null || !Equipped(owner, item, charge) || !Ready(owner, Core.TickCount))
            return;

        if (ClassAbilities.SelfTarget(charge.Ability) || charge.Ability == CombatAbility.CloakOfShadows
            || charge.Ability == CombatAbility.TownPortal)
        {
            Begin(owner, item, charge, Serial.Zero, owner.Location, Core.TickCount);
            return;
        }
        owner.SendMessage($"Choose a target for {ClassAbilities.Label(charge.Ability)}.");
        owner.Target = new ChargeTarget(owner, item, charge);
    }

    private sealed class ChargeGump(PlayerMobile owner, Item item, NamedCharge[] pools) : DynamicGump(65, 45)
    {
        public override bool Singleton => true;
        protected override void BuildLayout(ref DynamicGumpBuilder b)
        {
            b.AddPage();
            b.AddBackground(0, 0, 355, 57 + 36 * pools.Length, 5054);
            b.AddLabel(18, 16, 0x481, item.Name ?? "Item spells");
            for (int i = 0; i < pools.Length; i++)
            {
                var pool = pools[i];
                int y = 44 + 36 * i;
                if (pool.UsesMana || pool.Current > 0)
                    b.AddButton(18, y, 4005, 4007, i + 1);
                b.AddLabel(53, y, 0x481, pool.UsesMana ? ClassAbilities.Label(pool.Ability)
                    : $"{ClassAbilities.Label(pool.Ability)} ({pool.Current}/{pool.Capacity})");
            }
        }

        public override void OnResponse(NetState sender, in RelayInfo info)
        {
            if (sender.Mobile == owner && info.ButtonID >= 1 && info.ButtonID <= pools.Length)
                Choose(owner, item, pools[info.ButtonID - 1]);
        }
    }

    private sealed class ChargeTarget : Target
    {
        private readonly PlayerMobile _owner;
        private readonly Item _item;
        private readonly NamedCharge _charge;
        private readonly Map _map;
        private readonly NetState _connection;

        internal ChargeTarget(PlayerMobile owner, Item item, NamedCharge charge)
            : base(charge.Ability == CombatAbility.Teleport ? Teleportation.Range : CombatProtocol.TeethRange,
                charge.Ability is not (CombatAbility.Enchant or CombatAbility.IronGolem or CombatAbility.FeralRage), TargetFlags.None)
        {
            _owner = owner; _item = item; _charge = charge;
            _map = owner.Map; _connection = owner.NetState;
            CheckLOS = charge.Ability != CombatAbility.Teleport;
        }

        protected override void OnTarget(Mobile from, object targeted)
        {
            if (from != _owner || _owner.Map != _map || !ReferenceEquals(_owner.NetState, _connection)
                || targeted is not IPoint3D point)
                return;

            Serial selected = targeted is Mobile mobile ? mobile.Serial : Serial.Zero;
            if (_charge.Ability == CombatAbility.IronGolem)
            {
                if (targeted is not Item original)
                    return;
                selected = original.Serial;
            }
            if (CorpseAbility(_charge.Ability))
            {
                var corpse = targeted as Corpse;
                if (corpse == null && _charge.Ability != CombatAbility.GrimWard)
                    corpse = _charge.Ability == CombatAbility.Revive
                        ? NearClickTargets.AcquireCorpse(_owner,new Point3D(point),CorpseCastTargets.NearClickTiles,
                            candidate=>CorpseSkillRules.UsableForRevive(_owner,candidate,SkeletonPets.Range),stableTies:true)
                        : CorpseCastTargets.Acquire(_owner, _charge.Ability, new Point3D(point));
                if (corpse == null)
                    return;
                selected = corpse.Serial;
                point = corpse.Location;
            }
            if (selected == Serial.Zero && _charge.Ability == CombatAbility.BonePrison
                && BoneBarrierCasts.AcquirePrison(_owner, new Point3D(point)) is { } prisoner)
            {
                selected = prisoner.Serial;
                point = prisoner.Location;
            }
            if (selected == Serial.Zero || _charge.Ability == CombatAbility.Teleport)
                SpellHelper.GetSurfaceTop(ref point);
            if (!Begin(_owner, _item, _charge, selected, new Point3D(point), Core.TickCount))
                _owner.SendMessage(_charge.UsesMana ? "You cannot use that skill there now."
                    : "You cannot cast there now. No charge was used.");
        }
    }

    internal static bool Begin(PlayerMobile owner, Item item, NamedCharge charge, Serial selected, Point3D point, long now)
    {
        if (!Ready(owner, now) || MountTravel.RefuseCombat(owner) || !Equipped(owner, item, charge))
            return false;

        if (charge.Ability == CombatAbility.PoisonDagger)
            return PoisonDaggerCombat.Begin(owner,selected,point,now,SkillMechanics.Values(owner,charge.Ability,charge.Rank),
                () => Equipped(owner,item,charge) && NamedGear.ChangeCharges(item,charge,-1));
        if (charge.UsesMana && charge.Ability == CombatAbility.TownPortal)
            return TownPortals.OpenGranted(owner,item);
        if (charge.UsesMana && charge.Ability is CombatAbility.Inferno or CombatAbility.ArcticBlast)
            return PlayerInfernoModes.BeginPrepared(owner,charge.Ability,selected,point,TimedEffects.Now,item);
        if (charge.UsesMana && charge.Ability == CombatAbility.Werewolf)
            return DruidFormCasting.Begin(owner,charge.Ability,now);
        if (charge.UsesMana && charge.Ability == CombatAbility.FeralRage)
            return DruidChargedAttacks.Begin(owner,charge.Ability,selected,point,now);

        if (charge.UsesMana && !NecromancerEffects.CheckMana(owner, SkillMechanics.Values(owner,charge.Ability,charge.Rank).Mana256))
            return false;

        var values = SkillMechanics.Values(owner,charge.Ability,charge.Rank);
        bool CheckTarget(PlayerMobile caster,CombatAbility ability,Serial target,Point3D aim) =>
            ValidTarget(caster,ability,target,aim,values);
        if (!SkillCombat.BeginPrepared(owner, charge.Ability, selected, point, now, CheckTarget,
                (caster, ability) => ShapeRestrictions.Allowed(caster, ability), CombatTiming.For(owner, charge.Ability),
                requireMana: false))
            return false;

        ClassCombat.ReleaseCast(owner);
        var session = ClassCombat.For(owner);
        session.Target = Serial.Zero;
        session.PendingNamedCharge = new(item, charge, owner.NetState);
        return true;
    }

    private static bool CorpseAbility(CombatAbility ability) =>
        ability is CombatAbility.CorpseExplosion or CombatAbility.PoisonExplosion or CombatAbility.GrimWard or CombatAbility.Revive;

    private static bool ValidTarget(PlayerMobile owner, CombatAbility ability, Serial selected, Point3D point, SkillValues values)
    {
        if (ability == CombatAbility.CycloneArmor) return true;
        if (ability == CombatAbility.SummonDireWolf)
            return DruidDireWolfCasting.Destination(owner,selected,point,false,out _);
        if (ability == CombatAbility.Raven)
            return DruidRavenCasting.Destination(owner, selected, point, false, out _, out _);
        if (ability == CombatAbility.PoisonCreeper)
            return DruidCreeperCasting.Destination(owner, selected, point, false, out _);
        if (ability == CombatAbility.IronGolem)
            return IronGolemCasting.Plan(owner, World.FindItem(selected), out _, out _, values);
        if (ability == CombatAbility.BloodGolem)
            return NecromancerSummons.BloodGolemTarget(owner, point);
        if (ability is CombatAbility.OakSage or CombatAbility.HeartOfWolverine or CombatAbility.SpiritOfBarbs)
            return DruidOakCasting.Destination(owner, selected, point, false, out _);
        if (ability == CombatAbility.PlagueJavelin)
            return AmazonJavelins.WeaponAllowed(owner) && (selected == Serial.Zero || ClassCombat.IsHostile(owner,World.FindMobile(selected)));
        if (ability is CombatAbility.ImmolationArrow or CombatAbility.GuidedArrow)
            return BowLaunch.WeaponAllowed(owner) && (selected == Serial.Zero || ClassCombat.IsHostile(owner,World.FindMobile(selected)));
        if (ability == CombatAbility.GrimWard)
            return BarbarianGrimWard.ValidTarget(owner, selected);
        if (ability == CombatAbility.Revive)
            return ReviveCasts.Plan(owner,World.FindItem(selected) as Corpse,out _,out _,out _,itemValues:values);
        if (CorpseAbility(ability))
            return CorpseCastTargets.Usable(owner, ability, World.FindItem(selected) as Corpse);
        if (ability == CombatAbility.BonePrison)
            return ClassCombat.IsHostile(owner, World.FindMobile(selected)) && BoneBarrierCasts.Valid(owner, ability, selected, point);
        if (ability == CombatAbility.Teleport)
            return Teleportation.Ready(owner, Core.TickCount) && Teleportation.Landing(owner, point);
        if (ClassAbilities.NecromancerCurse(ability))
            return NecromancerCombat.ValidTarget(owner, ability, selected, point);
        if (ability is CombatAbility.Firestorm or CombatAbility.Volcano)
            return DruidGroundCasting.Ground(owner, point);
        if (ability == CombatAbility.HolyBolt)
            return PaladinCombat.ValidTarget(owner, ability, selected, point);
        if (ability == CombatAbility.Enchant && World.FindMobile(selected) is { } target
            && target != owner && !ClassCombat.Friendly(owner, target))
            return false;
        if (ability == CombatAbility.Hydra)
            return PlayerHydras.ValidAim(owner, selected, point, out var aim) && Hydras.CanPlace(owner, aim);
        return SorceressCombat.ValidTarget(owner, ability, selected, point);
    }

    internal static bool Resolve(PlayerMobile owner, long now)
    {
        var session = ClassCombat.For(owner);
        var pending = session.PendingNamedCharge;
        var charge = pending.Charge;
        if (!Ready(owner, now) || owner.Mounted || !ReferenceEquals(owner.NetState, pending.Connection)
            || owner.Map != session.ActionMap || owner.Location != session.ActionOrigin
            || !ShapeRestrictions.Allowed(owner, charge.Ability) || !Equipped(owner, pending.Item, charge))
        {
            session.PendingNamedCharge = null;
            session.PendingAbility = CombatAbility.None;
            return false;
        }
        if (now < session.EffectAt)
            return false;

        session.PendingNamedCharge = null;
        session.PendingAbility = CombatAbility.None;
        var selected = session.PendingTarget;
        var point = session.PendingPoint;
        if (CorpseAbility(charge.Ability))
        {
            if (World.FindItem(selected) is not Corpse { Deleted: false } corpse || corpse.Map != owner.Map)
                return false;
            point = corpse.Location;
        }
        else if (charge.Ability == CombatAbility.IronGolem)
        {
            if (World.FindItem(selected) is not { Deleted:false } original || original.Map != owner.Map)
                return false;
            point = original.Location;
        }
        else if (selected != Serial.Zero && charge.Ability is not (CombatAbility.Teleport or CombatAbility.Raven))
        {
            if (World.FindMobile(selected) is not { Deleted: false, Alive: true } target || target.Map != owner.Map)
                return false;
            point = target.Location;
        }
        var values = SkillMechanics.Values(owner, charge.Ability, charge.Rank);
        var validationTarget = charge.Ability == CombatAbility.Raven ? Serial.Zero : selected;
        if (!ValidTarget(owner, charge.Ability, validationTarget, point, values))
            return false;
        if (charge.UsesMana && !NecromancerEffects.CanPay(owner, values.Mana256))
            return false;
        bool Spend() => Equipped(owner,pending.Item,charge) && (charge.UsesMana
            ? NecromancerEffects.Pay(owner,values.Mana256) : NamedGear.ChangeCharges(pending.Item,charge,-1));
        switch (charge.Ability)
        {
            case CombatAbility.CycloneArmor:
                return DruidCycloneArmor.Cast(owner, values, Spend);
            case CombatAbility.SummonDireWolf:
                return DruidDireWolfCasting.Commit(owner,selected,point,TimedEffects.Now,out _,values,Spend);
            case CombatAbility.Raven:
                return DruidRavenCasting.Release(owner, selected, point, values, Spend);
            case CombatAbility.PoisonCreeper:
                return DruidCreeperCasting.Commit(owner, selected, point, TimedEffects.Now, out _, values, Spend);
            case CombatAbility.IronGolem:
                return IronGolemCasting.Release(owner, World.FindItem(selected), TimedEffects.Now, out _, values, Spend);
            case CombatAbility.Revive:
                return ReviveCasts.Release(owner,(Corpse)World.FindItem(selected),itemValues:values,spend:Spend);
            case CombatAbility.BloodGolem:
                return NecromancerSummons.CreateChargedBloodGolem(owner, point, values, Spend);
            case CombatAbility.OakSage:
            case CombatAbility.HeartOfWolverine:
            case CombatAbility.SpiritOfBarbs:
                return DruidOakCasting.Commit(owner, selected, point, TimedEffects.Now, out _, charge.Ability, values, Spend);
            case CombatAbility.Teleport:
                if (!Spend()) { return false; }
                Teleportation.CommitTransfer(owner, point, owner.Location, owner.Map, SorceressVisuals.Teleport);
                return true;
            case CombatAbility.Enchant:
                var target = World.FindMobile(selected) ?? owner;
                if (!SorceressEffects.CanEnchant(target, values) || !Spend()) { return false; }
                SorceressEffects.CastEnchant(owner, target, values);
                owner.PlaySound(SorceressVisuals.CastSound(charge.Ability));
                return true;
            case CombatAbility.Nova:
                return SorceressSpellMissiles.CastRing(owner, values, Spend);
            case CombatAbility.Fireball:
                return SorceressSpellMissiles.Cast(owner, point, values, Spend);
            case CombatAbility.FireWall:
                return FireWalls.Release(owner, selected, point, values, Spend);
            case CombatAbility.Meteor:
                return Meteors.Release(owner, selected, point, values, Spend);
            case CombatAbility.CloakOfShadows:
                return CloakShadows.Release(owner, values, Spend);
            case CombatAbility.GrimWard:
                return GrimWardActors.CreatePrepared(owner, (Corpse)World.FindItem(selected), values, TimedEffects.Now, itemCast: true) != null
                    && Spend();
            case CombatAbility.CorpseExplosion:
                return CorpseExplosionCasts.Release(owner, (Corpse)World.FindItem(selected), values, Spend);
            case CombatAbility.PoisonExplosion:
                return NecromancerSpellMissiles.ReleaseClouds(owner, (Corpse)World.FindItem(selected), values, Spend);
            case CombatAbility.BonePrison:
                return BoneBarrierCasts.Release(owner, charge.Ability, selected, point, values, Spend);
            case CombatAbility.PlagueJavelin:
                return AmazonJavelins.ReleaseCharge(owner, point, values, Spend);
            case CombatAbility.GuidedArrow:
            case CombatAbility.ImmolationArrow:
                return AmazonBow.ReleaseCharge(owner, World.FindMobile(selected), point, values, Spend);
            case CombatAbility.Venom:
                return Venoms.Release(owner, values, Spend);
            case CombatAbility.HolyBolt:
                if (!Spend()) { return false; }
                HolyBolts.Cast(owner, point, values, itemCast: true);
                return true;
            case CombatAbility.Volcano:
                return DruidVolcano.ReleaseCharge(owner, point, values, Spend);
            case CombatAbility.Firestorm:
                return DruidFirestorm.ReleaseCharge(owner, point, values, Spend);
            case CombatAbility.Hydra:
                return PlayerHydras.Release(owner, selected, point, values, Spend);
            case CombatAbility.Blizzard:
                return PlayerBlizzards.Release(owner, selected, point, values, Spend);
            case CombatAbility.FrozenOrb:
                return PlayerFrozenOrbs.Release(owner, selected, point, values, Spend);
            default:
                return ClassAbilities.NecromancerCurse(charge.Ability)
                    && NecromancerCurseCasts.Release(owner, charge.Ability, point, values, Spend);
        }
    }
}
