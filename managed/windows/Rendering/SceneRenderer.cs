// SPDX-License-Identifier: MIT
using System.Drawing;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using static Somnium.Windows.SceneData;

namespace Somnium.Windows;

/// <summary>Compõe uma cena .somnium diretamente no HWND da área de desenho.</summary>
public sealed partial class SceneRenderer : IDisposable
{
    readonly GraphicsDevice gpu;
    readonly Dictionary<string, JsonObject> assets = new(StringComparer.Ordinal);
    readonly Dictionary<string, int> shapes = new(StringComparer.Ordinal);
    readonly Dictionary<int, Geometry> geometries = [];
    readonly Dictionary<string, TextureEntry> textures = new(StringComparer.Ordinal);
    readonly Dictionary<string, JsonNode?> assetSources = new(StringComparer.Ordinal);
    readonly Dictionary<string, JsonNode?> failedAssets = new(StringComparer.Ordinal);
    readonly Dictionary<string, Node> byId = new(StringComparer.Ordinal);
    readonly List<Node> nodes = [];
    readonly List<ColorVolume.Layer> frameVolumes = new(16);
    readonly List<LocalLight> localSources = [];
    readonly List<string> localSourceIds = [];
    readonly string?[] shadowSourceIds = new string?[3];
    public bool HasShadowSourceQuery => gpu.HasShadowSourceQuery;
    /// <summary>Câmera base. 0 e 1 são holofotes, 2 é a pontual. Uma vaga vazia retorna a cadeia vazia.</summary>
    public string ShadowSourceId(int slot) => (uint)slot < shadowSourceIds.Length ? shadowSourceIds[slot] ?? "" : "";
    readonly Dictionary<int, Vector3> spriteLights = [];
    readonly HashSet<int> distinctSpriteLayers = [];
    Vector3 allSpriteLayers;
    bool needsLightGrid;
    public int LocalLightCount => localSources.Count;
    public int LightCells { get; private set; }
    public int RenderedCameras { get; private set; }
    readonly List<Node> overlayCameras = new(8);
    bool overlayPass;
    readonly List<DrawData> draws = [];
    readonly List<(float Depth, int Order, string Id, DrawData Draw)> transparent = [];
    readonly List<(string Id, DrawData Draw)> pickable = [];
    readonly Dictionary<string, GlbAsset> models = new(StringComparer.Ordinal);
    readonly Dictionary<string, string> tileVersions = new(StringComparer.Ordinal);
    readonly Dictionary<(int Count, float Spread), int> emitters = [];
    int nextMesh, nextTexture = 1;
    Bitmap? previousOverlay;
    Bitmap? previousPointer;
    int pointerTexture;
    internal (Bitmap Image, Point Origin)? SoftwarePointer { get; set; }
    bool orthographic;
    float pointSize, pointLimit;
    Matrix4x4 viewProjection, inverseViewProjection, view;
    bool disposed;

    public SceneRenderer(nint hwnd, int width, int height, string shaderDirectory, bool warp = false)
    {
        shaderHome = Path.GetFullPath(shaderDirectory);
        gpu = new(hwnd, width, height, shaderDirectory, warp);
    }

    public string Adapter => gpu.Adapter;
    public event Action<string>? Warning;
    public int Width => gpu.Width;
    public int Height => gpu.Height;
    public bool VSync { get; set; }
    public string? SelectedId { get; set; }
    public IReadOnlySet<string>? Selection { get; set; }
    public bool ShowGrid { get; set; }
    public bool? GridXY { get; set; }
    public bool Lighting { get; set; } = true;
    public bool ShowSky { get; set; } = true;
    public string SunId { get; private set; } = "";
    public bool ShowEffects { get; set; } = true;
    public int GridScale { get; set; } = 1;
    public HashSet<string> Hidden { get; } = [];
    public int? LayerMaskOverride { get; set; }
    public int RenderMask { get; private set; } = 65535;
    bool VisibleLayer(Node n) => RenderMask == 65535 || (RenderMask & (1 << Math.Clamp((int)Number(n.Entity["renderLayer"]), 0, 15))) != 0;
    Vector2 projectionScale;
    public int DrawCount { get; private set; }
    public bool Instancing { get; set; } = true;
    public bool FrustumCulling { get; set; } = true;
    public int Culled { get; private set; }
    public int ColorBatches { get; private set; }
    public int ShadowBatches { get; private set; }
    public double GpuMilliseconds => gpu.GpuMilliseconds;
    public int TriangleCount { get; private set; }
    public void Resize(int width, int height) => gpu.Resize(width, height);
    public Bitmap Capture() => gpu.Capture();

    public void ClearResources()
    {
        SetBodyMotion(null, 0);
        gpu.Clear();
        ResetPrograms();
        assets.Clear();
        shapes.Clear();
        geometries.Clear();
        textures.Clear();
        assetSources.Clear();
        failedAssets.Clear();
        models.Clear();
        byId.Clear();
        nodes.Clear();
        frameVolumes.Clear();
        ResetSpriteLights();
        overlayCameras.Clear();
        LightCells = RenderedCameras = 0;
        localSources.Clear(); localSourceIds.Clear(); Array.Clear(shadowSourceIds); SunId = "";
        levels.Clear(); HiddenByDetail = 0; hasLod = false;
        tileVersions.Clear();
        emitters.Clear();
        pickable.Clear();
        transparent.Clear();
        draws.Clear();
        drawIds.Clear(); operations.Clear(); DrawCount = 0;
        nextMesh = 0;
        nextTexture = 1;
        previousOverlay = null;
        previousPointer = null;
        pointerTexture = 0;
        SoftwarePointer = null;
        TriangleCount = 0;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        gpu.Dispose();
    }

