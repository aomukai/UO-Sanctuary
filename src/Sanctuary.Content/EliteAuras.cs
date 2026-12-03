// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using Server;
using Server.Mobiles;
using Server.Logging;

namespace Sanctuary;

public static class EliteAuras
{
    private static readonly ILogger Log=LogFactory.GetLogger(typeof(EliteAuras));
    private sealed class Debuff(Mobile owner)
    {
        internal Mobile Owner = owner;
        internal ResistanceMod Physical, Fire, Cold, Lightning;
        internal int Amp, Conviction;
        internal int? KnownAmplify;
    }
    private static readonly HashSet<EncounterCreature> _emitters = new();
    private static readonly Dictionary<Serial, Debuff> _debuffs = new();
    private static readonly List<Serial> _keys = new();
    private static readonly List<EncounterCreature> _sources = new();
    private static long _nextPulse = Core.TickCount;
    internal static EliteCurseProfiles Curses { get; private set; }
    [CallPriority(100)]
    public static void Configure()
    {
        Curses = new EliteCurseProfiles();
        ClassCombatHooks.PlayerDied += (player, _) => { Curses.Clear(player.Serial); Refresh(player); };
    }
    public static void Initialize() => Timer.StartTimer(TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(200), Tick);
    internal static void Observe(EncounterCreature source)
    { if (source is { Deleted: false, Alive: true } && source.Aura != EliteAura.None) { _emitters.Add(source); } }
    internal static void Forget(EncounterCreature source)
    {
        _emitters.Remove(source);
        // Remove an aura immediately; the next pulse must not retain a dead or deleted emitter.
        _keys.Clear(); _keys.AddRange(_debuffs.Keys);
        foreach (var serial in _keys) { if (_debuffs.TryGetValue(serial, out var state)) { Refresh(state.Owner); } }
    }
    internal static int SkillLevel(EncounterCreature source) => SkillLevel(source.Aura, CreatureProfiles.Level(source));
    internal static int SkillLevel(EliteAura aura,int level) => Math.Max(1, level / (aura switch
    { EliteAura.Might or EliteAura.HolyFire => 6, EliteAura.BlessedAim => 5, EliteAura.HolyFreeze => 7, _ => 8 }));
    internal static int OwnConvictionRank(Mobile actor)=>actor is EncounterCreature{Alive:true,Deleted:false,Aura:EliteAura.Conviction} source
        && _emitters.Contains(source)?SkillLevel(source):0;
    internal static int Radius(EliteAura aura, int level)
    {
        if (aura == EliteAura.Vigor)
            return (int)Math.Ceiling(SkillGeometry.Tiles(SkillMechanics.UnsynergizedValues(CombatAbility.Vigor, level).Eval("aurarangecalc")));
        // LoD subtiles are mapped to three per UO tile, bounded by the project's sight range.
        int range = aura switch { EliteAura.Might or EliteAura.BlessedAim => 16 + 2 * (level - 1),
            EliteAura.Conviction => 20, EliteAura.Fanaticism => 11 + level - 1, _ => 6 + level - 1 };
        return Math.Clamp((range + 2) / 3, 1, 18);
    }
    internal static int Level(Mobile target, EliteAura aura, bool hostile)
    {
        if (target?.Map == null || target.Map == Map.Internal || target.Deleted || !target.Alive) { return 0; }
        int result = 0;
        foreach (var source in target.Map.GetMobilesInRange<EncounterCreature>(target.Location, 18))
        {
            if (Applies(source,target,aura,hostile)) { result = Math.Max(result, SkillLevel(source)); }
        }
        return result;
    }
    private static bool Applies(EncounterCreature source,Mobile target,EliteAura aura,bool hostile)
    {
        if(source is not{Deleted:false,Alive:true}||source.Controlled||source.Summoned||source.ReturningHome||source.Aura!=aura){return false;}
        // Share admission with pulse arbitration: an emitter on another floor
        // or outside this recipient's allegiance must not suppress its winner.
        if (aura == EliteAura.Vigor && (!source.IsFriend(target)
            || (source is ShameEncounter ? target is not ShameEncounter : target is not DeceitEncounter { Freed: false })))
            return false;
        bool enemy=PaladinConversion.Enemy(source,target)
            ??(target is PlayerMobile||target is BaseCreature{Controlled:true}or BaseCreature{Summoned:true});
        return enemy==hostile&&(enemy||target is EncounterCreature)&&Math.Abs(source.Z-target.Z)<16
            &&source.InRange(target,Radius(aura,SkillLevel(source)))&&source.InLOS(target)&&source.CanSee(target);
    }
    internal static int Diminish(int level, int minimum, int maximum) => minimum + 110 * level * (maximum - minimum) / (100 * (level + 6));
    internal static int Speed(Mobile target)
    { int level = Level(target, EliteAura.Fanaticism, false); return level == 0 ? 0 : Diminish(level, 10, 40); }
    internal static int Slow(Mobile target)
    { int level = Level(target, EliteAura.HolyFreeze, true); return level == 0 ? 0 : Diminish(level, 25, 60); }
    internal static int DamageBonus(Mobile target)
    {
        int might = Level(target, EliteAura.Might, false), fanaticism = Level(target, EliteAura.Fanaticism, false);
        return (might == 0 ? 0 : 40 + 10 * (might - 1)) + (fanaticism == 0 ? 0 : (50 + 17 * (fanaticism - 1)) / 2);
    }
    internal static int AttackRating(Mobile target, int rating)
    {
        int aim = Level(target, EliteAura.BlessedAim, false), fanaticism = Level(target, EliteAura.Fanaticism, false);
        int bonus = (aim == 0 ? 0 : 75 + 15 * (aim - 1)) + (fanaticism == 0 ? 0 : 40 + 5 * (fanaticism - 1));
        return checked(rating * (100 + bonus) / 100);
    }
    internal static int Defense(Mobile target, int defense)
    { if(PaladinConviction.Managed(target)){return defense;}int level = Level(target, EliteAura.Conviction, true); return level == 0 ? defense : defense * Math.Max(0, 100 - Diminish(level, 40, 100)) / 100; }
    internal static int ConvictionOffset(Mobile target,string element)=>target!=null && _debuffs.TryGetValue(target.Serial,out var state)
        ?element switch{"fire"=>state.Fire?.Offset ?? 0,"cold"=>state.Cold?.Offset ?? 0,"ltng"=>state.Lightning?.Offset ?? 0,_=>0}:0;
    internal static int SkillDamage(int basis, int[] increments, int level)
    {
        int result = basis;
        for (int l = 2; l <= level; l++) { result += increments[l <= 8 ? 0 : l <= 16 ? 1 : l <= 22 ? 2 : l <= 28 ? 3 : 4]; }
        return result;
    }
    internal static int ElementDamage(EliteAura aura, int level, Random random, int multiplier = 1) => aura switch
    {
        EliteAura.HolyFire => EliteCombat.Roll(SkillDamage(2, [1, 2, 3, 5, 7], level) * multiplier / 2, SkillDamage(6, [1, 2, 3, 5, 7], level) * multiplier / 2, random),
        EliteAura.HolyFreeze => EliteCombat.Roll(SkillDamage(2, [1, 2, 3, 4, 5], level) * multiplier, SkillDamage(3, [1, 2, 3, 4, 5], level) * multiplier, random),
        EliteAura.HolyShock => EliteCombat.Roll(multiplier, SkillDamage(10, [6, 8, 10, 12, 15], level) * multiplier, random),
        _ => 0
    };
    internal static int PlayerResistance(PlayerMobile target, ResistanceType type, int basis)
        => Math.Clamp(PlayerResistanceRaw(target,type,basis),-100,NamedCombat.ResistanceCap(target,type));
    internal static int PlayerResistanceRaw(PlayerMobile target, ResistanceType type, int basis)
    {
        if (!_debuffs.TryGetValue(target.Serial, out var state)) { return basis; }
        int offset = type switch { ResistanceType.Physical => state.Physical?.Offset ?? 0,
            ResistanceType.Fire => state.Fire?.Offset ?? 0, ResistanceType.Cold => state.Cold?.Offset ?? 0,
            ResistanceType.Energy => state.Lightning?.Offset ?? 0, _ => 0 };
        return basis + offset;
    }
    internal static void Amplify(Mobile target, TimeSpan duration)
    {
        if (target is not { Deleted: false, Alive: true } || target is EncounterCreature { Grade: EncounterGrade.Champion, Champion: ChampionKind.Possessed }) { return; }
        if(Curses.Metadata(target.Serial)!=null)
        {Log.Warning("Duration-only Amplify cannot arbitrate a known-rank curse:{Target}",target.Serial.Value);return;}
        int frames=(int)Math.Clamp(duration.TotalMilliseconds/40,0,int.MaxValue);
        if(!SourceCurseDuration.Incoming(target,"amplifydamage",frames,out int reduced)){return;}
        // Preserve the existing native duration exactly when no curse resistance
        // applies; a Fade receiver uses the source integer-frame result.
        Curses.Apply(target.Serial,TimedEffects.Now.Add(AssassinBuffs.CurseResistance(target)==0?duration:TimeSpan.FromMilliseconds(reduced*40L))); Refresh(target);
        target.FixedParticles(0x374A, 10, 15, 5028, EffectLayer.Waist);
    }
    internal static bool ValidMetadata(NecromancerCurse curse)=>curse is{Ability:CombatAbility.AmplifyDamage,Rank:>=1 and<=255,PhysicalDelta:-100 or -20,
        Motion:null,Terror:null,CloakBlind:false,ElementDeltas:null,Ward:null}&&((Serial)curse.Source).IsMobile&&curse.UntilUtc.Kind==DateTimeKind.Utc;
    internal static int AmplifyOffset(Mobile target)=>target!=null&&_debuffs.TryGetValue(target.Serial,out var state)?state.Physical?.Offset??0:0;
    internal static int UnderlyingPhysical(Mobile target)=>
        (target is PlayerMobile p&&ClassCombat.Enabled(p)?ClassGear.RawResistance(p,ResistanceType.Physical):target.PhysicalResistance)-AmplifyOffset(target);
    internal static void Amplify(EncounterCreature source, Mobile target)
    {
        if (EliteCombat.Enemy(source, target, 18) && NecromancerCurseCasts.NpcDamageCurse(source, target, CombatAbility.AmplifyDamage))
        {target.FixedParticles(0x374A,10,15,5028,EffectLayer.Waist);}
    }
    private static void Remove(Mobile target, ref ResistanceMod mod)
    { if (mod != null) { target.RemoveResistanceMod(mod); mod = null; } }
    internal static void Refresh(Mobile target)
    {
        if (target == null) { return; }
        _debuffs.TryGetValue(target.Serial, out var state);
        bool alive = !target.Deleted && target.Alive;
        int amp = alive && Curses.Active(target.Serial, TimedEffects.Now) ? 100 : 0;
        int? known=alive?Curses.Metadata(target.Serial)?.PhysicalDelta:null;
        if(known.HasValue){amp=-known.Value;}
        int conviction = alive ? Level(target, EliteAura.Conviction, true) : 0;
        if (state != null && state.Amp == amp && state.Conviction == conviction&&state.KnownAmplify==known) { return; }
        if (state != null)
        {
            Remove(target, ref state.Physical); Remove(target, ref state.Fire); Remove(target, ref state.Cold); Remove(target, ref state.Lightning);
            _debuffs.Remove(target.Serial); state.Owner = null;
        }
        if (!alive) { Curses.Clear(target.Serial); return; }
        if (amp == 0 && conviction == 0) { return; }
        state = new Debuff(target) { Amp = amp, Conviction = conviction,KnownAmplify=known };
        if (amp > 0)
        {
            state.Physical = new ResistanceMod(ResistanceType.Physical, "SanctuaryAmplifyDamage", known??(target.PhysicalResistance >= 100 ? -amp / 5 : -amp));
            target.AddResistanceMod(state.Physical);
        }
        if (conviction > 0)
        {
            int amount = Math.Min(150, 30 + 5 * (conviction - 1));
            state.Fire = new ResistanceMod(ResistanceType.Fire, "SanctuaryConvictionFire", target.FireResistance >= 100 ? -amount / 5 : -amount);
            state.Cold = new ResistanceMod(ResistanceType.Cold, "SanctuaryConvictionCold", target.ColdResistance >= 100 ? -amount / 5 : -amount);
            state.Lightning = new ResistanceMod(ResistanceType.Energy, "SanctuaryConvictionLightning", target.EnergyResistance >= 100 ? -amount / 5 : -amount);
            target.AddResistanceMod(state.Fire); target.AddResistanceMod(state.Cold); target.AddResistanceMod(state.Lightning);
        }
        _debuffs.Add(target.Serial, state);
    }
    internal static void Tick() => Tick(Core.TickCount);
    internal static void Tick(long now)
    {
        _sources.Clear(); _sources.AddRange(_emitters);
        bool pulse = now - _nextPulse >= 0;
        if (pulse) { _nextPulse = now + EncounterProfiles.Settings.AuraPulseMs; }
        foreach (var source in _sources)
        {
            if (source is not { Deleted: false, Alive: true } || source.Map == null || source.Map == Map.Internal)
            { _emitters.Remove(source); continue; }
            int level = SkillLevel(source), radius = Radius(source.Aura, level);
            if (source.Aura == EliteAura.Vigor)
            {
                if (!source.ReturningHome && !source.Controlled && !source.Summoned)
                {
                    var at = TimedEffects.Now;
                    PaladinAuraVisuals.Attach(source, SpellEffectGraphics.VigorAura, at.AddMilliseconds(400), at);
                }
                continue;
            }
            if (source.Aura != EliteAura.Conviction && (!pulse ||
                source.Aura is not (EliteAura.HolyFire or EliteAura.HolyFreeze or EliteAura.HolyShock)))
                continue;

            foreach (var target in SkillCombat.NearbySnapshot<Mobile>(source.Map, source.Location, radius))
            {
                if (!EliteCombat.Enemy(source, target, radius)) { continue; }
                if (source.Aura == EliteAura.Conviction) { Refresh(target); continue; }
                if (Level(target, source.Aura, true) != level || !HighestEmitter(source, target, source.Aura, level)) { continue; }
                int amount = ElementDamage(source.Aura, level, Random.Shared);
                EliteCombat.Damage(source, target, fire: source.Aura == EliteAura.HolyFire ? amount : 0,
                    cold: source.Aura == EliteAura.HolyFreeze ? amount : 0, lightning: source.Aura == EliteAura.HolyShock ? amount : 0, kind: SkillDamageKind.Periodic);
            }
        }
        _sources.Clear();
        _keys.Clear(); _keys.AddRange(_debuffs.Keys);
        foreach (var serial in _keys) { if (_debuffs.TryGetValue(serial, out var state)) { Refresh(state.Owner); } }
        _keys.Clear();
    }
    private static bool HighestEmitter(EncounterCreature source, Mobile target, EliteAura aura, int level)
    {
        foreach (var other in target.Map.GetMobilesInRange<EncounterCreature>(target.Location, 18))
        {
            if (other == source || !Applies(other,target,aura,true)) { continue; }
            int candidate = SkillLevel(other);
            if (candidate > level || candidate == level && other.Serial.Value < source.Serial.Value) { return false; }
        }
        return true;
    }
}

