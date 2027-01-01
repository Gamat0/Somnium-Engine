// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Hub
{
    static readonly Color Canvas = Bg, Side = Hex("#313131"), Tile = Chrome.Body,
        Field = Well, Border = Hex("#464646"), Outline = Chrome.InputHover, Hot = Chrome.TitleHover,
        Secondary = Chrome.Text, Quiet = Muted, Selected = Blue,
        ActionBlue = ActionFill, ActionHover = Ui.ActionHover, FocusBlue = Chrome.Focus,
        Frost = Hex("#FFFFFF"), Gold = Hex("#FFD379"), Danger = Hex("#FF9AAA");
    const TextFormatFlags Centered = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
    static void TextAt(Graphics g, string text, Rectangle r, float px, Color color, bool bold = false,
        TextFormatFlags flags = TextFormatFlags.VerticalCenter)
    {
        if (r.Width < 2 || r.Height < 2) return;
        if (!flags.HasFlag(TextFormatFlags.WordBreak)) flags |= TextFormatFlags.SingleLine;
        TextRenderer.DrawText(g, text, Face(px, bold), r, color, flags | TextFormatFlags.EndEllipsis
            | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping);
    }
    static void Line(Graphics g, int x1, int y1, int x2, int y2, Color color)
    {
        using var pen = new Pen(color);
        g.DrawLine(pen, x1, y1, x2, y2);
    }
    static void Box(Graphics g, Rectangle r, Color fill, Color edge, int radius = 5)
    {
        Round(g, edge, r, radius);
        Round(g, fill, Rectangle.Inflate(r, -1, -1), radius - 1);
    }
    static void Picture(Graphics g, Image image, Rectangle r, int radius = 4)
    {
        var state = g.Save();
        using var mask = new GraphicsPath();
        mask.AddRoundedRectangle(r, new Size(radius, radius));
        g.SetClip(mask, CombineMode.Intersect);
        FillImage(g, image, r);
        g.Restore(state);
    }
    static void Glyph(Graphics g, string name, int x, int y, Color color, int size = 18)
    {
        if (name == "") return;
        var state = g.Save();
        g.TranslateTransform(x, y); g.ScaleTransform(size / 20f, size / 20f);
        using var pen = new Pen(color, 1.55f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        using var fill = new SolidBrush(color);
        void PathOf(params PointF[] points) => g.DrawLines(pen, points);
        void Rect(float a, float b, float w, float h, float radius = 2) =>
            g.DrawRoundedRectangle(pen, new RectangleF(a, b, w, h), new SizeF(radius, radius));
        switch (name)
        {
            case "tag":
                PathOf(new(2.5f, 3), new(10, 3), new(18, 11), new(11, 18), new(2.5f, 9.5f), new(2.5f, 3));
                g.FillEllipse(fill, 5, 5.5f, 3, 3); break;
            case "projects":
                PathOf(new(2, 7), new(2, 4.5f), new(3, 3.5f), new(8, 3.5f), new(10, 5.6f), new(16, 5.6f), new(17, 6.6f), new(17, 8));
                PathOf(new(2, 7), new(2, 15.4f), new(3.2f, 16.6f), new(15.8f, 16.6f), new(18.3f, 8), new(4.4f, 8), new(2.4f, 15.4f)); break;
            case "cards":
                for (int i = 0; i < 4; i++) Rect(2.5f + i % 2 * 8.8f, 2.5f + i / 2 * 8.8f, 6, 6, 1.1f);
                break;
            case "rows":
                for (int i = 0; i < 3; i++) { g.DrawLine(pen, 6.8f, 4.6f + i * 5.4f, 17, 4.6f + i * 5.4f); g.FillEllipse(fill, 2, 3.4f + i * 5.4f, 2.4f, 2.4f); }
                break;
            case "editors":
                PathOf(new(10, 1.7f), new(17.5f, 5.9f), new(17.5f, 14.1f), new(10, 18.3f), new(2.5f, 14.1f), new(2.5f, 5.9f), new(10, 1.7f));
                PathOf(new(2.5f, 5.9f), new(10, 10), new(17.5f, 5.9f)); g.DrawLine(pen, 10, 10, 10, 18); break;
            case "learn":
                PathOf(new(1.5f, 7.3f), new(10, 3), new(18.5f, 7.3f), new(10, 11.6f), new(1.5f, 7.3f));
                PathOf(new(5, 9.5f), new(5, 14.1f), new(10, 16.7f), new(15, 14.1f), new(15, 9.5f));
                g.DrawLine(pen, 18.5f, 7.5f, 18.5f, 13.6f); break;
            case "guide":
                Rect(3.6f, 2.1f, 12.6f, 15.8f); g.DrawLine(pen, 4, 14, 15.8f, 14); g.DrawLine(pen, 7, 6.5f, 13, 6.5f);
                g.DrawLine(pen, 7, 9.4f, 11, 9.4f); break;
            case "trash":
                PathOf(new(4.7f, 5.5f), new(5.7f, 17.5f), new(14.3f, 17.5f), new(15.3f, 5.5f));
                PathOf(new(7, 5.5f), new(7, 2.5f), new(13, 2.5f), new(13, 5.5f));
                g.DrawLine(pen, 2.5f, 5.5f, 17.5f, 5.5f); g.DrawLine(pen, 8.3f, 8.5f, 8.6f, 14); g.DrawLine(pen, 11.7f, 8.5f, 11.4f, 14); break;
            case "order":
                PathOf(new(3, 6.7f), new(6.3f, 3.4f), new(9.6f, 6.7f)); g.DrawLine(pen, 6.3f, 3.4f, 6.3f, 16);
                PathOf(new(10.4f, 13.3f), new(13.7f, 16.6f), new(17, 13.3f)); g.DrawLine(pen, 13.7f, 16.6f, 13.7f, 4); break;
            case "settings":
                for (int i = 0; i < 3; i++)
                {
                    int middle = i == 1 ? 13 : 7, level = 4 + 6 * i;
                    g.DrawLine(pen, 2, level, middle - 2, level); g.DrawLine(pen, middle + 2, level, 18, level);
                    g.DrawEllipse(pen, middle - 2, level - 2, 4, 4);
                }
                break;
            case "down": PathOf(new(5, 8), new(10, 13), new(15, 8)); break;
            case "ascending":
            case "descending":
                if (name == "ascending") PathOf(new(4.5f, 9), new(10, 3.5f), new(15.5f, 9));
                else PathOf(new(4.5f, 11), new(10, 16.5f), new(15.5f, 11));
                g.DrawLine(pen, 10, 4, 10, 16); break;
            case "more":
                for (int i = 0; i < 3; i++) g.FillEllipse(fill, 8.5f, 3 + i * 5.5f, 3, 3);
                break;
            case "filter":
                PathOf(new(2, 3.5f), new(18, 3.5f), new(12, 10), new(12, 15), new(8, 17), new(8, 10), new(2, 3.5f));
                break;
            case "back": PathOf(new(9, 4), new(3, 10), new(9, 16)); g.DrawLine(pen, 3, 10, 17, 10); break;
            case "favorite":
            case "starred":
                var points = Enumerable.Range(0, 10).Select(i =>
                {
                    float a = MathF.PI * i / 5, r = i % 2 == 0 ? 8.6f : 4.65f;
                    return new PointF(10 + MathF.Sin(a) * r, 10.5f - MathF.Cos(a) * r);
                }).ToArray();
                if (name == "starred") g.FillPolygon(fill, points);
                g.DrawPolygon(pen, points); break;
            default: g.Restore(state); Symbols.Draw(g, name, x, y, size, color); return;
        }
        g.Restore(state);
    }
    void Hit(string id, Rectangle r, Action action) => hits.Add((r, action, id));
    bool Active(string id) => hover == id || keyboard && selected == id;
    void ButtonAt(Graphics g, string id, Rectangle r, string text, Action action, string icon = "",
        bool primary = false, bool active = false, bool drop = false, bool enabled = true, bool danger = false)
    {
        bool hot = hover == id && enabled;
        Color color = !enabled ? Quiet : primary ? Color.White : danger ? Danger : active ? Frost : Ink;
        if (primary) Box(g, r, !enabled ? Hot : hot ? ActionHover : ActionBlue,
            enabled ? hot ? FocusBlue : Chrome.Highlight : Border, 6);
        else if (active) Box(g, r, Selected, hot ? Frost : FocusBlue, 4);
        else Box(g, r, hot ? Hot : Tile, hot ? Quiet : Outline, 4);
        int shift = icon == "" ? 0 : 23, end = drop ? 20 : 0;
        int width = TextRenderer.MeasureText(text, Face(13, true), Size.Empty, TextFormatFlags.NoPadding).Width;
        int pos = r.X + Math.Max(7, (r.Width - width - shift - end) / 2);
        if (icon != "") Glyph(g, icon, pos, r.Y + (r.Height - 18) / 2, color);
        TextAt(g, text, new(pos + shift, r.Y, r.Right - pos - shift - end - 4, r.Height), 13, color, true);
        if (drop) Glyph(g, "down", r.Right - 24, r.Y + (r.Height - 14) / 2, color, 14);
        if (enabled) Hit(id, r, action);
    }
    void Tool(Graphics g, string id, Rectangle r, string icon, Action action, bool active = false, Color? tint = null, int size = 18)
    {
        if (active || hover == id) Round(g, active ? Selected : Hot, r, 3);
        Glyph(g, icon, r.X + (r.Width - size) / 2, r.Y + (r.Height - size) / 2, tint ?? (active ? Frost : hover == id ? Ink : Secondary), size);
        Hit(id, r, action);
    }
    static void Badge(Graphics g, Rectangle r, string label, Color color, Color bg)
    { Round(g, bg, r, 5); TextAt(g, label, r, 11.5f, color, true, Centered); }
    void InputAt(Graphics g, TextBox box, Rectangle r, string placeholder = "")
    {
        Box(g, r, Field, box.Focused ? Chrome.Highlight : hover == "field-" + box.AccessibleName ? Outline : Chrome.InputBorder, 6);
        if (box.Focused) Box(g, Rectangle.Inflate(r, -1, -1), Field, Chrome.Highlight, 5);
        bool find = box == search;
        int pad = find ? 38 : 12;
        int end = find ? (r.Width > 230 ? 48 : 32) : 12;
        if (find)
        {
            Glyph(g, "search", r.X + 10, r.Y + (r.Height - 18) / 2, Secondary);
            if (box.Text != "") Tool(g, "resetQuery", new(r.Right - 33, r.Y + 4, 28, r.Height - 8), "close", () => { box.Clear(); box.Focus(); }, size: 14);
            else if (r.Width > 230 && !box.Focused) TextAt(g, "Ctrl+K", new(r.Right - 52, r.Y, 45, r.Height), 11.5f, Quiet, false, Centered);
        }
        box.PlaceholderText = placeholder;
        box.SetBounds(r.X + pad, r.Y + (r.Height - box.Height) / 2, Math.Max(42, r.Width - pad - end), box.Height);
        bool hint = find && !box.Focused && box.TextLength == 0;
        box.Visible = !hint;
        if (hint) TextAt(g, placeholder, new(r.X + pad, r.Y, r.Width - pad - (r.Width > 230 ? end : 10), r.Height), 13.5f, Secondary);
        Hit("field-" + box.AccessibleName, new(r.X, r.Y, r.Width - (find && box.TextLength > 0 ? 34 : 0), r.Height), () => { box.Visible = true; box.Focus(); });
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width < 760 || Height < 440) return;
        var g = e.Graphics; hits.Clear();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.Clear(Canvas); visibleIds = []; scrollBar = Rectangle.Empty;
        if (page == HubPage.Projects || page == HubPage.Learn || page == HubPage.Models || page == HubPage.Create && duplicate == null) search.AccessibleDescription = "Ctrl+K";
        int side = Width >= 1230 ? 208 : Width >= 1040 ? 190 : 176;
        int pad = Width >= 1230 ? 30 : 22;
        int x = side + pad, w = Width - x - pad;
        if (page != HubPage.Create) Sidebar(g, side);
        switch (page)
        {
            case HubPage.Projects: DrawProjects(g, x, w); break;
            case HubPage.Models: case HubPage.Learn: DrawModels(g, x, w); break;
            case HubPage.Create: DrawCreator(g, pad); break;
            case HubPage.Editors: DrawEditors(g, x, w); break;
            case HubPage.Options: DrawOptions(g, x, w); break;
            case HubPage.Trash: DrawTrash(g, x, w); break;
        }
        if (notice is { } msg)
        {
            var r = new Rectangle(x + (w - 510) / 2, Height - 68, 510, 50);
            Box(g, r, Hot, Quiet);
            Hit("notice", r, () => { });
            TextAt(g, msg.message, new(r.X + 16, r.Y, 336, 50), 13, Ink);
            ButtonAt(g, "undoNotice", new(r.Right - 153, r.Y + 8, 108, 34), msg.text, () => { Dismiss(); msg.run(); }, active: true);
            Tool(g, "closeNotice", new(r.Right - 39, r.Y + 8, 32, 34), "close", Dismiss);
        }
    }
    void Sidebar(Graphics g, int width)
    {
        using var pane = new SolidBrush(Side);
        g.FillRectangle(pane, 0, 0, width, Height);
        Line(g, width - 1, 0, width - 1, Height, Border);
        g.DrawImage(ImageOf("mark-small"), 17, 18, 34, 34);
        int nameWidth = width >= 190 ? 87 : 79;
        TextAt(g, "Somnium", new(59, 15, nameWidth, 39), width >= 190 ? 18 : 16, Color.White, true);
        TextAt(g, "Hub", new(59 + nameWidth, 15, width - nameWidth - 60, 39), width >= 190 ? 18 : 16, Chrome.Active);
        Line(g, 18, 61, width - 18, 61, Border);
        bool shortView = Height < 660;
        int gap = shortView ? 37 : 41, top = shortView ? 69 : 79;
        void Item(string id, string icon, string name, int y, Action go, bool active = false, string count = "")
        {
            var r = new Rectangle(8, y, width - 17, gap - 3);
            bool hot = hover == id;
            if (active || hot) Round(g, active ? (hot ? Chrome.ToggleHover : Selected) : Hot, r, 6);
            if (active) Round(g, FocusBlue, new Rectangle(r.X, y + 6, 3, r.Height - 12), 1);
            var ink = active ? Color.White : hot ? Ink : Secondary;
            int cy = y + r.Height / 2;
            Glyph(g, icon, 21, cy - 9, active ? Frost : ink, 18);
            TextAt(g, name, new(51, y, width - 63 - (count == "" ? 0 : 31), r.Height), 14, ink, active);
            if (count != "")
            {
                var number = new Rectangle(width - 48, cy - 10, 30, 20);
                Round(g, active ? Chrome.Field : Canvas, number, 6);
                TextAt(g, count, number, 12, active ? Frost : Secondary, true, Centered);
            }
            Hit(id, r, go);
        }
        Item("projects", "projects", "Projetos", top, Projects, page == HubPage.Projects, recents.Count.ToString());
        Item("editors", "editors", "Editores", top + gap, () => Navigate(HubPage.Editors), page == HubPage.Editors);
        Item("models", "cards", "Modelos", top + gap * 2, () => Navigate(HubPage.Models), page == HubPage.Models);
        Item("learn", "learn", "Aprender", top + gap * 3, () => Navigate(HubPage.Learn), page == HubPage.Learn);
        int y = top + gap * 4 + (shortView ? 5 : 15);
        Line(g, 24, y, width - 24, y, Border);
        y += shortView ? 10 : 18;
        Item("trash", "trash", "Lixeira", y, () => Navigate(HubPage.Trash), page == HubPage.Trash, trash.Count > 0 ? trash.Count.ToString() : "");
        Item("recovery", "history", "Recuperação", y + gap, app.ShowRecovery);
        if (recoverable) Round(g, Gold, new Rectangle(width - 30, y + gap + gap / 2 - 5, 7, 7), 4);
        int bottom = Height - 49;
        if (page == HubPage.Projects) TagSidebar(g, width, y + 2 * gap + 9, bottom - 2 * gap - 17);
        Item("guide", "guide", "Guia", bottom - 2 * gap - 10, app.Guide);
        Item("options", "settings", "Preferências", bottom - gap - 10, () => Navigate(HubPage.Options), page == HubPage.Options);
        Line(g, 24, bottom, width - 24, bottom, Border);
        TextAt(g, "v" + VersionName + "   ·   Windows x64", new(21, bottom, width - 32, 47), 12, Quiet);
    }
    internal static string VersionName => Application.ProductVersion.Split('+')[0];
    void Scrolling(Graphics g, int x, int y, int width, int height, int contentHeight, Action<int> draw)
    {
        viewport = Math.Max(1, height);
        maxScroll = Math.Max(0, contentHeight - viewport);
        RevealSelectionAfterResize();
        scroll = Math.Min(scroll, maxScroll);
        var clip = new Rectangle(x - 2, y, width + 4, viewport);
        int first = hits.Count;
        var state = g.Save(); g.SetClip(clip, CombineMode.Intersect);
        draw(y - scroll);
        g.Restore(state);
        for (int i = first; i < hits.Count; i++)
            hits[i] = (Rectangle.Intersect(clip, hits[i].area), hits[i].click, hits[i].label);
        if (maxScroll > 0)
        {
            int bar = Math.Clamp((int)(viewport * (double)viewport / contentHeight), Math.Min(38, viewport), viewport);
            scrollBar = new(x + width + 4, y + (int)((viewport - bar) * (double)scroll / maxScroll), 14, bar);
            Round(g, dragOrigin >= 0 ? Chrome.ThumbPressed : Chrome.Thumb, Rectangle.Inflate(scrollBar, -4, 0), 3);
        }
    }
}
