using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using KnockKnock.Core;
using KnockKnock.Services;

namespace KnockKnock.UI;

public sealed class MainWindow : Window
{
    private const string NearbyPopup = "##kkNearby";
    private static readonly TimeSpan NoticeTime = TimeSpan.FromSeconds(6);

    private readonly Configuration config;
    private readonly Doorbell doorbell;
    private readonly IEstateGate gate;
    private readonly PeopleFinder people;

    private IDisposable? scope;
    private string nameInput = string.Empty;
    private string worldInput = string.Empty;
    private string phraseInput;
    private string? notice;
    private bool noticeIsError;
    private DateTime noticeUntilUtc;
    private List<Person> nearby = new();

    public MainWindow(Configuration config, Doorbell doorbell, IEstateGate gate, PeopleFinder people)
        : base("Knock Knock!###KnockKnockMain", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse)
    {
        this.config = config;
        this.doorbell = doorbell;
        this.gate = gate;
        this.people = people;
        phraseInput = config.Phrase;
    }

    public override void PreDraw()
    {
        scope?.Dispose();
        scope = Look.Push();
        var scale = Look.Scale;
        ImGui.SetNextWindowSize(new Vector2(380f, 560f) * scale, ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSizeConstraints(new Vector2(360f, 320f) * scale, new Vector2(420f, 1400f) * scale);
    }

    public override void PostDraw()
    {
        scope?.Dispose();
        scope = null;
    }

    public override void Draw()
    {
        var now = DateTime.UtcNow;
        DrawHeader();
        ImGui.Dummy(new Vector2(0f, 2f * Look.Scale));
        DrawStatus(now);
        ImGui.Dummy(new Vector2(0f, 6f * Look.Scale));
        DrawWhitelist(now);
        ImGui.Dummy(new Vector2(0f, 6f * Look.Scale));
        DrawSettings();
        ImGui.Dummy(new Vector2(0f, 6f * Look.Scale));
        DrawActivity();
    }

    private void DrawHeader()
    {
        var scale = Look.Scale;
        var frame = ImGui.GetFrameHeight();
        var rowX = ImGui.GetCursorPosX();
        var avail = ImGui.GetContentRegionAvail().X;
        var start = ImGui.GetCursorScreenPos();
        var doorHeight = 20f * scale;
        Look.Door(start + new Vector2(0f, (frame - doorHeight) / 2f), doorHeight, doorbell.State == DoorState.Open);

        ImGui.SetCursorScreenPos(start + new Vector2(24f * scale, 0f));
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Look.Accent, "Knock Knock!");

        var armed = config.Armed;
        var label = armed ? "On" : "Off";
        var width = ImGui.CalcTextSize(label).X + (36f * scale) + frame + (ImGui.GetStyle().ItemSpacing.X * 2f);
        ImGui.SameLine(rowX + avail - width);
        ImGui.TextColored(armed ? Look.Ink : Look.Dim, label);
        ImGui.SameLine();
        if (Look.Switch("##kkArmed", ref armed))
        {
            doorbell.SetArmed(armed, DateTime.UtcNow);
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip(armed ? "Answering knocks" : "Not answering knocks");
        }

        ImGui.SameLine();
        if (Look.CrossButton("##kkClose"))
        {
            IsOpen = false;
        }
    }

