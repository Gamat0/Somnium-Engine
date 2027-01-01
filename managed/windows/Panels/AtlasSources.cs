// SPDX-License-Identifier: MIT
using static Somnium.Windows.AtlasUi;

namespace Somnium.Windows;

internal static class AtlasUi
{
    public static readonly Color Body = Hex("#383838"), Bar = Hex("#292929"), TextColor = Hex("#dedede"),
        Dull = Hex("#bcbcbc"), SelectedColor = Hex("#2c5d87"), FocusColor = Hex("#86ccff");
    public static Label LabelFor(string text, int width, int height = 25, bool bold = false, Color? color = null)
        => Caption(text, width, height, color ?? TextColor, 12.5f, bold);
    public static Button Command(string text, int width, Action action, string? hint = null, bool main = false)
    {
        var button = Btn(text, width, action, main, hint);
        button.Height = 25; button.Font = Face(12.5f, main);
        button.TabStop = true;
        button.BackColor = main ? SelectedColor : Hex("#4b4b4b");
        button.ForeColor = TextColor;
        button.FlatAppearance.MouseOverBackColor = main ? Hex("#346da0") : Hex("#5b5b5b");
        return button;
    }
    public static TextBox Field(string value, int width)
    {
        var input = Input(value, width); input.Font = Face(12.5f); input.BackColor = Bar; input.ForeColor = TextColor; return input;
    }
    public static CheckBox Toggle(string text, int width, bool value = false) => new()
    {
        Text = text,
        Font = Face(12.5f),
        Width = width,
        Height = 24,
        FlatStyle = FlatStyle.Flat,
        ForeColor = TextColor,
        BackColor = Color.Transparent,
        Checked = value
    };
    public static Button Transport(string name, Action action, bool play = false)
    {
        var button = Command("", 34, action, name);
        button.AccessibleName = name;
        button.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(button.Enabled ? TextColor : Color.Gray);
            int cx = button.Width / 2, cy = button.Height / 2;
            if (play && button.Tag is true)
            {
                g.FillRectangle(brush, cx - 5, cy - 5, 3, 10);
                g.FillRectangle(brush, cx + 2, cy - 5, 3, 10);
                return;
            }
            int d = name == "Quadro anterior" ? -1 : 1;
            Point[] arrow = [new(cx - 4 * d, cy - 6), new(cx + 5 * d, cy), new(cx - 4 * d, cy + 6)];
            g.FillPolygon(brush, arrow);
            if (!play) g.FillRectangle(brush, cx + 6 * d, cy - 6, 2, 12);
        };
        return button;
    }
}

internal sealed class AtlasNumber : NumericUpDown
{
    readonly bool automatic;
    public AtlasNumber(string title, int limit, int value, int width, bool auto = false)
    {
        automatic = auto;
        AccessibleName = title;
        Font = Face(12.5f);
        BackColor = Bar; ForeColor = TextColor; BorderStyle = BorderStyle.FixedSingle;
        Maximum = limit; Value = value;
        Width = width;
        UpdateEditText();
        Enter += (_, _) => Select(0, Text.Length);
        if (automatic) Tips.SetToolTip(this, "Zero usa o tamanho automático.");
    }
    protected override void UpdateEditText()
    {
        base.UpdateEditText();
        if (automatic && Value == 0 && Text != "Auto") { ChangingText = true; Text = "Auto"; }
    }
}

internal sealed partial class AtlasPicker : Form
{
    sealed record Option(JsonObject Asset)
    {
        public override string ToString() => Asset.S("name");
    }
    readonly CheckedListBox list = new()
    {
        Font = Face(13),
        ForeColor = TextColor,
        BackColor = Bar,
        BorderStyle = BorderStyle.None,
        CheckOnClick = true,
        IntegralHeight = false,
        Size = new(310, 309)
    };
    readonly Label hint;
    readonly SpriteCanvas sample = new(true) { Size = new(208, 198) };
    readonly TextBox search;
    readonly Option[] choices;
    readonly List<JsonObject> checkedImages = [];
    readonly Button confirm;
    AtlasImage? shown;
    bool updating;
    public JsonObject[] Selection => checkedImages.ToArray();

