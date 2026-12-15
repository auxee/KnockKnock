using KnockKnock.Core;
using KnockKnock.Data;

namespace KnockKnock.Tests;

public class DoorbellTests
{
    private static readonly DateTime T0 = new(2026, 12, 16, 20, 0, 0, DateTimeKind.Utc);

    private readonly FakeSettings settings = new();
    private readonly FakeGate gate = new();
    private readonly Doorbell doorbell;

    public DoorbellTests()
    {
        settings.Whitelist.Add(new WhitelistEntry("Alys Stone", World.Home, "Home"));
        settings.Whitelist.Add(new WhitelistEntry("Brin Vale", World.Other, "Other"));
        doorbell = new Doorbell(settings, gate);
    }

    private static TellInfo Tell(string name, uint world, string text = "knock knock!", uint current = World.Home)
        => new(name, world, current, text);

    private static TellInfo Alys(string text = "knock knock!") => Tell("Alys Stone", World.Home, text);

    [Fact]
    public void OpensWithEntryAndTeleportThenClosesAfterFiveSeconds()
    {
        Assert.Equal(KnockOutcome.Opened, doorbell.HandleTell(Alys(), T0));
        Assert.Equal(DoorState.Open, doorbell.State);
        Assert.Equal(new[] { 65537 }, gate.Bits);
        Assert.Equal("Alys Stone", doorbell.OpenedFor);

        doorbell.Tick(T0.AddSeconds(4.9));
        Assert.Equal(DoorState.Open, doorbell.State);
        Assert.Single(gate.Writes);

        doorbell.Tick(T0.AddSeconds(5));
        Assert.Equal(DoorState.Closed, doorbell.State);
        Assert.Equal(new[] { 65537, 1 }, gate.Bits);
        Assert.Null(doorbell.OpenedFor);
    }

    [Fact]
    public void TeleportOffIsWrittenOnBothCalls()
    {
        settings.AllowTeleport = false;
        doorbell.HandleTell(Alys(), T0);
        doorbell.Tick(T0.AddSeconds(5));
        Assert.Equal(new[] { 65536, 0 }, gate.Bits);
    }

    [Fact]
    public void CountdownReportsRemainingTime()
    {
        doorbell.HandleTell(Alys(), T0);
        Assert.Equal(TimeSpan.FromSeconds(3), doorbell.Remaining(T0.AddSeconds(2)));
        Assert.Equal(0.6f, doorbell.RemainingFraction(T0.AddSeconds(2)), 3);
        doorbell.Tick(T0.AddSeconds(5));
        Assert.Equal(TimeSpan.Zero, doorbell.Remaining(T0.AddSeconds(6)));
        Assert.Equal(0f, doorbell.RemainingFraction(T0.AddSeconds(6)));
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(10, 10)]
    [InlineData(500, 30)]
    public void OpenTimeIsClamped(int configured, int expected)
    {
        settings.OpenSeconds = configured;
        doorbell.HandleTell(Alys(), T0);
        Assert.Equal(T0.AddSeconds(expected), doorbell.ClosesAtUtc);
    }

    [Fact]
    public void CrossWorldVisitorCanKnock()
    {
        Assert.Equal(KnockOutcome.Opened, doorbell.HandleTell(Tell("Brin Vale", World.Other), T0));
    }

    [Fact]
    public void StrangerIsIgnoredAndNothingIsSent()
    {
        Assert.Equal(KnockOutcome.NotListed, doorbell.HandleTell(Tell("Some Stranger", World.Home), T0));
        Assert.Empty(gate.Writes);
        Assert.Equal(ActivityKind.Ignored, doorbell.Activity.Latest!.Value.Kind);
    }

    [Fact]
    public void SameNameFromTheWrongWorldIsIgnored()
    {
        Assert.Equal(KnockOutcome.WrongWorld, doorbell.HandleTell(Tell("Alys Stone", World.Other), T0));
        Assert.Empty(gate.Writes);
    }

    [Fact]
    public void AmbiguousTellIsIgnoredUnlessTrusted()
    {
        Assert.Equal(KnockOutcome.Ambiguous, doorbell.HandleTell(Tell("Brin Vale", World.Home), T0));
        Assert.Empty(gate.Writes);

        settings.AcceptVisitorWorld = true;
        Assert.Equal(KnockOutcome.Opened, doorbell.HandleTell(Tell("Brin Vale", World.Home), T0.AddSeconds(1)));
    }

