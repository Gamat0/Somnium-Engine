// SPDX-License-Identifier: MIT
using System.Globalization;

namespace Somnium.Windows;

internal sealed partial class ComponentTemplatesDialog : Form
{
    const int Tile = 47, Header = 42, Footer = 70, Intro = 76, Tab = 29;
    readonly JsonObject project;
    readonly JsonObject? entity;
    readonly ComponentTemplateNames names;
    readonly Dictionary<string, string> drafts = new();
    readonly TextBox search = Field("search", "Pesquisar modelos", 100);
    readonly TextBox className = Field("className", "Nome da classe", 83);
    readonly EditorChoice categories = new(200) { Name = "category", AccessibleName = "Categoria" };
    readonly DockSurface heading = new() { TabStop = false };
    readonly DockSurface overview = new() { TabStop = false };
    readonly DockSurface list = new() { Name = "models", AccessibleName = "Modelos de componente" };
    readonly DockSurface code = new() { Name = "code", AccessibleName = "Prévia de código" };
    readonly DockSurface guide = new() { Name = "guide", AccessibleName = "Configuração do componente" };
    readonly DockSurface codeTab = new() { TabStop = false };
    readonly Surface filters = new() { BackColor = Chrome.Body };
    readonly Surface bottom = new() { BackColor = Chrome.Head };
    readonly Label message = Caption("", 100, 20, Chrome.Text, 12.5f);
    readonly Button confirm, cancel;
    ComponentTemplate[] filtered = [];
    ComponentTemplate? model;
    int codeExtent, guideExtent;
    string filename = "";
    internal ScriptSource? Chosen { get; private set; }

    public ComponentTemplatesDialog(JsonObject project, JsonObject? entity)
    {
        this.project = project;
        this.entity = entity;
        names = new ComponentTemplateNames(project);
        Text = "Modelos de componente • Somnium";
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Chrome.Black;
        ForeColor = Chrome.Light;
        Font = Face(12.5f);
        var work = SystemInformation.WorkingArea;
        MinimumSize = new(1004, 572);
        ClientSize = new(Math.Min(1180, work.Width - 36), Math.Min(696, work.Height - 56));
        SuspendLayout();
        Controls.AddRange([heading, filters, list, overview, codeTab, code, guide, bottom]);
        filters.Add(search, 32, 10);
        filters.Add(categories, 12, 41);
        filters.Paint += (_, e) => Symbols.Draw(e.Graphics, "search", 10, 13, 16, Chrome.Text);
        categories.Items.Add("Todas as categorias");
        foreach (string category in ComponentTemplates.All.Select(t => t.Category).Distinct())
            categories.Items.Add(category);
        categories.SelectedIndex = 0;
        search.PlaceholderText = "Pesquisar modelos";
        Tips.SetToolTip(search, "Pesquisar por nome, evento ou campo (Ctrl+F)");
        Tips.SetToolTip(className, "O nome da classe também será usado no arquivo .cs");
        bottom.Add(Caption("Nome da classe", 108, 23, Chrome.Light, 12.5f, true), 14, 11);
        bottom.Add(className, 124, 11);
        bottom.Add(message, 14, 39);
        message.Name = "status";
        message.UseMnemonic = false;
        confirm = bottom.Add(ActionButton("Abrir no editor C#", 162, Open, true), 0, 19);
        confirm.Name = "open";
        cancel = bottom.Add(ActionButton("Cancelar", 94, () => DialogResult = DialogResult.Cancel), 0, 19);
        cancel.Name = "cancel";
        AcceptButton = confirm;
        CancelButton = cancel;
        heading.Render = DrawHeading;
        overview.Render = DrawOverview;
        codeTab.Render = DrawCodeTab;
        list.Render = DrawList;
        code.Render = DrawCode;
        guide.Render = DrawGuide;
        list.Wheel = (d, _) => list.ScrollBy(d, filtered.Length * Tile, list.Height);
        code.Wheel = (d, _) => code.ScrollBy(d, codeExtent, code.Height);
        guide.Wheel = (d, _) => guide.ScrollBy(d, guideExtent, guide.Height);
        className.TextChanged += (_, _) => UpdateName();
        search.TextChanged += (_, _) => Filter();
        categories.SelectedIndexChanged += (_, _) => Filter();
        Resize += (_, _) => Arrange();
        Shown += (_, _) => search.Focus();
        Arrange();
        Filter();
        ResumeLayout(false);
    }

    static TextBox Field(string id, string label, int max) => new()
    {
        Name = id,
        AccessibleName = label,
        BackColor = Chrome.Split,
        ForeColor = Chrome.Light,
        Font = Face(13),
        BorderStyle = BorderStyle.FixedSingle,
        MaxLength = max
    };

