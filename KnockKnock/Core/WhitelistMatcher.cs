using KnockKnock.Data;

namespace KnockKnock.Core;

public enum MatchKind
{
    NotListed,
    WrongWorld,
    Ambiguous,
    Verified,
    Visitor,
}

public readonly record struct MatchResult(MatchKind Kind, WhitelistEntry? Entry)
{
    public bool Accepted => Kind is MatchKind.Verified or MatchKind.Visitor;
}

public static class WhitelistMatcher
{
    public static MatchResult Match(string? senderName, uint senderWorldId, uint currentWorldId, IReadOnlyList<WhitelistEntry> entries, bool acceptVisitorWorld)
    {
        if (TextRules.Collapse(senderName).Length == 0 || senderWorldId == 0)
        {
            return new MatchResult(MatchKind.NotListed, null);
        }

        WhitelistEntry? sameName = null;
        WhitelistEntry? visitor = null;
        foreach (var entry in entries)
        {
            if (!TextRules.SameName(entry.Name, senderName))
            {
                continue;
            }

            if (entry.WorldId == senderWorldId)
            {
                return new MatchResult(MatchKind.Verified, entry);
            }

            sameName ??= entry;
            if (currentWorldId != 0 && senderWorldId == currentWorldId && entry.WorldId != currentWorldId)
            {
                visitor ??= entry;
            }
        }

        if (visitor is not null)
        {
            return new MatchResult(acceptVisitorWorld ? MatchKind.Visitor : MatchKind.Ambiguous, visitor);
        }

        return sameName is not null
            ? new MatchResult(MatchKind.WrongWorld, sameName)
            : new MatchResult(MatchKind.NotListed, null);
    }

    public static string Key(WhitelistEntry entry) => $"{TextRules.Collapse(entry.Name).ToLowerInvariant()}@{entry.WorldId}";
}

public static class WhitelistEditor
{
    public static bool TryAdd(List<WhitelistEntry> entries, string? name, uint worldId, string? worldName, out string message)
    {
        var cleanName = TextRules.Collapse(name);
        if (!TextRules.IsCharacterName(cleanName))
        {
            message = "Enter a full character name, like \"Alys Stone\".";
            return false;
        }

        if (worldId == 0)
        {
            message = "Pick a home world for this person.";
            return false;
        }

        if (entries.Any(entry => entry.WorldId == worldId && TextRules.SameName(entry.Name, cleanName)))
        {
            message = $"{TextRules.TitleCaseName(cleanName)} is already on the list.";
            return false;
        }

        if (entries.Count >= SettingBounds.MaxWhitelistEntries)
        {
            message = $"The list is full ({SettingBounds.MaxWhitelistEntries} people).";
            return false;
        }

        var entry = new WhitelistEntry(TextRules.TitleCaseName(cleanName), worldId, worldName ?? string.Empty);
        entries.Add(entry);
        message = $"Added {entry.Display}.";
        return true;
    }
}
