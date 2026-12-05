// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using ModernUO.Serialization;
using Server;
using Server.Engines.Spawners;
using Server.Mobiles;
using Server.Spells;

namespace Sanctuary;

[SerializationGenerator(0)]
public abstract partial class TokunoOutdoorSpawner : Spawner
{
    private protected TokunoOutdoorSpawner(string name, TokunoOutdoorRole[] roster)
        : base(1, TimeSpan.FromSeconds(75), TimeSpan.FromMinutes(2))
    {
        Name = name;
        HomeRange = 0;
        WalkingRange = 4;
        SpawnLocationIsHome = true;
        foreach (var role in roster)
            AddEntry(nameof(TokunoOutdoorEncounter), probability: role.Weight, dotimer: false, parameters: role.Profile.Id);
    }
}

[SerializationGenerator(0)]
public sealed partial class TokunoSpider : TokunoOutdoorSpawner
{
    [Constructible]
    public TokunoSpider() : base(nameof(TokunoSpider), TokunoOutdoorRoster.Spider) { }
}

[SerializationGenerator(0)]
public sealed partial class TokunoUndead : TokunoOutdoorSpawner
{
    [Constructible]
    public TokunoUndead() : base(nameof(TokunoUndead), TokunoOutdoorRoster.Undead) { }
}

[SerializationGenerator(0)]
public sealed partial class TokunoSwamp : TokunoOutdoorSpawner
{
    [Constructible]
    public TokunoSwamp() : base(nameof(TokunoSwamp), TokunoOutdoorRoster.Swamp) { }
}

[SerializationGenerator(0)]
public sealed partial class TokunoOutdoorEncounter : EncounterCreature
{
    private const int BoglingsPerLife = 10, BoglingsAtOnce = 5;

    [SerializableField(0)] private int _boglingsSpawned;
    [SerializableField(1)] private List<TokunoOutdoorEncounter> _boglings;

    private TokunoOutdoorRole Role => TokunoOutdoorRoster.Find(Dungeon.Id);
    internal Type NativeType => Role.NativeType;

    [Constructible]
    public TokunoOutdoorEncounter(string id) : this(id, Random.Shared) { }

    internal TokunoOutdoorEncounter(string id, Random random)
    {
        var profile = TokunoOutdoorRoster.Find(id)?.Profile ?? throw new ArgumentException("Unknown Tokuno outdoor role.", nameof(id));
        NpcUoAbilityBank.ValidateLoadout(profile.UoAbilities, profile.Id);
        Assign(profile, random.Next(profile.MinimumLevel, profile.MaximumLevel + 1), MonsterDifficulty.Nightmare,
            EncounterGrade.Ordinary, ChampionKind.SameLevel, [], EliteAura.None, null, random);

        if (id is TokunoOutdoorRoster.Slime or TokunoOutdoorRoster.BlightedSlime)
            Hue = Utility.RandomSlimeHue();
        else if (id == TokunoOutdoorRoster.VenomousFrog)
            Hue = Utility.RandomList(0x5AC, 0x5A3, 0x59A, 0x591, 0x588, 0x57F);
    }

    public override MonsterLevel Basis
    {
        get
        {
            var basis = base.Basis;
            if (Role is not { } role)
                return basis;

            var stats = role.AtLevel(basis.Level);
            return basis with
            {
                SourceBand = nameof(MonsterDifficulty.Nightmare), Reference = role.Profile.Reference,
                Life = new(stats.Life, stats.Life), Defense = new(stats.Defense, stats.Defense), Experience = stats.Experience,
                AttackRating = new(stats.Primary.Rating, stats.Primary.Rating), MinDamage = stats.Primary.Min, MaxDamage = stats.Primary.Max,
            };
        }
    }

    protected override CreatureAttack SecondaryAttack(CreatureAttack primary, int level, int damagePercent, int ratingPercent)
    {
        if (Role?.AtLevel(level).Secondary is not { Rating: > 0 } second)
            return primary;

        return primary with
        {
            MinDamage = second.Min * damagePercent / 100, MaxDamage = second.Max * damagePercent / 100,
            AttackRating = second.Rating * ratingPercent / 100,
        };
    }