    public AtlasPicker(JsonObject project)
    {
        Text = "Texturas do projeto";
        AutoScaleMode = AutoScaleMode.None; Font = Face(12.5f);
        ClientSize = new(566, 422);
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog; ShowInTaskbar = false;
        BackColor = Body; ForeColor = TextColor;
        choices = project.Objects("assets").Where(x => x.S("kind") == "image").Select(x => new Option(x)).ToArray();
        search = this.Add(Field("", 310), 12, 13);
        search.PlaceholderText = "Buscar texturas";
        search.AccessibleName = "Buscar texturas";
        this.Add(list, 12, 43);
        list.AccessibleName = "Texturas da biblioteca";
        this.Add(LabelFor("Prévia", 208, 25, true), 344, 12);
        this.Add(sample, 344, 43);
        hint = this.Add(LabelFor("Marque os quadros na ordem desejada.", 208, 95, false, Dull), 344, 241);
        this.Add(Command("Marcar visíveis", 126, () => CheckAll(true)), 12, 363);
        this.Add(Command("Desmarcar", 106, () => CheckAll(false), "Desmarca os itens visíveis."), 143, 363);
        CancelButton = this.Add(Command("Cancelar", 85, () => DialogResult = DialogResult.Cancel), 342, 380);
        confirm = this.Add(Command("Adicionar", 120, () => DialogResult = DialogResult.OK, null, true), 432, 380);
        AcceptButton = confirm;
        search.TextChanged += (_, _) => Filter();
        list.ItemCheck += (_, e) =>
        {
            if (updating || list.Items[e.Index] is not Option item) return;
            if (e.NewValue == CheckState.Checked) checkedImages.Add(item.Asset);
            else checkedImages.Remove(item.Asset);
            UpdateCount();
        };
        list.SelectedIndexChanged += (_, _) => Preview();
        Filter();
    }
    void CheckAll(bool check)
    {
        for (int i = 0; i < list.Items.Count; i++)
            if (list.GetItemChecked(i) != check) list.SetItemChecked(i, check);
    }
    void Filter()
    {
        updating = true;
        list.BeginUpdate();
        try
        {
            list.Items.Clear();
            var selected = checkedImages.ToHashSet();
            foreach (var choice in choices)
                if (choice.ToString().Contains(search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase))
                    list.Items.Add(choice, selected.Contains(choice.Asset));
        }
        finally { list.EndUpdate(); updating = false; }
        if (list.Items.Count > 0) list.SelectedIndex = 0; else Preview();
        UpdateCount();
    }
    void UpdateCount()
    {
        confirm.Enabled = checkedImages.Count != 0;
        confirm.Text = checkedImages.Count == 0 ? "Adicionar" : $"Adicionar ({checkedImages.Count})";
    }
    void Preview()
    {
        if (updating) return;
        sample.Set(null, SpriteLayout.From(null), 0);
        shown?.Dispose(); shown = null;
        if (list.SelectedItem is not Option item)
        {
            hint.Text = choices.Length == 0 ? "Este projeto ainda não contém texturas. Use PNGs locais." : "Nenhuma textura encontrada.";
            return;
        }
        try
        {
            shown = AtlasImage.FromAsset(item.Asset);
            sample.Set(shown.Pixels, SpriteLayout.From(null), 0);
            hint.Text = $"{shown.Pixels.Width} × {shown.Pixels.Height} px\n\nMarque os quadros na ordem desejada.";
        }
        catch (Exception ex) { hint.Text = ex.Message; }
    }
    protected override void Dispose(bool disposing) { if (disposing) shown?.Dispose(); base.Dispose(disposing); }
}
