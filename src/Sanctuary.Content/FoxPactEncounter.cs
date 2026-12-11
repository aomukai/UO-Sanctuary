// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using ModernUO.Serialization;
using Server;
using Server.Engines.Spawners;
using Server.Items;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

[SerializationGenerator(0)]
public sealed partial class DojoLastLantern : Spawner
{
    [Constructible]
    public DojoLastLantern() : base(1, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(20))
    {
        Name = nameof(DojoLastLantern);
        HomeRange = 0;
        WalkingRange = 5;
        SpawnLocationIsHome = true;
        AddEntry(nameof(FoxPactEncounter), parameters: FoxPactEncounter.Lantern);
    }
}

[SerializationGenerator(0)]
public sealed partial class BloodIncubus : Spawner
{
    [Constructible]
    public BloodIncubus() : base(1, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(20))
    {
        Name = nameof(BloodIncubus);
        HomeRange = 0;
        WalkingRange = 5;
        SpawnLocationIsHome = true;
        AddEntry(nameof(FoxPactEncounter), parameters: FoxPactEncounter.Incubus);
    }
}

[SerializationGenerator(0)]
public sealed partial class FoxPactEncounter : EncounterCreature
{
    internal const string Lantern = "dojo-last-lantern", Incubus = "blood-vareth",
        HumanAttendant = "blood-human-attendant", ElfAttendant = "blood-elf-attendant";
    private static readonly DungeonProfile[] Species =
    [
        new(Lantern, "Fan Dancer", "the Last Lantern", MonsterArchetype.Melee, "corruptrogue1", 90, 90, 247, 0x372, new(25, 20, 25, 100, 25, 25))
            { UoAbilities = [new("Mirror Image"), new("Focus Attack")] },
        new(Incubus, "Incubus", "Vareth", MonsterArchetype.Melee, "megademon3", 95, 95, 400, -1, new(25, 20, 25, 25, 25, 100)),
        new(HumanAttendant, "Attendant", "a sworn attendant", MonsterArchetype.Melee, "corruptrogue1", 75, 75, 401, -1, new(0, 0, 0, 0, 0, 100)),
        new(ElfAttendant, "Attendant", "a sworn attendant", MonsterArchetype.Melee, "corruptrogue1", 75, 75, 606, -1, new(0, 0, 0, 0, 0, 100))
    ];
    internal static DungeonProfile FindSpecies(string id) => Array.Find(Species, p => p.Id == id);

    [SerializableField(0)] private int _secondImmunity;
    [SerializableField(1)] private int _wavesDue;
    [SerializableField(2)] private int _arrived;
    [SerializableField(3)] private DateTime _callDue;
    [SerializableField(4)] private DateTime _nextCharm;
    [SerializableField(5)] private List<FoxPactEncounter> _attendants = new();

    public new static void Configure() => EventSink.ServerStarted += () =>
    {
        PactDungeonPassage.Install();
        ZentoSuccession.Install();
        EnsureSpawner<DojoLookoutPost>(Map.Malas, ZentoSuccession.Lookout);
        CitadelEmptySeat.MoveGardenEncounter();
        EnsureSpawner<CitadelEmptySeat>(Map.Malas, CitadelEmptySeat.Arena);
        EnsureSpawner<DojoLastLantern>(Map.Malas, new(110, 649, -1));
        EnsureSpawner<BloodIncubus>(Map.Ilshenar, new(2113, 1017, -30));
    };

    private static void EnsureSpawner<T>(Map map, Point3D site) where T : Spawner, new()
    {
        if (World.Items.Values.OfType<T>().Any(s => s.Map == map)) return;
        var spawner = new T();
        spawner.MoveToWorld(site, map);
        spawner.Running = true;
        spawner.Spawn();
    }

    [Constructible]
    public FoxPactEncounter(string id)
    {
        var profile = FindSpecies(id) ?? throw new ArgumentException("Unknown pact encounter.", nameof(id));
        bool boss = id is Incubus or Lantern;
        // Resistances use physical, magic, fire, lightning, cold, poison. The five facet elements exclude magic.
        int[] otherElements = id == Lantern ? [0, 2, 4, 5] : [0, 2, 3, 4];
        SecondImmunity = otherElements[Utility.Random(otherElements.Length)];
        Assign(profile, profile.MinimumLevel, MonsterDifficulty.Hell, boss ? EncounterGrade.SuperUnique : EncounterGrade.Ordinary,
            ChampionKind.SameLevel, [], EliteAura.None, null, Random.Shared);
        Female = id != Incubus;
        Race = id == ElfAttendant ? Race.Elf : Race.Human;
        Body = profile.Body;
        Hue = Race.RandomSkinHue();
        HairItemID = Race.RandomHair(Female);
        HairHue = Race.RandomHairHue();
        if (id == Incubus)
        {
            HairItemID = 0x203C;
            HairHue = 0x455;
            AddItem(new BoneArms { Movable = false });
            AddItem(new BoneLegs { Movable = false });
            AddItem(new Necklace { Movable = false });
            AddItem(new VarethWhip());
        }
        else if (id == Lantern)
        {
            Hue = 0;
            HairItemID = 0;
            AddItem(new Tessen { Movable = false });
        }
    }

