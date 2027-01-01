// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    static readonly string[] SurfaceKeys = ["color","emission","roughness","metalness","opacity","asset","unlit","tile",
        "tileY","offsetUV","relief","occlusion","alphaCut","receive","graph","alphaMode","cullFace","normalYUp","emissionIntensity",
        "normalMap","normalScale","metalRoughMap","occlusionMap","occlusionStrength","emissionMap"];
    static bool SupportsMaterial(JsonNode? mesh) => mesh != null && mesh.S("shape") is not ("model" or "sprite" or "text");
    static void CopySurface(JsonObject mesh, JsonObject source)
    {
        foreach (string key in SurfaceKeys)
        {
            if (source[key] != null) mesh[key] = source[key]!.DeepClone();
            else mesh.Remove(key);
        }
    }
    static void BindSurface(JsonObject mesh, JsonObject source)
    {
        CopySurface(mesh, source); mesh["material"] = source.S("id");
    }
    IEnumerable<JsonObject> LinkedMeshes(string key) => project.Objects("scenes").Concat(project.Objects("prefabs"))
        .SelectMany(group => group.Objects("entities")).Select(e => e["mesh"]).OfType<JsonObject>()
        .Where(mesh => mesh.S("material") == key);
    void ChooseMaterial(string key)
    {
        if (project.Item("materials", key) == null) return;
        inspectLocked = false; materialId = selectedAsset = key; details.Offset = 0; Inspect();
        if (!showInspector) { showInspector = true; LayoutEditor(); }
        bottom.Invalidate(); tutorials.Invalidate(); needsFrame = true;
    }
    void SetSurface(JsonObject source, string key, JsonNode? value)
    {
        if (!CanEdit || source.Root != project || JsonNode.DeepEquals(source[key], value)) return;
        Change(() =>
        {
            if (value == null) source.Remove(key);
            else source[key] = value;
            foreach (var linked in LinkedMeshes(source.S("id"))) BindSurface(linked, source);
        });
    }
    const string FaceChoiceTip = "O modo automático usa a frente dos sólidos 3D, os dois lados da arte 2D e o material original do GLB.";
    void FaceChoice(Rows ui, string mode, Action<string?> set, bool mixed = false)
    {
        string visible = mode switch
        {
            "back" => "Frontais", "front" => "Traseiras", "none" => "Ambas", _ => "Automáticas"
        };
        ui.Choice("Faces visíveis", mixed ? "—" : visible, () => MenuAt([
            ("Automáticas", () => set(null)), ("Frontais", () => set("back")),
            ("Traseiras", () => set("front")), ("Ambas", () => set("none"))
        ]), FaceChoiceTip);
    }
    void MeshShadowChoice(Rows ui, JsonObject[] targets, JsonObject mesh)
    {
        static string Mode(JsonObject m) => m.B("cast", true) ? m.S("shadowMode", "normal") : "off";
        string mode = Mode(mesh);
        var meshes = targets.Select(t => t["mesh"]).OfType<JsonObject>().ToList();
        bool mixed = meshes.Any(m => Mode(m) != mode);
        void Set(string value)
        {
            if (!CanEdit) return;
            var selected = targets.Where(t => t.Root == project && !t.B("locked"))
                .Select(t => t["mesh"]).OfType<JsonObject>().Where(m => Mode(m) != value).ToArray();
            if (selected.Length == 0) return;
            Change(() =>
            {
                foreach (var m in selected)
                {
                    m["cast"] = value != "off";
                    if (value is "off" or "normal") m.Remove("shadowMode");
                    else m["shadowMode"] = value;
                }
            });
        }
        string label = mode switch { "off" => "Desativada", "twoSided" => "Duas faces", "only" => "Somente sombra", _ => "Ativada" };
        ui.Choice("Projetar sombra", mixed ? "—" : label, () => MenuAt([
            ("Desativada", () => Set("off")), ("Ativada", () => Set("normal")),
            ("Duas faces", () => Set("twoSided")), ("Somente sombra", () => Set("only"))
        ]), "Somente sombra mantém o objeto ativo e oculta a malha da câmera.");
    }

    void SetMeshFaces(JsonObject[] targets, string? mode)
    {
        if (!CanEdit) return;
        var meshes = targets.Where(t => t.Root == project && !t.B("locked"))
            .Select(t => t["mesh"]).OfType<JsonObject>()
            .Where(m => m.S("material") == "" && m.S("cullFace") != (mode ?? "")).ToArray();
        if (meshes.Length == 0) return;
        Change(() =>
        {
            foreach (var mesh in meshes)
                if (mode == null) mesh.Remove("cullFace");
                else mesh["cullFace"] = mode;
        });
    }
    void ApplyMaterial(string key)
    {
        var mat = project.Item("materials", key); if (mat == null) return;
        var meshes = SelectedObjects.Select(e => e["mesh"]).OfType<JsonObject>().Where(SupportsMaterial).ToList();
        if (meshes.Count == 0) { Log("Selecione uma malha 3D simples para aplicar o material."); return; }
        Change(() => { foreach (var mesh in meshes) BindSurface(mesh, mat); });
        Log($"{mat.S("name")} aplicado a {meshes.Count} malha(s).");
    }
    string? MaterialName(string initial, string id = "")
    {
        var name = Ask(this, "Nome do material", initial)?.Trim();
        if (string.IsNullOrEmpty(name)) return null;
        if (name.Length > 256) throw new InvalidDataException("Escolha um nome de até 256 caracteres.");
        if (project.Objects("materials").Any(m => m.S("id") != id && string.Equals(m.S("name"), name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Já existe um material com esse nome.");
        return name;
    }
    void NewMaterial() => AddSurface(null);
    void AddSurface(JsonObject? copy)
    {
        if (project.A("materials").Count >= 1000) throw new InvalidDataException("A biblioteca contém o máximo de 1.000 materiais.");
        var mesh = ActiveEntity?["mesh"] as JsonObject;
        bool bind = copy == null && SupportsMaterial(mesh);
        var initial = copy == null ? "Novo material" : copy.S("name") + " (cópia)";
        var name = MaterialName(initial);
        if (name == null) return;
        var material = new JsonObject { ["id"] = Id(), ["name"] = name };
        CopySurface(material, copy ?? (bind ? mesh! : Catalog["defaults"]!["mesh"]!.AsObject()));
        Change(() =>
        {
            project["materials"] ??= new JsonArray();
            project.A("materials").Add(material);
            if (bind) foreach (var e in SelectedObjects.Where(o => SupportsMaterial(o["mesh"]))) BindSurface(e["mesh"]!.AsObject(), material);
        });
        ShowFolder("materials"); ChooseMaterial(material.S("id"));
    }
    void MaterialMenu(string key)
    {
        var material = project.Item("materials", key); if (material == null) return;
        MenuAt([("Inspecionar",()=>ChooseMaterial(key)),("Aplicar à seleção",()=>ApplyMaterial(key)),
            ("Grafo de material…",()=>{ChooseMaterial(key);OpenGraph();}),
            (UsageMenuLabel,()=>ShowSceneUses("materials",key)),
            ("Exibir objetos que usam",()=>FindUses(key)),
            ("Renomear…",()=>{
                var name=MaterialName(material.S("name"),key);
                if(name!=null&&name!=material.S("name"))Change(()=>material["name"]=name);
            }),("Duplicar…",()=>AddSurface(material)),("Excluir da biblioteca…",()=>{
                if(MessageBox.Show(this,"Excluir "+material.S("name")+"? Os objetos manterão a aparência local.","Materiais",
                    MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
                Change(()=>{
                    foreach(var linked in LinkedMeshes(key).ToArray())linked.Remove("material");
                    project.A("materials").Remove(material);
                    if(materialId==key)materialId="";
                    selectedAsset="";inspectLocked=false;
                });
            })]);
    }
    void FindUses(string key)
    {
        var ids = scene.Objects("entities").Where(o => o["mesh"].S("material") == key).Select(o => o.S("id")).ToList();
        if (ids.Count == 0) { Log("Este material ainda não está em uso na cena."); return; }
        PickManyFromViewport(ids, false);
    }
    void SetMeshMaterial(JsonObject owner)
    {
        var mesh = owner["mesh"]!.AsObject();
        var entries = new List<(string, Action)>();
        if (mesh.S("material") != "")
        {
            entries.Add(("Editar material compartilhado", () => ChooseMaterial(mesh.S("material"))));
            entries.Add(("Desvincular e manter aparência", () => Change(() =>
            {
                foreach (var e in InspectedGroup(owner)) if (e["mesh"] is JsonObject m) m.Remove("material");
            })));
        }
        entries.Add(("Selecionar material…", () => MeshReference(owner)));
        if (owner == ActiveEntity) entries.Add(("Criar a partir da seleção…", NewMaterial));
        MenuAt(entries);
    }
    void PaintSurface(Sheet s, Rows ui, JsonObject mat)
    {
        string key = mat.S("id"), name = mat.S("name");
        int y = ui.Y, x = ui.Split, end = ui.End; ui.Indent = 35;
        void Set(string property, JsonNode value) => SetSurface(mat, property, value);
        void Mode() => MenuAt([("Somnium / PBR", () => Set("unlit", false)), ("Somnium / Sem iluminação", () => Set("unlit", true))]);
        void Texture() => AssetReference("image", mat.S("asset"), id => Set("asset", id));
        void Map(string title, string field, string fallback = "Nenhum")
        {
            ui.Reference(ui.CaptionRow(title), project.Item("assets", mat.S(field)).S("name", fallback), "image", title,
                () => AssetReference("image", mat.S(field), id => Set(field, id)));
        }
        void MiniImage(int at, string tip)
        {
            var r = new Rectangle(17, at + 2, 15, 15);
            s.Fill(r, Chrome.Field, 2);
            var data = project.Item("assets", mat.S("asset"));
            if (data != null && Thumb(data) is Bitmap image) s.G.DrawImage(image, r);
            s.Box(r, Chrome.Line);
            s.Area(r, tip, ui.Enabled ? Texture : null);
        }
        void Scale(string label, string prop, double fallback, double min = 0, double max = 1, bool invert = false)
        {
            double n = mat.N(prop, fallback);
            ui.ScaleAt(ui.CaptionRow(label), label, invert ? 1 - n : n, min, max, v => Set(prop, invert ? Math.Round(1 - v, 6) : v));
        }
        if (previewImage != null && previewMaterial == key) s.G.DrawImage(previewImage, new Rectangle(5, y + 4, 35, 35));
        else s.Icon("material", 7, y + 5, 32);
        s.Label(name + " (Material)", new(45, y + 2, end - 79, 21), Chrome.Light, 12.5f, true);
        s.IconButton("info", new(end - 21, y + 1, 17, 19), "Materiais compartilhados", () => OpenLesson(1));
        s.IconButton("more", new(end - 3, y + 1, 16, 19), "Opções do material", ui.Enabled ? () => MaterialMenu(key) : null);
        s.Label("Shader", new(45, y + 23, 45, 18));
        ui.Cell(new(92, y + 22, end - 151, 18), mat.B("unlit") ? "Somnium / Sem iluminação" : "Somnium / PBR iluminado", "Modelo de iluminação", Mode, true);
        s.Button("Editar…", new(end - 55, y + 22, 55, 18), "Editar grafo de material", ui.Enabled ? OpenGraph : null);
        ui.Y = y + 53;
        if (ui.Section("surface", "Opções de superfície"))
        {
            ui.Y += 2;
            ui.Choice("Iluminação", mat.B("unlit") ? "Sem iluminação" : "Metálica (PBR)", Mode);
            ui.Choice("Tipo de superfície", mat.S("alphaMode") switch
            {
                "opaque" => "Opaca", "blend" => "Transparente", "additive" => "Aditiva", _ => "Automática"
            }, () => MenuAt([("Automática", () => Change(() =>
            {
                mat.Remove("alphaMode");
                foreach (var linked in LinkedMeshes(key)) BindSurface(linked, mat);
            })), ("Opaca", () => Set("alphaMode", "opaque")), ("Transparente", () => Set("alphaMode", "blend")),
                ("Aditiva", () => Set("alphaMode", "additive"))]));
            FaceChoice(ui, mat.S("cullFace"), mode => SetSurface(mat, "cullFace", mode));
            Map("Textura", "asset", "Nenhuma");
            ui.Toggle("Corte de alfa", mat.N("alphaCut") > 0, () => Set("alphaCut", mat.N("alphaCut") > 0 ? 0 : .5));
            if (mat.N("alphaCut") > 0) Scale("Limite de corte", "alphaCut", .5);
            ui.Toggle("Receber sombras", mat.B("receive", true), () => Set("receive", !mat.B("receive", true)));
            ui.Y += 10;
        }
        if (ui.Section("inputs", "Entradas de superfície"))
        {
            ui.Y += 3;
            MiniImage(ui.Y, "Escolher mapa base");
            ui.Swatch(ui.CaptionRow("Mapa base"), "Cor base", mat.S("color", "#ffffff"), c => Set("color", c));
            Scale("Metálico", "metalness", 0);
            Scale("Suavidade", "roughness", .75, 0, 1, true);
            Scale("Opacidade", "opacity", 1);
            s.Fill(new(17, ui.Y + 2, 15, 15), Hex("#8484FC"), 2);
            s.Area(new(17, ui.Y + 2, 15, 15), "Derivar normais da textura base", ui.Enabled ? Texture : null);
            Scale("Relevo", "relief", 0, 0, 4);
            Scale("Oclusão", "occlusion", 1);
            ui.Y += 6;
            ui.Swatch(ui.CaptionRow("Emissão"), "Cor de emissão", mat.S("emission", "#000000"), c => Set("emission", c));
            if (mat.S("emission") != "#000000" || mat["emissionIntensity"] != null)
                Scale("Intensidade HDR", "emissionIntensity", 1, 0, Math.Max(16, mat.N("emissionIntensity")));
            ui.Y += 8;
            ui.VectorAt(ui.CaptionRow("Repetição"), "Repetição", [mat.N("tile", 1), mat.N("tileY", mat.N("tile", 1))],
                (axis, v) => Set(axis == 0 ? "tile" : "tileY", v), .01, 256);
            var offset = mat["offsetUV"] as JsonArray ?? new JsonArray(0, 0);
            ui.VectorAt(ui.CaptionRow("Deslocamento"), "Deslocamento", [SceneData.Number(offset[0]), SceneData.Number(offset[1])],
                (axis, v) => { var value = offset.DeepClone(); value[axis] = v; Set("offsetUV", value); });
            ui.Y += 10;
        }
        if (ui.Section("detail", "Detalhes da textura"))
        {
            ui.Y += 3;
            MiniImage(ui.Y, "Selecionar textura");
            Map("Mapa de cor", "asset", "Nenhuma");
            Map("Mapa de normais", "normalMap", mat.N("relief") > 0 ? "Gerado pela luminância" : "Nenhum");
            if (mat.S("normalMap") != "")
            {
                Scale("Intensidade normal", "normalScale", 1, 0, 4);
                ui.Toggle("Normal com Y para cima", mat.B("normalYUp"), () => Set("normalYUp", !mat.B("normalYUp")));
            }
            Map("Metal / rugosidade", "metalRoughMap");
            Map("Mapa de oclusão", "occlusionMap");
            if (mat.S("occlusionMap") != "") Scale("Força da oclusão", "occlusionStrength", 1);
            Map("Mapa de emissão", "emissionMap");
            ui.Button("Gerar mapas de superfície…", OpenTextureLab, "image");
            ui.Choice("Prévia", TitleOf(previewShape), PreviewShapeMenu);
            ui.Y += 8;
        }
        if (ui.Section("advanced", "Opções avançadas"))
        {
            ui.Y += 4;
            ui.Button("Aplicar à seleção", () => ApplyMaterial(key), "material");
            ui.Button("Exibir objetos que usam", () => FindUses(key), "target");
            ui.Button("Duplicar material…", () => AddSurface(mat), "duplicate");
        }
    }
}
