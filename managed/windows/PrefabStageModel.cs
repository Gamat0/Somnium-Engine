// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text;

namespace Somnium.Windows;

// O editor isolado usa os mesmos critérios de hierarquia e remapeamento
// de referências da captura de instâncias no editor principal.
internal sealed partial class PrefabOperations
{
    internal string? StageField(JsonObject component, string name) => fieldKind(component.S("script"), name);
    internal void CheckStage(JsonObject stage, Dictionary<string, JsonObject>? removed = null)
    {
        var nodes = Model(stage);
        if (nodes.Any(o => o["prefabLink"] != null || o.S("prefab") != ""))
            throw new InvalidDataException("Desvincule as instâncias aninhadas antes de editar o prefab.");
        Check(stage, nodes, removed ?? [], false);
    }
    internal List<JsonObject> CopyStageBranch(JsonObject stage, JsonObject node)
    {
        var tree = new Hierarchy(stage.Objects("entities"));
        var group = tree.Branch(node);
        if (group.Count + tree.Items.Count > 4096) throw new InvalidDataException("Limite de 4.096 objetos no prefab.");
        var local = group.ToDictionary(o => o.S("id"));
        var ids = tree.Items.Keys.ToDictionary(k => k, k => local.ContainsKey(k) ? Id() : k);
        return Transfer(group, ids, [], local);
    }
    internal void CheckStageTargets(JsonObject stage)
    {
        var nodes = stage.Objects("entities").ToDictionary(o => o.S("id"));
        foreach (var obj in nodes.Values)
        {
            void Require(string id)
            {
                if (id != "" && !nodes.ContainsKey(id)) throw new InvalidDataException("Há um destino ausente em “" + obj.S("name") + "”. Use um objeto do prefab.");
            }
            Require(obj["camera"].S("follow"));
            Require(obj["camera"].S("volumeAnchor"));
            Require(obj["agent"].S("target"));
            var joint = (obj["collider"]?["joint"]).S("target");
            Require(joint);
            if (joint != "" && (joint == obj.S("id") || nodes[joint]["collider"] == null))
                throw new InvalidDataException("A junta precisa de outro corpo físico ou de uma âncora no mundo.");
            foreach (var action in obj.Objects("rules").Concat(LogicActions(obj)))
            {
                string id = action.S("target");
                if (ObjectRule(action)) Require(id);
                if (action.S("action") == "scene" && Project.Item("scenes", id) == null)
                    throw new InvalidDataException("Selecione a cena de destino em “" + obj.S("name") + "”.");
                if (action.S("action") == "spawn" && Project.Item("prefabs", id) == null)
                    throw new InvalidDataException("Escolha o prefab a instanciar em “" + obj.S("name") + "”.");
            }
            foreach (var component in obj.Objects("components"))
            {
                foreach (var (_, _, call) in ScriptEvents.Calls(component))
                {
                    Require(call.S("target"));
                    if (call.S("mode") == "GameObject") Require(call.S("argument"));
                }
                if (component["values"] is JsonObject fields)
                    foreach (var (key, value) in fields)
                        if (value?.GetValueKind() == JsonValueKind.String && StageField(component, key) == "GameObject")
                            Require(value.ToString());
            }
        }
    }
}

internal sealed class PrefabStageModel
{
    readonly record struct Snapshot(string Json, string Selected);
    readonly List<Snapshot> undo = [], redo = [];
    readonly PrefabOperations plan;
    readonly JsonObject catalog, source;
    readonly Func<JsonObject, IEnumerable<ScriptField>>? inspect;
    readonly string original;
    string document, token = "";
    public string RootId { get; }
    public string Selected { get; private set; }
    public JsonObject Project => plan.Project;
    public JsonObject Scene { get; private set; }
    public JsonObject Current => Find(Selected);
    public string Title => source.S("name");
    public string FileId => source.S("id");
    public bool IsRoot => Selected == RootId;
    public bool CanUndo => undo.Count != 0;
    public bool CanRedo => redo.Count != 0;
    public bool Modified => document != original;
    public int InstanceCount { get; }
    public static int Layer(JsonObject node) => Math.Clamp((int)node.N("renderLayer"), 0, 15);
    public string LayerName(int index) => Project["layerNames"] is JsonArray { Count: 16 } names
        ? names[index]!.ToString() : index == 0 ? "Padrão" : "Camada " + index;
    public int CameraMask => (int)Current["camera"].N("cullingMask", 65535);
    public void SetLayer(int index)
    {
        if (index is < 0 or > 15) throw new InvalidDataException("Escolha uma camada de 0 a 15.");
        if (Layer(Current) != index) Edit(obj => obj["renderLayer"] = index);
    }
    public void SetCameraMask(int mask)
    {
        if (Current["camera"] == null || mask is < 0 or > 65535)
            throw new InvalidDataException("Selecione as camadas de uma câmera do prefab.");
        if (CameraMask != mask) Edit(obj => obj["camera"]!["cullingMask"] = mask);
    }
    public static readonly Dictionary<string, string> Shapes = new()
    {
        ["box"] = "Cubo",
        ["sphere"] = "Esfera",
        ["cylinder"] = "Cilindro",
        ["cone"] = "Cone",
        ["capsule"] = "Cápsula",
        ["crystal"] = "Cristal",
        ["torus"] = "Toro",
        ["plane"] = "Plano",
        ["circle"] = "Círculo",
        ["sprite"] = "Sprite",
        ["text"] = "Texto",
        ["model"] = "Modelo 3D"
    };

