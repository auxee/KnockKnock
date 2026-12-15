using KnockKnock.Core;
using KnockKnock.Data;

namespace KnockKnock.Tests;

internal sealed class FakeSettings : IDoorbellSettings
{
    public bool Armed { get; set; } = true;
    public string Phrase { get; set; } = TextRules.DefaultPhrase;
    public int OpenSeconds { get; set; } = SettingBounds.DefaultOpenSeconds;
    public int CooldownSeconds { get; set; } = SettingBounds.DefaultCooldownSeconds;
    public bool AllowTeleport { get; set; } = true;
    public bool AcceptVisitorWorld { get; set; }
    public List<WhitelistEntry> Whitelist { get; } = new();
    public int Saves { get; private set; }

    IReadOnlyList<WhitelistEntry> IDoorbellSettings.Entries => Whitelist;

    public void Save() => Saves++;
}

internal sealed class FakeGate : IEstateGate
{
    public List<(bool Entry, bool Teleport)> Writes { get; } = new();
    public List<int> Bits { get; } = new();
    public Queue<GateResult> Results { get; } = new();
    public GateResult Default { get; set; } = GateResult.Success;
    public string? ProblemText { get; set; }

    public string? Problem() => ProblemText;

    public GateResult Write(bool entry, bool teleport)
    {
        Writes.Add((entry, teleport));
        Bits.Add(AccessBits.Compose(entry, teleport));
        return Results.Count > 0 ? Results.Dequeue() : Default;
    }
}

internal static class World
{
    public const uint Home = 33;
    public const uint Other = 40;
    public const uint Third = 77;
}
