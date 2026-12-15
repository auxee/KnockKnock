using KnockKnock.Core;
using KnockKnock.Data;

namespace KnockKnock.Tests;

public class PhraseTests
{
    [Theory]
    [InlineData("knock knock!")]
    [InlineData("Knock Knock!")]
    [InlineData("KNOCK KNOCK!")]
    [InlineData("  knock knock!  ")]
    [InlineData("knock   knock!")]
    [InlineData("knock\tknock!")]
    public void AcceptsTheDefaultPhraseLoosely(string message)
    {
        Assert.True(TextRules.PhraseMatches(message, TextRules.DefaultPhrase));
    }

    [Theory]
    [InlineData("knock knock")]
    [InlineData("knock knock!!")]
    [InlineData("knock knock! let me in")]
    [InlineData("hey knock knock!")]
    [InlineData("knockknock!")]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectsAnythingElse(string message)
    {
        Assert.False(TextRules.PhraseMatches(message, TextRules.DefaultPhrase));
    }

    [Fact]
    public void BlankPhraseNeverMatches()
    {
        Assert.False(TextRules.PhraseMatches("", ""));
        Assert.False(TextRules.PhraseMatches("anything", "   "));
    }

    [Fact]
    public void CustomPhraseWorks()
    {
        Assert.True(TextRules.PhraseMatches("open sesame", "Open Sesame"));
        Assert.False(TextRules.PhraseMatches("knock knock!", "Open Sesame"));
    }

    [Fact]
    public void CleanPhraseFallsBackAndTrims()
    {
        Assert.Equal(TextRules.DefaultPhrase, TextRules.CleanPhrase("   "));
        Assert.Equal("ding dong", TextRules.CleanPhrase("  ding   dong "));
        Assert.Equal(TextRules.MaxPhraseLength, TextRules.CleanPhrase(new string('a', 100)).Length);
    }
}

public class WhitelistMatchTests
{
    private static List<WhitelistEntry> List(params WhitelistEntry[] entries) => entries.ToList();

    [Fact]
    public void SameNameAndHomeWorldIsVerified()
    {
        var entries = List(new WhitelistEntry("Alys Stone", World.Home, "Home"));
        var result = WhitelistMatcher.Match("Alys Stone", World.Home, World.Home, entries, false);
        Assert.Equal(MatchKind.Verified, result.Kind);
        Assert.True(result.Accepted);
    }

    [Fact]
    public void NameIsCaseAndSpaceInsensitive()
    {
        var entries = List(new WhitelistEntry("Alys Stone", World.Home, "Home"));
        Assert.True(WhitelistMatcher.Match("  alys   STONE ", World.Home, World.Home, entries, false).Accepted);
    }

    [Fact]
    public void CrossWorldVisitorWhoseTellShowsTheirHomeWorldIsVerified()
    {
        var entries = List(new WhitelistEntry("Brin Vale", World.Other, "Other"));
        var result = WhitelistMatcher.Match("Brin Vale", World.Other, World.Home, entries, false);
        Assert.Equal(MatchKind.Verified, result.Kind);
    }

    [Fact]
    public void SameNameFromAThirdWorldIsRejected()
    {
        var entries = List(new WhitelistEntry("Brin Vale", World.Other, "Other"));
        var result = WhitelistMatcher.Match("Brin Vale", World.Third, World.Home, entries, true);
        Assert.Equal(MatchKind.WrongWorld, result.Kind);
        Assert.False(result.Accepted);
    }

    [Fact]
    public void TellShowingYourWorldForAnotherWorldEntryIsNotTrustedByDefault()
    {
        var entries = List(new WhitelistEntry("Brin Vale", World.Other, "Other"));
        var result = WhitelistMatcher.Match("Brin Vale", World.Home, World.Home, entries, false);
        Assert.Equal(MatchKind.Ambiguous, result.Kind);
        Assert.False(result.Accepted);
    }

    [Fact]
    public void TellShowingYourWorldIsTrustedOnlyWhenTurnedOn()
    {
        var entries = List(new WhitelistEntry("Brin Vale", World.Other, "Other"));
        var result = WhitelistMatcher.Match("Brin Vale", World.Home, World.Home, entries, true);
        Assert.Equal(MatchKind.Visitor, result.Kind);
        Assert.True(result.Accepted);
    }

    [Fact]
    public void VisitorRuleNeedsTheTellToShowYourCurrentWorld()
    {
        var entries = List(new WhitelistEntry("Brin Vale", World.Other, "Other"));
        var result = WhitelistMatcher.Match("Brin Vale", World.Home, World.Third, entries, true);
        Assert.Equal(MatchKind.WrongWorld, result.Kind);
    }

    [Fact]
    public void ExactEntryWinsOverVisitorEntry()
    {
        var entries = List(
            new WhitelistEntry("Brin Vale", World.Other, "Other"),
            new WhitelistEntry("Brin Vale", World.Home, "Home"));
        var result = WhitelistMatcher.Match("Brin Vale", World.Home, World.Home, entries, false);
        Assert.Equal(MatchKind.Verified, result.Kind);
        Assert.Equal(World.Home, result.Entry!.WorldId);
    }

    [Fact]
    public void LocalEntryDoesNotLetSameNameFromElsewhereIn()
    {
        var entries = List(new WhitelistEntry("Alys Stone", World.Home, "Home"));
        var result = WhitelistMatcher.Match("Alys Stone", World.Other, World.Home, entries, true);
        Assert.Equal(MatchKind.WrongWorld, result.Kind);
    }