    private void DrawStatus(DateTime now)
    {
        var scale = Look.Scale;
        var style = ImGui.GetStyle();
        var draw = ImGui.GetWindowDrawList();
        var width = ImGui.GetContentRegionAvail().X;
        var pad = 12f * scale;
        var line = ImGui.GetTextLineHeight();
        var frame = ImGui.GetFrameHeight();
        var state = doorbell.State;
        var showBar = state == DoorState.Open;
        var button = state switch
        {
            DoorState.Open => "Close now",
            DoorState.Closing or DoorState.Fault => "Retry close",
            _ => null,
        };

        var (title, detail, dot, detailColor) = Describe(now);
        var height = (pad * 2f) + (line * 2f) + (4f * scale) + (showBar ? 14f * scale : 0f);
        var top = ImGui.GetCursorScreenPos();
        draw.AddRectFilled(top, top + new Vector2(width, height), Look.U32(Look.Card), 10f * scale);
        if (state == DoorState.Open)
        {
            draw.AddRect(top, top + new Vector2(width, height), Look.U32(Look.Glow), 10f * scale, ImDrawFlags.None, 1.5f * scale);
        }

        var buttonWidth = button is null ? 0f : Look.ButtonWidth(button) + style.ItemSpacing.X;
        var textLeft = top.X + pad + (16f * scale);
        var textWidth = width - (pad * 2f) - (16f * scale) - buttonWidth;
        draw.AddCircleFilled(new Vector2(top.X + pad + (4f * scale), top.Y + pad + (line / 2f)), 4.5f * scale, Look.U32(dot));
        draw.AddText(new Vector2(textLeft, top.Y + pad), Look.U32(Look.Ink), Look.Fit(title, textWidth));
        draw.AddText(new Vector2(textLeft, top.Y + pad + line + (4f * scale)), Look.U32(detailColor), Look.Fit(detail, width - (pad * 2f) - (16f * scale)));

        if (showBar)
        {
            var barTop = new Vector2(top.X + pad, top.Y + pad + (line * 2f) + (12f * scale));
            var barSize = new Vector2(width - (pad * 2f), 5f * scale);
            draw.AddRectFilled(barTop, barTop + barSize, Look.U32(Look.Field), barSize.Y / 2f);
            var fill = barSize.X * doorbell.RemainingFraction(now);
            if (fill > 0.5f)
            {
                draw.AddRectFilled(barTop, barTop + new Vector2(fill, barSize.Y), Look.U32(Look.Accent), barSize.Y / 2f);
            }
        }

        if (button is not null)
        {
            ImGui.SetCursorScreenPos(new Vector2(top.X + width - pad - Look.ButtonWidth(button), top.Y + pad - ((frame - line) / 2f)));
            var clicked = state == DoorState.Open ? Look.AccentButton(button + "##kkCloseNow") : ImGui.Button(button + "##kkCloseNow");
            if (clicked)
            {
                doorbell.CloseNow(DateTime.UtcNow, "Closed by hand");
            }
        }

        ImGui.SetCursorScreenPos(top + new Vector2(0f, height));
        ImGui.Dummy(new Vector2(width, 0f));
    }

    private (string Title, string Detail, Vector4 Dot, Vector4 DetailColor) Describe(DateTime now)
    {
        switch (doorbell.State)
        {
            case DoorState.Open:
                return ($"Open  {doorbell.Remaining(now).TotalSeconds:0.0}s", $"Let in by {doorbell.OpenedFor}", Look.Accent, Look.Dim);
            case DoorState.Closing:
                return ("Closing...", $"Close failed, retrying ({doorbell.CloseAttempts}/{Doorbell.CloseAttemptLimit})", Look.Coral, Look.Coral);
            case DoorState.Fault:
                return ("Could not close", "Turn off Private Estate Access in Estate Settings", Look.Coral, Look.Coral);
        }

        if (doorbell.IsShutDown)
        {
            return ("Stopped", "The plugin is unloading", Look.Dim, Look.Dim);
        }

        if (!config.Armed)
        {
            return ("Off", "Switch on to answer knocks", Look.Dim, Look.Dim);
        }

        if (doorbell.Paused)
        {
            return ("Paused", "Resume with /knockknock resume", Look.Dim, Look.Dim);
        }

        if (gate.Problem() is { } problem)
        {
            return ("Closed", problem, Look.Coral, Look.Coral);
        }

        if (doorbell.LastError is { } error)
        {
            return ("Closed", error, Look.Sky, Look.Coral);
        }

        var count = config.Whitelist.Count;
        var who = count == 1 ? "1 person" : $"{count} people";
        return count == 0
            ? ("Closed", "Add someone to the list so they can knock", Look.Sky, Look.Dim)
            : ("Closed", $"Listening for \"{config.Phrase}\" from {who}", Look.Sky, Look.Dim);
    }