    // A ordem da lista não impõe que os pais apareçam antes dos filhos.
    sealed class Node
    {
        public required string Id;
        public required JsonObject Entity;
        public Matrix4x4 World;
        public bool Active;
        public bool Selected;
        public byte State;
        public bool DetailResolved;
        public bool DetailVisible;
        public string ParentId = "";
        public Vector3 Offset;
        public bool Linked;
    }

    void Resolve(Node n, int depth = 0)
    {
        if (n.State == 2) return;
        if (n.State == 1 || depth > 64) throw new InvalidDataException("Ciclo ou excesso de níveis na hierarquia.");
        n.State = 1;
        n.World = bodyIntervals.TryGetValue(n.Id, out var interval)
            ? interval.Sample(Vec(n.Entity["scale"], Vector3.One), bodyFraction) : Transform(n.Entity);
        n.Active = Flag(n.Entity["active"], true) && !Hidden.Contains(n.Id);
        n.Selected = !n.Linked && (n.Id == SelectedId || Selection?.Contains(n.Id) == true);
        if (byId.TryGetValue(n.ParentId, out Node? parent))
        {
            Resolve(parent, depth + 1);
            n.World *= parent.World;
            n.Active &= parent.Active;
            n.Selected |= parent.Selected;
        }
        else if (n.Linked) n.World.Translation += n.Offset;
        n.State = 2;
    }

    internal IReadOnlyDictionary<JsonObject, JsonObject>? TransformDrafts { get; set; }
    void ReadScene(JsonObject project, JsonObject scene)
    {
        if (scene["entities"] is not JsonArray entities) throw new InvalidDataException("A cena não contém objetos.");
        int index = 0;
        hasLod = false;
        byId.Clear();
        void Collect(JsonArray list, string prefix, Vector3 offset)
        {
            foreach (var item in list)
            {
                if (item is not JsonObject entity) continue;
                string id = prefix + Text(entity["id"]);
                if (index == nodes.Count) nodes.Add(new Node { Id = id, Entity = entity });
                var n = nodes[index++];
                n.Entity = TransformDrafts?.GetValueOrDefault(entity) ?? entity;
                n.Id = id;
                n.Linked = prefix.Length != 0;
                n.Offset = offset;
                string parent = Text(entity["parent"]);
                n.ParentId = parent.Length == 0 ? "" : prefix + parent;
                n.State = 0;
                n.DetailResolved = false;
                n.DetailVisible = true;
                hasLod |= entity["lodGroup"] != null;
                byId.Add(id, n);
            }
        }
        Collect(entities, "", Vector3.Zero);
        frameVolumes.Clear();
        ColorVolume.Collect(frameVolumes, scene, "", Vector3.Zero);
        // Prévia sem executar scripts. Em jogo o simulador já materializou os
        // vínculos, com IDs novos, e retirou o campo de composição do quadro.
        if (scene["additive"] is JsonArray linked && project["scenes"] is JsonArray sources)
            foreach (var entry in linked.OfType<JsonObject>())
            {
                var sceneId = Text(entry["scene"]);
                var part = sources.OfType<JsonObject>().FirstOrDefault(s => Text(s["id"]) == sceneId);
                if (part?["entities"] is not JsonArray list) continue;
                string prefix = "@" + sceneId + "/";
                var offset = Vec(entry["offset"]);
                Collect(list, prefix, offset);
                ColorVolume.Collect(frameVolumes, part, prefix, offset);
            }
        if (index < nodes.Count) nodes.RemoveRange(index, nodes.Count - index);
        foreach (var n in nodes) Resolve(n);
    }

    int volumeMask;
    bool fxaa;
    Vector3 volumeOrigin, clearColor;

    static bool CameraAvailable(Node n) =>
        n.Active && n.Entity["camera"] is JsonObject c && Flag(c["enabled"], true);
    static bool IsBase(Node n) => CameraAvailable(n) && Text(n.Entity["camera"]?["renderType"]) != "overlay";
    Node? MainCamera(JsonObject scene)
    {
        if (byId.TryGetValue(Text(scene["camera"]), out var camera) && IsBase(camera)) return camera;
        return nodes.Find(IsBase);
    }

    void CollectOverlays(Node? camera)
    {
        overlayCameras.Clear();
        if (camera?.Entity["camera"]?["cameraStack"] is not JsonArray stack) return;
        string prefix = camera.Linked ? camera.Id[..^Text(camera.Entity["id"]).Length] : "";
        foreach (var id in stack)
        {
            if (overlayCameras.Count == 8) break;
            if (byId.TryGetValue(prefix + Text(id), out var other) && CameraAvailable(other)
                && Text(other.Entity["camera"]?["renderType"]) == "overlay" && !overlayCameras.Contains(other))
                overlayCameras.Add(other);
        }
    }

    Quaternion NodeRotation(Node node) => bodyIntervals.TryGetValue(node.Id, out var interval)
        ? interval.Turn(bodyFraction) : SceneData.Rotation(node.Entity);

    Quaternion CameraRotation(Node camera)
    {
        var rotation = NodeRotation(camera);
        while (byId.TryGetValue(camera.ParentId, out var parent))
        {
            rotation = NodeRotation(parent) * rotation;
            camera = parent;
        }
        return Quaternion.Normalize(rotation);
    }

    // A luz viaja ao longo de -Z. Para iluminar e desenhar o sol usamos a direção
    // oposta, concatenando somente as rotações, mesmo sob um pai espelhado.
    internal Vector3 LightRay(string id) =>
        byId.TryGetValue(id, out var node) ? -DirectionToSun(node) : -Vector3.UnitZ;
    Vector3 DirectionToSun(Node source) => RotateLight(source, Vector3.UnitZ);
    Vector3 RotateLight(Node source, Vector3 direction)
    {
        for (Node? node = source; node != null; node = byId.GetValueOrDefault(node.ParentId))
            direction = Vector3.Transform(direction, NodeRotation(node));
        return Vector3.Normalize(direction);
    }

