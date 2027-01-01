// SPDX-License-Identifier: MIT
using System.Runtime.CompilerServices;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Estado exclusivo da interface. Abrir um grupo não cria componentes nem entradas de histórico.
    readonly HashSet<string> bodyGroups = ["Restrições"];
    readonly ConditionalWeakTable<JsonObject, JsonNode> previousGravity = new();

    bool BodyGroup(Rows ui, string title, string summary = "")
    {
        var s = ui.Surface;
        bool open = bodyGroups.Contains(title);
        int y = ui.Y;
        ui.Y += 22;
        var area = new Rectangle(ui.Indent - 12, y, ui.End - ui.Indent + 12, 21);
        if (!s.Bounds.IntersectsWith(area)) return open;
        if (s.Hot(area)) s.Fill(area, Chrome.Button, 2);
        s.Icon(open ? "drop" : "right", area.X, y + 3, 15, Chrome.Text);
        int start = area.X + 17;
        int split = Math.Max(ui.Split, start + 112);
        bool showSummary = !open && summary != "" && split + 62 <= area.Right;
        s.Label(title, new(start, y, (showSummary ? split : area.Right) - start, 21), Chrome.Light, 12.5f, true);
        if (showSummary) s.Label(summary, new(split, y, area.Right - split, 21), Chrome.Quiet, 12);
        s.Area(area, title, () =>
        {
            if (!bodyGroups.Remove(title)) bodyGroups.Add(title);
            details.Invalidate();
        });
        return open;
    }

    // O formato nativo reúne forma e movimento no mesmo objeto. Cada edição aplica
    // apenas a propriedade visível aos alvos compatíveis, em uma única transação.
    void BodySections(Rows ui, JsonObject entity, JsonObject body, bool current)
    {
        bool flat = (game?.Scene ?? scene).S("mode") == "2D";
        bool moving = body.S("type") is "dynamic" or "kinematic", dynamic = body.S("type") == "dynamic";
        var all = InspectedGroup(entity).Select(e => e["collider"]).OfType<JsonObject>().ToArray();
        bool hasMesh = body["triangleMesh"] != null;
        var primitives = all.Where(c => c["triangleMesh"] == null).ToArray();
        var bodies = all.Where(c => c.S("type") != "static").ToArray();
        var dynamics = bodies.Where(c => c.S("type") == "dynamic").ToArray();
        var spinning = flat ? bodies : dynamics;
        string Caption(string full, string compact) => ui.Split - ui.Indent >= full.Length * 7 + 4 ? full : compact;

        void Edit(JsonObject[] targets, Action<JsonObject> change)
        {
            if (!CanEdit || body.Root != project || targets.Length == 0 || targets.Any(c => c.Root != project)) return;
            Change(() => { foreach (var c in targets) change(c); });
        }
        bool Mixed<T>(JsonObject[] targets, Func<JsonObject, T> read)
        {
            if (targets.Length < 2) return false;
            T first = read(body);
            return targets.Any(c => c != body && !EqualityComparer<T>.Default.Equals(read(c), first));
        }
        void Choice(JsonObject[] targets, string title, string tip, Func<JsonObject, string> read,
            IEnumerable<(string Id, string Label)> choices, Action<JsonObject, string> set)
        {
            string value = read(body);
            bool mixed = Mixed(targets, read);
            string label = mixed ? "—" : choices.FirstOrDefault(m => m.Id == value).Label ?? value;
            ui.Choice(title, label, () => MenuAt(choices.Select(m => (m.Label, (Action)(() =>
            {
                if (mixed || m.Id != value) Edit(targets, c => set(c, m.Id));
            })))), tip);
        }
        void Flag(JsonObject[] targets, string title, string tip, Func<JsonObject, bool> read,
            Action<JsonObject, bool> set, bool mixedValue = true)
        {
            bool value = read(body), mixed = Mixed(targets, read);
            ui.ToggleAt(ui.CaptionRow(title, tip), value, title,
                () => Edit(targets, c => set(c, mixed ? mixedValue : !value)), mixed);
        }
        void Scalar(JsonObject[] targets, string title, string tip, string key, double min, double max,
            double fallback = 0, bool slider = false)
        {
            double Read(JsonObject c) => c.N(key, fallback);
            var r = ui.CaptionRow(title, tip);
            void Write(double n) => Edit(targets, c => c[key] = n);
            bool mixed = Mixed(targets, Read);
            if (slider && !mixed) ui.ScaleAt(r, title, Read(body), min, max, Write);
            else ui.NumberAt(r, title, Read(body), Write, min, max, mixed: mixed);
        }
        void Vector(JsonObject[] targets, string key, string caption, string label, string tip,
            double min = -1e6, double max = 1e6)
        {
            bool spin = key == "angularVelocity";
            double Read(JsonObject c, int axis) => PhysicsRotation.ReadAxis(c, key, axis) * (spin ? PhysicsRotation.Degrees : 1);
            void SetAxis(int axis, double value) => Edit(targets, c =>
            {
                c[key] = PhysicsRotation.WithAxis(c, key, axis, spin ? PhysicsRotation.Radians(value) : value, flat);
            });
            if (flat && key is "angularVelocity" or "inertiaTensor")
            {
                ui.NumberAt(ui.CaptionRow(caption, tip), label + " Z", Read(body, 2), value => SetAxis(2, value),
                    min, max, mixed: Mixed(targets, c => Read(c, 2)));
                return;
            }
            int mixed = 0;
            double[] values = new double[flat ? 2 : 3];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = Read(body, i);
                if (Mixed(targets, c => Read(c, i))) mixed |= 1 << i;
            }
            ui.VectorAt(ui.CaptionRow(caption, tip), label, values, SetAxis, min, max, mixed);
        }
        void TypeRow() => Choice(primitives, "Tipo de corpo", "Body Type · Estático, dinâmico ou cinemático.",
            c => c.S("type"), OptionsFor("collider", "type")!.Select(id => (id, OptionName(id))), (c, type) =>
            {
                expanded.Add(type == "static" ? "collider" : "rigidbody");
                SetInspectorBodyType(c, type);
            });
        void Simulated() => Flag(all, "Simulado",
            "Simulated · Inclui o corpo, o colisor e as juntas na simulação 2D durante o jogo.",
            c => c.B("simulated", true), (c, on) => c["simulated"] = on);
        void Mass()
        {
            if (flat)
            {
                Flag(dynamics, "Massa automática", "Use Auto Mass · Calcula pela área e densidade. Um sensor ou densidade zero usa 1 kg. A massa manual é mantida.",
                    c => c.B("useAutoMass"), (c, on) => c["useAutoMass"] = on);
                if (dynamics.Any(c => c.B("useAutoMass")))
                {
                    bool automatic = dynamics.All(c => c.B("useAutoMass"));
                    bool fallback = automatic && dynamics.All(c => c.B("sensor") || c.N("density", 1) == 0);
                    double min = double.PositiveInfinity, max = 0;
                    foreach (var c in dynamics)
                    {
                        double kg = InspectorMass2D(c);
                        min = Math.Min(min, kg);
                        max = Math.Max(max, kg);
                    }
                    string note = fallback ? "Sensor ou densidade zero" :
                        automatic ? "Calculada pela área e densidade" : "Modos de massa diferentes";
                    string low = Print(min), high = Print(max);
                    // Evite mostrar duas massas distintas como "1 a 1 kg" por arredondamento.
                    if (min != max && low == high)
                    {
                        low = min.ToString("R", CultureInfo.InvariantCulture);
                        high = max.ToString("R", CultureInfo.InvariantCulture);
                    }
                    string value = min == max ? low + " kg" : $"{low} a {high} kg";
                    string status = (min == max ? "" : "Massas diferentes · ") + value + " · " + note;
                    var area = ui.CaptionRow("Massa (kg)", "Mass · " + status);
                    if (min != max) value = value.Length * 7 + 24 <= area.Width ? "—  " + value : "—  Valores diferentes";
                    ui.Cell(area, value, status, null);
                    return;
                }
            }
            Scalar(dynamics, "Massa (kg)", "Mass · Massa em quilogramas.", "mass", .001, 1e5);
        }
        void RigidMenu()
        {
            var list = new List<(string, Action)> {
                ("Mostrar somente esta seção", () => SetSections(false, "rigidbody")),
                ("Copiar corpo e colisor", () => CopyComponent(entity, "collider")) };
            if (componentData?.Key == "collider") list.Add(("Colar corpo e colisor", () => RequestPaste(entity)));
            list.Add(("Remover corpo e manter colisor", () => { expanded.Add("collider"); Edit(bodies, c => c["type"] = "static"); }));
            MenuAt(list);
        }
        void Detection(JsonObject[] targets) => Choice(targets, Caption("Detecção de colisão", "Detecção"),
            "Collision Detection · A detecção contínua verifica o trajeto entre passos, inclusive em sensores.",
            c => c.B("continuous") ? "continuous" : "discrete", [("discrete", "Discreta"), ("continuous", "Contínua")],
            (c, id) => c["continuous"] = id == "continuous");
        void Locks(bool rotation)
        {
            string key = rotation ? "rotationLocks" : "locks";
            var targets = rotation ? spinning : bodies;
            int count = !flat ? 3 : rotation ? 1 : 2;
            int bits = (int)body.N(key), mixed = 0;
            foreach (var c in targets) mixed |= (int)c.N(key) ^ bits;
            ui.AxisLocks(bits, count, bit =>
            {
                bool freeze = (mixed & bit) != 0 || (bits & bit) == 0;
                Edit(targets, c =>
                {
                    int mask = (int)c.N(key);
                    if (flat && rotation) mask &= 4;
                    c[key] = freeze ? mask | bit : mask & ~bit;
                });
            }, rotation, mixed);
        }
        void MassProperties()
        {
            Flag(bodies, Caption("Centro de massa auto.", "Centro auto."), "Automatic Center Of Mass · " + PhysicsRotation.CenterTip,
                c => c["centerOfMass"] == null, (c, auto) =>
                {
                    if (auto) c.Remove("centerOfMass");
                    else c["centerOfMass"] ??= PhysicsRotation.ManualCenter(c, flat);
                }, mixedValue: false);
            if (body["centerOfMass"] != null && bodies.All(c => c["centerOfMass"] != null))
                Vector(bodies, "centerOfMass", "Centro de massa", "Centro de massa", "Center Of Mass · " + PhysicsRotation.CenterTip);
            if (!dynamic) return;
            Flag(dynamics, "Inércia automática", "Automatic Tensor · " + PhysicsRotation.InertiaTip,
                c => c["inertiaTensor"] == null, (c, auto) =>
                {
                    if (!auto) c["inertiaTensor"] ??= flat ? new JsonArray(0, 0, 1) : new JsonArray(1, 1, 1);
                    else
                    {
                        c.Remove("inertiaTensor");
                        c.Remove("inertiaTensorRotation");
                    }
                }, mixedValue: false);
            if (body["inertiaTensor"] == null || dynamics.Any(c => c["inertiaTensor"] == null)) return;
            Vector(dynamics, "inertiaTensor", flat ? "Inércia Z (kg·m²)" : "Tensor (kg·m²)", "Inércia",
                "Inertia Tensor · Momento de inércia local em kg·m². Em 3D, zero bloqueia a resposta ao torque no eixo.",
                flat ? PhysicsRotation.MinInertia2D : 0, PhysicsRotation.MaxInertia);
            if (!flat) Vector(dynamics, "inertiaTensorRotation", "Eixos do tensor (°)", "Eixos de inércia",
                "Inertia Tensor Rotation · " + PhysicsRotation.InertiaAxesTip);
        }

        if (moving && ui.Section("rigidbody", flat ? "Corpo rígido   ·   Rigidbody2D" : "Corpo rígido   ·   Rigidbody", "cube", RigidMenu))
        {
            ui.Y += 4;
            if (flat) { TypeRow(); Simulated(); }
            if (dynamic)
            {
                Mass();
                Scalar(dynamics, Caption("Amortecimento linear", "Amort. linear"),
                    "Linear Damping · Amortecimento da velocidade linear.", "drag", 0, 1000);
                Scalar(dynamics, Caption("Amortecimento angular", "Amort. angular"),
                    "Angular Damping · Amortecimento da velocidade angular.", "angularDamping", 0, 1000, .05);
            }
            if (!flat) MassProperties();
            if (dynamic)
            {
                if (!flat)
                    Flag(dynamics, "Usar gravidade", "Use Gravity · Ativa ou desativa a gravidade da cena.",
                        c => c.N("gravity") != 0, (c, on) =>
                        {
                            // A Somnium armazena um fator numérico. Conserve o valor de cada
                            // objeto quando a caixa for desligada e religada no Inspetor.
                            if (on == (c.N("gravity") != 0)) return;
                            if (!on)
                            {
                                previousGravity.AddOrUpdate(c, c["gravity"]!.DeepClone());
                                c["gravity"] = 0;
                            }
                            else c["gravity"] = previousGravity.TryGetValue(c, out var prior) ? prior.DeepClone() : 1;
                        });
                if (flat || dynamics.All(c => c.N("gravity") != 0))
                    Scalar(dynamics, Caption("Fator de gravidade", "Gravidade (×)"), "Gravity Scale · Multiplica a gravidade da cena. Zero desativa e valores negativos invertem o sentido.",
                        "gravity", -1e6, 1e6);
            }
            if (!flat)
                Flag(bodies, "Cinemático", "Is Kinematic · O corpo segue comandos de movimento e ignora forças e torques.",
                    c => c.S("type") == "kinematic", (c, on) => c["type"] = on ? "kinematic" : "dynamic");
            if (flat) Detection(bodies);
            Choice(bodies, "Interpolação", "Interpolate · " + PhysicsRotation.InterpolationTip,
                c => c.S("interpolation", "none"), PhysicsRotation.Modes, (c, id) => c["interpolation"] = id);
            if (!flat) Detection(bodies);
            ui.Y += 3;
            if (BodyGroup(ui, "Restrições"))
            {
                Locks(false);
                if (dynamic || flat) Locks(true);
            }
            if (BodyGroup(ui, "Movimento inicial"))
            {
                Vector(bodies, "velocity", "Velocidade (m/s)", "Velocidade", "Linear Velocity · Velocidade inicial nos eixos do mundo em metros por segundo.");
                if (!flat && dynamic)
                {
                    Flag(dynamics, "Limitar velocidade", PhysicsRotation.SpeedTip, PhysicsRotation.SpeedLimited,
                        (c, on) =>
                        {
                            if (!on) c.Remove("maxLinearVelocity");
                            else if (!PhysicsRotation.SpeedLimited(c)) c["maxLinearVelocity"] = PhysicsRotation.InitialSpeedLimit;
                        });
                    if (dynamics.All(PhysicsRotation.SpeedLimited))
                        Scalar(dynamics, Caption("Velocidade máx. (m/s)", "Vel. máx. (m/s)"), PhysicsRotation.SpeedTip,
                            "maxLinearVelocity", 0, PhysicsRotation.UnlimitedSpeed);
                }
                if (dynamic || flat)
                    Vector(spinning, "angularVelocity", flat ? "Giro Z (°/s)" : "Giro (°/s)", "Giro inicial",
                        "Angular Velocity · Velocidade angular inicial em graus por segundo nos eixos do mundo.",
                        -PhysicsRotation.MaxDegrees, PhysicsRotation.MaxDegrees);
                if (!flat && dynamic)
                    ui.NumberAt(ui.CaptionRow("Giro máx. (°/s)", "Max Angular Velocity · Limite da velocidade angular total em graus por segundo."),
                        "Giro máximo", PhysicsRotation.Limit(body), n => Edit(dynamics, c => c["maxAngularVelocity"] = PhysicsRotation.Radians(n)),
                        0, PhysicsRotation.MaxDegrees, mixed: Mixed(dynamics, PhysicsRotation.Limit));
            }
            if (flat && BodyGroup(ui, "Centro de massa e inércia")) MassProperties();
            if (current && body["joint"] != null) ui.Button("Editar junta…", OpenPhysics, "link");
            ui.Y += 5;
        }
        if (!ui.Section("collider", InspectorTitle("collider", body), hasMesh ? "mesh" : ColliderSymbol(body.S("shape")), () => ComponentActions(entity, "collider"))) return;
        ui.Y += 4;
        if (!moving && !hasMesh)
        {
            TypeRow();
            if (flat) Simulated();
            Detection(all.Where(c => c.S("type") == "static").ToArray());
        }
        if (!hasMesh)
            Choice(primitives, "Forma", "Forma do colisor", c => c.S("shape"),
                [("box", "Caixa"), ("sphere", flat ? "Círculo" : "Esfera"), ("capsule", "Cápsula")], (c, id) => c["shape"] = id);
        if (hasMesh)
        {
            ui.Notice("Estático   ·   " + PhysicsMesh.Summary(body["triangleMesh"]), false);
            if (all.Length > 1) ui.Notice("Contagem do objeto ativo.", false);
        }
        if (current && !flat && !moving)
        {
            var owners = all.Select(c => c.Parent).OfType<JsonObject>().ToArray();
            if (owners.Length == all.Length && owners.All(PhysicsMesh.Available))
            {
                if (owners.Any(o => o["mesh"].S("shape") == "model")) ui.Notice("GLB usa a pose inicial do clipe.", false);
                ui.Button(primitives.Length == 0 ? "Atualizar malha de colisão" : "Usar malha do objeto",
                    () => BakeColliders(owners), "mesh");
            }
            else if (hasMesh && all.Length == 1) ui.Notice("Sem origem para atualizar a malha.");
            if (hasMesh)
            {
                var meshes = all.Where(c => c["triangleMesh"] != null).ToArray();
                ui.Button("Voltar à forma anterior", () => Edit(meshes, c => c.Remove("triangleMesh")), "collider");
            }
        }
        if (flat && dynamic && body.B("useAutoMass") && !body.B("sensor"))
            Scalar(dynamics.Where(c => c.B("useAutoMass") && !c.B("sensor")).ToArray(), Caption("Densidade (kg/m²)", "Densidade"),
                "Density · Massa por unidade de área (kg/m²). Densidade zero dá massa automática de 1 kg.", "density", 0, 1e6, 1);
        Flag(all, "Sensor", "Is Trigger · Dispara eventos de passagem sem bloquear o movimento.",
            c => c.B("sensor"), (c, on) => c["sensor"] = on);
        if (!body.B("sensor") && BodyGroup(ui, "Material físico"))
        {
            var solids = all.Where(c => !c.B("sensor")).ToArray();
            void Combine(string key, string title, string tip) =>
                Choice(solids, title, tip, c => c.S(key, "default"),
                    [("default", "Padrão"), ("average", "Média"), ("mean", "Média geométrica"),
                     flat ? ("multiply", "Produto") : ("minimum", "Mínimo"),
                     flat ? ("minimum", "Mínimo") : ("multiply", "Produto"), ("maximum", "Máximo")],
                    (c, id) => c[key] = id);
            Scalar(solids, flat ? "Atrito" : Caption("Atrito dinâmico", "Atrito din."), "Friction · Resistência ao deslizamento entre superfícies.", "friction", 0, 4, slider: true);
            if (!flat)
            {
                Flag(solids, Caption("Separar atrito estático", "Separar atrito"), "Sem esta opção, o atrito estático acompanha o dinâmico.",
                    c => c["staticFriction"] != null, (c, on) =>
                    {
                        if (on) c["staticFriction"] ??= c.N("friction");
                        else c.Remove("staticFriction");
                    });
                if (body["staticFriction"] != null)
                    Scalar(solids.Where(c => c["staticFriction"] != null).ToArray(), Caption("Atrito estático", "Atrito est."),
                        "Atrito que mantém as superfícies em repouso relativo.", "staticFriction", 0, 4, slider: true);
            }
            Scalar(solids, "Restituição", "Bounciness · Fração da velocidade devolvida no choque.", "bounce", 0, 1, slider: true);
            Combine("frictionCombine", "Combinar atrito", "Friction Combine · Regra para combinar o atrito do par.");
            Combine("bounceCombine", Caption("Combinar restituição", "Combinar rebote"), "Bounce Combine · Regra para combinar a restituição do par.");
        }
        Vector(all, "offset", flat || hasMesh ? "Deslocamento" : "Centro", flat || hasMesh ? "Deslocamento" : "Centro",
            (flat ? "Offset" : "Center") + " · Deslocamento nos eixos locais do objeto, em unidades da cena e sem aplicar a escala.");
        string shape = hasMesh ? "mesh" : body.S("shape");
        var sameShape = all.Where(c => (c["triangleMesh"] != null ? "mesh" : c.S("shape")) == shape).ToArray();
        if (sameShape.Length != all.Length) ui.Notice("Dimensões só para a mesma forma.", false);
        if (shape == "sphere" || shape == "capsule" && !flat)
        {
            bool capsule = shape == "capsule";
            ui.NumberAt(ui.CaptionRow("Raio", "Radius · Raio local. Alterar o raio uniformiza os diâmetros transversais."), "Raio",
                LocalRadius(body, flat), n => Edit(sameShape, c => SetLocalRadius(c, flat, n)), .0005, 5e5,
                mixed: Mixed(sameShape, c => LocalRadius(c, flat)));
            if (capsule)
            {
                static double Height(JsonObject c) => Math.Abs(PhysicsRotation.ReadAxis(c, "size", PhysicsBounds.AxisOf(c, false)));
                ui.NumberAt(ui.CaptionRow("Altura", "Height · Comprimento total da cápsula, incluindo as pontas. O mínimo físico é o diâmetro."),
                    "Altura", Height(body), n => Edit(sameShape, c => c["size"]![PhysicsBounds.AxisOf(c, false)] = n),
                    .001, 1e6, mixed: Mixed(sameShape, Height));
            }
        }
        bool hasSize = shape == "box" || shape == "capsule" && flat;
        if (hasSize)
            Vector(sameShape, "size", "Tamanho", "Tamanho", "Size · Dimensões locais antes da escala do objeto.", .001);
        if (shape == "capsule")
            Choice(sameShape, "Direção", "Direction · Eixo longitudinal da cápsula.",
                c => "xyz"[PhysicsBounds.AxisOf(c, flat)].ToString(),
                flat ? [("x", "Horizontal (X)"), ("y", "Vertical (Y)")] : [("x", "Eixo X"), ("y", "Eixo Y"), ("z", "Eixo Z")],
                (c, id) => SetCapsuleDirection(c, flat, id));
        if (!hasMesh && !hasSize && BodyGroup(ui, "Dimensões por eixo"))
            Vector(sameShape, "size", "Tamanho", "Tamanho", "Size · Vetor original. A física usa o menor diâmetro após a escala.", .001);
        if (BodyGroup(ui, "Camadas", Mixed(all, c => c.N("mask")) ? "—" : body.N("mask") switch
            { 0 => "Ignora todas", 65535 => "Aceita todas", var mask => $"Máscara {mask}" }))
        {
            // As 16 camadas da física são independentes da camada de renderização.
            // O número continua editável para reutilizar uma máscara de código.
            void MaskRow(string key, string title, string tip)
            {
                bool membership = key == "layer";
                int Read(JsonObject c) => (int)c.N(key);
                bool mixed = Mixed(all, Read);
                int value = Read(body);
                string label = mixed ? "—" : value switch
                {
                    0 => "Nenhuma", 65535 => "Todas",
                    _ when (value & (value - 1)) == 0 => "Camada " + System.Numerics.BitOperations.TrailingZeroCount((uint)value),
                    _ => string.Join(", ", Enumerable.Range(0, 16).Where(i => (value & (1 << i)) != 0))
                };
                void Set(int n) { if (mixed || n != value) Edit(all, c => c[key] = n); }
                void Open()
                {
                    var list = new List<(string, Action)> { ("Todas", () => Set(65535)) };
                    if (membership) list.Add(("Somente a camada 0", () => Set(1)));
                    else list.Add(("Nenhuma", () => Set(0)));
                    for (int i = 0; i < 16; i++)
                    {
                        int bit = 1 << i;
                        bool HasBit(JsonObject c) => (Read(c) & bit) != 0;
                        bool remove = all.All(HasBit);
                        string state = remove ? "✓" : all.Any(HasBit) ? "—" : "    ";
                        list.Add(($"{state}   Camada {i:00}    ·    {bit}", () => ToggleBodyLayer(all, key, bit)));
                    }
                    MenuAt(list, 2);
                }
                var area = ui.CaptionRow(title, tip);
                int width = Math.Min(66, Math.Max(46, area.Width / 3));
                ui.Cell(new(area.X, area.Y, area.Width - width - 4, area.Height), label, "Escolher camadas · " + title, Open, true);
                ui.NumberAt(new(area.Right - width, area.Y, width, area.Height), title, value, n => Set((int)n),
                    membership ? 1 : 0, 65535, true, mixed: mixed);
            }
            MaskRow("layer", "Camada física", "Grupos aos quais o colisor pertence. Selecione uma ou mais camadas físicas.");
            MaskRow("mask", "Máscara", "Camadas aceitas em contato. Ambos os colisores precisam aceitar o par.");
        }
        if (current) { ui.Y += 4; ui.Button("Física e navegação", OpenPhysics, "collider"); }
        ui.Y += 5;
    }

    void BakeColliders(JsonObject[] owners)
    {
        if (!CanEdit || scene.S("mode") == "2D" || owners.Length == 0 || owners.Any(e => e.Root != project)) return;
        var updates = new List<(JsonObject Owner, JsonObject Mesh)>();
        foreach (var owner in owners)
        {
            try
            {
                var data = PhysicsMesh.Bake(owner, project);
                if (!JsonNode.DeepEquals(owner["collider"]?["triangleMesh"], data)) updates.Add((owner, data));
            }
            catch (InvalidDataException ex)
            {
                Log($"{owner.S("name")} · {ex.Message}", true);
                return;
            }
        }
        if (updates.Count == 0) { Log("A malha de colisão já corresponde à geometria do objeto."); return; }
        // Nenhum objeto muda se uma das origens falhar.
        Change(() =>
        {
            foreach (var (owner, data) in updates)
            {
                owner["collider"] ??= Catalog["defaults"]!["collider"]!.DeepClone();
                owner["collider"]!["triangleMesh"] = data;
            }
            expanded.Add("collider");
        });
    }

    void ToggleBodyLayer(JsonObject[] targets, string key, int bit)
    {
        if (!CanEdit || targets.Length == 0 || targets.Any(c => c.Root != project)) return;
        bool remove = targets.All(c => ((int)c.N(key) & bit) != 0);
        if (key == "layer" && remove && targets.Any(c => (int)c.N(key) == bit))
        {
            Log("Cada colisor precisa pertencer a pelo menos uma camada física.", true);
            return;
        }
        Change(() =>
        {
            foreach (var c in targets)
            {
                int bits = (int)c.N(key);
                c[key] = remove ? bits & ~bit : bits | bit;
            }
        });
    }

    // Mesmas dimensões e limites de effectiveMass em engine/body-access.ts.
    // A leitura usa a escala do dono de cada colisor e preserva a massa manual.
    static double InspectorMass2D(JsonObject c)
    {
        if (c.S("type") != "dynamic" || !c.B("useAutoMass")) return c.N("mass", 1);
        double density = c.N("density", 1);
        if (c.B("sensor") || density == 0) return 1;
        double Size(int axis)
        {
            double scale = c.Parent is JsonObject owner && owner["scale"] is JsonArray { Count: 3 }
                ? PhysicsRotation.ReadAxis(owner, "scale", axis) : 1;
            return Math.Max(.002, Math.Abs(PhysicsRotation.ReadAxis(c, "size", axis) * scale));
        }
        double x = Size(0), y = Size(1), kg;
        if (c.S("shape") == "sphere")
        {
            double radius = Math.Min(x, y) / 2;
            kg = density * Math.PI * (radius * radius);
        }
        else if (c.S("shape") == "capsule")
        {
            var (length, diameter) = PhysicsBounds.AxisOf(c, true) == 0 ? (x, y) : (y, x);
            double radius = diameter / 2;
            kg = density * (diameter * Math.Max(0, length - diameter) + Math.PI * (radius * radius));
        }
        else kg = density * x * y;
        return Math.Clamp(kg, .0001, 1e6);
    }

    static void SetInspectorBodyType(JsonObject c, string type)
    {
        if (c["triangleMesh"] != null && type != "static") throw new InvalidDataException(PhysicsMesh.StaticOnly);
        // Mesma conversão de MakeDynamic ao ativar um colisor estático.
        if (type == "dynamic" && c.S("type") == "static" && c.N("gravity") == 0) c["gravity"] = 1;
        c["type"] = type;
    }

    // Os vetores antigos podem ter diâmetros distintos. A leitura nunca os
    // normaliza. O núcleo usa o menor diâmetro após aplicar a escala.
    static double LocalRadius(JsonObject c, bool flat)
    {
        int axis = PhysicsBounds.AxisOf(c, flat);
        double diameter = double.MaxValue;
        for (int i = 0; i < (flat ? 2 : 3); i++)
            if (i != axis) diameter = Math.Min(diameter, Math.Abs(PhysicsRotation.ReadAxis(c, "size", i)));
        return diameter * .5;
    }

    static void SetLocalRadius(JsonObject c, bool flat, double radius)
    {
        int axis = PhysicsBounds.AxisOf(c, flat);
        for (int i = 0; i < (flat ? 2 : 3); i++)
            if (i != axis) c["size"]![i] = 2 * radius;
    }

    static void SetCapsuleDirection(JsonObject c, bool flat, string direction)
    {
        int old = PhysicsBounds.AxisOf(c, flat), next = "xyz".IndexOf(direction, StringComparison.Ordinal);
        // Em 3D a altura acompanha a nova direção. Em 2D o vetor de tamanho
        // permanece nos eixos originais, como na API CapsuleCollider2D.
        if (!flat && old != next)
        {
            var size = c["size"]!;
            var height = size[old]!.DeepClone();
            size[old] = size[next]!.DeepClone();
            size[next] = height;
        }
        c["capsuleAxis"] = direction;
    }
}
