using System.Text;

namespace KnockKnock.Core;

public static class TextRules
{
    public const string DefaultPhrase = "knock knock!";
    public const int MaxPhraseLength = 40;

    public static string Collapse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        var pendingSpace = false;
        foreach (var character in text.Trim())
        {
            if (char.IsWhiteSpace(character))
            {
                pendingSpace = true;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(character);
        }

        return builder.ToString();
    }

    public static bool PhraseMatches(string? message, string? phrase)
    {
        var wanted = Collapse(phrase);
        if (wanted.Length == 0)
        {
            return false;
        }

        return string.Equals(Collapse(message), wanted, StringComparison.OrdinalIgnoreCase);
    }

    public static string CleanPhrase(string? phrase)
    {
        var cleaned = Collapse(phrase);
        if (cleaned.Length == 0)
        {
            return DefaultPhrase;
        }

        return cleaned.Length > MaxPhraseLength ? cleaned[..MaxPhraseLength] : cleaned;
    }

    public static bool SameName(string? left, string? right)
    {
        var a = Collapse(left);
        return a.Length > 0 && string.Equals(a, Collapse(right), StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsCharacterName(string? name)
    {
        var parts = Collapse(name).Split(' ');
        if (parts.Length != 2)
        {
            return false;
        }

        foreach (var part in parts)
        {
            if (part.Length < 2 || part.Length > 15 || !char.IsLetter(part[0]))
            {
                return false;
            }

            if (part.Any(character => !char.IsLetter(character) && character != '\'' && character != '-'))
            {
                return false;
            }
        }

        return true;
    }

    public static string TitleCaseName(string? name)
    {
        var parts = Collapse(name).Split(' ');
        return string.Join(' ', parts.Select(part => part.Length == 0 ? part : char.ToUpperInvariant(part[0]) + part[1..]));
    }
}
