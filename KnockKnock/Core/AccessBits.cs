namespace KnockKnock.Core;

public static class AccessBits
{
    public const int SetGuestAccessCommand = 1118;
    public const int Teleport = 1;
    public const int Entry = 65536;

    public static int Compose(bool entry, bool teleport)
        => (entry ? Entry : 0) | (teleport ? Teleport : 0);
}

public static class HouseIdParts
{
    public static bool IsUsable(ulong houseId)
        => houseId != 0 && houseId != ulong.MaxValue;

    public static (int High, int Low) Split(ulong houseId)
        => (unchecked((int)(uint)(houseId >> 32)), unchecked((int)(uint)houseId));
}
