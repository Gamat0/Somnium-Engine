// SPDX-License-Identifier: MIT
using System.Numerics;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Referência independente da conversão em quaternion do renderizador.
    static Matrix4x4 CameraReference(Vector3 angles)
    {
        var r = angles * (MathF.PI / 180);
        return Matrix4x4.CreateRotationZ(r.Z) * Matrix4x4.CreateRotationX(r.X) * Matrix4x4.CreateRotationY(r.Y);
    }

    static bool SameCamera(Matrix4x4 actual, Matrix4x4 expected) =>
        Vector3.Distance(actual.Translation, expected.Translation) < 3e-5f &&
        Vector3.Distance(Vector3.TransformNormal(-Vector3.UnitZ, actual), Vector3.TransformNormal(-Vector3.UnitZ, expected)) < 3e-5f &&
        Vector3.Distance(Vector3.TransformNormal(Vector3.UnitY, actual), Vector3.TransformNormal(Vector3.UnitY, expected)) < 3e-5f;

    async Task VerifyCameraTransform(Action<bool, string> check)
    {
        if (test == null || !CanEdit) throw new InvalidOperationException("Use a verificação isolada sem Play.");
        foreach (bool child in new[] { true, false })
        {
            string variant = child ? "Filha de Player" : "Sem pai";
            var data = Read(Library("space.somnium"));
            data["id"] = Id();
            var level = data.Item("scenes", data.S("start"))!;
            string main = level.S("camera"), parentId = Id();
            var parent = Catalog["entity"]!.DeepClone().AsObject();
            parent["id"] = parentId;
            parent["name"] = "Player";
            parent["scale"] = new JsonArray(1, 2, 1);
            level.A("entities").Add(parent);
            var camera = level.Item("entities", main)!;
            camera["parent"] = child ? parentId : "";
            camera["position"] = new JsonArray(0, .24527094, -.5249248);
            camera["rotation"] = new JsonArray(0, 0, 0);
            var expected = camera.DeepClone().AsObject();
            var originalParent = parent.DeepClone();

            void InspectCamera(JsonObject source, string? path = null)
            {
                LoadProject(source, path);
                ViewTab(true);
                PickEntity(main);
                expanded.Add("transform");
                DrawFrame();
            }
            InspectCamera(data);
            Matrix4x4 Pose(int axis = -1, double degrees = 0)
            {
                var angles = SceneData.Vec(expected["rotation"]);
                if (axis >= 0) angles[axis] = (float)degrees;
                var pose = CameraReference(angles);
                pose.Translation = SceneData.Vec(expected["position"]) * (child ? new Vector3(1, 2, 1) : Vector3.One);
                return pose;
            }
            bool Matches() => ViewingGame && game == null && scene.S("camera") == main && selected == main &&
                SameCamera(gpu!.MeasuredCamera(), Pose()) && SameCamera(SceneData.Transform(CameraOverride(ActiveEntity!)), Pose()) &&
                JsonNode.DeepEquals(ActiveEntity, expected) && JsonNode.DeepEquals(scene.Item("entities", parentId), originalParent);
            check(Matches(), variant + " · Câmera principal na aba Jogo sem Play");

            using var image = new Bitmap(details.Width, details.Height);
            Point Field(int axis, bool grip)
            {
                details.DrawToBitmap(image, details.ClientRectangle);
                string label = "Rotação " + "XYZ"[axis];
                var hit = details.Targets.LastOrDefault(t => t.Slide != null && t.Click != null &&
                    t.Tip.StartsWith(label + "  ·", StringComparison.Ordinal))
                    ?? throw new InvalidDataException("Campo ausente no Inspetor · " + label);
                var r = hit.Area;
                return new Point(r.Left + (grip ? 5 : r.Width / 2), r.Top + r.Height / 2);
            }
            double Angle(int axis) => TransformNumber(expected["rotation"]![axis]);
            void EnterAngle(int axis, double degrees)
            {
                details.Exercise(Field(axis, false));
                var field = activeField ?? throw new InvalidDataException("A edição da rotação não abriu.");
                Expect(TryValue(field.Text, out double before) && before == Angle(axis),
                    $"{variant} · O Inspetor exibe {field.Text} em vez de {Angle(axis)} no eixo {"XYZ"[axis]}");
                field.SelectAll();
                field.SelectedText = degrees.ToString("0.######", CultureInfo.InvariantCulture).Replace('.', ',');
                details.Focus();
                if (activeField != null) view.Focus();
                Expect(activeField == null, "A edição da rotação não terminou.");
            }
            void Edit(int axis, double degrees, bool drag, bool history = false)
            {
                double before = Angle(axis);
                int start = revision;
                string label = $"{variant} · {(drag ? "Arrastar" : "Digitar")} {"XYZ"[axis]} de {before}° a {degrees}°";
                if (drag)
                {
                    var from = Field(axis, true);
                    int dx = (int)Math.Round((degrees - before) * (ModifierKeys.HasFlag(Keys.Shift) ? 10 : 100));
                    // Também ultrapassar o limiar de arrasto se Shift reduzir o percurso a um pixel.
                    details.Exercise(from, new Point(from.X + dx, from.Y + 4), () =>
                    {
                        DrawFrame();
                        check(slidingValue == degrees && revision == start && JsonNode.DeepEquals(ActiveEntity, expected) &&
                            SameCamera(gpu!.MeasuredCamera(), Pose(axis, degrees)) &&
                            SameCamera(SceneData.Transform(CameraOverride(ActiveEntity!)), Pose(axis, degrees)),
                            label + " · A vista acompanha o arrasto antes de gravar");
                    });
                }
                else EnterAngle(axis, degrees);
                expected["rotation"]![axis] = degrees;
                DrawFrame();
                check(Matches() && activeField == null && slidingField == "" && transformDrafts == null && revision == start + (before == degrees ? 0 : 1),
                    label + " preserva os outros eixos, a posição, a escala e o Player");
                if (!history) return;
                History(false);
                expected["rotation"]![axis] = before;
                DrawFrame();
                check(Matches(), label + " · Desfazer em uma etapa");
                History(true);
                expected["rotation"]![axis] = degrees;
                DrawFrame();
                check(Matches(), label + " · Refazer em uma etapa");
            }

            foreach (int sign in new[] { 1, -1 })
            {
                foreach (double angle in new[] { .0001, 5.476, 5.4761, 5.476, .0001, 0 })
                    Edit(0, sign * angle, false);
                Edit(0, sign * 5.4, false, history: true);
                Edit(0, sign * 5.5, true, history: true);
                Edit(0, sign * 5.4, true);
                Edit(0, sign * 5.5, false);
                Edit(0, sign * 5.4, false);
                Edit(0, sign * 5.4, false);
            }
            for (int axis = 0; axis < 3; axis++)
                foreach (int limit in new[] { 90, -90, 180, -180 })
                {
                    // Termine com três valores distintos para detectar trocas de eixo ao reabrir.
                    double step = Math.Sign(limit) * (axis + 3) / 10d;
                    Edit(axis, limit - step, false);
                    Edit(axis, limit, true);
                    Edit(axis, limit + step, true);
                }

            string file = Path.Combine(test, child ? "camera-player.somnium" : "camera-sem-pai.somnium");
            SavePortable(file);
            InspectCamera(Read(file), file);
            check(Matches() && undo.Count == 0 && redo.Count == 0, variant + " · Reabrir com a transformação local intacta");
            for (int axis = 0; axis < 3; axis++) Edit(axis, Angle(axis), false);
            check(undo.Count == 0 && !unsavedProject, variant + " · Repetir a rotação não cria alterações");
        }
        await VerifyCameraHierarchy(check);
        VerifyLiveTransform(check);
    }

    void VerifyLiveTransform(Action<bool, string> check)
    {
        LoadProject(Read(Library("space.somnium")));
        ViewTab(false);
        CreateEntity("box");
        string box = selected;
        ActiveEntity!["position"] = new JsonArray(.123456789, .123456789, 0);
        ActiveEntity!["rotation"] = new JsonArray(0, 0, 0);
        ActiveEntity!["scale"] = new JsonArray(2, 3, 4);
        CreateEntity("empty");
        string child = selected;
        ActiveEntity!["parent"] = box;
        ActiveEntity!["position"] = new JsonArray(1, 1, 1);
        PickEntity(box);
        expanded.Add("transform");
        details.Offset = 0;
        using var image = new Bitmap(details.Width, details.Height);
        Point Field(string key, int axis, bool grip)
        {
            details.DrawToBitmap(image, details.ClientRectangle);
            string label = TitleOf(key) + " " + "XYZ"[axis] + "  ·";
            var r = details.Targets.Last(t => t.Slide != null && t.Tip.StartsWith(label, StringComparison.Ordinal)).Area;
            return new Point(r.Left + (grip ? 5 : r.Width / 2), r.Top + r.Height / 2);
        }
        bool Visible(JsonObject expected)
        {
            DrawFrame();
            var world = SceneData.Transform(expected);
            return gpu!.ResolvedPosition(child) is { } pos && Vector3.Distance(pos, Vector3.Transform(Vector3.One, world)) < 1e-5f
                && ViewportRoots().Single().World == world;
        }
        void Drag(string key, int axis, bool grip)
        {
            string label = TitleOf(key) + " " + "XYZ"[axis];
            var from = Field(key, axis, grip);
            var before = project.ToJsonString();
            var expected = ActiveEntity!.DeepClone().AsObject();
            int start = revision, count = undo.Count;
            double initial = TransformNumber(expected.A(key)[axis]);
            Point At(int dx) => new(from.X + dx, from.Y);
            void Sample(int dx)
            {
                double value = initial + dx * (ModifierKeys.HasFlag(Keys.Shift) ? .1 : .01);
                expected.A(key)[axis] = value;
                if (key == "scale") expected[key] = new JsonArray(value / 2, value * .75, value);
                check(needsFrame && Visible(expected) && project.ToJsonString() == before && revision == start && undo.Count == count,
                    $"{label} · Cena, filho e gizmo acompanham o arrasto em {dx} px antes de soltar");
            }
            details.Exercise(from, At(10), () =>
            {
                Sample(10);
                details.DrawToBitmap(image, details.ClientRectangle);
                details.ExerciseMove(At(30));
                Sample(30);
            });
            check(Visible(expected) && JsonNode.DeepEquals(ActiveEntity, expected) && transformDrafts == null &&
                slidingField == "" && undo.Count == count + 1 && revision == start + 1, label + " · Soltar registra uma edição");
            History(false);
            check(project.ToJsonString() == before && Visible(ActiveEntity!), label + " · Desfazer preserva precisão");
            History(true);
            check(JsonNode.DeepEquals(ActiveEntity, expected) && Visible(expected), label + " · Refazer recupera a última amostra");
        }
        bool linked = proportionalScale;
        try
        {
            Drag("position", 0, true);
            Drag("rotation", 1, false);
            proportionalScale = true;
            Drag("scale", 2, true);
            foreach (string cancel in new[] { "Esc", "Perda de captura", "Volta à origem" })
            {
                var from = Field("position", 1, false);
                string before = project.ToJsonString();
                int start = revision, count = undo.Count;
                details.Exercise(from, new Point(from.X + 12, from.Y), () =>
                {
                    Expect(transformDrafts != null, "Prévia antes de cancelar");
                    if (cancel == "Esc") Down(this, new KeyEventArgs(Keys.Escape));
                    else if (cancel == "Perda de captura") details.Capture = false;
                    else details.ExerciseMove(from);
                });
                check(transformDrafts == null && slidingField == "" && revision == start && undo.Count == count &&
                    before == project.ToJsonString() && Visible(ActiveEntity!), cancel + " · Restaurar a cena sem arredondar o eixo");
            }

            CreateEntity("box");
            string peer = selected;
            ActiveEntity!["position"] = new JsonArray(-3, 2, 0);
            CreateEntity("empty");
            string locked = selected;
            ActiveEntity!["locked"] = true;
            ActiveEntity!["position"] = new JsonArray(7, 0, 0);
            PickManyFromViewport([peer, locked, box], false);
            string original = project.ToJsonString();
            int steps = undo.Count;
            var grip = Field("position", 0, true);
            float x = (float)(TransformNumber(ActiveEntity!["position"]![0]) + (ModifierKeys.HasFlag(Keys.Shift) ? 2 : .2));
            bool GroupMatches()
            {
                DrawFrame();
                return gpu!.ResolvedPosition(box)?.X == x && gpu.ResolvedPosition(peer)?.X == x &&
                    gpu.ResolvedPosition(locked)?.X == 7;
            }
            details.Exercise(grip, new Point(grip.X + 20, grip.Y), () =>
                check(GroupMatches() && project.ToJsonString() == original, "Prévia em grupo mantém o objeto bloqueado"));
            check(GroupMatches() && undo.Count == steps + 1, "Soltar confirma o grupo em uma etapa");
            History(false);
            check(project.ToJsonString() == original, "Desfazer recupera os valores mistos do grupo");
        }
        finally { proportionalScale = linked; }
    }

    async Task VerifyCameraHierarchy(Action<bool, string> check)
    {
        var data = Read(Library("space.somnium"));
        var level = data.Item("scenes", data.S("start"))!;
        var camera = level.Item("entities", level.S("camera"))!;
        var arm = Catalog["entity"]!.DeepClone().AsObject();
        var root = arm.DeepClone().AsObject();
        root["id"] = Id(); arm["id"] = Id();
        root["name"] = "Raiz"; arm["name"] = "Player";
        root["rotation"] = new JsonArray(-28, 11, 31); root["scale"] = new JsonArray(2, 1, .5);
        arm["rotation"] = new JsonArray(19, -48, 8); arm["scale"] = new JsonArray(1, 2, 1);
        arm["parent"] = root.S("id");
        level.A("entities").Add(arm); level.A("entities").Add(root);
        camera["position"] = new JsonArray(.125, .45, -1);
        camera["parent"] = arm.S("id");
        LoadProject(data);
        PickEntity(camera.S("id"));
        ViewTab(false);
        var edit = EditingCamera();
        edit["position"] = new JsonArray(-8, 7, 15);
        string prior = edit.ToJsonString();
        var parentRotation = CameraReference(new(19, -48, 8)) * CameraReference(new(-28, 11, 31));
        Matrix4x4 expected = default;
        foreach (float pitch in new[] { 0, 5.476f, 5.4761f, 24, 89.999f, 90, 90.001f, -90, -180, 180, 360, 6 })
        {
            var angles = new Vector3(pitch, 38, -13);
            camera["rotation"] = Coordinates(angles);
            expected = CameraReference(angles) * parentRotation;
            expected.Translation = (SceneData.Transform(camera) * SceneData.Transform(arm) * SceneData.Transform(root)).Translation;
            ViewTab(false); DrawFrame();
            check(cameraRenderer != null && cameraImage != null && SameCamera(cameraRenderer.MeasuredCamera(), expected)
                && SameCamera(gpu!.MeasuredCamera(), SceneData.Transform(edit)), $"Miniatura · hierarquia inclinada em {pitch}° sem mover a Cena");
            ViewTab(true); DrawFrame();
            check(SameCamera(gpu!.MeasuredCamera(), expected), $"Jogo · posição e base mundial em {pitch}° com dois ancestrais");
            var shot = DirectorShot.Capture(scene, camera, 0);
            static Vector3 V(double[] a) => new((float)a[0], (float)a[1], (float)a[2]);
            var recorded = CameraReference(V(shot.Rotation));
            recorded.Translation = V(shot.Position);
            check(SameCamera(recorded, expected), $"Capturar tomada em {pitch}° sob dois ancestrais");
        }
        var pointer = gamePointer;
        string snapshot = project.ToJsonString();
        try
        {
            gamePointer = new GamePointer(new TestGameCursor());
            await StartGame();
            await game!.TickAsync(1, input);
            DrawFrame();
            check(ViewingGame && SameCamera(gpu!.MeasuredCamera(), expected), "Play mantém a orientação da câmera filha");
        }
        finally
        {
            if (game != null) Stop();
            gamePointer = pointer;
        }
        ViewTab(false); DrawFrame();
        check(lens?.ToJsonString() == prior && project.ToJsonString() == snapshot && SameCamera(gpu!.MeasuredCamera(), SceneData.Transform(edit)),
            "Stop mantém o documento e a câmera da Cena");
        AlignSceneCamera(camera);
        ViewTab(true); DrawFrame();
        check(SameCamera(gpu!.MeasuredCamera(), SceneData.Transform(edit)), "Alinhar a câmera de jogo sem herdar o cisalhamento dos ancestrais");
    }
}
