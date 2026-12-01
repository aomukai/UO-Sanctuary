using System;

namespace Sanctuary;

public static class TradeSkills
{
    public const byte AnimalTaming = 35;
    public static ReadOnlySpan<byte> Gathering => [18, AnimalTaming, 44, 45];
    public static ReadOnlySpan<byte> Crafting => [0, 7, 8, 11, 12, 13, 23, 34, 37, 56];
    private static readonly byte[] _sheetOrder = [.. Gathering, .. Crafting];
    public static ReadOnlySpan<byte> SheetOrder => _sheetOrder;
    // Version 2 sends one value per skill, with no skill IDs in the packet.
    public const int Count = 14;
    public static bool IsCraft(int index) => Contains(Crafting, index);
    public static bool IsGathering(int index) => Contains(Gathering, index);
    public static bool Includes(int index) => Contains(SheetOrder, index);

    private static bool Contains(ReadOnlySpan<byte> skills, int index) =>
        index is >= 0 and <= byte.MaxValue && skills.Contains((byte)index);
}

[Flags]
public enum TradeSkillSheetFlags : byte
{
    None = 0,
    Managed = 1,
    WardrobeUnlocked = 2,
    TamingUnlocked = 4
}

public static class TradeSkillSheetProtocol
{
    public const ushort SubCommand = 0xFC;
    public const byte Version = 2;
    public const byte NoActiveCraft = byte.MaxValue;
    public const int HeaderLength = 8;
    public const int PacketLength = HeaderLength + TradeSkills.Count * 2;
    public const int PollMs = 650;
}
