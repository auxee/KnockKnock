using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace KnockKnock.UI;

internal static class Look
{
    public static readonly Vector4 Night = Rgb(0x17, 0x15, 0x1F, 0.97f);
    public static readonly Vector4 Card = Rgb(0x22, 0x1F, 0x2E);
    public static readonly Vector4 CardHover = Rgb(0x2C, 0x28, 0x3B);
    public static readonly Vector4 CardPress = Rgb(0x37, 0x32, 0x4A);
    public static readonly Vector4 Field = Rgb(0x1C, 0x1A, 0x27);
    public static readonly Vector4 Line = Rgb(0x35, 0x30, 0x49);
    public static readonly Vector4 RowTint = Rgb(0xFF, 0xFF, 0xFF, 0.03f);
    public static readonly Vector4 Ink = Rgb(0xEF, 0xE9, 0xDD);
    public static readonly Vector4 Dim = Rgb(0x94, 0x8D, 0xA8);
    public static readonly Vector4 Accent = Rgb(0x8F, 0xD6, 0xFF);
    public static readonly Vector4 AccentHover = Rgb(0xB0, 0xE3, 0xFF);
    public static readonly Vector4 AccentPress = Rgb(0x62, 0xBC, 0xEF);
    public static readonly Vector4 OnAccent = Rgb(0x0A, 0x1E, 0x2C);
    public static readonly Vector4 Glow = Rgb(0x8F, 0xD6, 0xFF, 0.28f);
    public static readonly Vector4 Sky = Rgb(0x7F, 0xB2, 0xEE);
    public static readonly Vector4 Coral = Rgb(0xEF, 0x7A, 0x6B);

    public static float Scale => ImGuiHelpers.GlobalScale;