    [Theory]
    [InlineData("Alys Stonee", World.Home)]
    [InlineData("Alys", World.Home)]
    [InlineData("", World.Home)]
    [InlineData("Alys Stone", 0u)]
    public void OtherNamesOrMissingWorldAreNotListed(string name, uint world)
    {
        var entries = List(new WhitelistEntry("Alys Stone", World.Home, "Home"));
        Assert.Equal(MatchKind.NotListed, WhitelistMatcher.Match(name, world, World.Home, entries, true).Kind);
    }

    [Fact]
    public void EmptyListMatchesNobody()
    {
        Assert.Equal(MatchKind.NotListed, WhitelistMatcher.Match("Alys Stone", World.Home, World.Home, new List<WhitelistEntry>(), true).Kind);
    }
}

public class WhitelistEditorTests
{
    [Fact]
    public void AddsAndTidiesTheName()
    {
        var list = new List<WhitelistEntry>();
        Assert.True(WhitelistEditor.TryAdd(list, "  alys   stone ", World.Home, "Home", out _));
        Assert.Equal("Alys Stone", list.Single().Name);
        Assert.Equal(World.Home, list.Single().WorldId);
    }

    [Fact]
    public void RejectsDuplicatesButAllowsSameNameOnAnotherWorld()
    {
        var list = new List<WhitelistEntry>();
        Assert.True(WhitelistEditor.TryAdd(list, "Alys Stone", World.Home, "Home", out _));
        Assert.False(WhitelistEditor.TryAdd(list, "alys stone", World.Home, "Home", out var message));
        Assert.Contains("already", message);
        Assert.True(WhitelistEditor.TryAdd(list, "Alys Stone", World.Other, "Other", out _));
        Assert.Equal(2, list.Count);
    }

    [Theory]
    [InlineData("Alys")]
    [InlineData("A Stone")]
    [InlineData("Alys Stone Third")]
    [InlineData("Alys St0ne")]
    [InlineData("")]
    public void RejectsBadNames(string name)
    {
        var list = new List<WhitelistEntry>();
        Assert.False(WhitelistEditor.TryAdd(list, name, World.Home, "Home", out _));
        Assert.Empty(list);
    }

    [Fact]
    public void AcceptsApostrophesAndHyphens()
    {
        var list = new List<WhitelistEntry>();
        Assert.True(WhitelistEditor.TryAdd(list, "Y'shtola Rhul-Ann", World.Home, "Home", out _));
    }

    [Fact]
    public void RejectsMissingWorld()
    {
        var list = new List<WhitelistEntry>();
        Assert.False(WhitelistEditor.TryAdd(list, "Alys Stone", 0, "", out _));
    }

    [Fact]
    public void StopsAtTheLimit()
    {
        var list = new List<WhitelistEntry>();
        for (var i = 0; i < SettingBounds.MaxWhitelistEntries; i++)
        {
            list.Add(new WhitelistEntry("Some Body", (uint)(1000 + i), "W"));
        }

        Assert.False(WhitelistEditor.TryAdd(list, "Alys Stone", World.Home, "Home", out var message));
        Assert.Contains("full", message);
    }
}

public class BitsTests
{
    [Fact]
    public void ComposesGuestAccessBits()
    {
        Assert.Equal(65537, AccessBits.Compose(true, true));
        Assert.Equal(65536, AccessBits.Compose(true, false));
        Assert.Equal(1, AccessBits.Compose(false, true));
        Assert.Equal(0, AccessBits.Compose(false, false));
        Assert.Equal(1118, AccessBits.SetGuestAccessCommand);
    }

    [Fact]
    public void SplitsHouseIdIntoHighAndLow()
    {
        var (high, low) = HouseIdParts.Split(0x0123_4567_89AB_CDEFUL);
        Assert.Equal(0x01234567, high);
        Assert.Equal(unchecked((int)0x89ABCDEFu), low);
    }

    [Theory]
    [InlineData(0UL, false)]
    [InlineData(ulong.MaxValue, false)]
    [InlineData(42UL, true)]
    public void RejectsEmptyHouseIds(ulong id, bool usable)
    {
        Assert.Equal(usable, HouseIdParts.IsUsable(id));
    }

    [Fact]
    public void ClampsSettings()
    {
        Assert.Equal(SettingBounds.MinOpenSeconds, SettingBounds.ClampOpenSeconds(0));
        Assert.Equal(SettingBounds.MaxOpenSeconds, SettingBounds.ClampOpenSeconds(999));
        Assert.Equal(5, SettingBounds.ClampOpenSeconds(5));
        Assert.Equal(0, SettingBounds.ClampCooldownSeconds(-4));
        Assert.Equal(SettingBounds.MaxCooldownSeconds, SettingBounds.ClampCooldownSeconds(99999));
    }

    [Fact]
    public void ActivityLogKeepsOnlyTheNewest()
    {
        var log = new ActivityLog(3);
        var t = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        for (var i = 0; i < 5; i++)
        {
            log.Add(t.AddSeconds(i), ActivityKind.Info, $"e{i}");
        }

        Assert.Equal(3, log.Count);
        Assert.Equal(new[] { "e4", "e3", "e2" }, log.NewestFirst.Select(entry => entry.Text));
    }
}
