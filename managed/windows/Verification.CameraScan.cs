// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Security.Cryptography;

namespace Somnium.Windows;

public sealed partial class SceneRenderer
{
    // Medir a vista que foi efetivamente usada, sem decompor o Transform de autoria.
    internal Matrix4x4 MeasuredCamera()
    {
        if (!Matrix4x4.Invert(view, out var pose)) throw new InvalidDataException("Vista singular.");
        return pose;
    }
}

internal sealed partial class Studio
{
    // --test <saída> --camera-scan <pasta de projeto>. Abra só em memória e não
    // inicie o simulador. Registre as bases, pois triplas Euler não são únicas.
    void ScanCameraRotation(string folder)
    {
        ClientSize = new(1720, 960);
        LoadProject(new ProjectTree(folder).ReadProject());
        var source = GameLens() ?? throw new InvalidDataException("Selecione uma cena com câmera.");
        var id = source.S("id");
        PickEntity(id);
        ViewTab(true);
        details.Offset = 0;
        DrawFrame();
        Expect(game == null && ViewingGame, "Aba Jogo sem simulação");
        static float[] V(Vector3 p) => [p.X, p.Y, p.Z];
        static object Axes(Matrix4x4 m) => new { forward = V(new(-m.M31, -m.M32, -m.M33)), up = V(new(m.M21, m.M22, m.M23)) };
        var frames = new List<object>();
        var track = scene.Objects("entities").FirstOrDefault(e => e["mesh"] != null && e.S("parent") == "" && e.S("name") == "Cubo");
        var marker = track == null ? Vector3.Zero : SceneData.Vec(track["position"]);
        Hit Control()
        {
            using var image = new Bitmap(details.Width, details.Height);
            details.DrawToBitmap(image, details.ClientRectangle);
            return details.Targets.Last(h => h.Slide != null && h.Tip.StartsWith("Rotação X  ", StringComparison.Ordinal));
        }
        void TypeAngle(string angle)
        {
            var r = Control().Area;
            details.Exercise(new(r.Left + r.Width / 2, r.Top + r.Height / 2));
            Expect(activeField != null, "Abrir Rotação X");
            activeField!.Text = angle;
            details.Focus();
            if (activeField != null) view.Focus();
            Expect(activeField == null, "Concluir Rotação X");
        }
        void Record(string phase)
        {
            DrawFrame();
            var obj = scene.Item("entities", id)!;
            var local = SceneData.Vec(obj["rotation"]);
            Matrix4x4 world = RotationMatrix(local);
            var ancestor = obj;
            for (int i = 0; i < 64 && ancestor.S("parent") is { Length: > 0 } parentId &&
                scene.Item("entities", parentId) is { } p; ++i)
            {
                world *= RotationMatrix(SceneData.Vec(p["rotation"]));
                ancestor = p;
            }
            var actual = gpu!.MeasuredCamera();
            var point = gpu.ScreenPoint(marker);
            string name = $"{frames.Count:D2}-{phase}";
            using var bitmap = gpu.Capture();
            string file = Path.Combine(test!, name + ".png");
            bitmap.Save(file, ImageFormat.Png);
            if (frames.Count <= 5) WindowShot("editor-" + name);
            frames.Add(new {
                name, field = Print(slidingField == "" ? TransformNumber(obj.A("rotation")[0]) : slidingValue),
                local = V(local), position = V(SceneData.Vec(obj["position"])), world = Axes(world),
                eye = V((SceneData.Transform(obj) * ParentWorld(obj)).Translation), view = Axes(actual),
                viewPosition = V(actual.Translation), preview = Axes(SceneData.Transform(CameraOverride(obj))),
                marker = point.HasValue ? new[] { point.Value.X, point.Value.Y } : null,
                sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)))
            });
        }
        TypeAngle("0"); Record("base");
        TypeAngle("5.40"); Record("antes");
        var hit = Control();
        var anchor = new Point(hit.Area.Left + 6, hit.Area.Top + 8);
        foreach (int delta in new[] { 7, 8, 60 })
        {
            hit.Slide!(anchor, new(anchor.X + delta, anchor.Y), false);
            Record("arrasto");
        }
        hit.Slide!(anchor, new(anchor.X + 60, anchor.Y), true);
        Record("soltou");
        foreach (string n in new[] { "5.477", "5.476", "5.47", "0", "-5.476", "-5.477", "-6", "-5.47", "0" })
        {
            TypeAngle(n); Record("digitado");
        }
        var rows = new List<string> { "requestedX,viewForwardX,viewForwardY,viewForwardZ" };
        void Sample(int tenThousandths)
        {
            double angle = tenThousandths / 10000.0;
            source.A("rotation")[0] = angle;
            gpu!.PrepareView(project, scene, null);
            var m = gpu.MeasuredCamera();
            rows.Add(FormattableString.Invariant($"{angle:R},{-m.M31:R},{-m.M32:R},{-m.M33:R}"));
        }
        // A varredura de 0,1° localizou o primeiro salto entre 5,4 e 5,5
        // para a escala 1 × 2 × 1. Repita o refinamento após o conserto.
        for (int i = -1800; i <= 1800; i++) Sample(i * 1000);
        foreach (int sign in new[] { 1, -1 })
            for (int k = 54000; k <= 55000; k++) Sample(sign * k);
        File.WriteAllLines(Path.Combine(test!, "scan.csv"), rows);
        File.WriteAllText(Path.Combine(test!, "frames.json"), JsonSerializer.Serialize(new {
            adapter = gpu!.Adapter, width = gpu.Width, height = gpu.Height, frames
        }, Pretty));
    }
}
