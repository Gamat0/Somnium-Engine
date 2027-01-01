// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    int assertions;
    void Check(bool condition, string test)
    {
        if (!condition) throw new InvalidOperationException(test);
        assertions++;
    }
    static Point Mid(RectangleF box) => Point.Round(new PointF(box.X + box.Width / 2, box.Y + box.Height / 2));
    void Press(Point point, MouseButtons button = MouseButtons.Left)
    {
        BeginEditDrag(new MouseEventArgs(button, 1, point.X, point.Y, 0)); DrawFrame();
    }
    void Motion(Point point, MouseButtons button = MouseButtons.Left)
    {
        MoveEditDrag(new MouseEventArgs(button, 0, point.X, point.Y, 0), point.X - dragStart.X, point.Y - dragStart.Y); DrawFrame();
    }
    void ClickWidget(string key)
    {
        DrawFrame();
        var control = viewButtons.First(b => b.Key == key);
        var point = Mid(control.Area);
        Check(ButtonAt(point)?.Key == key, "Colisão de botões em " + key + " / " + ButtonAt(point)?.Key);
        Press(point);
        EndEditDrag();
        DrawFrame();
    }

    void Drag(string key, int dx, int dy, bool cancel = false)
    {
        DrawFrame();
        var grip = handles.Last(h => h.Key == key);
        var point = Point.Round(new PointF(grip.End.X, grip.End.Y));
        Check(HandleAt(point)?.Key == key, "Alça não acionável " + key + " → " + HandleAt(point)?.Key);
        Press(point);
        Motion(new(point.X + dx, point.Y + dy));
        if (cancel) Check(ViewportKey(Keys.Escape), "Escape");
        EndEditDrag(); DrawFrame();
    }

    JsonObject AddBox(string id, Vector3 p, string parent = "", Vector3? rotation = null, Vector3? scale = null)
    {
        var data = new JsonObject
        {
            ["id"] = id,
            ["name"] = id,
            ["active"] = true,
            ["locked"] = false,
            ["parent"] = parent,
            ["position"] = Coordinates(p),
            ["rotation"] = Coordinates(rotation ?? Vector3.Zero),
            ["scale"] = Coordinates(scale ?? Vector3.One),
            ["mesh"] = new JsonObject
            {
                ["shape"] = "box",
                ["color"] = "#5994fa",
                ["unlit"] = true,
                ["opacity"] = 1
            }
        };
        scene.A("entities").Add(data);
        return data;
    }
    Vector3 World(JsonObject obj) => (SceneData.Transform(obj) * ParentWorld(obj)).Translation;
    void ResizeView(int w, int h)
    {
        ClientSize = new(w, h); view.Bounds = space.ClientRectangle;
        needsFrame = true; DrawFrame();
    }

    void Tests()
    {
        int startChecks = assertions;
        var original = project.ToJsonString();
        var previous = toolsImage;
        DrawFrame();
        Check(previous != null && ReferenceEquals(previous, toolsImage), "Cache do overlay");
        Check(gpu!.ShowGrid && gridStep == 5, "Grade Prisma");
        ClickWidget("Grid"); Check(!gpu.ShowGrid, "Sem grade");
        ClickWidget("Lighting"); Check(!gpu.Lighting, "Sem luz");
        ClickWidget("Sky"); Check(!gpu.ShowSky, "Sem céu");
        ClickWidget("Effects"); Check(!gpu.ShowEffects, "Sem efeitos");
        ClickWidget("Gizmos"); Check(!showHandles, "Gizmos");
        ClickWidget("Pivot"); Check(!centerMode, "Pivô");
        ClickWidget("Space"); ClickWidget("Eixos locais"); Check(localAxes, "Local");
        ClickWidget("Local"); ClickWidget("Eixos globais"); Check(!localAxes, "Global");
        ClickWidget("Rotate"); Check(currentTool == SceneTool.Rotate, "Rodar");
        ClickWidget("Move"); ClickWidget("Scale"); ClickWidget("Rect"); ClickWidget("Transform"); ClickWidget("Hand");
        ClickWidget("Snap"); Check(snapEnabled, "Snap");
        ClickWidget("Options"); ClickWidget("Grade   2 u"); Check(gridStep == 2, "Grade 2");
        ClickWidget("Camera"); ClickWidget("Vista da câmera de jogo"); Check(lens == null, "Câmera do jogo");
        var gameCamera = EyePose();
        Check(ViewportKey(Keys.Home) && EyePose() != gameCamera, "Home");
        ClickWidget("Unlock"); Check(orientationLock, "Bloqueio");
        var look = EyePose(); AlignView(1); Check(EyePose() == look, "Bloqueio da direção");
        ClickWidget("Lock"); Check(!orientationLock, "Destrava");
        ClickWidget("projection"); Check(IsOrtho, "Ortográfica");
        ClickWidget("projection"); Check(!IsOrtho, "Perspectiva");
        Check(ViewportKey(Keys.NumPad7) && IsOrtho, "Topo");
        Check(Vector3.Dot(Vector3.TransformNormal(Vector3.UnitZ, EyePose()), Vector3.UnitY) > .99f, "Direção superior");
        ClickWidget("orientation1");
        Check(Vector3.Dot(Vector3.TransformNormal(Vector3.UnitZ, EyePose()), Vector3.UnitX) > .99f, "Direção lateral");
        ClickWidget("orientation-3");
        Check(Vector3.Dot(Vector3.TransformNormal(Vector3.UnitZ, EyePose()), Vector3.UnitZ) < -.99f, "Direção traseira");
        Press(Mid(viewButtons.First(b => b.Key == "projection").Area), MouseButtons.Right);
        EndEditDrag();
        Check(viewportMenu == ViewMenu.Orientation && viewportDrag == DragKind.None, "Menu do cubo sem iniciar órbita");
        ClickWidget("Inferior    −Y");
        Check(AlignedDirection() == -2 && IsOrtho, "Vista inferior pelo menu do cubo");
        ClickWidget("orientation-menu"); ClickWidget("Perspectiva");
        Check(!IsOrtho && viewportMenu == ViewMenu.None, "Perspectiva pelo seletor de vistas");
        ResetViewport(); ResetViewCamera(); DrawFrame();
        ModifierKeys = Keys.Alt;
        Press(new(370, 261));
        var pivot = Vector3.Transform(-Vector3.UnitZ * focusDepth, EyePose());
        Motion(new(403, 227));
        Check(EyePose() != look && Vector3.Distance(pivot, Vector3.Transform(-Vector3.UnitZ * focusDepth, EyePose())) < .001f, "Órbita");
        EndEditDrag();
        Press(new(330, 260), MouseButtons.Right);
        var depth = focusDepth;
        Motion(new(360, 254), MouseButtons.Right);
        Check(focusDepth < depth, "Dolly");
        EndEditDrag();
        ModifierKeys = Keys.None;
        ResetViewport(); ResetViewCamera(); DrawFrame();
        Press(new(400, 290), MouseButtons.Right);
        Check(ViewportKey(Keys.W), "Voo");
        var pre = EyePose();
        FlightStep(.08f);
        Check(EyePose().Translation != pre.Translation, "W voa");
        ViewportKeyUp(Keys.W); pre = EyePose(); FlightStep(.08f); Check(EyePose() == pre, "Soltar W");
        Motion(new(426, 265), MouseButtons.Right);
        Check(EyePose() != pre && EyePose().Translation == pre.Translation, "Olhar sem orbitar");
        EndEditDrag();
        FlightChecks();
        ResetViewCamera(); DrawFrame();
        var pos = World(scene.Objects("entities").First(e => e.S("name").Contains("Bloco_Verde")));
        var target = gpu.ScreenPoint(pos)!.Value;
        focusDepth = Vector3.Dot(EyePose().Translation - pos, Vector3.TransformNormal(Vector3.UnitZ, EyePose()));
        Dolly(1, Point.Round(target)); DrawFrame();
        Check(Vector2.Distance(V2(target), V2(gpu.ScreenPoint(pos)!.Value)) < 1, "Zoom no cursor");
        Check(project.ToJsonString() == original, "Navegação preserva o projeto");
        previewGame = true;
        pre = EyePose();
        Zoom(120);
        Check(!ViewportKey(Keys.NumPad7) && EyePose() == pre, "Prévia de jogo isolada");
        previewGame = false;
        Console.WriteLine($"{assertions - startChecks} verificações de navegação");
        ResetViewCamera(); DrawFrame();
        var green = scene.Objects("entities").First(e => e.S("name").Contains("Bloco_Verde"));
        PickFromViewport(green.S("id"), false);
        FocusSelection(); SaveShot("focus");
        foreach (var k in new[] { Keys.Q, Keys.W, Keys.E, Keys.R, Keys.T, Keys.Y })
        {
            Check(ViewportKey(k), "Atalho " + k); SaveShot(k.ToString());
        }
        Check(ViewportKey(Keys.W), "Movimento");
        ResizeView(468, 349); SaveShot("compact");
        ResizeView(250, 192); SaveShot("small");
        ResizeView(788, 573);
        LoadModel("flat");
        var box = AddBox("A", Vector3.Zero);
        PickFromViewport("A", false); DrawFrame();
        Check(gpu.Pick(view.Width / 2, view.Height / 2, true) == "A", "Seleção");
        ModifierKeys = Keys.Control;
        Press(new(view.Width / 2, view.Height / 2)); EndEditDrag();
        Check(SelectedIds.Count == 0, "Ctrl sobre o pivô remove da seleção");
        Press(new(view.Width / 2, view.Height / 2)); EndEditDrag();
        Check(SelectedIds.Single() == "A", "Ctrl adiciona à seleção");
        ModifierKeys = Keys.None;
        int step = commits;
        var initial = project.ToJsonString();
        Drag("Move0", 90, 60, true);
        Check(project.ToJsonString() == initial && commits == step, "Cancelar sem histórico");
        Drag("Move0", 0, 30);
        Check(project.ToJsonString() == initial && commits == step, "Sem movimento no eixo, sem histórico");
        Drag("Move0", 55, 25);
        Check(World(box).X > .9f && Math.Abs(World(box).Y) < 1e-6f && commits == step + 1, "Eixo X e histórico");
        ClickWidget("Snap");
        Drag("Move1", 45, -46); Check(Math.Abs(World(box).Y - .75f) < .001, "Eixo Y e encaixe");
        ClickWidget("Snap");
        ClickWidget("Scale"); Drag("Scale0", 45, 0);
        Check(Math.Abs(SceneData.Number(box["scale"]![0]) - 1.45f) < .02f && SceneData.Number(box["scale"]![1]) == 1, "Escala em X");
        Drag("pivot", 0, -50); Check(Math.Abs(SceneData.Number(box["scale"]![1]) - 1.5f) < .02f, "Escala uniforme");
        ClickWidget("Rotate"); Drag("ring2", 0, -60);
        Check(Math.Abs(SceneData.Number(box["rotation"]![2]) - 47) < 2, "Rotação Z acompanha o ângulo do ponteiro");
        ModifierKeys = Keys.Control;
        box["rotation"] = Coordinates(Vector3.Zero);
        Drag("ring2", 0, -60);
        Check(Math.Abs(SceneData.Number(box["rotation"]![2]) - 45) < .1f, "Ctrl encaixa a rotação a cada 15 graus");
        ModifierKeys = Keys.None;
        box["rotation"] = Coordinates(Vector3.Zero); box["position"] = Coordinates(Vector3.Zero);
        ClickWidget("Rect"); DrawFrame();
        var fixedCorner = Vector3.Transform(new Vector3(-.5f, -.5f, 0), SceneData.Transform(box));
        Drag("rect1:1", 33, -32);
        var fixedAfter = Vector3.Transform(new Vector3(-.5f, -.5f, 0), SceneData.Transform(box));
        Check(Vector3.Distance(fixedCorner, fixedAfter) < .001f, "Canto oposto preservado");
        ClickWidget("Move");
        Check(ViewportKey(Keys.W), "W");
        var parent = AddBox("Pai", new Vector3(-3, 0, 0), "", new Vector3(0, 0, 90), new Vector3(2, 3, 1));
        var child = AddBox("Filho", new Vector3(.75f, 0, 0), "Pai");
        PickFromViewport("Filho", false); DrawFrame();
        var before = World(child); Drag("Move0", 57, 45); var diff = World(child) - before;
        Check(Math.Abs(diff.X - 1) < .03f && Math.Abs(diff.Y) < .001f, "Mover filho de pai girado e escalado");
        PickManyFromViewport(["A", "Filho", "Pai"], false); DrawFrame();
        var positions = new[] { box, parent, child }.Select(World).ToArray();
        var local = SceneData.Vec(child["position"]);
        step = commits;
        Drag("Move1", 0, -30);
        var moved = new[] { box, parent, child }.Select(World).Zip(positions, (a, b) => a - b).ToArray();
        Check(moved.All(v => Math.Abs(v.Y - .52f) < .02f && Math.Abs(v.X) < .01f), "Movimento de grupo");
        Check(commits == step + 1 && SceneData.Vec(child["position"]) == local, "Filho não deslocado duas vezes");
        box["locked"] = true;
        PickFromViewport("A", false); DrawFrame();
        Check(handles.Count == 0, "Bloqueados");
        box["locked"] = false; gpu.Hidden.Add("A"); DrawFrame();
        Check(handles.Count == 0, "Ocultos");
        gpu.Hidden.Clear();
        PickFromViewport("", false); DrawFrame();
        Press(new(92, 99)); Motion(new(616, 463)); SaveShot("marquee"); EndEditDrag();
        Check(SelectedIds.Count == 3, "Retângulo de seleção");
        var untouched = project.ToJsonString(); busy = true;
        Press(new(400, 291)); Motion(new(460, 336)); EndEditDrag(); busy = false;
        Check(project.ToJsonString() == untouched, "Bloqueio em segundo plano");
        LoadModel("space");
        var cube = AddBox("Box", Vector3.Zero);
        PickFromViewport("Box", false); FocusSelection(); DrawFrame();
        var start = World(cube); Drag("Move2", 0, 42);
        Check(Math.Abs((World(cube) - start).Z) > .01f, "Eixo Z");
        ClickWidget("Camera"); ClickWidget("Salvar vista inicial");
        var saved = EyePose(); lens = null; ResetViewCamera();
        Check(EyePose() == saved, "Salvar e reabrir vista inicial");
        Check(ViewportKey(Keys.Control | Keys.Shift | Keys.F), "Atalho alinhar");
        var current = EyePose(); lens = null;
        Check(Vector3.Distance(EyePose().Translation, current.Translation) < .01f, "Alinhar câmera");
        var cameraEntity = scene.Objects("entities").First(e => e["camera"] != null);
        var beforeDraft = project.ToJsonString();
        var initialPose = DisplayCameraPose(cameraEntity);
        var draft = cameraEntity.DeepClone().AsObject();
        draft["position"] = Coordinates(SceneData.Vec(cameraEntity["position"]) + Vector3.UnitX);
        transformDrafts = new() { [cameraEntity] = draft };
        transformSample++;
        var duringDraft = DisplayCameraPose(cameraEntity);
        Check(Vector3.Distance(duringDraft.Eye, initialPose.Eye + Vector3.UnitX) < .001f &&
              duringDraft.Turn == initialPose.Turn, "A prévia responde ao arrasto do Inspetor");
        transformDrafts = null;
        Check(DisplayCameraPose(cameraEntity) == initialPose && project.ToJsonString() == beforeDraft,
            "Cancelar o arrasto restaura a prévia sem editar a cena");
        foreach (var key in new[] { "archipelago", "boreal", "doors", "orbit", "stars" })
            CheckExample(key);
        CheckPlanarNavigation();
        CheckFollowNavigation();
        Console.WriteLine($"{assertions} verificações de cena");
    }

    void CheckExample(string key)
    {
        LoadModel(key);
        var before = project.ToJsonString();
        var index = 0;
        foreach (var model in project.Objects("scenes"))
        {
            scene = model;
            selection.Clear();
            selected = "";
            ResetViewport();
            ResetViewCamera();
            SaveShot($"{key}-{++index}");
            Check(gpu!.DrawCount > 0 && gpu.TriangleCount > 0, $"Geometria em {key}");
            var item = scene.Objects("entities").First(e => e.B("active", true) && !e.B("locked") && e["mesh"] != null);
            PickFromViewport(item.S("id"), false);
            FocusSelection();
            DrawFrame();
            Check(handles.Any(h => h.Key == "pivot"), $"Alças em {key}");
            Drag("pivot", 31, -15, true);
            var previousEye = EyePose();
            Press(new(450, 343), MouseButtons.Middle);
            Motion(new(468, 340), MouseButtons.Middle);
            EndEditDrag();
            Check(EyePose().Translation != previousEye.Translation, $"Pan em {key}");
            Check(ViewportKey(Keys.NumPad5) && ViewportKey(Keys.Home), $"Projeção em {key}");
            DrawFrame();
            Check(project.ToJsonString() == before, $"Navegação sem modificar {key}");
            Console.WriteLine($"OK   {project.S("name")} · {scene.S("name")}");
        }
    }
}
