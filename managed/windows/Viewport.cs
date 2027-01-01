// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

// A câmera do editor vive fora do documento. A matriz do jogo só fornece a
// vista inicial, mesmo quando a câmera pertence a uma hierarquia.
internal sealed partial class Studio
{
    enum DragKind { None, Move, Rotate, Scale, Rect, Pan, Orbit, Look, Dolly, Marquee }
    DragKind viewportDrag;
    MouseButtons dragButton;
    Point dragStart, dragPoint;
    float focusDepth = 12;
    Vector3 orbitPivot;
    readonly HashSet<Keys> flightKeys = [];
    bool appendSelection;
    string? toggleOnRelease;
    // O Inspetor e as duas prévias compartilham as poses em edição. O documento
    // e a recuperação automática continuam vendo os valores anteriores ao gesto.
    Dictionary<JsonObject, JsonObject>? transformDrafts;
    int transformSample;
    JsonObject DisplayTransform(JsonObject entity) => transformDrafts?.GetValueOrDefault(entity) ?? entity;

    bool EditingView => !busy && game == null && !ViewingGame && gpu != null && space.Visible;
    static JsonArray Coordinates(Vector3 v) => new(v.X, v.Y, v.Z);
    static Vector3 AxisVector(int axis) => axis switch { 0 => Vector3.UnitX, 1 => Vector3.UnitY, _ => Vector3.UnitZ };

    Matrix4x4 ParentWorld(JsonObject entity, Dictionary<string, JsonObject>? entities = null)
    {
        Matrix4x4 transform = Matrix4x4.Identity;
        for (int depth = 0; depth < 64; ++depth)
        {
            string id = entity.S("parent");
            if (id.Length == 0) break;
            var parent = entities == null ? scene.Item("entities", id) : entities.GetValueOrDefault(id);
            if (parent == null) break;
            transform *= SceneData.Transform(DisplayTransform(parent));
            entity = parent;
        }
        return transform;
    }

    static Vector3 Euler(Matrix4x4 basis)
    {
        float pitch = MathF.Asin(Math.Clamp(-basis.M32, -1, 1));
        bool pole = MathF.Abs(basis.M32) > .9999999f;
        float yaw = pole ? MathF.Atan2(-basis.M13, basis.M11) : MathF.Atan2(basis.M31, basis.M33);
        float roll = pole ? 0 : MathF.Atan2(basis.M12, basis.M22);
        return new Vector3(pitch, yaw, roll) * (180 / MathF.PI);
    }

    static Matrix4x4 ViewBasis(Matrix4x4 world)
    {
        if (!Matrix4x4.Decompose(world, out _, out var q, out _)) q = Quaternion.Identity;
        return Matrix4x4.CreateFromQuaternion(q);
    }

    JsonObject? GameLens() => scene.Item("entities", scene.S("camera")) is { } source && source["camera"] != null
        ? source : scene.Objects("entities").FirstOrDefault(e => e["camera"] != null);

    Matrix4x4 EyePose()
    {
        if (lens != null) return SceneData.Transform(lens);
        var source = GameLens();
        if (source == null) return Matrix4x4.CreateTranslation(0, 0, 15);
        var (eye, turn) = DisplayCameraPose(source);
        var camera = Matrix4x4.CreateFromQuaternion(turn);
        camera.Translation = eye;
        return camera;
    }

    bool IsOrtho => (lens ?? GameLens())?["camera"].S("projection") == "orthographic";

    // A edição conserva o frustum amplo da Cena. Nunca modifique o componente
    // de câmera da cena nem o clone usado para a prévia no Inspetor.
    static JsonObject EditingLens(JsonObject camera)
    {
        if (camera["camera"] is JsonObject settings)
        {
            settings.Remove("nearClip");
            settings.Remove("farClip");
        }
        return camera;
    }

    JsonObject? InitialLens() => scene["editorView"] is JsonObject initial ? EditingLens(initial.DeepClone().AsObject()) : null;

    JsonObject EditingCamera()
    {
        if (lens != null) return EditingLens(lens);
        var world = EyePose();
        lens = new JsonObject
        {
            ["camera"] = GameLens()?["camera"]?.DeepClone() ?? new JsonObject { ["projection"] = "perspective", ["fov"] = 50 },
            ["position"] = Coordinates(world.Translation),
            ["rotation"] = Coordinates(Euler(world)),
        };
        focusDepth = FocusDistance(world);
        return EditingLens(lens);
    }

