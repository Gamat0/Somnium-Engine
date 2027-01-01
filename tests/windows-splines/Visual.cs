// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal sealed partial class SplineEditor
{
    internal void TestFields(Action<bool, string> check)
    {
        Page(0);
        var width = scaleBox.Controls.OfType<TextBox>().Single();
        width.Focus(); width.Text = "1,25"; View.Focus();
        check(Document.Current.Knot.Scale == 1.25f, "Aplicar multiplicador local");
        var roll = bank.Controls.OfType<TextBox>().Single();
        roll.Focus(); roll.Text = "-15.5"; View.Focus();
        check(Document.Current.Knot.Roll == -15.5f, "Editar ângulo");
        mode.SelectedIndex = (int)SplineMode.Free;
        check(Document.Current.Knot.Mode == SplineMode.Free, "Trocar tangente pela interface");
        Page(1);
        profiles[1].PerformClick();
        check(State.Path.Shape == SplineShape.Tube && sides.Enabled && !heightBox.Enabled, "Atualizar parâmetros de perfil");
        profiles[0].PerformClick();
        check(State.Path.Shape == SplineShape.Road && stripe.Enabled && !sides.Enabled, "Voltar à estrada");
    }
}

internal sealed partial class Studio
{
    void VisualChecks(SplineCurve textured)
    {
        var source = new SplineSource(SplineCurve.Preset(3), "Circuito", "", 0, "");
        string target = scene.Objects("entities").First(e => e.S("name") == "Marco").S("id");
        SplineSave? savedClip = null;
        using var editor = new SplineEditor(source, project, scene, target, warp, request => { savedClip = request; return Task.CompletedTask; });
        editor.StartPosition = FormStartPosition.Manual;
        editor.Location = new(-16000, -16000);
        editor.ClientSize = new(1270, 774);
        editor.Show();
        Application.DoEvents();
        var view = editor.View; var doc = editor.Document;
        void Shot(string name)
        {
            Application.DoEvents(); editor.Refresh();
            using var bitmap = new Bitmap(editor.Width, editor.Height);
            editor.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            using var shot = view.Snapshot();
            shot.Save("vista-" + name + ".png", ImageFormat.Png);
            var origin = view.PointToScreen(Point.Empty);
            using var g = Graphics.FromImage(bitmap);
            g.DrawImageUnscaled(shot, origin.X - editor.Left, origin.Y - editor.Top);
            bitmap.Save(name + ".png", ImageFormat.Png);
            var background = shot.GetPixel(1, 1);
            int different = 0;
            for (int y = 0; y < shot.Height; y += 8)
                for (int x = 0; x < shot.Width; x += 8)
                    if (shot.GetPixel(x, y) != background) different++;
            Check(different > 100, "Prévia visível " + name);
        }
        Point At(Vector3 p)
        {
            var v = view.Camera.Screen(p);
            return new((int)Math.Round(v.X), (int)Math.Round(v.Y));
        }
        void Drag(Point a, Point b, Keys keys = Keys.None, int clicks = 1, MouseButtons button = MouseButtons.Left, bool cancel = false)
        {
            view.Begin(a, button, keys, clicks); view.Motion(b, keys); view.Finish(b, keys, cancel); view.Refresh();
        }
        view.Select(2); view.Frame(true);
        Shot("editor");
        editor.Page(1); Shot("perfil");
        editor.Page(2);
        editor.SetOutput(SplineOutput.Scatter);
        editor.Placement(p => p with { Copies = 18, Duration = 5, Loop = true, PingPong = true });
        editor.SetTime(.85); editor.Advance(1.5);
        Check(Math.Abs(view.Phase - .85) < .0001, "Prévia retornando");
        editor.Advance(1);
        Check(Math.Abs(view.Phase - .65) < .0001, "Prévia em tempo real");
        Shot("percurso");
        editor.Placement(p => p with { Lateral = 1.2f, Lift = .5f });
        editor.PreviewObject();
        Check(view.ObjectPreview != null, "Amostrar a malha do objeto selecionado");
        view.Moving = false;
        Shot("copias");
        editor.PreviewObject();
        editor.Placement(p => p with { Lateral = 0, Lift = 0 });
        editor.ClientSize = new(1000, 608);
        Shot("compacta");
        editor.ClientSize = new(1270, 774);
        editor.SetOutput(SplineOutput.Scene);
        view.Moving = false;
        editor.TestFields(Check);
        editor.Page(0);
        editor.Edit(_ => new(SplineCurve.Preset(1), 0), true);
        editor.Shortcut(Keys.NumPad7); view.Frame(true); view.Refresh();
        Check(view.Camera.Ortho && Dot(view.Camera.Facing, UnitY) > .999f, "Vista superior");
        var point = doc.Current.Knot.Point;
        var a = At(point);
        Drag(a, new(a.X + 61, a.Y - 28), Keys.Control);
        var moved = doc.Current.Knot.Point;
        Check(moved.Y == point.Y && moved != point &&
            Math.Abs((moved.X - point.X) / view.Step - MathF.Round((moved.X - point.X) / view.Step)) < .0001f, "Arrastar no plano com encaixe");
        editor.Shortcut(Keys.Control | Keys.Z);
        Near(doc.Current.Knot.Point, point, "Desfazer gesto");
        a = At(doc.Current.Knot.Position(SplinePart.Outgoing));
        Drag(a, new(a.X + 26, a.Y + 48));
        Check(doc.Current.Part == SplinePart.Outgoing && doc.Current.Knot.Mode == SplineMode.Aligned, "Arrastar alça automática");
        Check(Math.Abs(doc.Current.Knot.Out.Z) > .2f, "Editar tangente");
        var keep = doc.Current.Knot;
        a = At(keep.Position(SplinePart.Outgoing));
        Drag(a, new(a.X, a.Y + 19), cancel: true);
        Check(keep == doc.Current.Knot, "Cancelar arraste");
        var near = view.Samples.Frames[10].Point;
        a = At(near);
        Drag(a, a, clicks: 2);
        Check(doc.Path.Knots.Length == 3 && doc.Current.Index == 1, "Inserir ponto na curva pelo duplo clique");
        Near(doc.Current.Knot.Point, near, "Posição inserida", .05f);
        editor.Shortcut(Keys.A);
        Drag(new(100, 131), new(100, 131));
        Check(doc.Path.Knots.Length == 4, "Adicionar pelo plano");
        editor.Shortcut(Keys.Delete);
        Check(doc.Path.Knots.Length == 3, "Excluir ponto");
        editor.Shortcut(Keys.W); editor.Shortcut(Keys.Insert);
        Check(doc.Path.Knots.Length == 4, "Dividir pelo teclado");
        int cursor = doc.Current.Index;
        editor.Shortcut(Keys.PageUp);
        Check(doc.Current.Index == cursor - 1, "Ponto anterior");
        float yaw = view.Camera.Yaw;
        Drag(new(100, 100), new(153, 38), button: MouseButtons.Right);
        Check(view.Camera.Yaw != yaw, "Orbitar");
        var focus = view.Camera.Target;
        Drag(new(100, 100), new(108, 135), button: MouseButtons.Middle);
        Check(view.Camera.Target != focus, "Pan");
        editor.Shortcut(Keys.Home); editor.Shortcut(Keys.NumPad5);
        view.Refresh();
        var center = At(doc.Current.Position);
        var direction = view.Camera.Pixels(UnitY);
        var grip = new Point(center.X + (int)(direction.X * 62), center.Y + (int)(direction.Y * 62));
        float height = doc.Current.Position.Y;
        Drag(grip, new(grip.X, grip.Y - 35));
        Check(doc.Current.Position.Y > height, "Eixo vertical livre do plano");
        var prior = doc.Path;
        editor.Shortcut(Keys.D);
        view.Begin(new(140, 290), MouseButtons.Left, Keys.None);
        for (int i = 1; i <= 98; i++)
            view.Motion(new(140 + 6 * i, 290 + (int)Math.Round(100 * Math.Sin(i * .068))), Keys.None);
        view.Finish(new(728, 327), Keys.None);
        Check(doc.Path.Knots.Length is > 4 and < 45 && !doc.Path.Closed, "Traçado à mão livre simplificado");
        editor.Shortcut(Keys.Control | Keys.Z);
        Check(ReferenceEquals(doc.Path, prior), "Desfazer um traçado inteiro");
        editor.Shortcut(Keys.D);
        view.Begin(new(525, 280), MouseButtons.Left, Keys.None);
        for (int i = 1; i <= 72; i++)
            view.Motion(new(405 + (int)Math.Round(120 * Math.Cos(i * Math.PI / 36)),
                280 + (int)Math.Round(120 * Math.Sin(i * Math.PI / 36))), Keys.None);
        view.Finish(new(525, 280), Keys.None);
        Check(doc.Path.Closed && doc.Path.Knots.Length > 6, "Fechar desenho próximo ao início");
        view.Camera.Yaw = -.58f; view.Camera.Pitch = .72f;
        editor.Edit(_ => new(SplineCurve.Preset(4), 3), true);
        editor.Page(1); editor.Shortcut(Keys.P); Shot("tubo");
        editor.Edit(_ => new(SplineCurve.Preset(5), 1), true);
        Shot("fita");
        editor.Edit(_ => new(textured, 1), true);
        Shot("textura");
        editor.Hide();
        editor.DialogResult = DialogResult.OK;
        Check(savedClip == null, "Nenhuma alteração implícita no projeto");

        using var form = new SplineEditor(source, project, scene, target, warp, async request =>
        {
            await Task.Yield(); savedClip = request;
        });
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new(-16000, -16000); form.Opacity = 0;
        form.Shown += (_, _) => form.BeginInvoke(() =>
        {
            form.SetOutput(SplineOutput.Scatter); form.Confirm();
        });
        Check(form.ShowDialog() == DialogResult.OK && savedClip?.Target == SplineOutput.Scatter &&
            savedClip.Placement.EntityId == target, "Aplicar por diálogo assíncrono");

        using var panel = new Panel { Size = new(800, 560) };
        using var renderer = new SceneRenderer(panel.Handle, panel.Width, panel.Height, Path.Combine(Root, "Shaders"), warp);
        string? warning = null;
        renderer.Warning += message => warning = message;
        var level = JsonNode.Parse("""
            {"mode":"3D","ambient":"#d4e5fa","background":"#272b32","power":1.4,"entities":[
                {"id":"sun","position":[-2,4,3],"light":{"type":"sun","power":2.2}}
            ]}
            """)!.AsObject();
        level.A("entities").Add(ActiveEntity!.DeepClone());
        var lens = JsonNode.Parse("""{"position":[0,11,8],"rotation":[-54,0,0],"camera":{"projection":"perspective","fov":42}}""")!.AsObject();
        renderer.Render(project, level, 0, cameraOverride: lens);
        using var frame = renderer.Capture();
        frame.Save("jogo.png", ImageFormat.Png);
        Check(warning == null && renderer.TriangleCount == new SplineMesh(textured).Geometry.Indices.Length / 3, "Cena com curva e textura " + warning);
        if (warp)
            foreach (var image in new[] { "vista-editor.png", "vista-percurso.png", "vista-copias.png", "vista-tubo.png", "vista-fita.png", "vista-textura.png", "jogo.png" })
                CompareIfAvailable(image);
    }

