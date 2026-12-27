namespace Sanctuary;

public enum SkeletonAppearance : byte
{
    None,
    Sword,
    SwordAndShield,
    ArmouredWarrior,
    MageHat,
    MageStaff,
    MageRobe,
    BlackRobe,
    Bow,
    Crossbow,
    Jester,
    Mace,
    Executioner,
    CorruptedHatchling,
    ShameGhost,
    FleetCaptain,
    BloodGolem,
    IronGolem,
    FireGolem,
    PlainSkeleton,
    Valkyrie,
    Spiderling,
    SmallCorpse,
    IceMageHat, IceMageStaff, IceMageRobe,
    FireMageHat, FireMageStaff, FireMageRobe,
    LightningMageHat, LightningMageStaff, LightningMageRobe,
    BloodIncubus,
    Grizzly, GrizzlyLeather, GrizzlyMetal, ArmouredValkyrie
}

public static class SummonBodyAppearance
{
    public const ushort FirstBody = 2008;
    private const int OriginalCount = 9;
    public const int Count = OriginalCount + 3;
    public const ushort ValkyrieBody = FirstBody + 8;
    public const ushort FirstGrizzlyBody = 2045;
    public static bool IsGrizzly(ushort body) => body >= FirstGrizzlyBody && body < FirstGrizzlyBody + 3;
    public static int ArchiveIndex(ushort body) => IsGrizzly(body) ? OriginalCount + body - FirstGrizzlyBody : body - FirstBody;
    // Virtual colour variants of the original three painted mage bodies.
    public const ushort FirstElementalMage = 2036;
    public static bool IsElementalMage(ushort body) => body >= FirstElementalMage && body < FirstElementalMage + 9;
    public static int MageStyle(ushort body) => (body - FirstElementalMage) % 3;
    public static int MageElement(ushort body) => (body - FirstElementalMage) / 3 + 1;

    public static ushort For(ushort graphic, SkeletonAppearance appearance) => (graphic, appearance) switch
    {
        (50 or 57 or 147, SkeletonAppearance.SwordAndShield) => FirstBody,
        (50 or 57 or 147, SkeletonAppearance.ArmouredWarrior) => FirstBody + 1,
        (56 or 148, SkeletonAppearance.MageHat) => FirstBody + 2,
        (56, SkeletonAppearance.MageStaff) => FirstBody + 3,
        (56 or 148, SkeletonAppearance.MageRobe) => FirstBody + 4,
        (56, >= SkeletonAppearance.IceMageHat and <= SkeletonAppearance.LightningMageRobe)
            => (ushort)(FirstElementalMage + (int)appearance - (int)SkeletonAppearance.IceMageHat),
        (14, SkeletonAppearance.BloodGolem) => FirstBody + 5,
        (14, SkeletonAppearance.IronGolem) => FirstBody + 6,
        (14, SkeletonAppearance.FireGolem) => FirstBody + 7,
        (0x191, SkeletonAppearance.Valkyrie) => ValkyrieBody,
        (0xD4, >= SkeletonAppearance.Grizzly and <= SkeletonAppearance.GrizzlyMetal)
            => (ushort)(FirstGrizzlyBody + (int)appearance - (int)SkeletonAppearance.Grizzly),
        _ => 0
    };

    public static bool IsBody(ushort graphic) => graphic >= FirstBody && graphic < FirstBody + OriginalCount
        || IsElementalMage(graphic) || IsGrizzly(graphic);
}

public static class SkeletonAppearanceProtocol
{
    public const ushort SubCommand = 0xFE;
    public const byte Version = 1;
    public const int Length = 11;
    public const float SmallBodyScale = 0.50f;

    public static SkeletonAppearance Grizzly(int hardRank) => hardRank switch
    {
        >= 20 => SkeletonAppearance.GrizzlyMetal,
        >= 10 => SkeletonAppearance.GrizzlyLeather,
        _ => SkeletonAppearance.Grizzly
    };

    public static SkeletonAppearance RaisedMage(int hardRank, int element)
    {
        var style = For(true, hardRank);
        if (style == SkeletonAppearance.None || element is < 1 or > 3)
            return style;
        return (SkeletonAppearance)((int)SkeletonAppearance.IceMageHat + (element - 1) * 3
            + (int)style - (int)SkeletonAppearance.MageHat);
    }

    public static SkeletonAppearance For(bool mage, int hardRank) => (mage, hardRank) switch
    {
        (false, >= 20) => SkeletonAppearance.ArmouredWarrior,
        (false, >= 10) => SkeletonAppearance.SwordAndShield,
        (false, >= 5) => SkeletonAppearance.Sword,
        (true, >= 20) => SkeletonAppearance.MageRobe,
        (true, >= 10) => SkeletonAppearance.MageStaff,
        (true, >= 5) => SkeletonAppearance.MageHat,
        _ => SkeletonAppearance.None
    };
}