    static Button ActionButton(string title, int width, Action clicked, bool primary = false)
    {
        var button = Btn(title, width, clicked, primary);
        button.Font = Face(12.5f, primary);
        button.TabStop = true;
        button.ForeColor = Chrome.Light;
        button.BackColor = primary ? Chrome.Blue : Chrome.Button;
        button.FlatAppearance.MouseOverBackColor = primary ? Chrome.Active : Chrome.Over;
        button.FlatAppearance.MouseDownBackColor = Chrome.Field;
        button.Paint += (_, e) =>
        {
            if (button.Enabled) return;
            e.Graphics.Clear(Chrome.Body);
            PaintText(e.Graphics, button.Text, button.ClientRectangle, 12.5f, Chrome.Quiet, primary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        };
        return button;
    }

    void Arrange()
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        int left = Math.Clamp(w / 4, 242, 266), right = Math.Clamp(w / 4, 252, 322);
        int y = Header + 1, x = left + 1, top = y + Intro + 1, end = h - Footer - 1;
        heading.SetBounds(0, 0, w, Header);
        filters.SetBounds(0, y, left, Intro);
        search.Width = Math.Max(40, left - 44);
        categories.Width = left - 24;
        list.SetBounds(0, top, left, end - top);
        overview.SetBounds(x, y, w - x, Intro);
        codeTab.SetBounds(x, top, w - right - x - 1, Tab);
        code.SetBounds(x, top + Tab + 1, codeTab.Width, end - top - Tab - 1);
        guide.SetBounds(w - right, top, right, end - top);
        bottom.SetBounds(0, h - Footer, w, Footer);
        confirm.Left = w - confirm.Width - 14;
        cancel.Left = confirm.Left - cancel.Width - 9;
        className.Width = Math.Clamp(cancel.Left - className.Left - 18, 100, 408);
        message.Width = cancel.Left - message.Left - 10;
        list.Clamp(filtered.Length * Tile, list.Height);
        if (model != null) Reveal(model);
    }

    void Filter()
    {
        var text = search.Text.Trim();
        string? category = categories.SelectedIndex <= 0 ? null : categories.SelectedItem?.ToString();
        bool Match(ComponentTemplate t)
        {
            if (category != null && category != t.Category) return false;
            string data = $"{t.Class} {t.Title} {t.Category} {t.Hook} {t.Description} " +
                string.Join(" ", t.Fields.Select(f => $"{f.Name} {f.Kind} {f.Tip}"));
            return text == "" || CultureInfo.CurrentCulture.CompareInfo.IndexOf(data, text,
                CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        }
        filtered = ComponentTemplates.All.Where(Match).ToArray();
        list.Offset = 0;
        Pick(model != null && filtered.Contains(model) ? model : filtered.FirstOrDefault());
    }

    void Reveal(ComponentTemplate t)
    {
        int top = Array.IndexOf(filtered, t) * Tile;
        list.Offset = Math.Max(0, Math.Min(top, Math.Max(list.Offset, top + Tile - list.Height)));
    }

    void Pick(ComponentTemplate? next)
    {
        model = next;
        className.Enabled = next != null;
        string text = next == null ? "" : drafts.GetValueOrDefault(next.Class) ?? names.Suggest(next);
        if (next != null) Reveal(next);
        if (text == className.Text) UpdateName();
        else className.Text = text;
        guide.Offset = code.Offset = 0;
        list.AccessibleDescription = next?.Title;
        heading.Invalidate();
        list.Invalidate();
        overview.Invalidate();
        guide.Invalidate();
    }

    void UpdateName()
    {
        filename = "";
        string source = "";
        if (model == null) Status("Ajuste a busca ou escolha outra categoria.", false);
        else
        {
            drafts[model.Class] = className.Text;
            try
            {
                string name = names.Validate(model, className.Text);
                filename = name + ".cs";
                source = model.Code(name);
                Status(entity == null ? "O novo script ficará na pasta Scripts do projeto." :
                    "O novo script será anexado ao objeto selecionado. Ctrl+Z desfaz o vínculo e a criação.", false);
            }
            catch (InvalidDataException ex)
            {
                source = model.Code(names.Suggest(model));
                Status(ex.Message, true);
            }
        }
        confirm.Enabled = filename != "";
        SetPreview(source);
        codeTab.Invalidate();
    }

    void Status(string text, bool error)
    {
        message.Text = text;
        message.ForeColor = error ? Chrome.Error : Chrome.Text;
    }

    void Open()
    {
        if (model == null || !confirm.Enabled) return;
        try
        {
            Chosen = names.Create(model, className.Text);
            DialogResult = DialogResult.OK;
        }
        catch (InvalidDataException ex) { Status(ex.Message, true); }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F))
        {
            search.Focus();
            search.SelectAll();
            return true;
        }
        if (!categories.DroppedDown && keyData == Keys.Escape && search.Text != "")
        {
            search.Clear();
            search.Focus();
            return true;
        }
        if ((list.Focused || search.Focused) && filtered.Length != 0 && keyData is Keys.Up or Keys.Down)
        {
            int i = Array.IndexOf(filtered, model);
            Pick(filtered[Math.Clamp(i + (keyData == Keys.Down ? 1 : -1), 0, filtered.Length - 1)]);
            return true;
        }
        if ((code.Focused || guide.Focused) && keyData is Keys.PageUp or Keys.PageDown or Keys.Down or Keys.Up)
        {
            var pane = code.Focused ? code : guide;
            int delta = keyData is Keys.PageUp or Keys.PageDown ? pane.Height - 20 : 19;
            pane.ScrollBy(keyData is Keys.Up or Keys.PageUp ? -delta : delta,
                code.Focused ? codeExtent : guideExtent, pane.Height);
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