    // IDs de ordenação podem usar os 32 bits. A conversão por float perderia
    // os bits menos significativos de camadas vizinhas.
    static int? SpriteLayerId(JsonNode? value)
    {
        if (value is not JsonValue v) return null;
        if (v.TryGetValue<int>(out var i)) return i;
        if (v.TryGetValue<long>(out var n) && n is >= int.MinValue and <= int.MaxValue) return (int)n;
        if (v.TryGetValue<double>(out var d) && d is >= int.MinValue and <= int.MaxValue && d == Math.Truncate(d)) return (int)d;
        return null;
    }

    void AddSpriteLight(JsonObject light)
    {
        Vector3 irradiance = Rgb(light["color"], Vector3.One) * Math.Max(0, Number(light["power"]));
        if (light["spriteLayers"] == null) allSpriteLayers += irradiance;
        else if (light["spriteLayers"] is JsonArray layers)
        {
            distinctSpriteLayers.Clear();
            foreach (var entry in layers)
                if (SpriteLayerId(entry) is int id && distinctSpriteLayers.Add(id))
                    spriteLights[id] = spriteLights.GetValueOrDefault(id) + irradiance;
        }
    }

    FrameData BeginFrame(JsonObject project, JsonObject scene, JsonObject? cameraOverride, double time, Node? camera,
                         bool hdrp = false)
    {
        var settings = (cameraOverride ?? camera?.Entity)?["camera"];
        bool disabled = cameraOverride == null && camera == null && nodes.Exists(n => n.Entity["camera"] != null);
        RenderMask = disabled ? 0 : LayerMaskOverride ?? (int)Number(settings?["cullingMask"], 65535);
        var eye = cameraOverride != null ? Vec(cameraOverride["position"])
            : camera?.World.Translation ?? new Vector3(0, 0, 15);
        fxaa = Flag(settings?["postProcessing"], true) && Flag(settings?["fxaa"]);
        volumeMask = !disabled && Flag(settings?["postProcessing"], true) ? (int)Number(settings?["volumeMask"], 65535) : 0;
        string anchorId = Text(settings?["volumeAnchor"]);
        if (camera is { Linked: true } && anchorId != "") anchorId = camera.Id[..^Text(camera.Entity["id"]).Length] + anchorId;
        volumeOrigin = byId.TryGetValue(anchorId, out var anchor) ? anchor.World.Translation : eye;
        clearColor = Rgb(settings?["backgroundColor"], Rgb(scene["background"]));
        // A posição vem da matriz completa. A matriz com escala não uniforme
        // não admite, em geral, decomposição em TRS sem perder a orientação.
        var orientation = cameraOverride != null ? SceneData.Rotation(cameraOverride)
            : camera != null ? CameraRotation(camera) : Quaternion.Identity;
        view = Matrix4x4.CreateTranslation(-eye) * Matrix4x4.CreateFromQuaternion(Quaternion.Conjugate(orientation));
        float aspect = Width / (float)Height;
        float size = Math.Clamp(Number(settings?["size"], 10), .1f, 10000);
        float fov = Math.Clamp(Number(settings?["fov"], 50), 5, 165) * MathF.PI / 180;
        float fit = Number(cameraOverride?["fitAspect"]);
        if (fit > aspect) fov = Math.Min(165 * MathF.PI / 180, 2 * MathF.Atan(MathF.Tan(fov * .5f) * fit / aspect));
        orthographic = Text(settings?["projection"]) == "orthographic";
        float near = Math.Clamp(Number(settings?["nearClip"], .01f), .001f, 999999);
        float far = Math.Clamp(Number(settings?["farClip"], 5000), near + Math.Max(.001f, near * 1e-6f), 1e6f);
        var projection = orthographic ? Matrix4x4.CreateOrthographic(size * aspect, size, near, far)
                                      : Matrix4x4.CreatePerspectiveFieldOfView(fov, aspect, near, far);
        projectionScale = new(1 / projection.M11, 1 / projection.M22);
        ComputeLevels(eye, projection.M22);
        viewProjection = view * projection;
        Matrix4x4.Invert(viewProjection, out inverseViewProjection);
        pointSize = orthographic ? 560f / Height : MathF.Tan(fov * .5f);
        pointLimit = orthographic ? 64f * size / Height : float.MaxValue;

        var frame = new FrameData
        {
            ViewProjection = viewProjection,
            EyeTime = new(eye, (float)time),
            BackgroundFog = new(clearColor, Number(scene["fog"])),
        };
        Vector3 sky = Rgb(scene["ambient"], Vector3.One);
        Vector3 ground = Rgb(scene["ambientGround"], new(.64448f, .50289f, .7011f));
        float power = Number(scene["power"], 1);
        sky *= power;
        ground *= power;
        bool fromRotation = Text(scene["sky"]) == "skybox";
        string preferred = Text(scene["sun"]);
        bool foundSun = false;
        if (!overlayPass) SunId = "";
        int points = 0;
        localSources.Clear(); localSourceIds.Clear(); needsLightGrid = false;
        ResetSpriteLights();
        foreach (var n in nodes)
        {
            if (!n.Active || !n.DetailVisible || n.Entity["light"] is not JsonObject l || !Flag(l["enabled"], true)) continue;
            // A câmera filtra os receptores. As duas fontes 2D usam os IDs de ordenação.
            string type = Text(l["type"]);
            if (type is "global2d" or "spot2d")
            {
                if (Lighting && Shading is SceneShading.Shaded or SceneShading.ShadedWire)
                {
                    if (type == "global2d") AddSpriteLight(l);
                    else AddLocalSpriteLight(n, l);
                }
                continue;
            }
            if (!VisibleLayer(n)) continue;
            var rgb = Rgb(l["color"], Vector3.One);
            float intensity = Number(l["power"]);
            switch (type)
            {
                case "sun":
                    if (foundSun || (n.Id != preferred && frame.SunDirection != default && intensity <= frame.SunPower.W)) break;
                    foundSun = n.Id == preferred;
                    if (!overlayPass) SunId = n.Id;
                    Vector3 axis = fromRotation || foundSun || Flag(l["aimFromRotation"]) ? DirectionToSun(n) : n.World.Translation;
                    // O primeiro intervalo guarda a luz sob oclusão. O segundo
                    // desativa a filtragem. Zero preserva a sombra suave integral.
                    float sunStrength = Math.Clamp(Number(l["shadowStrength"], 1), 0, 1);
                    frame.SunDirection = new(axis.LengthSquared() > 1e-9f ? Vector3.Normalize(axis) : Vector3.UnitY,
                        (Flag(l["hardShadows"]) ? 2f : 0f) + (1f - sunStrength));
                    frame.SunPower = new(rgb, intensity);
                    frame.Shadow = sunStrength > 0 && intensity > 0 && rgb != Vector3.Zero && Flag(project["shadows"]) &&
                        Flag(settings?["renderShadows"], true) && Flag(l["shadows"]) ? new(0, 0, 0, 14) : default;
                    break;
                case "ambient":
                    sky += rgb * intensity;
                    ground += rgb * intensity;
                    break;
                default:
                    if (points >= 256 || intensity <= 0) break;
                    var light = new PointSource
                    {
                        PositionRange = new(n.World.Translation, Number(l["range"])),
                        ColorPower = new(rgb, intensity),
                    };
                    bool isSpot = type == "spot";
                    float angle = Math.Clamp(Number(l["spotAngle"], 120), 1, 178) * MathF.PI / 360;
                    float softness = isSpot ? Math.Clamp(Number(l["penumbra"]), 0, 1) : 0;
                    var spot = isSpot ? new Vector4(RotateLight(n, -Vector3.UnitZ), l["spotAngle"] == null ? .5f : MathF.Cos(angle)) : default;
                    float inner = softness > 0 ? MathF.Cos(angle * (1 - softness)) : 0;
                    // O semiângulo interno é menor que 90°. O sinal livre escolhe a curva.
                    if (softness > 0 && Flag(l["quadraticSpot"])) inner = -inner;
                    float shadowStrength = Lighting && Flag(project["shadows"]) &&
                        Flag(settings?["renderShadows"], true) && Flag(l["shadows"])
                        ? Math.Clamp(Number(l["shadowStrength"], 1), 0, 1) : 0;
                    bool hard = Flag(l["hardShadows"]);
                    float shadowMode = hard ? 1f : 0f;
                    if (hdrp && (isSpot || type == "point"))
                    {
                        float radius = Math.Clamp(Number(l["sourceRadius"], .025f), 0, 1000);
                        if (radius != .025f)
                        {
                            // W ainda distingue sombra rígida por >= .5. Leve o raio na própria fonte,
                            // inclusive para até quatro luzes, pois o caminho compacto não tem Cone.
                            float code = 3f + 1000f * radius;
                            shadowMode = hard ? code : -code;
                            needsLightGrid = true;
                        }
                    }
                    needsLightGrid |= softness > 0 || shadowStrength > 0;
                    localSourceIds.Add(n.Id);
                    localSources.Add(new LocalLight { Light = light, Direction = spot,
                        Cone = new(inner, shadowStrength, 0, shadowMode) });
                    switch (points++)
                    {
                        case 0: frame.Light0 = light; frame.Direction0 = spot; break;
                        case 1: frame.Light1 = light; frame.Direction1 = spot; break;
                        case 2: frame.Light2 = light; frame.Direction2 = spot; break;
                        case 3: frame.Light3 = light; frame.Direction3 = spot; break;
                    }
                    break;
            }
        }
        frame.SkyPower = new(sky, 1);
        frame.Ground = new(ground, 0);
        if (frame.BackgroundFog.W > 0)
        {
            if (scene["fogColor"] != null) frame.BackgroundFog = new(Rgb(scene["fogColor"]), frame.BackgroundFog.W);
            if (Text(scene["fogMode"]) == "exp") frame.Ground.W = -1;
            if (Text(scene["fogMode"]) == "linear")
            {
                var start = Number(scene["fogStart"]);
                frame.Ground.W = 1 + start;
                frame.BackgroundFog.W = Math.Max(start + .1f, Number(scene["fogEnd"], 300));
            }
        }
        return frame;
    }

