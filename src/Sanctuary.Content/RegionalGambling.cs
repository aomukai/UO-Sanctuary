// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

internal enum BountyGearCategory { Armour, Weapons, Accessories }
internal enum BountyPayment { Trophies, Gold }

internal sealed record RegionalGambleShop(string Title, Type TrophyType, string Trophies,
    int GoldPerTrophy, int MinimumLevel, int MaximumLevel, Func<PlayerMobile, long> TurnIns,
    Func<PlayerMobile, int, long> RecordTurnIn,
    (string SpeakerId, string Line)? PoorDraw = null)
{
    internal bool Unlocked(PlayerMobile player) => TurnIns(player) >= RegionalGambling.UnlockCount;
    internal int GoldPrice(int trophies) => checked(trophies * GoldPerTrophy);
    internal int PriceLevel(int level) => Math.Clamp(level, MinimumLevel, MaximumLevel);

    internal readonly record struct Redemption(long Gold, long Total, bool NewlyUnlocked);

    internal Redemption? Redeem(PlayerMobile player)
    {
        var pack = player.Backpack;
        int count = pack.GetAmount(TrophyType);
        if (count <= 0 || !pack.ConsumeTotal(TrophyType, count))
            return null;

        long gold = (long)count * GoldPerTrophy;
        for (long left = gold; left > 0; left -= 60_000)
            pack.DropItem(new Gold((int)Math.Min(left, 60_000)));
        bool wasUnlocked = Unlocked(player);
        long total = RecordTurnIn(player, count);
        return new(gold, total, !wasUnlocked && total >= RegionalGambling.UnlockCount);
    }

    internal string CommentOnGamble(ConversationNpc speaker, GearRarity rarity, Random random)
    {
        if (PoorDraw is not { } comment || rarity is not (GearRarity.Normal or GearRarity.Magic) || random.Next(10) != 0)
            return null;

        AuthoredWriting.Bark(speaker, comment.SpeakerId + ".unfortunate_draw", comment.SpeakerId, comment.Line);
        return comment.Line;
    }

    internal (int Minimum, int Maximum) ItemLevels(int level)
    {
        int centre = Math.Clamp(level, MinimumLevel, MaximumLevel);
        return (Math.Max(MinimumLevel, centre - 5), Math.Min(MaximumLevel, centre + 4));
    }
}

internal static class RegionalGambling
{
    internal const int UnlockCount = 50;
    internal const int CoveGoldPerEar = 50;
    internal static readonly RegionalGambleShop Cove = new("Cove bounty exchange", typeof(OrcEar), "ears",
        CoveGoldPerEar, 5, 30, player => Gambling.Profiles.CoveTurnIns(player),
        (player, count) => Gambling.Profiles.RecordCoveTurnIn(player, count),
        ("jaana", "Ah, too bad. But don't worry, they can't hear you getting angry over what you bought for their ears."));
    internal static readonly RegionalGambleShop Destard = new("Destard bounty exchange", typeof(DaemonHorn), "horns",
        DestardBounty.GoldPerHorn, 30, 60, player => DestardBounty.For(player)?.Horns ?? 0,
        (player, count) => DestardBounty.Record(player, count).Horns);
    internal static readonly RegionalGambleShop Tokuno = new("Tokuno bounty exchange", typeof(TokunoFinger), "fingers",
        200, 60, 99, player => Gambling.Profiles.TokunoTurnIns(player),
        (player, count) => Gambling.Profiles.RecordTokunoTurnIn(player, count),
        ("shigemori", "An unfortunate draw. Still, those weren’t your fingers. You remain ahead."));

    internal static void AwardTrophy(RewardLife life, Random random)
    {
        switch (life.Creature)
        {
            case CoveEncounter { Orc: true } orc when orc.OrcChief || random.Next(2) == 0:
                life.Corpse.DropItem(new OrcEar());
                break;
            case DestardEncounter { DropsHorn: true }:
                life.Corpse.DropItem(new DaemonHorn());
                break;
            case Ronin or EliteNinja or RoninLowEncounter or RoninHighEncounter { IsRonin: true } or NinjaLowEncounter or NinjaHighEncounter:
                life.Corpse.DropItem(new TokunoFinger());
                break;
            case FanDancer
                or FanDancerEncounter { Dungeon.Id: FanDancerEncounter.Dancer }
                or FoxPactEncounter { Dungeon.Id: FoxPactEncounter.Lantern }
                when InTokunoBountyArea(life.Corpse) && random.Next(2) == 0:
                life.Corpse.DropItem(new TokunoFinger());
                break;
        }
    }

    private static bool InTokunoBountyArea(Corpse corpse)
    {
        if (corpse.Map == Map.Tokuno)
            return true;
        if (corpse.Map != Map.Malas)
            return false;
        var region = Region.Find(corpse.Location, corpse.Map);
        return region.IsPartOf("Yomotsu Mines") || region.IsPartOf("Fan Dancer's Dojo");
    }

    internal static readonly ScriptedDialogue.Reply ExchangeItems =
        new("Exchange for Items", 0, (player, speaker) => Open(player, (ConversationNpc)speaker),
            TextId: "bounty.exchange_items");

    internal static RegionalGambleShop For(ConversationNpc npc) => npc switch
    {
        MayorJaana => Cove,
        DestardQueen => Destard,
        Shigemori => Tokuno,
        _ => null
    };

