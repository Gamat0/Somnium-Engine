// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

// A escala afeta as dimensões. O centro já está em unidades físicas locais.
internal readonly record struct PhysicsBounds(Vector3 Center, Vector3 Half, bool Round, bool Sensor, int CapsuleAxis = -1)
{
    public Quaternion Turn { get; init; } = Quaternion.Identity;
    internal PhysicsMesh.Wireframe? Mesh { get; init; }
    internal Vector3 MeshScale { get; init; }
    internal bool Terrain { get; init; }
    public Vector3 Focus => Mesh == null ? Center : Center + Rotate(Mesh.Midpoint * MeshScale);
    public Vector3 Rotate(Vector3 local) => Vector3.Transform(local, Turn);
    public Vector3 Axis(int axis) => Rotate(axis == 0 ? Vector3.UnitX : axis == 1 ? Vector3.UnitY : Vector3.UnitZ);
    public static int HandleAxis(int handle, bool top) => handle switch
    {
        1 => 0, 2 => top ? 2 : 1, 4 => top ? 1 : 2,
        _ => throw new ArgumentOutOfRangeException(nameof(handle))
    };
    public Vector3 ProjectedAxis(int axis, bool top)
    {
        var direction = Axis(axis);
        direction[top ? 1 : 2] = 0;
        return direction;
    }
    public float Radius => CapsuleAxis == 0 ? Half.Y : Half.X;
    public static int AxisOf(JsonNode? collider, bool flat) => collider.S("shape") == "capsule"
        ? collider.S("capsuleAxis") switch { "x" => 0, "z" when !flat => 2, _ => 1 } : -1;
    public static PhysicsBounds Read(JsonObject obj, bool flat, (Vector3 Position, Quaternion Turn)? pose = null)
    {
        var collider = obj["collider"];
        var (position, turn) = pose ?? (SceneData.Vec(obj["position"]), SceneData.Rotation(obj));
        if (flat)
        {
            float z = pose == null ? SceneData.Vec(obj["rotation"]).Z : SceneData.CameraAngles(turn).Z;
            turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, z * (MathF.PI / 180));
        }
        var offset = SceneData.Vec(collider?["offset"]);
        if (flat) offset.Z = 0;
        Vector3 center = position + Vector3.Transform(offset, turn);
        if (!flat && PhysicsMesh.SolidTerrain(obj))
        {
            var mesh = PhysicsMesh.ReadTerrain(obj["terrain"]!.AsObject());
            var scale = SceneData.Vec(obj["scale"], Vector3.One);
            return new(position, mesh.Half * Vector3.Abs(scale), false, collider.B("sensor"))
                { Terrain = true, Mesh = mesh, MeshScale = scale };
        }
        if (!flat && collider?["triangleMesh"] is JsonObject triangles)
        {
            var mesh = PhysicsMesh.Read(triangles);
            var scale = SceneData.Vec(obj["scale"], Vector3.One);
            return new(center, mesh.Half * Vector3.Abs(scale), false, collider.B("sensor"))
                { Turn = turn, Mesh = mesh, MeshScale = scale };
        }
        Vector3 half = Vector3.Max(new Vector3(.001f), Vector3.Abs(SceneData.Vec(obj["scale"], Vector3.One) *
            SceneData.Vec(collider?["size"], Vector3.One)) * .5f);
        bool sphere = collider.S("shape") == "sphere";
        int axis = AxisOf(collider, flat);
        if (sphere)
        {
            float radius = Math.Min(half.X, half.Y);
            if (!flat) radius = Math.Min(radius, half.Z);
            half = new(radius);
        }
        else if (axis >= 0)
        {
            float radius = flat ? half[1 - axis] : Math.Min(half[(axis + 1) % 3], half[(axis + 2) % 3]);
            float height = Math.Max(radius, half[axis]);
            half = new(radius);
            half[axis] = height;
        }
        return new(center, half, sphere, collider.B("sensor"), axis) { Turn = turn };
    }
    public static IEnumerable<PhysicsBounds> SolidTiles(JsonObject obj)
    {
        if (!obj["tiles"].B("solid") || obj["tiles"]?["data"] is not JsonObject data) yield break;
        var origin = SceneData.Vec(obj["position"]);
        var scale = SceneData.Vec(obj["scale"], Vector3.One);
        float cell = SceneData.Number(obj["tiles"]?["cell"], 1);
        foreach (var key in data.Select(k => k.Key))
        {
            var pair = key.Split(',');
            if (pair.Length != 2 || !int.TryParse(pair[0], out int x) || !int.TryParse(pair[1], out int y)) continue;
            if (data.ContainsKey($"{x - 1},{y}")) continue;
            int width = 1;
            while (data.ContainsKey($"{x + width},{y}")) ++width;
            var center = origin + new Vector3((x + (width - 1) * .5f) * cell * scale.X, y * cell * scale.Y, 0);
            var half = Vector3.Max(new(.001f), Vector3.Abs(new Vector3(cell * width * scale.X, cell * scale.Y, 1)) * .5f);
            yield return new(center, half, false, false);
        }
    }
    public static bool Filters(JsonObject a, JsonObject b) =>
        ((int)a.N("layer", 1) & (int)b.N("mask", 65535)) != 0 &&
        ((int)b.N("layer", 1) & (int)a.N("mask", 65535)) != 0;
    public static bool CanContact(JsonObject a, JsonObject b) =>
        Filters(a, b) && (a.B("sensor") || b.B("sensor") || a.S("type") == "dynamic" || b.S("type") == "dynamic");
    public static JsonObject? Goal(JsonObject scene, JsonObject agent)
    {
        string id = agent.S("target");
        if (id.Length > 0) return scene.Item("entities", id);
        return scene.Objects("entities").FirstOrDefault(o => o["controller"] != null && o.B("active") && o.S("parent") == "");
    }
}