    float FocusDistance(Matrix4x4 camera, bool useSelection = true)
    {
        var item = useSelection ? ActiveEntity : null;
        var center = item == null ? Vector3.Zero : Vector3.Transform(SceneData.Vec(item["position"]), ParentWorld(item));
        float depth = Vector3.Dot(camera.Translation - center, Vector3.TransformNormal(Vector3.UnitZ, camera));
        return depth > .05f && depth < 4500 ? depth : Math.Clamp(focusDepth, .1f, 4000);
    }

    static float LensTangent(JsonNode? settings) =>
        MathF.Tan(Math.Clamp((float)settings.N("fov", 50), 5, 165) * MathF.PI / 360);

    float ViewHeight(JsonNode? settings) => settings.S("projection") == "orthographic"
        ? (float)settings.N("size", 10) : 2 * focusDepth * LensTangent(settings);

    void ResetViewCamera()
    {
        if (!EditingView || orientationLock) return;
        SelectViewportScene(true);
    }

    void FocusSelection()
    {
        if (EditingView) FrameObjects(scene);
    }

    // Nos diagnósticos em Play, enquadre a cópia em execução usando apenas a lente da Cena.
    void FrameObjects(JsonObject source, bool includeHidden = false)
    {
        ReleaseFollow();
        var map = source.Objects("entities").ToDictionary(item => item.S("id"));
        var chosen = SelectedIds.ToHashSet();
        if (chosen.Count == 0) { ResetViewCamera(); return; }
        Vector3 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
        foreach (var (id, obj) in map)
        {
            var root = obj;
            for (int i = 0; i < 64 && !chosen.Contains(root.S("id")); i++)
            {
                if (!map.TryGetValue(root.S("parent"), out var parent)) break;
                root = parent;
            }
            if (!chosen.Contains(root.S("id")) || !includeHidden && (!obj.B("active", true) || gpu!.Hidden.Contains(id))) continue;
            var transform = SceneData.Transform(obj) * ParentWorld(obj, map);
            var half = (Vector3.Abs(Vector3.TransformNormal(Vector3.UnitX, transform))
                    + Vector3.Abs(Vector3.TransformNormal(Vector3.UnitY, transform))
                    + Vector3.Abs(Vector3.TransformNormal(Vector3.UnitZ, transform))) * .5f;
            min = Vector3.Min(min, transform.Translation - half);
            max = Vector3.Max(max, transform.Translation + half);
        }
        if (!float.IsFinite(min.X)) return;
        var camera = EditingCamera();
        var settings = camera["camera"]!;
        var forward = Vector3.TransformNormal(Vector3.UnitZ, SceneData.Transform(camera));
        float aspect = (float)view.Width / Math.Max(1, view.Height);
        var span = max - min;
        float extent = Math.Clamp(FlatView ? Math.Max(span.X / Math.Max(.01f, aspect), span.Y) * .65f
            : span.Length() * .75f / Math.Min(1, Math.Max(aspect, .01f)), .1f, 4000);
        focusDepth = Math.Clamp(FlatView ? Math.Max(span.Z * .5f + 1, 12 - (max.Z + min.Z) * .5f)
            : extent / LensTangent(settings) + extent * .5f, .1f, 4400);
        if (IsOrtho) settings["size"] = Math.Clamp(extent * 2, .1f, 10000);
        camera["position"] = Coordinates((max + min) * .5f + forward * focusDepth);
        needsFrame = true;
    }

    void SwitchProjection()
    {
        if (orientationLock) return;
        ReleaseFollow();
        if (!IsOrtho && scene.S("mode") == "2D") { TogglePlanarView(); return; }
        LeavePlanarView();
        var camera = EditingCamera();
        var settings = camera["camera"]!;
        var world = SceneData.Transform(camera);
        var origin = Vector3.Transform(-Vector3.UnitZ * focusDepth, world);
        if (IsOrtho)
        {
            focusDepth = Math.Clamp(ViewHeight(settings) * .5f / LensTangent(settings), .05f, 4500);
            camera["position"] = Coordinates(origin + Vector3.TransformNormal(Vector3.UnitZ * focusDepth, world));
            settings["projection"] = "perspective";
        }
        else
        {
            settings["size"] = Math.Clamp(ViewHeight(settings), .1f, 10000);
            settings["projection"] = "orthographic";
        }
        needsFrame = true;
    }

    void Reorient(Vector3 angles, Vector3? pivot = null)
    {
        if (orientationLock) return;
        var camera = EditingCamera();
        var center = pivot ?? Vector3.Transform(-Vector3.UnitZ * focusDepth, SceneData.Transform(camera));
        camera["rotation"] = Coordinates(angles);
        camera["position"] = Coordinates(center + Vector3.TransformNormal(Vector3.UnitZ * focusDepth, SceneData.Transform(camera)));
        RememberFollowView();
        needsFrame = true;
    }

