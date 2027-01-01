// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // --test <pasta> --warp --diagnostic-checks. Todos os itens do ensaio vivem em memória.
    async Task VerifyDiagnostics()
    {
        var checks = new List<string>();
        void Check(bool ok, string label) { Expect(ok, "Diagnósticos / " + label); checks.Add(label); }
        static Hit Target(DockSurface panel, string label)
        {
            using var bmp = new Bitmap(panel.Width, panel.Height);
            panel.DrawToBitmap(bmp, panel.ClientRectangle);
            return panel.Targets.LastOrDefault(h => (h.Tip == label || h.Tip.StartsWith(label + "\n")) && h.Click != null)
                ?? throw new InvalidDataException($"Comando ausente em {panel.AccessibleName} · {label}");
        }
        static void Click(DockSurface panel, string label)
        {
            var area = Target(panel, label).Area;
            panel.Exercise(new(area.X + area.Width / 2, area.Y + area.Height / 2));
        }
        VerifyDiagnosticBodies(Check);
        ClientSize = new(1440, 900);
        LoadProject(Read(Library("prism.somnium")));
        ViewTab(false);
        var sun = scene.Objects("entities").First(e => e["light"].S("type") == "sun");
        JsonObject AddLamp(string name, string kind, float x)
        {
            var obj = sun.DeepClone().AsObject();
            obj["id"] = Guid.NewGuid().ToString();
            obj["name"] = name;
            obj["position"] = new JsonArray(x, 3, 3);
            obj["rotation"] = new JsonArray(-45, 0, 0);
            obj["light"] = new JsonObject { ["type"] = kind, ["color"] = "#fff5db", ["power"] = 2,
                ["shadows"] = true, ["range"] = 12, ["shadowStrength"] = .75 };
            scene.A("entities").Add(obj);
            return obj;
        }
        var first = AddLamp("Palco", "spot", -4);
        var second = AddLamp("Entrada", "spot", 2);
        var third = AddLamp("Saída", "spot", 4);
        var point = AddLamp("Luz de apoio", "point", -2);
        AddLamp("Luz de fundo", "point", 1)["light"]!["shadowStrength"] = 0;
        var bodies = scene.Objects("entities").Where(e => e["collider"] != null).Take(3).ToArray();
        var hinge = bodies[1];
        hinge["collider"]!["type"] = "dynamic";
        hinge["collider"]!["joint"] = new JsonObject { ["kind"] = "hinge", ["spring"] = true, ["limits"] = true,
            ["springTarget"] = 12, ["springStrength"] = 40, ["springDamper"] = 3 };
        hinge["collider"]!["friction"] = .4;
        hinge["collider"]!["staticFriction"] = .6;
        bodies[2]["collider"]!["triangleMesh"] = JsonNode.Parse("""
            {"vertices":[[0,0,0],[1,0,0],[0,1,0]],"indices":[0,1,2]}
            """);
        string document = project.ToJsonString();
        RefreshEditor(); DrawFrame();
        Click(tools, "Estatísticas"); DrawFrame();
        Check(stats.Visible && !ViewingGame && host.ClientRectangle.Contains(stats.Bounds), "Stats na Cena dentro da vista");
        assetFilter.Text = "Lua";
        Click(stats, "Diagnóstico de sombras"); DrawFrame();
        WindowShot("sombras");
        Check(tab == 3 && assetFilter.Visible && assetFilter.Text == "" && diagnosticPage == DiagnosticPage.Shadows, "Acesso pelo quadro de estatísticas");
        Check(liveSample?.ShadowBatches == gpu!.ShadowBatches && liveSample?.Lights == gpu.LocalLightCount &&
            gpu.SunId == sun.S("id") && gpu.RenderedCameras == 1, "Contadores da renderização e direcional da câmera base");
        var lights = gpu.DiagnosticLights(project, scene, lens).ToArray();
        Check(lights.Count(l => l.Kind == "spot" && l.Exclusion == "") == 3 &&
            lights.Any(l => l.Exclusion == "Força zero"), "Candidatas acima do limite do atlas e força zero");
        Check(gpu.HasShadowSourceQuery && candidateSpots == 3 && candidatePoints == 1 && diagnosticCounts[4] == 1 &&
            diagnosticCounts[5] == 3, "Somente as três fontes confirmadas no atlas aparecem como selecionadas");
        string[] Slots() => Enumerable.Range(0, 3).Select(gpu.ShadowSourceId).ToArray();
        Check(Slots().SequenceEqual(new[] { third.S("id"), second.S("id"), point.S("id") }) &&
            gpu.ShadowSourceId(-1) == "" && gpu.ShadowSourceId(3) == "", "IDs da câmera de edição em ordem de prioridade e pontual na vaga fixa");
        Click(bottom, "Luzes locais no atlas da câmera base");
        Target(bottom, "Entrada");
        Check(diagnosticRows.Count == 3 && diagnosticRows.All(r => r.Light?.AtlasSlot >= 0),
            "Filtro exclusivo do atlas local, sem incluir a direcional");
        Click(bottom, "Filtrar por candidatas");
        Target(bottom, "Palco");
        Check(diagnosticRows.Count == 1 && diagnosticRows[0].Entity == first, "A candidata que não coube fica fora do atlas");
        first["light"]!["power"] = 100;
        DrawFrame();
        Check(gpu.ShadowSourceId(0) == first.S("id") && gpu.ShadowSourceId(1) == third.S("id"),
            "Aumentar a potência troca as escolhas no próximo desenho");
        first["light"]!["power"] = 2;
        foreach (var lamp in new[] { first, second, third }) lamp["light"]!["shadows"] = false;
        DrawFrame();
        Check(Slots().SequenceEqual(new[] { "", "", point.S("id") }), "A pontual permanece na vaga 2 sem holofotes");
        foreach (var lamp in new[] { first, second, third }) lamp["light"]!["shadows"] = true;
        var cameraSettings = scene.Item("entities", scene.S("camera"))!["camera"]!.AsObject();
        var oldShadows = cameraSettings["renderShadows"]?.DeepClone();
        cameraSettings["renderShadows"] = false;
        ViewTab(true); DrawFrame();
        Check(Slots().All(id => id == ""), "Uma câmera sem sombras limpa a seleção anterior");
        Check(!gpu.DiagnosticLights(project, scene, null).Any(l => l.Exclusion == "") && gpu.ShadowBatches == 0,
            "Desativar sombras na câmera deixa a lista sem candidatas e não gera lotes");
        if (oldShadows == null) cameraSettings.Remove("renderShadows"); else cameraSettings["renderShadows"] = oldShadows;
        DrawFrame();
        var baseIds = Slots();
        var overlay = scene.Item("entities", scene.S("camera"))!.DeepClone().AsObject();
        overlay["id"] = Guid.NewGuid().ToString();
        overlay["camera"]!["renderType"] = "overlay";
        overlay["camera"]!["renderShadows"] = false;
        scene.A("entities").Add(overlay);
        cameraSettings["cameraStack"] = new JsonArray(overlay.S("id"));
        DrawFrame();
        Check(gpu.RenderedCameras == 2 && baseIds.All(id => id != "") && Slots().SequenceEqual(baseIds),
            "A sobreposição sem sombras não substitui os IDs da câmera base");
        scene.A("entities").Remove(overlay);
        cameraSettings.Remove("cameraStack");
        ViewTab(false);
        var oldMask = editLayers;
        editLayers = 0; DrawFrame();
        Check(gpu.DiagnosticLights(project, scene, lens).All(l => l.Exclusion == "Camada excluída"), "Máscara da Cena exclui as luzes");
        editLayers = oldMask;
        project["shadows"] = false; DrawFrame();
        Check(gpu.DiagnosticLights(project, scene, lens).All(l => l.Exclusion == "Projeto sem sombras"), "Opção global de sombras");
        project["shadows"] = true; DrawFrame();
        Click(bottom, "Filtrar por holofotes");
        Click(bottom, "Buscar por nome");
        assetFilter.Text = "SAIDA";
        Target(bottom, "Saída");
        Check(diagnosticRows.Count == 1 && diagnosticRows[0].Entity.S("name") == "Saída", "Busca por nome sem diferenciar acentos ou maiúsculas");
        Click(bottom, "Limpar busca");
        var oldSelection = selected;
        Click(bottom, "Palco");
        Check(selected == first.S("id") && undo.Count > 0, "Seleção pela lista de luzes com histórico de seleção");
        History(false);
        Check(selected == oldSelection && project.ToJsonString() == document, "Desfazer seleção não modifica o projeto");
        History(true);
        Click(bottom, "Enquadrar na Cena · Palco"); DrawFrame();
        Check(!ViewingGame && lens != null && project.ToJsonString() == document, "Enquadrar sem mover o objeto nem a câmera do jogo");
        Click(bottom, "Histórico de quadros");
        Click(bottom, "Gravar ou congelar amostras");
        string csv = ProfileCsv();
        Click(stats, "Ocultar estatísticas"); Click(tools, "Estatísticas");
        Click(bottom, "Diagnóstico de física"); DrawFrame();
        Click(bottom, "Enquadrar na Cena · " + hinge.S("name")); DrawFrame();
        WindowShot("fisica");
        Click(bottom, "Filtrar por dobradiça");
        Click(bottom, hinge.S("name"));
        Check(selected == hinge.S("id") && diagnosticRows.Count == 1, "Filtrar e selecionar dobradiça");
        Click(bottom, "Filtrar por molas");
        Target(bottom, hinge.S("name"));
        Check(diagnosticRows.Count == 1 && diagnosticRows[0].Entity == hinge, "Filtro de mola angular");
        Click(bottom, "Filtrar por malha");
        Click(bottom, bodies[2].S("name"));
        Check(selected == bodies[2].S("id") && diagnosticRows.Count == 1, "Selecionar malha de colisão");
        Click(bottom, "Filtrar por sensores");
        Target(bottom, "Filtrar por todos");
        Check(diagnosticRows.Count > 0 && diagnosticRows.All(r => r.Entity["collider"].B("sensor")), "Filtro de sensores");
        Click(bottom, "Filtrar por atrito configurado, incluindo zero");
        Click(bottom, hinge.S("name"));
        ClientSize = new(1100, 680);
        ViewTab(true); DrawFrame();
        WindowShot("compacto");
        Check(stats.Visible && host.ClientRectangle.Contains(stats.Bounds) && diagnosticRows.Any(r => r.Entity == hinge),
            "Stats no Jogo compacto e campo de atrito");
        Check(!recording && csv == ProfileCsv() && liveSample?.Width == view.Width, "A leitura ao vivo preserva o histórico congelado");
        Check(liveSample is { } compact && perf == $"{compact.ColorBatches} lotes   ·   {compact.Triangles:N0} triângulos",
            "O rodapé e Stats usam o mesmo quadro ao alternar a vista com o histórico congelado");
        Click(stats, "Abrir Profiler");
        Click(bottom, "Gravar ou congelar amostras");
        Click(bottom, "Fechar Profiler");
        Check(tab == 1 && assetFilter.Text == "Lua", "Ao voltar para Projeto, a busca anterior é preservada");
        Check(document == project.ToJsonString(), "Nenhum comando do diagnóstico alterou o documento");

        // O ensaio usa uma sessão local e altera somente a cópia do modelo em memória.
        var previous = gamePointer;
        var settings = (confineOnPlay, maximizeOnPlay);
        gamePointer = new GamePointer(new TestGameCursor());
        confineOnPlay = maximizeOnPlay = false;
        try
        {
            ClientSize = new(1440, 900);
            LoadProject(Read(Library("prism.somnium")));
            ViewTab(false);
            var template = scene.Objects("entities").First(e => e.S("name") == "Piso");
            JsonObject AddProbe(string name, string type, float y, bool sensor)
            {
                var probe = template.DeepClone().AsObject();
                probe["id"] = Guid.NewGuid().ToString();
                probe["name"] = name;
                probe["position"] = new JsonArray(40, y, 0);
                probe["rotation"] = new JsonArray(0, 0, 0);
                probe["scale"] = new JsonArray(1, 1, 1);
                probe["collider"]!["type"] = type;
                probe["collider"]!["sensor"] = sensor;
                probe["collider"]!["gravity"] = 0;
                scene.A("entities").Add(probe);
                return probe;
            }
            AddProbe("Base de ensaio", "static", 20, false);
            AddProbe("Corpo de ensaio", "dynamic", 20.95f, false);
            AddProbe("Gatilho de ensaio", "static", 21.25f, true);
            var moving = AddProbe("Mola de ensaio", "dynamic", 30, false);
            moving["collider"]!["joint"] = JsonNode.Parse("""
                {"kind":"hinge","target":"","anchor":[40,30,0],"distance":0,"stiffness":0,"damper":0,"connected":false,
                 "axis":[0,0,1],"spring":false}
                """);
            var script = project.Objects("scripts").First().DeepClone().AsObject();
            script["id"] = Guid.NewGuid().ToString();
            script["name"] = "AjusteDoDiagnostico.cs";
            script["code"] = """
                using Somnium;
                public class AjusteDoDiagnostico : SomniumBehaviour
                {
                    void Update()
                    {
                        var collider = GetComponent<Collider>();
                        collider.dynamicFriction = 0.25f;
                        collider.staticFriction = 0.75f;
                        var hinge = GetComponent<HingeJoint>();
                        hinge.spring = new JointSpring { spring = 32, damper = 2, targetPosition = 15 };
                        hinge.useSpring = true;
                    }
                }
                """;
            project.A("scripts").Add(script);
            moving["components"] = new JsonArray(new JsonObject { ["id"] = Guid.NewGuid().ToString(),
                ["script"] = script.S("id"), ["enabled"] = true, ["values"] = new JsonObject() });
            var original = scene.Objects("entities").First(e => e["camera"] != null);
            PickEntity(original.S("id"));
            var camera = lens;
            var history = (undo.Count, redo.Count);
            document = project.ToJsonString();
            await StartGame();
            Pause(true);
            var session = game!;
            var runtimeProbe = session.Scene.Item("entities", moving.S("id"))!;
            Check(!DiagnosticBody.Read(runtimeProbe).Spring, "A partida inicia com a mola desligada");
            Click(gamebar, "Estatísticas");
            Click(stats, "Diagnóstico de física");
            await SingleStep();
            Check(paused && liveSample is { Playing: true, Steps: 1 }, "Um passo real em pausa");
            WindowShot("pausa");
            Check(session.ContactCount > 0 && session.SensorCount > 0 &&
                DiagnosticPairs() == $"Pares sólidos  {session.ContactCount:N0}    ·    Pares com gatilho  {session.SensorCount:N0}",
                "Pares de contato e de gatilho lidos da sessão real, separados do placar");
            Check(stats.Bottom < host.Height / 2 - 15, "Estatísticas deixam livre o título de pausa");
            Click(bottom, "Filtrar por molas");
            var detailsHit = Target(bottom, "Mola de ensaio");
            Check(diagnosticRows.Count == 1 && detailsHit.Tip.Contains("alvo 15°") &&
                detailsHit.Tip.Contains("rigidez 32") && detailsHit.Tip.Contains("amortecimento 2"),
                "Alteração real da mola por script chega à lista e à dica sem reiniciar a partida");
            Check(detailsHit.Tip.Contains("dinâmico 0,25") && detailsHit.Tip.Contains("estático 0,75") &&
                !DiagnosticBody.Read(moving).Spring, "Atrito alterado em Play aparece no painel, preservando o componente de autoria");
            WindowShot("mola");
            Click(bottom, "Filtrar por todos");
            var target = session.Scene.Objects("entities").First(e => e["collider"] != null);
            var state = session.Scene.ToJsonString();
            Click(bottom, "Buscar por nome");
            assetFilter.Text = target.S("name");
            Down(this, new KeyEventArgs(Keys.P));
            Check(assetFilter.Enabled && assetFilter.Focused && paused && game == session, "O campo de busca na pausa não aciona comandos da partida");
            Click(bottom, "Enquadrar na Cena · " + target.S("name"));
            Click(bottom, "Limpar busca"); DrawFrame();
            Check(game == session && paused && !ViewingGame && selected == target.S("id") &&
                state == session.Scene.ToJsonString(), "Enquadrar em Play sem editar a sessão");
            var transient = target.DeepClone().AsObject();
            transient["id"] = Guid.NewGuid().ToString();
            transient["name"] = "Objeto temporário";
            session.Scene.A("entities").Add(transient);
            DrawFrame();
            Click(bottom, "Filtrar por todos");
            bottom.Offset = int.MaxValue / 2;
            Click(bottom, "Objeto temporário");
            Check(selected == transient.S("id") && hierarchy.Any(t => t.obj == transient), "Seleção de objeto temporário na partida");
            session.Scene.A("entities").Remove(transient);
            Stop(); DrawFrame();
            LocateDiagnostic(target, true);
            Check(game == null && selected == original.S("id") && lens == camera && history == (undo.Count, redo.Count) &&
                document == project.ToJsonString(), "Stop restaura seleção e lente e ignora clique antigo");
        }
        finally
        {
            if (game != null) Stop();
            gamePointer = previous;
            (confineOnPlay, maximizeOnPlay) = settings;
        }
        ClientSize = new(1920,1009);
        ResetLayout();
        LoadProject(Read(Library("prism.somnium")));
        VerifyDockFocus(Check);
        File.WriteAllText(Path.Combine(test!, "diagnosticos.json"), JsonSerializer.Serialize(new { passed = checks.Count, checks }, Pretty));
    }
}