    internal override int EncounterPlayers => 3;
    protected override bool BasisIncludesDifficulty => Role != null;
    protected override int[] AdjustResistances(int[] values) => Role != null
        ? TokunoSpawnLightning.AdjustOutdoor(values, Basis.Level) : values;
    protected override bool BusyWithSpecial => Dungeon.Id == TokunoOutdoorRoster.BoneMagi;
    protected override bool UsesBuiltInRangedAttack => false;
    public override bool BleedImmune => Role?.Traits.Undead == true;
    public override Poison PoisonImmune => null;
    public override OppositionGroup OppositionGroup => null;
    public override string CorpseName => Dungeon.Id is TokunoOutdoorRoster.BogThing or TokunoOutdoorRoster.Bogling
        ? "a plant corpse" : $"{Dungeon.Name} corpse";
    protected override CreatureTraits EncounterTraits(DungeonProfile profile) =>
        TokunoOutdoorRoster.Find(profile.Id)?.Traits ?? base.EncounterTraits(profile);

    public override int GetAttackSound() => Dungeon.Id == TokunoOutdoorRoster.RuneBeetle ? 0x4E6 : base.GetAttackSound();
    public override int GetIdleSound() => Dungeon.Id == TokunoOutdoorRoster.RuneBeetle ? 0x4E7 : base.GetIdleSound();
    public override int GetAngerSound() => Dungeon.Id == TokunoOutdoorRoster.RuneBeetle ? 0x4E8 : base.GetAngerSound();
    public override int GetHurtSound() => Dungeon.Id == TokunoOutdoorRoster.RuneBeetle ? 0x4E9 : base.GetHurtSound();
    public override int GetDeathSound() => Dungeon.Id switch
    {
        TokunoOutdoorRoster.FleshBeast => 1218,
        TokunoOutdoorRoster.RuneBeetle => 0x4E5,
        _ => base.GetDeathSound(),
    };

    internal bool UsesInnateStance(NpcUoEffect effect) => (Dungeon.Id, effect) is
        (TokunoOutdoorRoster.PoisonousCorpse, NpcUoEffect.Evasion) or (TokunoOutdoorRoster.BogThing, NpcUoEffect.Confidence);

    private bool CanReactToHit(Mobile attacker) => !Deleted && Alive && !Controlled && !Summoned && Map is { } map && map != Map.Internal
        && attacker is { Alive: true, Deleted: false } && attacker.Map == map && IsEnemyIgnoringLeash(attacker) && CanBeHarmful(attacker, false);

    internal void RetaliateWithPoison(Mobile attacker)
    {
        if (Dungeon.Id == TokunoOutdoorRoster.PoisonousCorpse && CanReactToHit(attacker))
            attacker.ApplyPoison(this, Poison.Greater);
    }

    public override void OnDamage(int amount, Mobile from, bool willKill)
    {
        base.OnDamage(amount, from, willKill);
        if (!willKill && amount > 0 && amount < Hits && Dungeon.Id == TokunoOutdoorRoster.BogThing)
            TrySpawnBogling(from, Random.Shared);
    }

    internal bool TrySpawnBogling(Mobile attacker, Random random)
    {
        if (Dungeon.Id != TokunoOutdoorRoster.BogThing || BoglingsSpawned >= BoglingsPerLife
            || !CanReactToHit(attacker) || !ReviveNativeActivation.SupportAllowed(this))
            return false;

        _boglings?.RemoveAll(bogling => bogling is not { Alive: true, Deleted: false });
        if (_boglings?.Count >= BoglingsAtOnce || random.Next(10) != 0
            || !PersistentMinions.FindPosition(Map, Location, point => InLOS(point) && !IsRefuge(point)
                && !SpellHelper.IsTown(point, this), out var spot))
            return false;

        var bogling = new TokunoOutdoorEncounter(TokunoOutdoorRoster.Bogling)
        {
            Team = Team, Home = HomeMap == Map ? Home : Location, HomeMap = Map, RangeHome = Math.Max(RangeHome, 4),
        };
        bogling.MoveToWorld(spot, Map);
        bogling.Combatant = attacker;
        (_boglings ??= []).Add(bogling);
        BoglingsSpawned++;
        return true;
    }

    public override void OnDelete()
    {
        if (_boglings != null)
            foreach (var bogling in _boglings)
                if (bogling is { Deleted: false })
                    bogling.Delete();
        base.OnDelete();
    }
}
