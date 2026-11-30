using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Server.Mobiles;
using Server.Spells;

namespace Sanctuary;

public enum FrozenKind { Orb, Bolt, Nova }
public sealed record FrozenMissile(long Id, uint Owner, int Rank, int Map, FrozenKind Kind, double X, double Y, int Z,
    double Vx, double Vy, int Frame, int DirectionIndex, int VectorX, int VectorY, int Min256, int Max256, int ColdFrames,
    uint LastCollision, DateTime UntilUtc, DateTime NextUtc)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public FrozenSource Source{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DiabloClass? ItemClass { get; init; }

}

public sealed class FrozenOrbProfiles : GenericPersistence
{
    public FrozenOrbProfiles() : base("SanctuaryFrozenOrb", 117) { }
    public override void Serialize(IGenericWriter writer) { writer.Write(0); writer.Write(JsonSerializer.Serialize(FrozenOrbs.Snapshot())); }
    public override void Deserialize(IGenericReader reader)
    {
        if (reader.ReadInt() != 0) { throw new InvalidDataException("Unknown Frozen Orb version"); }
        FrozenOrbs.Restore(JsonSerializer.Deserialize<FrozenMissile[]>(reader.ReadString()),true);
    }
}

public static partial class FrozenOrbs
{
    private static readonly int[] _xs = [30,29,29,28,27,26,24,23,21,19,16,14,11,8,5,2,0,-2,-5,-8,-11,-14,-16,-19,-21,-23,-24,-26,-27,-28,-29,-29,-30,-29,-29,-28,-27,-26,-24,-23,-21,-19,-16,-14,-11,-8,-5,-2,0,2,5,8,11,14,16,19,21,23,24,26,27,28,29,29];
    private static readonly int[] _ys = [0,2,5,8,11,14,16,19,21,23,24,26,27,28,29,29,30,29,29,28,27,26,24,23,21,19,16,14,11,8,5,2,0,-2,-5,-8,-11,-14,-16,-19,-21,-23,-24,-26,-27,-28,-29,-29,-30,-29,-29,-28,-27,-26,-24,-23,-21,-19,-16,-14,-11,-8,-5,-2];
    private static readonly Dictionary<long, FrozenMissile> _missiles = new();
    private static readonly List<long> _keys = new();
    private static long _nextId;
    public static FrozenOrbProfiles Profiles { get; private set; }
    public static void Configure() => Profiles = new();
    public static void Initialize() => Timer.StartTimer(TimeSpan.Zero, TimeSpan.FromMilliseconds(40), Tick);
    public static Point2D Direction(int index) => new(_xs[index & 63], _ys[index & 63]);
    public static Point2D Turn(int x, int y) => new((x - y) / 2, (x + y) / 2); // Signed division truncates toward zero, as in the source.
    private static string Key(FrozenKind kind) => kind switch { FrozenKind.Orb => "frozenorb", FrozenKind.Bolt => "frozenorbbolt", _ => "frozenorbnova" };
    public static void Cast(PlayerMobile owner, Point3D aim, SkillValues values)
    {
        Commit(PlayerFrozenOrbs.Prepare(owner,aim,values,TimedEffects.Now));
    }
    private static void Child(PlayerMobile owner, FrozenMissile orb, FrozenKind kind, int index, DateTime now)
    {
        var direction = Direction(index); var velocity = MissileVectors.Velocity(direction.X, direction.Y, NecromancerSummons.Source(Key(kind), "Vel"));
        var values = SkillMechanics.Values(owner, CombatAbility.FrozenOrb, orb.Rank); int potion = CombatPotions.Bonus(owner, "magical-penetration");
        int Scale(int damage) => (int)Math.Clamp(NamedElements.Enhance(owner, damage * (100 + potion) / 100.0, "cold"), 0, int.MaxValue);
        long id = ++_nextId;
        _missiles.Add(id, new(id, owner.Serial.Value, orb.Rank, orb.Map, kind,
            Math.Floor(orb.X * 2) / 2, Math.Floor(orb.Y * 2) / 2, orb.Z, velocity.X, velocity.Y, 0, index,
            direction.X, direction.Y, Scale(values.Damage256(false)), Scale(values.Damage256(true)), values.DurationFrames, 0,
            now.AddMilliseconds(NecromancerSummons.Source(Key(kind), "Range") * 40), now));
    }
    private static void Burst(PlayerMobile owner, FrozenMissile orb, DateTime now)
    {
        int step = Math.Max(1, NecromancerSummons.Source("frozenorb", "sHitPar1"));
        for (int index = 0; index < 64; index += step) { Child(owner, orb, FrozenKind.Nova, index, now); }
        PresentBurst(owner.Map, orb);
    }

