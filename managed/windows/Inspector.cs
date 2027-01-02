// SPDX-License-Identifier: MIT
using Somnium.Editor;
using System.Text.RegularExpressions;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    static readonly Dictionary<string, string> Titles = new()
    {
        ["empty"] = "Vazio",
        ["transform"] = "Transformação",
        ["lodGroup"] = "Níveis de detalhe (LOD)",
        ["ground"] = "Piso",
        ["player"] = "Jogador",
        ["box"] = "Cubo",
        ["sphere"] = "Esfera",
        ["cylinder"] = "Cilindro",
        ["cone"] = "Cone",
        ["torus"] = "Anel",
        ["capsule"] = "Cápsula",
        ["crystal"] = "Cristal",
        ["plane"] = "Plano",
        ["circle"] = "Círculo",
        ["sprite"] = "Sprite",
        ["model"] = "Modelo GLB",
        ["terrain"] = "Terreno",
        ["text"] = "Texto 3D",
        ["label"] = "Texto da interface",
        ["image"] = "Imagem",
        ["button"] = "Botão",
        ["bar"] = "Barra",
        ["tag"] = "Etiqueta",
        ["name"] = "Nome",
        ["active"] = "Ativo",
        ["locked"] = "Bloquear",
        ["parent"] = "Pai",
        ["mesh"] = "Malha",
        ["collider"] = "Colisor",
        ["controller"] = "Controle",
        ["camera"] = "Câmera",
        ["light"] = "Luz",
        ["global2d"] = "Luz global 2D",
        ["spot2d"] = "Luz local 2D",
        ["sound"] = "Som",
        ["behavior"] = "Comportamento",
        ["animator"] = "Animação",
        ["stateMachine"] = "Controlador de animação",
        ["ui"] = "Interface",
        ["tiles"] = "Mapa",
        ["rules"] = "Regras",
        ["logic"] = "Lógica visual",
        ["agent"] = "Agente",
        ["particles"] = "Partículas",
        ["components"] = "Scripts C#",
        ["position"] = "Posição",
        ["rotation"] = "Rotação",
        ["scale"] = "Escala",
        ["asset"] = "Recurso",
        ["projection"] = "Projeção",
        ["size"] = "Tamanho",
        ["mode"] = "Modo",
        ["color"] = "Cor",
        ["shape"] = "Forma",
        ["emission"] = "Emissão",
        ["roughness"] = "Rugosidade",
        ["metalness"] = "Metal",
        ["opacity"] = "Opacidade",
        ["unlit"] = "Sem luz",
        ["cast"] = "Sombras",
        ["background"] = "Fundo",
        ["ambient"] = "Ambiente",
        ["gravity"] = "Gravidade",
        ["power"] = "Intensidade",
        ["speed"] = "Velocidade",
        ["health"] = "Vida",
        ["jump"] = "Salto",
        ["width"] = "Largura",
        ["height"] = "Altura",
        ["enabled"] = "Ativado",
        ["type"] = "Tipo",
        ["fog"] = "Névoa",
        ["volume"] = "Volume",
        ["fov"] = "Campo de visão",
        ["offset"] = "Deslocamento",
        ["mass"] = "Massa",
        ["bounce"] = "Restituição",
        ["continuous"] = "Colisão contínua",
        ["layer"] = "Camada",
        ["friction"] = "Atrito",
        ["drag"] = "Arrasto linear",
        ["locks"] = "Bloqueio de eixos",
        ["joint"] = "Junta",
        ["mask"] = "Máscara",
        ["sensor"] = "Gatilho",
        ["velocity"] = "Velocidade",
        ["loop"] = "Repetir",
        ["autoplay"] = "Iniciar ao jogar",
        ["spatial"] = "Espacial",
        ["tone"] = "Timbre",
        ["follow"] = "Seguir",
        ["range"] = "Alcance",
        ["shadows"] = "Gerar sombras",
        ["aimFromRotation"] = "Usar rotação",
        ["text"] = "Texto",
        ["fps"] = "Quadros/s",
        ["spotAngle"] = "Abertura (°)",
        ["penumbra"] = "Penumbra",
        ["clip"] = "Clipe",
        ["frames"] = "Quadros",
        ["sheet"] = "Folha de sprites",
        ["spriteSize"] = "Tamanho do sprite",
        ["material"] = "Material",
        ["sensitivity"] = "Sensibilidade",
        ["face"] = "Olhar na direção",
        ["eye"] = "Altura dos olhos",
        ["smoothing"] = "Suavização",
        ["sky"] = "Céu",
        ["seed"] = "Semente",
        ["detail"] = "Resolução",
        ["duration"] = "Duração",
        ["pingpong"] = "Ida e volta",
        ["auto"] = "Iniciar ao jogar",
        ["end"] = "Cor final",
        ["count"] = "Quantidade",
        ["lifetime"] = "Vida útil",
        ["spread"] = "Dispersão",
        ["target"] = "Alvo",
        ["grid"] = "Grade",
        ["stop"] = "Distância de parada",
        ["align"] = "Alinhar",
        ["cell"] = "Célula",
        ["solid"] = "Sólido",
        ["tile"] = "Repetição X",
        ["tileY"] = "Repetição Y",
        ["relief"] = "Relevo",
        ["occlusion"] = "Oclusão",
        ["offsetUV"] = "Deslocamento UV",
        ["alphaCut"] = "Corte de alfa",
        ["receive"] = "Receber sombras",
        ["x"] = "X",
        ["y"] = "Y"
    };
    static string TitleOf(string key) => Titles.GetValueOrDefault(key, key);
    static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };
    static readonly string[] SceneSections = ["sceneAmbient", "sceneSky", "sceneOptions"];
    readonly HashSet<string> expanded = [.. SceneSections, "transform", "rigidbody", "surface", "inputs", "detail", "mesh", "camera", "controller", "ui", "light", "components", "logic"];
    string pinnedId = "";
    bool showSceneProperties;
    JsonObject? InspectedObject => (game?.Scene ?? scene).Item("entities", inspectLocked ? pinnedId : selected);
    IEnumerable<JsonObject> InspectedGroup(JsonObject obj) => inspectLocked || obj != ActiveEntity ? [obj] : SelectedObjects;
    void Inspect()
    {
        if (player || covers) return;
        if (InspectedObject != null || CurrentMaterial != null) showSceneProperties = false;
        if (inspectLocked && pinnedId != "" && InspectedObject == null && CurrentMaterial == null) inspectLocked = false;
        TrackInspection();
        if (inspectorDebug) RefreshInspectorDebug();
        ArrangeInspector(); details.Invalidate(); right.Invalidate(); previewPanel.Invalidate();
    }
    void ToggleInspectLock()
    {
        pinnedId = selected; inspectLocked = !inspectLocked;
        if (!inspectLocked)
        {
            if (selectedAsset == "" || project.Item("materials", selectedAsset) == null) materialId = "";
            else materialId = selectedAsset;
            details.Offset = 0;
        }
        Inspect(); needsFrame = true;
    }
    void PaintInspectorHeader(Sheet s)
    {
        s.Fill(s.Bounds, Chrome.Black);
        s.Tab(0, 96, "Inspetor", "inspect", true, right.ContainsFocus, () => details.Focus());
        PaintSelectionHistory(s);
        if (inspectorDebug) PaintInspectorDebugHeader(s); else PaintInspectorFilter(s);
        s.IconButton(inspectLocked ? "lock" : "unlock", new(s.W - 43, 0, 21, 23), inspectLocked ? "Desafixar" : "Fixar no Inspetor", ToggleInspectLock, inspectLocked);
        s.IconButton("more", new(s.W - 23, 0, 22, 23), "Opções do Inspetor", () => MenuAt([
            (inspectorDebug ? "      Normal" : "✓   Normal", () => { if (inspectorDebug) ToggleInspectorDebug(); }),
            (inspectorDebug ? "✓   Depuração" : "      Depuração", () => { if (!inspectorDebug) ToggleInspectorDebug(); }),
            ("Propriedades da cena",()=>{inspectLocked=false;PickEntity("");}),("Propriedades do projeto",ProjectProperties),
            ("Recolher tudo",()=>SetSections(false)),
            ("Expandir tudo",()=>SetSections(true)),
            ("Fechar painel",()=>TogglePane("inspector"))]));
    }
    void SetSections(bool open, string focus = "")
    {
        if (inspectorDebug) { SetDebugSections(open); return; }
        bool editingScene = InspectedObject == null && CurrentMaterial == null;
        expanded.RemoveWhere(key => SceneSections.Contains(key) == editingScene);
        if (open && editingScene) expanded.UnionWith(SceneSections);
        if (open && !editingScene) expanded.UnionWith(["transform","surface","inputs","detail","advanced","components","mesh","rules","rigidbody"]);
        if (InspectedObject is JsonObject obj)
        {
            if (open) expanded.UnionWith(obj.Select(q => q.Key));
            foreach (var script in obj.Objects("components"))
            {
                string key = "component-" + script.S("id");
                knownComponents.Add(key);
                if (open) expanded.Add(key);
            }
        }
        if (focus != "") expanded.Add(focus);
        details.Offset = 0;
        Inspect();
    }
    static int ComponentOrder(string key) => key switch
    {
        "mesh" => 0, "lodGroup" => 1, "terrain" => 2, "tiles" => 3, "camera" => 4, "light" => 5,
        "collider" => 6, "controller" => 7, "agent" => 8, "sound" => 9, "animator" => 10,
        "stateMachine" => 11, "particles" => 12, "ui" => 13, "rules" => 14, "logic" => 15, _ => 16
    };
    int inspectorContentHeight;
    void ScrollInspector(int delta, Point _)
    {
        int viewport = inspectorDebug ? DebugViewportHeight : details.Height;
        int limit = Math.Max(0, inspectorContentHeight - viewport);
        int next = (int)Math.Clamp((long)details.Offset + delta, 0, limit);
        if (next == details.Offset) return;
        details.Offset = next;
        details.Invalidate();
    }
    void PaintInspector(Sheet s)
    {
        eventDrops.Clear();
        if (inspectorDebug) { PaintInspectorDebug(s); return; }
        for (int pass = 0; pass < 2; pass++)
        {
            int start = details.Offset;
            var rows = new Rows(this, s);
            s.Fill(s.Bounds, Chrome.Body);
            if (CurrentMaterial is JsonObject material) PaintSurface(s, rows, material);
            else if (InspectedObject is JsonObject target) ObjectRows(s, rows, target);
            else if (showSceneProperties) SceneRows(s, rows);
            else
            {
                rows.Heading("Sem seleção", "inspect");
                rows.Button("Propriedades da cena", () => { inspectLocked = false; PickEntity(""); }, "scene");
            }
            inspectorContentHeight = rows.Y + start + 10;
            details.Clamp(inspectorContentHeight, s.H);
            if (details.Offset == start) break;
            // Uma seção recolhida ou um painel maior reduziu o alcance. Corrija
            // a imagem e os alvos no mesmo quadro, antes de exibir a superfície.
            details.Targets.Clear();
            eventDrops.Clear();
        }
        s.Scrollbar(new(s.W - 10, 0, 10, s.H), inspectorContentHeight, details.Offset,
            n => { details.Offset = n; details.Invalidate(); });
        PaintScriptDrop(s);
    }
    void SceneRows(Sheet s, Rows rows)
    {
        rows.Heading("Cena   /   " + scene.S("mode"), "scene");
        rows.Y += 6;
        PropertyRow(rows, scene, scene, "scene", "name");
        rows.Choice("Câmera principal", scene.Item("entities", scene.S("camera")).S("name", "Nenhuma"),
            () => MenuAt(scene.Objects("entities").Where(CameraStackEdit.Base)
                .Select(obj => (obj.S("name"), (Action)(() => Change(() => scene["camera"] = obj.S("id")))))));
        bool flat = scene.S("mode") == "2D";
        double[] gravity = flat ? [scene.N("gravityX"), scene.N("gravity")] :
            [scene.N("gravityX"), scene.N("gravity"), scene.N("gravityZ")];
        rows.VectorAt(rows.CaptionRow("Gravidade", "Aceleração da cena em m/s²."), "Gravidade", gravity,
            (axis, value) => EditSharedField(scene, scene, "scene", axis == 0 ? "gravityX" : axis == 1 ? "gravity" : "gravityZ", value));
        if (flat)
        {
            bool limited = scene[PhysicsScene.Speed] != null;
            rows.Toggle("Limitar translação", limited, () => Change(() => PhysicsScene.LimitTranslation(scene, !limited)),
                PhysicsScene.LimitTip);
            if (limited)
                rows.NumberAt(rows.CaptionRow(PhysicsScene.SpeedLabel, PhysicsScene.SpeedHint(scene.N(PhysicsScene.Speed))),
                    PhysicsScene.SpeedLabel, scene.N(PhysicsScene.Speed),
                    value => EditSharedField(scene, scene, "scene", PhysicsScene.Speed, value),
                    PhysicsScene.MinimumSpeed, PhysicsScene.MaximumSpeed);
        }
        rows.Y += 6;
        if (rows.Section("sceneSky", "Céu e sol", "sun"))
        {
            rows.Y += 4;
            SkyboxRows(rows);
            rows.Y += 6;
        }
        if (rows.Section("sceneAmbient", "Ambiente e névoa", "ambient"))
        {
            rows.Y += 4;
            foreach (string field in new[] { "background", "ambient", "power", "fog" }) PropertyRow(rows, scene, scene, "scene", field);
            rows.Y += 6;
        }
        if (!rows.Section("sceneOptions", "Ferramentas da cena", "settings")) return;
        rows.Y += 4;
        rows.Button("Gerenciar cena…", () => SceneActions(scene), "scene");
        rows.Button($"Compor cenas ({scene.A("additive").Count} aditivas)", OpenComposition, "link");
        rows.Button($"Volumes e pós-processamento ({scene.A("volumes").Count})", OpenVolumes, "material");
        rows.Button("Salvar enquadramento inicial", SetHomeCamera, "camera");
        if (scene["editorView"] != null) rows.Button("Restaurar enquadramento inicial", ResetViewCamera, "undo");
        rows.Button("Configurar projeto…", ProjectProperties, "settings");
    }
    void ObjectRows(Sheet s, Rows ui, JsonObject obj)
    {
        var targets = InspectedGroup(obj).ToArray(); int y = ui.Y;
        bool multi = targets.Length > 1, current = obj == ActiveEntity;
        bool active = obj.B("active", true);
        s.Fill(new(0, y, s.W, 70), Chrome.Row);
        s.Rule(0, y + 70, s.W, Chrome.Border);
        if (ui.End < 290) s.Icon(multi ? "layers" : ObjectSymbol(obj), 11, y + 5, 18);
        else s.Icon(multi ? "layers" : ObjectSymbol(obj), 5, y + 8, 30);
        ui.ToggleAt(new(42, y + 5, 19, 19), active, "Objeto ativo",
            () => Change(() => { foreach (var t in targets) t["active"] = !active; }),
            multi && targets.Any(t => t.B("active", true) != active));
        var rect = new Rectangle(62, y + 5, ui.End - 104, 19);
        if (multi) ui.Cell(rect, targets.Length + " objetos selecionados", obj.S("name"), null, prominent: true);
        else ui.TextAt(rect, "Nome", obj.S("name"), n => SetText(obj, "name", n), prominent: true);
        s.IconButton(obj.B("locked") ? "lock" : "unlock", new(ui.End - 40, y + 4, 20, 20), "Bloquear transformação", ui.Enabled ? () => Change(() =>
        {
            bool locked = !obj.B("locked");
            foreach (var t in targets) t["locked"] = locked;
        }) : null, obj.B("locked"));
        s.IconButton("more", new(ui.End - 20, y + 4, 20, 20), "Operações do objeto", current && ui.Enabled ? ObjectsMenu : null);
        // Preserve uma área de edição útil ao estreitar o painel ancorado.
        int start = ui.End < 290 ? 6 : 42;
        int middle = start + (ui.End - start) * 46 / 100;
        s.Label("Tag", new(start, y + 26, 27, 18));
        var tagBox = new Rectangle(start + 27, y + 26, middle - start - 32, 18);
        bool mixedTags = multi && targets.Any(t => t.S("tag") != obj.S("tag"));
        string tag = mixedTags ? "" : obj.S("tag");
        void EditTag() => EditInline(tagBox, "Etiqueta", tag, n => SetText(obj, "tag", n, targets));
        void PickTag() => ObjectTagMenu(obj, targets, EditTag);
        ui.Cell(tagBox, tag, "Etiqueta", EditTag, drop: true, context: ui.Enabled ? PickTag : null,
            placeholder: mixedTags ? "Várias" : "Sem tag");
        var picker = new Rectangle(tagBox.Right - 18, tagBox.Y, 18, tagBox.Height);
        s.Col(picker.X, picker.Y + 2, picker.Height - 4, Chrome.Body);
        s.Area(picker, "Escolher tag do projeto", ui.Enabled ? PickTag : null, cursor: Cursors.Hand);
        s.Label("Camada", new(middle, y + 26, 52, 18));
        ui.Cell(new(middle + 52, y + 26, ui.End - middle - 52, 18),
            targets.Select(LayerIndex).Distinct().Count() > 1 ? "Várias" : LayerName(LayerIndex(obj)), "Camada", () => ObjectLayerMenu(targets), true);
        s.Label("Pai", new(start, y + 47, 27, 18));
        bool mixedParents = multi && targets.Any(t => t.S("parent") != obj.S("parent"));
        ui.Cell(new(start + 27, y + 47, ui.End - start - 27, 18), mixedParents ? "Vários" : scene.Item("entities", obj.S("parent")).S("name", "Raiz"),
            "Objeto pai", current ? ParentMenu : null, true);
        ui.Y += 71;
        if (current && SelectedPrefabId != "") ui.Button("Prefab   /   " + project.Item("prefabs", SelectedPrefabId).S("name"), PrefabMenu, "prefab");
        if (current && obj["lodIndex"] != null && scene.Item("entities", obj.S("parent"))?["lodGroup"] != null)
            ui.Button($"LOD {(int)obj.N("lodIndex")}   /   Editar grupo…", OpenLevels, "layers");
        if (inspectorQuery != "")
        {
            ui.FilterTarget = obj;
            inspectorMatches.Clear();
        }
        if (ui.Section("transform", AliasTitle("transform"), "transform", () => TransformMenu(obj)))
        {
            ui.Y += 4;
            foreach (string key in transformFields) TransformRow(ui, obj, targets, key);
            ui.Y += 6;
        }
        foreach (var (key, node) in obj.OrderBy(e => ComponentOrder(e.Key)))
        {
            if (key == "collider" && node is JsonObject body)
            {
                BodySections(ui, obj, body, current);
                continue;
            }
            if (key == "lodGroup" && node is JsonObject lod)
            {
                if (ui.Section(key, TitleOf(key), "layers", () => { if (!current) PickEntity(obj.S("id")); OpenLevels(); }))
                {
                    ui.Y += 4;
                    ui.Button($"Editar {lod.A("heights").Count} níveis    ·    Altura {lod.N("size"):0.###}", () => { if (!current) PickEntity(obj.S("id")); OpenLevels(); }, "layers");
                    ui.Y += 4;
                }
                continue;
            }
            if (key is "position" or "scale" or "rotation" or "prefabLink" or "components") continue;
            if (node is not JsonObject && node is not JsonArray) continue;
            bool? enabled = key switch { "logic" => node.B("enabled"), "camera" or "light" or "mesh" => node.B("enabled", true), _ => null };
            string symbol = key == "light" && node.S("type") is "sun" or "spot" or "ambient" ? node.S("type") : ComponentSymbol(key);
            if (!ui.Section(key, InspectorTitle(key, node!), symbol, () => ComponentActions(obj, key),
                active: enabled, toggle: enabled.HasValue ? () =>
                {
                    if (key == "camera") Change(() => node!["enabled"] = !enabled.Value);
                    else if (key == "light") EditSharedField(obj, node!.AsObject(), key, "enabled", !enabled.Value);
                    else WriteValidated(node!.AsObject(), "enabled", !enabled.Value);
                } : null, toggleTip: key == "mesh" ? "Renderizador ativo" : null)) continue;
            ui.Y += 4;
            if (key == "camera" && node is JsonObject camera)
            {
                CameraRows(ui, obj, camera, current);
                ui.Y += 6; continue;
            }
            if (key == "stateMachine" && node is JsonObject stateGraph)
            {
                ui.Button($"Editar estados ({stateGraph.A("states").Count}) e transições ({stateGraph.A("transitions").Count})", () => { if (!current) PickEntity(obj.S("id")); OpenStateMachine(); }, "animation");
                ui.Y += 4; continue;
            }
            if (key == "logic" && node is JsonObject logicGraph)
            {
                var count = logicGraph.A("nodes").Count;
                ui.Button($"Editar fluxo ({count} {(count == 1 ? "bloco" : "blocos")})", () => { if (!current) PickEntity(obj.S("id")); OpenLogic(); }, "link");
                ui.Y += 4; continue;
            }
            if (key == "mesh" && current && node.S("shape") is not ("sprite" or "text" or "terrain")) ui.Button("Modelagem 3D", OpenModeling, "mesh");
            if (key == "animator" && current) ui.Button("Editar linha do tempo", OpenAnimation, "animation");
            if (key == "animator" && current && obj["stateMachine"] == null) ui.Button("Controlador de animação", OpenStateMachine, "animation");
            if (key == "ui")
            {
                ui.Button("Editar interface do jogo", OpenCanvas, "ui");
                if (node.S("type") == "button" && targets.All(o => o["ui"].S("type") == "button") &&
                    targets.Any(o => !HasClickEvent(o)))
                    ui.Button("Adicionar evento de clique (C#)", () => AddClickEvent(targets), "plus");
            }
            if (key == "sound" && current) ui.Button("Abrir mixer de áudio", OpenMixer, "sound");
            if (key == "agent" && current) ui.Button("Física e navegação", OpenPhysics, "collider");
            if (key == "mesh" && node.S("shape") == "sprite" && current) ui.Button("Editar folha de sprites", OpenSprite, "image");
            if (key == "rules" && current) ui.Button($"Editar regras ({obj.A(key).Count})", OpenRules, "link");
            if (key == "rules" && current && obj["logic"] == null) ui.Button("Criar lógica visual", OpenLogic, "link");
            if (key == "terrain" && current)
            {
                ui.Button("Gerar terreno…", OpenTerrainGenerator, "grid");
                ui.Button("Criar terreno vizinho…", OpenTerrainNeighbors, "plus");
                ui.Button("Pintar árvores e objetos…", OpenScatter, "mesh");
            }
            if (key is "tiles" or "terrain" && current) ui.Button(key == "tiles" ? "Pintar mapa…" : "Esculpir terreno…", OpenLandscape, "grid");
            if (key == "light" && node is JsonObject light) LightRows(ui, obj, light, multi);
            else if (node is JsonObject fields)
            {
                if (key == "mesh" && fields["forceRenderingOff"] != null)
                    ui.Toggle("Forçar ocultação", fields.B("forceRenderingOff"), () => WriteValidated(fields, "forceRenderingOff", !fields.B("forceRenderingOff")));
                if (key == "mesh") MeshShadowChoice(ui, targets, fields);
                if (key == "mesh" && fields.S("shape") == "sprite")
                {
                    int flip = (int)fields.N("spriteFlip");
                    ui.Toggle("Inverter X", (flip & 1) != 0, () => WriteValidated(fields, "spriteFlip", flip ^ 1));
                    ui.Toggle("Inverter Y", (flip & 2) != 0, () => WriteValidated(fields, "spriteFlip", flip ^ 2));
                    SpriteLightRows(ui, fields, targets);
                }
                bool linked = key == "mesh" && SupportsMaterial(fields);
                if (linked)
                {
                    var m = project.Item("materials", fields.S("material"));
                    bool mixed = multi && targets.Any(t => SupportsMaterial(t["mesh"]) && t["mesh"].S("material") != fields.S("material"));
                    ui.Reference(ui.CaptionRow("Material"), mixed ? "—" : m.S("name", "Local"), "material",
                        "Selecionar material · botão direito para mais opções", () => MeshReference(obj), () => SetMeshMaterial(obj));
                }
                if (key == "mesh" && fields.S("material") == "")
                {
                    string faces = fields.S("cullFace");
                    bool mixed = multi && targets.Any(t => t["mesh"] is JsonObject mesh &&
                        mesh.S("material") == "" && mesh.S("cullFace") != faces);
                    FaceChoice(ui, faces, mode => SetMeshFaces(targets, mode), mixed);
                }
                foreach (var field in fields)
                {
                    if (key == "terrain" && field.Key is "paint" or "layers" or "holes" or "generator" or "group" or "detail" or "solid") continue;
                    if (key == "terrain" && field.Key == "seed" && fields["heights"] != null) continue;
                    if (key == "mesh" && field.Key is "spriteFlip" or "spriteLit" or "spriteLayer" or "enabled" or "forceRenderingOff" or "cullFace" or "cast" or "shadowMode") continue;
                    if (key == "mesh" && fields.S("shape") == "sprite" && field.Key == "unlit") continue;
                    if (field.Key == "material" || field.Key is "keys" or "data" or "heights" or "graph") continue;
                    if (linked && fields.S("material") != "" && SurfaceKeys.Contains(field.Key)) continue;
                    if (key == "mesh" && (field.Key == "text" && fields.S("shape") != "text" ||
                        field.Key == "clip" && fields.S("shape") != "model" ||
                        field.Key is "frames" or "fps" or "sheet" && fields.S("shape") != "sprite")) continue;
                    PropertyRow(ui, obj, fields, key, field.Key);
                }
            }
            if (key is "light" or "particles" && current)
            {
                ui.Y += 3;
                ui.Button("Luzes e efeitos", OpenEffects, "sun");
            }
            ui.Y += 6;
        }
        if (obj["components"] is JsonArray comps)
        {
            foreach (var comp in comps.OfType<JsonObject>()) ScriptRows(ui, obj, comp);
        }
        if (ui.FilterTarget != null) FinishInspectorFilter(s, ui);
        if (current)
        {
            ui.Y += 8; ui.Indent = Math.Max(19, (ui.End - 246) / 2);
            int width = ui.End - ui.Indent * 2;
            s.Button("Adicionar componente", new(ui.Indent, ui.Y, width, 24), "Adicionar componente", ui.Enabled ? ComponentMenu : null, symbol: "plus", drop: true);
            ui.Y += 31;
        }
    }
    void ObjectTagMenu(JsonObject obj, JsonObject[] targets, Action edit)
    {
        if (!CanEdit || obj.Root != project) return;
        var choices = new List<(string, Action)>();
        var tags = project.Objects("scenes").SelectMany(sc => sc.Objects("entities"))
            .Select(o => o.S("tag")).Where(t => t.Length != 0).Distinct(StringComparer.Ordinal)
            .Order(StringComparer.CurrentCultureIgnoreCase);
        foreach (var value in tags.Prepend(""))
        {
            bool selectedTag = targets.All(t => t.S("tag") == value);
            choices.Add(((selectedTag ? "✓  " : "     ") + (value == "" ? "Sem tag" : value), () =>
            {
                if (CanEdit && targets.All(t => t.Root == project) && !selectedTag) SetText(obj, "tag", value, targets);
            }));
        }
        choices.Add(("Editar tag…", edit));
        MenuAt(choices);
    }
    void SetText(JsonObject obj, string key, string value, JsonObject[]? targets = null)
    {
        if (key == "name") value = value.Trim();
        if (value.Length > 256 || key == "name" && value.Length == 0) { Log("O nome deve ter entre 1 e 256 caracteres.", true); return; }
        Change(() => { foreach (var target in targets ?? [obj]) target[key] = value; });
    }
    void TransformMenu(JsonObject obj)
    {
        void Reset(string key)
        {
            Change(() =>
            {
                foreach (var t in InspectedGroup(obj).Where(e => !e.B("locked")))
                    foreach (var k in new[] { "position", "rotation", "scale" }) if (key == "" || key == k) t[k] = k == "scale" ? new JsonArray(1, 1, 1) : new JsonArray(0, 0, 0);
            });
        }
        var options = new List<(string, Action)>{("Redefinir",()=>Reset("")),("Redefinir posição",()=>Reset("position")),("Redefinir rotação",()=>Reset("rotation")),("Redefinir escala",()=>Reset("scale")),
            ("Copiar transformação",()=>CopyComponent(obj,"transform")),
            ("Mostrar somente esta seção",()=>SetSections(false,"transform"))};
        if (componentData?.Key == "transform") options.Add(("Colar transformação", () => RequestPaste(obj)));
        MenuAt(options);
    }
    void ComponentActions(JsonObject obj, string key)
    {
        bool combined = key == "collider" && obj[key].S("type") != "static";
        var list = new List<(string, Action)> {
            ("Mostrar somente esta seção",()=>SetSections(false, key)),
            ("Editar dados…", () => EditProperty(obj, key)),
            (combined ? "Copiar corpo e colisor" : "Copiar componente", () => CopyComponent(obj, key)) };
        if (componentData?.Key == key) list.Add(("Colar valores", () => RequestPaste(obj)));
        if (Catalog["defaults"]?[key] != null) list.Add((combined ? "Restaurar corpo e colisor" : "Restaurar padrão", () =>
        {
            var reset = key == "camera" ? CameraDefaults(obj) : Catalog["defaults"]![key]!.DeepClone();
            WriteValidated(obj, key, reset);
        }));
        list.Add((combined ? "Remover corpo e colisor" : "Remover componente", () =>
        {
            if (key == "camera" && scene.S("camera") == obj.S("id")) { Log("Defina outra câmera principal antes de remover esta."); return; }
            WriteValidated(obj, key, null, true);
        }
        ));
        MenuAt(list);
    }
    void EditProperty(JsonObject target, string key)
    {
        if (!CanEdit || target[key] is not JsonNode node) return;
        if (key == "parent") { ParentMenu(); return; }
        bool raw = node is JsonArray or JsonObject;
        string? text = Ask(this, TitleOf(key), raw ? node.ToJsonString(Pretty) : node.ToString(), raw);
        if (text == null) return;
        if (raw) WriteValidated(target, key, JsonNode.Parse(text));
        else if (node.GetValueKind() == JsonValueKind.Number && TryValue(text, out var n)) WriteValidated(target, key, n);
        else WriteValidated(target, key, text);
    }
    // Valida alterações estruturais numa cópia, sem deixar uma transação inválida na cena.
    void WriteValidated(JsonObject target, string key, JsonNode? value, bool remove = false)
    {
        if (!CanEdit || target.Root != project || !remove && (value == null || JsonNode.DeepEquals(target[key], value))) return;
        var draft = project.DeepClone().AsObject(); var path = new Stack<object>();
        for (JsonNode n = target; n.Parent != null; n = n.Parent) path.Push(n.Parent is JsonArray ? n.GetElementIndex() : n.GetPropertyName());
        JsonNode dest = draft;
        foreach (var part in path) dest = part is int index ? dest[index]! : dest[(string)part]!;
        if (remove) dest.AsObject().Remove(key); else dest[key] = value;
        if (remove && key == "camera")
            CameraStackEdit.Detach(draft.Item("scenes", scene.S("id")).Objects("entities"), [target.S("id")]);
        Run("Verificando propriedade…", async () =>
        {
            using var service = new NativeSession();
            var valid = await service.ValidateAsync(draft);
            if (IsDisposed) return;
            Remember(); project = valid; scene = project.Item("scenes", scene.S("id"))!; RefreshEditor(); Fit();
        });
    }
    void ProjectProperties() => OpenSettings();
}
