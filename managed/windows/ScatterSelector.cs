// SPDX-License-Identifier: MIT
using System.ComponentModel;
namespace Somnium.Windows;

// O seletor abre a lista pesquisável dentro do inspetor. Assim uma cena
// com milhares de cópias não precisa de milhares de itens em um menu.
internal sealed class ScatterChoice : Button
{
    readonly string[] labels;
    int selected;
    internal event EventHandler? SelectedIndexChanged;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal int SelectedIndex
    {
        get => selected;
        set
        {
            int next = Math.Clamp(value, 0, labels.Length - 1);
            if (next == selected) return;
            selected = next;
            Text = labels[next];
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }
    internal IEnumerable<(int Index, string Title)> Matches(string search)
    {
        search = search.Trim();
        var comparison = CultureInfo.CurrentCulture.CompareInfo;
        for (int i = 0; i < labels.Length; ++i)
            if (search.Length == 0 || comparison.IndexOf(labels[i], search,
                CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0) yield return (i, labels[i]);
    }

    public ScatterChoice(int width, string[] labels)
    {
        this.labels = labels;
        Text = labels[0];
        Size = new(width, 24);
        FlatStyle = FlatStyle.Flat;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.ComboBox;
        BackColor = Hex("#252525");
        ForeColor = Hex("#e4e4e4");
        Font = Face(12);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        using var line = new Pen(Focused ? Hex("#729bca") : Hex("#282828"));
        g.DrawRectangle(line, 0, 0, Width - 1, Height - 1);
        PaintText(g, Text, new(4, 0, Width - 23, Height), 12, ForeColor);
        int x = Width - 12, y = Height / 2;
        g.FillPolygon(Brushes.Gainsboro, new Point[] { new(x - 4, y - 2), new(x + 4, y - 2), new(x, y + 2) });
    }
    protected override bool IsInputKey(Keys key) => key is Keys.Up or Keys.Down or Keys.Home or Keys.End || base.IsInputKey(key);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.Up: SelectedIndex--; break;
            case Keys.Down when !e.Alt: SelectedIndex++; break;
            case Keys.Home: SelectedIndex = 0; break;
            case Keys.End: SelectedIndex = labels.Length - 1; break;
            case Keys.F4: case Keys.Down: PerformClick(); break;
            default: base.OnKeyDown(e); return;
        }
        e.SuppressKeyPress = true;
    }
}

internal sealed class ScatterSelector : Panel
{
    sealed record Row(int Index, string Title)
    {
        public override string ToString() => Title;
    }
    ScatterChoice? source;
    readonly Label title, total;
    readonly ListBox list;
    readonly Control viewport;
    internal readonly TextBox Search;
    internal int Results => list.Items.Count;
    internal bool Opened => source != null;
    internal ScatterSelector(Control viewport, Size size)
    {
        this.viewport = viewport;
        Visible = false;
        Size = size;
        Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right;
        BackColor = Hex("#383838");
        title = this.Add(Caption("", 215, 27, Ink, 13, true), 13, 8);
        ModelingEditor.ButtonAt(this, "Voltar", Width - 89, 8, 76, () => Close(false), "Fechar sem escolher   •   Esc");
        Search = this.Add(Input("", Width - 26), 13, 45);
        Search.BackColor = Hex("#252525");
        Search.AccessibleName = "Buscar objeto";
        Search.PlaceholderText = "Buscar por nome ou forma";
        list = this.Add(new ListBox
        {
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 27,
            IntegralHeight = false,
            BorderStyle = BorderStyle.None,
            BackColor = Hex("#313131"),
            ForeColor = Ink,
            Font = Face(12),
            Size = new(Width - 26, Height - 124)
        }, 13, 79);
        list.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        list.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Index >= Results) return;
            var row = (Row)list.Items[e.Index];
            using var fill = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? Hex("#40668c") : list.BackColor);
            e.Graphics.FillRectangle(fill, e.Bounds);
            string prefix = row.Index == source?.SelectedIndex ? "✓   " : "      ";
            PaintText(e.Graphics, prefix + row.Title, new(5, e.Bounds.Top, e.Bounds.Width - 10, e.Bounds.Height), 12, Ink);
        };
        list.MouseClick += (_, e) =>
        {
            int index = list.IndexFromPoint(e.Location);
            if (index < 0 || e.Button != MouseButtons.Left) return;
            list.SelectedIndex = index;
            Close(true);
        };
        total = this.Add(Caption("", Width - 28, 30, Muted, 12), 14, Height - 38);
        total.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
        Search.TextChanged += (_, _) => Filter();
        Leave += (_, _) => { if (Opened) Close(false, false); };
    }

    internal void Open(ScatterChoice field)
    {
        source = field;
        title.Text = "Escolher " + field.AccessibleName?.ToLowerInvariant();
        Search.Text = "";
        Filter();
        Visible = true;
        BringToFront();
        Search.Focus();
    }
    void Filter()
    {
        if (source == null) return;
        list.BeginUpdate();
        try
        {
            list.Items.Clear();
            int selected = 0;
            foreach (var (index, label) in source.Matches(Search.Text))
            {
                if (index == source.SelectedIndex) selected = Results;
                list.Items.Add(new Row(index, label));
            }
            if (Results > 0) list.SelectedIndex = selected;
            total.Text = Results == 0 ? "Nenhum objeto encontrado." : $"{Results:N0} resultados   •   Enter para escolher";
        }
        finally { list.EndUpdate(); }
    }
    internal void Close(bool accept, bool refocus = true)
    {
        var field = source;
        source = null;
        Visible = false;
        if (accept && field != null && list.SelectedItem is Row selected) field.SelectedIndex = selected.Index;
        if (refocus) viewport.Focus();
    }
    internal bool Key(Keys key)
    {
        switch (key)
        {
            case Keys.Escape: Close(false); break;
            case Keys.Enter: if (Results != 0) Close(true); break;
            case Keys.Down when Results != 0: list.SelectedIndex = Math.Min(list.SelectedIndex + 1, Results - 1); break;
            case Keys.Up when Results != 0: list.SelectedIndex = Math.Max(list.SelectedIndex - 1, 0); break;
            default: return false;
        }
        return true;
    }
}
