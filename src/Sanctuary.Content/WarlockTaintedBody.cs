// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using ModernUO.Serialization;
using Server;
using Server.Mobiles;
namespace Sanctuary;

internal sealed record TaintedBodyState(uint Owner, TaintedSnapshot Snapshot, MonsterDifficulty Difficulty, DateTime NextRecoveryUtc)
{
    public string Profile { get; init; } = "prepared-tainted-life-owner-v1";
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public GoatmanHostSnapshot Controller{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool LearnedCast{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EngorgeEffect Engorge{get;init;}
}

// Saved vulnerable body and explicit NPC fire-hit backend. Native UO AI,
// attacks, spells, regeneration and inherited skeleton immunities are disabled.
[SerializationGenerator(0)]
public partial class WarlockTaintedBody : SkeletonGuardian, ISourceLifeMaximum
{
    [SerializableField(0, setter: "private")] private string _saved = "{}";
    private TaintedBodyState _prepared;
    internal TaintedBodyState Prepared => _prepared ?? (_saved == "{}" ? null : _prepared = JsonSerializer.Deserialize<TaintedBodyState>(_saved));
    internal string SavedText => _saved;
    public override DiabloClass SummonClass => DiabloClass.Warlock;
    public override bool Permitted(PlayerMobile owner) => ClassCreation.Profiles.Histories(owner.Serial)
        .Any(h => h.Profile.Class == DiabloClass.Warlock && h.Ranks.GetValueOrDefault("warlock.summontainted") > 0);
    public override bool UsesNativeSummonTimer => false;
    public override bool CanRegenStam => false;
    public override bool BleedImmune => false;
    public override Poison PoisonImmune => null;
    public override bool IsDispellable => false;
    internal override string SourceMonsterId => "warbighead";
    internal override int SourceRegeneration256 => checked((Prepared?.Snapshot.Birth.BaseLife256 ?? 127 * 256)
        * NecromancerSummons.Source(SourceMonsterId, "DamageRegen")) >> 12;
    public override long SourceLife256 => Prepared?.Snapshot.Birth.MaximumLife256 ?? 127 * 256;
    public int MaximumLife256
    {
        get
        {
            long basis = SourceLife256 + ((long)HitsMaxSeed - CombatProfile.Life) * 256;
            return (int)Math.Clamp(basis + ClassResources.Percentage(basis, BattleOrders.LifePercent(this)), 256, 65000 * 256);
        }
    }
    public override MonsterProfile CombatProfile => Prepared is { } state
        ? new(state.Snapshot.Birth.PetLevel, (state.Snapshot.Birth.MaximumLife256 + 255) / 256,
            state.Snapshot.Birth.ProjectedAttack, state.Snapshot.Birth.ProjectedArmor, 0, 0, 1000, 400, 0, 0, 0, 0, 0)
        : new(1, 127, 0, 75, 0, 0, 1000, 400, 0, 0, 0, 0, 0);
    public override (int Min, int Max) SkillWeaponDamage => (0, 0);
    public WarlockTaintedBody()
    {
        Name = "Summoned Succubus"; ApplyAppearance(); CantWalk = true; ControlSlots = 0;
        AIObject?.AITimer.Stop(); SetStr(0); SetDex(0); SetInt(0); SetHits(127); SetDamage(0, 0);
    }
    private void ApplyAppearance()
    {
        var appearance = WarlockDemonAppearance.For(CombatAbility.SummonTainted);
        Body = appearance.Body;
        BaseSoundID = appearance.Sound;
        if (Name == "Summoned Tainted") { Name = "Summoned Succubus"; }
    }
    public override TimeSpan BeginMelee(Mobile target) => TimeSpan.FromSeconds(1);
    public override void OnThink() { AIObject?.AITimer.Stop(); Combatant = null; FocusMob = null; Warmode = false; }
    public override void SuspendActions() { TaintedFireBallCasting.Cancel(this); base.SuspendActions(); WarlockGoatmanWorld.Suspend(this); }
    internal override void InterruptForRecovery(){base.InterruptForRecovery();TaintedFireBallCasting.Cancel(this);WarlockGoatmanWorld.Interrupt(this);}
    public override void OnAfterDelete() { TaintedResistFire.Forget(this); WarlockGoatmanWorld.Forget(this); TaintedFireBallCasting.ReleaseClock(this); NpcEquipmentRandom.Forget(this); DeathMarkWorld.Remove(this); base.OnAfterDelete(); }
    internal static void Validate(TaintedBodyState state)
    {
        try
        {
            if (state?.Snapshot?.Birth?.Suppliers is not { PhysicalSunder: 0, FireSunder: 0 }
                || !((Serial)state.Owner).IsMobile || !Enum.IsDefined(state.Difficulty) || state.Snapshot.Birth.Difficulty != state.Difficulty
                || state.NextRecoveryUtc.Kind != DateTimeKind.Utc || state.NextRecoveryUtc > DateTime.MaxValue.AddMilliseconds(-40)
                || state.Profile != "prepared-tainted-life-owner-v1" || TaintedPrepared.Rescale(state.Snapshot, state.Difficulty) != state.Snapshot)
            { throw new InvalidDataException("Invalid prepared Tainted life/owner state"); }
            EngorgeEffects.Validate(state.Engorge,state.Owner);
            if(state.LearnedCast&&state.Controller==null){throw new InvalidDataException("Learned Tainted needs its native host");}
            if(state.Controller is{} host)
            {
                SourceFrameTimeline.Validate(host.Clock);
                if(host.Profile!="native-tainted-host-v1"){throw new InvalidDataException("Unknown Tainted native host profile");}
            }
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or OverflowException)
        { throw new InvalidDataException("Unsupported prepared Tainted snapshot", e); }
    }
    internal void RestorePrepared(TaintedBodyState state)
    { Validate(state); string json = JsonSerializer.Serialize(state); _prepared = state; _saved = json; }
    internal static WarlockTaintedBody CreatePrepared(PlayerMobile owner, Point3D point, DateTime at, GenericPetBirthBinding startup=null)
    {
        if (at.Kind != DateTimeKind.Utc || at > DateTime.MaxValue.AddMilliseconds(-40) || owner?.Map == null
            || owner.Map == Map.Internal || !owner.Map.CanSpawnMobile(point))
        { throw new ArgumentException("Tainted needs a legal world point and UTC clock"); }
        var capture = TaintedPrepared.Capture(owner);
        var state = new TaintedBodyState(owner.Serial.Value, capture, SummonDifficulties.For(owner), at.AddMilliseconds(40));
        Validate(state); var body = new WarlockTaintedBody();
        try
        {
            body.RestorePrepared(state); body.Initialize(owner, capture.Birth.Suppliers.Rank, 0); body.SetResistances();
            if (!body.SetControlMaster(owner)) { throw new InvalidOperationException("Tainted control master refused"); }
            SummonUpgradeSnapshots.Capture(owner,body,CombatAbility.SummonTainted,ClassCreation.Profiles.GetRank(owner.Serial,"warlock.summontainted"));
            BattleCommand.Track(body); PersistentMinions.Profiles.Track(body); body.MoveToWorld(point, owner.Map);
            body.AIObject?.AITimer.Stop(); SkillHealth.SetBalance256(body, body.MaximumLife256); TaintedResistFire.Select(body,at); startup?.RegisterNew(body); return body;
        }
        catch { DeathMarkWorld.Remove(body); body.Delete(); throw; }
    }
    internal CreatureResistances SourceResistances(MonsterDifficulty? difficulty = null)
    {
        var value = difficulty ?? SummonDifficulty;
        return new(checked(NecromancerSummons.Source(SourceMonsterId, "ResDm", value) + (Prepared?.Snapshot.Birth.Suppliers.PhysicalResistBonus ?? 0)),
            NecromancerSummons.Source(SourceMonsterId, "ResMa", value), NecromancerSummons.Source(SourceMonsterId, "ResFi", value),
            NecromancerSummons.Source(SourceMonsterId, "ResLi", value), NecromancerSummons.Source(SourceMonsterId, "ResCo", value), NecromancerSummons.Source(SourceMonsterId, "ResPo", value));
    }
    private void SetResistances()
    {
        var resistance = SourceResistances();
        SetResistance(ResistanceType.Physical, resistance.Physical ?? 0); SetResistance(ResistanceType.Fire, resistance.Fire ?? 0);
        SetResistance(ResistanceType.Cold, resistance.Cold ?? 0); SetResistance(ResistanceType.Energy, resistance.Lightning ?? 0);
        SetResistance(ResistanceType.Poison, resistance.Poison ?? 0);
    }
    internal override void RefreshDifficulty()
    {
        if (Prepared is { } state) { RestorePrepared(state with { Difficulty = SummonDifficulty, Snapshot = TaintedPrepared.Rescale(state.Snapshot, SummonDifficulty) }); }
        base.RefreshDifficulty(); SetResistances();
    }
    internal void AdvanceRecovery(DateTime at, bool actions)
    {
        if (at.Kind != DateTimeKind.Utc) { throw new ArgumentException("Tainted clock must be UTC"); }
        if (Prepared is { } state && WarlockDemonRecovery.Advance(this, state.Owner, state.NextRecoveryUtc, at, actions) is { } next)
        { RestorePrepared(Prepared with { NextRecoveryUtc = next }); }
    }
    [AfterDeserialization] private void AfterTaintedLoad()
    { AIObject?.AITimer.Stop(); _prepared = JsonSerializer.Deserialize<TaintedBodyState>(_saved); Validate(_prepared); ApplyAppearance(); TaintedResistFire.EnsureSelected(this,TimedEffects.Now); if(_prepared.Controller!=null){WarlockGoatmanWorld.Track(this);} }
}
