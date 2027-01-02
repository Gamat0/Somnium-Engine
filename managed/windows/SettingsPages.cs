// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class SettingsDialog
{
    const int FieldX = 204;
    const AnchorStyles Wide = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

    static Button Command(string label, int width, Action run, bool primary = false)
    {
        var button = Btn(label, width, run);
        button.Height = 26;
        button.TabStop = true;
        button.ForeColor = primary ? Color.White : Chrome.Light;
        button.BackColor = primary ? Chrome.Blue : Chrome.Button;
        button.FlatAppearance.MouseOverBackColor = primary ? Chrome.Active : Chrome.Over;
        button.Font = Face(12.5f, primary);
        return button;
    }

    static TextBox Box(string value, int width, int limit = 256) => new()
    {
        Text = value,
        Width = width,
        MaxLength = limit,
        BorderStyle = BorderStyle.FixedSingle,
        ForeColor = Chrome.Light,
        BackColor = Chrome.Split,
        Font = Face(13)
    };

    static ComboBox Choice(int width) => new EditorChoice(width);

    Label Describe(string text, int y, int height = 26)
    {
        var item = page.Add(Caption(text, PageWidth - 22, height, Chrome.Text, 12.5f), 19, y);
        item.UseMnemonic = false;
        item.AutoEllipsis = true;
        item.Anchor = Wide;
        Tips.SetToolTip(item, text);
        return item;
    }

    void Section(string title, int y, int reserve = 0)
    {
        var band = page.Add(Caption(title, PageWidth - 10 - reserve, 25, Chrome.Light, 12.5f, true), 14, y);
        band.Padding = new Padding(8, 0, 0, 0);
        band.BackColor = Chrome.Head;
        band.Anchor = Wide;
    }

    void FieldName(string name, int y) =>
        page.Add(Caption(name, FieldX - 25, 24, Chrome.Text, 12.5f), 23, y);

    TextBox Edit(string label, JsonObject owner, string key, int y, int height = 0)
    {
        FieldName(label, y);
        var box = page.Add(Box(owner.S(key), PageWidth - FieldX - 8), FieldX, y + 1);
        box.Anchor = Wide;
        box.Name = key;
        if (height > 0)
        {
            box.Multiline = true;
            box.Height = height;
            box.ScrollBars = ScrollBars.Vertical;
            box.AcceptsReturn = true;
        }
        box.TextChanged += (_, _) => owner[key] = box.Text;
        return box;
    }

    NumericUpDown Number(string label, JsonObject owner, string key, int y, decimal min, decimal max,
        int decimals = 0, decimal step = 1, decimal multiplier = 1)
    {
        FieldName(label, y);
        var number = page.Add(new NumericUpDown
        {
            Name = key,
            Width = 140,
            Minimum = min,
            Maximum = max,
            DecimalPlaces = decimals,
            Increment = step,
            Value = Math.Clamp((decimal)owner.N(key) * multiplier, min, max),
            Font = Face(13),
            BackColor = Chrome.Split,
            ForeColor = Chrome.Light,
            BorderStyle = BorderStyle.FixedSingle
        }, FieldX, y + 1);
        number.ValueChanged += (_, _) =>
        {
            if (decimals == 0 && multiplier == 1) owner[key] = (int)number.Value;
            else owner[key] = (double)(number.Value / multiplier);
        };
        return number;
    }

    void General()
    {
        Section("Identificação", 14);
        Edit("Nome do projeto", Project, "name", 50);
        Edit("Autor", Project, "author", 81);
        Edit("Versão", Project, "version", 112);
        Edit("Objetivo", Project, "goal", 143, 58);
        Section("Inicialização", 218);
        FieldName("Cena inicial", 254);
        var choice = page.Add(Choice(PageWidth - FieldX - 8), FieldX, 254);
        choice.Anchor = Wide; choice.Name = "start";
        foreach (var scene in Project.Objects("scenes")) choice.Items.Add(SceneTitle(scene));
        choice.SelectedIndex = Project.Objects("scenes").ToList().FindIndex(s => s.S("id") == Project.S("start"));
        choice.SelectedIndexChanged += (_, _) =>
        {
            if (choice.SelectedIndex >= 0) Project["start"] = Project.A("scenes")[choice.SelectedIndex].S("id");
        };
        Describe("O jogo exportado começa nessa cena. A prévia do editor utiliza a cena aberta.", 285);
        Section("Dados do projeto", 329);
        FieldName("Identificador", 366);
        var id = page.Add(Box(Project.S("id"), PageWidth - FieldX - 8), FieldX, 366);
        id.ReadOnly = true; id.Anchor = Wide;
        FieldName("Modelo", 398);
        page.Add(Caption(Project.S("template", "Vazio"), 310, 24, Chrome.Light, 12.5f), FieldX, 398);
        Describe($"{Project.A("scenes").Count} cenas     ·     {Project.A("assets").Count} recursos     ·     " +
            $"{Project.A("scripts").Count} scripts C#     ·     Formato {Project.S("format")}", 431);
    }

    static readonly (int Width, int Height)[] sizes =
    [
        (320, 180), (640, 360), (854, 480), (1280, 720), (1366, 768), (1920, 1080), (2560, 1440),
        (3840, 2160), (7680, 4320), (1024, 768), (1600, 1200), (1080, 1080), (720, 1280), (1080, 1920)
    ];

    void Resolution()
    {
        Section("Resolução de referência do jogo", 14);
        FieldName("Predefinição", 51);
        var preset = page.Add(Choice(312), FieldX, 51);
        preset.Name = "preset";
        preset.Items.Add("Personalizada");
        foreach (var (w, h) in sizes) preset.Items.Add($"{w} × {h}     {Ratio(w, h)}");
        var width = Number("Largura em pixels", Project, "width", 87, 160, 7680);
        var height = Number("Altura em pixels", Project, "height", 120, 90, 4320);
        var swap = page.Add(Command("Inverter eixos", 117, () =>
        {
            decimal w = width.Value;
            width.Value = height.Value;
            height.Value = w;
        }), FieldX + 152, 101);
        var ratio = page.Add(Caption("", 320, 25, Chrome.Light, 13), FieldX, 154);
        FieldName("Proporção", 154);
        Section("Enquadramento", 201);
        var frame = page.Add(new Surface { Width = PageWidth - 14, Height = 185, BackColor = Chrome.Split }, 16, 238);
        frame.Anchor = Wide;
        frame.Resize += (_, _) => frame.Invalidate();
        frame.Paint += (_, e) =>
        {
            var (w, h) = ((int)width.Value, (int)height.Value);
            double scale = Math.Min((frame.Width - 32d) / w, (frame.Height - 32d) / h);
            var rect = new Rectangle(0, 0, Math.Max(2, (int)(w * scale)), Math.Max(2, (int)(h * scale)));
            rect.Offset((frame.Width - rect.Width) / 2, (frame.Height - rect.Height) / 2);
            using var brush = new SolidBrush(Chrome.Field);
            using var border = new Pen(Chrome.Active);
            using var thirds = new Pen(Chrome.Row);
            e.Graphics.FillRectangle(brush, rect);
            for (int i = 1; i < 3; i++)
            {
                int x = rect.Left + rect.Width * i / 3, y = rect.Top + rect.Height * i / 3;
                e.Graphics.DrawLine(thirds, x, rect.Top, x, rect.Bottom);
                e.Graphics.DrawLine(thirds, rect.Left, y, rect.Right, y);
            }
            e.Graphics.DrawRectangle(border, rect);
            TextRenderer.DrawText(e.Graphics, Ratio(w, h), Face(13, true), rect, Chrome.Light,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine);
        };
        Describe("A prévia ilustra a proporção escolhida. O tamanho da janela pode variar entre telas.", 430);
        void UpdateRatio()
        {
            int w = (int)width.Value, h = (int)height.Value;
            preset.SelectedIndex = Array.IndexOf(sizes, (w, h)) + 1;
            swap.Enabled = h >= width.Minimum && w <= height.Maximum;
            ratio.Text = Ratio(w, h) + (w == h ? "    Quadrada" : w > h ? "    Paisagem" : "    Retrato");
            frame.Invalidate();
        }
        preset.SelectionChangeCommitted += (_, _) =>
        {
            if (preset.SelectedIndex <= 0) return;
            var size = sizes[preset.SelectedIndex - 1];
            width.Value = size.Width; height.Value = size.Height;
        };
        width.ValueChanged += (_, _) => UpdateRatio();
        height.ValueChanged += (_, _) => UpdateRatio();
        UpdateRatio();
    }

    internal static string Ratio(int width, int height)
    {
        int a = width, b = height;
        while (b != 0) (a, b) = (b, a % b);
        return $"{width / a}:{height / a}";
    }

    void ColorPicker(string label, string key, int y)
    {
        FieldName(label, y);
        var chip = page.Add(new Button
        {
            Name = key,
            FlatStyle = FlatStyle.Flat,
            Width = 78,
            Height = 23,
            Cursor = Cursors.Hand,
            BackColor = Hex(Scene.S(key)),
            UseVisualStyleBackColor = false
        }, FieldX, y);
        chip.FlatAppearance.BorderColor = Chrome.Black;
        chip.FlatAppearance.MouseOverBackColor = chip.BackColor;
        var hex = page.Add(Caption(Scene.S(key), 102, 23, Chrome.Light, 13), FieldX + 91, y);
        void Pick()
        {
            using var dialog = new ColorDialog { Color = chip.BackColor, FullOpen = true };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var color = dialog.Color;
            chip.BackColor = chip.FlatAppearance.MouseOverBackColor = color;
            hex.Text = $"#{color.R:x2}{color.G:x2}{color.B:x2}";
            Scene[key] = hex.Text;
        }
        chip.Click += (_, _) => Pick();
        page.Add(Command("Escolher…", 95, Pick), FieldX + 193, y - 1);
        chip.AccessibleName = label;
    }

    void GraphicsPage()
    {
        Section("Projeto", 14);
        var shadows = page.Add(new CheckBox
        {
            Name = "shadows",
            AutoSize = true,
            Checked = Project.B("shadows"),
            ForeColor = Chrome.Light,
            Text = "Permitir sombras das luzes direcionais",
            Font = Face(12.5f)
        }, 24, 53);
        shadows.CheckedChanged += (_, _) => Project["shadows"] = shadows.Checked;
        Describe("Cada luz também precisa ter as sombras ativadas no Inspetor.", 75);
        Section("Ambiente da cena", 119);
        FieldName("Céu", 155);
        var sky = page.Add(Choice(265), FieldX, 155);
        sky.Name = "sky";
        sky.Items.AddRange(["Cor de fundo", "Lagoa", "Skybox"]);
        sky.SelectedIndex = Scene.S("sky") switch { "lagoon" => 1, "skybox" => 2, _ => 0 };
        sky.SelectedIndexChanged += (_, _) => Scene["sky"] = sky.SelectedIndex switch { 1 => "lagoon", 2 => "skybox", _ => "clear" };
        ColorPicker("Cor de fundo", "background", 192);
        ColorPicker("Luz ambiente", "ambient", 226);
        Number("Intensidade ambiente", Scene, "power", 262, 0, 100, 3, .1m);
        Number("Névoa (%)", Scene, "fog", 296, 0, 100, 2, 1, 100);
        Describe("O ambiente pertence à cena escolhida no topo. Ajuste o sol e o panorama em Luzes e efeitos.", 343);
    }

    void Audio()
    {
        Section("Volume geral", 14);
        var volume = Number("Volume do jogo (%)", Project, "volume", 53, 0, 100, 2, 1, 100);
        var bar = page.Add(new TrackBar
        {
            Minimum = 0,
            Maximum = 100,
            TickFrequency = 10,
            SmallChange = 1,
            LargeChange = 10,
            Width = PageWidth - FieldX - 8,
            Value = (int)Math.Round(volume.Value),
            Anchor = Wide
        }, FieldX, 88);
        bar.Scroll += (_, _) => volume.Value = bar.Value;
        volume.ValueChanged += (_, _) => bar.Value = (int)Math.Round(volume.Value);
        page.Add(Command("Silenciar", 98, () => volume.Value = 0), FieldX, 139);
        page.Add(Command("Padrão (75%)", 120, () => volume.Value = 75), FieldX + 105, 139);
        page.Add(Command("Máximo", 96, () => volume.Value = 100), FieldX + 232, 139);
        Describe("O volume geral afeta a reprodução dos sons do projeto. F8 alterna o áudio durante uma partida.", 183);
        Section("Recursos de som", 229);
        int sounds = Project.Objects("assets").Count(a => a.S("kind") == "audio");
        int players = Project.Objects("scenes").SelectMany(s => s.Objects("entities")).Count(e => e["sound"] != null);
        Describe($"{sounds} recursos de áudio disponíveis     ·     {players} fontes de áudio nas cenas", 270);
        Describe("Para ajustar o volume de uma fonte, abra o componente de som do objeto no Inspetor.", 302);
    }

    void Physics()
    {
        bool flat = Scene.S("mode") == "2D";
        Section("Gravidade da cena (m/s²)", 14);
        var x = Number("Gravidade X", Scene, "gravityX", 50, -1_000_000, 1_000_000, 4, .1m);
        var y = Number("Gravidade Y", Scene, "gravity", 81, -1_000_000, 1_000_000, 4, .1m);
        var z = flat ? null : Number("Gravidade Z", Scene, "gravityZ", 112, -1_000_000, 1_000_000, 4, .1m);
        void Preset(decimal value)
        {
            x.Value = 0;
            y.Value = value;
            if (z != null) z.Value = 0;
        }
        int presets = flat ? 116 : 147;
        page.Add(Command("Sem gravidade", 118, () => Preset(0)), FieldX, presets);
        page.Add(Command("Terra (−9,81)", 112, () => Preset(-9.81m)), FieldX + 125, presets);
        page.Add(Command("Clássica (−22)", 114, () => Preset(-22)), FieldX + 244, presets);
        Describe("Os atalhos ajustam Y e zeram os demais eixos da cena.", presets + 32);
        var all = page.Add(Command("Usar em todas as cenas…", 193, () =>
        {
            string axes = $"X = {x.Value:G}, Y = {y.Value:G}" + (z == null ? "" : $", Z = {z.Value:G} em 3D");
            if (MessageBox.Show(this, $"Aplicar a gravidade ({axes}) a todas as cenas?",
                "Gravidade", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            foreach (var scene in Project.Objects("scenes"))
            {
                if (scene == Scene) continue;
                scene["gravity"] = Scene.N("gravity");
                if (Scene.N("gravityX") != 0 || scene["gravityX"] != null) scene["gravityX"] = Scene.N("gravityX");
                if (!flat && scene.S("mode") == "3D" && (Scene.N("gravityZ") != 0 || scene["gravityZ"] != null))
                    scene["gravityZ"] = Scene.N("gravityZ");
            }
            Note("Gravidade ajustada em todas as cenas. Use Aplicar para confirmar.");
        }), FieldX, presets + 65);
        all.Enabled = Project.A("scenes").Count > 1;
        if (flat)
        {
            var source = Scene;
            Section("Translação 2D", 222);
            var limit = page.Add(new CheckBox
            {
                Name = "limitTranslation", AutoSize = true, Text = "Limitar translação",
                ForeColor = Chrome.Light, Font = Face(12.5f), Checked = source[PhysicsScene.Speed] != null
            }, 23, 257);
            Tips.SetToolTip(limit, PhysicsScene.LimitTip);
            var speed = page.Add(PhysicsScene.SpeedInput(source, 166, Chrome.Split, Chrome.Light,
                value => source[PhysicsScene.Speed] = value), FieldX, 255);
            speed.Enabled = limit.Checked;
            page.Add(Caption(PhysicsScene.SpeedLabel, 153, 24, Chrome.Text, 12.5f), FieldX + 178, 254);
            var hint = Describe("", 284);
            void UpdateHint()
            {
                hint.Text = limit.Checked ? PhysicsScene.SpeedHint(source.N(PhysicsScene.Speed)) :
                    "A cena está sem limite de translação.";
                Tips.SetToolTip(hint, hint.Text);
            }
            speed.TextChanged += (_, _) => UpdateHint();
            limit.CheckedChanged += (_, _) =>
            {
                PhysicsScene.LimitTranslation(source, limit.Checked);
                speed.Enabled = limit.Checked;
                if (limit.Checked) speed.Text = source.N(PhysicsScene.Speed).ToString("G", CultureInfo.CurrentCulture);
                UpdateHint();
            };
            UpdateHint();
        }
        int components = flat ? 320 : 258;
        Section("Componentes da cena", components);
        int bodies = Scene.Objects("entities").Count(e => e["collider"].S("type") == "dynamic");
        int colliders = Scene.Objects("entities").Count(e => e["collider"] != null);
        Describe($"{bodies} corpos dinâmicos     ·     {colliders} colisores", components + 36);
        Describe("Ajuste o comportamento de cada corpo e colisor no Inspetor.", components + 66);
    }
}
