// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal static partial class AuthoringChecks
{
    static void CheckTorqueRendering(string baseDir)
    {
        var project = Read(Path.Combine(baseDir, "Library", "torque.somnium"));
        var (scene, motion) = Task.Run(async () =>
        {
            using var game = new NativeSession(Path.Combine(baseDir, "Runtime")) { Muted = true };
            await game.StartAsync(project, project.S("start"));
            await game.TickAsync(14, new GameInput());
            Verify(game.State.N("frame") == 14 && game.BodyMotion?.Count == 3,
                "Os três rotores do estudo em C# precisam girar no mesmo passo.");
            return (game.Scene, game.BodyMotion!);
        }).GetAwaiter().GetResult();
        string snapshot = scene.ToJsonString();
        using var view = new DirectView { Size = new Size(640, 360) };
        using var renderer = new SceneRenderer(view.Handle, 640, 360, Path.Combine(AppContext.BaseDirectory, "Shaders"), true);
        Bitmap Frame(JsonArray? poses, double fraction)
        {
            renderer.SetBodyMotion(poses, fraction);
            renderer.Render(project, scene, 14d / 60);
            return renderer.Capture();
        }
        static int Difference(Bitmap a, Bitmap b)
        {
            int count = 0;
            for (int y = 0; y < a.Height; y += 2)
                for (int x = 0; x < a.Width; x += 2)
                    if (a.GetPixel(x, y).ToArgb() != b.GetPixel(x, y).ToArgb()) ++count;
            return count;
        }
        using var start = Frame(motion, 0);
        using var middle = Frame(motion, .5);
        using var end = Frame(motion, 1);
        using var physical = Frame(null, 0);
        middle.Save("Torque-D3D12.png", System.Drawing.Imaging.ImageFormat.Png);
        int first = Difference(start, middle), last = Difference(middle, end), delta = Difference(end, physical);
        Verify(first > 20 && last > 20 && delta < 10, $"Rotores em D3D12, diferenças {first}, {last}, final {delta}");
        Verify(snapshot == scene.ToJsonString(), "A apresentação do giro mudou a pose física.");
        Console.WriteLine($"OK rotores C# em D3D12, diferenças {first}, {last}, final {delta}, cena preservada");
    }

    static async Task CheckBodyIntervals(string runtime, JsonObject project)
    {
        var scene = Copy(First(project));
        scene["gravity"] = 0;
        foreach (var obj in scene.Objects("entities"))
            if (obj["collider"] != null) obj["active"] = false;
        string Add(string mode, int x)
        {
            var rotor = Entity(scene, mode);
            rotor["position"] = new JsonArray(x, 0, 0);
            var c = Default("collider");
            c["type"] = "dynamic";
            c["angularDamping"] = 0;
            c["angularVelocity"] = new JsonArray(0, 0, Math.PI);
            c["velocity"] = new JsonArray(6, 0, 0);
            c["interpolation"] = mode;
            rotor["collider"] = c;
            return rotor.S("id");
        }
        string back = Add("interpolate", 0), ahead = Add("extrapolate", 10), exact = Add("none", 20);
        var data = PhysicsPreview.Payload(project, scene, back);
        using var game = new NativeSession(runtime) { Muted = true };
        await game.StartAsync(data, scene.S("id"));
        Verify(game.BodyMotion == null, "Histórico de um mundo novo");
        await game.TickAsync(4, new GameInput());
        var batch = game.BodyMotion!.OfType<JsonObject>().ToDictionary(x => x.S("id"), BodyInterval.Read);
        Verify(batch.Count == 2 && !batch.ContainsKey(exact), "Corpo sem interpolação fora da remessa");
        foreach (var (id, step, x) in new[] { (back, 3.5f, 0), (ahead, 4.5f, 10) })
        {
            var sample = batch[id].Sample(Vector3.One, .5f);
            Near(sample.Translation.X, x + step * .1, "Posição intermediária", 1e-5);
            var right = Vector3.TransformNormal(Vector3.UnitX, sample);
            Near(right.Y, Math.Sin(step * Math.PI / 60), "Rotação intermediária", 1e-5);
            Near(SceneData.Vec(Get(game.Scene, id)["rotation"]).Z, 12, "Pose física preservada", 1e-5);
        }
        Verify(game.State.N("frame") == 4, "Desenho avançou a simulação");
        await game.RestartAsync();
        Verify(game.BodyMotion == null, "Reinício conservou amostra antiga");
        Console.WriteLine($"OK interpolação e extrapolação {scene.S("mode")} em meio passo, pose e reinício");
    }
}
