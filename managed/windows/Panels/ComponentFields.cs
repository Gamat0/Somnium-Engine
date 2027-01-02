// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    static string[]? OptionsFor(string group, string property) => (group, property) switch
    {
        ("controller", "mode") => ["top", "platform", "walk", "fly", "first"],
        ("collider", "shape") => ["box", "sphere", "capsule"],
        ("collider", "type") => ["static", "dynamic", "kinematic"],
        ("light", "type") => ["point", "sun", "spot", "ambient", "global2d", "spot2d"],
        ("camera", "projection") => ["orthographic", "perspective"],
        ("ui", "type") => ["label", "image", "button", "bar"],
        ("ui", "align") => ["left", "center", "right"],
        ("sound", "tone") => ["chime", "tap", "error", "jump", "none"],
        _ => null
    };
    static string OptionName(string name) => name switch
    {
        "top" => "Vista de cima",
        "platform" => "Plataforma",
        "walk" => "Caminhar",
        "fly" => "Voar",
        "first" => "Primeira pessoa",
        "static" => "Estático",
        "dynamic" => "Dinâmico",
        "kinematic" => "Cinemático",
        "point" => "Pontual",
        "sun" => "Direcional",
        "spot" => "Refletor",
        "ambient" => "Ambiente",
        "global2d" => "Global 2D",
        "spot2d" => "Local 2D",
        "orthographic" => "Ortográfica",
        "perspective" => "Perspectiva",
        "left" => "Esquerda",
        "center" => "Centro",
        "right" => "Direita",
        "chime" => "Sino",
        "tap" => "Toque",
        "error" => "Erro",
        "none" => "Nenhum",
        _ => TitleOf(name)
    };
    void SpriteLightRows(Rows ui, JsonObject mesh, JsonObject[] targets)
    {
        var sprites = targets.Where(o => !o.B("locked") && o.Root == project)
            .Select(o => o["mesh"]).OfType<JsonObject>().Where(m => m.S("shape") == "sprite").ToArray();
        bool lit = mesh.B("spriteLit");
        bool mixed = sprites.Any(m => m.B("spriteLit") != lit);
        int layer = (int)mesh.N("spriteLayer");
        void Set(string key, JsonNode value)
        {
            if (!CanEdit || mesh.Root != project || sprites.Length == 0 || sprites.All(m => JsonNode.DeepEquals(m[key], value))) return;
            Change(() => { foreach (var sprite in sprites) sprite[key] = value.DeepClone(); });
        }
        const string label = "Receber luz 2D";
        ui.ToggleAt(ui.CaptionRow(label, "Sem luz 2D atingindo esta camada, o sprite ficará preto."),
            lit, label, () => Set("spriteLit", mixed || !lit), mixed);
        if (!lit && !mixed && mesh["spriteLayer"] == null) return;
        const string title = "ID de ordenação";
        ui.NumberAt(ui.CaptionRow(title, "ID da camada de ordenação do sprite. O padrão é 0."), title,
            layer, n => Set("spriteLayer", (int)n), int.MinValue, int.MaxValue, integer: true,
            mixed: sprites.Any(m => m.N("spriteLayer") != layer));
    }

    void Light2DRows(Rows ui, JsonObject owner, JsonObject light)
    {
        var sources = InspectedGroup(owner).Where(o => !o.B("locked") && o.Root == project)
            .Select(o => o["light"]).OfType<JsonObject>().Where(l => l.S("type") is "global2d" or "spot2d").ToArray();
        if (light.S("type") == "spot2d")
        {
            var local = sources.Where(l => l.S("type") == "spot2d").ToArray();
            foreach (var field in EffectsSession.Local2DFields)
            {
                var initial = light.N(field.Key, field.Default);
                bool mixed = local.Any(l => l.N(field.Key, field.Default) != initial);
                ui.NumberAt(ui.CaptionRow(field.Label), field.Label, initial, value =>
                {
                    if (!CanEdit || light.Root != project || local.All(l => l.N(field.Key, field.Default) == value)) return;
                    Change(() => { foreach (var source in local) source[field.Key] = value; });
                }, 0, field.Max, mixed: mixed);
            }
            ui.Notice("Gire em Z para orientar o cone (+Y).", false);
        }
        void Set(JsonArray? value)
        {
            if (!CanEdit || light.Root != project || sources.All(l => JsonNode.DeepEquals(l["spriteLayers"], value))) return;
            Change(() =>
            {
                foreach (var source in sources)
                    if (value == null) source.Remove("spriteLayers");
                    else source["spriteLayers"] = value.DeepClone();
            });
        }
        void Choose()
        {
            string? input = EffectsSession.AskLayerIds(this, light);
            if (input == null) return;
            try { Set(EffectsSession.ParseLayerIds(input)); }
            catch (InvalidDataException ex) { Log(ex.Message, true); }
        }
        string label = sources.Any(l => !JsonNode.DeepEquals(l["spriteLayers"], light["spriteLayers"]))
            ? "—" : EffectsSession.LayerLabel(light);
        ui.Choice("Camadas 2D", label, () => MenuAt([
            ("Todas", () => Set(null)), ("Nenhuma", () => Set(new JsonArray())), ("Escolher IDs…", Choose)
        ]), "Camadas de ordenação dos sprites · " + label);
    }

    void LightRows(Rows ui, JsonObject obj, JsonObject light, bool multi)
    {
        // A ordem é a mesma para luzes importadas e criadas no editor.
        void Field(string key) => PropertyRow(ui, obj, light, "light", key);
        string type = light.S("type");
        Field("type");
        Field("color");
        Field("power");
        if (type is "global2d" or "spot2d")
        {
            Light2DRows(ui, obj, light);
            ui.Notice("Afeta sprites com Receber luz 2D.", false);
        }
        if (type is "point" or "spot") Field("range");
        if (EffectsSession.CanEditSourceRadius(scene, light))
        {
            var sources = InspectedGroup(obj).Where(o => !o.B("locked") && o.Root == project)
                .Select(o => o["light"]).OfType<JsonObject>().Where(l => EffectsSession.CanEditSourceRadius(scene, l)).ToArray();
            const string label = EffectsSession.SourceRadiusLabel;
            double Radius(JsonObject l) => l.N("sourceRadius", EffectsSession.DefaultSourceRadius);
            double initial = Radius(light);
            ui.NumberAt(ui.CaptionRow(label, EffectsSession.SourceRadiusTip), label, initial, value =>
            {
                if (!CanEdit || light.Root != project || sources.All(l => Radius(l) == value)) return;
                Change(() =>
                {
                    foreach (var source in sources)
                        if (Radius(source) != value) source["sourceRadius"] = value;
                });
            }, 0, EffectsSession.MaxSourceRadius, mixed: sources.Any(l => Radius(l) != initial));
        }
        if (type == "spot")
        {
            // Cenas antigas podem não gravar os valores padrão do cone.
            void Cone(string key, double fallback, double min, double max)
            {
                string label = TitleOf(key);
                ui.ScaleAt(ui.CaptionRow(label), label, light.N(key, fallback), min, max,
                    v => EditSharedField(obj, light, "light", key, v));
            }
            Cone("spotAngle", 120, 1, 178);
            Cone("penumbra", 0, 0, 1);
        }
        foreach (var field in light)
            if (field.Key is not ("type" or "color" or "power" or "enabled" or "range" or "shadows" or "shadowStrength" or "hardShadows" or "spotAngle" or "penumbra"
                or "aimFromRotation" or "sourceRadius" or "spriteLayers" or "innerRadius" or "outerAngle2D" or "innerAngle2D" or "falloff2D"))
                Field(field.Key);
        if (type is "spot" or "point" or "sun") Field("shadows");
        if ((type is "spot" or "point" or "sun") && light.B("shadows"))
        {
            const string strength = "Força da sombra";
            ui.Toggle("Bordas rígidas", light.B("hardShadows"),
                () => EditSharedField(obj, light, "light", "hardShadows", !light.B("hardShadows")));
            ui.ScaleAt(ui.CaptionRow(strength), strength, light.N("shadowStrength", 1), 0, 1,
                v => EditSharedField(obj, light, "light", "shadowStrength", v));
        }
        if (type != "sun") return;
        bool skybox = scene.S("sky") == "skybox", assigned = scene.S("sun") == obj.S("id");
        if (!skybox && !assigned) Field("aimFromRotation");
        if (multi) return;
        if (skybox && !obj.B("locked"))
        {
            ui.Choice("Posição solar", "Escolher…", () => MenuAt(EffectsSession.SunPositions.Select(p =>
                (p.Name, (Action)(() => Change(() => obj["rotation"] = new JsonArray(p.X, p.Y, 0)))))),
                "Aplicar uma rotação local à luz direcional");
            ui.Notice("Gire em X e Y para mover o sol.", false);
        }
        ui.Y += 3;
        ui.Button(skybox && assigned ? "Usar sol automático" : "Usar como sol do Skybox", () => Change(() =>
        {
            scene["sky"] = "skybox";
            if (skybox && assigned) scene.Remove("sun");
            else scene["sun"] = obj.S("id");
            sceneSky = true;
        }), "sun");
    }
    void PropertyRow(Rows ui, JsonObject owner, JsonObject source, string group, string key)
    {
        var node = source[key]; if (node == null) return;
        string value = node.ToString(), label = TitleOf(key);
        void Write(JsonNode v)
        {
            if (!CanEdit || source.Root != project) return;
            if (group == "light" && key == "type")
            {
                string type = v.ToString();
                var lights = InspectedGroup(owner).Where(o => !o.B("locked")).Select(o => o["light"])
                    .OfType<JsonObject>().Where(l => l.S("type") != type).ToArray();
                if (lights.Length > 0)
                    Change(() => { foreach (var light in lights) EffectsSession.ApplyLightType(light, type); });
                return;
            }
            if (key == "name" && (string.IsNullOrWhiteSpace(v.ToString()) || v.ToString().Length > 256)) { Log("Nome inválido.", true); return; }
            if (v.GetValueKind() == JsonValueKind.String && v.ToString().Length > 256) { Log("Este campo aceita até 256 caracteres.", true); return; }
            if (key is "asset" or "shape" or "target" or "follow" || group == "controller" && key == "mode")
            {
                WriteValidated(source, key, v); return;
            }
            EditSharedField(owner, source, group, key, v);
        }
        if (node.GetValueKind() is JsonValueKind.True or JsonValueKind.False)
        {
            ui.Toggle(label, source.B(key), () => Write(!source.B(key))); return;
        }
        if (key == "asset")
        {
            string kind = group == "sound" ? "audio" : source.S("shape") == "model" ? "model" : "image";
            var symbol = kind switch { "audio" => "sound", "model" => "mesh", _ => "image" };
            ui.Reference(ui.CaptionRow(label), project.Item("assets", value).S("name", "Nenhum"), symbol, label,
                () => AssetReference(kind, value, id => Write(id)));
            return;
        }
        if (key == "clip" && group == "mesh" && source.S("shape") == "model")
        {
            var asset = project.Item("assets", source.S("asset"));
            void ChooseClip()
            {
                if (asset == null || gpu == null) return;
                try
                {
                    var clips = gpu.ModelClips(asset);
                    if (clips.Count == 0) { Log("Este modelo não contém clipes."); return; }
                    var list = clips.Select((clip, i) =>
                        ($"{i + 1:00}    {clip.Name}    ·    {clip.Seconds:0.###} s", (Action)(() => Write(clip.Key))));
                    PickCommand("Clipe do modelo", "Buscar uma animação pelo nome", list.Prepend(("Automático   /   Primeiro clipe", () => Write(""))));
                }
                catch (Exception ex) { Failure(ex); }
            }
            ui.Choice(label, string.IsNullOrEmpty(value) ? "Primeiro disponível" : value, asset != null ? ChooseClip : null,
                "Escolher animação do modelo");
            return;
        }
        if (key is "target" or "follow")
        {
            var target = scene.Item("entities", value);
            ui.Reference(ui.CaptionRow(label), target.S("name", value == "$player" ? "Jogador" : "Nenhum"),
                target == null ? "cube" : ObjectSymbol(target), label, () => ObjectReference(value, id => Write(id)));
            return;
        }
        if (key == "shape" && group == "mesh")
        {
            ui.Choice(label, TitleOf(value), () => MenuAt(Catalog.A("shapes").Select(v => (TitleOf(v!.ToString()), (Action)(() =>
            {
                var next = v.ToString();
                var mesh = source.DeepClone().AsObject();
                mesh["shape"] = next;
                if (next is "model" or "text" or "sprite") mesh.Remove("material");
                if (next == "model" || value == "model") mesh["asset"] = "";
                WriteValidated(owner, "mesh", mesh);
            }))))); return;
        }
        if (OptionsFor(group, key) is string[] options)
        {
            string Name(string item) => group == "collider" && key == "shape"
                ? item == "box" ? "Caixa" : item == "capsule" ? "Cápsula" : scene.S("mode") == "2D" ? "Círculo" : "Esfera" : OptionName(item);
            ui.Choice(label, Name(value), () => MenuAt(options.Select(v => (Name(v), (Action)(() => Write(v))))));
            return;
        }
        var r = ui.CaptionRow(label);
        if (node is JsonArray array && array.Count is 2 or 3 or 4 && array.All(n => n?.GetValueKind() == JsonValueKind.Number))
        {
            ui.VectorAt(r, label, array.Select(v => (double)SceneData.Number(v)).ToArray(), (axis, n) =>
            {
                var next = array.DeepClone(); next[axis] = n; EditSharedField(owner, source, group, key, next, axis);
            }); return;
        }
        if (node is JsonArray or JsonObject)
        {
            ui.Cell(r, "Editar dados…", label, () => EditProperty(source, key)); return;
        }
        if (node.GetValueKind() == JsonValueKind.Number)
        {
            double n = source.N(key);
            (double min, double max, bool integer, bool slider) = (group, key) switch
            {
                (_, "opacity" or "alphaCut" or "metalness" or "roughness" or "bounce" or "fog" or "volume" or "occlusion") => (0, 1, false, true),
                (_, "tile" or "tileY") => (.01, 256, false, false),
                (_, "relief") => (0, 4, false, true),
                ("camera", "fov") => (5, 165, false, true),
                ("camera", "size") => (.1, 10000, false, false),
                ("camera", "smoothing") => (0, 100, false, false),
                ("mesh", "fps") => (0, 120, false, false),
                ("mesh", "frames") => (1, 512, true, false),
                ("collider", "mass") => (.001, 1e5, false, false),
                ("collider", "drag") => (0, 1000, false, false),
                ("collider", "friction") => (0, 4, false, true),
                ("collider", "layer") => (1, 65535, true, false),
                ("collider", "mask") => (0, 65535, true, false),
                ("controller", "sensitivity") => (.01, 5, false, true),
                ("scene", "power") => (0, 100, false, false),
                ("light", "power") => (0, 1e5, false, false),
                ("agent", "grid") => (.1, 50, false, false),
                ("terrain", "detail") => (2, 128, true, true),
                ("tiles", "cell") => (.01, 100, false, false),
                ("animator", "duration") => (.01, 3600, false, false),
                ("particles", "count") => (1, 2000, true, false),
                ("particles", "lifetime") => (.05, 100, false, false),
                _ => (-1e6, 1e6, false, false)
            };
            void Number(double v)
            {
                if (integer) Write((int)v); else Write(v);
            }
            if (slider) ui.ScaleAt(r, label, n, min, max, Number, integer);
            else ui.NumberAt(r, label, n, Number, min, max, integer);
            return;
        }
        if (key is "color" or "ambient" or "emission" or "background" or "end")
            ui.Swatch(r, label, value, c => Write(c));
        else ui.TextAt(r, label, value, text => Write(text));
    }
    void MoveScript(JsonObject entity, JsonObject script, int delta)
    {
        if (!CanEdit || entity.Root != project || entity["components"] is not JsonArray all) return;
        int at = all.IndexOf(script), to = at + delta;
        if (at < 0 || at == to || to < 0 || to >= all.Count) return;
        Change(() => { all.RemoveAt(at); all.Insert(to, script); });
    }
    void ScriptRows(Rows ui, JsonObject entity, JsonObject comp)
    {
        var script = project.Item("scripts", comp.S("script"));
        if (script == null) return;
        string key = "component-" + comp.S("id");
        if (!knownComponents.Contains(key)) { knownComponents.Add(key); expanded.Add(key); }
        void Options()
        {
            var items = new List<(string, Action)> {
                ("Editar script", () => EditScript(script)),
                ("Abrir no VS Code", () => OpenInVSCode(script)),
                ("Abrir no editor interno", () => ShowInternalEditor(script, false, 1, 1)),
                ("Atualizar análise", CompileScripts),
                ("Copiar componente C#", () => CopyComponent(entity, "components", comp)) };
            if (componentData?.Key == "components")
            {
                if (componentData.Value.S("script") == comp.S("script"))
                    items.Add(("Colar valores", () => RequestPaste(entity, comp)));
                items.Add(("Colar como novo componente", () => RequestPaste(entity)));
            }
            items.Add(("Mostrar somente esta seção", () => SetSections(false, key)));
            var scripts = entity.A("components");
            int index = scripts.IndexOf(comp);
            if (index > 0) items.Add(("Mover para cima", () => MoveScript(entity, comp, -1)));
            if (index < scripts.Count - 1) items.Add(("Mover para baixo", () => MoveScript(entity, comp, 1)));
            items.Add(("Redefinir valores", () => Change(() =>
            {
                comp["values"] = new JsonObject();
                if (scriptTypes.TryGetValue(comp.S("script"), out var type) && comp["events"] != null)
                    foreach (var field in ScriptEvents.Fields(comp, type).Where(f => !f.Missing).ToArray())
                        ScriptEvents.Store(comp, field, new JsonArray());
            })));
            items.Add(("Remover script", () => Change(() => entity.A("components").Remove(comp))));
            MenuAt(items, 4, items.Count - 2);
        }
        if (!ui.Section(key, script.S("name") + "   (Script)", "script", Options, active: comp.B("enabled"),
            toggle: () => Change(() => comp["enabled"] = !comp.B("enabled")))) return;
        ui.Y += 4;
        ui.Choice("Script", script.S("name"), () => EditScript(script));
        if (!ScriptMetadataReady) ui.Button(ScriptStatus, CompileScripts, "console");
        foreach (var field in ScriptFields(comp))
        {
            ui.Y += field.Spacing;
            if (field.Header != "") ui.Heading(field.Header);
            if (field.Warning != "") ui.Notice(field.Warning);
            var r = ui.CaptionRow(field.Label, field.Tooltip, field.Overridden ? () => SetScriptValue(comp, field, null) : null);
            var value = field.Value;
            string name = field.Label, data = value?.ToString() ?? "";
            void Set(JsonNode? n) => SetScriptValue(comp, field, n);
            switch (field.Kind)
            {
                case "string":
                    if (field.MinLines > 0) DrawScriptText(ui, r, field, data, v => Set(v));
                    else ui.Cell(r, ScriptField.Preview(data), name, () => EditScriptText(r, field, data, v => Set(v)));
                    break;
                case "Color": ui.Swatch(r, name, data, c => Set(c), () => EditInline(r, name, data, text => Set(text))); break;
                case "GameObject":
                    var target = scene.Item("entities", data);
                    ui.Reference(r, target.S("name", data == "" ? "Nenhum" : "Referência ausente"),
                        target == null ? "cube" : ObjectSymbol(target), field.Tooltip == "" ? name : field.Tooltip,
                        () => ObjectReference(data, id => Set(id)));
                    break;
                case "bool": ui.ToggleAt(r, value?.GetValue<bool>() ?? false, name, () => Set(!(value?.GetValue<bool>() ?? false))); break;
                case "Vector2":
                case "Vector3":
                    if (value is JsonArray array && array.Count is 2 or 3)
                        ui.VectorAt(r, name, array.Select(v => (double)SceneData.Number(v)).ToArray(), (axis, n) => { var next = array.DeepClone(); next[axis] = n; Set(next); });
                    break;
                case "int":
                case "float":
                case "double":
                    DrawScriptNumber(ui, r, field, Set);
                    break;
                default: ui.TextAt(r, name, data, v => Set(v)); break;
            }
        }
        EventRows(ui, comp);
        ui.Y += 6;
    }
    readonly HashSet<string> knownComponents = [];
}
