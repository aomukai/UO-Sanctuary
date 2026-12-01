// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using Server;
using Server.Collections;
using Server.Mobiles;

namespace Sanctuary;

// Class minions opt in without changing their existing serialized inheritance chain.
public interface IPersistentMinion
{
    DiabloClass SummonClass { get; }
    bool CanActivate => true;
    DateTime? ExpiresUtc => null;
    bool Permitted(PlayerMobile owner)=>true;
    void SuspendActions();
    void ResumeActions(){}
}

public static class PersistentMinions
{
    private static readonly List<Func<BaseCreature,IPersistentMinion>> Behaviors=new();
    internal static void RegisterBehavior(Func<BaseCreature,IPersistentMinion> provider)
    {ArgumentNullException.ThrowIfNull(provider);if(!Behaviors.Contains(provider)){Behaviors.Add(provider);}}
    internal static IPersistentMinion Behavior(BaseCreature pet)
    {
        if(pet==null){return null;}
        if(pet is IPersistentMinion minion){return minion;}
        foreach(var provider in Behaviors){if(provider(pet) is{} supplied){return supplied;}}
        return null;
    }
    public static MinionWardrobeProfiles Profiles { get; private set; }
    public static void Configure()
    {
        Profiles = new();
        ClassCombatHooks.PersistentMinion = pet => Behavior(pet)!=null;
        ClassCombatHooks.PetCombatRangeBonus = pet => pet.ControlMaster is PlayerMobile && Behavior(pet) != null
            ? PetCombatRanges.BonusTiles : 0;
        ClassCombatHooks.GuardTarget = (pet,target) => Behavior(pet)==null?MercenaryCare.GuardTarget(pet,target):
            pet is{Alive:true,Deleted:false,Blessed:false}&&Behavior(pet).CanActivate&&pet.ControlMaster is PlayerMobile{Alive:true,Deleted:false,NetState:not null,Map:not null} owner
            &&owner.Map==pet.Map&&pet.Map!=Map.Internal&&Active(owner,pet)&&Permitted(owner,pet,Behavior(pet).SummonClass)
            &&target?.Map==owner.Map&&owner.InRange(pet,pet.ChaseLeashRange)&&owner.InRange(target,pet.ChaseLeashRange)
            &&!MinionSafeAreas.ShouldPark(owner,pet)&&ClassCombat.IsHostile(owner,target)&&ClassCombatHooks.TargetAllowed?.Invoke(pet,target)!=false;
        ClassCombatHooks.SuspendMinions = Suspend;
        ClassCombatHooks.ResumeMinions = owner =>
        {
            MercenaryCare.RestoreCompanionForGhost(owner);
            Resume(owner);
        };
        ClassMapHooks.TeleportFollowers = TeleportFollowers;
        ClassCombatHooks.Walked = PetStairTravel.Walked;
        EventSink.Disconnected += OnDisconnected;
    }