    void AlignView(int direction)
    {
        if (orientationLock) return;
        if (!IsOrtho) SwitchProjection();
        LeavePlanarView();
        Reorient(direction switch
        {
            1 => new(0, 90, 0),
            -1 => new(0, -90, 0),
            2 => new(-90, 0, 0),
            -2 => new(90, 0, 0),
            -3 => new(0, 180, 0),
            _ => Vector3.Zero
        });
    }

    void ViewportKeyUp(Keys key)
    {
        flightKeys.Remove(key & Keys.KeyCode);
        if (vertexHeld == (key & Keys.KeyCode)) ReleaseVertexKey();
    }

    void Zoom(int delta)
    {
        if (!EditingView || delta == 0) return;
        if (viewportDrag == DragKind.Look)
        {
            UpdateFlight(flight with { Speed = flight.Speed * MathF.Pow(1.2f, Math.Clamp(delta / 120f, -64, 64)) }, false);
            speedChanged = true;
        }
        else if (viewportDrag == DragKind.None) Dolly(delta / 120f, view.PointToClient(Cursor.Position));
    }

    void Dolly(float steps, Point mouse)
    {
        var camera = EditingCamera();
        var world = SceneData.Transform(camera);
        var settings = camera["camera"]!;
        float height = ViewHeight(settings);
        float factor = MathF.Pow(.85f, steps);
        float travel = 0;
        if (IsOrtho) settings["size"] = Math.Clamp(height * factor, .1f, 10000);
        else
        {
            float oldDepth = focusDepth;
            focusDepth = Math.Clamp(focusDepth * factor, .05f, 4500);
            travel = focusDepth - oldDepth;
        }
        // Preserva o ponto sob o cursor no plano de foco.
        var shift = new Vector3(0, 0, travel);
        if (following == null && view.ClientRectangle.Contains(mouse))
        {
            float change = (height - ViewHeight(settings)) / Math.Max(1, view.Height);
            shift.X = (mouse.X - view.Width * .5f) * change;
            shift.Y = (view.Height * .5f - mouse.Y) * change;
        }
        camera["position"] = Coordinates(Vector3.Transform(shift, world));
        RememberFollowView();
        needsFrame = true;
    }

    void BeginEditDrag(MouseEventArgs e)
    {
        if (RelativeNavigation || targets.Count != 0) return;
        EndEditDrag();
        if (!EditingView) return;
        if (needsFrame) DrawFrame();
        dragButton = e.Button;
        dragStart = dragPoint = e.Location;
        toggleOnRelease = null;
        var keys = ModifierKeys;
        bool alt = keys.HasFlag(Keys.Alt);
        appendSelection = (keys & (Keys.Shift | Keys.Control)) != 0;
        if (e.Button == MouseButtons.Right && !alt && ButtonAt(e.Location) is { Key: var hitKey }
            && (hitKey == "projection" || hitKey.StartsWith("orientation", StringComparison.Ordinal)))
        {
            ToggleMenu(ViewMenu.Orientation);
            needsFrame = true;
            return;
        }
        if (e.Button == MouseButtons.Left && !alt)
        {
            var hit = ButtonAt(e.Location);
            if (hit is not null)
            {
                hit.Run();
                needsFrame = true;
                return;
            }
            if (viewportMenu != ViewMenu.None) { viewportMenu = ViewMenu.None; needsFrame = true; return; }
            var grip = HandleAt(e.Location);
            if (UsingVertices) BeginVertexDrag(e.Location, keys.HasFlag(Keys.Shift));
            else if (grip != null)
            {
                if (e.Clicks >= 2 && grip.Key == "pivot") { FocusSelection(); return; }
                if (appendSelection) toggleOnRelease = gpu!.Pick(e.X, e.Y, true);
                BeginTransform(grip.Kind, grip.Axis, grip.Direction);
            }
            else if (currentTool == SceneTool.Hand) viewportDrag = DragKind.Pan;
            else
            {
                string id = gpu!.Pick(e.X, e.Y, true) ?? "";
                if (id == "")
                {
                    viewportDrag = DragKind.Marquee;
                }
                else
                {
                    // Ctrl sobre o corpo selecionado deve poder iniciar o mesmo
                    // arraste da alça. Só alterne a seleção se terminar em clique.
                    if (appendSelection && SelectedIds.Contains(id) && e.Clicks == 1)
                        toggleOnRelease = id;
                    else
                    {
                        if (appendSelection || !SelectedIds.Contains(id)) PickFromViewport(id, appendSelection);
                        if (e.Clicks >= 2) { FocusSelection(); return; }
                        if (appendSelection) return;
                    }
                    BeginTransform(currentTool switch
                    {
                        SceneTool.Rotate => DragKind.Rotate,
                        SceneTool.Scale => DragKind.Scale,
                        _ => DragKind.Move
                    }, -1, Vector2.Zero);
                }
            }
        }
        else if (e.Button is MouseButtons.Middle or MouseButtons.Right or MouseButtons.Left)
        {
            if (alt && e.Button == MouseButtons.Right) viewportDrag = DragKind.Dolly;
            else if (e.Button == MouseButtons.Middle || FlatView || keys.HasFlag(Keys.Shift) || orientationLock)
                viewportDrag = DragKind.Pan;
            else viewportDrag = alt || IsOrtho ? DragKind.Orbit : DragKind.Look;
            var camera = SceneData.Transform(EditingCamera());
            // Em ortográfica, F e o deslocamento da vista definem o pivô, mesmo se a seleção mudar.
            if (!IsOrtho && following == null) focusDepth = FocusDistance(camera);
            if (viewportDrag == DragKind.Orbit)
                orbitPivot = Vector3.Transform(-Vector3.UnitZ * focusDepth, camera);
        }
        if (viewportDrag != DragKind.None)
        {
            view.Capture = true;
            view.Cursor = viewportDrag is DragKind.Pan or DragKind.Orbit or DragKind.Look ? Cursors.Hand : Cursors.SizeAll;
            if (RelativeNavigation) BeginFlight(e.Location);
            needsFrame = true;
        }
    }