    public static IDisposable Push()
    {
        var scale = Scale;
        var colors = new (ImGuiCol, Vector4)[]
        {
            (ImGuiCol.WindowBg, Night),
            (ImGuiCol.ChildBg, Vector4.Zero),
            (ImGuiCol.PopupBg, Rgb(0x20, 0x1D, 0x2B, 0.98f)),
            (ImGuiCol.Border, Line),
            (ImGuiCol.BorderShadow, Vector4.Zero),
            (ImGuiCol.Text, Ink),
            (ImGuiCol.TextDisabled, Dim),
            (ImGuiCol.FrameBg, Field),
            (ImGuiCol.FrameBgHovered, CardHover),
            (ImGuiCol.FrameBgActive, CardPress),
            (ImGuiCol.Button, Card),
            (ImGuiCol.ButtonHovered, CardHover),
            (ImGuiCol.ButtonActive, CardPress),
            (ImGuiCol.Header, Card),
            (ImGuiCol.HeaderHovered, CardHover),
            (ImGuiCol.HeaderActive, CardPress),
            (ImGuiCol.CheckMark, Accent),
            (ImGuiCol.SliderGrab, Accent),
            (ImGuiCol.SliderGrabActive, AccentPress),
            (ImGuiCol.Separator, Line),
            (ImGuiCol.ScrollbarBg, Vector4.Zero),
            (ImGuiCol.ScrollbarGrab, Line),
            (ImGuiCol.ScrollbarGrabHovered, CardPress),
            (ImGuiCol.ScrollbarGrabActive, Dim),
            (ImGuiCol.TextSelectedBg, Rgb(0xE9, 0xB4, 0x4C, 0.30f)),
        };

        foreach (var (slot, color) in colors)
        {
            ImGui.PushStyleColor(slot, color);
        }

        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 12f * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 10f * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 8f * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, 10f * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.GrabRounding, 8f * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarRounding, 8f * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarSize, 6f * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 1f);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(14f, 12f) * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(9f, 5f) * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(8f, 7f) * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupBorderSize, 1f);
        return new Scope(colors.Length, 13);
    }

    public static uint U32(Vector4 color) => ImGui.GetColorU32(color);

    public static bool Switch(string id, ref bool value)
    {
        var scale = Scale;
        var size = new Vector2(36f, 20f) * scale;
        var frame = ImGui.GetFrameHeight();
        var start = ImGui.GetCursorScreenPos() + new Vector2(0f, (frame - size.Y) / 2f);
        ImGui.SetCursorScreenPos(start);
        var clicked = ImGui.InvisibleButton(id, size);
        if (clicked)
        {
            value = !value;
        }

        var hovered = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        var track = value ? (hovered ? AccentHover : Accent) : (hovered ? CardPress : Line);
        draw.AddRectFilled(start, start + size, U32(track), size.Y / 2f);
        var radius = (size.Y / 2f) - (3f * scale);
        var knobX = value ? start.X + size.X - (size.Y / 2f) : start.X + (size.Y / 2f);
        draw.AddCircleFilled(new Vector2(knobX, start.Y + (size.Y / 2f)), radius, U32(value ? OnAccent : Ink));
        return clicked;
    }

    public static bool CrossButton(string id)
    {
        var size = new Vector2(ImGui.GetFrameHeight());
        var start = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton(id, size);
        var hovered = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        if (hovered)
        {
            draw.AddRectFilled(start, start + size, U32(Rgb(0xEF, 0x7A, 0x6B, 0.16f)), size.Y / 2f);
        }

        var center = start + (size / 2f);
        var arm = 4f * Scale;
        var color = U32(hovered ? Coral : Dim);
        draw.AddLine(center - new Vector2(arm, arm), center + new Vector2(arm, arm), color, 1.6f * Scale);
        draw.AddLine(center + new Vector2(-arm, arm), center + new Vector2(arm, -arm), color, 1.6f * Scale);
        return clicked;
    }

    public static bool AccentButton(string label)
    {
        ImGui.PushStyleColor(ImGuiCol.Button, Accent);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, AccentHover);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, AccentPress);
        ImGui.PushStyleColor(ImGuiCol.Text, OnAccent);
        var clicked = ImGui.Button(label);
        ImGui.PopStyleColor(4);
        return clicked;
    }

    public static bool QuietButton(string label)
    {
        ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.Text, Dim);
        var clicked = ImGui.Button(label);
        ImGui.PopStyleColor(2);
        return clicked;
    }

    public static float ButtonWidth(string label)
        => ImGui.CalcTextSize(label).X + (ImGui.GetStyle().FramePadding.X * 2f);

    public static void Door(Vector2 topLeft, float height, bool open)
    {
        var scale = Scale;
        var draw = ImGui.GetWindowDrawList();
        var width = height * 0.68f;
        var bottomRight = topLeft + new Vector2(width, height);
        var inset = 2f * scale;
        if (open)
        {
            draw.AddRectFilled(topLeft, bottomRight, U32(Glow), 3f * scale);
            var hinge = topLeft.X + inset;
            var swing = topLeft.X + (width * 0.42f);
            draw.AddQuadFilled(
                new Vector2(hinge, topLeft.Y + inset),
                new Vector2(swing, topLeft.Y + (inset * 2.5f)),
                new Vector2(swing, bottomRight.Y - (inset * 2.5f)),
                new Vector2(hinge, bottomRight.Y - inset),
                U32(Accent));
        }
        else
        {
            draw.AddRectFilled(topLeft + new Vector2(inset), bottomRight - new Vector2(inset), U32(Card), 2f * scale);
            draw.AddCircleFilled(new Vector2(bottomRight.X - (width * 0.28f), topLeft.Y + (height * 0.55f)), 1.8f * scale, U32(Accent));
        }

        draw.AddRect(topLeft, bottomRight, U32(open ? Accent : Dim), 3f * scale, ImDrawFlags.None, 1.4f * scale);
    }

    public static string Fit(string text, float width)
    {
        if (ImGui.CalcTextSize(text).X <= width)
        {
            return text;
        }

        const string Tail = "...";
        var end = text.Length;
        while (end > 0 && ImGui.CalcTextSize(text[..end] + Tail).X > width)
        {
            end--;
        }

        return text[..end].TrimEnd() + Tail;
    }

    private static Vector4 Rgb(int r, int g, int b, float a = 1f) => new(r / 255f, g / 255f, b / 255f, a);

    private sealed class Scope : IDisposable
    {
        private readonly int colorCount;
        private readonly int varCount;
        private bool disposed;

        public Scope(int colorCount, int varCount)
        {
            this.colorCount = colorCount;
            this.varCount = varCount;
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            ImGui.PopStyleVar(varCount);
            ImGui.PopStyleColor(colorCount);
        }
    }
}
