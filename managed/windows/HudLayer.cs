// SPDX-License-Identifier: MIT
using System.Drawing.Text;

namespace Somnium.Windows;

// As coordenadas dos componentes são porcentagens medidas a partir do
// centro do elemento. O bitmap só muda quando o conteúdo visível muda.
internal sealed class HudLayer : IDisposable
{
    private readonly record struct Overlay(Size Size, JsonObject Project, JsonArray Hud,
        string Prompt, string Goal, bool Aim, string Title, string Action);
    private Overlay previous;
    private Bitmap? bitmap;
    private readonly Dictionary<string, Bitmap> images = [];
    private readonly List<(RectangleF Area, string Id)> buttons = [];

    public string? Hit(Point point)
    {
        for (int i = buttons.Count - 1; i >= 0; i--)
            if (buttons[i].Area.Contains(point.X, point.Y)) return buttons[i].Id;
        return null;
    }

    public void Reset()
    {
        bitmap?.Dispose();
        bitmap = null;
        previous = default;
        buttons.Clear();
        foreach (var image in images.Values) image.Dispose();
        images.Clear();
    }

    public void Dispose() => Reset();

    public Bitmap? Draw(Size size, JsonObject project, NativeSession session, bool paused)
    {
        var state = session.State;
        bool done = state.S("status") != "playing";
        var overlay = new Overlay(size, project, session.Hud, state.S("prompt"), state.S("goal"),
            state.S("hiddenId") != "", paused ? state.S("paused") : state.S("result"),
            session.Replica && (paused || done) ? "Ver sala   F6" : paused ? state.S("resume") : done ? state.S("restart") : "");
        return Paint(overlay);
    }

    public Bitmap? Preview(Size size, JsonObject project, JsonArray items) => Paint(
        new Overlay(size, project, items, "", project.S("goal"), false, "", ""));
    private Bitmap? Paint(Overlay overlay)
    {
        var size = overlay.Size;
        var project = overlay.Project;
        if (overlay == previous) return bitmap;
        if (!ReferenceEquals(previous.Project, project)) Reset();
        previous = overlay;
        bitmap?.Dispose();
        bitmap = null;
        buttons.Clear();
        if (size.Width <= 0 || size.Height <= 0 || (overlay.Hud.Count == 0 && !overlay.Aim &&
            overlay.Prompt == "" && overlay.Goal == "" && overlay.Action == "")) return null;

        bitmap = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        float scale = Math.Min(size.Width / 1280f, size.Height / 720f);
        foreach (var item in overlay.Hud.OfType<JsonObject>())
            Component(g, item, project, size, scale);

        if (overlay.Aim && overlay.Action == "")
        {
            float r = Math.Max(2, 2.6f * scale), x = size.Width * .5f, y = size.Height * .5f;
            using var shade = new SolidBrush(Color.FromArgb(138, 0, 8, 16));
            g.FillEllipse(shade, x - r - 1, y - r - 1, 2 * r + 2, 2 * r + 2);
            g.FillEllipse(Brushes.White, x - r, y - r, 2 * r, 2 * r);
        }
        float top = Notice(g, size, overlay.Goal, scale, size.Height * .975f, false);
        Notice(g, size, overlay.Prompt, scale, Math.Min(top - 7 * scale, size.Height * .91f), true);
        if (overlay.Action != "") Dialog(g, overlay, scale);
        return bitmap;
    }

    internal void BeginCanvasPreview() => buttons.Clear();
    internal void Component(Graphics g, JsonObject item, JsonObject project, Size size, float scale)
    {
        float width = size.Width * (float)Math.Clamp(item.N("width"), 0, 500) / 100;
        float height = size.Height * (float)Math.Clamp(item.N("height"), 0, 500) / 100;
        var rect = new RectangleF(size.Width * (float)item.N("x") / 100 - width / 2,
            size.Height * (float)item.N("y") / 100 - height / 2, width, height);
        if (width < 1 || height < 1 || !rect.IntersectsWith(new RectangleF(Point.Empty, size))) return;
        string type = item.S("type");
        float radius = Math.Min(10 * scale, Math.Min(width, height) / 2);
        var ink = Hex(item.S("color", "#ffffff"));
        var background = Color.FromArgb((int)Math.Round(item.N("opacity") * 255),
            Hex(item.S("background", "#000000")));
        if (background.A > 0) Round(g, background, rect, radius);
        if (type is "bar" or "image")
        {
            using var clip = new GraphicsPath();
            clip.AddRoundedRectangle(rect, new SizeF(radius, radius));
            var save = g.Save();
            g.SetClip(clip);
            if (type == "bar")
            {
                using var fill = new SolidBrush(ink);
                double value = Math.Clamp(item.N("text"), 0, 100);
                if (value > 0) g.FillRectangle(fill, rect.X, rect.Y, width * (float)value / 100, height);
            }
            else if (ImageFor(project, item.S("asset")) is Bitmap image) g.DrawImage(image, rect);
            g.Restore(save);
            return;
        }
        if (type == "button") buttons.Add((rect, item.S("id")));
        float padding = Math.Min(12 * scale, width * .06f);
        rect.Inflate(-padding, 0);
        float font = (float)(item.N("size") * size.Width / Math.Max(1, project.N("width", 1280)));
        font = Math.Clamp(font, 10, 512);
        var align = item.S("align") switch
        {
            "left" => StringAlignment.Near,
            "right" => StringAlignment.Far,
            _ => StringAlignment.Center
        };
        Text(g, item.S("text"), rect, font, ink, align, true);
    }

