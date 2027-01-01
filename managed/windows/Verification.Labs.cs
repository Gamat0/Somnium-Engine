// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Injeta um script de prova apenas na cópia em memória. Os exemplos do
    // pacote continuam com os controles e o código usados no tutorial.
    static void AddSurfaceProbe(JsonObject data)
    {
        string id = Guid.NewGuid().ToString();
        data.A("scripts").Add(new JsonObject
        {
            ["id"] = id, ["name"] = "SurfaceProbe.cs",
            ["code"] = """
                using UnityEngine;
                using UnityEngine.Rendering.Universal;
                public class SurfaceProbe : MonoBehaviour
                {
                    Color sky;
                    float power;
                    bool bright;
                    void Start()
                    {
                        sky = RenderSettings.ambientSkyColor;
                        power = RenderSettings.ambientIntensity;
                    }
                    void Update()
                    {
                        if (Input.GetKeyDown(KeyCode.F))
                        {
                            var r = GetComponent<Renderer>();
                            r.enabled = !r.enabled;
                        }
                        if (Input.GetKeyDown(KeyCode.A))
                        {
                            var camera = Camera.main.GetUniversalAdditionalCameraData();
                            camera.antialiasing = camera.antialiasing == AntialiasingMode.None ?
                                AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
                        }
                        bool uv = Input.GetKeyDown(KeyCode.U);
                        if (uv || Input.GetKeyDown(KeyCode.B))
                        {
                            var target = GetComponent<Renderer>();
                            if (target.HasPropertyBlock()) target.SetPropertyBlock(null);
                            else
                            {
                                var b = new MaterialPropertyBlock();
                                if (uv) b.SetVector("_BaseMap_ST", new Vector4(2, 3, .25f, .5f));
                                else
                                {
                                    b.SetColor(Shader.PropertyToID("_BaseColor"), Color.cyan);
                                    b.SetFloat("_AlphaCutoff", 0);
                                }
                                target.SetPropertyBlock(b);
                                b.Clear();
                            }
                        }
                        if (Input.GetKeyDown(KeyCode.G))
                        {
                            bright = !bright;
                            RenderSettings.ambientSkyColor = bright ? Color.magenta : sky;
                            RenderSettings.ambientIntensity = bright ? 5 : power;
                        }
                        if (Input.GetKeyDown(KeyCode.P))
                        {
                            var data = Camera.main.GetComponent<UniversalAdditionalCameraData>();
                            data.renderPostProcessing = !data.renderPostProcessing;
                        }
                    }
                }
                """
        });
        foreach (var scene in data.Objects("scenes"))
        {
            if (scene.S("name") == "Órbita de âmbar") continue;
            var target = scene.Objects("entities").Single(o => o.S("name") == "URP-Lit");
            target["components"] = new JsonArray(new JsonObject
            {
                ["id"] = Guid.NewGuid().ToString(), ["script"] = id, ["enabled"] = true, ["values"] = new JsonObject()
            });
            if (scene.S("name") != "Volume URP") continue;
            var lens = scene.Objects("entities").Single(o => o.S("id") == scene.S("camera"))["camera"]!;
            lens["pipelineData"] = "urp";
            lens["postProcessing"] = true;
            lens["volumeMask"] = 65535;
        }
    }

    async Task VerifyLabs()
    {
        var results = new JsonObject();
        foreach (string key in new[] { "impact", "pipelines", "torque" })
        {
            ClientSize = new(1920, 1009);
            var copy = Read(Library(key + ".somnium"));
            if (key == "pipelines") AddSurfaceProbe(copy);
            LoadProject(copy);
            WelcomeStudy(key);
            using var analysis = new NativeSession();
            AcceptAnalysis(await ScriptAnalysis.Analyze(analysis, ScriptSnapshot()), false);
            DrawFrame();
            WindowShot("editor-" + key);
            string original = project.ToJsonString();
            immersive = true;
            LayoutEditor();
            ClientSize = new(1280, 720);
            await StartGame();
            var live = game!;
            var errors = new List<string>();
            live.Log += (message, error) => { if (error) errors.Add(message); };
            var hashes = new JsonObject();
            async Task Step(string button, string file, JsonObject? destination = null)
            {
                input.Clear();
                if (button != "") input.Press(button);
                await live.TickAsync(4, input);
                input.Clear();
                await live.TickAsync(1, input);
                Expect(errors.Count == 0, "Erros de execução. " + string.Join(", ", errors));
                DrawFrame();
                (destination ?? hashes)[file] = CheckShot(file);
            }
            if (key == "impact")
            {
                JsonObject Part(string name) => live.Scene.Objects("entities").Single(o => o.S("name") == name);
                float X(string name) => SceneData.Vec(Part("Cápsula " + name)["position"]).X;
                await Step("", "impacto-inicio");
                await Step("Space", "impacto-disparo");
                Expect(X("coral") > 1 && X("coral") < 5 && Math.Abs(X("azul") + .27) < .01 && X("verde") < -5.9,
                    "A passagem, a parada ou o rebote divergem.");
                Expect(Part("Sensor 1")["mesh"].S("color") == "#425775" &&
                    Part("Sensor 2")["mesh"].S("color") != "#425775" && Part("Sensor 3")["mesh"].S("color") != "#425775",
                    "Falhou a detecção de um sensor na trajetória.");
                results["centrosX"] = new JsonArray(X("coral"), X("azul"), X("verde"));
                await Step("KeyR", "impacto-reposto");
                Expect(hashes.S("impacto-inicio") == hashes.S("impacto-reposto") &&
                    hashes.S("impacto-inicio") != hashes.S("impacto-disparo"), "A reposição de física falhou.");
            }
            else if (key == "torque")
            {
                int[] Speeds() => live.Hud.OfType<JsonObject>().Select(row => row.S("text"))
                    .Where(text => text.EndsWith(" °/s")).Select(text => int.Parse(text[..^4])).ToArray();
                void Sample(string file)
                {
                    var frame = live.State.N("frame");
                    delta = .5 / 60;
                    DrawFrame();
                    hashes[file] = CheckShot(file);
                    Expect(live.State.N("frame") == frame, "A apresentação adiantou a simulação.");
                    delta = 0;
                }
                delta = 0;
                await Step("", "torque-inicio");
                var v = Speeds();
                Expect(v.Length == 3 && v[0] > 220 && Math.Abs(v[0] - 2 * v[1]) <= 1 && Math.Abs(v[0] - 4 * v[2]) <= 2,
                    "O mesmo impulso deve produzir giros na razão inversa das massas.");
                results["grausPorSegundo"] = new JsonArray(v[0], v[1], v[2]);
                Sample("torque-meio");
                Expect(hashes.S("torque-meio") != hashes.S("torque-inicio") && v.SequenceEqual(Speeds()),
                    "A interpolação deve mudar a imagem e preservar a leitura física.");
                await Step("KeyI", "torque-previsao");
                Sample("torque-previsto");
                Expect(hashes.S("torque-previsao") != hashes.S("torque-previsto"), "Falha ao extrapolar os rotores.");
                await Step("KeyI", "torque-direto");
                Sample("torque-direto-meio");
                Expect(hashes.S("torque-direto") == hashes.S("torque-direto-meio") && live.BodyMotion == null,
                    "O giro direto mudou entre passos.");
                await Step("KeyB", "torque-freio");
                Expect(Speeds().SequenceEqual(new[] { 0, 0, 0 }), "Freio dos rotores.");
                await Step("KeyV", "torque-inverso");
                Expect(Speeds().SequenceEqual(v.Select(speed => -speed)), "Impulso no sentido oposto.");
                await Step("KeyR", "torque-reinicio");
                Expect(live.BodyMotion?.Count == 3 && Speeds().All(speed => speed > 0), "Reinício dos rotores.");
            }
            else
            {
                foreach (var (button, file, label) in new[]{
                    ("","luz-materiais","Materiais"),("Digit2","luz-urp","Volume URP"),
                    ("Digit3","luz-hdrp","Volume HDRP"),("Digit1","luz-ciclo","Materiais")})
                {
                    await Step(button, file);
                    Expect(live.Scene.S("name") == label && live.Scene.Objects("entities").Count(o => o["mesh"] != null) == 6,
                        "Falhou a troca para " + label);
                }
                Expect(hashes.S("luz-materiais") == hashes.S("luz-ciclo") &&
                    hashes.Select(h => h.Value!.ToString()).Distinct().Count() == 3, "Perfis de iluminação divergentes.");
                await Step("KeyM", "luz-emissao");
                var sphere = live.Scene.Objects("entities").Single(o => o.S("name") == "URP-Lit")["mesh"];
                Expect(Math.Abs(sphere.N("emissionIntensity") - 2.8) < .001 &&
                    Math.Abs(sphere.N("metalness") - .1) < .001 && Math.Abs(sphere.N("roughness") - .15) < .001 &&
                    hashes.S("luz-emissao") != hashes.S("luz-materiais"), "A superfície não recebeu as alterações do C#.");
                await Step("KeyM", "luz-restaurada");
                Expect(hashes.S("luz-restaurada") == hashes.S("luz-materiais"), "A superfície inicial não foi restaurada.");
                var probes = new JsonObject();
                results["propriedades"] = probes;
                JsonNode TargetMesh() => live.Scene.Objects("entities").Single(o => o.S("name") == "URP-Lit")["mesh"]!;
                var initial = TargetMesh().DeepClone();
                foreach (var (code, name) in new[] { ("KeyB", "bloco"), ("KeyU", "uv"), ("KeyG", "ambiente"), ("KeyC", "cor"), ("KeyF", "malha") })
                {
                    await Step(code, name, probes);
                    Expect(probes.S(name) != hashes.S("luz-materiais"), "Não houve mudança visual em " + name);
                    var m = TargetMesh();
                    if (name == "malha") Expect(!m.B("enabled", true), "O renderizador permaneceu ativo.");
                    if (name == "bloco") Expect(m.S("color") == "#00ffff" && m.N("alphaCut") == 0, "Cor ou recorte ausente.");
                    if (name == "uv") Expect(m.N("tile") == 2 && m.N("tileY") == 3 &&
                        Math.Abs(SceneData.Number(m["offsetUV"]![1]) + 2.5) < .0001, "Transformação UV incorreta.");
                    if (name == "ambiente") Expect(live.Scene.S("ambient") == "#ff00ff" && live.Scene.N("power") == 5,
                        "RenderSettings não atualizou o ambiente.");
                    await Step(code, name + "-restaurado", probes);
                    Expect(probes.S(name + "-restaurado") == hashes.S("luz-materiais") &&
                        (name == "malha" ? TargetMesh().B("enabled", true) : JsonNode.DeepEquals(initial, TargetMesh())),
                        "A restauração falhou em " + name);
                }
                await Step("Digit2", "perfil-urp", probes);
                await Step("KeyA", "perfil-fxaa", probes);
                await Step("KeyA", "perfil-sem-fxaa", probes);
                Expect(probes.S("perfil-fxaa") != hashes.S("luz-urp") && probes.S("perfil-sem-fxaa") == hashes.S("luz-urp"),
                    "FXAA via C# não modificou ou não restaurou o quadro.");
                await Step("KeyP", "perfil-desligado", probes);
                await Step("KeyP", "perfil-restaurado", probes);
                Expect(probes.S("perfil-urp") == hashes.S("luz-urp") &&
                    probes.S("perfil-desligado") != hashes.S("luz-urp") &&
                    probes.S("perfil-restaurado") == hashes.S("luz-urp"), "O controle de pós-processamento falhou.");
                foreach (var (number, mode) in new[] { ("2", "urp"), ("3", "hdrp") })
                {
                    string start = "luz-" + mode;
                    if (mode == "hdrp") await Step("Digit" + number, "perfil-hdrp", probes);
                    foreach (var (code, action) in new[] { ("KeyV", "peso"), ("KeyH", "exposicao") })
                    {
                        string shot = action + "-" + mode;
                        await Step(code, shot, probes);
                        Expect(probes.S(shot) != hashes.S(start), "A alteração de " + shot + " não chegou ao HLSL.");
                        await Step(code, shot + "-restaurado", probes);
                        Expect(probes.S(shot + "-restaurado") == hashes.S(start), "A restauração falhou em " + shot);
                    }
                }
                var orbit = new JsonObject();
                results["composicao"] = orbit;
                await Step("Space", "orbita", orbit);
                Expect(live.Scene.S("name") == "Órbita de âmbar" && gpu!.RenderedCameras == 3,
                    "A quarta cena precisa de uma Base e duas câmeras Overlay.");
                foreach (var (button, action) in new[] { ("X","aneis"), ("Z","fundo"), ("G","cinza"), ("N","negativo") })
                {
                    string file = "orbita-" + action;
                    await Step("Key" + button, file, orbit);
                    Expect(orbit.S(file) != orbit.S("orbita"), "A tecla " + button + " não mudou a imagem.");
                    Expect(gpu!.RenderedCameras == (button == "X" ? 2 : 3) && gpu.ScreenPassCount == (button is "G" or "N" ? 1 : 0),
                        "Número incorreto de câmeras ou passes em " + file);
                    await Step("Key" + button, file + "-restaurada", orbit);
                    Expect(orbit.S(file + "-restaurada") == orbit.S("orbita"), "A imagem não voltou ao estado inicial em " + file);
                }
                await Step("KeyI", "orbita-parcial", orbit);
                Expect(orbit.S("orbita-parcial") != orbit.S("orbita-cinza") && orbit.S("orbita-parcial") != orbit.S("orbita"),
                    "A força de 40% não modificou o quadro.");
                await Step("KeyN", "orbita-duplo", orbit);
                Expect(gpu!.ScreenPassCount == 2 && orbit.S("orbita-duplo") != orbit.S("orbita-parcial"), "Dois passes em sequência.");
                await Step("Space", "orbita-voltar", orbit);
                Expect(orbit.S("orbita-voltar") == hashes.S("luz-materiais") && gpu!.ScreenPassCount == 0,
                    "O último passe permaneceu após a troca de cena.");
            }
            results[key] = hashes;
            results["adaptador"] = gpu!.Adapter;
            Stop();
            Expect(original == project.ToJsonString(), "O teste modificou o projeto.");
        }
        File.WriteAllText(Path.Combine(test!, "laboratorios.json"), results.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }
}
