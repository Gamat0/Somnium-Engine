// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class CanvasEditor
{
    sealed record PictureChoice(string Id, string Name)
    {
        public override string ToString() => Name;
    }

    TextBox elementName = null!, content = null!;
    ComboBox typeField = null!, imageField = null!, alignment = null!;
    Label contentsLabel = null!, hint = null!, state = null!;
    NumericUpDown fontSize = null!, opacity = null!;
    Button ink = null!, background = null!;
    readonly Dictionary<string, NumericUpDown> dimensions = [];
    readonly List<Control> propertyControls = [];
    static readonly string[] TextAlignments = ["left", "center", "right"];

    static ComboBox Combo(int width, string[] labels)
    {
        var list = new ComboBox
        {
            Width = width,
            Font = Face(12),
            ForeColor = Fore,
            BackColor = InputColor,
            FlatStyle = FlatStyle.Flat,
            DropDownStyle = ComboBoxStyle.DropDownList,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 18
        };
        list.DrawItem += (_, e) =>
        {
            using var fill = new SolidBrush(e.State.HasFlag(DrawItemState.Selected) ? Chosen : InputColor);
            e.Graphics.FillRectangle(fill, e.Bounds);
            if (e.Index < 0 || e.Index >= list.Items.Count) return;
            var box = e.Bounds;
            box.X += 3; box.Width -= 6;
            PaintText(e.Graphics, list.Items[e.Index]?.ToString() ?? "", box, 12, Fore);
        };
        list.Items.AddRange(labels);
        return list;
    }

    void BuildInspector(JsonObject project)
    {
        Label Title(string text, int y) => inspector.Add(Caption(text, 231, 25, Fore, 13, true), 12, y);
        Label LabelAt(string text, int x, int y, int w = 83) =>
            inspector.Add(Caption(text, w, 22, Fore, 12), x, y);
        TextBox Edit(int x, int y, bool multiline)
        {
            var box = inspector.Add(Input("", multiline ? 230 : 166), x, y);
            box.BackColor = InputColor;
            box.ForeColor = Fore;
            box.Font = Face(13);
            box.MaxLength = 256;
            box.Multiline = multiline;
            if (multiline) { box.Height = 55; box.ScrollBars = ScrollBars.Vertical; }
            box.Leave += (_, _) => Document.EndInput();
            propertyControls.Add(box);
            return box;
        }
        NumericUpDown Number(string name, int x, int y, int width, decimal minimum, decimal maximum, int digits)
        {
            var field = inspector.Add(new NumericUpDown
            {
                Font = Face(13),
                Width = width,
                Minimum = minimum,
                Maximum = maximum,
                DecimalPlaces = digits,
                ForeColor = Fore,
                BackColor = InputColor,
                BorderStyle = BorderStyle.FixedSingle,
                AccessibleName = name
            }, x, y);
            field.Leave += (_, _) => Document.EndInput();
            propertyControls.Add(field);
            return field;
        }
        void NumericField(string name, string key, int x, int y, int total, bool length)
        {
            LabelAt(name, x, y, 23);
            var field = Number(name, x + 24, y, 86, length ? 1 : -100000, length ? total * 5 : 100000, 1);
            dimensions[key] = field;
            field.ValueChanged += (_, _) =>
            {
                if (updating) return;
                Document.Field(key, Math.Round((double)field.Value * 100 / total, 6), true);
                UpdateButtons();
            };
        }

        Title("Elemento", 5);
        LabelAt("Nome", 12, 33);
        elementName = Edit(76, 33, false);
        elementName.TextChanged += (_, _) =>
        {
            if (updating) return;
            Document.Rename(elementName.Text);
            UpdateButtons();
        };
        elementName.Leave += (_, _) =>
        {
            if (!updating && string.IsNullOrWhiteSpace(elementName.Text)) elementName.Text = Document.Active?.Name ?? "";
        };
        LabelAt("Tipo", 12, 62);
        typeField = inspector.Add(Combo(166, Titles), 76, 62);
        typeField.SelectedIndexChanged += (_, _) =>
        {
            if (updating || typeField.SelectedIndex < 0) return;
            Document.SetType(Types[typeField.SelectedIndex]);
            RefreshAll();
        };
        propertyControls.Add(typeField);

        Title("Posição e tamanho    ·    px", 99);
        NumericField("X", "x", 12, 128, Document.Resolution.Width, false);
        NumericField("Y", "y", 132, 128, Document.Resolution.Height, false);
        NumericField("L", "width", 12, 157, Document.Resolution.Width, true);
        NumericField("A", "height", 132, 157, Document.Resolution.Height, true);
        Tips.SetToolTip(dimensions["x"], "Centro do elemento em pixels a partir da esquerda");
        Tips.SetToolTip(dimensions["y"], "Centro do elemento em pixels a partir do topo");
        Tips.SetToolTip(dimensions["width"], "Largura em pixels");
        Tips.SetToolTip(dimensions["height"], "Altura em pixels");

        Title("Alinhar e distribuir", 193);
        string[] positions = ["Esquerda", "Meio", "Direita", "Topo", "Centro", "Base"];
        for (int i = 0; i < positions.Length; i++)
        {
            bool vertical = i >= 3;
            int side = i % 3 - 1;
            arrangeButtons.Add(Command(inspector, positions[i], 12 + 78 * (i % 3), 220 + 30 * (i / 3), 74,
                () => { Document.Align(vertical, side); RefreshAll(); }));
        }
        arrangeButtons.Add(Command(inspector, "Distribuir X", 12, 280, 113, () => { Document.Distribute(false); RefreshAll(); }));
        arrangeButtons.Add(Command(inspector, "Distribuir Y", 129, 280, 113, () => { Document.Distribute(true); RefreshAll(); }));
        state = LabelAt("", 12, 311, 237);
        state.ForeColor = Hex("#bdbdbd");

        contentsLabel = Title("Conteúdo", 343);
        content = Edit(12, 371, true);
        content.TextChanged += (_, _) =>
        {
            if (updating) return;
            Document.Field("text", content.Text, true);
            UpdateButtons();
        };
        imageField = inspector.Add(Combo(230, []), 12, 371);
        imageField.Items.Add(new PictureChoice("", "Sem imagem"));
        foreach (var asset in project.Objects("assets").Where(a => a.S("kind") == "image"))
            imageField.Items.Add(new PictureChoice(asset.S("id"), asset.S("name")));
        imageField.SelectedIndexChanged += (_, _) =>
        {
            if (updating || imageField.SelectedItem is not PictureChoice chosen) return;
            Document.Field("asset", chosen.Id);
            UpdateButtons();
        };
        propertyControls.Add(imageField);

        LabelAt("Fonte", 12, 436, 45);
        fontSize = Number("Tamanho da fonte", 57, 436, 67, 1, 512, 1);
        fontSize.ValueChanged += (_, _) =>
        {
            if (updating) return;
            Document.Field("size", (double)fontSize.Value, true);
            UpdateButtons();
        };
        alignment = inspector.Add(Combo(113, ["Esquerda", "Centro", "Direita"]), 129, 436);
        alignment.SelectedIndexChanged += (_, _) =>
        {
            if (updating || alignment.SelectedIndex < 0) return;
            Document.Field("align", TextAlignments[alignment.SelectedIndex]);
            UpdateButtons();
        };
        propertyControls.Add(alignment);

        ink = Command(inspector, "Cor", 12, 472, 113, () => ColorField("color"));
        background = Command(inspector, "Fundo", 129, 472, 113, () => ColorField("background"));
        propertyControls.Add(ink);
        propertyControls.Add(background);
        LabelAt("Opacidade do fundo", 12, 509, 130);
        opacity = Number("Opacidade do fundo (%)", 149, 509, 72, 0, 100, 1);
        LabelAt("%", 225, 509, 20);
        opacity.ValueChanged += (_, _) =>
        {
            if (updating) return;
            Document.Field("opacity", (double)opacity.Value / 100, true);
            UpdateButtons();
        };
        hint = inspector.Add(Caption("", 235, 65, Hex("#c4c4c4"), 12), 12, 538);
    }

    void ColorField(string key)
    {
        if (Document.Active is not { } item) return;
        using var chooser = new ColorDialog { Color = Hex(item.Data.S(key)), FullOpen = true };
        if (chooser.ShowDialog(this) != DialogResult.OK) return;
        var c = chooser.Color;
        Document.Field(key, $"#{c.R:x2}{c.G:x2}{c.B:x2}");
        RefreshFields();
        UpdateButtons();
    }

    void RefreshFields()
    {
        updating = true;
        var item = Document.Active;
        bool writable = item is { Locked: false } && Document.Selection.Count == 1;
        foreach (var c in propertyControls) c.Enabled = writable;
        var data = item?.Data;
        elementName.Text = item?.Name ?? "";
        string type = data.S("type");
        typeField.SelectedIndex = Array.IndexOf(Types, type);
        var size = Document.Resolution;
        static void Set(NumericUpDown n, double number) =>
            n.Value = Math.Clamp((decimal)number, n.Minimum, n.Maximum);
        foreach (var (key, field) in dimensions)
            Set(field, data.N(key) * (key is "x" or "width" ? size.Width : size.Height) / 100);
        state.Text = item == null ? "Escolha um elemento ou adicione um." :
            Document.Selection.Count > 1 ? $"Grupo de {Document.Selection.Count} elementos" :
            item.Locked ? "Bloqueado na hierarquia" : !item.Active ? "Inativo na hierarquia" : "Alinhar à tela do projeto";
        contentsLabel.Text = type switch { "bar" => "Valor da barra    ·    0 a 100", "image" => "Imagem do projeto", _ => "Conteúdo" };
        content.Visible = type != "image";
        content.Text = data.S("text");
        imageField.Visible = type == "image";
        imageField.SelectedIndex = imageField.Items.Cast<PictureChoice>().ToList().FindIndex(choice => choice.Id == data.S("asset"));
        Set(fontSize, data.N("size", 24));
        Set(opacity, data.N("opacity") * 100);
        fontSize.Enabled = alignment.Enabled = writable && type is "label" or "button";
        alignment.SelectedIndex = Array.IndexOf(TextAlignments, data.S("align"));
        ink.Enabled = writable && type != "image";
        void Tint(Button button, string key)
        {
            Color paint = Hex(data.S(key, "#505050"));
            button.BackColor = button.FlatAppearance.MouseOverBackColor = paint;
            button.ForeColor = paint.GetBrightness() > .55f ? Color.Black : Color.White;
        }
        Tint(ink, "color");
        Tint(background, "background");
        hint.Text = type switch
        {
            "image" => "As imagens disponíveis vêm dos recursos do projeto. Para adicionar outra, use Recursos > Importar arquivo.",
            "button" => "Associe ações ao clique pelas regras ou scripts do objeto.",
            "bar" => "Digite o valor em porcentagem ou uma variável de jogo entre chaves.",
            "label" => "Variáveis entre chaves são substituídas pelo jogo durante a execução.",
            _ => "Crie uma camada para editar sua aparência."
        };
        updating = false;
    }
}
