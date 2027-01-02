// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class PrefabStageEditor
{
    readonly record struct Option(string Id, string Title)
    {
        public override string ToString() => Title;
    }
    int row;
    JsonObject Current => Stage.Current;
    void BuildInspector(bool keepScroll)
    {
        int offset = keepScroll ? -right.AutoScrollPosition.Y : 0;
        right.SuspendLayout();
        try
        {
            right.AutoScrollPosition = Point.Empty;
            Empty(right);
            row = 7;
            if (page == 0) ObjectFields();
            if (page == 1) VisualFields();
            if (page == 2) ActionFields();
            row += 6;
            AddComponents();
            right.AutoScrollMinSize = new Size(0, row + 12);
        }
        finally
        {
            right.ResumeLayout(true);
            if (offset > 0) right.AutoScrollPosition = new Point(0, offset);
        }
    }
    void Head(string title, string key = "")
    {
        var background = right.Add(new Surface { BackColor = Bar, Size = new Size(314, 26) }, 4, row);
        background.Add(Caption(title, 265, 25, Letters, 12.5f, true), 9, 0);
        if (key != "")
        {
            var removeButton = ButtonAt(background, "×", 283, 2, 27, () => Run(() => Stage.SetComponent(key, null), true, false, true));
            removeButton.Name = "remove." + key;
            removeButton.Height = 21;
            Tips.SetToolTip(removeButton, "Remover " + title);
        }
        row += 32;
    }
    Label FieldName(string title)
    {
        var caption = right.Add(Caption(title, 109, 23, Letters, 12.5f), 10, row);
        Tips.SetToolTip(caption, title);
        return caption;
    }
    void Note(string text, int height = 43)
    {
        var note = right.Add(Caption(text, 302, height, Quiet, 12), 11, row);
        Tips.SetToolTip(note, text);
        row += height + 5;
    }
    Button Wide(string label, Action action, bool primary = false)
    {
        var b = ButtonAt(right, label, 10, row, 303, action, primary);
        row += 30;
        return b;
    }
    void TextField(string key, string caption, string value, Action<JsonObject, string> set, bool tree = false, int limit = 256)
    {
        FieldName(caption);
        var box = right.Add(Input(value, 193), 120, row);
        box.BackColor = Field; box.ForeColor = Letters; box.Font = Face(12.5f);
        box.Name = key; box.AccessibleName = caption; box.MaxLength = limit;
        box.TextChanged += (_, _) =>
        {
            if (syncing) return;
            Run(() => Stage.Edit(e => set(e, box.Text), key), false, tree);
            if (key == "name") box.BackColor = string.IsNullOrWhiteSpace(box.Text) ? Hex("#683f38") : Field;
        };
        box.Leave += (_, _) => Stage.EndEdit();
        box.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { view.Focus(); e.SuppressKeyPress = true; } };
        row += 28;
    }
    void Pick(string key, string label, IEnumerable<Option> values, string current, Action<string> change, bool tree = false)
    {
        FieldName(label);
        var list = right.Add(new AuthoringChoice(193) { DropDownWidth = 278, Name = key, AccessibleName = label }, 120, row);
        foreach (var item in values)
        {
            int index = list.Items.Add(item);
            if (item.Id == current) list.SelectedIndex = index;
        }
        if (list.SelectedIndex < 0 && current != "")
        {
            list.SelectedIndex = list.Items.Add(new Option(current, "Destino ausente"));
        }
        list.SelectedIndexChanged += (_, _) =>
        {
            if (!syncing && list.SelectedItem is Option option && option.Id != current)
                Run(() => change(option.Id), true, tree, true);
        };
        row += 29;
    }
    NumericUpDown NumberAt(string key, string label, int x, int y, int w, double v, double min, double max, Action<JsonObject, double> set, decimal step = .1m, int digits = 3)
    {
        var n = right.Add(new NumericUpDown
        {
            Name = key,
            AccessibleName = label,
            BackColor = Field,
            ForeColor = Letters,
            Font = Face(12.5f),
            BorderStyle = BorderStyle.FixedSingle,
            TextAlign = HorizontalAlignment.Right,
            DecimalPlaces = digits,
            Width = w,
            Minimum = (decimal)min,
            Maximum = (decimal)max,
            Increment = step,
            Value = (decimal)Math.Clamp(v, min, max)
        }, x, y);
        n.ValueChanged += (_, _) => { if (!syncing) Run(() => Stage.Edit(e => set(e, (double)n.Value), key), false, false); };
        n.Leave += (_, _) => Stage.EndEdit();
        return n;
    }
    void Number(string section, string key, string title, double min, double max, decimal step = .1m, int digits = 3)
    {
        FieldName(title);
        NumberAt(section + "." + key, title, 120, row, 193, Current[section].N(key), min, max,
            (obj, v) => obj[section]![key] = v, step, digits);
        row += 28;
    }
    void Axes()
    {
        for (int i = 0; i < 3; ++i)
        {
            var label = right.Add(Caption("XYZ"[i].ToString(), 77, 18, AxisColor[i], 11.5f, true), 74 + i * 80, row);
            label.TextAlign = ContentAlignment.MiddleCenter;
        }
        row += 19;
    }
    void Vector(string key, string title, string section = "")
    {
        var field = right.Add(Caption(title, 66, 23, Letters, 12), 8, row);
        Tips.SetToolTip(field, title);
        for (int i = 0; i < 3; ++i)
        {
            int axis = i;
            string id = (section == "" ? "" : section + ".") + key + "." + i;
            var value = section == "" ? Current[key] : Current[section]?[key];
            var n = NumberAt(id, title + " " + "XYZ"[axis], 74 + i * 80, row, 77, SceneData.Number(value?[axis]), -1e6, 1e6,
                (obj, v) =>
                {
                    var vector = section == "" ? obj[key] : obj[section]![key];
                    vector![axis] = v;
                }, key == "rotation" ? 1 : .1m);
            n.Enabled = section != "" || !Current.B("locked");
        }
        row += 28;
    }
    CheckBox Toggle(string key, string label, int x, int w, bool value, Action<JsonObject, bool> edit, bool rebuild = false, bool tree = false)
    {
        var b = Flag(right, label, x, row, w, value);
        b.Name = key;
        b.CheckedChanged += (_, _) => { if (!syncing) Run(() => Stage.Edit(o => edit(o, b.Checked)), rebuild, tree, true); };
        return b;
    }
    void ColorField(string component, string key, string title)
    {
        FieldName(title);
        var current = Hex(Current[component].S(key, "#ffffff"));
        var b = ButtonAt(right, Current[component].S(key), 120, row, 193, () =>
        {
            using var picker = new ColorDialog { FullOpen = true, Color = current };
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            string value = $"#{picker.Color.R:X2}{picker.Color.G:X2}{picker.Color.B:X2}";
            Run(() => Stage.Edit(o => o[component]![key] = value), true, false, true);
        });
        b.BackColor = b.FlatAppearance.MouseOverBackColor = current;
        b.ForeColor = current.GetBrightness() > .6f ? Color.Black : Color.White;
        b.AccessibleName = title;
        b.Name = component + "." + key;
        row += 29;
    }
    IEnumerable<Option> Entities(bool blank = true, HashSet<string>? skip = null)
    {
        if (blank) yield return new("", "Nenhum");
        int index = 0;
        foreach (var n in Stage.Nodes)
        {
            index++;
            if (skip?.Contains(n.S("id")) == true) continue;
            yield return new(n.S("id"), n.S("name") + "   ·   " + index);
        }
    }
    void Asset(string section, string type, string title)
    {
        var assets = Stage.Project.Objects("assets").Where(a => a.S("kind") == type).Select(a => new Option(a.S("id"), a.S("name")));
        if (type != "model") assets = assets.Prepend(new Option("", "Nenhum"));
        Pick(section + ".asset", title, assets, Current[section].S("asset"), id => Stage.Edit(o => o[section]!["asset"] = id));
    }
    void AddComponents()
    {
        var names = new Dictionary<string, string>
        {
            ["mesh"] = "Malha",
            ["light"] = "Luz",
            ["camera"] = "Câmera",
            ["ui"] = "Interface",
            ["sound"] = "Som"
        };
        if (Stage.IsRoot) names["collider"] = "Corpo físico";
        var missing = names.Where(p => Current[p.Key] == null).ToList();
        if (missing.Count == 0) return;
        Button add = null!;
        add = Wide("+  Adicionar componente", () =>
        {
            Popup(add, new Point(0, add.Height), missing.Select(kv => (kv.Value, (Action)(() => Run(() =>
            {
                Stage.SetComponent(kv.Key, Stage.Default(kv.Key));
                page = kv.Key switch { "collider" => 0, "sound" => 2, _ => 1 };
            })))));
        });
        add.Name = "addComponent";
    }
    string maskPanel = "";
    bool testMask;
    int PreviewMask => testMask && page == 1 && maskPanel == Stage.Selected && Current["camera"] != null ? Stage.CameraMask : 65535;
    bool LayerShown(JsonObject obj) => (PreviewMask & (1 << PrefabStageModel.Layer(obj))) != 0;
    void CameraStackFields(JsonObject camera)
    {
        bool overlay = CameraStackEdit.Overlay(Current);
        var ids = CameraStackEdit.Ids(camera);
        Toggle("camera.enabled", "Câmera ativa", 10, 126, camera.B("enabled", true), (o, b) => o["camera"]!["enabled"] = b);
        if (overlay)
            Toggle("camera.clearDepth", "Limpar profundidade", 142, 172, camera.B("clearDepth", true), (o, b) => o["camera"]!["clearDepth"] = b);
        row += 28;
        Pick("camera.renderType", "Tipo de câmera", [new("base", "Base"), new("overlay", "Sobreposição")],
            overlay ? "overlay" : "base", type => Stage.Edit(o => CameraStackEdit.ChangeType(Stage.Nodes, o, type == "overlay")));
        if (overlay) return;

        void Apply(string[] next) => Stage.Edit(o => CameraStackEdit.Assign(o["camera"]!.AsObject(), next));
        for (int i = 0; i < ids.Length; i++)
        {
            int index = i;
            string id = ids[index];
            var item = Stage.Nodes.First(n => n.S("id") == id);
            void Move(int step) => Run(() =>
            {
                var next = ids.ToArray();
                (next[index], next[index + step]) = (next[index + step], next[index]);
                Apply(next);
            }, true, false, true);
            var entry = right.Add(Caption($"{index + 1}   {CameraStackEdit.Label(item)}", 202, 23, Letters, 12), 10, row);
            Tips.SetToolTip(entry, entry.Text);
            if (index > 0) Tips.SetToolTip(ButtonAt(right, "↑", 216, row, 30, () => Move(-1)), "Mover para cima");
            if (index + 1 < ids.Length) Tips.SetToolTip(ButtonAt(right, "↓", 249, row, 30, () => Move(1)), "Mover para baixo");
            var remove = ButtonAt(right, "×", 282, row, 30, () => Run(() =>
                Apply(ids.Where(s => s != id).ToArray()), true, false, true));
            remove.Name = $"camera.remove.{index}";
            Tips.SetToolTip(remove, "Retirar da pilha");
            row += 29;
        }
        if (ids.Length >= CameraStackEdit.Limit) return;
        var options = Stage.Nodes.Where(o => CameraStackEdit.Overlay(o) && !ids.Contains(o.S("id")))
            .Select(o => new Option(o.S("id"), CameraStackEdit.Label(o))).ToArray();
        if (options.Length > 0)
            Pick("camera.stack", "Pilha de câmeras", options.Prepend(new Option("", "Adicionar à pilha…")), "", id => Apply([.. ids, id]));
    }

    void ScreenPassFields(JsonObject camera)
    {
        var passes = camera.Objects("screenPasses").ToArray();
        var materials = Stage.Project.Objects("materials").Where(m => m["graph"] != null)
            .Select(m => new Option(m.S("id"), m.S("name"))).ToArray();
        if (materials.Length == 0 && passes.Length == 0) return;
        Head($"Passes de tela    {passes.Length} / {CameraStackEdit.PassLimit}");
        Toggle("camera.postProcessing", "Pós-processamento", 10, 284, camera.B("postProcessing", true),
            (o, b) => o["camera"]!["postProcessing"] = b);
        row += 28;
        for (int i = 0; i < passes.Length; i++)
        {
            int index = i;
            string id = passes[i].S("material");
            string warning = CameraStackEdit.PassWarning(Stage.Project.Item("materials", id));
            string key = "camera.screenPasses." + i;
            JsonNode Pass(JsonObject o) => o["camera"]!["screenPasses"]![index]!;
            Pick(key + ".material", $"Passe {i+1}", materials, id, value => Stage.Edit(o => Pass(o)["material"] = value));
            if (warning != "") Note(warning, 23);
            Toggle(key + ".enabled", "Ativo", 10, 72, passes[i].B("enabled", true), (o,b) => Pass(o)["enabled"] = b);
            right.Add(Caption("Força", 46, 23, Letters, 12), 85, row);
            NumberAt(key + ".intensity", "Força", 131, row, 82, passes[i].N("intensity", 1), 0, 1,
                (o,n) => Pass(o)["intensity"] = n, .01m, 3);
            void Move(int by) => Run(() => Stage.Edit(o =>
                CameraStackEdit.MoveOrRemovePass(o["camera"]!.AsObject(), index, by)), true, false, true);
            if (i > 0) Tips.SetToolTip(ButtonAt(right, "↑", 216, row, 30, () => Move(-1)), "Subir passe");
            if (i + 1 < passes.Length) Tips.SetToolTip(ButtonAt(right, "↓", 249, row, 30, () => Move(1)), "Descer passe");
            Tips.SetToolTip(ButtonAt(right, "×", 282, row, 30, () => Move(0)), "Retirar passe");
            row += 30;
        }
        if (passes.Length < CameraStackEdit.PassLimit && materials.Length > 0)
            Pick("camera.addPass", "Novo passe", materials.Prepend(new Option("", "Adicionar passe de tela…")), "",
                id => Stage.Edit(o => CameraStackEdit.AddPass(o["camera"]!.AsObject(), id)));
    }

    void LayerFilters()
    {
        int mask = Stage.CameraMask;
        bool open = maskPanel == Stage.Selected;
        string summary = mask switch
        {
            0 => "Nenhuma",
            65535 => "Todas",
            _ => BitOperations.PopCount((uint)mask) + " de 16"
        };
        Wide("Camadas visíveis    ·    " + summary + (open ? "    ▴" : "    ▾"), () =>
        {
            maskPanel = open ? "" : Stage.Selected;
            testMask = false;
            RefreshEditor(true, false, true);
        }, open).Name = "camera.layers";
        if (!open) return;
        void SetMask(int value) => Run(() => Stage.SetCameraMask(value), true, false, true);
        ButtonAt(right, "Todas", 10, row, 71, () => SetMask(65535)).Name = "camera.all";
        ButtonAt(right, "Nenhuma", 84, row, 81, () => SetMask(0)).Name = "camera.none";
        var trial = Flag(right, "Testar na prévia", 173, row + 1, 139, testMask);
        trial.Name = "camera.preview";
        trial.CheckedChanged += (_, _) =>
        {
            if (syncing) return;
            testMask = trial.Checked;
            renderCopy = null;
            dirty = true;
        };
        row += 29;
        for (int i = 0; i < 16; ++i)
        {
            int bit = 1 << i;
            string label = $"{i:00}   {Stage.LayerName(i)}";
            var check = Flag(right, label, 10 + 153 * (i % 2), row, 151, (mask & bit) != 0);
            check.AutoEllipsis = true;
            check.Name = "camera.layer." + i;
            Tips.SetToolTip(check, label);
            check.CheckedChanged += (_, _) => { if (!syncing) SetMask(mask ^ bit); };
            if (i % 2 == 1) row += 24;
        }
    }
    void ObjectFields()
    {
        TextField("name", "Nome", Current.S("name"), (node, s) => node["name"] = s, true);
        TextField("tag", "Tag", Current.S("tag"), (node, s) => node["tag"] = s, true);
        Pick("renderLayer", "Camada", Enumerable.Range(0, 16).Select(i => new Option(i.ToString(), $"{i:00}    {Stage.LayerName(i)}")),
            PrefabStageModel.Layer(Current).ToString(), id => Stage.SetLayer(int.Parse(id, CultureInfo.InvariantCulture)));
        Toggle("active", "Ativo", 10, 109, Current.B("active"), (n, b) => n["active"] = b, false, true);
        Toggle("locked", "Bloqueado", 120, 177, Current.B("locked"), (n, b) => n["locked"] = b, true, true);
        row += 30;
        if (!Stage.IsRoot)
            Pick("parent", "Pai", Entities(false, Stage.BranchIds(Stage.Selected)), Current.S("parent"),
                id => Stage.Reparent(id, preserve.Checked), true);
        Head("Transformação local");
        Axes();
        Vector("position", "Posição");
        Vector("rotation", "Rotação");
        Vector("scale", "Escala");
        Wide("Redefinir transformação", () => Run(() => Stage.Edit(obj =>
        {
            obj["position"] = PrefabStageModel.Vec(Vector3.Zero);
            obj["rotation"] = PrefabStageModel.Vec(Vector3.Zero);
            obj["scale"] = PrefabStageModel.Vec(Vector3.One);
        }), true, false, true)).Enabled = !Current.B("locked");
        if (Stage.IsRoot) Note("Nas instâncias atuais, o nome, o pai e a posição da raiz continuam locais ao atualizar.", 48);
        else Note("Arraste um objeto sobre outro na hierarquia para trocar o pai. Preservar mundo mantém a pose global.", 52);
        if (Current["collider"] is JsonObject body)
        {
            Head("Corpo físico", "collider");
            bool triangleMesh = body["triangleMesh"] != null;
            if (triangleMesh)
            {
                Note("Malha estática   ·   " + PhysicsMesh.Summary(body["triangleMesh"]), 40);
                if (PhysicsMesh.Available(Current))
                    Wide("Atualizar malha de colisão", () => Run(() =>
                    {
                        var data = PhysicsMesh.Bake(Current, Stage.Project);
                        Stage.Edit(o => o["collider"]!["triangleMesh"] = data);
                    }, true, false, true)).Enabled = !Current.B("locked");
                Wide("Voltar à forma anterior", () => Run(() =>
                    Stage.Edit(o => o["collider"]!.AsObject().Remove("triangleMesh")), true, false, true)).Enabled = !Current.B("locked");
            }
            else
            {
                Pick("collider.type", "Tipo", [new("static", "Estático"), new("dynamic", "Dinâmico"), new("kinematic", "Cinemático")],
                    body.S("type"), s => Stage.Edit(o => o["collider"]!["type"] = s));
                Pick("collider.shape", "Colisor", [new("box", "Caixa"), new("sphere", "Esfera"), new("capsule", "Cápsula")],
                    body.S("shape", "box"), s => Stage.Edit(o => o["collider"]!["shape"] = s));
            }
            if (!triangleMesh && body.S("shape") == "capsule")
            {
                var axes = new List<Option> { new("x", "X"), new("y", "Y") };
                if (Stage.Scene.S("mode") != "2D") axes.Add(new("z", "Z"));
                string axis = body.S("capsuleAxis", "y");
                Pick("collider.capsuleAxis", "Eixo", axes, axis == "z" && axes.Count == 2 ? "y" : axis,
                    s => Stage.Edit(o => o["collider"]!["capsuleAxis"] = s));
            }
            Axes();
            if (!triangleMesh) Vector("size", "Tamanho", "collider");
            Vector("offset", triangleMesh ? "Deslocamento" : "Centro", "collider");
            if (!triangleMesh)
            {
                Number("collider", "mass", "Massa", .001, 100000);
                Number("collider", "gravity", "Gravidade", -1e6, 1e6);
                Toggle("continuous", "Colisão contínua", 11, 280, body.B("continuous"), (n, b) => n["collider"]!["continuous"] = b);
                row += 28;
            }
            Number("collider", "bounce", "Restituição", 0, 1, .05m);
            Toggle("sensor", "Gatilho", 11, 280, body.B("sensor"), (n, b) => n["collider"]!["sensor"] = b);
            row += 28;
        }
        if (Current["agent"] is JsonObject agent)
        {
            Head("Navegação");
            Pick("agent.target", "Destino", Entities(), agent.S("target"), id => Stage.Edit(o => o["agent"]!["target"] = id));
        }
        var extras = new Dictionary<string, string>
        {
            ["controller"] = "Controle do jogador",
            ["terrain"] = "Terreno",
            ["tiles"] = "Mapa de blocos",
            ["particles"] = "Partículas",
            ["script"] = "Script Lua",
            ["behavior"] = "Comportamento"
        };
        var retained = extras.Where(p => Current[p.Key] != null).Select(p => p.Value).ToArray();
        if (retained.Length != 0)
        {
            Head("Mantidos no prefab");
            Note(string.Join("   ·   ", retained) + ". Edite estes componentes em uma instância e use Aplicar ao prefab.", 62);
        }
        if (Current["collider"] == null)
        {
            Head("Componentes");
            Wide("Aparência, câmera e interface", () => SetPage(1));
            Wide("Animação, lógica e som", () => SetPage(2));
        }
    }
    void VisualFields()
    {
        if (Current["mesh"] is JsonObject mesh)
        {
            Head("Malha", "mesh");
            var shape = mesh.S("shape");
            var forms = PrefabStageModel.Shapes.Select(p => new Option(p.Key, p.Value));
            if (shape == "terrain") forms = forms.Append(new Option("terrain", "Terreno"));
            if (!Stage.Project.Objects("assets").Any(a => a.S("kind") == "model")) forms = forms.Where(p => p.Id != "model");
            Pick("mesh.shape", "Forma", forms, shape, Stage.Shape);
            bool canBind = shape is not ("sprite" or "text" or "model");
            if (canBind)
            {
                var materials = Stage.Project.Objects("materials").Select(m => new Option(m.S("id"), m.S("name")));
                Pick("mesh.material", "Material", materials.Prepend(new Option("", "Local")), mesh.S("material"), Stage.BindMaterial);
            }
            if (mesh["material"] != null)
                Note("O material vem do projeto. Escolha Local para editar uma cópia da superfície.", 43);
            else if (shape == "model")
            {
                Asset("mesh", "model", "Modelo GLB");
                TextField("mesh.clip", "Clipe", mesh.S("clip"), (o, s) => o["mesh"]!["clip"] = s);
            }
            else
            {
                if (shape == "text") TextField("mesh.text", "Texto", mesh.S("text"), (o, s) => o["mesh"]!["text"] = s);
                else Asset("mesh", "image", "Imagem");
                ColorField("mesh", "color", "Cor");
                ColorField("mesh", "emission", "Emissão");
                Number("mesh", "opacity", "Opacidade", 0, 1, .05m);
                Number("mesh", "roughness", "Rugosidade", 0, 1, .05m);
                Number("mesh", "metalness", "Metálico", 0, 1, .05m);
                if (shape == "sprite")
                {
                    Toggle("mesh.spriteLit", "Receber luz 2D", 10, 283, mesh.B("spriteLit"), (n, b) => n["mesh"]!["spriteLit"] = b);
                    row += 28;
                    FieldName("ID de ordenação");
                    NumberAt("mesh.spriteLayer", "ID de ordenação", 120, row, 193, mesh.N("spriteLayer"),
                        int.MinValue, int.MaxValue, (o, v) => o["mesh"]!["spriteLayer"] = (int)Math.Round(v), 1, 0);
                    row += 28;
                }
                else
                {
                    Toggle("mesh.unlit", "Sem iluminação", 10, 283, mesh.B("unlit"), (n, b) => n["mesh"]!["unlit"] = b);
                    row += 28;
                }
            }
            Toggle("mesh.cast", "Projetar sombra", 10, 278, mesh.B("cast"), (n, b) => n["mesh"]!["cast"] = b);
            row += 28;
        }
        else Wide("+  Adicionar malha", () => Run(() => Stage.Shape("box")), true);
        if (Current["light"] is JsonObject light)
        {
            Head("Luz", "light");
            Pick("light.type", "Tipo", [new("point", "Pontual"), new("sun", "Direcional"), new("spot", "Refletor"), new("ambient", "Ambiente"), new("global2d", "Global 2D"), new("spot2d", "Local 2D")],
                light.S("type"), s => Stage.Edit(o => EffectsSession.ApplyLightType(o["light"]!.AsObject(), s)));
            ColorField("light", "color", "Cor");
            bool spriteLight = light.S("type") is "global2d" or "spot2d";
            Number("light", "power", "Intensidade", 0, 100000, digits: spriteLight ? 4 : 3);
            if (!spriteLight) Number("light", "range", "Alcance", 0, 1e6);
            if (EffectsSession.CanEditSourceRadius(Stage.Scene, light))
            {
                Tips.SetToolTip(FieldName(EffectsSession.SourceRadiusLabel), EffectsSession.SourceRadiusTip);
                NumberAt("light.sourceRadius", EffectsSession.SourceRadiusLabel, 120, row, 193,
                    light.N("sourceRadius", EffectsSession.DefaultSourceRadius), 0, EffectsSession.MaxSourceRadius,
                    (o, v) => o["light"]!["sourceRadius"] = v, .001m, 4);
                row += 28;
            }
            if (light.S("type") == "spot2d")
            {
                foreach (var field in EffectsSession.Local2DFields)
                {
                    FieldName(field.Label);
                    NumberAt("light." + field.Key, field.Label, 120, row, 193, light.N(field.Key, field.Default), 0, field.Max,
                        (o, value) => o["light"]![field.Key] = value, field.Step, 4);
                    row += 28;
                }
                Note("Gire em Z para orientar o cone a partir do eixo +Y local.");
            }
            if (spriteLight)
                Wide("Camadas 2D · " + EffectsSession.LayerLabel(light), () =>
                {
                    if (EffectsSession.AskLayerIds(this, light) is not string input) return;
                    Run(() =>
                    {
                        var layers = EffectsSession.ParseLayerIds(input);
                        Stage.Edit(o =>
                        {
                            var value = o["light"]!.AsObject();
                            if (layers == null) value.Remove("spriteLayers");
                            else value["spriteLayers"] = layers;
                        });
                    }, true, false, true);
                });
            if (light.S("type") == "spot")
            {
                FieldName("Abertura");
                NumberAt("light.spotAngle", "Abertura", 120, row, 193, light.N("spotAngle", 120), 1, 178,
                    (n, v) => n["light"]!["spotAngle"] = v, 1, 1);
                row += 28;
                Number("light", "penumbra", "Penumbra", 0, 1, .05m);
            }
            if (!spriteLight)
            {
                Toggle("light.shadows", "Sombras", 10, 280, light.B("shadows"), (o, b) => o["light"]!["shadows"] = b);
                row += 28;
            }
        }
        if (Current["camera"] is JsonObject camera)
        {
            Head("Câmera", "camera");
            CameraStackFields(camera);
            Pick("camera.projection", "Projeção", [new("perspective", "Perspectiva"), new("orthographic", "Ortogonal")],
                camera.S("projection"), s => Stage.Edit(o => o["camera"]!["projection"] = s));
            if (camera.S("projection") == "perspective") Number("camera", "fov", "Campo visual", 5, 165, 1);
            else Number("camera", "size", "Tamanho", .1, 10000);
            Pick("camera.follow", "Seguir", Entities(), camera.S("follow"), id => Stage.Edit(o => o["camera"]!["follow"] = id));
            LayerFilters();
            Axes(); Vector("offset", "Desvio", "camera");
            Number("camera", "smoothing", "Suavização", 0, 100);
            if (!CameraStackEdit.Overlay(Current)) ScreenPassFields(camera);
        }
        if (Current["ui"] is JsonObject ui)
        {
            Head("Interface", "ui");
            Pick("ui.type", "Tipo", [new("label", "Texto"), new("button", "Botão"), new("image", "Imagem"), new("bar", "Barra")],
                ui.S("type"), s => Stage.Edit(o => o["ui"]!["type"] = s));
            if (ui.S("type") == "image") Asset("ui", "image", "Imagem");
            else TextField("ui.text", ui.S("type") == "bar" ? "Valor" : "Texto", ui.S("text"), (o, s) => o["ui"]!["text"] = s);
            Number("ui", "x", "Centro X %", -1e6, 1e6);
            Number("ui", "y", "Centro Y %", -1e6, 1e6);
            Number("ui", "width", "Largura %", 0, 1e6);
            Number("ui", "height", "Altura %", 0, 1e6);
            ColorField("ui", "color", "Cor");
            ColorField("ui", "background", "Fundo");
            Number("ui", "opacity", "Opacidade", 0, 1, .05m);
            Number("ui", "size", "Fonte", 1, 1e6);
            Pick("ui.align", "Alinhar", [new("left", "Esquerda"), new("center", "Centro"), new("right", "Direita")],
                ui.S("align"), s => Stage.Edit(o => o["ui"]!["align"] = s));
        }
    }
    void ActionFields()
    {
        Head("Comportamentos");
        foreach (var (key, title) in new Dictionary<string, string>
        {
            ["animator"] = "Animação",
            ["stateMachine"] = "Controlador de animação",
            ["rules"] = "Regras do jogo",
            ["logic"] = "Lógica visual"
        })
        {
            bool present = Current[key] != null;
            var b = ButtonAt(right, (present ? "Editar    " : "+   ") + title, 10, row, present ? 271 : 303, () => OpenComponent(key), present);
            b.TextAlign = ContentAlignment.MiddleLeft;
            b.Name = "edit." + key;
            if (present)
            {
                var close = ButtonAt(right, "×", 283, row, 30, () => Run(() => Stage.SetComponent(key, null), true, true, true));
                close.Name = "remove." + key;
                Tips.SetToolTip(close, "Remover " + title);
            }
            row += 29;
        }
        Note("Os editores trabalham sobre esta cópia. Nenhuma cena original participa da prévia.", 47);
        if (Current["sound"] is JsonObject sound)
        {
            Head("Som", "sound");
            Asset("sound", "audio", "Áudio");
            Number("sound", "volume", "Volume", 0, 1, .05m);
            Toggle("sound.loop", "Repetir", 10, 112, sound.B("loop"), (o, b) => o["sound"]!["loop"] = b);
            Toggle("sound.autoplay", "Tocar ao iniciar", 126, 184, sound.B("autoplay"), (o, b) => o["sound"]!["autoplay"] = b);
            row += 28;
            Toggle("sound.spatial", "Som espacial", 10, 220, sound.B("spatial"), (o, b) => o["sound"]!["spatial"] = b);
            row += 28;
        }
        foreach (var entry in Current.Objects("components"))
        {
            var script = Stage.Project.Item("scripts", entry.S("script"));
            Head(script.S("name", "Componente C#"));
            string componentId = entry.S("id");
            Toggle("enabled." + componentId, "Ativo na partida", 10, 270, entry.B("enabled"),
                (o, b) => o.Item("components", componentId)!["enabled"] = b);
            row += 27;
            var fieldsInfo = Stage.Fields(entry).ToArray();
            if (fieldsInfo.Length != 0)
            {
                ScriptControls(componentId, fieldsInfo);
                EventControls(entry);
                continue;
            }
            int shown = 0;
            if (entry["values"] is JsonObject fields)
                foreach (var (name, value) in fields)
                    if (Stage.FieldKind(entry, name) == "GameObject")
                    {
                        string key = name;
                        Pick(componentId + "." + key, key, Entities(), value?.ToString() ?? "",
                            id => Stage.Edit(o => o.Item("components", componentId)!["values"]![key] = id));
                        ++shown;
                    }
            if (!EventControls(entry) && shown == 0)
                Note("Os valores do script são preservados. Edite parâmetros adicionais em uma instância.", 46);
        }
    }
    void OpenComponent(string key)
    {
        if (busy || closing) return;
        timer.Stop();
        try
        {
            var actor = Current;
            JsonNode? document;
            var lens = Lens();
            switch (key)
            {
                case "animator":
                    using (var editor = new AnimationEditor(Stage.Project, Stage.Scene, actor, lens, warp))
                    {
                        if (editor.ShowDialog(this) != DialogResult.OK || !editor.Modified) return;
                        document = editor.Document;
                    }
                    break;
                case "stateMachine":
                    using (var editor = new StateMachineEditor(Stage.Project, Stage.Scene, actor, lens, warp))
                    {
                        if (editor.ShowDialog(this) != DialogResult.OK || !editor.Model.Modified) return;
                        document = editor.Model.Document();
                    }
                    break;
                case "rules":
                    using (var editor = new RulesEditor(Stage.PreviewProject(lens), Stage.Scene, actor, clipboard))
                    {
                        bool accepted = editor.ShowDialog(this) == DialogResult.OK;
                        clipboard = editor.Copied;
                        if (!accepted || !editor.Modified) return;
                        document = editor.Document.Count == 0 ? null : editor.Document;
                    }
                    break;
                case "logic":
                    using (var editor = new LogicEditor(Stage.PreviewProject(lens), Stage.Scene, actor, lens, warp, runtimeDir))
                    {
                        if (editor.ShowDialog(this) != DialogResult.OK || !editor.Model.Modified) return;
                        document = editor.Model.Document();
                    }
                    break;
                default: return;
            }
            if (Stage.Selected == actor.S("id")) Run(() => Stage.SetComponent(key, document), true, true, true);
        }
        catch (Exception ex) { error = ex.Message; Message(); }
        finally { if (!closing) { timer.Start(); dirty = true; } }
    }
}

