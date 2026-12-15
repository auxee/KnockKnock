namespace KnockKnock.Core;

public enum DoorState
{
    Closed,
    Open,
    Closing,
    Fault,
}

public enum KnockOutcome
{
    WrongPhrase,
    NoSender,
    NotListed,
    WrongWorld,
    Ambiguous,
    ShutDown,
    Disarmed,
    Paused,
    NotClosed,
    Cooldown,
    GateFailed,
    Opened,
}

public sealed class Doorbell
{
    public const int CloseAttemptLimit = 5;
    public static readonly TimeSpan CloseRetryDelay = TimeSpan.FromSeconds(2);

    private readonly IDoorbellSettings settings;
    private readonly IEstateGate gate;
    private readonly Dictionary<string, DateTime> lastOpenedBySender = new(StringComparer.Ordinal);

    private int closeAttempts;
    private DateTime nextCloseAttemptUtc;

    public Doorbell(IDoorbellSettings settings, IEstateGate gate, int activityCapacity = 30)
    {
        this.settings = settings;
        this.gate = gate;
        Activity = new ActivityLog(activityCapacity);
    }

    public ActivityLog Activity { get; }

    public DoorState State { get; private set; } = DoorState.Closed;

    public bool Paused { get; private set; }

    public bool IsShutDown { get; private set; }

    public string? OpenedFor { get; private set; }

    public DateTime OpenedAtUtc { get; private set; }

    public DateTime ClosesAtUtc { get; private set; }

    public string? LastError { get; private set; }

    public int CloseAttempts => closeAttempts;

    public bool Listening => settings.Armed && !Paused && !IsShutDown;

    public TimeSpan Remaining(DateTime nowUtc)
        => State == DoorState.Open && ClosesAtUtc > nowUtc ? ClosesAtUtc - nowUtc : TimeSpan.Zero;

    public float RemainingFraction(DateTime nowUtc)
    {
        var total = (ClosesAtUtc - OpenedAtUtc).TotalMilliseconds;
        if (State != DoorState.Open || total <= 0)
        {
            return 0f;
        }

        return (float)Math.Clamp(Remaining(nowUtc).TotalMilliseconds / total, 0d, 1d);
    }

    public KnockOutcome HandleTell(TellInfo tell, DateTime nowUtc)
    {
        if (!TextRules.PhraseMatches(tell.Text, settings.Phrase))
        {
            return KnockOutcome.WrongPhrase;
        }

        if (IsShutDown)
        {
            return KnockOutcome.ShutDown;
        }

        var senderName = TextRules.Collapse(tell.SenderName);
        if (senderName.Length == 0 || tell.SenderWorldId == 0)
        {
            Activity.Add(nowUtc, ActivityKind.Ignored, "Knock without a player link ignored");
            return KnockOutcome.NoSender;
        }

        var match = WhitelistMatcher.Match(senderName, tell.SenderWorldId, tell.CurrentWorldId, settings.Entries, settings.AcceptVisitorWorld);
        switch (match.Kind)
        {
            case MatchKind.NotListed:
                Activity.Add(nowUtc, ActivityKind.Ignored, $"{senderName} is not on the list");
                return KnockOutcome.NotListed;
            case MatchKind.WrongWorld:
                Activity.Add(nowUtc, ActivityKind.Ignored, $"{senderName} knocked from a different world than {match.Entry!.Display}");
                return KnockOutcome.WrongWorld;
            case MatchKind.Ambiguous:
                Activity.Add(nowUtc, ActivityKind.Ignored, $"{senderName} shows your world, listed as {match.Entry!.Display}. Not trusted");
                return KnockOutcome.Ambiguous;
        }

        var entry = match.Entry!;
        if (!settings.Armed)
        {
            Activity.Add(nowUtc, ActivityKind.Ignored, $"{entry.Name} knocked while the doorbell was off");
            return KnockOutcome.Disarmed;
        }

        if (Paused)
        {
            Activity.Add(nowUtc, ActivityKind.Ignored, $"{entry.Name} knocked while paused");
            return KnockOutcome.Paused;
        }

        if (State != DoorState.Closed)
        {
            Activity.Add(nowUtc, ActivityKind.Ignored, State == DoorState.Open
                ? $"{entry.Name} knocked, door already open"
                : $"{entry.Name} knocked, door is not confirmed closed");
            return KnockOutcome.NotClosed;
        }

        var key = WhitelistMatcher.Key(entry);
        var cooldown = TimeSpan.FromSeconds(SettingBounds.ClampCooldownSeconds(settings.CooldownSeconds));
        if (lastOpenedBySender.TryGetValue(key, out var lastOpened) && nowUtc - lastOpened < cooldown)
        {
            var wait = Math.Ceiling((cooldown - (nowUtc - lastOpened)).TotalSeconds);
            Activity.Add(nowUtc, ActivityKind.Ignored, $"{entry.Name} is on cooldown ({wait:0}s left)");
            return KnockOutcome.Cooldown;
        }

        var result = gate.Write(true, settings.AllowTeleport);
        if (!result.Ok)
        {
            LastError = result.Message;
            Activity.Add(nowUtc, ActivityKind.Error, $"Could not open for {entry.Name}: {result.Message}");
            return KnockOutcome.GateFailed;
        }

        var seconds = SettingBounds.ClampOpenSeconds(settings.OpenSeconds);
        State = DoorState.Open;
        OpenedFor = entry.Name;
        OpenedAtUtc = nowUtc;
        ClosesAtUtc = nowUtc.AddSeconds(seconds);
        LastError = null;
        lastOpenedBySender[key] = nowUtc;
        Activity.Add(nowUtc, ActivityKind.Opened, match.Kind == MatchKind.Visitor
            ? $"Opened for {entry.Name} (visitor tell) for {seconds}s"
            : $"Opened for {entry.Name} for {seconds}s");
        return KnockOutcome.Opened;
    }

