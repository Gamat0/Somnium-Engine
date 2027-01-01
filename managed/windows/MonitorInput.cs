// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// A lista de referências usa IDs. Objetos homônimos continuam distintos.
internal sealed class MonitorInput : Surface
{
    readonly TextBox text;
    readonly EditorChoice choice;
    string[] ids = [];
    string original = "";
    bool selecting, binding;
    public string Raw => selecting ? choice.SelectedIndex < 0 ? "" : ids[choice.SelectedIndex] : text.Text;
    public bool Dirty => Raw != original;
    public event Action? Edited;
    public event Action? Accept;

    public MonitorInput(string name, int width)
    {
        Name = name;
        BackColor = Chrome.Body;
        Size = new Size(width, 50);
        text = this.Add(new TextBox
        {
            Name = name + "Text",
            MaxLength = 4096,
            Width = width,
            Font = Face(13),
            BackColor = Chrome.Split,
            ForeColor = Chrome.Light,
            BorderStyle = BorderStyle.FixedSingle,
            ShortcutsEnabled = true
        }, 0, 0);
        choice = this.Add(new EditorChoice(width) { Name = name + "Choice", Visible = false }, 0, 0);
        text.TextChanged += (_, _) => { if (!binding) Edited?.Invoke(); };
        choice.SelectedIndexChanged += (_, _) => { if (!binding) Edited?.Invoke(); };
        text.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter || text.Multiline && !e.Control) return;
            e.SuppressKeyPress = true;
            if (!text.ReadOnly) Accept?.Invoke();
        };
    }

    public void Editable(bool value)
    {
        text.ReadOnly = !value;
        choice.Enabled = value;
    }

    public void Bind(LiveValue? member, JsonObject scene)
    {
        binding = true;
        try
        {
            selecting = member?.Kind is "GameObject" or "bool";
            text.Visible = !selecting;
            choice.Visible = selecting;
            if (selecting)
            {
                List<string> names = [];
                string picked;
                if (member!.Kind == "bool")
                {
                    ids = ["false", "true"];
                    names.AddRange(["Falso", "Verdadeiro"]);
                    picked = member.Value.GetValue<bool>() ? "true" : "false";
                }
                else
                {
                    picked = member.Value.ToString();
                    var objects = scene.Objects("entities").ToArray();
                    var items = new List<string> { "" };
                    names.Add("Nenhum");
                    foreach (var entity in objects)
                    {
                        string id = entity.S("id");
                        items.Add(id);
                        names.Add(entity.S("name") + "  ·  " + id[..Math.Min(8, id.Length)]);
                    }
                    if (!items.Contains(picked)) { items.Add(picked); names.Add("(ausente) " + picked); }
                    ids = items.ToArray();
                }
                choice.BeginUpdate();
                choice.Items.Clear();
                choice.Items.AddRange(names.ToArray());
                choice.SelectedIndex = Array.IndexOf(ids, picked);
                choice.EndUpdate();
            }
            else
            {
                text.Multiline = member?.Kind == "string";
                text.ScrollBars = text.Multiline ? ScrollBars.Vertical : ScrollBars.None;
                text.Width = Width;
                if (text.Multiline) text.Height = Height;
                text.PlaceholderText = member?.IsNull == true ? "null" : "";
                text.Text = member?.IsNull == true ? "" : member?.Display() ?? "";
                text.SelectionStart = 0;
            }
            original = Raw;
        }
        finally { binding = false; }
    }
}

internal sealed class MonitorPlot : Surface
{
    const int Limit = 96;
    readonly List<(int frame, double value)> points = [];
    string title = "", latest = "";

    public MonitorPlot()
    {
        BackColor = Chrome.Field;
        ResizeRedraw = true;
        Name = "plot";
    }

    public void Observe(int frame, LiveValue? member, JsonObject scene, bool reset)
    {
        if (reset) points.Clear();
        bool plot = member is { Ordered: true, Complete: true };
        if (plot && double.TryParse(member!.Value.ToString(), NumberStyles.Float,
                CultureInfo.InvariantCulture, out var n) && double.IsFinite(n))
        {
            if (points.Count == 0 || points[^1] != (frame, n))
            {
                if (points.Count == Limit) points.RemoveAt(0);
                points.Add((frame, n));
            }
        }
        else points.Clear();
        title = points.Count == 0 ? "Valor atual" : "Amostras recentes";
        latest = member?.Display(scene) ?? "Selecione um campo.";
        Tips.SetToolTip(this, latest);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Height < 35 || Width < 100) return;
        var g = e.Graphics;
        PaintText(g, title, new(10, 3, Width - 20, 24), 12, Chrome.Text, true);
        if (points.Count == 0 || Height < 72)
        {
            PaintText(g, latest, new(10, 26, Width - 20, Height - 32), 13, Chrome.Light,
                false, TextFormatFlags.WordBreak);
            return;
        }
        PaintText(g, latest, new(130, 3, Width - 140, 24), 12, Chrome.Light, false,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        var bounds = new Rectangle(12, 32, Width - 24, Height - 58);
        using var grid = new Pen(Chrome.Body);
        using var line = new Pen(Hex("#74B7E3"), 1.8f);
        using var marker = new SolidBrush(Hex("#9BD4F8"));
        for (int i = 0; i <= 4; ++i)
        {
            int y = bounds.Top + i * bounds.Height / 4;
            g.DrawLine(grid, bounds.Left, y, bounds.Right, y);
        }
        double min = points.Min(p => p.value), max = points.Max(p => p.value);
        double scale = Math.Max(Math.Abs(min), Math.Abs(max));
        double Normal(double value) => min == max || scale == 0 || max / scale == min / scale ? .5 :
            (value / scale - min / scale) / (max / scale - min / scale);
        int span = points[^1].frame - points[0].frame;
        PointF[] values = points.Select((p, i) => new PointF(
            bounds.Left + bounds.Width * (span > 0 ? (p.frame - points[0].frame) / (float)span : i / (float)Math.Max(1, points.Count - 1)),
            (float)(bounds.Bottom - Normal(p.value) * bounds.Height))).ToArray();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (values.Length > 1) g.DrawLines(line, values);
        g.FillEllipse(marker, values[^1].X - 3, values[^1].Y - 3, 6, 6);
        PaintText(g, $"Q {points[0].frame} – {points[^1].frame}", new(10, Height - 22, 112, 20), 11.5f, Chrome.Quiet);
        PaintText(g, $"Mín. {min:G4}   Máx. {max:G4}", new(120, Height - 22, Width - 130, 20),
            11.5f, Chrome.Text, false, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
    }
}
