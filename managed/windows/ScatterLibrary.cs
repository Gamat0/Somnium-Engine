// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Somnium.Windows;

internal sealed record ScatterTarget(string Id, string Name, string Shape);
internal sealed record ScatterSource(string Id, string Name, JsonObject Mesh, int Layer, Vector3 PresetScale)
{
    public string Shape => Mesh.S("shape");
    public string Kind => Shape switch
    {
        "model" => "Modelo GLB",
        "crystal" => "Cristal",
        "box" => "Cubo",
        "sphere" => "Esfera",
        "plane" => "Plano",
        "torus" => "Toro",
        "cylinder" => "Cilindro",
        "cone" => "Cone",
        "capsule" => "Cápsula",
        "circle" => "Disco",
        _ => "Malha"
    };
    public string Label => Id.Length > 0 ? Name + "   ·   " + Kind : "Forma   ·   " + Name;

    public ScatterTemplate Prepare(ScatterWorld world)
    {
        if (Id == "")
        {
            var shape = Geometry.Shape(Shape);
            var box = ScatterBounds.Empty;
            foreach (var v in shape.Vertices) box = box.Include(v.Position * PresetScale);
            return new(this, Quaternion.Identity, PresetScale, box.Low.Y, box);
        }
        var (basis, bottom) = world.Template(Id);
        if (!Matrix4x4.Decompose(basis, out var scale, out var rotation, out var origin))
            throw new InvalidDataException("A hierarquia distorce a escala da origem. Escolha um objeto sem cisalhamento.");
        var bounds = world.Bounds(Id);
        return new(this, rotation, scale, bottom, new(bounds.Low - origin, bounds.High - origin));
    }
}

internal sealed class ScatterLibrary
{
    public readonly ScatterTarget[] Targets;
    public readonly ScatterSource[] Sources;
    public readonly HashSet<string> Originals = [];
    public readonly HashSet<string> Hidden;
    public readonly int Mask;
    public readonly int DefaultTarget, DefaultSource;

    public ScatterLibrary(JsonObject project, JsonObject scene, JsonObject catalog, string selected,
        IEnumerable<string>? hidden, int mask)
    {
        Hidden = hidden?.ToHashSet() ?? [];
        Mask = mask;
        var entities = scene.Objects("entities").ToDictionary(e => e.S("id"));
        var assets = project.Objects("assets").ToDictionary(e => e.S("id"));
        Dictionary<string, bool> models = [];
        bool Visible(JsonObject e)
        {
            for (int depth = 0; ; ++depth)
            {
                if (depth > 64 || !e.B("active", true) || Hidden.Contains(e.S("id"))) return false;
                if (!entities.TryGetValue(e.S("parent"), out var parent)) return true;
                e = parent;
            }
        }

        bool Static(string id)
        {
            if (models.TryGetValue(id, out bool cached)) return cached;
            if (!assets.TryGetValue(id, out var asset) || asset.S("kind") != "model") return false;
            try
            {
                var glb = SceneData.Decode(asset.S("data"));
                if (glb.Length < 28) return false;
                int length = ReadInt32LittleEndian(glb.AsSpan(12));
                if (JsonNode.Parse(glb.AsSpan(20, length)) is not JsonObject doc) return models[id] = false;
                return models[id] = doc.A("animations").Count == 0 && doc.A("skins").Count == 0 &&
                    !doc.Objects("meshes").SelectMany(m => m.Objects("primitives")).Any(p => p.A("targets").Count != 0);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or InvalidDataException or
                FormatException or InvalidCastException or JsonException)
            { return models[id] = false; }
        }

        var targets = new List<ScatterTarget> { new("", "Todas as superfícies", "") };
        var sources = new List<ScatterSource>();
        int preferred = -1, terrain = -1;
        float greatest = 0;
        foreach (var (id, item) in entities)
        {
            int layer = Math.Clamp((int)item.N("renderLayer"), 0, 15);
            if (item["mesh"] is not JsonObject mesh || (mask & (1 << layer)) == 0 || !Visible(item) ||
                mesh.N("opacity", 1) <= 0) continue;
            string shape = mesh.S("shape"), name = item.S("name");
            if (shape is "" or "sprite" or "text" || shape == "model" && !Static(mesh.S("asset"))) continue;
            if (shape == "terrain" && (terrain < 0 || id == selected)) terrain = targets.Count;
            var scale = Abs(SceneData.Vec(item["scale"], One));
            float reach = Math.Max(scale.X * scale.Z, Math.Max(scale.X * scale.Y, scale.Y * scale.Z));
            if (reach > greatest) { preferred = targets.Count; greatest = reach; }
            targets.Add(new(id, name, shape));
            Originals.Add(id);
            if (shape != "terrain") sources.Add(new(id, name, mesh, layer, One));
        }
        if (Originals.Count == 0)
            throw new InvalidDataException("Adicione um terreno ou uma malha 3D estática visível na cena antes de pintar.");
        Targets = targets.ToArray();
        DefaultTarget = terrain >= 0 ? terrain : Math.Max(0, preferred);
        string targetId = Targets[DefaultTarget].Id;
        int source = sources.FindIndex(s => s.Id == selected && s.Id != targetId);
        if (source < 0) source = sources.FindIndex(s => s.Id != targetId);

        // Mesmo uma cena que começa só com um terreno tem exemplos de
        // pincéis. São malhas normais da engine, sem novos tipos de recurso.
        int defaultLayer = (int)entities[targets[1].Id].N("renderLayer");
        void Preset(string shape, string name, string tint, Vector3 scale)
        {
            var mesh = catalog["defaults"]!["mesh"]!.DeepClone().AsObject();
            mesh["shape"] = shape;
            mesh["color"] = tint;
            sources.Add(new("", name, mesh, defaultLayer, scale));
        }
        DefaultSource = source < 0 ? sources.Count : source;
        Preset("sphere", "Seixo", "#91877c", new(.64f, .34f, .52f));
        Preset("crystal", "Quartzo", "#70cedc", new(.48f, 1.26f, .44f));
        Preset("sphere", "Arbusto", "#69a65f", new(.95f, .78f, 1.12f));
        Sources = sources.ToArray();
    }
}

