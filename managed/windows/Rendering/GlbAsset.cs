// SPDX-License-Identifier: MIT
using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json.Nodes;
using static Somnium.Windows.SceneData;

namespace Somnium.Windows;

public sealed partial class SceneRenderer
{
    void Model(Node node, JsonObject file, string clip, bool cast, double time)
        => ModelData(file).Draw(this, node, clip, cast, (float)time);

    GlbAsset ModelData(JsonObject file)
    {
        string id = "model:" + Text(file["id"]);
        if (!models.TryGetValue(id, out var model) || !ReferenceEquals(assetSources[id], file["data"]))
        {
            model = GlbAsset.Load(this, Decode(Text(file["data"])));
            models[id] = model;
            assetSources[id] = file["data"];
        }
        return model;
    }

    internal readonly record struct ModelClip(string Name, string Key, float Seconds);
    internal IReadOnlyList<ModelClip> ModelClips(JsonObject file) => ModelData(file).Catalog;

    // Subconjunto glTF 2 binário. Os buffers e imagens pertencem ao GLB.
    // As instâncias compartilham as malhas e amostram o clipe separadamente.
    sealed partial class GlbAsset
    {
        readonly record struct Pose(Vector3 T, Quaternion R, Vector3 S)
        {
            public Matrix4x4 Local => Matrix4x4.CreateScale(S) * Matrix4x4.CreateFromQuaternion(R) *
                                      Matrix4x4.CreateTranslation(T);
        }
        sealed record Part(int Index, int Parent, Matrix4x4? Matrix, Primitive[] Primitives,
            Skin? Skin, float[] Weights, int DynamicSlot);
        readonly List<Part> parts = [];
        readonly List<Clip> clips = [];
        ModelClip[]? catalog;
        public IReadOnlyList<ModelClip> Catalog
        {
            get
            {
                if (catalog != null) return catalog;
                var names = clips.GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.Count());
                return catalog = clips.Select((clip, i) => new ModelClip(
                    string.IsNullOrEmpty(clip.Name) ? $"Clipe {i + 1}" : clip.Name,
                    clip.Name.Length is > 0 and <= 256 && !clip.Name.StartsWith('#') && names[clip.Name] == 1
                        ? clip.Name : $"#{i}",
                    clip.Duration)).ToArray();
            }
        }
        readonly Dictionary<int, Skin> skins = [];
        readonly Dictionary<string, DeformedMesh?[]> instances = new(StringComparer.Ordinal);
        readonly Pose[] defaults, poses;
        Pose[]? previous;
        float[][]? oldWeights;
        readonly Matrix4x4[] world;
        readonly float[][] morphWeights;
        readonly int slots;

        static InvalidDataException Invalid() => new("Dados inválidos no modelo GLB.");
        static int Int(JsonNode? n, int fallback = -1) =>
            n is JsonValue v && v.TryGetValue<int>(out int i) ? i : fallback;
        static JsonObject Entry(JsonNode? list, int i) =>
            list is JsonArray a && (uint)i < a.Count && a[i] is JsonObject item ? item : throw Invalid();
        static Quaternion Rotation(Vector4 q) =>
            q.LengthSquared() > 1e-10f ? Quaternion.Normalize(new(q.X, q.Y, q.Z, q.W)) : Quaternion.Identity;

