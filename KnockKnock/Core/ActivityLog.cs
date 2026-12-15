namespace KnockKnock.Core;

public enum ActivityKind
{
    Info,
    Opened,
    Closed,
    Ignored,
    Error,
}

public readonly record struct ActivityEntry(DateTime AtUtc, ActivityKind Kind, string Text);

public sealed class ActivityLog
{
    private readonly List<ActivityEntry> entries = new();

    public ActivityLog(int capacity)
    {
        Capacity = Math.Max(1, capacity);
    }

    public int Capacity { get; }

    public int Count => entries.Count;

    public IReadOnlyList<ActivityEntry> NewestFirst => Enumerable.Reverse(entries).ToList();

    public ActivityEntry? Latest => entries.Count == 0 ? null : entries[^1];

    public void Add(DateTime atUtc, ActivityKind kind, string text)
    {
        entries.Add(new ActivityEntry(atUtc, kind, text));
        if (entries.Count > Capacity)
        {
            entries.RemoveRange(0, entries.Count - Capacity);
        }
    }

    public void Clear() => entries.Clear();
}