    private void DrawWhitelist(DateTime now)
    {
        var style = ImGui.GetStyle();
        var rowX = ImGui.GetCursorPosX();
        var avail = ImGui.GetContentRegionAvail().X;

        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Whitelist");
        ImGui.SameLine();
        ImGui.TextColored(Look.Dim, config.Whitelist.Count.ToString());

        var buttons = Look.ButtonWidth("Target") + Look.ButtonWidth("Nearby") + style.ItemSpacing.X;
        ImGui.SameLine(rowX + avail - buttons);
        if (ImGui.Button("Target"))
        {
            AddTarget(now);
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Add the player you have targeted");
        }

        ImGui.SameLine();
        if (ImGui.Button("Nearby"))
        {
            nearby = people.Nearby();
            ImGui.OpenPopup(NearbyPopup);
        }

        DrawNearbyPopup(now);

        if (config.Whitelist.Count == 0)
        {
            DrawEmpty(avail);
        }
        else
        {
            DrawRows(avail, now);
        }

        DrawManualAdd(avail, now);

        if (notice is not null && now < noticeUntilUtc)
        {
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + avail);
            ImGui.TextColored(noticeIsError ? Look.Coral : Look.Dim, notice);
            ImGui.PopTextWrapPos();
        }
    }

    private void DrawEmpty(float width)
    {
        var scale = Look.Scale;
        var draw = ImGui.GetWindowDrawList();
        var line = ImGui.GetTextLineHeight();
        var height = (line * 2f) + (22f * scale);
        var top = ImGui.GetCursorScreenPos();
        draw.AddRect(top, top + new Vector2(width, height), Look.U32(Look.Line), 10f * scale, ImDrawFlags.None, 1f * scale);
        const string First = "Nobody can knock yet.";
        const string Second = "Add your target, someone nearby, or type a name.";
        var firstSize = ImGui.CalcTextSize(First);
        var secondText = Look.Fit(Second, width - (16f * scale));
        var secondSize = ImGui.CalcTextSize(secondText);
        draw.AddText(new Vector2(top.X + ((width - firstSize.X) / 2f), top.Y + (10f * scale)), Look.U32(Look.Ink), First);
        draw.AddText(new Vector2(top.X + ((width - secondSize.X) / 2f), top.Y + (12f * scale) + line), Look.U32(Look.Dim), secondText);
        ImGui.Dummy(new Vector2(width, height));
    }

    private void DrawRows(float width, DateTime now)
    {
        var scale = Look.Scale;
        var draw = ImGui.GetWindowDrawList();
        var frame = ImGui.GetFrameHeight();
        var pad = 8f * scale;
        var worldX = width * 0.56f;
        var removeAt = -1;
        var spacing = ImGui.GetStyle().ItemSpacing;
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(spacing.X, 2f * scale));
        for (var i = 0; i < config.Whitelist.Count; i++)
        {
            var entry = config.Whitelist[i];
            var rowX = ImGui.GetCursorPosX();
            var top = ImGui.GetCursorScreenPos();
            var open = doorbell.State == DoorState.Open && string.Equals(doorbell.OpenedFor, entry.Name, StringComparison.Ordinal);
            if (open || (i % 2) == 0)
            {
                draw.AddRectFilled(top, top + new Vector2(width, frame), Look.U32(open ? Look.Glow : Look.RowTint), 7f * scale);
            }

            ImGui.SetCursorPosX(rowX + pad);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(Look.Fit(entry.Name, worldX - pad - spacing.X));
            ImGui.SameLine(rowX + worldX);
            ImGui.TextColored(Look.Dim, Look.Fit(entry.WorldName.Length > 0 ? entry.WorldName : $"World {entry.WorldId}", width - worldX - frame - spacing.X));
            ImGui.SameLine(rowX + width - frame);
            if (Look.CrossButton($"##kkRemove{i}"))
            {
                removeAt = i;
            }

            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip($"Remove {entry.Name}");
            }
        }

        ImGui.PopStyleVar();
        ImGui.Dummy(new Vector2(0f, 2f * scale));

        if (removeAt >= 0)
        {
            var removed = config.Whitelist[removeAt];
            config.Whitelist.RemoveAt(removeAt);
            config.Save();
            Notify($"Removed {removed.Display}.", false, now);
        }
    }

    private void DrawManualAdd(float width, DateTime now)
    {
        var style = ImGui.GetStyle();
        var addWidth = Look.ButtonWidth("Add");
        var fields = width - addWidth - (style.ItemSpacing.X * 2f);
        var nameWidth = MathF.Floor(fields * 0.56f);
        var submit = false;

        ImGui.SetNextItemWidth(nameWidth);
        submit |= ImGui.InputTextWithHint("##kkName", "Character name", ref nameInput, 32, ImGuiInputTextFlags.EnterReturnsTrue);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(fields - nameWidth);
        submit |= ImGui.InputTextWithHint("##kkWorld", "Home world", ref worldInput, 24, ImGuiInputTextFlags.EnterReturnsTrue);
        ImGui.SameLine();
        submit |= Look.AccentButton("Add##kkAdd");

        if (submit)
        {
            AddManual(now);
        }
    }

    private void DrawNearbyPopup(DateTime now)
    {
        if (!ImGui.BeginPopup(NearbyPopup))
        {
            return;
        }

        if (nearby.Count == 0)
        {
            ImGui.TextColored(Look.Dim, "No other players nearby.");
        }

        for (var i = 0; i < nearby.Count; i++)
        {
            var person = nearby[i];
            if (ImGui.Selectable($"{person.Name}   {person.WorldName}##kkNear{i}"))
            {
                Add(person.Name, person.WorldId, person.WorldName, now);
            }
        }

        ImGui.EndPopup();
    }

    private void DrawSettings()
    {
        if (!ImGui.CollapsingHeader("Settings##kkSettings", ImGuiTreeNodeFlags.DefaultOpen))
        {
            return;
        }

        var scale = Look.Scale;
        var label = 92f * scale;
        var rowX = ImGui.GetCursorPosX();
        var avail = ImGui.GetContentRegionAvail().X;

        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Look.Dim, "Phrase");
        ImGui.SameLine(rowX + label);
        ImGui.SetNextItemWidth(avail - label);
        ImGui.InputText("##kkPhrase", ref phraseInput, TextRules.MaxPhraseLength);
        if (ImGui.IsItemDeactivatedAfterEdit())
        {
            config.Phrase = TextRules.CleanPhrase(phraseInput);
            phraseInput = config.Phrase;
            config.Save();
        }

        var open = config.OpenSeconds;
        if (NumberRow("Open for", "##kkOpen", ref open, rowX, label, $"seconds ({SettingBounds.MinOpenSeconds}-{SettingBounds.MaxOpenSeconds})"))
        {
            config.OpenSeconds = SettingBounds.ClampOpenSeconds(open);
            config.Save();
        }

        var cooldown = config.CooldownSeconds;
        if (NumberRow("Cooldown", "##kkCooldown", ref cooldown, rowX, label, "seconds per person"))
        {
            config.CooldownSeconds = SettingBounds.ClampCooldownSeconds(cooldown);
            config.Save();
        }

        var teleport = config.AllowTeleport;
        if (ImGui.Checkbox("Keep friend teleport on##kkTeleport", ref teleport))
        {
            config.AllowTeleport = teleport;
            config.Save();
        }

        Hint("Sent with every open and close. When closed, entry is always off.", avail);

        var visitor = config.AcceptVisitorWorld;
        if (ImGui.Checkbox("Trust tells that show my world##kkVisitor", ref visitor))
        {
            config.AcceptVisitorWorld = visitor;
            config.Save();
        }

        Hint("Only for visitors whose tells show your world. A stranger with the same name on your world could then knock.", avail);
    }

    private static bool NumberRow(string text, string id, ref int value, float rowX, float label, string unit)
    {
        var scale = Look.Scale;
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Look.Dim, text);
        ImGui.SameLine(rowX + label);
        ImGui.SetNextItemWidth(96f * scale);
        var changed = ImGui.InputInt(id, ref value);
        ImGui.SameLine();
        ImGui.TextColored(Look.Dim, unit);
        return changed;
    }

    private static void Hint(string text, float width)
    {
        var indent = ImGui.GetFrameHeight() + ImGui.GetStyle().ItemInnerSpacing.X;
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + indent);
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width - indent);
        ImGui.TextColored(Look.Dim, text);
        ImGui.PopTextWrapPos();
    }

    private void DrawActivity()
    {
        var scale = Look.Scale;
        var rowX = ImGui.GetCursorPosX();
        var avail = ImGui.GetContentRegionAvail().X;
        var log = doorbell.Activity;

        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Recent");
        ImGui.SameLine();
        ImGui.TextColored(Look.Dim, log.Count.ToString());
        if (log.Count > 0)
        {
            ImGui.SameLine(rowX + avail - Look.ButtonWidth("Clear"));
            if (Look.QuietButton("Clear##kkClear"))
            {
                log.Clear();
            }
        }

        if (log.Count == 0)
        {
            ImGui.TextColored(Look.Dim, "Nothing yet. Knocks show up here.");
            return;
        }

        var draw = ImGui.GetWindowDrawList();
        var line = ImGui.GetTextLineHeight();
        var timeWidth = ImGui.CalcTextSize("00:00:00").X;
        foreach (var entry in log.NewestFirst)
        {
            var start = ImGui.GetCursorScreenPos();
            ImGui.TextColored(Look.Dim, entry.AtUtc.ToLocalTime().ToString("HH:mm:ss"));
            ImGui.SameLine(rowX + timeWidth + (18f * scale));
            draw.AddCircleFilled(new Vector2(start.X + timeWidth + (9f * scale), start.Y + (line / 2f)), 3f * scale, Look.U32(KindColor(entry.Kind)));
            ImGui.PushTextWrapPos(rowX + avail);
            ImGui.TextColored(entry.Kind == ActivityKind.Error ? Look.Coral : Look.Ink, entry.Text);
            ImGui.PopTextWrapPos();
        }
    }

    private static Vector4 KindColor(ActivityKind kind) => kind switch
    {
        ActivityKind.Opened => Look.Accent,
        ActivityKind.Closed => Look.Sky,
        ActivityKind.Error => Look.Coral,
        _ => Look.Dim,
    };

    private void AddTarget(DateTime now)
    {
        if (people.Target() is not { } person)
        {
            Notify("Target a player first.", true, now);
            return;
        }

        Add(person.Name, person.WorldId, person.WorldName, now);
    }

    private void AddManual(DateTime now)
    {
        if (!people.TryFindWorld(worldInput, out var worldId, out var worldName))
        {
            var guesses = string.IsNullOrWhiteSpace(worldInput) ? new List<string>() : people.WorldsStartingWith(worldInput).Take(3).ToList();
            Notify(guesses.Count > 0
                ? $"Unknown world. Did you mean {string.Join(", ", guesses)}?"
                : "Type the person's home world, like \"Twintania\".", true, now);
            return;
        }

        if (Add(nameInput, worldId, worldName, now))
        {
            nameInput = string.Empty;
            worldInput = string.Empty;
        }
    }

    private bool Add(string name, uint worldId, string worldName, DateTime now)
    {
        var added = WhitelistEditor.TryAdd(config.Whitelist, name, worldId, worldName, out var message);
        if (added)
        {
            config.Save();
        }

        Notify(message, !added, now);
        return added;
    }

    private void Notify(string message, bool isError, DateTime now)
    {
        notice = message;
        noticeIsError = isError;
        noticeUntilUtc = now + NoticeTime;
    }
}