    private Bitmap? ImageFor(JsonObject project, string id)
    {
        if (images.TryGetValue(id, out var image)) return image;
        string data = project.Item("assets", id).S("data");
        if (!data.StartsWith("data:image/", StringComparison.Ordinal)) return null;
        try { return images[id] = TextureDecoder.Decode(Convert.FromBase64String(data[(data.IndexOf(',') + 1)..])); }
        catch (Exception e) when (e is InvalidDataException or FormatException) { return null; }
    }

    private static Font Letter(float px, bool bold) =>
        new(bold ? "Segoe UI" : "Segoe UI Semibold", px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);

    private static void Text(Graphics g, string text, RectangleF area, float px, Color color,
                             StringAlignment align, bool bold)
    {
        if (string.IsNullOrEmpty(text)) return;
        using var style = StringFormat.GenericTypographic;
        style.Alignment = align;
        style.LineAlignment = StringAlignment.Center;
        style.Trimming = StringTrimming.EllipsisCharacter;
        style.FormatFlags &= ~(StringFormatFlags.NoClip | StringFormatFlags.LineLimit);
        using var baseFont = Letter(px, bold);
        var natural = g.MeasureString(text, baseFont, int.MaxValue, style);
        // Quando faltam poucos pixels para caber, mantenha a linha inteira.
        bool single = !text.Contains('\n') && (natural.Width <= area.Width * 1.25f || area.Height < natural.Height * 2);
        var measure = single ? natural : g.MeasureString(text, baseFont, (int)Math.Ceiling(area.Width), style);
        float ratio = Math.Min(1, Math.Min(area.Width / measure.Width,
            area.Height / (single ? px * 1.2f : measure.Height)));
        using var fitted = Letter(Math.Min(px, Math.Max(8, px * ratio)), bold);
        if (single) style.FormatFlags |= StringFormatFlags.NoWrap;
        using var brush = new SolidBrush(color);
        g.DrawString(text, fitted, brush, area, style);
    }

    private static float Notice(Graphics g, Size size, string text, float scale, float bottom, bool important)
    {
        if (text == "") return bottom;
        float px = Math.Max(important ? 13 : 12, (important ? 19 : 16) * scale);
        float pad = Math.Max(9, 19 * scale);
        using var font = Letter(px, false);
        var natural = g.MeasureString(text, font, Math.Max(1, (int)(size.Width * .9f - 2 * pad)));
        float w = Math.Min(size.Width * .9f, natural.Width + 2 * pad + 2);
        float h = Math.Min(size.Height * .25f, natural.Height + pad);
        var rect = new RectangleF((size.Width - w) / 2, bottom - h, w, h);
        Round(g, Color.FromArgb(225, 13, 23, 36), rect, 10 * scale);
        rect.Inflate(-Math.Min(pad, w * .12f), 0);
        Text(g, text, rect, px, Color.White, StringAlignment.Center, false);
        return rect.Top;
    }

    private void Dialog(Graphics g, Overlay overlay, float scale)
    {
        buttons.Clear();
        var size = overlay.Size;
        using var veil = new SolidBrush(Color.FromArgb(175, 7, 15, 29));
        g.FillRectangle(veil, 0, 0, size.Width, size.Height);
        float title = Math.Max(20, 43 * scale);
        float px = Math.Max(13, 19 * scale);
        float w = size.Width * .92f;
        using var font = Letter(title, true);
        float h = Math.Min(size.Height * .5f, g.MeasureString(overlay.Title, font, Math.Max(1, (int)w)).Height + 3);
        float gap = 19 * scale;
        float height = Math.Max(31, 49 * scale);
        float y = (size.Height - h - gap - height) / 2;
        Text(g, overlay.Title, new RectangleF((size.Width - w) / 2, y, w, h), title,
            Color.White, StringAlignment.Center, true);
        using var action = Letter(px, true);
        float width = Math.Min(w, g.MeasureString(overlay.Action, action).Width + Math.Max(30, 52 * scale));
        var button = new RectangleF((size.Width - width) / 2, y + h + gap, width, height);
        Round(g, Hex("#80d4ff"), button, 9 * scale);
        Text(g, overlay.Action, button, px, Hex("#0B1B28"), StringAlignment.Center, true);
        buttons.Add((button, "$resume"));
    }
}
