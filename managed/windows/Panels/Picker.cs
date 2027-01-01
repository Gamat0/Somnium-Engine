// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    static readonly CompareInfo matcher = CultureInfo.GetCultureInfo("pt-BR").CompareInfo;
    static bool SearchMatch(string name, string pattern)
    {
        foreach (string word in pattern.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (matcher.IndexOf(name, word, CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreCase) < 0) return false;
        return true;
    }
    void PickCommand(string title, string hint, IEnumerable<(string name, Action run)> options, int width = 588, Form? owner = null)
    {
        if (!CanEdit) return;
        using var dialog = new Form
        {
            Text = title,
            StartPosition = FormStartPosition.CenterParent,
            ShowInTaskbar = false,
            ClientSize = new Size(width, 441),
            BackColor = Chrome.Line,
            ForeColor = Chrome.Text,
            MinimizeBox = false,
            MaximizeBox = false,
            AutoScaleMode = AutoScaleMode.None,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            KeyPreview = true
        };
        var filter = dialog.Add(Input("", width - 22), 11, 11); filter.PlaceholderText = hint; filter.AccessibleName = hint;
        if (Automated) { dialog.StartPosition = FormStartPosition.Manual; dialog.Location = new Point(-16000, -16000); }
        filter.BackColor = Chrome.Field; filter.ForeColor = Chrome.Light;
        var matches = dialog.Add(new ListBox
        {
            Size = new Size(width - 4, 374),
            BackColor = Chrome.Body,
            ForeColor = Chrome.Light,
            Font = Face(13),
            ItemHeight = 25,
            BorderStyle = BorderStyle.None,
            IntegralHeight = false,
            DrawMode = DrawMode.OwnerDrawFixed
        }, 2, 42);
        var note = dialog.Add(Caption("", width - 18, 21, Chrome.Quiet, 12), 11, 417);
        var all = options.ToList();
        List<(string name, Action run)> visible = [];
        void Rebuild()
        {
            visible = all.Where(x => SearchMatch(x.name, filter.Text)).Take(500).ToList();
            matches.BeginUpdate(); matches.Items.Clear(); matches.Items.AddRange(visible.Select(t => t.name).ToArray());
            if (visible.Count > 0) matches.SelectedIndex = 0; matches.EndUpdate();
            note.Text = visible.Count == 0 ? "Nenhum resultado." : $"{visible.Count} itens    ·    ↑ ↓  Escolher      Enter  Abrir      Esc  Fechar";
        }
        matches.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Index >= visible.Count) return;
            bool hot = (e.State & DrawItemState.Selected) != 0;
            using var fill = new SolidBrush(hot ? Chrome.Blue : e.Index % 2 == 1 ? Chrome.Row : Chrome.Body);
            e.Graphics.FillRectangle(fill, e.Bounds);
            string name = visible[e.Index].name;
            string icon = name.Split('/')[0].Trim() switch
            {
                "C#" or "Scripts" or "Extensão" => "script",
                "Objeto" or "Malha" => "mesh",
                "Cena" => "scene",
                "Material" => "material",
                "Prefab" => "prefab",
                "Recurso" => "image",
                "Animação" => "animation",
                "Tutorial" => "book",
                "Adicionar" => "plus",
                "Física" => "collider",
                "Interface" => "ui",
                "Áudio" => "sound",
                "Luz" => "light",
                "Câmera" => "camera",
                "Colar" => "copy",
                _ => "settings"
            };
            Symbols.Draw(e.Graphics, icon, 8, e.Bounds.Top + 4, 17);
            TextRenderer.DrawText(e.Graphics, name, e.Font, new Rectangle(32, e.Bounds.Top, e.Bounds.Width - 42, e.Bounds.Height),
                hot ? Color.White : Chrome.Light, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };
        Rebuild(); filter.TextChanged += (_, _) => Rebuild();
        dialog.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) dialog.DialogResult = DialogResult.Cancel;
            else if (e.KeyCode == Keys.Enter && matches.SelectedIndex >= 0) dialog.DialogResult = DialogResult.OK;
            else if ((e.KeyCode == Keys.Up || e.KeyCode == Keys.Down) && visible.Count > 0)
                matches.SelectedIndex = Math.Clamp(matches.SelectedIndex + (e.KeyCode == Keys.Up ? -1 : 1), 0, visible.Count - 1);
            else return; e.SuppressKeyPress = true;
        };
        matches.MouseClick += (_, e) => { if (matches.IndexFromPoint(e.Location) >= 0) dialog.DialogResult = DialogResult.OK; };
        if (dialog.ShowDialog(owner ?? this) == DialogResult.OK && matches.SelectedIndex >= 0) visible[matches.SelectedIndex].run();
    }
}
