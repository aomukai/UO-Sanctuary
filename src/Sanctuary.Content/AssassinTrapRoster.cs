// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Server;
using Server.Mobiles;

namespace Sanctuary;

internal sealed record AssassinTrapEntry(uint Owner,uint Actor,long Order);
internal sealed record AssassinTrapSave(AssassinTrapEntry[] Entries,long NextOrder);
public sealed class AssassinTrapProfiles:GenericPersistence
{
    private AssassinTrapSave _snapshot;
    public AssassinTrapProfiles():base("SanctuaryAssassinTraps",156){}
    public override void Serialize(){_snapshot=AssassinTrapRoster.Snapshot();base.Serialize();}
    public override void Serialize(IGenericWriter writer)
    {writer.Write(0);writer.Write(JsonSerializer.Serialize(_snapshot));}
    public override void Deserialize(IGenericReader reader)
    {
        if(reader.ReadInt()!=0){throw new InvalidDataException("Unknown assassin trap roster version");}
        AssassinTrapRoster.Restore(JsonSerializer.Deserialize<AssassinTrapSave>(reader.ReadString()));
    }
    public override void PostDeserialize()=>AssassinTrapRoster.ReconcileAfterLoad();
}

// The assassintrap pet type is one owner list, shared by blade and sentries.
// A registration is appended after creation succeeds; at capacity the oldest
// entry is removed first. No UO follower-slot or ordinary pet cap is substituted.
internal static class AssassinTrapRoster
{
    private static readonly Dictionary<uint,AssassinTrapEntry> Entries=new();
    private static long _nextOrder=1;
    public static void Configure()
    {
        _ = new AssassinTrapProfiles();
        // A departing owner keeps no shot-limited trap behind; the native logout
        // event other content already cancels on removes every registered actor.
        EventSink.Logout+=Purge;
    }
    internal static AssassinTrapEntry[] For(PlayerMobile owner)
    {Prune();return Entries.Values.Where(x=>x.Owner==owner.Serial.Value).OrderBy(x=>x.Order).ToArray();}
    internal static void Register(PlayerMobile owner,BaseCreature actor,int maximum)
    {
        if(owner is not{Alive:true,Deleted:false} || actor is not{Alive:true,Deleted:false,Summoned:true}
            || actor.SummonMaster!=owner || maximum is <1 or >1000 || Entries.ContainsKey(actor.Serial.Value) || _nextOrder==long.MaxValue)
        {throw new InvalidOperationException("Invalid assassin trap registration");}
        var existing=For(owner);
        foreach(var old in existing.Take(Math.Max(0,existing.Length+1-maximum)))
        {
            Entries.Remove(old.Actor);
            if(World.FindMobile((Serial)old.Actor) is AssassinSentryBody{Alive:true} sentry
                && sentry.Prepared.Creation.Ability is (CombatAbility.ChargedBoltSentry or CombatAbility.LightningSentry or CombatAbility.WakeOfInferno or CombatAbility.DeathSentry or CombatAbility.WakeOfFire))
            {sentry.BeginRetirement(TimedEffects.Now,"replacement");}
            else{World.FindMobile((Serial)old.Actor)?.Delete();}
        }
        Entries.Add(actor.Serial.Value,new(owner.Serial.Value,actor.Serial.Value,_nextOrder++));
    }
    internal static void Forget(BaseCreature actor)=>Entries.Remove(actor.Serial.Value);
    // A native logout deletes every registered trap of the departing owner,
    // exactly as owner death already sweeps them. Retirement and entombment
    // are not used here: the shot-limited actor simply leaves the world.
    internal static void Purge(Mobile player)
    {
        if(player is not PlayerMobile owner){return;}
        foreach(var entry in Entries.Values.ToArray())
        {
            if(entry.Owner!=owner.Serial.Value){continue;}
            Entries.Remove(entry.Actor);
            World.FindMobile((Serial)entry.Actor)?.Delete();
        }
    }
    // Short-lived traps remain at their cast location across facet travel.
    // Socket loss suppresses combat immediately, before native logout moves
    // the owner to Internal and deletes the traps. Until then the actor clock
    // continues while the owner is disconnected.
    internal static bool Fighting(BladeSentinelBody body)=>body.Prepared.Spawn==null
        || Fighting(body.Prepared.Owner);
    internal static bool Fighting(uint ownerSerial)=>World.FindMobile((Serial)ownerSerial) is PlayerMobile{Alive:true,Deleted:false,NetState:{Running:true}} owner
            && owner.Map!=null && owner.Map!=Map.Internal;
    internal static void SweepOwners()
    {
        foreach(var entry in Entries.Values.ToArray())
        {
            if(World.FindMobile((Serial)entry.Owner) is not PlayerMobile{Alive:true,Deleted:false})
            {World.FindMobile((Serial)entry.Actor)?.Delete();Entries.Remove(entry.Actor);}
        }
    }
    internal static void ReconcileAfterLoad()
    {
        Prune();
        foreach (var body in World.Mobiles.Values.OfType<AssassinSentryBody>().ToArray())
        {
            body.ReconcileAfterLoad(Entries.ContainsKey(body.Serial.Value));
        }
    }

    private static bool Valid(AssassinTrapEntry entry) =>
        World.FindMobile((Serial)entry.Actor) is BaseCreature { Alive: true, Deleted: false, Summoned: true } actor
        && actor.SummonMaster?.Serial.Value == entry.Owner
        && World.FindMobile((Serial)entry.Owner) is PlayerMobile { Deleted: false };

    internal static void Prune()
    {
        foreach (var entry in Entries.Values.ToArray())
        {
            if (Valid(entry)) { continue; }
            Entries.Remove(entry.Actor);
            var actor = World.FindMobile((Serial)entry.Actor);
            if (actor is AssassinSentryBody or BladeSentinelBody) { actor.Delete(); }
        }
    }

    // Never mutate the world from the save worker.
    internal static AssassinTrapSave Snapshot()
    {return new(Entries.Values.Where(Valid).OrderBy(x=>x.Order).ToArray(),_nextOrder);}
    internal static void Restore(AssassinTrapSave saved)
    {
        if(saved?.Entries==null || saved.NextOrder<1){throw new InvalidDataException("Missing assassin trap roster");}
        var entries=new Dictionary<uint,AssassinTrapEntry>();var orders=new HashSet<long>();
        foreach(var entry in saved.Entries)
        {
            if(entry==null || !((Serial)entry.Owner).IsMobile || !((Serial)entry.Actor).IsMobile || entry.Order<1 || entry.Order>=saved.NextOrder
                || !orders.Add(entry.Order) || !entries.TryAdd(entry.Actor,entry))
            {throw new InvalidDataException("Invalid saved assassin trap registration");}
        }
        Entries.Clear();foreach(var pair in entries){Entries.Add(pair.Key,pair.Value);}_nextOrder=saved.NextOrder;
    }
}