    public void PrepareView(JsonObject project, JsonObject scene, JsonObject? cameraOverride) =>
        PrepareView(project, scene, cameraOverride, null);

    internal void PrepareView(JsonObject project, JsonObject scene, JsonObject? cameraOverride, Action<JsonObject>? onResolved)
    {
        ReadScene(project, scene);
        onResolved?.Invoke(scene);
        BeginFrame(project, scene, cameraOverride, 0, cameraOverride == null ? MainCamera(scene) : null);
    }

    internal (Vector3 Position, Quaternion Turn)? ResolvedPose(string id) =>
        byId.TryGetValue(id, out var node) ? (node.World.Translation, CameraRotation(node)) : null;

    internal Vector3? ResolvedPosition(string id) =>
        byId.TryGetValue(id, out var node) && node.Active ? node.World.Translation : null;

    public void Render(JsonObject project, JsonObject scene, double time, Bitmap? overlay = null,
                       JsonObject? cameraOverride = null, string? hiddenId = null)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        assets.Clear();
        if (project["assets"] is JsonArray files)
            foreach (var file in files)
                if (file is JsonObject obj) assets[Text(obj["id"])] = obj;
        ReadScene(project, scene);
        var primary = cameraOverride == null ? MainCamera(scene) : null;
        // A pilha inteira usa o perfil da Base, mesmo com uma lente própria ou sem pós-processamento.
        var profileSource = cameraOverride == null ? primary : MainCamera(scene);
        var profile = Text(cameraOverride?["camera"]?["pipelineData"] ?? profileSource?.Entity["camera"]?["pipelineData"]);
        CollectOverlays(primary);
        ApplyScreens(project, ShowEffects && Shading is SceneShading.Shaded or SceneShading.ShadedWire
            ? primary?.Entity["camera"] : null);
        int passes = 1 + overlayCameras.Count;
        operations.Clear();
        pickable.Clear();
        DrawCount = TriangleCount = ColorBatches = ShadowBatches = Culled = LightCells = 0;
        Array.Clear(shadowSourceIds);
        RenderedCameras = primary == null && cameraOverride == null && nodes.Exists(n => n.Entity["camera"] != null) ? 0 : passes;
        gpu.EnableInstancing(Instancing && !InspectCommands);
        gpu.EnableFrustum(FrustumCulling && !InspectCommands);
        try
        {
            for (int layer = 0; layer < passes; ++layer)
            {
                overlayPass = layer != 0;
                var camera = overlayPass ? overlayCameras[layer - 1] : primary;
                var frame = BeginFrame(project, scene, cameraOverride, time, camera, profile == "hdrp");
                if (!overlayPass)
                {
                    // Volume e FXAA da Base são aplicados uma única vez na composição.
                    ColorEffects = ShowEffects && Shading is SceneShading.Shaded or SceneShading.ShadedWire
                        ? ColorVolume.BlendLayers(frameVolumes, volumeOrigin, volumeMask, VolumeOwner, fxaa) : default;
                    var settings = ColorEffects.GrainSettings;
                    settings.Z = profile switch { "urp" => 1, "hdrp" => 2, _ => 0 };
                    // Gradação LDR e alvo HDR são independentes. Dados ausentes preservam o caminho anterior.
                    var grading = cameraOverride?["camera"] ?? profileSource?.Entity["camera"];
                    settings.W = profile == "urp" && Text(grading?["colorGradingMode"]) == "ldr" &&
                        Number(grading?["colorGradingLutSize"]) == 32 ? 32f : 0f;
                    gpu.SetVolume(ColorEffects with { GrainSettings = settings });
                }
                int triangles = TriangleCount;
                BuildDraws(scene, ref frame, time, layer == passes - 1 ? overlay : null, hiddenId);
                if (layer == passes - 1 && SoftwarePointer is { } pointer)
                    DrawPointer(pointer.Image, pointer.Origin);
                string label = InspectCommands && passes > 1 ? Text(camera?.Entity["name"]) : "";
                int count = RecordDrawList(label, triangles);
                gpu.SetLights(localSources.Count > 4 || needsLightGrid ? CollectionsMarshal.AsSpan(localSources) : default);
                gpu.SetSpriteLights(CollectionsMarshal.AsSpan(spriteUpload));
                gpu.RenderCamera(in frame, CollectionsMarshal.AsSpan(draws)[..count], layer, passes,
                    !overlayPass || Flag(camera?.Entity["camera"]?["clearDepth"], true), VSync);
                // A próxima câmera pode mudar a máscara, a ordem e as vagas do atlas.
                // Converta os índices de sg_lights em IDs enquanto a base ainda está ativa.
                if (!overlayPass && localSourceIds.Count != 0)
                    for (int slot = 0; slot < shadowSourceIds.Length; slot++)
                    {
                        int source = gpu.ShadowSource(slot);
                        if ((uint)source < localSourceIds.Count) shadowSourceIds[slot] = localSourceIds[source];
                    }
                Culled += gpu.Culled;
                ColorBatches += gpu.Batches(false);
                ShadowBatches += gpu.Batches(true);
                LightCells += gpu.LightCells;
            }
        }
        finally
        {
            // Projeções, raios de seleção e estatísticas continuam referidos à Base.
            if (overlayPass) BeginFrame(project, scene, null, time, primary, profile == "hdrp");
            overlayPass = false;
        }
    }

    void DrawPointer(Bitmap image, Point origin)
    {
        // Borda transparente de um pixel + amostragem clamp. Só os UVs mudam ao mover o mouse.
        if (pointerTexture == 0) pointerTexture = ++nextTexture;
        if (!ReferenceEquals(previousPointer, image))
        {
            gpu.Texture(pointerTexture, image);
            previousPointer = image;
        }
        float w = image.Width, h = image.Height;
        draws.Add(new DrawData(Shape("overlay"), Matrix4x4.Identity)
        {
            Texture = pointerTexture,
            UVTransform = new(Width / w, Height / h, (1 - origin.X) / w, (1 - origin.Y) / h),
            Flags = DrawFlags.Overlay | DrawFlags.Alpha | DrawFlags.Unlit | DrawFlags.Point
        });
        drawIds.Add("");
        TriangleCount += 2;
    }

    int SkyTexture(JsonObject scene)
    {
        string key = Text(scene["skyImage"]);
        if (key.Length == 0 || !assets.TryGetValue(key, out var file) || Text(file["kind"]) != "image") return 0;
        if (failedAssets.TryGetValue(key, out var failed) && ReferenceEquals(failed, file["data"])) return 0;
        try { return ImageTexture(key, file); }
        catch (Exception error) when (error is InvalidDataException or ArgumentException or FormatException or NotSupportedException)
        {
            failedAssets[key] = file["data"];
            Warning?.Invoke("Panorama indisponível. Usando o céu procedural. " + error.Message);
            return 0;
        }
    }

    void BuildDraws(JsonObject scene, ref FrameData frame, double time, Bitmap? overlay, string? hiddenId)
    {
        draws.Clear();
        transparent.Clear();
        drawIds.Clear();
        bool lagoon = ShowSky && scene["sky"]?.ToString() == "lagoon";
        bool skybox = ShowSky && Text(scene["sky"]) == "skybox";
        if (!overlayPass && (ShowGrid || lagoon || skybox || (frame.BackgroundFog.W > 0 && scene["fogColor"] != null)))
        {
            Matrix4x4.Invert(view, out var basis);
            var flags = DrawFlags.Overlay | DrawFlags.Backdrop;
            if (lagoon) flags |= DrawFlags.Lagoon;
            if (skybox) flags |= DrawFlags.Skybox;
            if (ShowGrid) flags |= DrawFlags.Grid;
            draws.Add(new DrawData(Shape("overlay"), basis)
            {
                Flags = flags,
                Color = new(clearColor, 1),
                Surface = new(projectionScale, orthographic ? 1 : 0, (GridXY ?? scene["mode"]?.ToString() == "2D") ? 1 : 0),
                Texture = skybox ? SkyTexture(scene) : 0,
                VelocityGravity = new(Math.Max(1, GridScale), skybox ? Number(scene["skyRotation"]) / 360 : 0, 0, 0),
                EmissionMetal = skybox ? new(Rgb(scene["skyTint"], Vector3.One), 0) : default,
                // O raio em corda evita acos por pixel. sunSize é o diâmetro angular em graus.
                EndColor = skybox ? new(MathF.Pow(2, Math.Clamp(Number(scene["skyExposure"]), -4, 4)),
                    2 * MathF.Sin(Math.Clamp(Number(scene["sunSize"], 2.5f), 0, 20) * (MathF.PI / 720)),
                    Math.Clamp(Number(scene["skyClouds"], .48f), 0, 1),
                    Math.Clamp(Number(scene["skyHaze"], .35f), 0, 1)) : default
            });
            drawIds.Add("");
            TriangleCount += 2;
        }
        if (!Lighting) frame.Shadow = default;
        bool planar = Text(scene["mode"]) == "2D";
        foreach (Node n in nodes)
        {
            if (!n.Active || !n.DetailVisible || n.Id == hiddenId || !VisibleLayer(n)) continue;
            if (n.Entity["mesh"] is JsonObject mesh && Flag(mesh["enabled"], true) && !Flag(mesh["forceRenderingOff"]))
                ObjectMesh(n, mesh, time, planar);
            if (n.Entity["tiles"] is JsonObject tiles) TileMap(n, tiles);
            if (ShowEffects && n.Entity["particles"] is JsonObject particles) Emitter(n, particles);
        }
        transparent.Sort(static (a, b) => a.Depth != b.Depth ? b.Depth.CompareTo(a.Depth) : a.Order.CompareTo(b.Order));
        foreach (var entry in transparent) { draws.Add(entry.Draw); drawIds.Add(entry.Id); }
        if (frame.Shadow.W > 0) CenterSolarShadow(ref frame);
        PrepareDebugRendering();
        if (overlay != null)
        {
            if (!ReferenceEquals(previousOverlay, overlay))
            {
                gpu.Texture(1, overlay);
                previousOverlay = overlay;
            }
            draws.Add(new DrawData(Shape("overlay"), Matrix4x4.Identity)
            {
                Texture = 1,
                Flags = DrawFlags.Overlay | DrawFlags.Alpha | DrawFlags.Unlit,
            });
            drawIds.Add("");
            TriangleCount += 2;
        }
    }

    // A projeção acompanha o eixo da câmera. Reduza gradualmente o peso dos
    // pivôs na borda e limite a influência de objetos no horizonte. Usar só
    // o receptor mais próximo faz uma árvore lateral deslocar todo o mapa.
    void CenterSolarShadow(ref FrameData frame)
    {
        float radius = frame.Shadow.W;
        var eye = new Vector3(frame.EyeTime.X, frame.EyeTime.Y, frame.EyeTime.Z);
        var forward = -new Vector3(view.M13, view.M23, view.M33);
        double depthSum = 0, weightSum = 0;
        foreach (ref readonly var draw in CollectionsMarshal.AsSpan(draws))
        {
            if ((draw.Flags & (DrawFlags.Unlit | DrawFlags.NoReceive | DrawFlags.ShadowsOnly |
                               DrawFlags.Overlay | DrawFlags.Particles | DrawFlags.Backdrop)) != 0) continue;
            Vector3 pivot = draw.World.Translation;
            Vector4 clip = Vector4.Transform(new Vector4(pivot, 1), viewProjection);
            if (clip.W <= 0 || MathF.Abs(clip.X) > clip.W || MathF.Abs(clip.Y) > clip.W ||
                clip.Z < 0 || clip.Z > clip.W) continue;
            float x = clip.X / clip.W, y = clip.Y / clip.W;
            float window = (1 - x * x) * (1 - y * y);
            float depth = Math.Max(0, Vector3.Dot(pivot - eye, forward));
            float weight = window * window / (depth + .5f * radius);
            depthSum += weight * depth;
            weightSum += weight;
        }
        float distance = weightSum > 0 ? (float)(depthSum / weightSum) : .75f * radius;
        var center = eye + forward * distance;
        // Mesmo referencial de shadowSpace. Alinhar em espaço de luz mantém
        // cada amostra no mesmo lugar do mundo durante movimentos subtexel.
        var sun = new Vector3(frame.SunDirection.X, frame.SunDirection.Y, frame.SunDirection.Z);
        var right = Vector3.Normalize(Vector3.Cross(MathF.Abs(sun.Y) > .99f ? Vector3.UnitX : Vector3.UnitY, sun));
        var up = Vector3.Cross(sun, right);
        float texel = 2 * radius / 1024;
        float Offset(float value) => MathF.Round(value / texel) * texel - value;
        center += right * Offset(Vector3.Dot(center, right)) + up * Offset(Vector3.Dot(center, up));
        frame.Shadow = new(center, radius);
    }

    static DrawFlags SurfaceCulling(string mode, bool twoSided) => mode switch
    {
        "none" => 0,
        "front" => DrawFlags.CullFront,
        "back" => DrawFlags.CullBack,
        _ => twoSided ? 0 : DrawFlags.CullBack
    };

    void Submit(Node n, DrawData draw)
    {
        if (draw.Color.W <= 0 || draw.Mesh == 0) return;
        if (!Lighting) draw.Flags |= DrawFlags.Unlit;
        if ((draw.Flags & DrawFlags.Particles) == 0)
        {
            if ((draw.Flags & DrawFlags.CastShadow) != 0)
                draw.Flags |= Text(n.Entity["mesh"]?["shadowMode"]) switch
                {
                    "only" => DrawFlags.ShadowsOnly,
                    "twoSided" => DrawFlags.TwoSidedShadow,
                    _ => 0
                };
            // A seleção testa o raio no espaço local. Só a GPU vê a ordem dos
            // vértices invertida por uma reflexão no objeto ou em um dos pais.
            if (!overlayPass && !n.Linked) pickable.Add((n.Id, draw));
            const DrawFlags sides = DrawFlags.CullBack | DrawFlags.CullFront;
            if ((draw.Flags & sides) != 0 && draw.World.GetDeterminant() < 0)
                draw.Flags ^= sides;
            if (n.Selected)
                draw.Flags |= DrawFlags.Selected;
        }
        TriangleCount += geometries[draw.Mesh].Indices.Length / 3;
        if ((draw.Flags & (DrawFlags.Alpha | DrawFlags.Additive)) == 0) { draws.Add(draw); drawIds.Add(n.Id); }
        else transparent.Add((-Vector3.Transform(draw.World.Translation, view).Z, transparent.Count, n.Id, draw));
    }

    int Upload(Geometry geometry, int id = 0)
    {
        if (geometry.Indices.Length == 0) return 0;
        if (id == 0) id = ++nextMesh;
        gpu.Mesh(id, geometry);
        geometries[id] = geometry;
        return id;
    }

    int Shape(string name)
    {
        if (!shapes.TryGetValue(name, out int id)) shapes[name] = id = Upload(Geometry.Shape(name));
        return id;
    }

    void ObjectMesh(Node n, JsonObject m, double time, bool planar)
    {
        string shape = Text(m["shape"], "box");
        string asset = Text(m["asset"]);
        bool cast = Flag(m["cast"], true);
        int texture = 0;
        if ((asset.Length > 0 && shape != "text") || shape == "model")
        {
            assets.TryGetValue(asset, out var file);
            // Uma origem com erro não deve bloquear a edição nem ser
            // decodificada a cada quadro. Uma substituição libera nova tentativa.
            if (!failedAssets.TryGetValue(asset, out var failed) || !ReferenceEquals(failed, file?["data"]))
            {
                try
                {
                    if (file == null) throw new InvalidDataException("O recurso não está no projeto.");
                    if (shape == "model") Model(n, file, Text(m["clip"]), cast, time);
                    else texture = ImageTexture(asset, file);
                    failedAssets.Remove(asset);
                    if (shape == "model") return;
                }
                catch (Exception ex) when (ex is not GraphicsException &&
                    ex is InvalidDataException or FormatException or System.Text.Json.JsonException or
                          ArgumentException or InvalidOperationException or NotSupportedException or OverflowException)
                {
                    failedAssets[asset] = file?["data"];
                    Warning?.Invoke($"{Text(file?["name"], Text(n.Entity["name"], asset))} · {ex.Message}");
                }
            }
            if (failedAssets.ContainsKey(asset))
            {
                int placeholder = Shape(shape is "plane" or "sprite" ? "plane" : "box");
                Submit(n, new DrawData(placeholder, n.World)
                {
                    Color = new(1, .19f, .02f, 1),
                    Flags = DrawFlags.Unlit,
                });
                return;
            }
        }
        int mesh;
        Vector3 color = Rgb(m["color"], Vector3.One);
        if (shape == "terrain")
        {
            var t = n.Entity["terrain"];
            int detail = Math.Clamp((int)Number(t?["detail"], 48), 2, 128);
            float seed = Number(t?["seed"], 4), height = Number(t?["height"], 1);
            Vector3 top = Rgb(t?["color"], Vector3.One);
            string key = $"terrain:{n.Id}";
            string version = $"{detail}/{seed}/{height}/{Text(m["color"])}/{Text(t?["color"])}";
            if (t?["heights"] is JsonArray samples)
            {
                var hash = new HashCode();
                foreach (var sample in samples) hash.Add(Number(sample));
                version += $"/{samples.Count}/{hash.ToHashCode()}";
            }
            if (t?["holes"] != null || t?["paint"] != null)
            {
                var surfaceHash = new HashCode();
                if (t["holes"] is JsonArray gaps)
                {
                    if (gaps.Count == detail * detail) return;
                    foreach (var cell in gaps) surfaceHash.Add(Number(cell));
                }
                if (t["layers"] is JsonArray layers)
                    foreach (var layer in layers) surfaceHash.Add(Text(layer));
                surfaceHash.Add(Text(t["paint"]));
                version += $"/{surfaceHash.ToHashCode()}";
            }
            shapes.TryGetValue(key, out mesh);
            if (tileVersions.GetValueOrDefault(key) != version)
            {
                mesh = Upload(Geometry.Terrain(detail, seed, height, color, top, Geometry.TerrainSamples(t?["heights"]),
                    TerrainSurface.Read(t, detail)), mesh);
                shapes[key] = mesh;
                tileVersions[key] = version;
            }
            color = Vector3.One;
        }
        else mesh = Shape(shape);

        var surfaceWorld = n.World;
        var region = TextureRegion(m, time);
        if (shape == "sprite")
        {
            if (m["spriteSize"] is JsonArray size)
                surfaceWorld = Matrix4x4.CreateScale(Number(size[0], 1), Number(size[1], 1), 1) * surfaceWorld;
            // Inverter apenas dentro do quadro atual preserva a folha de sprites e o colisor.
            int flip = (int)Number(m["spriteFlip"]);
            if ((flip & 1) != 0) { region.Z += region.X; region.X = -region.X; }
            if ((flip & 2) != 0) { region.W += region.Y; region.Y = -region.Y; }
        }
        var draw = new DrawData(mesh, surfaceWorld)
        {
            Color = new(color, Number(m["opacity"], 1)),
            EmissionMetal = new(Rgb(m["emission"]) * Number(m["emissionIntensity"], 1), Number(m["metalness"])),
            UVTransform = region,
            Texture = texture,
            Surface = new(Number(m["roughness"], .75f), Number(m["alphaCut"]), Number(m["relief"]), 1 - Number(m["occlusion"], 1)),
        };
        if (m["graph"] is JsonObject graph) draw.Program = surfaceCache.GetValue(graph, ResolveProgram).Id;
        if (m["normalMap"] != null || m["metalRoughMap"] != null || m["occlusionMap"] != null || m["emissionMap"] != null)
        {
            int Detail(string slot, bool linear = true)
            {
                var key = Text(m[slot]);
                if (key == "" || !assets.TryGetValue(key, out var source) || Text(source["kind"]) != "image") return 0;
                try { return ImageTexture(key, source, linear); }
                catch (Exception ex) when (ex is InvalidDataException or ArgumentException or FormatException)
                {
                    if (!ReferenceEquals(failedAssets.GetValueOrDefault(key), source["data"])) Warning?.Invoke(Text(source["name"]) + " · " + ex.Message);
                    failedAssets[key] = source["data"]; return 0;
                }
            }
            draw.SetMaps(Detail("normalMap"), Detail("metalRoughMap"), Detail("occlusionMap"), Detail("emissionMap", false),
                Number(m["normalScale"], 1), Number(m["occlusionStrength"], 1));
            if (draw.Flags.HasFlag(DrawFlags.DetailMaps)) draw.Flags |= DrawFlags.Wrap;
            if (Flag(m["normalYUp"])) draw.Flags |= DrawFlags.NormalYUp;
        }
        if (!Flag(m["receive"], true)) draw.Flags |= DrawFlags.NoReceive;
        if (cast) draw.Flags |= DrawFlags.CastShadow;
        if (Flag(m["unlit"]) || shape is "text" or "sprite") draw.Flags |= DrawFlags.Unlit;
        if (shape == "sprite" && Lighting && Flag(m["spriteLit"]) &&
            Shading is SceneShading.Shaded or SceneShading.ShadedWire)
            ApplySpriteLights(ref draw, SpriteLayerId(m["spriteLayer"]) ?? 0);
        if (Flag(m["unlit"]) && m["emissionIntensity"] != null) draw.Flags |= DrawFlags.UnlitEmission;
        if (shape == "text") draw.Texture = TextTexture(n.Id, Text(m["text"]));
        string alphaMode = shape is "sprite" or "text" ? "" : Text(m["alphaMode"]);
        draw.Flags |= SurfaceCulling(Text(m["cullFace"]), planar || shape is "plane" or "circle" or "text" or "sprite");
        if (draw.Texture != 0)
        {
            if (alphaMode == "")
            {
                draw.Flags |= DrawFlags.Alpha;
                if (draw.Color.W >= 1) draw.Flags |= DrawFlags.AlphaWrite;
                draw.Surface.Y = Math.Max(draw.Surface.Y, shape == "text" ? .06f : .02f);
            }
            if (shape == "sprite" && m["sheet"] != null) draw.Flags |= DrawFlags.Point;
            else if (Number(m["tile"], 1) != 1 || Number(m["tileY"], 1) != 1 || m["offsetUV"] != null || Number(m["frames"], 1) > 1) draw.Flags |= DrawFlags.Wrap;
        }
        if (alphaMode == "opaque" && draw.Surface.Y <= 0)
        {
            draw.Flags |= DrawFlags.IgnoreAlpha;
            draw.Color.W = 1;
        }
        if (alphaMode == "additive") draw.Flags |= DrawFlags.Additive;
        if (alphaMode == "blend" || (alphaMode == "" && draw.Color.W < 1)) draw.Flags |= DrawFlags.Alpha;
        Submit(n, draw);
    }

    void TileMap(Node n, JsonObject tiles)
    {
        string key = "tiles:" + n.Id;
        string version = tiles.ToJsonString();
        shapes.TryGetValue(key, out int mesh);
        if (tileVersions.GetValueOrDefault(key) != version)
        {
            mesh = Upload(Geometry.Tiles(tiles), mesh);
            shapes[key] = mesh;
            tileVersions[key] = version;
        }
        Submit(n, new DrawData(mesh, n.World) { Flags = DrawFlags.Unlit });
    }

    void Emitter(Node n, JsonObject p)
    {
        int count = Math.Clamp((int)Number(p["count"]), 1, 2000);
        float spread = Number(p["spread"]);
        if (!emitters.TryGetValue((count, spread), out int mesh))
            emitters[(count, spread)] = mesh = Upload(Geometry.Emitter(count, spread));
        float size = MathF.Min(pointLimit, MathF.Abs(Number(p["size"])) * pointSize);
        Submit(n, new DrawData(mesh, n.World)
        {
            Flags = DrawFlags.Additive | DrawFlags.Particles | DrawFlags.Unlit,
            Color = new(Rgb(p["color"], Vector3.One), .87f),
            EndColor = new(Rgb(p["end"], Vector3.One), 0),
            Surface = new(1, 0, size, Number(p["lifetime"], 1)),
            VelocityGravity = new(Vec(p["velocity"]), Number(p["gravity"])),
        });
    }
}