    private static Point3D VisualPoint(FrozenMissile missile) =>
        new((int)Math.Round(missile.X), (int)Math.Round(missile.Y), missile.Z);

    private static void PresentBurst(Map map, FrozenMissile orb)
    {
        var point = VisualPoint(orb);
        Effects.SendLocationEffect(point, map, SpellEffectGraphics.FrozenOrbBurst, SpellEffectGraphics.ColdFrames);
        Effects.PlaySound(point, map, SpellEffectSounds.FrozenOrbBurst);
    }

    private static void PresentContact(PlayerMobile owner, Point3D point, DateTime now)
    {
        Effects.SendLocationEffect(point, owner.Map, SpellEffectGraphics.FrozenOrbContact, SpellEffectGraphics.ColdFrames);
        SpellAreaSounds.Pulse(owner.Serial.Value, SpellEffectSounds.IceBoltContact, point, owner.Map, now, 120);
    }

    private static void PresentFlight(Map map, FrozenMissile missile)
    {
        if (missile.Frame % 2 != 0) { return; }
        int phase = missile.Frame / 2 % SpellEffectGraphics.ColdFrames;
        int graphic = missile.Kind == FrozenKind.Orb
            ? SpellEffectGraphics.FrozenOrb + phase
            : SpellEffectGraphics.FrozenOrbBolt + phase
                + SpellEffectGraphics.ColdFrames * SpellEffectGraphics.ProjectileFacing(missile.Vx, missile.Vy);
        Effects.SendLocationEffect(VisualPoint(missile), map, graphic, 2);
    }

