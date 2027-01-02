// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class PhysicsEditor
{
    int row;
    void BuildInspector()
    {
        syncing = true;
        inspector.SuspendLayout();
        try
        {
            for (int i = 0; i < tabs.Length; ++i) tabs[i].BackColor = i == (int)section ? AccentBlue : Background;
            inspector.AutoScrollPosition = Point.Empty;
            Empty(inspector);
            row = 7;
            if (Model.Target is not { } obj)
                Note("Escolha um objeto da cena para começar.");
            else if (obj.S("parent") != "")
            {
                Title("Objeto filho");
                Note("Os corpos físicos e agentes de navegação precisam ficar na raiz. Edite o objeto pai ou desagrupe a hierarquia antes de prosseguir.", 64);
                var root = obj;
                for (int i = 0; i < 64 && Model.Scene.Item("entities", root.S("parent")) is { } parent; ++i) root = parent;
                ActionRow("Selecionar raiz   •   " + root.S("name"), () => SelectTarget(root.S("id")), true);
            }
            else if (!Model.Flat && PhysicsMesh.SolidTerrain(obj))
            {
                Title("Terreno sólido");
                Note("O relevo e os buracos seguem a geometria do terreno. Edite a superfície no painel de terreno.", 56);
                if (Model.Collider is not { } material)
                    ActionRow("Adicionar material de contato", () => ChangeBody(() => Model.AddBody(false), true));
                else if (section == Section.Layers) LayerFields(material);
                else MotionAndMaterial(material, true);
            }
            else if (section == Section.Agent) AgentFields(obj);
            else if (Model.Collider is not { } body) AddBodyFields(obj);
            else if (section == Section.Layers) LayerFields(body);
            else if (section == Section.Joints) JointFields(body);
            else BodyFields(body);
            if (section == Section.Body) SceneFields();
            inspector.AutoScrollMinSize = new Size(0, row + 8);
        }
        finally { inspector.ResumeLayout(true); syncing = false; }
    }
    void Title(string title)
    {
        inspector.Add(Caption(title, 292, 25, Letters, 13, true), 12, row);
        row += 28;
    }
    void Note(string text, int height = 45, Color? color = null)
    {
        var label = inspector.Add(Caption(text, 293, height, color ?? Quiet, 12), 12, row);
        Tips.SetToolTip(label, text);
        row += height + 4;
    }
    void ActionRow(string label, Action task, bool main = false)
    {
        Command(inspector, label, 12, row, 291, task, main);
        row += 30;
    }
    void Picker(JsonObject parent, string key, string label, IEnumerable<Choice> options, string fallback = "")
    {
        inspector.Add(Caption(label, 104, 24, Letters, 12.5f), 12, row);
        var box = inspector.Add(new AuthoringChoice(181) { Name = key, AccessibleName = label }, 122, row);
        string current = parent.S(key, fallback);
        if (Model.Flat && key == "capsuleAxis" && current == "z") current = "y";
        foreach (var item in options)
        {
            int i = box.Items.Add(item);
            if (item.Id == current) box.SelectedIndex = i;
        }
        if (box.SelectedIndex < 0) box.SelectedIndex = box.Items.Add(new Choice(parent.S(key), "Alvo ausente"));
        if (key == "interpolation") Tips.SetToolTip(box, PhysicsRotation.InterpolationTip);
        box.SelectedIndexChanged += (_, _) =>
        {
            if (box.SelectedItem is Choice choice)
                ChangeBody(() => Model.Set(parent, key, choice.Id), key is not ("frictionCombine" or "bounceCombine" or "interpolation"));
        };
        row += 30;
    }
    NumericUpDown NumberBox(string label, string key, int x, int width, double min, double max, int precision,
        decimal step, double start)
    {
        var number = inspector.Add(new NumericUpDown
        {
            Width = width,
            Font = Face(12),
            Name = key,
            AccessibleName = label,
            TextAlign = HorizontalAlignment.Right,
            ForeColor = Letters,
            BackColor = FieldBg,
            BorderStyle = BorderStyle.FixedSingle,
            Minimum = (decimal)min,
            Maximum = (decimal)max,
            DecimalPlaces = precision,
            Increment = step,
            Value = (decimal)Math.Clamp(start, min, max)
        }, x, row + 1);
        number.Leave += (_, _) => Model.EndEdit();
        return number;
    }
    void Number(JsonObject parent, string key, string label, double min = -1e6, double max = 1e6, decimal step = .1m, int digits = 3, double fallback = 0)
    {
        inspector.Add(Caption(label, 166, 23, Letters, 12.5f), 12, row);
        var name = parent == Model.Collider && key == "gravity" ? "gravityFactor" : key;
        var input = NumberBox(label, name, 182, 121, min, max, digits, step, parent.N(key, fallback));
        input.ValueChanged += (_, _) => ChangeBody(() => Model.Set(parent, key, (double)input.Value, true));
        row += 28;
    }
    void Vector(JsonObject body, string key, string title)
    {
        inspector.Add(Caption(title, 83, 24, Letters, 12), 12, row);
        int n = Model.Flat ? 2 : 3;
        int width = (303 - 93) / n;
        for (int i = 0; i < n; ++i)
        {
            var axis = i;
            string name = "XYZ"[axis].ToString();
            double value = body[key]?[axis] is JsonNode numberValue
                ? double.Parse(numberValue.ToString(), CultureInfo.InvariantCulture)
                : key == "axis" && axis == 2 ? 1 : 0;
            var number = NumberBox(title + " " + name, key + name, 96 + i * width, width - 3, -1e6, 1e6, 3, .05m, value);
            Tips.SetToolTip(number, title + " " + name);
            number.ValueChanged += (_, _) => ChangeBody(() => Model.Axis(key, axis, (double)number.Value));
        }
        row += 28;
    }
    void AddBodyFields(JsonObject obj)
    {
        Title("Adicionar colisor");
        Note("A escala altera o tamanho. O centro gira com o objeto e usa unidades da cena, sem aplicar a escala.", 59);
        void Add(bool dynamic, bool sensor)
        {
            ChangeBody(() => Model.AddBody(dynamic, sensor), true);
            FocusTarget();
        }
        ActionRow("Caixa estática", () => Add(false, false), true);
        if (!Model.Flat && PhysicsMesh.Available(obj))
            ActionRow("Malha estática do objeto", CaptureMesh);
        ActionRow("Corpo dinâmico com gravidade", () => Add(true, false));
        ActionRow("Zona de gatilho", () => Add(false, true));
        if (obj["tiles"].B("solid"))
            Note("O mapa sólido já produz caixas por linha de blocos. Adicionar outro colisor criará uma forma adicional.", 55, Amber);
    }
    void SceneFields()
    {
        Title("Cena   /   Gravidade (m/s²)");
        Number(Model.Scene, "gravityX", "Gravidade X", digits: 4);
        Number(Model.Scene, "gravity", "Gravidade Y", digits: 4);
        if (!Model.Flat)
        {
            Number(Model.Scene, "gravityZ", "Gravidade Z", digits: 4);
            return;
        }
        var limit = Flag(inspector, "Limitar translação", 12, row, 291);
        limit.Name = "limitTranslation";
        limit.Checked = Model.Scene[PhysicsScene.Speed] != null;
        Tips.SetToolTip(limit, PhysicsScene.LimitTip);
        limit.CheckedChanged += (_, _) => ChangeBody(() => Model.LimitTranslation(limit.Checked), true);
        row += 28;
        if (!limit.Checked) return;
        inspector.Add(Caption(PhysicsScene.SpeedLabel, 130, 23, Letters, 12.5f), 12, row);
        var speed = inspector.Add(PhysicsScene.SpeedInput(Model.Scene, 157, FieldBg, Letters,
            value => ChangeBody(() => Model.Set(Model.Scene, PhysicsScene.Speed, value, true))), 146, row + 1);
        speed.Leave += (_, _) => Model.EndEdit();
        row += 28;
    }
    void CaptureMesh()
    {
        ChangeBody(() => Model.BakeMesh(project), true);
        if (warning == null) FocusTarget();
    }
    void BodyFields(JsonObject body)
    {
        Title("Corpo físico");
        bool mesh = body["triangleMesh"] != null;
        bool canBake = !Model.Flat && Model.Target is { } obj && PhysicsMesh.Available(obj);
        if (mesh)
        {
            Note("Malha estática   ·   " + PhysicsMesh.Summary(body["triangleMesh"]), 26);
            Note("A malha usa a escala do objeto. Após editar o modelo, atualize a cópia de colisão.", 43);
            if (!canBake) Note("A origem está indisponível. A cópia de colisão continua na cena.", 40, Amber);
        }
        else
        {
            Picker(body, "type", "Movimento", [new("static", "Estático"), new("dynamic", "Dinâmico"), new("kinematic", "Cinemático")]);
            Picker(body, "shape", "Forma", [new("box", "Caixa"), new("sphere", Model.Flat ? "Círculo" : "Esfera"), new("capsule", "Cápsula")]);
        }
        if (canBake)
        {
            if (Model.Target!["mesh"].S("shape") == "model")
                Note("Em GLB, a colisão fica na pose inicial do clipe.", 27);
            ActionRow(mesh ? "Atualizar malha de colisão" : "Usar malha do objeto", CaptureMesh);
        }
        if (mesh) ActionRow("Voltar à forma anterior", () => ChangeBody(Model.RemoveMesh, true));
        if (!mesh && body.S("shape") == "capsule")
        {
            var axes = new List<Choice> { new("x", "X • Horizontal"), new("y", "Y • Vertical") };
            if (!Model.Flat) axes.Add(new("z", "Z • Profundidade"));
            Picker(body, "capsuleAxis", "Eixo", axes, "y");
        }
        var trigger = Flag(inspector, "Gatilho   •   detectar sem empurrar", 12, row, 294);
        trigger.Name = "sensor";
        trigger.Checked = body.B("sensor");
        trigger.CheckedChanged += (_, _) => ChangeBody(() => Model.Set(body, "sensor", trigger.Checked), true);
        row += 27;
        if (!mesh) DetectionFields(body);
        Title(Model.Flat ? "Volume local   /   X, Y" : "Volume local   /   X, Y, Z");
        if (!mesh) Vector(body, "size", "Dimensões");
        Vector(body, "offset", mesh ? "Deslocar" : "Centro");
        if (!mesh && body.S("shape") == "sphere") Note("O menor diâmetro escalado define o raio da esfera ou círculo.", 37);
        if (!mesh && body.S("shape") == "capsule") Note("Aumente o tamanho no eixo escolhido para alongar a cápsula. O menor tamanho transversal define seu diâmetro.", 54);
        MotionAndMaterial(body);
    }
    void DetectionFields(JsonObject body)
    {
        var continuous = Flag(inspector, "Colisão contínua (CCD)", 12, row, 294);
        continuous.Name = "continuous";
        continuous.Checked = body.B("continuous");
        Tips.SetToolTip(continuous, "Detecta contatos e gatilhos durante o deslocamento e o giro. Útil para projéteis rápidos, paredes finas e pás giratórias.");
        row += 27;
        CheckBox? speculative = null;
        if (!Model.Flat)
        {
            speculative = Flag(inspector, "Antecipar contatos (especulativa)", 28, row, 276);
            speculative.Name = "speculative";
            speculative.Checked = body.B("speculative");
            speculative.Enabled = continuous.Checked;
            speculative.CheckedChanged += (_, _) => ChangeBody(() => Model.Set(body, "speculative", speculative.Checked));
            Tips.SetToolTip(speculative, "Estima o contato pelo movimento do ponto na superfície. Desmarque para varrer o arco até o primeiro toque.");
            row += 27;
        }
        CheckBox? sequential = null;
        if (!Model.Flat && body.S("type") == "dynamic" && body.S("shape") == "box")
        {
            sequential = Flag(inspector, "Apoio sequencial da caixa", 12, row, 294);
            sequential.Name = "sequential";
            int passes = Math.Max(1, (int)body.N("solverIterations"));
            if (body.N("solverIterations") == 0) passes = 6;
            sequential.Checked = body.N("solverIterations") > 0;
            sequential.Enabled = !continuous.Checked;
            sequential.CheckedChanged += (_, _) => ChangeBody(() => Model.Set(body, "solverIterations", sequential.Checked ? passes : 0));
            Tips.SetToolTip(sequential, "Contato discreto com caixa estática, sem atrito, quique, junta ou travas de posição. Desmarque para usar o apoio simétrico.");
            row += 27;
        }
        continuous.CheckedChanged += (_, _) =>
        {
            if (speculative != null) speculative.Enabled = continuous.Checked;
            if (sequential != null) sequential.Enabled = !continuous.Checked;
            ChangeBody(() => Model.Set(body, "continuous", continuous.Checked));
        };
    }
    void MotionAndMaterial(JsonObject body, bool terrain = false)
    {
        bool dynamic = body.S("type") == "dynamic";
        if (body.S("type") != "static") Vector(body, "velocity", "Velocidade");
        if (dynamic)
        {
            Number(body, "mass", "Massa", .001, 100000);
            Number(body, "gravity", "Fator de gravidade");
        }
        if (dynamic) Number(body, "drag", "Arrasto linear", 0, 1000, .05m);
        if (body.S("type") != "static")
        {
            FrozenAxes(body);
            Picker(body, "interpolation", "Interpolação",
                PhysicsRotation.Modes.Select(mode => new Choice(mode.Id, mode.Label)), "none");
            RotationFields(body, dynamic);
        }
        if (!body.B("sensor"))
        {
            Title("Material de contato");
            Choice[] policies = [new("default", "Padrão"), new("average", "Média"), new("mean", "Média geométrica"),
                Model.Flat ? new("multiply", "Produto") : new("minimum", "Mínimo"),
                Model.Flat ? new("minimum", "Mínimo") : new("multiply", "Produto"), new("maximum", "Máximo")];
            Number(body, "bounce", "Restituição", 0, 1, .05m);
            Picker(body, "bounceCombine", "Combinar", policies, "default");
            Number(body, "friction", Model.Flat ? "Atrito" : "Atrito dinâmico", 0, 4, .05m);
            if (!Model.Flat)
            {
                var different = Flag(inspector, "Separar atrito estático", 12, row, 292);
                different.Name = "differentGrip";
                different.Checked = body["staticFriction"] != null;
                different.CheckedChanged += (_, _) => ChangeBody(() => Model.SeparateGrip(different.Checked), true);
                row += 28;
                if (different.Checked) Number(body, "staticFriction", "Atrito estático", 0, 4, .05m);
            }
            Picker(body, "frictionCombine", "Combinar", policies, "default");
            Note("Duas regras padrão usam o maior valor. Entre regras diferentes, prevalece a última na ordem da lista.", 53);
        }
        Note("As formas giram com o objeto. Verde indica colisor, roxo indica gatilho e amarelo destaca a seleção.", 51);
        ActionRow(terrain ? "Remover material de contato" : "Remover colisor", () => ChangeBody(() => Model.Remove("collider"), true));
    }
    void LayerFields(JsonObject body)
    {
        Title("Camadas e máscara de contato");
        Note("Camadas definem a quais grupos o corpo pertence. A máscara indica quais grupos ele aceita. Ambos os corpos precisam aceitar o contato.", 58);
        int member = (int)body.N("layer"), mask = (int)body.N("mask");
        ActionRow("Aceitar todas as camadas", () => ChangeBody(() => Model.Set(body, "mask", 65535), true));
        ActionRow("Aceitar só as camadas deste corpo", () => ChangeBody(() => Model.Set(body, "mask", member), true));
        inspector.Add(Caption("Bit", 35, 23, Quiet, 12), 13, row);
        inspector.Add(Caption("Valor", 53, 23, Quiet, 12), 58, row);
        inspector.Add(Caption("Camada", 74, 23, Quiet, 12), 135, row);
        inspector.Add(Caption("Máscara", 76, 23, Quiet, 12), 225, row);
        row += 22;
        for (int i = 0; i < 16; ++i)
        {
            int bit = i;
            int flag = 1 << i;
            inspector.Add(Caption(i.ToString("00"), 39, 20, Quiet, 12), 13, row);
            inspector.Add(Caption(flag.ToString(), 61, 20, Letters, 12), 58, row);
            void Toggle(string key, int x, bool on)
            {
                var control = Flag(inspector, "", x, row, 26);
                control.Name = key + bit;
                control.AccessibleName = (key == "layer" ? "Camada " : "Máscara ") + bit;
                control.Checked = on;
                control.CheckedChanged += (_, _) =>
                {
                    int scroll = -inspector.AutoScrollPosition.Y;
                    ChangeBody(() => Model.Toggle(key, bit), true);
                    inspector.AutoScrollPosition = new Point(0, scroll);
                };
            }
            Toggle("layer", 150, (member & flag) != 0);
            Toggle("mask", 242, (mask & flag) != 0);
            row += 20;
        }
        int compatible = Model.Scene.Objects("entities").Count(e => e.S("id") != Model.Selected && e.B("active") &&
            e["collider"] is JsonObject other && PhysicsBounds.CanContact(body, other));
        Note($"Camadas  {member}    •    Máscara  {mask}" + Environment.NewLine + $"Pares possíveis com outros corpos ativos   {compatible}", 41);
    }
    void AgentFields(JsonObject obj)
    {
        Title("Navegação em grade");
        if (Model.Collider?["triangleMesh"] != null && Model.Agent == null)
        {
            Note("O agente precisa de um corpo móvel. Volte à forma anterior para adicionar navegação.", 52, Amber);
            return;
        }
        if (Model.Agent is not { } agent)
        {
            Note("O agente procura um alvo e contorna obstáculos estáticos e cinemáticos. Sem colisor prévio, a criação adiciona um corpo dinâmico.", 67);
            ActionRow("Adicionar agente", () =>
            {
                ChangeBody(Model.AddAgent, true);
                projection.SelectedIndex = Model.Flat ? 0 : 1;
                FocusTarget();
            }, true);
            return;
        }
        var choices = new List<Choice> { new("", "Jogador da cena") };
        var items = Model.Scene.Objects("entities").Where(o => o != obj).ToList();
        var duplicates = items.GroupBy(o => o.S("name")).ToDictionary(g => g.Key, g => g.Count());
        foreach (var target in items)
        {
            string name = target.S("name");
            if (duplicates[name] > 1) name += "   ·   " + choices.Count;
            choices.Add(new Choice(target.S("id"), name));
        }
        Picker(agent, "target", "Alvo", choices);
        Number(agent, "speed", "Velocidade");
        Number(agent, "range", "Alcance");
        Number(agent, "stop", "Distância de parada");
        Number(agent, "grid", "Célula da grade", .1, 50);
        Note(Model.Flat ? "A busca usa os eixos X e Y." : "A busca usa o plano horizontal XZ.", 36);
        Note("Azul tracejado indica o alcance e a direção do alvo. O círculo amarelo marca a distância de parada. O trajeto contínuo vem da simulação.", 61);
        if (Model.Collider.S("type") == "static")
            ActionRow("Converter o corpo em dinâmico", () => ChangeBody(() => Model.Set(Model.Collider!, "type", "dynamic"), true));
        ActionRow("Simular trajeto", () =>
        {
            projection.SelectedIndex = Model.Flat ? 0 : 1;
            trace.Checked = showAgents.Checked = true;
            FocusTarget();
            _ = BeginPreview(false);
        }, true);
        ActionRow("Remover agente", () => ChangeBody(() => Model.Remove("agent"), true));
    }
}