    [Fact]
    public void MissingPlayerLinkIsIgnored()
    {
        Assert.Equal(KnockOutcome.NoSender, doorbell.HandleTell(Tell("", 0), T0));
        Assert.Equal(KnockOutcome.NoSender, doorbell.HandleTell(Tell("Alys Stone", 0), T0));
        Assert.Empty(gate.Writes);
    }

    [Fact]
    public void WrongPhraseIsIgnoredQuietly()
    {
        Assert.Equal(KnockOutcome.WrongPhrase, doorbell.HandleTell(Alys("hi there"), T0));
        Assert.Empty(gate.Writes);
        Assert.Equal(0, doorbell.Activity.Count);
    }

    [Fact]
    public void OffMeansNoKnocks()
    {
        settings.Armed = false;
        Assert.Equal(KnockOutcome.Disarmed, doorbell.HandleTell(Alys(), T0));
        Assert.Empty(gate.Writes);
    }

    [Fact]
    public void PausedMeansNoKnocksUntilResumed()
    {
        doorbell.Pause(T0);
        Assert.Equal(KnockOutcome.Paused, doorbell.HandleTell(Alys(), T0));
        Assert.Empty(gate.Writes);

        doorbell.Resume(T0.AddSeconds(1));
        Assert.Equal(KnockOutcome.Opened, doorbell.HandleTell(Alys(), T0.AddSeconds(2)));
    }

    [Fact]
    public void KnockWhileOpenIsIgnoredAndDoesNotExtend()
    {
        doorbell.HandleTell(Alys(), T0);
        Assert.Equal(KnockOutcome.NotClosed, doorbell.HandleTell(Tell("Brin Vale", World.Other), T0.AddSeconds(3)));
        Assert.Equal(T0.AddSeconds(5), doorbell.ClosesAtUtc);
        Assert.Single(gate.Writes);
    }

    [Fact]
    public void CooldownBlocksTheSameSender()
    {
        doorbell.HandleTell(Alys(), T0);
        doorbell.Tick(T0.AddSeconds(5));

        Assert.Equal(KnockOutcome.Cooldown, doorbell.HandleTell(Alys(), T0.AddSeconds(20)));
        Assert.Equal(2, gate.Writes.Count);

        Assert.Equal(KnockOutcome.Opened, doorbell.HandleTell(Alys(), T0.AddSeconds(30)));
    }

    [Fact]
    public void CooldownIsPerSender()
    {
        doorbell.HandleTell(Alys(), T0);
        doorbell.Tick(T0.AddSeconds(5));
        Assert.Equal(KnockOutcome.Opened, doorbell.HandleTell(Tell("Brin Vale", World.Other), T0.AddSeconds(6)));
    }

    [Fact]
    public void ZeroCooldownAllowsAnImmediateRepeat()
    {
        settings.CooldownSeconds = 0;
        doorbell.HandleTell(Alys(), T0);
        doorbell.Tick(T0.AddSeconds(5));
        Assert.Equal(KnockOutcome.Opened, doorbell.HandleTell(Alys(), T0.AddSeconds(5)));
    }

    [Fact]
    public void PauseWhileOpenClosesImmediately()
    {
        doorbell.HandleTell(Alys(), T0);
        doorbell.Pause(T0.AddSeconds(1));
        Assert.Equal(DoorState.Closed, doorbell.State);
        Assert.Equal(new[] { 65537, 1 }, gate.Bits);
    }

    [Fact]
    public void TurningOffWhileOpenClosesImmediately()
    {
        doorbell.HandleTell(Alys(), T0);
        doorbell.SetArmed(false, T0.AddSeconds(1));
        Assert.Equal(DoorState.Closed, doorbell.State);
        Assert.False(settings.Armed);
        Assert.Equal(1, settings.Saves);
        Assert.Equal(new[] { 65537, 1 }, gate.Bits);
    }

    [Fact]
    public void ShutdownWhileOpenClosesImmediately()
    {
        doorbell.HandleTell(Alys(), T0);
        doorbell.Shutdown(T0.AddSeconds(1));
        Assert.Equal(DoorState.Closed, doorbell.State);
        Assert.Equal(new[] { 65537, 1 }, gate.Bits);
        Assert.True(doorbell.IsShutDown);
    }

    [Fact]
    public void ShutdownWhileClosedSendsNothing()
    {
        doorbell.Shutdown(T0);
        Assert.Empty(gate.Writes);
    }