    public PrefabStageModel(PrefabOperations operation, string fileId, JsonObject catalog,
        Func<JsonObject, IEnumerable<ScriptField>>? inspect = null)
    {
        plan = operation;
        this.catalog = catalog;
        this.inspect = inspect;
        source = Project.Item("prefabs", fileId) ?? throw new InvalidDataException("O prefab não está mais no projeto.");
        var root = source.Objects("entities").FirstOrDefault() ?? throw new InvalidDataException("Este prefab está vazio.");
        string mode = root["controller"].S("mode") switch
        {
            "top" or "platform" => "2D",
            "walk" or "fly" or "first" => "3D",
            _ => plan.Scene.S("mode", "3D")
        };
        // A câmera da janela, a grade e a iluminação de trabalho jamais
        // são serializadas na definição ou adicionadas às cenas do projeto.
        Scene = new JsonObject
        {
            ["id"] = plan.Scene.S("id"),
            ["name"] = source.S("name"),
            ["entities"] = source["entities"]!.DeepClone(),
            ["mode"] = mode,
            ["camera"] = "",
            ["background"] = "#42474f",
            ["ambient"] = "#eef0fa",
            ["power"] = 2.9,
            ["fog"] = 0,
            ["gravity"] = plan.Scene.N("gravity", -22)
        };
        RootId = Selected = root.S("id");
        InstanceCount = Project.Objects("scenes").SelectMany(s => s.Objects("entities")).Count(o => o.S("prefab") == fileId);
        plan.CheckStage(Scene);
        document = original = Scene.ToJsonString();
    }
    public string? FieldKind(JsonObject component, string key) => plan.StageField(component, key);
    public IEnumerable<ScriptField> Fields(JsonObject instance) => inspect?.Invoke(instance) ?? [];
    public void WriteField(JsonObject owner, string id, ScriptField field, JsonNode? value)
    {
        var component = owner.Item("components", id) ?? throw new InvalidDataException("O script não está mais no objeto.");
        var normalized = field.Normalize(value, Scene);
        component["values"] ??= new JsonObject();
        var data = component["values"]!.AsObject();
        if (normalized == null) data.Remove(field.Name);
        else data[field.Name] = normalized;
    }
    public JsonObject Find(string id) => Scene.Item("entities", id) ?? throw new InvalidDataException("O objeto não está mais no prefab.");
    public IEnumerable<JsonObject> Nodes => Scene.Objects("entities");
    public JsonObject Default(string key) => (catalog["defaults"]?[key]?.DeepClone() as JsonObject)
        ?? throw new InvalidDataException("O catálogo não possui o componente solicitado.");
    public static JsonArray Vec(Vector3 p) => new(p.X, p.Y, p.Z);
    public Matrix4x4 WorldMatrix(JsonObject obj)
    {
        var m = SceneData.Transform(obj);
        for (int i = 0; obj.S("parent") != ""; ++i)
        {
            if (i >= 64) throw new InvalidDataException("A hierarquia excede 64 níveis.");
            obj = Find(obj.S("parent"));
            m *= SceneData.Transform(obj);
        }
        return m;
    }
    public HashSet<string> BranchIds(string id)
    {
        var children = Nodes.ToLookup(n => n.S("parent"));
        var ids = new HashSet<string> { id };
        Queue<string> pending = new();
        pending.Enqueue(id);
        while (pending.TryDequeue(out var next))
            foreach (var child in children[next])
                if (ids.Add(child.S("id"))) pending.Enqueue(child.S("id"));
        return ids;
    }
    public void Select(string id)
    {
        Selected = Find(id).S("id");
        EndEdit();
    }
    public void EndEdit() => token = "";
    Snapshot SnapshotNow() => new(document, Selected);
    static void Remember(List<Snapshot> list, Snapshot point)
    {
        list.Add(point);
        long size = 0;
        for (int i = list.Count - 1; i >= 0; --i)
        {
            size += list[i].Json.Length;
            if (i < list.Count - 1 && (size > 16 * 1024 * 1024 || list.Count - i > 64))
            {
                list.RemoveRange(0, i + 1);
                break;
            }
        }
    }
    void Restore(Snapshot point)
    {
        document = point.Json;
        Scene = JsonNode.Parse(document)!.AsObject();
        Selected = point.Selected;
        EndEdit();
    }
    public void History(bool forward)
    {
        var from = forward ? redo : undo;
        if (from.Count == 0) return;
        Remember(forward ? undo : redo, SnapshotNow());
        var point = from[^1]; from.RemoveAt(from.Count - 1);
        Restore(point);
    }
    void Change(Action task, string field = "", bool structure = false)
    {
        var before = SnapshotNow();
        try
        {
            task();
            if (structure) plan.CheckStage(Scene);
            var next = Scene.ToJsonString();
            if (next == document) return;
            if (field == "" || token != field) Remember(undo, before);
            redo.Clear();
            document = next; token = field;
        }
        catch
        {
            Restore(before);
            throw;
        }
    }
    public void Edit(Action<JsonObject> edit, string field = "") => Change(() => edit(Current), field);
    public void SetComponent(string key, JsonNode? value)
    {
        if (key is not ("mesh" or "light" or "camera" or "ui" or "collider" or "sound" or "animator" or "stateMachine" or "rules" or "logic"))
            throw new InvalidDataException("Use o inspetor da cena para editar este componente.");
        if (key == "collider" && !IsRoot) throw new InvalidDataException("O corpo físico precisa estar na raiz do prefab.");
        if (key == "collider" && value == null && (Current["controller"] != null || Current["agent"] != null))
            throw new InvalidDataException("O objeto usa um controle ou um agente. Confira a física na instância antes de remover o corpo.");
        Edit(o =>
        {
            if (key == "camera" && value == null) CameraStackEdit.Detach(Nodes, [o.S("id")]);
            if (value == null) o.Remove(key); else o[key] = value.DeepClone();
        });
    }
    public void SetTransform(string key, Vector3 value, string field = "")
    {
        if (key is not ("position" or "rotation" or "scale") || !IsValid(value))
            throw new InvalidDataException("Mantenha os valores da transformação entre −1.000.000 e 1.000.000.");
        if (Current.B("locked")) throw new InvalidDataException("Desbloqueie o objeto para transformar.");
        Edit(o => o[key] = Vec(value), field);
    }
    static bool IsValid(Vector3 v) => Math.Abs(v.X) <= 1e6f && Math.Abs(v.Y) <= 1e6f && Math.Abs(v.Z) <= 1e6f;
    string UniqueName(string label, string parent)
    {
        string name = label[..Math.Min(232, label.Length)];
        var occupied = Nodes.Where(n => n.S("parent") == parent).Select(n => n.S("name")).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!occupied.Contains(name)) return name;
        int suffix = 1;
        while (occupied.Contains($"{name} ({suffix})")) ++suffix;
        return $"{name} ({suffix})";
    }
    public void Add(string shape)
    {
        if (shape != "" && !Shapes.ContainsKey(shape)) throw new InvalidDataException("Escolha um tipo de objeto.");
        if (Current.B("locked")) throw new InvalidDataException("Desbloqueie o objeto pai antes de adicionar filhos.");
        Change(() =>
        {
            var obj = catalog["entity"]!.DeepClone().AsObject();
            obj["id"] = Id();
            obj["parent"] = Selected;
            obj["name"] = UniqueName(Shapes.GetValueOrDefault(shape, "Objeto"), Selected);
            if (shape != "") obj["mesh"] = NewMesh(shape);
            Scene.A("entities").Add(obj);
            Selected = obj.S("id");
        }, structure: true);
    }
    JsonObject NewMesh(string shape)
    {
        var mesh = Default("mesh");
        mesh["shape"] = shape;
        if (shape == "sprite") mesh["unlit"] = true;
        if (shape == "model") mesh["asset"] = FirstModel();
        return mesh;
    }
    string FirstModel() => Project.Objects("assets").FirstOrDefault(a => a.S("kind") == "model")?.S("id")
        ?? throw new InvalidDataException("Importe um modelo GLB antes de usar essa forma.");
    public void Shape(string shape)
    {
        if (!Shapes.ContainsKey(shape)) throw new InvalidDataException("Forma desconhecida.");
        if (Current["mesh"] is not JsonObject mesh) { SetComponent("mesh", NewMesh(shape)); return; }
        if (mesh.S("shape") == shape) return;
        Edit(o =>
        {
            var m = o["mesh"]!.AsObject();
            if (shape != "sprite") m.Remove("sheet");
            if (shape is "model" or "sprite" or "text") m.Remove("material");
            if (shape == "model") m["asset"] = FirstModel();
            else if (m.S("shape") == "model") { m["asset"] = ""; m["clip"] = ""; }
            m["shape"] = shape;
        });
    }
    public void BindMaterial(string id)
    {
        if (Current["mesh"] is not JsonObject mesh || mesh.S("shape") is "model" or "sprite" or "text")
            throw new InvalidDataException("Use uma forma geométrica para vincular um material.");
        Edit(o =>
        {
            var surface = o["mesh"]!.AsObject();
            if (id == "") { surface.Remove("material"); return; }
            var material = Project.Item("materials", id) ?? throw new InvalidDataException("O material não está no projeto.");
            foreach (var key in surface.Select(f => f.Key).ToArray())
                if (key is not ("shape" or "cast" or "text" or "frames" or "fps" or "clip" or "sheet" or "material") && material[key] == null)
                    surface.Remove(key);
            foreach (var (name, value) in material)
                if (name is not ("id" or "name")) surface[name] = value?.DeepClone();
            surface["material"] = id;
        });
    }
    public void Duplicate()
    {
        if (IsRoot) throw new InvalidDataException("A raiz é única. Selecione um filho para duplicar.");
        Change(() =>
        {
            var copy = plan.CopyStageBranch(Scene, Current);
            string parent = copy[0].S("parent");
            copy[0]["name"] = UniqueName(copy[0].S("name"), parent);
            var p = SceneData.Vec(copy[0]["position"]);
            if (Math.Abs(p.X + .5f) <= 1e6f) copy[0]["position"] = Vec(p + new Vector3(.5f, 0, 0));
            foreach (var node in copy) Scene.A("entities").Add(node);
            Selected = copy[0].S("id");
        }, structure: true);
    }
    public void Remove()
    {
        if (IsRoot) throw new InvalidDataException("Não é possível remover a raiz do prefab.");
        var ids = BranchIds(Selected);
        var removed = Nodes.Where(n => ids.Contains(n.S("id"))).ToDictionary(n => n.S("id"));
        if (removed.Values.Any(n => n.B("locked"))) throw new InvalidDataException("Desbloqueie a ramificação antes de excluir.");
        Change(() =>
        {
            Selected = Current.S("parent");
            var array = Scene.A("entities");
            for (int i = array.Count - 1; i >= 0; --i) if (ids.Contains(array[i].S("id"))) array.RemoveAt(i);
            CameraStackEdit.Detach(Nodes, ids);
            plan.CheckStage(Scene, removed);
        });
    }
    public int SiblingIndex(out int count)
    {
        string parent = Current.S("parent");
        var group = Nodes.Where(n => n.S("parent") == parent).Select(n => n.S("id")).ToArray();
        count = group.Length;
        return Array.IndexOf(group, Selected);
    }
    public void MoveSibling(int direction)
    {
        if (IsRoot || direction is not (-1 or 1)) return;
        var node = Current;
        var group = Nodes.Where(n => n.S("parent") == node.S("parent")).ToArray();
        int index = Array.IndexOf(group, node) + direction;
        if (index < 0 || index >= group.Length) return;
        Change(() =>
        {
            var array = Scene.A("entities");
            int other = array.IndexOf(group[index]);
            array.Remove(node);
            array.Insert(other, node);
        });
    }
    static void WriteLocal(JsonObject node, Matrix4x4 local)
    {
        const string message = "A transformação exigiria distorção. Desmarque Preservar mundo para manter a pose local.";
        if (!Matrix4x4.Decompose(local, out var scale, out var rotation, out var position))
            throw new InvalidDataException(message);
        var r = Matrix4x4.CreateFromQuaternion(rotation);
        float pitch = MathF.Asin(Math.Clamp(-r.M32, -1, 1));
        bool pole = MathF.Abs(MathF.Cos(pitch)) < .0003f;
        float yaw = pole ? MathF.Atan2(-r.M13, r.M11) : MathF.Atan2(r.M31, r.M33);
        float roll = pole ? 0 : MathF.Atan2(r.M12, r.M22);
        var angles = new Vector3(pitch, yaw, roll) * (180 / MathF.PI);
        if (!IsValid(scale) || !IsValid(angles) || !IsValid(position)) throw new InvalidDataException(message);
        node["scale"] = Vec(scale);
        node["rotation"] = Vec(angles);
        node["position"] = Vec(position);
        var check = SceneData.Transform(node);
        foreach (var axis in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
        {
            var a = Vector3.TransformNormal(axis, local);
            var b = Vector3.TransformNormal(axis, check);
            if (Vector3.Distance(a, b) > Math.Max(.00001f, a.Length() * .0005f)) throw new InvalidDataException(message);
        }
    }
    public void Reparent(string parent, bool preserve)
    {
        if (IsRoot) throw new InvalidDataException("A raiz do prefab precisa ficar no topo.");
        var node = Current;
        var next = Find(parent);
        if (parent == node.S("parent")) return;
        if (BranchIds(Selected).Contains(parent)) throw new InvalidDataException("O objeto não pode ser filho de si mesmo ou de um descendente.");
        if (node.B("locked") || next.B("locked")) throw new InvalidDataException("Desbloqueie os objetos para mudar a hierarquia.");
        Change(() =>
        {
            if (preserve)
            {
                if (!Matrix4x4.Invert(WorldMatrix(next), out var inverse))
                    throw new InvalidDataException("O novo pai tem escala nula. Desmarque Preservar mundo ou ajuste a escala.");
                WriteLocal(node, WorldMatrix(node) * inverse);
            }
            node["parent"] = parent;
        }, structure: true);
    }
    public JsonObject Document()
    {
        if (Nodes.First().S("id") != RootId) throw new InvalidDataException("A raiz de origem precisa ser preservada.");
        plan.CheckStage(Scene);
        plan.CheckStageTargets(Scene);
        if (Nodes.Any(n => string.IsNullOrWhiteSpace(n.S("name"))))
            throw new InvalidDataException("Dê um nome a cada objeto do prefab.");
        var result = source.DeepClone().AsObject();
        result["entities"] = Scene["entities"]!.DeepClone();
        return result;
    }
    public async Task<JsonObject> ValidateAsync(string? runtimeDir = null, CancellationToken cancel = default)
    {
        var result = Document();
        var previous = source["entities"];
        try
        {
            source["entities"] = result["entities"]!.DeepClone();
            if (Encoding.UTF8.GetByteCount(Project.ToJsonString()) > 96L * 1024 * 1024)
                throw new InvalidDataException("O projeto ultrapassaria 96 MiB. Reduza o tamanho dos recursos.");
            using var validator = new NativeSession(runtimeDir) { Muted = true };
            using var stop = cancel.Register(validator.Dispose);
            await validator.ValidateAsync(Project);
            cancel.ThrowIfCancellationRequested();
            return result;
        }
        finally { source["entities"] = previous; }
    }

    // Somente os testes de regras e lógica necessitam de uma cena com câmera.
    // Ela existe na cópia descartável e não aparece nas listas de destino.
    public JsonObject PreviewProject(JsonObject lens)
    {
        var copy = Project.DeepClone().AsObject();
        var file = copy.Item("prefabs", FileId)!;
        file["entities"] = Scene["entities"]!.DeepClone();
        var originalScene = copy.Item("scenes", Scene.S("id"))!;
        var preview = Scene.DeepClone().AsObject();
        preview["name"] = originalScene.S("name");
        var camera = catalog["entity"]!.DeepClone().AsObject();
        camera["id"] = Id();
        camera["name"] = "Câmera da prévia";
        camera["locked"] = true;
        camera["position"] = lens["position"]!.DeepClone();
        camera["rotation"] = lens["rotation"]!.DeepClone();
        var settings = Default("camera");
        foreach (var key in new[] { "projection", "size", "fov" }) if (lens["camera"]?[key] != null) settings[key] = lens["camera"]![key]!.DeepClone();
        camera["camera"] = settings;
        preview["camera"] = camera.S("id");
        preview.A("entities").Add(camera);
        originalScene.ReplaceWith(preview);
        return copy;
    }
}
