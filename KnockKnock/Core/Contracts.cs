using KnockKnock.Data;

namespace KnockKnock.Core;

public readonly record struct GateResult(bool Ok, string Message)
{
    public static GateResult Success { get; } = new(true, string.Empty);

    public static GateResult Fail(string message) => new(false, message);
}

public interface IEstateGate
{
    string? Problem();

    GateResult Write(bool entry, bool teleport);
}

public interface IDoorbellSettings
{
    bool Armed { get; set; }
    string Phrase { get; }
    int OpenSeconds { get; }
    int CooldownSeconds { get; }
    bool AllowTeleport { get; }
    bool AcceptVisitorWorld { get; }
    IReadOnlyList<WhitelistEntry> Entries { get; }

    void Save();
}

public readonly record struct TellInfo(string SenderName, uint SenderWorldId, uint CurrentWorldId, string Text);
