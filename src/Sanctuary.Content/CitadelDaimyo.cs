// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Engines.Spawners;
using ModernUO.Serialization;

namespace Sanctuary;

[SerializationGenerator(0)]
public sealed partial class CitadelEmptySeat : Spawner
{
    internal static readonly Point3D Arena = new(86, 1955, 0);

    internal static void MoveGardenEncounter()
    {
        var map = Map.Malas;
        var garden = new Point3D(80, 1875, 0);
        foreach (var seat in map.GetItemsAt<CitadelEmptySeat>(garden))
        {
            if (seat.Location != garden) continue;
            foreach (var lord in seat.Spawned.Keys.OfType<CitadelDaimyo>())
            {
                lord.Home = Arena;
                lord.HomeMap = map;
                lord.MoveToWorld(Arena, map);
                lord.UpdateArmour();
            }
            seat.MoveToWorld(Arena, map);
            return;
        }
    }

    [Constructible]
    public CitadelEmptySeat() : base(1, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(20))
    {
        Name = nameof(CitadelEmptySeat);
        HomeRange = 0;
        WalkingRange = 5;
        SpawnLocationIsHome = true;
        AddEntry(nameof(CitadelDaimyo));
    }
}

[SerializationGenerator(0)]
public sealed partial class CitadelDaimyo : EncounterCreature
{
    private const int ArmourHue = 0x538, TabiHue = 0x455;
    private const string Human = "iron-reed-daimyo", Daemon = "iron-reed-impostor";
    private static readonly NpcUoAbilityUse[] Bushido = [new("Lightning Strike"), new("Counter Attack"),
        new("Confidence"), new("Momentum Strike"), new("Honorable Execution")];
    private static readonly DungeonProfile Samurai = new(Human, "Samurai", "the Iron Reed daimyo", MonsterArchetype.Melee,
        "corruptrogue1", 90, 90, 400, -1, new(25, 20, 25, 100, 25, 25)) { UoAbilities = Bushido };
    private static readonly DungeonProfile Impostor = new(Daemon, "Daemon", "the Lord of the Empty Seat", MonsterArchetype.Melee,
        "megademon3", 90, 90, 9, 357, Samurai.Resistances) { UoAbilities = Bushido };
    internal static DungeonProfile FindSpecies(string id) => id == Human ? Samurai : id == Daemon ? Impostor : null;
    internal bool HumanForm => Dungeon.Id == Human;

    [SerializableField(0)] private int _secondImmunity;
    private DateTime _honorUntil, _nextRegen;

    [Constructible]
    public CitadelDaimyo()
    {
        int[] elements = [0, 2, 4, 5];
        SecondImmunity = elements[Utility.Random(elements.Length)];
        Assign(Samurai, 90, MonsterDifficulty.Hell, EncounterGrade.SuperUnique, ChampionKind.SameLevel, [], EliteAura.None, null, Random.Shared);
        Hue = Race.Human.RandomSkinHue();
        HairItemID = 0x203B;
        HairHue = 0x455;
        AddItem(new PlateDo { Hue = ArmourHue, Movable = false });
        AddItem(new PlateHaidate { Hue = ArmourHue, Movable = false });
        AddItem(new SamuraiTabi(TabiHue) { Movable = false });
        AddItem(new NoDachi { Layer = Layer.TwoHanded, Movable = false });
    }

    internal void UpdateArmour()
    {
        foreach (var item in Items)
            if (item is PlateDo or PlateHaidate && item.Hue == 0x489)
                item.Hue = ArmourHue;
        if (HumanForm && FindItemOnLayer(Layer.Shoes) == null)
            AddItem(new SamuraiTabi(TabiHue) { Movable = false });
    }

    protected override int EncounterLevel(int baseLevel) => baseLevel;
    protected override byte MeleeAnimation => HumanForm ? (byte)12 : (byte)4;
    public override bool AlwaysMurderer => true;
    protected override int[] AdjustResistances(int[] values)
    {
        if (Leader) values[SecondImmunity] = 100;
        return values;
    }
    protected override CreatureTraits EncounterTraits(DungeonProfile p) => new(p.Family, Undead: false, Demon: p.Id == Daemon,
        Boss: true, Revivable: false, LeavesCorpse: true, Size: p.Id == Daemon ? 3 : 1, DrainEffectiveness: 100, BlockChance: 0);

    public override NormalMonsterStats NormalStats
    {
        get
        {
            var stats = base.NormalStats;
            if (Core.Now >= _honorUntil) return stats;
            return stats with { Attack1 = stats.Attack1 with { Speed = stats.Attack1.Speed * (100 + Fujimoto.HonorHaste) / 100 },
                Attack2 = stats.Attack2 with { Speed = stats.Attack2.Speed * (100 + Fujimoto.HonorHaste) / 100 } };
        }
    }

    internal bool ExecuteWounded(Mobile target)
    {
        if (SkillHealth.Balance256(target) * 10L >= SkillHealth.Maximum256(target)) return false;
        SkillHealth.Execute(this, target);
        if (!target.Alive || target.Deleted)
        {
            _honorUntil = Core.Now.AddSeconds(Fujimoto.HonorSeconds);
            FixedEffect(0x373A, 1, 17);
        }
        return true;
    }

    public override void OnThink()
    {
        base.OnThink();
        if (Core.Now < _honorUntil && Core.Now >= _nextRegen)
        {
            _nextRegen = Core.Now.AddSeconds(1);
            SkillHealth.Heal(this, SkillHealth.Maximum256(this) / 100 * Fujimoto.HonorRegenPercent);
        }
    }

    public override void Damage(int amount, Mobile from = null, bool informMount = true, bool ignoreEvilOmen = false)
    {
        base.Damage(amount, from, informMount, ignoreEvilOmen);
        TryReveal();
    }

    internal void TryReveal()
    {
        if (HumanForm && !Deleted && SkillHealth.Balance256(this) * 2L <= SkillHealth.Maximum256(this)) RevealImpostor();
    }

    public override bool OnBeforeDeath()
    {
        if (!HumanForm) return base.OnBeforeDeath();
        RevealImpostor();
        return false;
    }

    private void RevealImpostor()
    {
        ChangeForm(Impostor, 90, EncounterGrade.SuperUnique);
        HairItemID = 0;
        FixedEffect(0x3728, 10, 18);
        PlaySound(Impostor.Sound);
        PublicOverheadMessage(MessageType.Emote, 0x26, false, "*The daimyo’s shadow unfurls wings. His wounds close as the human shape falls away.*");
    }

    public override void OnDeath(Container corpse)
    {
        if (!HumanForm && !Controlled && !Summoned) Fujimoto.DefeatedImpostor(ClassLoot.Killer(this), this);
        base.OnDeath(corpse);
    }
}