    [Fact]
    public void KnocksAfterShutdownAreIgnored()
    {
        doorbell.Shutdown(T0);
        Assert.Equal(KnockOutcome.ShutDown, doorbell.HandleTell(Alys(), T0.AddSeconds(1)));
        Assert.Empty(gate.Writes);
    }

    [Fact]
    public void FailedOpenChangesNothing()
    {
        gate.Default = GateResult.Fail("No personal estate found on this character");
        Assert.Equal(KnockOutcome.GateFailed, doorbell.HandleTell(Alys(), T0));
        Assert.Equal(DoorState.Closed, doorbell.State);
        Assert.Single(gate.Writes);
        Assert.Equal("No personal estate found on this character", doorbell.LastError);

        doorbell.Tick(T0.AddSeconds(10));
        Assert.Single(gate.Writes);
    }

    [Fact]
    public void FailedOpenDoesNotStartTheCooldown()
    {
        gate.Results.Enqueue(GateResult.Fail("not ready"));
        doorbell.HandleTell(Alys(), T0);
        Assert.Equal(KnockOutcome.Opened, doorbell.HandleTell(Alys(), T0.AddSeconds(1)));
    }

    [Fact]
    public void FailedCloseRetriesThenSucceeds()
    {
        doorbell.HandleTell(Alys(), T0);
        gate.Results.Enqueue(GateResult.Fail("busy"));
        doorbell.Tick(T0.AddSeconds(5));
        Assert.Equal(DoorState.Closing, doorbell.State);

        doorbell.Tick(T0.AddSeconds(6));
        Assert.Equal(2, gate.Writes.Count);

        doorbell.Tick(T0.AddSeconds(7));
        Assert.Equal(DoorState.Closed, doorbell.State);
        Assert.Equal(new[] { 65537, 1, 1 }, gate.Bits);
    }

    [Fact]
    public void RepeatedCloseFailureEndsInFaultAndBlocksNewKnocks()
    {
        doorbell.HandleTell(Alys(), T0);
        gate.Default = GateResult.Fail("busy");
        var now = T0.AddSeconds(5);
        for (var i = 0; i < Doorbell.CloseAttemptLimit + 3; i++)
        {
            doorbell.Tick(now);
            now += Doorbell.CloseRetryDelay;
        }

        Assert.Equal(DoorState.Fault, doorbell.State);
        Assert.Equal(1 + Doorbell.CloseAttemptLimit, gate.Writes.Count);
        Assert.Equal(KnockOutcome.NotClosed, doorbell.HandleTell(Tell("Brin Vale", World.Other), now));

        gate.Default = GateResult.Success;
        Assert.True(doorbell.CloseNow(now, "by hand"));
        Assert.Equal(DoorState.Closed, doorbell.State);
    }

    [Fact]
    public void ShutdownDuringFailedCloseTriesOnceMore()
    {
        doorbell.HandleTell(Alys(), T0);
        gate.Results.Enqueue(GateResult.Fail("busy"));
        doorbell.Tick(T0.AddSeconds(5));
        doorbell.Shutdown(T0.AddSeconds(5.5));
        Assert.Equal(DoorState.Closed, doorbell.State);
        Assert.Equal(3, gate.Writes.Count);
    }

    [Fact]
    public void ShutdownCloseFailureIsReportedAsFault()
    {
        doorbell.HandleTell(Alys(), T0);
        gate.Default = GateResult.Fail("logged out");
        doorbell.Shutdown(T0.AddSeconds(1));
        Assert.Equal(DoorState.Fault, doorbell.State);
        Assert.Equal(2, gate.Writes.Count);
    }

    [Fact]
    public void CloseIfOpenDoesNothingWhenClosed()
    {
        Assert.True(doorbell.CloseIfOpen(T0, "logout"));
        Assert.Empty(gate.Writes);
    }

    [Fact]
    public void CloseNowAlwaysWritesTheClosedBaseline()
    {
        Assert.True(doorbell.CloseNow(T0, "by hand"));
        Assert.Equal(new[] { 1 }, gate.Bits);
    }

    [Fact]
    public void ActivityRecordsOpenAndClose()
    {
        doorbell.HandleTell(Alys(), T0);
        doorbell.Tick(T0.AddSeconds(5));
        var kinds = doorbell.Activity.NewestFirst.Select(entry => entry.Kind).ToArray();
        Assert.Equal(new[] { ActivityKind.Closed, ActivityKind.Opened }, kinds);
    }
}