    static unsafe void CompareIfAvailable(string image)
    {
        string other = Path.Combine("..", "gpu", image);
        if (!File.Exists(other)) return;
        using var a = new Bitmap(other);
        using var b = new Bitmap(image);
        if (a.Size != b.Size) throw new InvalidDataException("Tamanhos de captura distintos.");
        var rect = new Rectangle(Point.Empty, a.Size);
        var x = a.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var y = b.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        long delta = 0, changed = 0, outside = 0;
        // Renderer.cpp escolhe MSAA 4x em hardware compatível. O WARP opera
        // com uma amostra. Compare o erro bruto de toda a imagem e detecte
        // separadamente diferenças fora da faixa de cor de uma borda de 1 px.
        static bool Flat(BitmapData reference, int row, int column)
        {
            for (int channel = 0; channel < 3; channel++)
            {
                int low = 255, high = 0;
                for (int py = Math.Max(0, row - 1); py <= Math.Min(reference.Height - 1, row + 1); py++)
                    for (int px = Math.Max(0, column - 1); px <= Math.Min(reference.Width - 1, column + 1); px++)
                    {
                        int sample = *((byte*)reference.Scan0 + py * reference.Stride + px * 4 + channel);
                        low = Math.Min(low, sample); high = Math.Max(high, sample);
                    }
                if (high - low > 8) return false;
            }
            return true;
        }
        try
        {
            for (int i = 0; i < a.Height; i++)
            {
                var rowA = (byte*)x.Scan0 + i * x.Stride;
                var rowB = (byte*)y.Scan0 + i * y.Stride;
                for (int k = 0; k < a.Width * 4; k += 4)
                {
                    int error = Math.Abs(rowA[k] - rowB[k]) + Math.Abs(rowA[k + 1] - rowB[k + 1]) + Math.Abs(rowA[k + 2] - rowB[k + 2]);
                    delta += error;
                    if (error > 24)
                    {
                        changed++;
                        if (Flat(x, i, k / 4) && Flat(y, i, k / 4)) outside++;
                    }
                }
            }
        }
        finally { a.UnlockBits(x); b.UnlockBits(y); }
        double total = (double)a.Width * a.Height;
        double mae = delta / (3 * total);
        Console.WriteLine($"GPU × WARP   ·   {image}   ·   erro médio RGB {mae:0.0000} / 255   ·   {changed} diferentes, {outside} fora da borda");
        if (mae > 1.5 || outside > total * .0001) throw new InvalidDataException("Diferença em " + image);
    }
}