internal readonly record struct ScatterPose(Vector3 Position, Vector3 Rotation, Vector3 Scale, Matrix4x4 Variation);
internal sealed record ScatterTemplate(ScatterSource Source, Quaternion Rotation, Vector3 Scale, float Bottom, ScatterBounds Extent)
{
    static Vector3 Euler(Matrix4x4 transform)
    {
        // Transform usa a ordem YXZ. Perto dos polos resolvemos o giro
        // residual pelo vetor direito em vez de dividir por cos(pitch).
        var forward = new Vector3(transform.M31, transform.M32, transform.M33);
        var right = new Vector3(transform.M11, transform.M12, transform.M13);
        float yaw = MathF.Atan2(forward.X, forward.Z);
        float pitch = -MathF.Atan2(forward.Y, MathF.Sqrt(forward.X * forward.X + forward.Z * forward.Z));
        var start = Quaternion.CreateFromYawPitchRoll(yaw, pitch, 0);
        float roll = MathF.Atan2(Dot(right, Transform(UnitY, start)), Dot(right, Transform(UnitX, start)));
        return new Vector3(pitch, yaw, roll) * (180 / MathF.PI);
    }

    public ScatterPose Pose(ScatterHit hit, ScatterBrush brush, float size, float degrees)
    {
        var up = brush.Align ? hit.Normal : UnitY;
        var axis = Cross(UnitY, up);
        float length = axis.Length();
        var slope = length > 1e-6f ? Matrix4x4.CreateFromAxisAngle(axis / length, MathF.Atan2(length, up.Y))
            : up.Y < 0 ? Matrix4x4.CreateRotationX(MathF.PI) : Matrix4x4.Identity;
        var variation = Matrix4x4.CreateRotationY(degrees * (MathF.PI / 180)) * slope;
        var rotation = Matrix4x4.CreateFromQuaternion(Rotation) * variation;
        var baseOffset = brush.Ground ? -Bottom * size : 0;
        var position = hit.Point + up * (baseOffset + brush.Height);
        return new(position, Euler(rotation), Scale * size, Matrix4x4.CreateScale(size) * variation);
    }
}