public sealed class EliteCurseProfiles : GenericPersistence
{
    private readonly Dictionary<Serial, DateTime> _curses = new();
    private KeyValuePair<Serial, DateTime>[] _snapshot = [];
    public EliteCurseProfiles() : base("SanctuaryEliteCurses", 126) { }
    internal void Apply(Serial serial, DateTime until)
    {
        _curses[serial]=until;
        if(World.FindMobile(serial) is{} actor&&NecromancerEffects.Profiles.Find(actor) is{EliteCurse:{}} state)
        {NecromancerEffects.Profiles.Store(actor,state with{EliteCurse=state.EliteCurse with{UntilUtc=until}});}
    }
    internal void Apply(Mobile actor,NecromancerCurse metadata)
    {
        if(!EliteAuras.ValidMetadata(metadata)){throw new InvalidDataException("Invalid fresh elite curse");}
        _curses[actor.Serial]=metadata.UntilUtc;
        NecromancerEffects.Profiles.Store(actor,(NecromancerEffects.Profiles.Find(actor)??new()) with{Curse=null,EliteCurse=metadata});
    }
    internal NecromancerCurse Metadata(Serial serial)=>Active(serial,TimedEffects.Now)&&World.FindMobile(serial) is{} actor
        &&NecromancerEffects.Profiles.Find(actor)?.EliteCurse is{} meta&&meta.UntilUtc==Expires(serial)?meta:null;
    internal bool Unknown(Serial serial,DateTime at)
    {bool active=Active(serial,at);if(!active&&World.FindMobile(serial) is{} actor){EliteAuras.Refresh(actor);}return active&&Metadata(serial)==null;}
    internal bool Active(Serial serial, DateTime now)
    {
        if (!_curses.TryGetValue(serial, out var until)) { return false; }
        if (until > now) { return true; }
        Clear(serial); return false;
    }
    internal void Clear(Serial serial)
    {
        _curses.Remove(serial);
        if(World.FindMobile(serial) is{} actor&&NecromancerEffects.Profiles.Find(actor) is{EliteCurse:{}} state)
        {NecromancerEffects.Profiles.Store(actor,state with{EliteCurse=null});}
    }
    internal DateTime Expires(Serial serial) => _curses.GetValueOrDefault(serial);
    public override void Serialize()
    {
        var rows = new List<KeyValuePair<Serial, DateTime>>();
        foreach (var row in _curses)
        { if (row.Value > TimedEffects.Now && World.FindMobile(row.Key) is { Deleted: false, Alive: true }) { rows.Add(row); } }
        _snapshot = rows.ToArray(); base.Serialize();
    }
    public override void Serialize(IGenericWriter writer)
    {
        writer.Write(0); writer.Write(_snapshot.Length);
        foreach (var row in _snapshot) { writer.Write(row.Key.Value); writer.Write(row.Value); }
    }
    public override void Deserialize(IGenericReader reader)
    {
        if (reader.ReadInt() != 0) { throw new InvalidDataException("Unknown elite curse version."); }
        int count = reader.ReadInt(); if (count is < 0 or > 1000000) { throw new InvalidDataException("Invalid elite curse count."); }
        _curses.Clear();
        for (int i = 0; i < count; i++)
        {
            var serial = (Serial)reader.ReadUInt(); var until = reader.ReadDateTime();
            if (serial.Value == 0) { throw new InvalidDataException("Invalid curse owner."); }
            _curses.Add(serial, until);
        }
    }
    public override void PostDeserialize()
    {
        foreach (var row in new List<KeyValuePair<Serial, DateTime>>(_curses))
        { if (World.FindMobile(row.Key) is { Deleted: false, Alive: true } mobile) { EliteAuras.Refresh(mobile); } }
    }
}
