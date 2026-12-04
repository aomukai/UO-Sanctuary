// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

public enum SolenRole
{
    RedWorker, RedWarrior, BlackWorker, BlackWarrior, Beetle, GiantSpider,
    RedInfiltrator, BlackInfiltrator, DreadSpider, AntLion,
    RedQueen, BlackQueen, RedInfiltratorQueen, BlackInfiltratorQueen,
    Widow, Spiderling
}

[SerializationGenerator(0)]
public partial class SolenEncounter : EncounterCreature
{
    private static readonly DungeonProfile[] _profiles =
    [
        Species(SolenRole.RedWorker, "a red solen worker", 40, 42, 781, 959),
        Species(SolenRole.RedWarrior, "a red solen warrior", 41, 43, 782, 959),
        Species(SolenRole.BlackWorker, "a black solen worker", 42, 44, 805, 959),
        Species(SolenRole.BlackWarrior, "a black solen warrior", 43, 45, 806, 959),
        Species(SolenRole.Beetle, "a giant beetle", 43, 45, 0x317, 0x21D),
        Species(SolenRole.GiantSpider, "a giant spider", 43, 45, 28, 0x388),
        Species(SolenRole.RedInfiltrator, "a red solen infiltrator warrior", 44, 46, 782, 959),
        Species(SolenRole.BlackInfiltrator, "a black solen infiltrator warrior", 45, 47, 806, 959),
        Species(SolenRole.DreadSpider, "a dread spider", 47, 49, 11, 1170),
        Species(SolenRole.AntLion, "an ant lion", 46, 48, 787, 1006),
        Species(SolenRole.RedQueen, "a red solen queen", 50, 50, 783, 959),
        Species(SolenRole.BlackQueen, "a black solen queen", 50, 50, 807, 959),
        Species(SolenRole.RedInfiltratorQueen, "a red solen infiltrator queen", 50, 50, 783, 959),
        Species(SolenRole.BlackInfiltratorQueen, "a black solen infiltrator queen", 50, 50, 807, 959),
        Species(SolenRole.Widow, "a giant black widow", 50, 50, 0x9D, 0x388),
        Species(SolenRole.Spiderling, "a spiderling", 20, 20, 11, 1170)
    ];

    [SerializableField(0, setter: "private")] private SolenRole _role;
    [SerializableField(1, setter: "private")] private SolenQueenSite _site;
    [SerializableField(2, setter: "private")] private SolenEncounter _broodMother;
    [SerializableField(3, setter: "private")] private int _workersSummoned;
    [SerializableField(4, setter: "private")] private DateTime _nextWorker;
    [SerializableField(5, setter: "private")] private List<SolenEncounter> _brood = [];
    [SerializableField(6, setter: "private")] private bool _resettingBrood;