internal sealed partial class PhysicsModel
{
    readonly JsonObject original, catalog;
    public JsonObject Scene { get; }
    public bool Flat => Scene.S("mode") == "2D";
    public bool Modified => !JsonNode.DeepEquals(Scene, original);
    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;
    public string Selected { get; private set; }
    public JsonObject? Target => Scene.Item("entities", Selected);
    public JsonObject? Collider => Target?["collider"] as JsonObject;
    public JsonObject? Agent => Target?["agent"] as JsonObject;
    readonly record struct State(string Id, JsonNode? Body, JsonNode? Agent, JsonObject World);
    readonly List<State> undo = [], redo = [];
    string token = "";
    public PhysicsModel(JsonObject scene, JsonObject catalog, string selected)
    {
        this.catalog = catalog;
        original = scene;
        Scene = scene.DeepClone().AsObject();
        var objects = Scene.Objects("entities").ToList();
        Selected = objects.FirstOrDefault(o => o.S("id") == selected)?.S("id") ??
            objects.FirstOrDefault(o => o["agent"] != null || o["collider"] != null)?.S("id") ??
            objects.FirstOrDefault(o => o.S("parent") == "" && o["mesh"] != null)?.S("id") ??
            objects.FirstOrDefault(o => o.S("parent") == "")?.S("id") ?? "";
    }
    public void Select(string id)
    {
        if (Scene.Item("entities", id) == null) return;
        Selected = id;
        EndEdit();
    }
    public void EndEdit() => token = "";
    State Snapshot()
    {
        var world = new JsonObject();
        foreach (var key in PhysicsScene.Fields)
            if (Scene[key] is { } value) world[key] = value.DeepClone();
        return new(Selected, Collider?.DeepClone(), Agent?.DeepClone(), world);
    }
    void Remember(string field = "")
    {
        if (field != "" && field == token) return;
        undo.Add(Snapshot());
        token = field;
        if (undo.Count > 128) undo.RemoveAt(0);
        redo.Clear();
    }
    public void History(bool forward)
    {
        var from = forward ? redo : undo;
        if (from.Count == 0) return;
        var saved = from[^1];
        Select(saved.Id);
        (forward ? undo : redo).Add(Snapshot());
        from.RemoveAt(from.Count - 1);
        if (Target is { } entity)
        {
            if (saved.Body == null) entity.Remove("collider"); else entity["collider"] = saved.Body;
            if (saved.Agent == null) entity.Remove("agent"); else entity["agent"] = saved.Agent;
        }
        foreach (var key in PhysicsScene.Fields)
            if (saved.World.Remove(key, out var value)) Scene[key] = value;
            else Scene.Remove(key);
        EndEdit();
    }
    public void LimitTranslation(bool enabled)
    {
        if (!Flat || enabled == (Scene[PhysicsScene.Speed] != null)) return;
        Remember();
        PhysicsScene.LimitTranslation(Scene, enabled);
    }
    JsonObject Root()
    {
        if (Target is not { } obj || obj.S("parent") != "")
            throw new InvalidDataException("Os componentes de física e navegação precisam estar na raiz da cena.");
        return obj;
    }
    public void AddBody(bool dynamic, bool sensor = false)
    {
        var entity = Root();
        if (Collider != null) return;
        Remember();
        var body = catalog["defaults"]!["collider"]!.DeepClone().AsObject();
        body["type"] = dynamic ? "dynamic" : "static";
        body["gravity"] = dynamic ? 1 : 0;
        body["sensor"] = sensor;
        entity["collider"] = body;
    }
    public void AddAgent()
    {
        var entity = Root();
        if (Agent != null) return;
        if (Collider?["triangleMesh"] != null) throw new InvalidDataException(PhysicsMesh.StaticOnly);
        Remember();
        entity["agent"] = catalog["defaults"]!["agent"]!.DeepClone();
        if (Collider != null) return;
        var body = catalog["defaults"]!["collider"]!.DeepClone().AsObject();
        body["type"] = "dynamic";
        body["gravity"] = Flat ? 0 : 1;
        entity["collider"] = body;
    }
    public void Remove(string name)
    {
        if (name is not ("agent" or "collider") || Target is not { } obj || obj[name] == null) return;
        if (name == "collider" && Scene.Objects("entities").Any(e => (e["collider"]?["joint"]).S("target") == Selected))
            throw new InvalidDataException("Desconecte a junta ligada a este corpo antes de removê-lo.");
        Remember();
        obj.Remove(name);
    }
    public void Set(JsonObject parent, string key, JsonNode value, bool merge = false)
    {
        if (parent == Collider && parent["triangleMesh"] != null &&
            (key is "shape" or "size" or "capsuleAxis" || key == "type" && value.ToString() != "static"))
            throw new InvalidDataException(PhysicsMesh.StaticOnly);
        if (parent == Scene) PhysicsScene.Validate(key, value, Flat);
        else
        {
            Root();
            if (key is "gravityX" or "gravityZ" or PhysicsScene.Speed)
                throw new InvalidDataException("Este campo pertence à cena.");
            if (parent != Collider && parent != Agent && parent != Joint) throw new InvalidDataException("Componente fora da seleção.");
        }
        ValidateDynamics(parent, key, value);
        if (parent == Collider) PhysicsRotation.Validate(key, value, Flat);
        if (key is "continuous" or "speculative" && value.GetValueKind() is not (JsonValueKind.True or JsonValueKind.False))
            throw new InvalidDataException("A detecção contínua deve estar ligada ou desligada.");
        if (key is "frictionCombine" or "bounceCombine" && value.ToString() is not ("default" or "average" or "minimum" or "multiply" or "maximum" or "mean"))
            throw new InvalidDataException("Regra de combinação desconhecida.");
        if (key == "target" && value.ToString() != "" &&
            (value.ToString() == Selected || Scene.Item("entities", value.ToString()) == null))
            throw new InvalidDataException("Selecione outro objeto da cena como alvo.");
        if (key is "type" && value.ToString() is not ("static" or "kinematic" or "dynamic"))
            throw new InvalidDataException("Tipo de corpo desconhecido.");
        if (key == "capsuleAxis" && (value.ToString() is not ("x" or "y" or "z") || Flat && value.ToString() == "z"))
            throw new InvalidDataException("Eixo incompatível com a dimensão da cena.");
        if (key == "shape" && value.ToString() is not ("box" or "sphere" or "capsule"))
            throw new InvalidDataException("Forma desconhecida.");
        if (key is "layer" or "mask" or "mass" or "bounce" or "grid" or "range" or "stop" or "velocity" or "size" or "offset" or "speed" or "gravity"
            or "solverIterations" or "solverVelocityIterations")
        {
            static double Read(JsonNode? value) => double.TryParse(value?.ToString(), NumberStyles.Float,
                CultureInfo.InvariantCulture, out double n) ? n : double.NaN;
            double n = value is JsonArray ? 0 : Read(value);
            bool valid = key switch
            {
                "layer" or "mask" => n is >= 1 and <= 65535 && n == Math.Truncate(n),
                "solverIterations" => !Flat && n is >= 0 and <= 32 && n == Math.Truncate(n),
                "solverVelocityIterations" => !Flat && n is >= 1 and <= 32 && n == Math.Truncate(n),
                "mass" => n is >= .001 and <= 100000,
                "bounce" => n is >= 0 and <= 1,
                "grid" => n is >= .1 and <= 50,
                "velocity" or "size" or "offset" => value is JsonArray { Count: 3 } vector && vector.All(v => Math.Abs(Read(v)) <= 1e6),
                _ => Math.Abs(n) <= 1e6
            };
            if (!valid) throw new InvalidDataException(key is "layer" or "mask" ?
                "Mantenha ao menos um bit ativo em cada coluna." : "Valor fora do intervalo permitido.");
        }
        if (JsonNode.DeepEquals(parent[key], value)) return;
        // Mudar o referencial não desloca a âncora já posicionada na cena.
        JsonArray? anchor = null;
        if (parent == Joint && key is "kind" or "target")
        {
            var before = parent.S("kind") == "hinge";
            var after = key == "kind" ? value.ToString() == "hinge" : before;
            var id = key == "target" ? value.ToString() : parent.S("target");
            if (before || after)
            {
                var world = AnchorPoint(Scene, parent);
                if (after) anchor = AnchorVector(AnchorLocal(world, id));
                else if (Scene.Item("entities", id) is JsonObject obj)
                    anchor = AnchorVector(world - PhysicsBounds.Read(obj, Flat).Center);
                if (anchor != null) ValidateDynamics(parent, "anchor", anchor);
            }
        }
        Remember(merge ? (parent == Scene ? "world" : parent == Collider ? "body" : parent == Joint ? "joint" : "agent") + key : "");
        parent[key] = value.DeepClone();
        if (anchor != null) parent["anchor"] = anchor;
    }
    public void Axis(string key, int axis, double value)
    {
        if ((key is "anchor" or "axis" or "pivot" ? Joint : Collider) is not { } body) return;
        if (key is "angularVelocity" or "inertiaTensor" or "centerOfMass" or "inertiaTensorRotation")
        {
            if ((uint)axis > 2 || Flat && (key == "centerOfMass" ? axis == 2 : axis != 2))
                throw new InvalidDataException("Eixo incompatível com a dimensão da cena.");
            if (key == "inertiaTensorRotation" && (Flat || body["inertiaTensor"] == null))
                throw new InvalidDataException("A orientação dos eixos exige inércia manual em 3D.");
            Set(body, key, PhysicsRotation.WithAxis(body, key, axis, value, Flat), true);
            return;
        }
        var vector = body[key] is JsonArray saved ? saved.DeepClone().AsArray() :
            new JsonArray(0, 0, key == "axis" ? 1 : 0);
        vector[axis] = value;
        Set(body, key, vector, true);
    }
    public void Toggle(string key, int bit)
    {
        if (Collider is not { } body || key is not ("layer" or "mask") || (uint)bit > 15) return;
        Set(body, key, (int)body.N(key) ^ 1 << bit);
    }