    public static void Initialize() => Timer.StartTimer(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), () => Profiles.Sweep(DateTime.UtcNow));
    internal static bool Active(PlayerMobile owner, BaseCreature pet) => Behavior(pet) is{} minion
        && ClassCreation.Profiles.TryGet(owner.Serial, out var profile) && profile.Class == minion.SummonClass;
    internal static bool Permitted(PlayerMobile owner, BaseCreature pet, DiabloClass characterClass)
    {
        return Behavior(pet) is{} minion && minion.SummonClass==characterClass && minion.Permitted(owner);
    }
    internal static void ParkClass(PlayerMobile owner, DiabloClass characterClass)
    {
        using var pets=PooledRefList<BaseCreature>.Create();
        foreach(var follower in owner.AllFollowers??[]){if(follower is BaseCreature pet){pets.Add(pet);}}
        foreach (var pet in pets)
        {
            if (!pet.Deleted && Behavior(pet) is{} minion && pet.ControlMaster == owner && minion.SummonClass == characterClass)
            { Park(pet); }
        }
    }
    internal static void Park(BaseCreature pet)
    {
        if(Profiles.Find(pet) is not{Parked:true}){TimedEffects.Settle(pet,TimedEffects.Now);}
        if(pet.Deleted||!pet.Alive){return;}
        var state = Profiles.Track(pet);
        if (state == null) { return; }
        if (!state.Parked)
        {
            pet.ControlMaster.Followers -= Math.Min(pet.ControlSlots, pet.ControlMaster.Followers);
            pet.ControlSlots = 0; Profiles.Store(pet, state with { Parked = true });
        }
        Suspend(pet);
        if (pet.ControlMaster is PlayerMobile owner && MinionSafeAreas.Parked(pet))
            MinionSafeAreas.Stored(owner, pet, newlyParked: !state.Parked);
    }
    internal static bool CanActivate(PlayerMobile owner, DiabloClass target)
    {
        int released = 0, returning = 0, skeletons = 0, limit = 0;
        foreach (var h in ClassCreation.Profiles.Histories(owner.Serial))
        { if (h.Profile.Class == target && h.Ranks.TryGetValue("necromancer.raiseskeleton", out var rank)) { limit = SkeletonPets.Limit(rank); } }
        foreach (var follower in owner.AllFollowers ?? [])
        {
            if (follower is not BaseCreature { Deleted: false, Alive: true } pet || Behavior(pet) is not{} minion || pet.ControlMaster != owner) { continue; }
            var state = Profiles.Track(pet); if (state == null) { return false; }
            if (state.ExpiresUtc is { } expires && DateTime.UtcNow >= expires) { continue; }
            if (Active(owner, pet) && !state.Parked) { released += pet.ControlSlots; }
            if (minion.SummonClass != target) { continue; }
            if (!Permitted(owner, pet, target)) { return false; }
            if (pet is SkeletonGuardian skeleton&&NecromancerSkeletons.Kind(skeleton)==CombatAbility.RaiseSkeleton) { skeletons++; }
            returning += state.Slots;
        }
        return skeletons <= limit && owner.Followers - released + returning <= owner.FollowersMax;
    }
    private static void OnDisconnected(Mobile mobile)
    {
        if (mobile is PlayerMobile owner)
        {
            Suspend(owner);
        }
    }

    public static void Suspend(PlayerMobile owner)
    {
        foreach (var follower in owner.AllFollowers ?? [])
        {
            if (follower is BaseCreature { Deleted: false } pet && Behavior(pet)!=null && pet.ControlMaster == owner)
            {
                Suspend(pet);
            }
        }
    }

    internal static void Suspend(BaseCreature pet)
    {
        // Retained dead casters own their effect lifetime and original facet.
        // Parking/internalization applies only to living companions.
        if(pet.Deleted||!pet.Alive){return;}
        Behavior(pet).SuspendActions();
        pet.Combatant = null;
        pet.FocusMob = null;
        pet.ControlTarget = null;
        pet.ControlOrder = OrderType.Stay;
        pet.Warmode = false;
        // Retain the native control master/follower relationship so ownership is saved.
        if (pet.Map != Map.Internal)
        {
            UndeadSummonVisuals.Depart(pet);
            DruidSummonVisuals.Depart(pet);
            if (pet is AssassinShadowBody shadow) { shadow.PresentDeparture(); }
            WarlockDemonVisuals.Depart(pet);
            WarlockRitualVisuals.Clear(pet,SpellEffectGraphics.EngorgeWard);
            pet.Internalize();
        }
    }

    public static bool CanThink(BaseCreature pet)
    {
        if (pet.ControlMaster is not PlayerMobile { Deleted: false, Alive: true } owner)
        {
            pet.Delete();
            return false;
        }
        var state = Profiles.Track(pet);
        if (state == null || state.ExpiresUtc is { } expires && DateTime.UtcNow >= expires) { pet.Delete(); return false; }
        if (!Behavior(pet).CanActivate || !Active(owner, pet) || !Permitted(owner, pet, Behavior(pet).SummonClass) || MinionSafeAreas.ShouldPark(owner,pet)) { Park(pet); return false; }
        if (owner.NetState == null || owner.Map == null || owner.Map == Map.Internal)
        {
            Suspend(pet);
            return false;
        }
        return pet.Map != Map.Internal;
    }

    // Runs after all mobile references have loaded; orphaned minions cannot be claimed.
    public static void Restore(BaseCreature pet)
    {
        if (pet.Deleted)
        {
            return;
        }
        if (pet.ControlMaster is not PlayerMobile { Deleted: false, Alive: true } owner)
        {
            pet.Delete();
            return;
        }
        var state = Profiles.Track(pet);
        if (state == null) { pet.Delete(); return; }
        if (!Behavior(pet).CanActivate || !Active(owner, pet) || !Permitted(owner, pet, Behavior(pet).SummonClass) || MinionSafeAreas.ShouldPark(owner,pet)) { Park(pet); return; }
        Suspend(pet);
        if (owner.NetState != null)
        {
            Resume(owner);
        }
    }

    public static void Resume(PlayerMobile owner)
    {
        if (owner.Deleted || !owner.Alive || owner.Map == null || owner.Map == Map.Internal
            || owner.AllFollowers is not { Count: > 0 } followers)
        {
            return;
        }
        SummonDifficulties.Sync(owner);
        NecromancerArmyLimits.Enforce(owner);
        using var snapshot = PooledRefList<BaseCreature>.Create();
        foreach (var follower in followers) { if (follower is BaseCreature pet) { snapshot.Add(pet); } }
        foreach (var follower in snapshot)
        {
            if (follower is not BaseCreature { Deleted: false, Alive: true } pet || Behavior(pet) is not{} minion || pet.ControlMaster != owner) { continue; }
            var state = Profiles.Track(pet); if (state == null) { continue; }
            if (state.ExpiresUtc is { } expires && DateTime.UtcNow >= expires) { pet.Delete(); continue; }
            if (!minion.CanActivate || !Active(owner, pet) || !Permitted(owner, pet, minion.SummonClass) || MinionSafeAreas.ShouldPark(owner,pet)) { Park(pet); continue; }
            // Settle the parked interval before restoring slots/admission. A
            // failed landing keeps both internal identity and released slots.
            if(state.Parked){TimedEffects.Settle(pet,TimedEffects.Now);if(pet.Deleted||!pet.Alive){continue;}}
            Point3D point=default;bool returning=pet.Map==Map.Internal;
            if(returning&&!FindPosition(owner,out point)){continue;}
            if (state.Parked)
            {
                if (owner.Followers + state.Slots > owner.FollowersMax) { continue; }
                pet.ControlSlots = state.Slots; owner.Followers += state.Slots;
                Profiles.Store(pet, state with { Parked = false });
            }
            if (returning)
            {
                pet.MoveToWorld(point, owner.Map); pet.IssueOrder(OrderType.Guard, null);
                UndeadSummonVisuals.Arrive(pet);
                DruidSummonVisuals.Arrive(pet);
                if (pet is AssassinShadowBody shadow) { shadow.PresentArrival(); }
                WarlockDemonVisuals.Arrive(pet);
                MinionSafeAreas.Returned(owner, pet);
            }
            if(pet.Map==owner.Map&&pet.Map!=Map.Internal){if(pet is NecromancerMinion mage){MageWorld.TryAdopt(mage,DateTime.UtcNow);}minion.ResumeActions();}
        }
    }

    private static void TeleportFollowers(PlayerMobile owner, Point3D landing, Map map)
    {
        if (map == null || map == Map.Internal || owner.AllFollowers is not { Count: > 0 } followers)
            return;

        if (owner.Map is { } origin && origin != Map.Internal && !owner.Deleted)
            PetOwnerRoutes.Teleported(owner, landing, map, TimedEffects.Now);
        var eye = new Point3D(landing.X, landing.Y, landing.Z + 14);
        bool Visible(Point3D spot) => map.LineOfSight(eye, spot);
        using var snapshot = PooledRefList<BaseCreature>.Create();
        foreach (var follower in followers)
            if (follower is BaseCreature { Deleted: false, Map: not null } pet && pet.GetMaster() == owner
                && pet.Map != Map.Internal && !pet.IsStabled && (!MountTravel.Managed(pet) || KeptAnimals.Following(pet))
                && (pet.Alive || pet.IsDeadBondedPet))
                snapshot.Add(pet);

        foreach (var pet in snapshot)
            MoveFollower(pet, landing, map, Visible);
    }

    internal static void MoveFollower(BaseCreature pet, Point3D destination, Map map, Func<Point3D, bool> placement = null)
    {
        Behavior(pet)?.SuspendActions();
        pet.Combatant = null;
        pet.FocusMob = null;
        pet.Warmode = false;
        pet.AIObject?.ResetApproachState();
        if (placement != null && FindPosition(map, destination, placement, out var spot))
            destination = spot;
        pet.MoveToWorld(destination, map);
    }

    internal static bool FindPosition(PlayerMobile owner, out Point3D point) =>
        FindPosition(owner.Map, owner.Location, owner.InLOS, out point);

    internal static bool FindPosition(Map map, Point3D center, Func<Point3D, bool> visible, out Point3D point)
    {
        // A blocked login spot leaves the minion parked; accepted movement retries.
        for (int radius = 1; radius <= 4; radius++)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    if (Math.Abs(dx) != radius && Math.Abs(dy) != radius)
                    {
                        continue;
                    }
                    int x = center.X + dx, y = center.Y + dy;
                    point = new Point3D(x, y, center.Z);
                    if (map.CanSpawnMobile(point) && visible(point))
                    {
                        return true;
                    }
                    int z = map.GetAverageZ(x, y);
                    point = new Point3D(x, y, z);
                    if (Math.Abs(z - center.Z) < 16 && map.CanSpawnMobile(point) && visible(point))
                    {
                        return true;
                    }
                }
            }
        }
        point = default;
        return false;
    }

    public static void Dismiss(PlayerMobile owner, bool activeOnly = false)
    {
        if(!activeOnly || ClassCreation.Profiles.TryGet(owner.Serial,out var profile) && profile.Class==DiabloClass.Amazon)
        {AmazonDecoys.Cancel(owner);}
        using var pets = PooledRefList<BaseCreature>.Create();
        foreach (var follower in owner.AllFollowers ?? [])
        {
            if (follower is BaseCreature pet && Behavior(pet)!=null && pet.ControlMaster == owner && (!activeOnly || Active(owner, pet)))
            {
                pets.Add(pet);
            }
        }
        foreach (var pet in pets)
        {
            pet.Delete();
        }
    }
}