    public void Tick(DateTime nowUtc)
    {
        if (State == DoorState.Open && nowUtc >= ClosesAtUtc)
        {
            AttemptClose(nowUtc, "Closed on time", true);
        }
        else if (State == DoorState.Closing && nowUtc >= nextCloseAttemptUtc)
        {
            AttemptClose(nowUtc, "Closed after a retry", true);
        }
    }

    public bool CloseNow(DateTime nowUtc, string reason)
    {
        closeAttempts = 0;
        return AttemptClose(nowUtc, reason, true);
    }

    public bool CloseIfOpen(DateTime nowUtc, string reason)
    {
        if (State == DoorState.Closed)
        {
            return true;
        }

        closeAttempts = 0;
        return AttemptClose(nowUtc, reason, true);
    }

    public void SetArmed(bool armed, DateTime nowUtc)
    {
        if (settings.Armed == armed)
        {
            return;
        }

        settings.Armed = armed;
        settings.Save();
        Activity.Add(nowUtc, ActivityKind.Info, armed ? "Doorbell on" : "Doorbell off");
        if (!armed)
        {
            CloseIfOpen(nowUtc, "Closed because the doorbell was turned off");
        }
    }

    public void Pause(DateTime nowUtc)
    {
        if (Paused)
        {
            return;
        }

        Paused = true;
        Activity.Add(nowUtc, ActivityKind.Info, "Paused");
        CloseIfOpen(nowUtc, "Closed because the doorbell was paused");
    }

    public void Resume(DateTime nowUtc)
    {
        if (!Paused)
        {
            return;
        }

        Paused = false;
        Activity.Add(nowUtc, ActivityKind.Info, "Resumed");
    }

    public void Shutdown(DateTime nowUtc)
    {
        if (IsShutDown)
        {
            return;
        }

        IsShutDown = true;
        if (State != DoorState.Closed)
        {
            closeAttempts = 0;
            AttemptClose(nowUtc, "Closed because the plugin stopped", false);
        }
    }

    private bool AttemptClose(DateTime nowUtc, string reason, bool allowRetry)
    {
        var result = gate.Write(false, settings.AllowTeleport);
        if (result.Ok)
        {
            State = DoorState.Closed;
            OpenedFor = null;
            closeAttempts = 0;
            LastError = null;
            Activity.Add(nowUtc, ActivityKind.Closed, reason);
            return true;
        }

        closeAttempts++;
        LastError = result.Message;
        if (!allowRetry || closeAttempts >= CloseAttemptLimit)
        {
            State = DoorState.Fault;
            Activity.Add(nowUtc, ActivityKind.Error, $"Could not close: {result.Message}. Turn off Private Estate Access in Estate Settings");
            return false;
        }

        State = DoorState.Closing;
        nextCloseAttemptUtc = nowUtc + CloseRetryDelay;
        Activity.Add(nowUtc, ActivityKind.Error, $"Close failed ({closeAttempts}/{CloseAttemptLimit}): {result.Message}. Retrying");
        return false;
    }
}
