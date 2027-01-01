// SPDX-License-Identifier: MIT
using System.Numerics;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    async Task VerifyHangar(Action<bool, string> check)
    {
        var source = Read(Library("hangar.somnium"));
        LoadProject(source);
        using var session = new NativeSession { Muted = true };
        var valid = await session.ValidateAsync(project);
        var expected = valid.ToJsonString();
        var log = new List<string>();
        session.Log += (text, error) => { if (error) log.Add(text); };
        await session.StartAsync(valid);
        using var viewPort = new DirectView { Visible = false, Size = new(1280, 720) };
        using var renderer = new SceneRenderer(viewPort.Handle, 1280, 720, Path.Combine(Root, "Shaders"), warp);
        renderer.Warning += log.Add;
        var input = new GameInput();
        var body = session.Scene.Objects("entities").Single(e => e.S("name") == "Lume");
        var start = SceneData.Vec(body["position"]);
        void Capture(string name)
        {
            renderer.Render(valid, session.Scene, session.State.N("time"));
            using var shot = renderer.Capture();
            shot.Save(Path.Combine(test!, name + ".png"), ImageFormat.Png);
        }
        await session.TickAsync(12, input);
        Capture("hangar-lume");
        check(renderer.TriangleCount > 12940 && body["modelMotion"].N("index", -1) == 0 && log.Count == 0,
            "Carregar o robô convertido de FBX e iniciar VOAR no C# " + string.Join(" ", log));
        input.Press(Keys.Space);
        await session.TickAsync(10, input);
        check(body["modelMotion"].N("index") == 1 && body["modelMotion"].N("previous") == 0 &&
              Math.Abs(body["modelMotion"].N("duration") - .32) < .001, "Interpolar VOAR e ACENAR no renderizador");
        Capture("hangar-mistura");
        input.Clear();
        await session.TickAsync(65, input);
        Capture("hangar-aceno");
        input.Press(Keys.A); input.Press(Keys.W); await session.TickAsync(20, input);
        check(Math.Abs(SceneData.Vec(body["rotation"]).Y) > 30 && Math.Abs(SceneData.Vec(body["position"]).Y - start.Y) > .25,
            "Girar e ajustar a altura do Lume pelos eixos de entrada");
        input.Clear();
        await session.TickAsync(80, input);
        check(body["modelMotion"].N("index", -1) == 0 && body["modelMotion"].N("previous") == 1,
            "O fim do gesto retorna ao voo pelo tempo normalizado do Animator");
        input.Press(Keys.R); await session.TickAsync(2, input);
        check(Vector3.Distance(start, SceneData.Vec(body["position"])) < .0001 && SceneData.Vec(body["rotation"]) == Vector3.Zero &&
            valid.ToJsonString() == expected && log.Count == 0, "Repor a pose sem gravar a simulação no projeto");
        await File.WriteAllTextAsync(Path.Combine(test!, "Hangar do Lume.somnium"), valid.ToJsonString());
        if (!warp) await PublishFile(1, Path.Combine(test!, "Web-Hangar.html"), valid);
    }
}