    void MoveEditDrag(MouseEventArgs e, int dx, int dy)
    {
        if (!EditingView) return;
        if (viewportDrag == DragKind.None) { UpdateHover(e.Location); return; }
        if (!e.Button.HasFlag(dragButton)) { EndEditDrag(); return; }
        if (RelativeNavigation)
        {
            if (flightPointer != null) flightPointer.ScreenMotion();
            else LookAround(new(dx, dy), viewportDrag);
            return;
        }
        if (dx == 0 && dy == 0) return;
        dragPoint = e.Location;
        switch (viewportDrag)
        {
            case DragKind.Pan:
                {
                    ReleaseFollow();
                    var camera = EditingCamera();
                    float units = ViewHeight(camera["camera"]) / Math.Max(1, view.Height);
                    camera["position"] = Coordinates(Vector3.Transform(new Vector3(-dx, dy, 0) * units, SceneData.Transform(camera)));
                    break;
                }
            case DragKind.Orbit:
                {
                    var camera = EditingCamera();
                    var angles = SceneData.Vec(camera["rotation"]);
                    float limit = IsOrtho ? 90 : 89.9f;
                    angles.X = Math.Clamp(angles.X - dy * .25f, -limit, limit);
                    angles.Y = (angles.Y - dx * .25f) % 360;
                    Reorient(angles, orbitPivot);
                    break;
                }
            case DragKind.Dolly: Dolly((dx - dy) * .034f, dragStart); break;
            case DragKind.Marquee: break;
            default: TransformSelection(e.Location, ModifierKeys); break;
        }
        needsFrame = true;
    }

    bool TransformKey(Keys key, Keys modifiers)
    {
        if (targets.Count == 0) return false;
        if (key == Keys.Escape) EndEditDrag(true);
        else if (transformed && key is Keys.ControlKey or Keys.ShiftKey)
        {
            TransformSelection(dragPoint, modifiers);
            needsFrame = true;
        }
        // A prévia ainda não pertence ao histórico. Não a salve ou duplique.
        return true;
    }

    void EndEditDrag(bool cancel = false)
    {
        var kind = viewportDrag;
        if (kind == DragKind.None) return;
        bool relative = RelativeNavigation;
        viewportDrag = DragKind.None;
        flightKeys.Clear();
        if (relative) EndFlight(cancel, kind);
        if (!view.IsDisposed && view.IsHandleCreated)
        {
            view.Capture = false;
            view.Cursor = Cursors.Default;
        }
        if (kind == DragKind.Marquee && !cancel && EditingView) CommitMarquee();
        if (!cancel && !transformed && toggleOnRelease is { } id && EditingView)
            PickFromViewport(id, true);
        toggleOnRelease = null;
        EndTransform(cancel || vertexFrom != null && vertexTo == null);
        vertexFrom = vertexTo = null;
        vertexCandidates.Clear();
        needsFrame = true;
    }
}
