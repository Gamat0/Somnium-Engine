// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal static partial class AuthoringChecks
{
    static void CheckPendulumSession(string baseDir)
    {
        var project = Read(Path.Combine(baseDir, "Library", "pendulum.somnium"));
        var stage = First(project);
        // Ensaios de leitura fora do quadro. Um par sólido e um gatilho
        // exercitam contagens distintas mesmo quando a esfera está no ar.
        foreach (string name in new[] { "Mesa de prova", "Peso de prova", "Sensor de prova" })
        {
            var body = Entity(stage, name);
            body.Remove("mesh");
            body["position"] = new JsonArray(30, name == "Mesa de prova" ? 0 : 1, 0);
            var c = Default("collider");
            if (name == "Peso de prova") { c["type"] = "dynamic"; c["gravity"] = 1; }
            if (name == "Sensor de prova") { c["sensor"] = true; c["size"] = new JsonArray(.5, .5, .5); }
            body["collider"] = c;
        }
        string original = project.ToJsonString();
        var scene = Task.Run(async () =>
        {
            using var game = new NativeSession(Path.Combine(baseDir, "Runtime")) { Muted = true };
            var errors = new List<string>();
            game.Log += (text, error) => { if (error) errors.Add(text); };
            await game.StartAsync(project, project.S("start"));
            var input = new GameInput();
            JsonObject Live(string name) => game.Scene.Objects("entities").Single(e => e.S("name") == name);
            async Task Press(string key)
            {
                input.Press(key);
                await game.TickAsync(1, input);
                input.Clear();
                await game.TickAsync(1, input);
            }
            await game.TickAsync(4, input);
            Verify(game.ContactCount == 1 && game.SensorCount == 1,
                $"Contar um par físico e um gatilho, chegaram {game.ContactCount} e {game.SensorCount}.");
            await Press("Space");
            Verify(!Live("Pêndulo a motor")["collider"]!["joint"].B("motor", true), "Motor desligado no painel ao vivo");
            Near(Live("Pêndulo com mola")["collider"]!["joint"].N("springTarget", 1), 0, "A mola voltou ao centro");
            await Press("Space");
            Verify(Live("Pêndulo a motor")["collider"]!["joint"].B("motor"), "Motor religado no painel");
            await Press("KeyL");
            await Press("KeyS");
            foreach (var name in new[] { "Holofote âmbar", "Luz azul" })
            {
                Verify(Live(name)["light"].B("hardShadows"), "Filtro rígido em " + name);
                Near(Live(name)["light"].N("shadowStrength"), .5, "Meia força em " + name);
            }
            await Press("KeyL");
            await Press("KeyS");
            for (int i = 0; i < 7; ++i) await game.TickAsync(4, input);
            Verify(errors.Count == 0, string.Join(", ", errors));
            return game.Scene;
        }).GetAwaiter().GetResult();
        Verify(project.ToJsonString() == original, "A partida não alterou a Oficina salva");
        using var view = new DirectView { Size = new Size(1280, 720) };
        using var renderer = new SceneRenderer(view.Handle, 1280, 720, Path.Combine(AppContext.BaseDirectory, "Shaders"), true);
        renderer.Render(project, scene, .7);
        Verify(renderer.ShadowBatches > 0, "Faltaram os mapas de sombra locais da Oficina");
        using var image = renderer.Capture();
        image.Save("Oficina.png", System.Drawing.Imaging.ImageFormat.Png);
        Console.WriteLine("OK Oficina, passagem de dados da simulação para o Editor e sombras da câmera D3D12");
    }
}
