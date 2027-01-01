// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal static partial class AuthoringChecks
{
    static void CheckColliderWindow(string baseDir, JsonObject original)
    {
        var project = Copy(original);
        var scene = First(project);
        scene["mode"] = "3D";
        scene["name"] = "Colisores orientados";
        scene["entities"] = new JsonArray();
        var floor = Entity(scene, "Piso");
        floor["position"] = new JsonArray(0, -.2, 0);
        floor["scale"] = new JsonArray(12, .4, 10);
        floor["mesh"]!["color"] = "#52616e";
        floor["collider"] = Default("collider");
        var cube = Entity(scene, "Cubo");
        cube["position"] = new JsonArray(-1.65, 2.2, 0);
        cube["rotation"] = new JsonArray(19, 33, 22);
        cube["scale"] = new JsonArray(2.4, 2.4, 2.4);
        cube["mesh"]!["color"] = "#507bdc";
        cube["collider"] = Default("collider");
        var block = Entity(scene, "Rampa");
        block["position"] = new JsonArray(1.85, 1.3, 0);
        block["rotation"] = new JsonArray(0, 0, -28);
        block["scale"] = new JsonArray(3, .8, 1);
        block["mesh"]!["color"] = "#365bc0";
        block["collider"] = Default("collider");
        using var editor = new PhysicsEditor(project, scene, Catalog, floor.S("id"),
            null, true, Path.Combine(baseDir, "Runtime"))
        {
            StartPosition = FormStartPosition.Manual, Location = new Point(-16000, -16000)
        };
        Exception? error = null;
        editor.Shown += (_, _) => editor.BeginInvoke(new Action(() =>
        {
            try { editor.CheckColliderFrame(); }
            catch (Exception failure) { error = failure; }
            finally { editor.Close(); }
        }));
        Application.Run(editor);
        if (error != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
    }

    internal static void CheckColliderOrientation()
    {
        var obj = new JsonObject
        {
            ["id"] = "box", ["position"] = new JsonArray(2, 5, -1), ["rotation"] = new JsonArray(33, 21, -42),
            ["scale"] = new JsonArray(-2, 3, 4),
            ["collider"] = new JsonObject
            {
                ["shape"] = "box", ["size"] = new JsonArray(1, 1, 1), ["sensor"] = true,
                ["offset"] = new JsonArray(0, 0, 0)
            }
        };
        var scene = new JsonObject { ["mode"] = "3D", ["gravity"] = -10, ["entities"] = new JsonArray(obj) };
        var bounds = PhysicsBounds.Read(obj, false);
        using var pen = new Pen(Color.Green);
        List<Vector3> vertices = [];
        void Line(Pen _, Vector3 a, Vector3 b) { vertices.Add(a); vertices.Add(b); }
        PhysicsOverlay.Wire(pen, bounds, false, Line);
        Verify(bounds.Sensor && vertices.Count == 24, "Sensor inclinado com doze arestas");
        var mesh = SceneData.Transform(obj);
        for (int i = 0; i < 8; ++i)
        {
            var corner = new Vector3((i & 1) - .5f, ((i >> 1) & 1) - .5f, ((i >> 2) & 1) - .5f);
            var target = Vector3.Transform(corner, mesh);
            Verify(vertices.Count(v => Vector3.Distance(v, target) < .00001f) == 3, "Canto mundial do cubo XYZ " + i);
        }
        var model = new PhysicsModel(scene, new JsonObject(), "box");
        foreach (bool top in new[] { false, true })
        {
            var delta = top ? new Vector3(.4f, 0, .3f) : new Vector3(.4f, -.2f, 0);
            model.Drag(0, Vector3.Zero, bounds.Half, delta, top);
            var moved = PhysicsBounds.Read(model.Target!, false);
            Verify(Vector3.Distance(moved.Center, bounds.Center + delta) < .0001f, "Centro local sem reescalar");
            model.History(false);
            foreach (int handle in new[] { 1, 2, 4 })
            {
                int axis = PhysicsBounds.HandleAxis(handle, top);
                model.Drag(handle, Vector3.Zero, bounds.Half, bounds.ProjectedAxis(axis, top) * .3f, top);
                var expected = bounds.Half;
                expected[axis] += .3f;
                Verify(Vector3.Distance(PhysicsBounds.Read(model.Target!, false).Half, expected) < .0001f,
                    "Redimensionar no eixo local projetado " + axis);
                model.History(false);
            }
        }
        Verify(!model.Modified, "Desfazer arrastos de corpo inclinado");
        obj["rotation"] = new JsonArray(0, 0, 90);
        obj["collider"]!["offset"] = new JsonArray(1, 0, 0);
        var pose = PhysicsBounds.Read(obj, false, (new Vector3(10, 0, 3), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2)));
        Verify(Vector3.Distance(pose.Center, new Vector3(10, 0, 2)) < .00001f, "Centro segue a pose de apresentação");
        var planar = PhysicsBounds.Read(obj, true);
        vertices.Clear();
        PhysicsOverlay.Wire(pen, planar, true, Line);
        Verify(vertices.Count == 8 && Vector3.Distance(planar.Center, new Vector3(2, 6, -1)) < .00001f &&
            vertices.All(v => Math.Abs(Math.Abs(v.X - 2) - 1.5) < .00001 && Math.Abs(Math.Abs(v.Y - 6) - 1) < .00001),
            "Caixa 2D e centro giram em Z");
        obj["collider"]!["shape"] = "capsule";
        obj["collider"]!["capsuleAxis"] = "y";
        foreach (bool flat in new[] { true, false })
        {
            vertices.Clear();
            PhysicsOverlay.Wire(pen, PhysicsBounds.Read(obj, flat), flat, Line);
            Verify(Math.Abs(vertices.Max(v => v.X) - 3.5) < .00001 && Math.Abs(vertices.Max(v => v.Y) - 7) < .00001,
                "Extremos da cápsula girada " + (flat ? "2D" : "3D"));
        }
    }
}

internal sealed partial class PhysicsEditor
{
    internal void CheckColliderFrame()
    {
        timer.Stop();
        center = new Vector3(0, 1.85f, 0);
        viewSize = 5.8f;
        Render();
        AuthoringChecks.Verify(renderer != null && renderError == null, renderError ?? "Vista 3D indisponível.");
        using var screen = renderer!.Capture();
        using var screenshot = new Bitmap(Width, Height);
        DrawToBitmap(screenshot, new Rectangle(Point.Empty, Size));
        using var canvas = Graphics.FromImage(screenshot);
        var rect = RectangleToScreen(ClientRectangle);
        canvas.DrawImageUnscaled(screen, view.Left + rect.Left - Left, view.Top + rect.Top - Top);
        screenshot.Save("ColliderOrientation.png", System.Drawing.Imaging.ImageFormat.Png);
        Console.WriteLine(Path.GetFullPath("ColliderOrientation.png"));
    }
}
