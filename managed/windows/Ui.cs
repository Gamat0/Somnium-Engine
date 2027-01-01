// SPDX-License-Identifier: MIT
global using System.Text.Json;
global using System.Text.Json.Nodes;
global using System.Diagnostics;
global using System.Drawing.Drawing2D;
global using System.Drawing.Imaging;
global using System.Globalization;
global using static Somnium.Windows.Ui;

namespace Somnium.Windows;

internal static class Ui
{
    public static Color Hex(string hex) => ColorTranslator.FromHtml(hex);
    // Tema Professional do UI Toolkit. As cores de aviso e sucesso também têm ícones.
    public static readonly Color Bg = Hex("#282828"), Pane = Hex("#3C3C3C"), Well = Hex("#2A2A2A"),
        Raised = Hex("#585858"), Muted = Hex("#BDBDBD"), Ink = Hex("#EEEEEE"), Accent = Hex("#81B4FF"),
        Stroke = Hex("#505050"), Blue = Hex("#2C5D87"), Success = Hex("#91D6A0"), Warn = Hex("#F4BC02");
    public static readonly Color ActionFill = Blue, ActionHover = Hex("#3A79BB"),
        ControlHover = Hex("#676767"), ControlPressed = Hex("#46607C");
    public static string Root => AppContext.BaseDirectory;
    public static string Library(string file) => Path.Combine(Root, "Library", file);
    public static string Id() => Guid.NewGuid().ToString("N");
    public static string S(this JsonNode? n, string key, string fallback = "") => n?[key]?.ToString() ?? fallback;
    public static double N(this JsonNode? n, string key, double fallback = 0) =>
        double.TryParse(n.S(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : fallback;
    public static bool B(this JsonNode? n, string key, bool fallback = false) => bool.TryParse(n.S(key), out bool b) ? b : fallback;
    public static JsonArray A(this JsonNode? n, string key) => (JsonArray?)n?[key] ?? [];
    public static IEnumerable<JsonObject> Objects(this JsonNode? n, string key) => n.A(key).OfType<JsonObject>();
    public static JsonObject? Item(this JsonNode? n, string key, string id) => n.Objects(key).FirstOrDefault(o => o.S("id") == id);
    public static JsonObject Read(string path)
    {
        if (new FileInfo(path).Length > 96L * 1024 * 1024) throw new IOException("O arquivo excede 96 MiB.");
        return JsonNode.Parse(File.ReadAllText(path))?.AsObject() ?? throw new InvalidDataException("Arquivo vazio.");
    }

    static readonly Dictionary<(float, bool, string), Font> fonts = new();
    public static Font Face(float px = 14, bool bold = false, string family = "Segoe UI")
    {
        if (!fonts.TryGetValue((px, bold, family), out var font))
            fonts[(px, bold, family)] = font = new Font(family, px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        return font;
    }
    public static Label Caption(string text, int width = 160, int height = 30, Color? color = null, float px = 13, bool bold = false)
        => new()
        {
            Text = text,
            AutoEllipsis = true,
            ForeColor = color ?? Ink,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = Face(px, bold),
            Size = new Size(width, height),
            Margin = Padding.Empty
        };
    public static TextBox Input(string text, int width = 140) => new()
    { Text = text, Width = width, BackColor = Well, ForeColor = Ink, BorderStyle = BorderStyle.FixedSingle, Font = Face(14) };
    public static Button Btn(string text, int width, Action click, bool primary = false, string? tip = null)
    {
        var b = new Button
        {
            Text = text,
            Size = new Size(width, 31),
            FlatStyle = FlatStyle.Flat,
            UseVisualStyleBackColor = false,
            TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.Hand,
            BackColor = primary ? ActionFill : Raised,
            ForeColor = primary ? Color.White : Ink,
            Font = Face(13, primary),
            Margin = new Padding(2, 0, 2, 0),
            TabStop = false
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = primary ? ActionHover : ControlHover;
        b.FlatAppearance.MouseDownBackColor = primary ? Hex("#174A87") : ControlPressed;
        b.Click += (_, _) => click();
        if (tip != null) Tips.SetToolTip(b, tip);
        return b;
    }
    public static readonly ToolTip Tips = CreateTips();
    static ToolTip CreateTips()
    {
        var tips = new ToolTip { ShowAlways = true, StripAmpersands = false };
        if (SystemInformation.HighContrast) return tips;
        tips.OwnerDraw = true;
        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding |
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl;
        tips.Popup += (_, e) =>
        {
            if (e.AssociatedControl is not { } control) return;
            var text = tips.GetToolTip(control);
            if (string.IsNullOrEmpty(text)) return;
            var size = TextRenderer.MeasureText(text, Face(12.5f), new Size(420, int.MaxValue), flags);
            e.ToolTipSize = new(Math.Min(size.Width, 420) + 18, Math.Min(size.Height, 290) + 12);
        };
        tips.Draw += (_, e) =>
        {
            e.Graphics.Clear(Well);
            var rect = e.Bounds;
            using var pen = new Pen(ControlHover);
            e.Graphics.DrawRectangle(pen, rect.Left, rect.Top, rect.Width - 1, rect.Height - 1);
            TextRenderer.DrawText(e.Graphics, e.ToolTipText, Face(12.5f), Rectangle.Inflate(rect, -8, -5),
                Ink, flags | TextFormatFlags.EndEllipsis);
        };
        return tips;
    }
    public static T Add<T>(this Control c, T child, int x, int y) where T : Control
    {
        child.Location = new Point(x, y);
        c.Controls.Add(child);
        return child;
    }
    public static void Empty(Control c)
    {
        while (c.Controls.Count > 0) c.Controls[c.Controls.Count - 1].Dispose();
    }
    public static void FillImage(Graphics g, Image image, Rectangle target)
    {
        double scale = Math.Max(target.Width / (double)image.Width, target.Height / (double)image.Height);
        float w = (float)(target.Width / scale), h = (float)(target.Height / scale);
        g.DrawImage(image, target, (image.Width - w) * 0.5f, (image.Height - h) * 0.5f, w, h, GraphicsUnit.Pixel);
    }
    public static void PaintText(Graphics g, string s, Rectangle rect, float px, Color color, bool strong = false,
        TextFormatFlags alignment = TextFormatFlags.Left | TextFormatFlags.VerticalCenter)
    {
        TextRenderer.DrawText(g, s, Face(px, strong), rect, color, alignment | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
    public static void Round(Graphics g, Color color, RectangleF rect, float r = 7)
    {
        if (rect.Width <= 0 || rect.Height <= 0) return;
        using var b = new SolidBrush(color);
        r = Math.Min(r, Math.Min(rect.Height, rect.Width) / 2);
        g.FillRoundedRectangle(b, rect, new SizeF(r, r));
    }
    public static string? Ask(Form owner, string title, string value, bool multi = false)
    {
        using var dlg = new Form
        {
            Text = title,
            StartPosition = FormStartPosition.CenterParent,
            ShowInTaskbar = false,
            Size = multi ? new Size(760, 630) : new Size(448, 187),
            MinimizeBox = false,
            MaximizeBox = multi,
            FormBorderStyle = multi ? FormBorderStyle.Sizable : FormBorderStyle.FixedDialog,
            BackColor = Pane,
            ForeColor = Ink
        };
        dlg.Add(Caption(title, 380, 28, Ink, 15, true), 18, 9);
        var box = dlg.Add(Input(value, dlg.ClientSize.Width - 36), 18, 44);
        box.Multiline = multi;
        if (multi)
        {
            box.Height = dlg.ClientSize.Height - 108;
            box.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            box.ScrollBars = ScrollBars.Both;
            box.Font = Face(15, false, "Consolas");
            box.AcceptsReturn = box.AcceptsTab = true;
            box.WordWrap = false;
            box.MaxLength = 0;
        }
        var ok = dlg.Add(Btn("Confirmar", 108, () => dlg.DialogResult = DialogResult.OK, true), dlg.ClientSize.Width - 126, dlg.ClientSize.Height - 48);
        var cancel = dlg.Add(Btn("Cancelar", 100, () => dlg.DialogResult = DialogResult.Cancel), ok.Left - 110, ok.Top);
        ok.Anchor = cancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        dlg.CancelButton = cancel;
        if (!multi) dlg.AcceptButton = ok;
        dlg.Shown += (_, _) => { box.Focus(); if (!multi) box.SelectAll(); else box.SelectionLength = 0; };
        return dlg.ShowDialog(owner) == DialogResult.OK ? box.Text.Trim() : null;
    }
}

internal class Surface : Panel
{
    public Surface() { DoubleBuffered = true; Margin = Padding.Empty; BackColor = Pane; }
}

internal sealed class DirectView : Panel
{
    public DirectView()
    {
        SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Selectable, true);
        TabStop = true;
    }
    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e) => base.OnPaint(e);
}