    public void Drag(int handle, Vector3 startOffset, Vector3 startHalf, Vector3 delta, bool top)
    {
        if (Collider is not { } body || Target is not { } obj || obj.B("locked")) return;
        if (body["triangleMesh"] != null && handle is 1 or 2 or 4) return;
        var bounds = PhysicsBounds.Read(obj, Flat);
        delta[top ? 1 : 2] = 0;
        if (handle is 0 or 3)
        {
            if (handle == 3 && Joint == null) return;
            var movement = handle == 3
                ? Joint.S("kind") == "hinge" ? AnchorLocal(delta, Joint.S("target"), true) : delta
                : Vector3.Transform(delta, Quaternion.Conjugate(bounds.Turn));
            var v = startOffset + movement;
            Set(handle == 3 ? Joint! : body, handle == 3 ? "anchor" : "offset", new JsonArray(Math.Round(v.X, 4), Math.Round(v.Y, 4), Math.Round(v.Z, 4)), true);
            return;
        }
        int axis = PhysicsBounds.HandleAxis(handle, top);
        var direction = bounds.ProjectedAxis(axis, top);
        if (direction.LengthSquared() < .0025f) return;
        float move = Vector3.Dot(direction, delta) / direction.LengthSquared();
        var scale = Vector3.Abs(SceneData.Vec(obj["scale"], Vector3.One));
        var next = body.A("size").DeepClone().AsArray();
        double diameter = 2 * Math.Max(.001, startHalf[axis] + move);
        int capsule = PhysicsBounds.AxisOf(body, Flat);
        for (int k = 0; k < (Flat ? 2 : 3); ++k)
        {
            if (capsule >= 0 ? (k == capsule) != (axis == capsule) : body.S("shape") != "sphere" && k != axis) continue;
            if (scale[k] < 1e-8) throw new InvalidDataException("Use uma escala diferente de zero para redimensionar o colisor.");
            next[k] = Math.Round(diameter / scale[k], 5);
        }
        Set(body, "size", next, true);
    }
}
