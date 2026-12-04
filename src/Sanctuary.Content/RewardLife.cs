// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Engines.Craft;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

// Consumers share this death-time entitlement; XP success is never an eligibility test.
public sealed record RewardLife(BaseCreature Creature, Corpse Corpse, PlayerMobile Player, int Level, int GoldFind, int MagicFind, MonsterDifficulty Difficulty = MonsterDifficulty.Normal)
{
    internal bool BowCarrier { get; init; }

    internal static bool EligibleCreature(BaseCreature creature) =>
        creature is { Deleted: false, Controlled: false, Summoned: false, IsAnimatedDead: false, NoKillAwards: false }
        and not BaseVendor and not GraveyardUndead { Raised: true }
        && !BritanniaWildlife.IsNeutralAnimal(creature);

    private static bool EligiblePlayer(PlayerMobile player) => player is { Deleted: false } && ClassCombat.Enabled(player);

    internal static bool KillRecoveryEligible(BaseCreature creature, PlayerMobile player) =>
        EligibleCreature(creature) && EligiblePlayer(player);

    public static bool Process(BaseCreature creature, Container container) => Process(creature, container, Random.Shared);
    internal static bool Process(BaseCreature creature, Container container, Random random)
    {
        if (creature is not { Deleted: false } || container is not Corpse corpse || corpse.Deleted
            || !corpse.OwnerWasBaseCreature || corpse.Owner != creature || corpse.SanctuaryNoRewards)
        {
            return false;
        }
        // Claim before cleanup or consumers. This saved flag also follows revivals.
        corpse.SanctuaryNoRewards = true;
        bool bowCarrier = QuiverEquipment.BowCarrier(creature, corpse);
        if (ClassLootHooks.SuppressDrops(creature))
        {
            using var items = Server.Collections.PooledRefList<Item>.Create();
            foreach (var item in corpse.Items) { items.Add(item); }
            foreach (var item in items)
            {
                if (creature is HavenEncounter { Dungeon.Id: HavenEncounter.Bogling }
                    && item is Log { Resource: CraftResource.RegularWood, Origin: ItemOrigin.Drop })
                {
                    continue;
                }
                // Approved Revive adaptation: captured droppable equipment
                // remains loot. Its separate effect payload never owns it.
                if (!TreasureHunts.FishingReward(item) && !ReviveBeforeDeath.PreserveLoot(creature,corpse,item)) { item.Delete(); }
            }
        }
        var player = EligibleCreature(creature) ? ClassLoot.Killer(creature) : null;
        if (!EligiblePlayer(player))
        {
            if (!creature.Controlled) { TreasureHunts.DiscardFishing(corpse); }
            return false;
        }
        if (creature is HavenEncounter { IsKrulg: true } && corpse.Map == Map.Trammel
            && NewHavenPopulation.MineArea.Contains(corpse.Location))
            Iolo.RecordKrulgDefeat(player, corpse);
        if (creature is CoveEncounter { OrcChief: true })
            CoveGateRune.Award(player);
        if (creature is WrongEncounter { Role: WrongRole.Glokurg } && corpse.Map == Map.Trammel)
            DungeonEntranceRunes.Award(player, DungeonEntranceRunes.Wrong, announceRepeat: false, announceMissingBook: false);
        if (creature is Ronin or RoninLowEncounter { IsRonin: true } or RoninHighEncounter { IsRonin: true })
            Fujimoto.RecogniseBodyguard(player, corpse, random);
        if (creature is NightwindVampire sleeper) NightwindStory.Defeated(player, sleeper, corpse);
        if (creature is YewVampire)
            YewVampire.LeaveKeepsakes(player, corpse);

        var life = new RewardLife(creature, corpse, player, CreatureProfiles.Level(creature), CreatureGold.GoldFind(player), GearDrops.MagicFind(player), MonsterVariants.Difficulty(creature))
        {
            BowCarrier = bowCarrier
        };
        if(CombatItemEvents.KillRecoveryAllowed(player,creature)){NamedCombat.Killed(player, creature);}
        corpse.SanctuaryRestInPeace |= CombatItemEvents.Allowed(player,creature) && creature.LastKiller == player && ClassGear.Bonus(player, "rip") > 0;
        ReturnedSkeleton.TryRaise(life, random);
        if (creature is not EncounterCreature && CreatureGold.Policy(creature.GetType(), life.Difficulty) is not { Eligible: true })
        { TreasureHunts.DiscardFishing(corpse); Fortification.Award(life, random); return false; }
        if (creature is TreasureMonster treasure && (treasure.TreasureTier < 4 || treasure.Grade is not (EncounterGrade.Unique or EncounterGrade.Champion or EncounterGrade.Minion))) { GearDrops.Award(life, random, treasure.SourceType); }
        else if (creature is EncounterCreature encounter) { EncounterTreasure.Award(life, encounter, random); }
        else { GearDrops.Award(life, random); }
        if (creature is EncounterCreature { Grade: EncounterGrade.Champion or EncounterGrade.Unique or EncounterGrade.SuperUnique } elite
            && !EncounterTreasure.HasDedicatedLoot(elite)
            && !corpse.Items.Any(item => ClassGear.State(item) != null))
        {
            EncounterTreasure.AwardRequiredGear(life, elite, random);
        }
        RegionalGambling.AwardTrophy(life, random);
        MouldRewards.Award(life, random);
        Fortification.Award(life, random);
        if (creature is SolenEncounter { IsSolenQueen: true } queen)
            SolenQueenLoot.Award(life, queen.Role, random);
        TreasureHunts.Award(life, random);
        ProfessionPowerScrolls.Award(life, random);
        return CreatureExperience.Award(life);
    }
}