    private static PlayerMobile Owner(FrozenMissile missile) => World.FindMobile((Serial)missile.Owner) is PlayerMobile { Alive: true, Deleted: false } player
        && ClassCreation.Profiles.TryGet(player.Serial, out var profile) && profile.Class == DiabloClass.Sorceress
        && (player.Map == Map.Internal || player.Map.MapID == missile.Map && !SpellHelper.IsTown(player.Location, player)) ? player : null;
    public static void Cancel(Mobile owner)
    {
        var ids = new List<long>(); foreach (var (id, missile) in _missiles) { if (missile.Owner == owner.Serial.Value) { ids.Add(id); } }
        foreach (long id in ids) { _missiles.Remove(id);_loaded.Remove(id); }
    }
    private static void Tick()
    {
        var now=TimedEffects.Now;_keys.Clear();_keys.AddRange(_missiles.Keys);
        foreach(long id in _keys)
        {
            if(!_missiles.TryGetValue(id,out var missile)||missile.Source!=null){continue;}
            var owner=Owner(missile);
            if(owner==null){_missiles.Remove(id);continue;}
            if(owner.Map==Map.Internal)
            {if(now>=missile.UntilUtc){_missiles.Remove(id);}continue;}
            // A delayed callback still processes each due source frame before natural expiry.
            // Work is bounded by the missile's remaining source Range, not elapsed wall time.
            while(_missiles.TryGetValue(id,out missile) && missile.NextUtc<=now && missile.NextUtc<missile.UntilUtc)
            {Step(id,missile,owner,missile.NextUtc);}
            if(_missiles.TryGetValue(id,out missile) && now>=missile.UntilUtc)
            {
                _missiles.Remove(id);
                if(missile.Kind==FrozenKind.Orb){Burst(owner,missile,missile.UntilUtc);}
            }
        }
        TickSource(now,null);
    }
    private static void Step(long id,FrozenMissile missile,PlayerMobile owner,DateTime now)
    {
            if (missile.Kind == FrozenKind.Orb)
            {
                int interval = Math.Max(1, NecromancerSummons.Source("frozenorb", "Param1"));
                if (missile.Frame % interval == 0)
                {
                    Child(owner, missile, FrozenKind.Bolt, missile.DirectionIndex, now);
                    missile = missile with { DirectionIndex = (missile.DirectionIndex + NecromancerSummons.Source("frozenorb", "Param2")) & 63 };
                }
            }
            else if (missile.Kind == FrozenKind.Nova && missile.Frame < NecromancerSummons.Source("frozenorbnova", "Param1")
                && missile.Frame % Math.Max(1, NecromancerSummons.Source("frozenorbnova", "Param2")) == 0)
            {
                var vector = Turn(missile.VectorX, missile.VectorY);
                var velocity = MissileVectors.Velocity(vector.X, vector.Y, NecromancerSummons.Source("frozenorbnova", "Vel"));
                missile = missile with { VectorX = vector.X, VectorY = vector.Y, Vx = velocity.X, Vy = velocity.Y };
            }
            double x = missile.X + missile.Vx, y = missile.Y + missile.Vy;
            var from = new Point3D((int)Math.Round(missile.X), (int)Math.Round(missile.Y), missile.Z + 12);
            var to = new Point3D((int)Math.Round(x), (int)Math.Round(y), missile.Z + 12);
            if (x < 0 || y < 0 || x >= owner.Map.Width || y >= owner.Map.Height || !owner.Map.LineOfSight(from, to))
            { _missiles.Remove(id); return; } // A terrain kill has a nonzero source frame and produces no terminal nova.
            int frame = missile.Frame + 1;
            if (frame >= NecromancerSummons.Source(Key(missile.Kind), "Range"))
            {
                _missiles.Remove(id);
                if (missile.Kind == FrozenKind.Orb) { Burst(owner, missile with { X = x, Y = y }, now); }
                return; // Source expiry precedes unit collision on the zero frame.
            }
            Mobile first = null; double nearest = double.MaxValue;
            var point = new Point3D(to.X, to.Y, missile.Z);
            foreach (var candidate in SkillCombat.Targets(owner, point, 2))
            {
                if (candidate.Serial.Value != missile.LastCollision
                    && CombatHitboxes.Intersect(missile.X, missile.Y, x, y, missile.Z, candidate.Location, out double entry) && entry < nearest)
                { first = candidate; nearest = entry; }
            }
            if (first != null)
            {
                SorceressEffects.MissileHit(owner, first, Key(missile.Kind));
                if (missile.Kind != FrozenKind.Orb)
                {
                    int damage = missile.Max256 <= missile.Min256 ? missile.Min256 : Utility.RandomMinMax(missile.Min256, missile.Max256 - 1);
                    var contact = first.Location;
                    if (SkillCombat.ColdImpact(owner, first, damage, missile.ColdFrames) > 0)
                    {
                        PresentContact(owner, contact, now);
                    }
                    _missiles.Remove(id);
                    return;
                }
                missile = missile with { LastCollision = first.Serial.Value }; // Orb callback only; its source row carries no direct damage/chill.
            }
            var next = missile with { X = x, Y = y, Frame = frame, NextUtc = missile.NextUtc.AddMilliseconds(40) };
            if (_missiles.ContainsKey(id)) { _missiles[id] = next; }
            PresentFlight(owner.Map, next);
    }
    public static FrozenMissile[] Snapshot() => new List<FrozenMissile>(_missiles.Values).ToArray();
    public static void Restore(FrozenMissile[] saved,bool loaded=false)
    {
        if(saved==null){throw new InvalidDataException("Missing Frozen Orb state");}
        var missiles=new Dictionary<long,FrozenMissile>();long next=0;
        foreach(var m in saved)
        {
            if(m.Id<=0||m.Rank<=0||m.Kind is <FrozenKind.Orb or >FrozenKind.Nova||m.Frame<0||m.Frame>=NecromancerSummons.Source(Key(m.Kind),"Range")
                ||m.DirectionIndex is <0 or >63||m.Min256<0||m.Max256<m.Min256||m.ColdFrames<0||!double.IsFinite(m.X+m.Y+m.Vx+m.Vy)||!PlayerFrozenOrbs.Valid(m)||!missiles.TryAdd(m.Id,m))
            {throw new InvalidDataException("Invalid Frozen Orb missile");}next=Math.Max(next,m.Id);
        }
        _loaded.RemoveWhere(id=>!missiles.ContainsKey(id));
        if(loaded){_loaded.Clear();foreach(var m in missiles.Values){if(m.Source!=null&&m.NextUtc<=TimedEffects.Now){_loaded.Add(m.Id);}}}
        _missiles.Clear();foreach(var pair in missiles){_missiles.Add(pair.Key,pair.Value);}_nextId=next;
    }
}