        public static GlbAsset Load(SceneRenderer? renderer, byte[] bytes)
        {
            uint Header(int i) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i, 4));
            if (bytes.Length < 28 || Header(0) != 0x46546c67 || Header(4) != 2 ||
                Header(8) != bytes.Length || Header(16) != 0x4e4f534a || Header(12) > bytes.Length - 28)
                throw Invalid();
            int jsonSize = (int)Header(12);
            int start = 28 + jsonSize;
            if (Header(start - 4) != 0x004e4942 || Header(start - 8) > bytes.Length - start) throw Invalid();
            var doc = JsonNode.Parse(bytes.AsSpan(20, jsonSize))?.AsObject() ?? throw Invalid();
            return new(renderer, doc, bytes.AsMemory(start, (int)Header(start - 8)));
        }

        GlbAsset(SceneRenderer? renderer, JsonObject doc, ReadOnlyMemory<byte> bin)
        {
            var buffers = new Buffers(doc, bin);
            int vertexBudget = 8_000_000, indexBudget = 24_000_000;
            Dictionary<(int, bool), int> images = [];
            int Texture(int index, bool linearData = false)
            {
                // A leitura para colisão não precisa de texturas nem dispositivo gráfico.
                if (renderer == null || index < 0) return 0;
                int source = Int(Entry(doc["textures"], index)["source"]);
                if (images.TryGetValue((source, linearData), out var id)) return id;
                var image = Entry(doc["images"], source);
                byte[] imageBytes = image["uri"] != null ? Decode(Text(image["uri"])) : buffers.View(Int(image["bufferView"])).ToArray();
                return images[(source, linearData)] = renderer.UploadImage(imageBytes, linearData: linearData);
            }

            Primitive ReadPrimitive(JsonNode? source)
            {
                if (source is not JsonObject p || Int(p["mode"], 4) != 4)
                    throw new NotSupportedException("O renderizador GLB requer malhas de triângulos.");
                var attr = p["attributes"]?.AsObject() ?? throw Invalid();
                var positions = buffers.Values(attr["POSITION"]);
                int count = positions.Count;
                Accessor? Attribute(string key, int components, bool allowAlpha = false)
                {
                    if (attr[key] == null) return null;
                    var values = buffers.Values(attr[key]);
                    if (values.Count != count || values.Channels != components && !(allowAlpha && values.Channels == 4))
                        throw Invalid();
                    return values;
                }
                var normals = Attribute("NORMAL", 3);
                var uv = Attribute("TEXCOORD_0", 2);
                var color = Attribute("COLOR_0", 3, true);
                var faces = p["indices"] == null ? null : buffers.Values(p["indices"]);
                int faceCount = faces?.Count ?? count;
                if (positions.Channels != 3 || count > 2_000_000 || faceCount % 3 != 0 ||
                    (vertexBudget -= count) < 0 || (indexBudget -= faceCount) < 0 ||
                    faces != null && (faces.Channels != 1 || faces.Normalized || faces.Component is not (5121 or 5123 or 5125)))
                    throw Invalid();
                var vertices = new Vertex[count];
                var indices = new int[faceCount];
                var computed = normals == null ? new Vector3[count] : null;
                for (int i = 0; i < indices.Length; ++i)
                {
                    int k = faces == null ? i : (int)faces[i].X;
                    if ((uint)k >= count) throw Invalid();
                    indices[i] = k;
                    if (computed != null && i % 3 == 2)
                    {
                        int a = indices[i - 2], b = indices[i - 1];
                        Vector3 face = Vector3.Cross(positions.V3(b) - positions.V3(a), positions.V3(k) - positions.V3(a));
                        computed[a] += face;
                        computed[b] += face;
                        computed[k] += face;
                    }
                }
                for (int i = 0; i < count; ++i)
                {
                    Vector3 normal = Unit(normals?.V3(i) ?? computed![i]);
                    var tex = uv?[i] ?? Vector4.Zero;
                    vertices[i] = new(positions.V3(i), normal, new(tex.X, tex.Y), color?[i] ?? Vector4.One);
                }
                var material = p["material"] == null ? null : Entry(doc["materials"], Int(p["material"]));
                var pbr = material?["pbrMetallicRoughness"];
                var alpha = Text(material?["alphaMode"]);
                var draw = new DrawData(0, Matrix4x4.Identity)
                {
                    Texture = Texture(Int(pbr?["baseColorTexture"]?["index"])),
                    Color = Vec4(pbr?["baseColorFactor"], Vector4.One),
                    EmissionMetal = new(Vec(material?["emissiveFactor"]), Number(pbr?["metallicFactor"], 1)),
                    Surface = new(Number(pbr?["roughnessFactor"], 1), alpha == "MASK" ? Number(material?["alphaCutoff"], .5f) : 0, 0, 0),
                    Flags = DrawFlags.Wrap,
                };
                int Detail(JsonNode? info, bool linear = true) => info == null || uv == null || Int(info["texCoord"], 0) != 0
                    ? 0 : Texture(Int(info["index"]), linear);
                draw.SetMaps(Detail(material?["normalTexture"]), Detail(pbr?["metallicRoughnessTexture"]),
                    Detail(material?["occlusionTexture"]), Detail(material?["emissiveTexture"], false),
                    Number(material?["normalTexture"]?["scale"], 1), Number(material?["occlusionTexture"]?["strength"], 1));
                if (alpha == "BLEND") draw.Flags |= DrawFlags.Alpha;
                if (material?["extensions"]?["KHR_materials_unlit"] != null) draw.Flags |= DrawFlags.Unlit;
                var binding = Binding.Read(attr, buffers, count);
                var morphs = Morph.Read(p["targets"], buffers, count);
                return new Primitive(new Geometry(vertices, indices), draw, binding, morphs, normals == null,
                    Flag(material?["doubleSided"]));
            }

            int size = doc["nodes"]?.AsArray().Count ?? throw Invalid();
            if (size > 262144) throw Invalid();
            defaults = new Pose[size];
            poses = new Pose[size];
            world = new Matrix4x4[size];
            morphWeights = new float[size][];
            HashSet<int> visited = [];
            Dictionary<int, Primitive[]> meshes = [];
            int dynamicCount = 0;
            long movingVertices = 0;
            void Visit(int i, int parent, int depth)
            {
                if (depth > 128 || !visited.Add(i)) throw Invalid();
                var item = Entry(doc["nodes"], i);
                defaults[i] = new(Vec(item["translation"]), Rotation(Vec4(item["rotation"], Vector4.UnitW)),
                    Vec(item["scale"], Vector3.One));
                Matrix4x4? matrix = null;
                if (item["matrix"] is JsonArray { Count: 16 } m)
                {
                    float F(int k) => Number(m[k]);
                    matrix = new Matrix4x4(F(0), F(1), F(2), F(3), F(4), F(5), F(6), F(7),
                                          F(8), F(9), F(10), F(11), F(12), F(13), F(14), F(15));
                }
                int mesh = Int(item["mesh"]);
                Primitive[] geometry = [];
                float[] rest = [];
                Skin? skin = null;
                int slot = -1;
                if (mesh >= 0)
                {
                    var source = Entry(doc["meshes"], mesh);
                    if (!meshes.TryGetValue(mesh, out var primitives))
                    {
                        var array = source["primitives"]?.AsArray() ?? throw Invalid();
                        if (array.Count == 0) throw Invalid();
                        meshes[mesh] = primitives = array.Select(ReadPrimitive).ToArray();
                    }
                    geometry = primitives;
                    int count = primitives[0].Targets.Length;
                    if (geometry.Any(p => p.Targets.Length != count)) throw Invalid();
                    rest = new float[count];
                    if ((item["weights"] ?? source["weights"]) is JsonArray weights)
                    {
                        if (weights.Count != count) throw Invalid();
                        for (int k = 0; k < count; k++) rest[k] = Number(weights[k]);
                    }
                    if (item["skin"] != null)
                    {
                        int id = Int(item["skin"]);
                        if (!skins.TryGetValue(id, out skin))
                            skins[id] = skin = Skin.Read(Entry(doc["skins"], id), buffers);
                        foreach (var primitive in geometry)
                            if (primitive.Binding == null || primitive.Binding.HighestJoint >= skin.Joints.Length)
                                throw Invalid();
                    }
                    if (skin != null || count > 0)
                    {
                        slot = dynamicCount;
                        dynamicCount += geometry.Length;
                        foreach (var primitive in geometry) movingVertices += primitive.Geometry.Vertices.Length;
                        if (movingVertices > 8_000_000) throw Invalid();
                    }
                }
                morphWeights[i] = new float[rest.Length];
                parts.Add(new(i, parent, matrix, geometry, skin, rest, slot));
                if (item["children"] is JsonArray children)
                    foreach (var child in children) Visit(Int(child), i, depth + 1);
            }
            var scene = Entry(doc["scenes"], Int(doc["scene"], 0));
            foreach (var root in scene["nodes"]?.AsArray() ?? throw Invalid()) Visit(Int(root), -1, 0);
            foreach (var skin in skins.Values)
                if (skin.Joints.Any(id => !visited.Contains(id))) throw Invalid();
            slots = dynamicCount;
            ReadClips(doc, buffers, visited);
        }

        DeformedMesh?[] Instance(SceneRenderer renderer, string id)
        {
            if (slots == 0) return [];
            if (instances.TryGetValue(id, out var existing)) return existing;
            // Aproveita os buffers de uma entidade que já deixou a cena.
            string? free = instances.Keys.FirstOrDefault(key => !renderer.byId.ContainsKey(key));
            if (free != null && instances.Remove(free, out var recycled)) return instances[id] = recycled;
            return instances[id] = new DeformedMesh?[slots];
        }

        void Sample(Clip? animation, float time, Pose[] target, float[][] weights)
        {
            defaults.CopyTo(target, 0);
            foreach (var part in parts) part.Weights.CopyTo(weights[part.Index], 0);
            if (animation != null)
            {
                float sample = animation.Duration > 0 ? time % animation.Duration : 0;
                if (sample < 0) sample += animation.Duration;
                foreach (var track in animation.Tracks) track.Sample(target, weights, sample);
            }
        }

        void PoseAt(JsonObject? motion, string clip, float time)
        {
            int index = Int(motion?["index"]);
            if (index < 0 && clip.StartsWith('#') && int.TryParse(clip.AsSpan(1), out int named)
                && (uint)named < clips.Count && clip == $"#{named}") index = named;
            var animation = (uint)index < clips.Count ? clips[index] : clips.Find(c => c.Name == clip) ?? clips.FirstOrDefault();
            Sample(animation, time - Number(motion?["origin"]), poses, morphWeights);
            int source = Int(motion?["previous"]);
            float duration = Number(motion?["duration"]), elapsed = time - Number(motion?["start"]);
            if ((uint)source < clips.Count && duration > 0 && elapsed < duration)
            {
                float amount = Math.Clamp(elapsed / duration, 0, 1);
                previous ??= new Pose[poses.Length];
                oldWeights ??= morphWeights.Select(w => new float[w?.Length ?? 0]).ToArray();
                Sample(clips[source], time - Number(motion?["previousOrigin"]), previous, oldWeights);
                foreach (var part in parts)
                {
                    int i = part.Index;
                    var a = previous[i];
                    var b = poses[i];
                    poses[i] = new(Vector3.Lerp(a.T, b.T, amount), Quaternion.Slerp(a.R, b.R, amount), Vector3.Lerp(a.S, b.S, amount));
                    for (int k = 0; k < morphWeights[i].Length; ++k)
                        morphWeights[i][k] = float.Lerp(oldWeights[i][k], morphWeights[i][k], amount);
                }
            }

            // Avalie primeiro todos os nós. A malha pode aparecer antes do
            // esqueleto ou estar em outro ramo da mesma hierarquia glTF.
            foreach (var part in parts)
                world[part.Index] = (part.Matrix ?? poses[part.Index].Local) *
                                    (part.Parent == -1 ? Matrix4x4.Identity : world[part.Parent]);
            foreach (var skin in skins.Values) skin.Update(world);
        }

        public void Draw(SceneRenderer renderer, Node node, string clip, bool cast, float time)
        {
            PoseAt(node.Entity["modelMotion"] as JsonObject, clip, time);
            var dynamicMeshes = Instance(renderer, node.Id);
            bool receive = Flag(node.Entity["mesh"]?["receive"], true);
            string cullFace = Text(node.Entity["mesh"]?["cullFace"]);
            foreach (var part in parts)
            {
                for (int i = 0; i < part.Primitives.Length; i++)
                {
                    var primitive = part.Primitives[i];
                    var draw = primitive.Draw;
                    if (part.DynamicSlot >= 0)
                    {
                        var output = dynamicMeshes[part.DynamicSlot + i] ??= new DeformedMesh();
                        draw.Mesh = output.Update(renderer, primitive, part.Skin, morphWeights[part.Index], world[part.Index]);
                    }
                    else if (draw.Mesh == 0)
                        primitive.Draw.Mesh = draw.Mesh = renderer.Upload(primitive.Geometry);
                    // A paleta já leva vértices da pose de ligação ao espaço do
                    // modelo. Não aplique uma segunda vez o nó da malha.
                    draw.World = part.Skin == null ? world[part.Index] * node.World : node.World;
                    draw.Flags |= SurfaceCulling(cullFace, primitive.DoubleSided);
                    if (cast) draw.Flags |= DrawFlags.CastShadow;
                    if (!receive) draw.Flags |= DrawFlags.NoReceive;
                    renderer.Submit(node, draw);
                }
            }
        }
    }
}
