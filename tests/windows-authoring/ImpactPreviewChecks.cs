// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal static partial class AuthoringChecks
{
    static void CheckImpactWindow(string baseDir)
    {
        var project = Read(Path.Combine(baseDir, "Library", "space.somnium"));
        var scene = First(project);
        scene["name"] = "Queda pela quina";
        scene["gravity"] = -22;
        scene["background"] = "#213142";
        var floor = Entity(scene, "Piso");
        floor["position"] = new JsonArray(0, -.2, 0);
        floor["scale"] = new JsonArray(30, .4, 30);
        floor["mesh"]!["color"] = "#52616e";
        floor["collider"] = Default("collider");
        floor["collider"]!["friction"] = .6;
        var cube = Entity(scene, "Cubo inclinado");
        cube["position"] = new JsonArray(0, 3.5, 0);
        cube["rotation"] = new JsonArray(19, 33, 22);
        cube["scale"] = new JsonArray(2.4, 2.4, 2.4);
        cube["mesh"]!["color"] = "#507bdc";
        var body = Default("collider");
        body["type"] = "dynamic";
        body["gravity"] = 1;
        body["friction"] = .6;
        body["drag"] = .5;
        body["angularDamping"] = .25;
        body["continuous"] = true;
        cube["collider"] = body;
        string original = project.ToJsonString();
        using var editor = new PhysicsEditor(project, scene, Catalog, cube.S("id"),
            null, true, Path.Combine(baseDir, "Runtime"))
        {
            StartPosition = FormStartPosition.Manual, Location = new Point(-16000, -16000)
        };
        Exception? error = null;
        editor.Shown += (_, _) => editor.BeginInvoke(new Action(async () =>
        {
            try { await editor.CheckCornerImpact(); }
            catch (Exception failure) { error = failure; }
            finally { editor.Close(); }
        }));
        Application.Run(editor);
        if (error != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
        Verify(project.ToJsonString() == original, "A queda do cubo modificou o projeto de edição");
    }
}

internal sealed partial class PhysicsEditor
{
    internal async Task CheckCornerImpact()
    {
        timer.Stop();
        center = new Vector3(0, 2.55f, 0);
        viewSize = 6.4f;
        string original = Model.Scene.ToJsonString();
        SwitchPage(Section.Body);
        var continuous = (CheckBox)inspector.Controls["continuous"]!;
        var speculative = (CheckBox)inspector.Controls["speculative"]!;
        var sequential = (CheckBox)inspector.Controls["sequential"]!;
        AuthoringChecks.Verify(continuous.Checked && speculative.Enabled && !sequential.Enabled, "Controles de CCD");
        speculative.Checked = true;
        AuthoringChecks.Verify(Model.Collider!.B("speculative"), "Modo especulativo");
        speculative.Checked = false;
        continuous.Checked = false;
        AuthoringChecks.Verify(!speculative.Enabled && sequential.Enabled, "Apoio discreto");
        sequential.Checked = true;
        AuthoringChecks.Verify(Model.Collider!.N("solverIterations") == 6, "Iterações do apoio");
        sequential.Checked = false;
        continuous.Checked = true;
        for (int guard = 0; guard < 6 && Model.CanUndo; ++guard) History(false);
        AuthoringChecks.Verify(!Model.CanUndo && Model.Scene.ToJsonString() == original, "Desfazer modos físicos");
        var initial = PhysicsBounds.Read(Model.Target!, false);
        await BeginPreview(true);
        if (preview is not { Ready: true, Frame: 1 } simulation)
            throw new InvalidOperationException(warning ?? "Falha ao iniciar a prévia do cubo.");
        var cube = simulation.Scene.Item("entities", Model.Selected)!;
        float Speed() => SceneData.Vec(cube["collider"]?["angularVelocity"]).Length();
        PhysicsBounds BoundsNow() => PhysicsBounds.Read(cube, false);
        async Task Step(int count)
        {
            int frame = simulation.Frame;
            await Advance(count);
            AuthoringChecks.Verify(preview == simulation && simulation.Frame == frame + count,
                warning ?? "A prévia do cubo deixou de avançar.");
        }
        void CaptureImpact(string file)
        {
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Render();
            if (!Drawable || renderer == null || renderError != null)
                throw new InvalidOperationException(renderError ?? "Quadro do impacto indisponível.");
            AuthoringChecks.Verify(angularSpeed.Visible &&
                angularSpeed.Text.Contains($"{Speed() * PhysicsRotation.Degrees:0.0} °/s") &&
                status.Right <= angularSpeed.Left && angularSpeed.Right <= footer.Controls["Cancel"]!.Left,
                "O indicador de giro deve mostrar o valor físico em graus por segundo");
            foreach (var label in new[] { status, coordinates, stats, angularSpeed })
                AuthoringChecks.Verify(TextRenderer.MeasureText(label.Text, label.Font).Width <= label.Width,
                    "Texto cortado na janela de física " + label.Text);
            using var frame = renderer.Capture();
            using var screenshot = new Bitmap(Width, Height);
            DrawToBitmap(screenshot, new Rectangle(Point.Empty, Size));
            using var canvas = Graphics.FromImage(screenshot);
            var rect = RectangleToScreen(ClientRectangle);
            canvas.DrawImageUnscaled(frame, view.Left + rect.Left - Left, view.Top + rect.Top - Top);
            screenshot.Save(file, System.Drawing.Imaging.ImageFormat.Png);
            Console.WriteLine(Path.GetFullPath(file));
        }

        AuthoringChecks.Verify(Speed() == 0 && simulation.Contacts == 0, "Cubo lançado sem giro");
        CaptureImpact("Impact-Before.png");
        await Step(17);
        AuthoringChecks.Verify(Speed() == 0 && BoundsNow().Center.Y < initial.Center.Y,
            "A queda livre não deve gerar velocidade angular");
        while (simulation.Frame < 60 && Speed() < .1f) await Step(1);
        AuthoringChecks.Verify(Speed() > .1f && simulation.Contacts > 0,
            $"A quina deve receber impulso e girar, quadro {simulation.Frame}, velocidade {Speed()}");
        var regular = Size;
        Size = MinimumSize;
        PerformLayout();
        CaptureImpact("Impact-Compact.png");
        Size = regular;
        PerformLayout();
        Console.WriteLine($"Impacto no quadro {simulation.Frame}, velocidade angular {Speed():0.000} rad/s");
        CaptureImpact("Impact-Corner.png");
        await Step(300 - simulation.Frame);
        var landed = BoundsNow();
        await Step(60);
        var final = BoundsNow();
        CaptureImpact("Impact-After.png");
        AuthoringChecks.Verify(Math.Abs(Quaternion.Dot(initial.Turn, final.Turn)) < .995f,
            "A orientação final permaneceu inclinada como na edição.");
        float extent = 0, vertical = 0;
        for (int i = 0; i < 3; i++)
        {
            float projection = Math.Abs(final.Axis(i).Y);
            extent += projection * final.Half[i];
            vertical = Math.Max(vertical, projection);
        }
        AuthoringChecks.Verify(vertical > .999f && Math.Abs(final.Center.Y - extent) < .02f &&
            Math.Abs(final.Center.Y - 1.2f) < .05f, $"Apoio de uma face do cubo no piso, centro {final.Center}");
        AuthoringChecks.Verify(Vector3.Distance(landed.Center, final.Center) < .02f &&
            Math.Abs(Quaternion.Dot(landed.Turn, final.Turn)) > .99995f && Speed() < .05f,
            $"Repouso após o impacto, velocidade {Speed()} rad/s, posição {landed.Center} → {final.Center}");
        EndPreview();
        Render();
        AuthoringChecks.Verify(Editable && !angularSpeed.Visible && !Model.Modified && !Model.CanUndo &&
            Model.Scene.ToJsonString() == original && VisibleScene == Model.Scene,
            "Parar a prévia deve devolver a cena editável sem modificar a pose ou o histórico.");
        Console.WriteLine("OK queda pela quina, giro por impacto, repouso sobre a face e cena de edição preservada");
    }
}