    internal static bool CanUse(PlayerMobile player, ConversationNpc npc, RegionalGambleShop shop) =>
        shop != null && For(npc) == shop && shop.Unlocked(player) && ClassProfessions.Ready(player)
        && Gambling.Level(player) is >= 1 and <= 99 && npc is { Alive: true, Deleted: false }
        && player.Map == npc.Map && player.InRange(npc, PortraitProtocol.NpcInteractionRange)
        && npc.CanTalkTo(player) && player.CanSee(npc);

    internal static string LockedMessage(PlayerMobile player, RegionalGambleShop shop) =>
        $"The gear exchange opens after {UnlockCount} {shop.Trophies} have been turned in. So far, thou hast brought me {shop.TurnIns(player):N0}.";

    private static void Open(PlayerMobile player, ConversationNpc npc)
    {
        var shop = For(npc);
        if (shop == null || !ScriptedDialogue.CanTalk(player, npc))
            return;
        if (!shop.Unlocked(player))
        {
            ScriptedDialogue.Show(player, npc, [new(LockedMessage(player, shop), [])]);
            return;
        }
        RegionalGamblingGump.DisplayTo(player, npc, shop);
    }
}

public static partial class Gambling
{
    internal const int RegionalStockSize = 7;

    internal static GambleOffer[] RegionalStock(RegionalGambleShop shop, BountyGearCategory category, int level, Random random)
    {
        var (minimum, maximum) = shop.ItemLevels(level);
        var pool = _bases.Values.Where(b => FitsRegionalCap(EquipmentBalance.Base(b.Code), maximum))
            .Select(b => new GambleBase(b.Code, b.Variants.Where(v => InCategory(v, category)).ToArray()))
            .Where(b => b.Variants.Length != 0).ToArray();
        var stock = new GambleOffer[Math.Min(pool.Length, RegionalStockSize)];
        for (int i = 0; i < stock.Length; i++)
        {
            int picked = random.Next(i, pool.Length);
            (pool[i], pool[picked]) = (pool[picked], pool[i]);
            var basis = pool[i];
            int itemLevel = random.Next(Math.Max(minimum, EquipmentBalance.Base(basis.Code).QualityLevel), maximum + 1);
            var variant = basis.Variants[random.Next(basis.Variants.Length)];
            stock[i] = new(basis.Code, variant, itemLevel, TrophyPrice(shop, basis.Code, level));
        }
        return stock;
    }

    private static bool InCategory(GambleVariant variant, BountyGearCategory category) =>
        EquipmentBalance.TryGet(EquipmentCrafting.Resolve(variant.Type), out var gear) && (category switch
        {
            BountyGearCategory.Armour => gear.Slot is GearSlot.Shield or GearSlot.Head or GearSlot.Body
                or GearSlot.Hands or GearSlot.Feet or GearSlot.Belt or GearSlot.Arms or GearSlot.Legs or GearSlot.Gorget,
            BountyGearCategory.Weapons => gear.Slot == GearSlot.Weapon,
            BountyGearCategory.Accessories => gear.Slot is GearSlot.Ring or GearSlot.Amulet or GearSlot.Earrings or GearSlot.Quiver,
            _ => false
        });

    internal static int TrophyPrice(RegionalGambleShop shop, string code, int level) =>
        checked((Gambling.Price(code, shop.PriceLevel(level)) + shop.GoldPerTrophy - 1) / shop.GoldPerTrophy);

    private static bool FitsRegionalCap(NormalBase basis, int maximum) =>
        basis.QualityLevel <= maximum && basis.RequiredLevel <= maximum
        && EquipmentCrafting.EquipFloor(Enum.Parse<GearTier>(basis.Tier)) <= maximum;

    internal static GambleResult BuyRegional(PlayerMobile player, ConversationNpc npc, RegionalGambleShop shop,
        BountyGearCategory category, GambleOffer offer, int quotedLevel, BountyPayment payment, Random random, out string comment)
    {
        comment = null;
        if (!RegionalGambling.CanUse(player, npc, shop) || Level(player) != quotedLevel || offer == null
            || !_bases.TryGetValue(offer.Code, out var basis) || Array.IndexOf(basis.Variants, offer.Variant) < 0
            || !InCategory(offer.Variant, category) || offer.Price != TrophyPrice(shop, offer.Code, quotedLevel) || !Enum.IsDefined(payment))
            return GambleResult.Invalid;

        var (minimum, maximum) = shop.ItemLevels(quotedLevel);
        var baseItem = EquipmentBalance.Base(offer.Code);
        if (!FitsRegionalCap(baseItem, maximum) || offer.ItemLevel < Math.Max(minimum, baseItem.QualityLevel)
            || offer.ItemLevel > maximum)
            return GambleResult.Invalid;

        Type currency = payment == BountyPayment.Gold ? typeof(Gold) : shop.TrophyType;
        int price = payment == BountyPayment.Gold ? shop.GoldPrice(offer.Price) : offer.Price;
        var result = Purchase(player, offer, currency, price, random, out var item, shop.MaximumLevel);
        if (result == GambleResult.Purchased && shop == RegionalGambling.Tokuno && payment == BountyPayment.Trophies)
        {
            long total = shop.RecordTurnIn(player, price);
            if (total >= Shigemori.TrustCount && total - price < Shigemori.TrustCount)
                player.SendMessage("Shigemori says, “You've earned my trust. Speak to me about my friend on Isamu-Jima.”");
        }
        if (result == GambleResult.Purchased && ClassGear.State(item) is { } state)
            comment = shop.CommentOnGamble(npc, state.Roll.Rarity, random);
        return result;
    }
}
