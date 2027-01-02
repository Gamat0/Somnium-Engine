// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class EffectsEditor
{
    int row;
    Surface? gradient;
    void BuildInspector()
    {
        syncing = true;
        inspector.SuspendLayout();
        try
        {
            for (int i = 0; i < tabs.Length; ++i) tabs[i].BackColor = i == (int)section ? BlueTint : Body;
            gradient = null;
            inspector.AutoScrollPosition = Point.Empty;
            Empty(inspector);
            row = 7;
            var target = Session.Target;
            switch (section)
            {
                case Section.World: EnvironmentFields(); break;
                case Section.Light: LightFields(target); break;
                case Section.Particles: EmitterFields(target); break;
                case Section.Surface: SurfaceFields(target); break;
            }
            inspector.AutoScrollMinSize = new Size(0, row + 6);
        }
        finally { inspector.ResumeLayout(true); syncing = false; }
    }

    void Heading(string text)
    {
        inspector.Add(Caption(text, 295, 25, TextColor, 13, true), 12, row);
        row += 29;
    }
    void Note(string text, int height = 48, bool warn = false)
    {
        var label = inspector.Add(Caption(text, 296, height, warn ? Amber : Quiet, 12), 12, row);
        Tips.SetToolTip(label, text);
        row += height + 4;
    }
    void WideCommand(string text, Action task, bool main = false)
    {
        Command(inspector, text, 12, row, 295, task, main);
        row += 30;
    }
    void Picker(string label, string[] options, int selected, Action<int> apply)
    {
        inspector.Add(Caption(label, 108, 24, TextColor, 12.5f), 12, row);
        var box = inspector.Add(new AuthoringChoice(186) { AccessibleName = label }, 121, row);
        box.Items.AddRange(options);
        box.SelectedIndex = selected;
        box.SelectedIndexChanged += (_, _) => { if (!syncing && box.SelectedIndex >= 0) apply(box.SelectedIndex); };
        row += 30;
    }
    void Presets(string[] options, Action<int> apply)
    {
        Picker("Predefinição", ["Escolher…", .. options], 0, i =>
        {
            if (i > 0) Commit(() => apply(i - 1), true);
        });
    }
    CheckBox Option(JsonObject parent, string key, string label, bool initial = false, bool rebuild = false)
    {
        var button = Flag(inspector, label, 12, row, 295);
        button.Name = key;
        button.Checked = parent.B(key, initial);
        button.CheckedChanged += (_, _) => Commit(() => Session.Field(parent, key, button.Checked), rebuild);
        row += 26;
        return button;
    }
    void Shade(JsonObject parent, string key, string label)
    {
        string fallback = key == "skyTint" ? "#ffffff" : "#000000";
        string text = parent.S(key, fallback);
        inspector.Add(Caption(label, 108, 24, TextColor, 12.5f), 12, row);
        var box = inspector.Add(Input(text, 91), 121, row + 1);
        box.Name = key;
        box.AccessibleName = label;
        box.Font = Face(12.5f);
        box.BackColor = FieldBg;
        box.ForeColor = TextColor;
        box.MaxLength = 7;
        var chip = Command(inspector, "", 216, row, 91, () =>
        {
            using var picker = new ColorDialog { FullOpen = true, Color = Hex(parent.S(key, fallback)) };
            if (picker.ShowDialog(this) == DialogResult.OK)
                box.Text = $"#{picker.Color.R:X2}{picker.Color.G:X2}{picker.Color.B:X2}";
        });
        chip.AccessibleName = "Escolher " + label;
        void Swatch()
        {
            chip.BackColor = Hex(parent.S(key, fallback));
            chip.FlatAppearance.MouseOverBackColor = chip.BackColor;
        }
        Swatch();
        box.TextChanged += (_, _) =>
        {
            if (syncing) return;
            string hex = box.Text;
            bool valid = hex.Length == 7 && hex[0] == '#' && hex.Skip(1).All(Uri.IsHexDigit);
            box.ForeColor = valid ? TextColor : Amber;
            if (!valid) return;
            Commit(() => Session.Field(parent, key, hex, true));
            Swatch();
            gradient?.Invalidate();
        };
        box.Leave += (_, _) =>
        {
            if (syncing || box.IsDisposed) return;
            if (box.Text != parent.S(key, fallback)) box.Text = parent.S(key, fallback);
            Session.EndEdit();
        };
        row += 29;
    }
    NumericUpDown Spinner(string label, string name, int x, int width, double min, double max, int precision,
        double initial, decimal step)
    {
        var value = inspector.Add(new NumericUpDown
        {
            Name = name,
            AccessibleName = label,
            Width = width,
            Font = Face(12),
            BorderStyle = BorderStyle.FixedSingle,
            ForeColor = TextColor,
            BackColor = FieldBg,
            TextAlign = HorizontalAlignment.Right,
            DecimalPlaces = precision,
            Increment = step,
            Minimum = (decimal)min,
            Maximum = (decimal)max,
            Value = (decimal)Math.Clamp(initial, min, max)
        }, x, row + 1);
        value.Leave += (_, _) => Session.EndEdit();
        return value;
    }
    void Number(JsonObject parent, string key, string label, double min, double max,
        double low, double high, int digits = 2, decimal step = .05m, bool quadratic = false, double? fallback = null)
    {
        var caption = inspector.Add(Caption(label, 104, 23, TextColor, 12.5f), 12, row);
        if (key == "sourceRadius") Tips.SetToolTip(caption, EffectsSession.SourceRadiusTip);
        var value = Spinner(label, key, 222, 86, min, max, digits, parent.N(key, fallback ?? key switch
        {
            "spotAngle" => 120, "sunSize" => 2.5, "skyClouds" => .48, "skyHaze" => .35, _ => 0
        }), step);
        var slider = inspector.Add(new Surface { Size = new Size(101, 23), BackColor = Body, Cursor = Cursors.SizeWE }, 115, row);
        var mouse = false;
        slider.Paint += (_, e) =>
        {
            double t = Math.Clamp(((double)value.Value - low) / (high - low), 0, 1);
            if (quadratic) t = Math.Sqrt(t);
            int offset = 5 + (int)Math.Round(t * (slider.Width - 10));
            Round(e.Graphics, FieldBg, new Rectangle(5, 10, slider.Width - 10, 4), 2);
            Round(e.Graphics, Hex("#6c9fc6"), new Rectangle(5, 10, offset - 5, 4), 2);
            Round(e.Graphics, TextColor, new Rectangle(offset - 3, 5, 6, 14), 2);
        };
        void Set(int x)
        {
            double t = Math.Clamp((x - 5) / (double)(slider.Width - 10), 0, 1);
            var next = (decimal)Math.Round(low + (high - low) * (quadratic ? t * t : t), digits);
            value.Value = Math.Clamp(next, value.Minimum, value.Maximum);
        }
        slider.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            Session.EndEdit();
            mouse = slider.Capture = true;
            Set(e.X);
        };
        slider.MouseMove += (_, e) => { if (mouse) Set(e.X); };
        slider.MouseUp += (_, _) => mouse = slider.Capture = false;
        slider.MouseCaptureChanged += (_, _) => { if (!slider.Capture) { mouse = false; Session.EndEdit(); } };
        value.ValueChanged += (_, _) =>
        {
            if (syncing) return;
            JsonNode typed = key == "count" ? JsonValue.Create((int)value.Value) : JsonValue.Create((double)value.Value);
            Commit(() => Session.Field(parent, key, typed, true));
            slider.Invalidate();
        };
        row += 29;
    }
    void Vector(JsonObject parent, string key, string label)
    {
        inspector.Add(Caption(label, 85, 23, TextColor, 12), 12, row);
        for (int axis = 0; axis < 3; ++axis)
        {
            int index = axis;
            string axisName = "XYZ"[index].ToString();
            double initial = double.Parse(parent[key]![index]!.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture);
            var spinner = Spinner(label + " " + axisName, key + axisName, 94 + 72 * index, 69, -1e6, 1e6, 2, initial, key == "rotation" ? 1 : .1m);
            Tips.SetToolTip(spinner, label + " " + axisName);
            spinner.ValueChanged += (_, _) => Commit(() => Session.Axis(parent, key, index, (double)spinner.Value));
        }
        row += 29;
    }

    void EnvironmentFields()
    {
        var scene = Session.Scene;
        Heading("Ambiente da cena");
        Presets(EffectsSession.Worlds, Session.EnvironmentPreset);
        Picker("Céu", ["Cor uniforme", "Lagoa", "Skybox"], scene.S("sky") switch { "lagoon" => 1, "skybox" => 2, _ => 0 },
            i => Commit(() => Session.Field(scene, "sky", i switch { 1 => "lagoon", 2 => "skybox", _ => "clear" }), true));
        if (scene.S("sky") == "skybox")
        {
            var lights = scene.Objects("entities").Where(o => o["light"].S("type") == "sun").ToList();
            var images = Session.Project.Objects("assets").Where(a => a.S("kind") == "image").ToList();
            Picker("Sol", ["Automático", .. lights.Select(o => o.S("name"))],
                lights.FindIndex(o => o.S("id") == scene.S("sun")) + 1,
                i => Commit(() => Session.AssignSun(i == 0 ? "" : lights[i - 1].S("id")), true));
            if (Session.Sun is { } source)
                WideCommand("Girar luz   /   " + source.S("name"), () => SelectTarget(source.S("id")));
            else WideCommand("Criar luz direcional", () => Create("light", "sun"));
            Number(scene, "sunSize", "Diâmetro (°)", 0, 20, 0, 20, 2, .1m);
            var index = images.FindIndex(a => a.S("id") == scene.S("skyImage"));
            Picker("Panorama", ["Céu procedural", .. images.Select(a => a.S("name"))], index + 1,
                i => Commit(() => Session.Field(scene, "skyImage", i == 0 ? "" : images[i - 1].S("id")), true));
            if (index >= 0) Number(scene, "skyRotation", "Giro (°)", -360, 360, -360, 360, 1, 1);
            else Number(scene, "skyClouds", "Nuvens", 0, 1, 0, 1, 2, .01m);
            Number(scene, "skyHaze", "Bruma", 0, 1, 0, 1, 2, .01m);
            Number(scene, "skyExposure", "Exposição (EV)", -4, 4, -4, 4, 2, .1m);
            Shade(scene, "skyTint", "Tonalidade");
            Note("Gire a luz direcional para mover o sol. Use diâmetro zero se o panorama já contiver um sol.", 48);
            Heading("Iluminação e névoa");
        }
        Shade(scene, "background", "Fundo e névoa");
        Shade(scene, "ambient", "Luz ambiente");
        Number(scene, "power", "Intensidade", 0, 100, 0, 10, 2, .05m, true);
        Number(scene, "fog", "Densidade", 0, 1, 0, 1, 4, .001m, true);
        Option(Session.Project, "shadows", "Sombras do projeto");
        Note("A densidade controla a névoa. O céu Lagoa mantém a cor de fundo como cor da névoa. As sombras do projeto afetam todas as cenas.", 60);
        Heading("Luzes ativas");
        var sun = Session.Sun;
        Note("Direcional   •   " + (sun?.S("name") ?? "Nenhuma") + Environment.NewLine +
            $"Luzes locais   •   {Math.Min(256, Session.LocalLights)} de {Session.LocalLights} em uso", 42);
        Note("No modo automático, a direcional ativa mais intensa ilumina a cena. Há suporte para até 256 luzes locais.", 51);
    }
    void Missing(JsonObject? obj, bool light)
    {
        string label = light ? "luz" : "emissor";
        Heading(light ? "Fontes de luz" : "Sistemas de partículas");
        Note($"Escolha um objeto na barra superior para editar o componente de {label}. Você também pode criar um objeto independente.");
        if (obj != null)
        {
            WideCommand("Adicionar ao objeto selecionado", () =>
            {
                if (light) LightMenu(true); else Create("particles", attach: true);
            }, true);
        }
        WideCommand(light ? "Criar nova luz" : "Criar novo emissor", () =>
        {
            if (light) LightMenu(false); else Create("particles");
        }, obj == null);
    }
    void LightFields(JsonObject? obj)
    {
        if (obj?["light"] is not JsonObject light) { Missing(obj, true); return; }
        Heading("Fonte de luz");
        var options = EffectsSession.LightTypes;
        string type = light.S("type");
        Picker("Tipo", options.Values.ToArray(), Array.IndexOf(options.Keys.ToArray(), type),
            i => Commit(() => Session.Field(light, "type", options.Keys.ElementAt(i)), true));
        Shade(light, "color", "Cor");
        bool sprite = type is "global2d" or "spot2d";
        Number(light, "power", "Intensidade", 0, 100000, 0, sprite || type is "sun" or "ambient" ? 12 : 180, sprite ? 4 : 2, .1m, true);
        if (type == "spot2d")
            foreach (var field in EffectsSession.Local2DFields)
                Number(light, field.Key, field.Label, 0, field.Max, 0, field.Slider, 4, field.Step,
                    quadratic: field.Key is "range" or "innerRadius", fallback: field.Default);
        if (sprite)
            WideCommand("Camadas 2D · " + EffectsSession.LayerLabel(light), () =>
            {
                if (EffectsSession.AskLayerIds(this, light) is string input)
                    Commit(() => Session.SetLayers(light, input), true);
            });
        if (type is "point" or "spot") Number(light, "range", "Alcance", -1e6, 1e6, 0, 60, 2, .1m, true);
        if (EffectsSession.CanEditSourceRadius(Session.Scene, light))
            Number(light, "sourceRadius", EffectsSession.SourceRadiusLabel, 0, EffectsSession.MaxSourceRadius,
                0, 1, 4, .001m, quadratic: true, fallback: EffectsSession.DefaultSourceRadius);
        if (type == "spot")
        {
            Number(light, "spotAngle", "Abertura (°)", 1, 178, 1, 178, 1, 1);
            Number(light, "penumbra", "Penumbra", 0, 1, 0, 1, 2, .01m);
        }
        bool skybox = Session.Scene.S("sky") == "skybox";
        bool assigned = Session.Scene.S("sun") == obj.S("id");
        if (type == "sun")
        {
            Option(light, "shadows", "Projetar sombras");
            WideCommand(skybox && assigned ? "Usar sol automático" : "Usar como sol do Skybox",
                () => Commit(() => Session.AssignSun(skybox && assigned ? "" : obj.S("id")), true));
        }
        if (type is not ("ambient" or "global2d"))
        {
            Heading("Transformação local   /   X, Y, Z");
            if (obj.B("locked")) Note("O objeto está bloqueado na hierarquia.");
            else
            {
                Vector(obj, "position", "Posição");
                if (type is "spot" or "sun" or "spot2d") Vector(obj, "rotation", "Rotação");
                if (type == "sun" && skybox)
                {
                    Picker("Posição solar", ["Escolher…", .. EffectsSession.SunPositions.Select(p => p.Name)], 0, i =>
                    {
                        if (i < 1) return;
                        var (_, x, y) = EffectsSession.SunPositions[i - 1];
                        Commit(() => Session.Field(obj, "rotation", new JsonArray(x, y, 0)), true);
                    });
                }
            }
        }
        Note(type switch
        {
            "sun" when skybox || assigned || light.B("aimFromRotation") =>
                "O eixo −Z aponta na direção dos raios de luz. Gire em X para ajustar a altura do sol e em Y para mudar o rumo.",
            "sun" => "A posição define a direção nas cenas antigas. Use esta luz como sol do Skybox para orientar pela rotação.",
            "spot" => "O cone aponta para o eixo Z negativo local. Use os três ângulos em graus para girá-lo.",
            "point" => "Luz pontual em todas as direções. Use o alcance para controlar a região iluminada.",
            "global2d" => "Ilumina sprites com Receber luz 2D nas camadas escolhidas, em toda a cena.",
            "spot2d" => "O cone parte do eixo +Y local. Gire em Z para apontá-lo. Com 360° a luz cobre um círculo.",
            _ => "A intensidade desta luz se soma à luz ambiente da cena."
        }, 60);
        WideCommand("Remover componente de luz", () => Commit(() => Session.Remove("light"), true));
    }
    void EmitterFields(JsonObject? obj)
    {
        if (obj?["particles"] is not JsonObject p) { Missing(obj, false); return; }
        Heading("Emissor de partículas");
        Presets(EffectsSession.Emitters, Session.EmitterPreset);
        Shade(p, "color", "Cor inicial");
        Shade(p, "end", "Cor final");
        gradient = inspector.Add(new Surface { Size = new Size(294, 9) }, 13, row);
        gradient.Paint += (_, e) =>
        {
            var box = new Rectangle(0, 0, 294, 9);
            using var brush = new LinearGradientBrush(box, Hex(p.S("color")), Hex(p.S("end")), 0f);
            e.Graphics.FillRectangle(brush, box);
        };
        row += 17;
        Number(p, "count", "Quantidade", 1, 2000, 1, 2000, 0, 1, true);
        Number(p, "size", "Tamanho", -1e6, 1e6, 0, 3, 3, .01m, true);
        Number(p, "lifetime", "Vida (s)", .05, 100, .05, 20, 2, .05m, true);
        Number(p, "spread", "Dispersão", -1e6, 1e6, 0, 12);
        Number(p, "gravity", "Gravidade Y", -1e6, 1e6, -15, 15);
        Heading("Movimento local   /   X, Y, Z");
        Vector(p, "velocity", "Velocidade");
        if (!obj.B("locked")) Vector(obj, "position", "Posição");
        Note("A gravidade afeta o eixo Y local. Use valores negativos para acelerar para baixo.", 39);
        WideCommand("Remover componente de partículas", () => Commit(() => Session.Remove("particles"), true));
    }
    void SurfaceFields(JsonObject? obj)
    {
        Heading("Aparência da malha");
        if (obj?["mesh"] is not JsonObject mesh) { Note("Clique em uma malha na prévia ou selecione um objeto com malha na barra superior."); return; }
        string shape = mesh.S("shape");
        if (shape == "model") { Note("O renderizador usa os materiais incorporados ao GLB. Ajuste a iluminação na aba Luz."); return; }
        if (mesh.S("material") is string id && id != "")
        {
            string name = Session.Project.Item("materials", id).S("name", id);
            Note($"Material compartilhado   •   {name}", 36);
            Note("Desvincular preserva a aparência atual e permite alterar só este objeto. Os demais usuários do material continuam vinculados.", 62);
            WideCommand("Desvincular nesta malha", () => Commit(Session.Unlink, true), true);
            return;
        }
        Shade(mesh, "color", "Cor base");
        Number(mesh, "opacity", "Opacidade", 0, 1, 0, 1, 2, .01m);
        if (shape == "sprite")
        {
            Option(mesh, "spriteLit", "Receber luz 2D", rebuild: true);
            Note("Use uma luz Global 2D ou Local 2D. Ajuste o ID de ordenação do sprite no Inspetor.", 51);
            return;
        }
        if (shape == "text")
        {
            Note("O texto é exibido sem iluminação. A cor ajusta a tonalidade da textura.");
            return;
        }
        Option(mesh, "unlit", "Exibir sem iluminação", rebuild: true);
        if (!mesh.B("unlit"))
        {
            Shade(mesh, "emission", "Emissão");
            Option(mesh, "receive", "Receber sombras", true);
            Note("A emissão acrescenta cor à própria superfície. Para iluminar os vizinhos, adicione uma luz.", 51);
        }
        Option(mesh, "cast", "Projetar sombras");
    }
}