    protected override byte MeleeAnimation => Dungeon.Id == Lantern ? (byte)4 : Dungeon.Id == Incubus ? (byte)9 : (byte)10;
    public override bool AlwaysMurderer => true;

    protected override int EncounterLevel(int baseLevel) => baseLevel;

    protected override int[] AdjustResistances(int[] values)
    {
        if (Leader) values[SecondImmunity] = 100;
        return values;
    }

    protected override CreatureTraits EncounterTraits(DungeonProfile profile) => new(profile.Family, Undead: false,
        Demon: profile.Id == Incubus, Boss: Leader, Revivable: false, LeavesCorpse: true, Size: profile.Id == Incubus ? 2 : 1,
        DrainEffectiveness: 100, ChillEffectiveness: -50);

    public override void SendAppearanceTo(NetState state)
    {
        if (Dungeon.Id == Incubus) SkeletonAppearancePackets.Send(state, Serial, SkeletonAppearance.BloodIncubus);
        else base.SendAppearanceTo(state);
    }

    public override void OnHitsChange(int oldValue)
    {
        base.OnHitsChange(oldValue);
        if (Hits >= oldValue || Hits <= 0 || Map == null || Map == Map.Internal || Dungeon.Id != Incubus || Controlled || Summoned) return;
        int reached = Hits * 4L <= HitsMax ? 3 : Hits * 2L <= HitsMax ? 2 : Hits * 4L <= HitsMax * 3L ? 1 : 0;
        if (reached <= WavesDue) return;
        WavesDue = reached;
        if (CallDue == default) CallWave();
    }

    private void CallWave()
    {
        Say((Arrived / 5) switch
        {
            0 => "My loves! Come down and greet our guests!",
            1 => "Who still wears my seal? Come stand beside me!",
            _ => "All who swore to me, come now!"
        });
        CallDue = Core.Now.AddSeconds(1.5);
    }

    private void AdmitWave()
    {
        int limit = (Arrived / 5 + 1) * 5;
        while (Arrived < limit && PersistentMinions.FindPosition(Map, Location, InLOS, out var spot))
        {
            var attendant = new FoxPactEncounter(Arrived % 2 == 0 ? HumanAttendant : ElfAttendant)
            {
                GroupLeader = Serial.Value, Team = Team, Home = Home, RangeHome = RangeHome
            };
            attendant.MoveToWorld(spot, Map);
            attendant.Combatant = Combatant;
            _attendants.Add(attendant);
            Arrived++;
        }
        if (Arrived == limit && Arrived < WavesDue * 5) CallWave();
        else CallDue = Arrived == WavesDue * 5 ? default : Core.Now.AddSeconds(1);
    }

    public override void OnThink()
    {
        base.OnThink();
        if (Dungeon.Id == Lantern) ThinkBlades();
        if (Dungeon.Id != Incubus || !Alive || Deleted || Controlled || Summoned || Map == null || Map == Map.Internal) return;
        if (CallDue != default && Core.Now >= CallDue) AdmitWave();
        if (Combatant is not { Alive: true } foe) return;
        var owner = foe as PlayerMobile ?? (foe as BaseCreature)?.GetMaster() as PlayerMobile;
        if (owner == null) return;
        RedMoon.EncounterScene(owner, this, false);
        if (!EliteCombat.CanAct(this) || ReturningHome || CreatureHitRecovery.Remaining(this) != 0) return;
        if (NextCharm == default) NextCharm = Core.Now.AddSeconds(4);
        if (Core.Now >= NextCharm) NextCharm = Core.Now.AddSeconds(CharmFollower(owner) ? 25 : 2);
    }

    internal bool CharmFollower(PlayerMobile owner)
    {
        BaseCreature chosen = null;
        int seen = 0;
        foreach (var mobile in Map.GetMobilesInRange(Location, 12))
            if (mobile is BaseCreature { Alive: true, IsDeadPet: false, Blessed: false, Hidden: false } pet
                && (pet.Controlled || pet.Summoned) && pet.GetMaster() == owner && pet.CanBeDamaged() && CanBeHarmful(pet, false)
                && InLOS(pet) && Utility.Random(++seen) == 0)
                chosen = pet;
        if (chosen == null || !CombatStuns.ApplyPreparedDuration(chosen, 250, TimedEffects.Now)) return false;
        chosen.Combatant = null;
        chosen.AIObject?.ClearMoveIntent();
        chosen.PublicOverheadMessage(MessageType.Emote, 0x26, false, $"*{chosen.Name} stops fighting and gazes adoringly at Vareth.*");
        return true;
    }

    public override void OnDeath(Container corpse)
    {
        if (Leader && !Controlled && !Summoned)
        {
            var player = ClassLoot.Killer(this);
            RedMoon.EncounterScene(player, this, true);
            if (Dungeon.Id == Lantern) ZentoSuccession.DefeatedLantern(player, this);
        }
        base.OnDeath(corpse);
    }

    public override void OnDelete()
    {
        if (_attendants != null)
            foreach (var follower in _attendants)
                if (follower is { Deleted: false }) follower.Delete();
        base.OnDelete();
    }
}

[SerializationGenerator(0)]
public sealed partial class VarethWhip : BaseBashing
{
    [Constructible]
    public VarethWhip() : base(0xA289)
    {
        Name = "Vareth’s barbed whip";
        Layer = Layer.OneHanded;
        Movable = false;
    }
}
