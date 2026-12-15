namespace KnockKnock.Core;

public static class SettingBounds
{
    public const int DefaultOpenSeconds = 5;
    public const int MinOpenSeconds = 3;
    public const int MaxOpenSeconds = 30;

    public const int DefaultCooldownSeconds = 30;
    public const int MinCooldownSeconds = 0;
    public const int MaxCooldownSeconds = 300;

    public const int MaxWhitelistEntries = 100;

    public static int ClampOpenSeconds(int seconds) => Math.Clamp(seconds, MinOpenSeconds, MaxOpenSeconds);

    public static int ClampCooldownSeconds(int seconds) => Math.Clamp(seconds, MinCooldownSeconds, MaxCooldownSeconds);
}
