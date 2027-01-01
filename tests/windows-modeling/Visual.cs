// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void VisualChecks(ModelingMesh tower)
    {
        ModelingSave? accepted = null;
        var source = new ModelingSource(tower, "Torre", selectedAsset, 1, "");
        using var editor = new ModelingEditor(source, scene.S("id"), ActiveEntity, warp,
            request => { accepted = request; return Task.CompletedTask; });
        editor.StartPosition = FormStartPosition.Manual;
        editor.Location = new(-16000, -16000);
        editor.ClientSize = new(1260, 764);
        editor.Show();
        Application.DoEvents();
        var view = editor.View;
        var doc = editor.Document;
        void Shot(string name)
        {
            Application.DoEvents(); editor.Refresh();
            using var bitmap = new Bitmap(editor.Width, editor.Height);
            editor.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            using var shot = view.Snapshot();
            if (name is "editor" or "manipulador") shot.Save("vista-" + name + ".png", ImageFormat.Png);
            var origin = view.PointToScreen(Point.Empty);
            using var g = Graphics.FromImage(bitmap);
            g.DrawImageUnscaled(shot, origin.X - editor.Left, origin.Y - editor.Top);
            bitmap.Save(name + ".png", ImageFormat.Png);
            Check(!shot.GetPixel(view.Width / 2, view.Height / 2).Equals(shot.GetPixel(2, 2)), name + " quadro visível");
        }
        editor.Shortcut(Keys.T);
        Shot("editor");
        editor.Page(1); Shot("formas");
        editor.Page(2); Shot("cores");
        editor.Page(0);
        editor.ClientSize = new(990, 584);
        Shot("compacta");
        editor.ClientSize = new(1260, 764);
        editor.ChooseShape(0);
        editor.Shape(false);
        Check(doc.Current.Mesh.Faces.Length == 6, "Trocar por cubo");
        view.Frame(true); view.Refresh();
        Point PointAt(Vector3 position)
        {
            var point = view.Camera.Screen(position);
            return new((int)point.X, (int)point.Y);
        }
        void Drag(Point a, Point b, Keys keys = Keys.None, MouseButtons button = MouseButtons.Left, bool cancel = false)
        {
            view.Begin(a, button, keys);
            view.Motion(b, keys);
            view.Finish(b, keys, cancel);
            view.Refresh();
        }
        var center = new Point(view.Width / 2, view.Height / 2);
        var front = PointAt(new(0, 0, .5f));
        Check(view.Depth.FaceAt(front) == 0 && view.Depth.FaceAt(center) == 0, "Face frontal mais próxima");
        Check(view.Depth.FaceAt(PointAt(new(0, .5f, 0))) == 4, "Face superior sob o cursor");
        Drag(front, front);
        Check(doc.Current.Selected.SetEquals([0]), "Selecionar face pelo cursor");
        var top = PointAt(new(0, .5f, 0));
        Drag(top, top, Keys.Shift);
        Check(doc.Current.Selected.SetEquals([0, 4]), "Seleção com Shift");
        Drag(top, top, Keys.Control);
        Check(doc.Current.Selected.SetEquals([0]), "Alternar seleção com Ctrl");
        editor.Shortcut(Keys.S);
        var a = PointAt(doc.Current.Bounds().Pivot);
        var unit = view.Camera.Pixels(UnitY);
        var start = new Point(a.X + (int)(66 * unit.X), a.Y + (int)(66 * unit.Y));
        Drag(start, new(start.X, start.Y - 70));
        Check(doc.Current.Bounds().Pivot.Y > 0 && Math.Abs(doc.Current.Bounds().Pivot.X) < .0001f &&
            Math.Abs(doc.Current.Bounds().Pivot.Y * 10 - MathF.Round(doc.Current.Bounds().Pivot.Y * 10)) < 1e-5,
            "Mover em Y com encaixe");
        editor.Shortcut(Keys.Control | Keys.Z);
        Check(Math.Abs(doc.Current.Bounds().Pivot.Y) < 1e-6f, "Desfazer pela tecla");
        editor.Shortcut(Keys.T);
        var v = Vector2.Normalize(view.Camera.Pixels(UnitZ));
        Drag(a, new(a.X + (int)(100 * v.X), a.Y + (int)(100 * v.Y)));
        Check(doc.Current.Mesh.Faces.Length == 10 && doc.Current.Bounds().Pivot.Z > .5f, "Extrudar pelo centro");
        editor.Shortcut(Keys.B);
        a = PointAt(doc.Current.Bounds().Pivot);
        Drag(a, new(a.X + 47, a.Y));
        Check(doc.Current.Mesh.Faces.Length == 14, "Arrastar recuo");
        editor.Shortcut(Keys.R);
        a = PointAt(doc.Current.Bounds().Pivot);
        var radius = doc.Current.Bounds().Radius;
        Drag(a, new(a.X - 22, a.Y));
        Check(doc.Current.Bounds().Radius < radius, "Escala uniforme");
        editor.Shortcut(Keys.E);
        a = PointAt(doc.Current.Bounds().Pivot);
        var before = doc.Current.Mesh;
        Drag(a, new(a.X + 29, a.Y), cancel: true);
        Check(ReferenceEquals(before, doc.Current.Mesh), "Cancelar gesto de rotação");
        Drag(a, new(a.X + 29, a.Y));
        Check(!ReferenceEquals(before, doc.Current.Mesh), "Girar em tela");
        Shot("manipulador");
        editor.Shortcut(Keys.W);
        editor.Shortcut(Keys.D2);
        Check(doc.Current.Mode == ModelingMode.Vertex && doc.Current.Selected.Count == 4, "Modo de vértice");
        editor.Shortcut(Keys.Home); view.Refresh();
        var pointId = Enumerable.Range(0, view.Depth.Projected.Length)
            .First(i => view.Depth.Visible(view.Depth.Projected[i], false));
        var hit = PointAt(doc.Current.Mesh.Points[pointId]);
        Check(view.Depth.Pick(ModelingMode.Vertex, hit, false) == pointId, "Picking de vértice");
        editor.Shortcut(Keys.D3);
        Check(doc.Current.Mode == ModelingMode.Edge && doc.Current.Selected.Count == 4, "Modo de arestas");
        editor.Shortcut(Keys.Escape);
        int edgeId = Array.FindIndex(doc.Current.Mesh.Edges, e =>
            view.Depth.Visible((view.Depth.Projected[e.A] + view.Depth.Projected[e.B]) / 2, false));
        var edge = doc.Current.Mesh.Edges[edgeId];
        hit = PointAt((doc.Current.Mesh.Points[edge.A] + doc.Current.Mesh.Points[edge.B]) * .5f);
        Drag(hit, hit);
        Check(doc.Current.Selected.SetEquals([edgeId]), "Picking de aresta");
        editor.Shortcut(Keys.D4);
        editor.Shortcut(Keys.X);
        Drag(new(30, 100), new(view.Width - 25, view.Height - 25));
        Check(doc.Current.Selected.Count == doc.Current.Mesh.Faces.Length, "Seleção retangular com raio X");
        editor.Shortcut(Keys.C);
        view.Tint = 0xad4528;
        int face = view.Depth.FaceAt(center);
        var oldColor = doc.Current.Mesh.Faces[face].Rgb;
        Drag(center, center);
        Check(doc.Current.Mesh.Faces[face].Rgb == view.Tint, "Pintar no viewport");
        editor.Shortcut(Keys.Control | Keys.Z);
        Check(doc.Current.Mesh.Faces[face].Rgb == oldColor, "Desfazer pincelada");
        float yaw = view.Camera.Yaw;
        Drag(center, new(center.X + 31, center.Y + 16), button: MouseButtons.Right);
        Check(view.Camera.Yaw != yaw, "Órbita");
        var target = view.Camera.Target;
        Drag(center, new(center.X + 50, center.Y), button: MouseButtons.Middle);
        Check(view.Camera.Target != target, "Pan");
        editor.Shortcut(Keys.NumPad7); view.Refresh();
        Check(view.Camera.Ortho && Dot(view.Camera.Facing, UnitY) > .999f, "Vista superior ortográfica");
        editor.Shortcut(Keys.NumPad5);
        Check(!view.Camera.Ortho, "Alternar projeção");
        editor.Shortcut(Keys.Space);
        Check(view.Clean, "Prévia sem controles");
        editor.Shortcut(Keys.Space);
        editor.Shortcut(Keys.NumPad1);
        editor.Shortcut(Keys.Home);
        editor.Shortcut(Keys.D1);
        Check(doc.Current.Mode == ModelingMode.Object && doc.Current.PointIds().Count == doc.Current.Mesh.Points.Length, "Objeto inteiro");
        editor.Hide();
        editor.DialogResult = DialogResult.OK;
        Check(accepted == null, "Nenhuma gravação implícita");
        ModalChecks(source);

        using var panel = new Panel { Size = new(640, 480) };
        using var renderer = new SceneRenderer(panel.Handle, panel.Width, panel.Height, Path.Combine(Root, "Shaders"), warp);
        string? warning = null;
        renderer.Warning += message => warning = message;
        var level = JsonNode.Parse("""
            {"mode":"3D","ambient":"#d4e5fa","background":"#272b32","power":1.4,"entities":[
                {"id":"sun","position":[-2,4,3],"light":{"type":"sun","power":2.2}}
            ]}
            """)!.AsObject();
        level.A("entities").Add(ActiveEntity!.DeepClone());
        var lens = JsonNode.Parse("""{"position":[0,1.9,6],"camera":{"projection":"perspective","fov":42}}""")!.AsObject();
        renderer.Render(project, level, 0, cameraOverride: lens);
        using var frame = renderer.Capture();
        frame.Save("jogo.png", ImageFormat.Png);
        Check(warning == null && renderer.TriangleCount == tower.Triangles.Length, "Triângulos no renderizador da cena " + warning);
        Check(frame.GetPixel(320, 240) != frame.GetPixel(1, 1), "GLB visível na cena");
        if (warp)
            foreach (var imageName in new[] { "vista-editor.png", "vista-manipulador.png", "jogo.png" })
                CompareIfAvailable(imageName);
    }
}