    private const int WorkerLimit = 5;
    private static readonly (int X, int Y)[] _workerOffsets =
        [(-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (1, 1), (-1, 1), (1, -1)];
    private TimerExecutionToken _special;
    private long _nextSpecial = Core.TickCount;
    internal bool IsSolenQueen => Role is >= SolenRole.RedQueen and <= SolenRole.BlackInfiltratorQueen;
    private bool UsesPoisonDagger => Role is SolenRole.DreadSpider or SolenRole.Widow;
    private bool Black => Role is SolenRole.BlackWorker or SolenRole.BlackWarrior or SolenRole.BlackInfiltrator
        or SolenRole.BlackQueen or SolenRole.BlackInfiltratorQueen;
    internal bool DropsChitin => Role is not (SolenRole.Beetle or SolenRole.AntLion or SolenRole.Spiderling) && _broodMother == null;
    public override bool DeleteCorpseOnDeath => _broodMother != null;
    public override bool BleedImmune => false;
    public override Poison PoisonImmune => null;
    public override OppositionGroup OppositionGroup => null;
    public override string CorpseName => $"{Dungeon.Name} corpse";
    internal override int HomeLeashRadius => Role == SolenRole.Beetle ? base.HomeLeashRadius : Leader ? 14 : 10;
    public override int ChaseLeashRange => Role == SolenRole.Beetle && !Controlled && !Summoned
        ? HomeLeashRadius : base.ChaseLeashRange;
    protected override bool BusyWithSpecial => _special.Running;
    protected override int EncounterLevel(int baseLevel) => baseLevel;

    private static DungeonProfile Species(SolenRole role, string name, int min, int max, int body, int sound) =>
        new($"solen-{role}", role.ToString(), name, MonsterArchetype.Melee, "Solen Hive", min, max, body, sound,
            new(0, 0, 0, 0, 0, 0));

    internal static DungeonProfile FindSpecies(string id) => id?.StartsWith("solen-", StringComparison.Ordinal) == true
        && Enum.TryParse(id.AsSpan(6), out SolenRole role) && Enum.IsDefined(role) ? _profiles[(int)role] : null;

    [Constructible]
    public SolenEncounter(string role) : this(ParseSpawnRole(role)) { }

    private static SolenRole ParseSpawnRole(string role) => Enum.TryParse(role, true, out SolenRole result)
        && Enum.IsDefined(result) && (result < SolenRole.RedQueen || result == SolenRole.Spiderling) ? result
        : throw new ArgumentException("Unknown ordinary Solen Hive creature.", nameof(role));

    internal SolenEncounter(SolenRole role, SolenQueenSite site = null, string name = null, SolenEncounter broodMother = null)
    {
        _role = role;
        _site = site;
        _broodMother = broodMother;
        var profile = _profiles[(int)role];
        int level = Utility.RandomMinMax(profile.MinimumLevel, profile.MaximumLevel);
        var grade = IsSolenQueen || role == SolenRole.Widow ? EncounterGrade.Unique
            : broodMother != null ? EncounterGrade.Minion : EncounterGrade.Ordinary;
        Assign(profile, level, MonsterDifficulty.Normal, grade, ChampionKind.SameLevel,
            [], role == SolenRole.AntLion ? EliteAura.Might : EliteAura.None, name, Random.Shared);
        FightMode = role == SolenRole.Beetle ? FightMode.Aggressor : FightMode.Closest;
        RangePerception = 7;
        NoKillAwards = broodMother != null;
        Hue = Black ? 0x453 : 0;
    }

    protected override CreatureTraits EncounterTraits(DungeonProfile dungeon) =>
        new(dungeon.Family, false, false, Leader, false, !DeleteCorpseOnDeath, 1, 0, 100, Leader ? 50 : 100, 0);

    public override void OnAfterSpawn()
    {
        base.OnAfterSpawn();
        if (Black && Grade != EncounterGrade.Champion)
            Hue = 0x453;
    }

    public override void SendAppearanceTo(NetState state)
    {
        base.SendAppearanceTo(state);
        if (Role == SolenRole.Spiderling)
            SkeletonAppearancePackets.Send(state, Serial, SkeletonAppearance.Spiderling);
    }

    internal override bool IsEnemyIgnoringLeash(Mobile mobile) =>
        base.IsEnemyIgnoringLeash(mobile) && (Role != SolenRole.Beetle || FightMode == FightMode.Closest || mobile == Combatant
            || Aggressors.Exists(entry => entry.Attacker == mobile));

    public override void OnThink()
    {
        base.OnThink();
        if (IsSolenQueen && ReturningHome)
        {
            ResetBrood();
            ResettingBrood = true;
            return;
        }
        if (ResettingBrood && Map == HomeMap && InRange(Home, 1))
        {
            SkillHealth.Clear(this);
            Hits = HitsMax;
            ResettingBrood = false;
        }

        var target = Combatant;
        if (!EliteCombat.Enemy(this, target, 7) || !EliteCombat.CanAct(this)
            || !NamedControl.SpecialAllowed(this) || CreatureHitRecovery.Remaining(this) > 0)
            return;

        if (IsSolenQueen)
            SummonWorker(target, Core.Now);

        long now = Core.TickCount;
        if (now < _nextSpecial || !ActionReady || _special.Running)
            return;

        switch (Role)
        {
            case SolenRole.RedWarrior or SolenRole.RedInfiltrator when InRange(target, 1):
                BeginZeal(target, now);
                break;
            case SolenRole.BlackWarrior or SolenRole.BlackInfiltrator when InRange(target, 2):
                BeginWhirlwind(target, now);
                break;
            case SolenRole.Beetle or SolenRole.AntLion or SolenRole.DreadSpider or SolenRole.Widow when InRange(target, 1):
                BeginSpecialStrike(target, now);
                break;
            case SolenRole.GiantSpider:
                BeginWeb(target, now);
                break;
            case >= SolenRole.RedQueen and <= SolenRole.BlackInfiltratorQueen:
                _nextSpecial = now + 14000;
                StartAction(target);
                SigilLethargy.CastEncounter(this, target.Location, SpellEffects(CombatAbility.SigilLethargy));
                break;
        }
    }

    private bool CanResolve(Mobile target, Map map, Point3D origin, int range) =>
        Map == map && Location == origin && EliteCombat.CanAct(this) && !ReturningHome
        && NamedControl.SpecialAllowed(this) && CreatureHitRecovery.Remaining(this) == 0
        && EliteCombat.Enemy(this, target, range);

    private void BeginZeal(Mobile target, long now)
    {
        _nextSpecial = now + 8500;
        var map = Map;
        var origin = Location;
        StartAction(target);
        PlaySound(0x23B);
        int strikes = Math.Clamp((int)SpellEffects(CombatAbility.Zeal).Eval("calc1"), 2, 5);
        Timer.StartTimer(TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(270), strikes, () =>
        {
            if (!CanResolve(target, map, origin, 1))
            {
                _special.Cancel();
                return;
            }
            Direction = GetDirectionTo(target);
            Animate(4, 5, 1, true, false, 0);
            Strike(target, 0.55);
        }, out _special);
    }

    private void BeginWhirlwind(Mobile target, long now)
    {
        _nextSpecial = now + 9000;
        var map = Map;
        var origin = Location;
        StartAction(target);
        var hit = new HashSet<Serial>();
        Animate(13, 4, 1, true, false, 0);
        Timer.StartTimer(TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(160), 4, () =>
        {
            if (Map != map || Location != origin || !EliteCombat.CanAct(this) || ReturningHome
                || !NamedControl.SpecialAllowed(this) || CreatureHitRecovery.Remaining(this) != 0)
            {
                _special.Cancel();
                return;
            }

            Direction = (Direction)(((int)Direction + 2) & 7);
            Animate(13, 4, 1, true, false, 0);
            // A hit can kill or move a mobile out of the sector being enumerated.
            foreach (var enemy in SkillCombat.NearbySnapshot<Mobile>(map, origin, 1))
                if (EliteCombat.Enemy(this, enemy, 1) && hit.Add(enemy.Serial))
                    Strike(enemy, 1.15);
        }, out _special);
    }

    private void BeginSpecialStrike(Mobile target, long now)
    {
        _nextSpecial = now + 8000;
        var map = Map;
        var origin = Location;
        StartAction(target);
        Direction = GetDirectionTo(target);
        Animate(5, 5, 1, true, false, 0);
        Timer.StartTimer(TimeSpan.FromMilliseconds(400), () =>
        {
            if (!CanResolve(target, map, origin, 1))
                return;
            bool smite = Role == SolenRole.AntLion;
            if (!Strike(target, 1.1, smite) || !target.Alive)
                return;
            if (UsesPoisonDagger)
            {
                var poison = PoisonDaggerPackets.Skill(SpellEffects(CombatAbility.PoisonDagger), 0, Utility.Random);
                TimedEffects.PoisonFrames(this, target, poison.Rate256, poison.Frames, TimedEffects.Now);
                Effects.SendLocationEffect(target.Location, map, SpellEffectGraphics.PoisonDaggerContact, 6);
                Effects.PlaySound(target.Location, map, SpellEffectSounds.PoisonDaggerContact);
            }
            else
            {
                if (smite)
                    CombatStuns.ApplyEncounter(target, (int)SpellEffects(CombatAbility.Smite).Eval("calc2"));
                WrongCombat.Knockback(this, target);
            }
        }, out _special);
    }

    private bool Strike(Mobile target, double damageFactor, bool guaranteed = false)
    {
        using var contact = PaladinThorns.Attempt(this, target, false);
        if (!guaranteed && ClassStats.CheckHit(this, target, 0) != true)
            return false;
        int before = SkillHealth.Balance256(target);
        Deal(target, (int)(Utility.RandomMinMax(Basis.MinDamage, Basis.MaxDamage) * damageFactor), false);
        return SkillHealth.Balance256(target) < before;
    }

    private void BeginWeb(Mobile target, long now)
    {
        _nextSpecial = now + 30000;
        var map = Map;
        var origin = Location;
        StartAction(target);
        Direction = GetDirectionTo(target);
        Animate(4, 5, 1, true, false, 0);
        FixedEffect(0x376A, 10, 8);
        Timer.StartTimer(TimeSpan.FromMilliseconds(650), () =>
        {
            if (!CanResolve(target, map, origin, 7))
                return;
            MovingEffect(target, 0x10D3, 8, 0, false, false);
            Timer.StartTimer(TimeSpan.FromMilliseconds(320), () =>
            {
                if (Map == map && !ReturningHome && EliteCombat.Enemy(this, target, 9))
                    ShameCombat.Root(target);
            }, out _special);
        }, out _special);
    }

    protected override void Deal(Mobile target, int damage, bool fire)
    {
        int before = SkillHealth.Balance256(target);
        base.Deal(target, damage, fire);
        if (fire || SkillHealth.Balance256(target) >= before || !target.Alive || Deleted || !Alive)
            return;

        ApplyMeleeEffects(target, Random.Shared);
    }

    internal void ApplyMeleeEffects(Mobile target, Random random)
    {
        if (Role == SolenRole.Spiderling)
        {
            target.ApplyPoison(this, Poison.Regular);
            if (random.Next(100) < 10)
                target.Paralyze(TimeSpan.FromSeconds(3));
        }
        else if (Role == SolenRole.GiantSpider && random.Next(100) < 20)
            target.ApplyPoison(this, Poison.Regular);
        else if (UsesPoisonDagger)
        {
            if (random.Next(100) < 5)
                PoisonBurst(nova: true);
            if (Role == SolenRole.Widow && random.Next(100) < 25)
                TimedEffects.Bleed(this, target, NamedCombat.OpenWoundsDamage(Basis.Level, target, ranged: false), TimedEffects.Now);
        }
    }

    internal static void OnDirectHit(SkillDamageContact hit)
    {
        if (hit.Target is SolenEncounter { UsesPoisonDagger: true } spider
            && hit.Damage256 > 0 && hit.Source != spider
            && EliteCombat.CanAct(spider) && NamedControl.SpecialAllowed(spider)
            && EliteCombat.Enemy(spider, hit.Source, 18) && Utility.Random(100) < 5)
        {
            Timer.StartTimer(TimeSpan.Zero, () =>
            {
                if (EliteCombat.CanAct(spider) && !spider.ReturningHome && NamedControl.SpecialAllowed(spider))
                    spider.PoisonBurst(nova: false);
            });
        }
    }

    private void PoisonBurst(bool nova)
    {
        var map = Map;
        var point = Location;
        int radius = nova ? 4 : 2;
        var values = SpellEffects(nova ? CombatAbility.PoisonNova : CombatAbility.PoisonExplosion);
        NecromancerPoisonVisuals.Release(map, point, nova);
        foreach (var enemy in map.GetMobilesInRange<Mobile>(point, radius))
        {
            if (!EliteCombat.Enemy(this, enemy, radius))
                continue;
            int rate = Utility.RandomMinMax(values.Damage256(false), values.Damage256(true));
            if (TimedEffects.PoisonFrames(this, enemy, rate, values.DurationFrames, TimedEffects.Now))
                NecromancerPoisonVisuals.PoisonContact(this, enemy);
        }
    }

    internal void SummonWorker(Mobile target, DateTime now)
    {
        if (!IsSolenQueen || WorkersSummoned >= WorkerLimit)
            return;
        if (NextWorker == default)
        {
            NextWorker = now.AddSeconds(10);
            return;
        }
        if (now < NextWorker)
            return;

        NextWorker = now.AddSeconds(10);
        foreach (var (x, y) in _workerOffsets)
        {
            if (!Map.CanSpawnMobile(X + x, Y + y, Z - 2, Z + 2, false, false, out int spawnZ))
                continue;
            var point = new Point3D(X + x, Y + y, spawnZ);
            if (!Utility.InRange(Home, point, HomeLeashRadius)
                || !EncounterProfiles.ClearSight(Map, Location, point))
                continue;

            var worker = new SolenEncounter(Black ? SolenRole.BlackWorker : SolenRole.RedWorker, broodMother: this)
                { Home = Home, HomeMap = Map, RangeHome = 4 };
            worker.MoveToWorld(point, Map);
            worker.OnAfterSpawn();
            worker.Combatant = target;
            _brood.Add(worker);
            WorkersSummoned++;
            this.MarkDirty();
            return;
        }
    }

    private void ResetBrood()
    {
        if (NextWorker == default && _brood.Count == 0)
            return;
        foreach (var worker in _brood)
            worker?.Delete();
        _brood.Clear();
        WorkersSummoned = 0;
        NextWorker = default;
        this.MarkDirty();
    }

    internal override void StopCombatActions()
    {
        _special.Cancel();
        base.StopCombatActions();
    }

    public override void OnDeath(Container corpse)
    {
        ResetBrood();
        _site?.BossDied(this);
        base.OnDeath(corpse);
    }

    public override void OnDelete()
    {
        ResetBrood();
        base.OnDelete();
    }
}
