// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Cenários de autoria executados na janela de teste, sem gravar na biblioteca do usuário.
    async Task VerifyEditor(bool workspaceOnly = false)
    {
        var checks = new List<string>();
        void Check(bool ok, string label) { Expect(ok, "Editor / " + label); checks.Add(label); }
        static void Paint(DockSurface panel)
        {
            using var bmp = new Bitmap(panel.Width, panel.Height);
            panel.DrawToBitmap(bmp, panel.ClientRectangle);
        }
        static Hit Get(DockSurface panel, string label)
        {
            Paint(panel);
            return panel.Targets.LastOrDefault(h => h.Tip == label && h.Click != null) ??
                throw new InvalidDataException("Controle ausente em " + panel.AccessibleName + " / " + label);
        }
        static Point Center(Hit hit) => new(hit.Area.X + hit.Area.Width / 2, hit.Area.Y + hit.Area.Height / 2);
        static void Click(DockSurface panel, string label) => panel.Exercise(Center(Get(panel, label)));
        var previous = ClientSize;
        ClientSize = new(1920, 1009);
        if (args.Contains("--terrain-checks"))
        {
            await VerifyTerrain(Check);
            File.WriteAllText(Path.Combine(test!, "terrain.json"),
                JsonSerializer.Serialize(new { adapter, passed = checks.Count, checks }, Pretty));
            return;
        }
        VerifyComponents(Check);
        VerifyBodyInspector(Check);
        await VerifyScriptLayout(Check);
        await VerifyCodeIntegration(Check);
        VerifyInspectorFilter(Check);
        VerifySelectionHistory(Check);
        VerifyInspectorDebug(Check);
        VerifyHierarchy(Check);
        VerifyOrbitFocus(Check);
        VerifyVisibleFaces(Check);
        await VerifyTerrain(Check);
        await VerifySelectionFollow(Check);
        ClientSize = new(1920, 1009);
        LoadProject(Read(Library("prism.somnium")));
        DrawFrame(); WindowShot("editor-prisma");
        Paint(tutorials);
        Check(tutorials.Targets.Any(h => h.Tip=="Conheça a cena"),"Lista inicial de tutoriais visível");
        Click(tutorials, "Primeiros passos"); Paint(tutorials);
        Check(!tutorials.Targets.Any(h=>h.Tip=="Conheça a cena") && tutorials.Targets.Any(h=>h.Tip=="Criação e código"),
            "Recolher uma seção preserva as outras aulas");
        Click(tutorials,"Primeiros passos");
        using (var bar = new Bitmap(top.Width,top.Height))
        {
            top.DrawToBitmap(bar,top.ClientRectangle);
            Check(bar.GetPixel(top.Width-4,3).GetBrightness()<.4f,"Menu superior integrado ao tema escuro");
        }
        Check(CurrentMaterial.S("name") == "Material_Lua" && previewImage != null, "Material e prévia ao abrir Prisma");
        var originalProject = project.DeepClone().AsObject();
        VerifyProjectBrowser(Check);
        VerifySavedSearches(Check);
        VerifyQuickSearch(Check);
        VerifyDockFocus(Check);
        VerifyLayoutLibrary(Check);
        VerifySceneBookmarks(Check);
        VerifyReferencePicker(Check);
        VerifySceneReferences(Check);
        await VerifyPlayWorkspace(Check);
        await VerifyPhysicsTiming(Check);
        await VerifyCameraTransform(Check);
        LoadProject(originalProject.DeepClone().AsObject());
        if (workspaceOnly)
        {
            PickEntity(scene.Objects("entities").Single(e => e.S("name") == "01_Bloco_Verde").S("id"));
            VerifyPlanarView(Check);
            ViewTab(true); ChooseGameSize(5); DrawFrame();
            VerifyGameFormats(Check);
            var summary = new { adapter = gpu!.Adapter, passed = checks.Count, checks };
            File.WriteAllText(Path.Combine(test!, "workspace.json"), JsonSerializer.Serialize(summary, Pretty));
            return;
        }
        {
            ShowFolder("materials"); assetFilter.Text = "Material_Lua";
            Paint(left); Paint(bottom);
            int index = hierarchy.FindIndex(entry => entry.obj.S("name") == "01_Bloco_Verde");
            var entity = hierarchy[index].obj;
            var row = new Point(TreeWidth - 20, TreeBody + (index + 1) * TreeRow + TreeRow / 2 - left.Offset);
            var material = VisibleProjectItems().Single();
            var before = entity["mesh"]!.ToJsonString();
            var origin = Center(Get(bottom,material.Label));
            var target = bottom.PointToClient(left.PointToScreen(row));
            Check(HierarchyObjectAt(row) == entity.S("id") && material.Kind == "materials",
                "Destino da Hierarquia corresponde à linha do bloco");
            bottom.Exercise(origin, target);
            Check(selected == entity.S("id") && ActiveEntity!["mesh"].S("material") == material.Id && undo.Count == 1,
                "Arrastar um material do Projeto para a Hierarquia aplica na malha de destino");
            History(false);
            Check(scene.Item("entities", entity.S("id"))!["mesh"]!.ToJsonString() == before,
                "Desfazer a transferência entre painéis restaura a malha");
        }
        LoadProject(originalProject.DeepClone().AsObject());
        {
            var model = StoreTemplate(project, "Kit de exploração");
            var stored = Read(model.File);
            using var photo = Image.FromFile(model.Cover);
            Check(JsonNode.DeepEquals(originalProject, project) && stored.S("id") != project.S("id") && photo.Width == 640 && photo.Height == 360,
                "Gerar modelo com miniatura Direct3D sem tocar no projeto original");
            var base2d = Read(Library("stars.somnium"));
            StoreTemplate(base2d, "Kit de plataforma");
            StoreTemplate(Read(Library("archipelago.somnium")), "Kit de ilhas");
            var yours = ReadTemplates();
            Check(yours.Count == 3 && yours.Any(m => m.Mode == "2D") && yours.Contains(model), "Listar modelos pessoais 2D e 3D");
            HubShot("editor-modelos", new Size(1440, 900), true);
            await OpenInitialProject(new(ProjectKind.Model, model.File, "Minha primeira fase"));
            var started = project;
            Check(started.S("name") == "Minha primeira fase" && started.S("id") != stored.S("id") && JsonNode.DeepEquals(started["assets"], stored["assets"])
                && JsonNode.DeepEquals(started["scripts"], stored["scripts"]) && JsonNode.DeepEquals(Read(model.File), stored), "Criar projeto independente mantendo códigos, recursos e modelo");
            await OpenInitialProject(new(ProjectKind.Template, "prism", "Prisma de teste"));
            Check(filename == null && project.S("name") == "Prisma de teste" && project.S("id") != originalProject.S("id"),
                "Os modelos do Hub abrem com o nome escolhido e identidade própria");
            ClientSize = new(1920, 1009); LoadProject(originalProject.DeepClone().AsObject());
        }
        await VerifySourceProjects(Check);
        LoadProject(originalProject.DeepClone().AsObject()); DrawFrame();
        {
            var defaults = shortcuts;
            bool blocked = false;
            var prefs = new ShortcutMap();
            try { prefs.Assign("move", Keys.E); } catch (InvalidDataException) { blocked = true; }
            Check(blocked && prefs.Find(Keys.E)?.Id == "rotate" && prefs.Find(Keys.W)?.Id == "move", "Atalhos conflitantes preservam combinações originais");
            prefs.Assign("move", Keys.E, true); prefs.Assign("logic", Keys.Control | Keys.L);
            prefs.Assign("export", Keys.Control | Keys.Alt | Keys.B); prefs.Assign("save", Keys.None);
            prefs.Save(ShortcutPath); LoadShortcuts();
            Check(shortcuts["logic"] == (Keys.Control | Keys.L) && shortcuts.Find(Keys.Control | Keys.S) == null && shortcuts.Menu("Ctrl+Shift+B") == "Ctrl+Alt+B", "Salvar e ler atalhos personalizados");
            view.Focus();
            Check(EditorKeys(new KeyEventArgs(Keys.W)) && currentTool == SceneTool.Rotate && EditorKeys(new KeyEventArgs(Keys.E)) && currentTool == SceneTool.Move,
                "Teclas trocadas controlam ferramentas da cena");
            Check(!ShortcutMap.Allowed(Keys.Escape) && !ShortcutMap.Allowed(Keys.Alt | Keys.F4) && !ShortcutMap.Allowed(Keys.F11), "Preservar comandos de sistema");
            using var dialog = new ShortcutDialog(shortcuts);
            dialog.StartPosition = FormStartPosition.Manual; dialog.Location = new Point(-16000, -16000); dialog.FormBorderStyle = FormBorderStyle.None;
            dialog.Show(this); await Task.Yield();
            using var snap = new Bitmap(dialog.Width, dialog.Height);
            dialog.DrawToBitmap(snap, dialog.ClientRectangle); snap.Save(Path.Combine(test!, "editor-atalhos.png"), ImageFormat.Png);
            dialog.Edited.Assign("move", Keys.Q, true);
            Check(shortcuts["move"] == Keys.E && dialog.Edited["hand"] == Keys.E, "Cancelar edição de atalhos preserva perfil ativo");
            dialog.Hide(); shortcuts = defaults; File.Delete(ShortcutPath); view.Focus();
        }
        using (var guide = new GuideWindow())
        {
            guide.StartPosition = FormStartPosition.Manual; guide.Location = new Point(-16000, -16000); guide.FormBorderStyle = FormBorderStyle.None;
            guide.Show(this); await Task.Yield();
            Check(guide.Count >= 28 && guide.ReadText.Contains("Primeira cena"), "Índice e apresentação do guia local");
            guide.Filter = "escada prisma";
            Check(guide.ReadText.Contains("escada", StringComparison.OrdinalIgnoreCase), "Pesquisa em todos os capítulos do guia");
            guide.Filter = "atenuacao";
            Check(guide.ReadText.Contains("atenuação", StringComparison.OrdinalIgnoreCase), "Palavra sem acento encontra trecho acentuado");
            guide.Filter = "somnium-inexistente";
            Check(guide.ReadText.Contains("Nenhum resultado"), "Guia sem resultados");
            guide.Filter = ""; await Task.Yield();
            using var bmp = new Bitmap(guide.Width, guide.Height);
            guide.DrawToBitmap(bmp, guide.ClientRectangle);
            bmp.Save(Path.Combine(test!, "editor-guia.png"), ImageFormat.Png); guide.Hide();
        }
        await VerifyDiscovery(Check);
        LoadProject(originalProject.DeepClone().AsObject());
        await VerifyMaterialPrograms(Check);
        LoadProject(originalProject.DeepClone().AsObject());
        await VerifySurfaceMaps(Check);
        await VerifyLighting(Check);
        LoadProject(originalProject.DeepClone().AsObject());
        await VerifyLayers(Check);
        LoadProject(originalProject.DeepClone().AsObject());
        await VerifyLevels(Check);
        await VerifyComposition(Check);
        await VerifyHangar(Check);
        LoadProject(originalProject.DeepClone().AsObject());
        await VerifyTransfer(Check);
        LoadProject(originalProject.DeepClone().AsObject());
        PickEntity(scene.S("camera")); DrawFrame();
        Check(cameraRenderer != null && cameraImage != null && cameraRenderer.DrawCount > 0 && Math.Abs(cameraImage.Width / (float)cameraImage.Height - 16f / 9) < .03f,
            "Prévia Direct3D da câmera selecionada com proporção de jogo");
        WindowShot("editor-camera");
        viewButtons.Single(b => b.Key == "camera-inset-3").Run();
        var mainId = scene.S("camera");
        PickEntity(scene.Objects("entities").First(e => e.S("name") == "01_Bloco_Verde").S("id")); DrawFrame();
        Check(pinnedCamera == mainId && cameraSource == mainId && cameraImage != null, "Manter a câmera fixa ao editar um objeto");
        int oldSize = cameraImage!.Width;
        viewButtons.Single(b => b.Key == "camera-inset-2").Run(); DrawFrame();
        Check(cameraImage!.Width > oldSize, "Ampliar a prévia da câmera");
        viewButtons.Single(b => b.Key == "camera-inset").Run(); DrawFrame();
        Check(lens != null && Vector3.Distance(SceneData.Vec(lens["position"]), SceneData.Vec(GameLens()!["position"])) < .001f &&
            JsonNode.DeepEquals(originalProject, project), "Olhar pela câmera sem modificar o projeto");
        viewButtons.Single(b => b.Key == "camera-inset-3").Run(); DrawFrame();
        Check(cameraImage == null && cameraRenderer == null, "Soltar prévia e liberar a segunda câmera");
        LoadProject(originalProject.DeepClone().AsObject());
        Check(left.Right < host.Left && host.Right < right.Left && right.Right < tutorials.Left && bottom.Top > host.Bottom,
            "Sem sobreposição dos painéis em 1920 × 1009");
        Paint(tools);
        tools.Exercise(new Point(105, 9), new Point(425, 127));
        DrawFrame();
        Check(secondGpu != null && secondHost.Visible && secondHost.Left > host.Right && secondGpu.DrawCount > 0, "Arrastar aba e renderizar em colunas");
        var greenBlock = scene.Objects("entities").First(e => e.S("name") == "01_Bloco_Verde");
        var projected = gpu!.ScreenPoint(SceneData.Transform(greenBlock).Translation);
        Check(projected.HasValue && projected.Value.X > view.Width * .08f, "Enquadramento do bloco preservado na vista estreita");
        WindowShot("editor-duplo");
        Click(secondTabs, "Trocar as vistas"); DrawFrame();
        Check(previewGame && !gpu!.ShowGrid && secondGpu!.ShowGrid, "Alternar foco entre as câmeras");
        ViewTab(false); ApplyLayout(3); DrawFrame();
        Check(secondHost.Visible && secondHost.Top > host.Bottom, "Cena e jogo em linhas");
        Click(secondTabs, "Recolher vista"); ApplyLayout(0); DrawFrame();
        Check(!secondHost.Visible && secondGpu == null && tutorials.Visible, "Recolher vista e restaurar layout");
        FrameDebugger(); DrawFrame(); int total = gpu.DrawCount;
        Check(total > 3 && gpu.DrawEvents.Count == total && gpu.DrawEvents.Any(x => x.SubjectId == greenBlock.S("id")), "Rastrear os objetos das chamadas de desenho");
        Check(gpu.ColorBatches == total, "O depurador isola cada desenho da cena");
        LimitDraw(2); DrawFrame();
        Check(gpu.DrawCount == 2 && gpu.DrawEvents.Count == total && gpu.TriangleCount == gpu.DrawEvents.Take(2).Sum(d => d.Triangles), "Reproduzir as duas primeiras chamadas");
        ChooseShading(SceneShading.ShadedWire); DrawFrame();
        Check(gpu.DrawCount > total && gpu.DrawEvents.Any(d => d.Stage == "Arestas"), "Sobrepor passe aramado");
        WindowShot("editor-quadro");
        ChooseShading(SceneShading.Normals); DrawFrame();
        using (var normals = gpu.Capture())
        {
            ChooseShading(SceneShading.Shaded); ShowTab(1); commandsVisible = false; DrawFrame();
            using var lit = gpu.Capture();
            int diff = 0;
            for (int y = 0; y < lit.Height; y += 10) for (int x = 0; x < lit.Width; x += 10)
                if (normals.GetPixel(x, y).ToArgb() != lit.GetPixel(x, y).ToArgb()) diff++;
            Check(diff > 30 && gpu.DrawCount == total && gpu.DrawEvents.Count == 0, "Alternar normais, restaurar iluminação e sair do depurador");
        }
        Check(gpu.GpuMilliseconds > 0 && double.IsFinite(gpu.GpuMilliseconds), "Consultar a duração do quadro na GPU");
        using (var window = new VolumeWindow(this))
        {
            window.StartPosition = FormStartPosition.Manual; window.Location = new Point(-16000, -16000); window.FormBorderStyle = FormBorderStyle.None;
            window.Show(this); await Task.Yield();
            window.SetLook(Catalog.Objects("looks").Single(l => l.S("key") == "noir")["profile"]!.AsObject());
            Check(window.Result.Grade.Z == -1 && window.Result.GrainSettings.X == .85f &&
                window.Result.Radial == new System.Numerics.Vector4(.5f,.5f,1,.56f) && window.Result.BloomTint.W == 1.02f,
                "Predefinição Noir do Hub altera a lente, a saturação e a resposta à luz");
            window.SetLook(Catalog.Objects("looks").Single(l => l.S("key") == "amber")["profile"]!.AsObject());
            Check(window.Result.BloomTint.X == 1 && window.Result.BloomTint.Z < window.Result.BloomTint.Y &&
                window.Result.BloomTint.Y < .55f && window.Result.BloomTint.W == 1,
                "Âmbar converte a cor do brilho em luz linear e redefine a escala da lente");
            window.SetLook(6);
            var cinema = window.Result;
            Check(cinema.GrainSettings.Y == 1 && cinema.LiftGrade.Z == 1.04f &&
                cinema.GammaGrade.W == .03f && cinema.GainGrade.X == 1.1f &&
                window.Profile!.A("overrides").Count == 12, "Cinema âmbar ativa apenas as três rodas de cor");
            window.SetLook(2);
            var graded = window.Result;
            Check(graded.GrainSettings.Y == 0, "Um perfil antigo não herda a graduação do anterior");
            Check(graded.Glare.X > 0 && graded.Grade.W > .8f && graded.Film.Y < .8f, "Perfil de cor e bloom no renderizador");
            using (var capture = window.CaptureEditor()) capture.Save(Path.Combine(test!, "editor-volumes.png"), ImageFormat.Png);
            window.Compare(); Check(window.Result == default, "Comparar volumes com a imagem original");
            window.Compare(); window.Add(true); window.SetLook(4);
            Check(window.Result.Grade.Z == -1 && window.List.Count == 2, "Volume esférico local sobreposto ao global");
            window.Undo(false); window.Undo(false);
            Check(window.List.Count == 1 && window.Result == graded, "Desfazer dois ajustes de pós-processamento");
            window.Undo(true);
            var local = window.Profile!;
            var localCenter = SceneData.Vec(local["center"]);
            Check(Math.Abs(ColorVolume.Weight(local, localCenter + new Vector3(7, 0, 0)) - .5) < .001 && ColorVolume.Weight(local, localCenter + new Vector3(10, 0, 0)) == 0,
                "Atenuação de um volume local em função da câmera");
            window.Link(scene.S("camera"));
            Check(window.Profile.S("owner") == scene.S("camera") && window.Profile!["ownerOrigin"] != null &&
                SceneData.Vec(window.Profile!["center"]) == localCenter, "Vincular o volume à câmera mantendo a região");
            window.SetLook(4);
            Check(window.Profile.S("owner") == scene.S("camera") && window.Result.Grade.Z == -1, "Predefinições preservam a referência");
            using (var capture = window.CaptureEditor()) capture.Save(Path.Combine(test!, "editor-volume-local.png"), ImageFormat.Png);
            window.Link("");
            Check(window.Profile!["owner"] == null && window.Profile!["ownerOrigin"] == null, "Desvincular volume");
            window.Undo(false);
            Check(window.Profile.S("owner") == scene.S("camera"), "Desfazer desvinculação do volume");
            var volumeTest = originalProject.DeepClone().AsObject();
            volumeTest.A("scenes")[0]!["volumes"] = window.List.DeepClone();
            using var validation = new NativeSession();
            var reopened = await validation.ValidateAsync(volumeTest);
            Check(reopened.A("scenes")[0].A("volumes").Count == 2, "Salvar e validar volumes em .somnium");
            window.Hide();
        }
        using (var form = new Workshop(this, "Prisma/Criar escada"))
        {
            form.StartPosition = FormStartPosition.Manual; form.Location = new Point(-16000, -16000); form.FormBorderStyle = FormBorderStyle.None;
            form.Show(this); await Task.Yield();
            Check(JsonNode.DeepEquals(project.A("editorTools"), form.Sources), "Abrir ferramenta sem modificar o arquivo fonte");
            await form.CompileAsync();
            Check(form.ActionCount == 2, "Descobrir extensões de editor sem executar");
            await form.PreviewAsync();
            Check(form.CanApply && form.Output!.A("selection").Count == 8 && scene.A("entities").Count == 24, "Prévia de um comando C# sobre uma cópia da cena");
            using (var capture = form.CaptureEditor())
            {
                capture.Save(Path.Combine(test!, "editor-extensoes.png"), ImageFormat.Png);
                Check(capture.GetPixel(16, 3).ToArgb() != Chrome.Body.ToArgb(), "Barra de ações e área de código na janela de extensões");
            }
            AcceptTools(form); form.Hide();
            Check(scene.A("entities").Count == 32 && selection.Count == 8 && undo.Count == 1, "Incorporar oito objetos com uma transação de editor");
            History(false);
            Check(scene.A("entities").Count == 24, "Desfazer o resultado da extensão");
        }
        LoadProject(originalProject.DeepClone().AsObject()); DrawFrame(); var firstScene = scene;
        var firstId = scene.S("id");
        DuplicateScene(firstScene);
        var secondId = scene.S("id");
        Check(firstId != secondId && firstScene.S("camera") == scene.S("camera") && scene.Item("entities", scene.S("camera"))?["camera"] != null,
            "Duplicar uma cena e preservar a câmera e os identificadores locais");
        var firstObj = firstScene.Objects("entities").First();
        scene.Objects("entities").First()["name"] = "Alteração isolada";
        Check(firstObj.S("name") != "Alteração isolada" && SceneDependency(firstScene) != null, "Independência da cópia e proteção à cena inicial");
        MoveScene(scene, -1);
        Check(scene.GetElementIndex() == 0 && project.S("start") == firstId, "Ordenar cenas sem trocar a inicial");
        firstObj["rules"] ??= new JsonArray();
        firstObj.A("rules").Add(new JsonObject { ["action"] = "scene", ["target"] = secondId });
        Check(SceneDependency(scene)?.Contains(firstObj.S("name")) == true, "Proteger cena usada em uma regra de transição");
        firstObj.A("rules").RemoveAt(firstObj.A("rules").Count - 1);
        DeleteScene(scene, false);
        Check(scene.S("id") == firstId && project.Item("scenes", secondId) == null, "Excluir uma cena e voltar à inicial");
        History(false); Check(scene.S("id") == secondId, "Restaurar a cena com Ctrl+Z");
        Check(SearchMatch("Física  /  Colisor", "colis fisi") && !SearchMatch("Malha", "Câmera"), "Buscar por palavras sem acentos");
        string amber = scene.Objects("entities").First(e => e.S("name") == "02_Bloco_Âmbar").S("id");
        PickEntity(amber); PickFromViewport(greenBlock.S("id"), true);
        var phys = ActiveEntity!["collider"]!.AsObject();
        EditSharedField(ActiveEntity!, phys, "collider", "bounce", .79);
        Check(SelectedObjects.Count(o => o["collider"].N("bounce") == .79) == 2, "Editar campo de um componente na seleção múltipla");
        CopyComponent(ActiveEntity!, "collider");
        PickEntity(""); CreateEntity("box"); var next = selected;
        await PasteComponents(componentData!, [next]);
        Check(ActiveEntity!["collider"].N("bounce") == .79, "Colar componente em outro objeto e validar o projeto");
        History(false); Check(ActiveEntity!["collider"] == null, "Desfazer o componente sem remover o objeto");
        var crystal = scene.Objects("entities").First(o => o.S("name") == "Prisma 1");
        bool wrongParent = false;
        try { await PasteComponents(componentData!, [crystal.S("id")]); } catch (InvalidDataException) { wrongParent = true; }
        Check(wrongParent && crystal["collider"] == null, "Bloquear colagem incompatível sem alterar a cena");
        var component = crystal.Objects("components").First();
        CopyComponent(crystal, "components", component);
        await PasteComponents(componentData!, [next]);
        var applied = ActiveEntity!.Objects("components").Last();
        Check(applied.S("id") != component.S("id") && JsonNode.DeepEquals(applied["values"], component["values"]), "Preservar campos e criar identidade para o script colado");
        await WriteRecovery();
        Check(journal != null && File.Exists(journal) && Read(journal).S("id") == project.S("id"), "Criar uma cópia de recuperação local");
        string priorJournal = journal!, sourceId = project.S("id");
        await OpenInitialProject(new(ProjectKind.Recovery, priorJournal));
        Check(!File.Exists(priorJournal) && filename == null && project.S("id") != sourceId && scene.Item("entities", next) != null,
            "Reabrir uma cópia sem sobrescrever o original");
        LoadProject(originalProject.DeepClone().AsObject()); DrawFrame();
        Check(previewImage!.GetPixel(192, 192).ToArgb() != previewImage.GetPixel(1, 1).ToArgb(), "Leitura da esfera em Direct3D 12");
        string originalSurface = CurrentMaterial!.ToJsonString();
        var rail = Get(details, "Suavidade  ·  Ajustar");
        var start = Center(rail); var finish = new Point(rail.Area.Right - 8, start.Y);
        details.Exercise(start, finish); DrawFrame();
        Check(CurrentMaterial!.N("roughness") < .12 && undo.Count == 1, "Controle deslizante com uma única transação");
        Click(top, "Desfazer   Ctrl + Z");
        Check(CurrentMaterial!.ToJsonString() == originalSurface, "Desfazer no material");
        Click(top, "Refazer   Ctrl + Y");
        Check(CurrentMaterial!.N("roughness") < .12, "Refazer no material");
        History(false); DrawFrame();
        Click(left, "01_Bloco_Verde");
        Check(ActiveEntity.S("name") == "01_Bloco_Verde" && CurrentMaterial == null, "Clique na Hierarquia atualiza o Inspetor");
        string block = selected; string original = project.ToJsonString();
        DrawFrame(); WindowShot("editor-inspetor");
        var pos = Get(details, "Posição X  ·  Clique para editar ou arraste");
        details.Exercise(Center(pos));
        Check(activeField != null, "Campo numérico em linha");
        activeField!.Text = "5,125"; view.Focus();
        Check(activeField == null && Math.Abs(SceneData.Number(ActiveEntity!["position"]![0]) - 5.125f) < 1e-5, "Entrada decimal pt-BR");
        History(false);
        Check(original == project.ToJsonString(), "Desfazer a posição sem perda de dados");
        var savedFile = Path.Combine(test!, "valor-em-edicao.somnium");
        SaveTo(savedFile);
        details.Exercise(Center(Get(details, "Posição X  ·  Clique para editar ou arraste")));
        activeField!.Text = "0,75";
        Down(this, new KeyEventArgs(Keys.Control | Keys.S));
        Check(activeField == null && SceneData.Number(Read(savedFile).A("scenes")[0].Item("entities", block)!["position"]![0]) == .75f,
            "Ctrl+S confirma o campo em edição antes de gravar"); History(false);
        Click(right, "Fixar no Inspetor"); Click(left, "02_Bloco_Âmbar");
        Check(InspectedObject.S("id") == block && selected != block, "Inspeção fixada");
        Click(right, "Desafixar"); Check(InspectedObject == ActiveEntity, "Liberar o Inspetor");
        PickFromViewport(block, true);
        Check(selection.Count == 2, "Seleção múltipla");
        EditTransform(ActiveEntity!, "position", 1, 3.75);
        Check(SelectedObjects.All(o => SceneData.Number(o["position"]![1]) == 3.75f), "Transformação de grupo");
        History(false);
        int count = scene.A("entities").Count;
        PickEntity(block); Down(this, new KeyEventArgs(Keys.Control | Keys.D));
        Check(scene.A("entities").Count == count + 2 && ActiveEntity!.S("id") != block &&
            scene.Objects("entities").Count(e => e.S("parent") == selected) == 1, "Duplicação com filhos e novos identificadores");
        DeleteObject(); Check(scene.A("entities").Count == count, "Excluir ramo sem deixar órfãos");
        PickEntity(block); var key = project.Objects("materials").First(m => m.S("name") == "Material_Lua").S("id");
        ApplyMaterial(key); Check(ActiveEntity!["mesh"].S("material") == key, "Vincular material");
        ChooseMaterial(key); SetSurface(CurrentMaterial!, "color", "#eb7656");
        Check(ActiveEntity["mesh"].S("color") == "#eb7656", "Propagar uma alteração no material");
        PickEntity(""); CreateEntity("box"); string a = selected;
        CreateEntity("sphere"); string b = selected;
        EditTransform(ActiveEntity!, "position", 0, 4);
        ParentTo(a); Check(ActiveEntity!.S("parent") == a, "Definir pai");
        PickEntity(a); bool rejected = false;
        try { ParentTo(b); } catch (InvalidDataException) { rejected = true; }
        Check(rejected && ActiveEntity!.S("parent") == "", "Impedir ciclo na hierarquia");
        PickEntity(b); ParentTo("");
        Check(ActiveEntity!.S("parent") == "" && Math.Abs(SceneData.Number(ActiveEntity["position"]![0]) - 4) < .0001, "Preservar posição no mundo ao remover pai");
        PickManyFromViewport([a, b], false); string group = Id(); ParentTo(group, "Grupo de testes");
        Check(scene.Objects("entities").Count(e => e.S("parent") == group) == 2, "Agrupar objetos");
        var center = SceneData.Transform(scene.Item("entities", group)!).Translation;
        Check(Math.Abs(center.X - 2) < .001, "Pivô ao centro do grupo");
        VerifyPlanarView(Check);
        Click(tools, "Prévia da câmera do jogo"); DrawFrame();
        Check(ViewingGame && game == null && Math.Abs((double)view.Width / view.Height - 16.0 / 9) < .02, "Prévia com proporção do projeto");
        Check(HudPreview().OfType<JsonObject>().Any(i => i.S("text").Contains("0 / 4")), "Interface do jogo na prévia");
        ChooseGameSize(5); DrawFrame();
        Check(Math.Abs(view.Width / (double)view.Height - 9.0 / 16) < .01, "Proporção vertical independente do projeto");
        VerifyGameFormats(Check);
        ChooseGameSize(0); Click(gamebar, "Estatísticas"); DrawFrame();
        Check(stats.Visible && gamebar.Visible, "Controles da vista Jogo");
        Click(stats, "Abrir Profiler"); DrawFrame();
        Check(tab == 3 && !assetFilter.Visible && samples.Count > 0, "Amostras de desempenho");
        Check(samples.Last().ColorBatches > 0 && samples.Last().ColorBatches <= samples.Last().Calls && ProfileCsv().Contains("shadow_batches"), "Contagem de lotes da GPU e passes de sombra no Profiler");
        Check(ProfileCsv().Contains("hidden_by_lod,frustum_culled") && samples.Last().Culled >= 0, "Estatísticas de descarte por câmera e níveis de detalhe");
        Click(bottom, "Gravar ou congelar amostras");
        int captured = samples.Count; DrawFrame();
        Check(samples.Count == captured && ProfileCsv().Split('\n').Length == captured + 2, "Congelar e exportar medições");
        Click(bottom, "Gravar ou congelar amostras"); Click(stats, "Ocultar estatísticas"); DrawFrame();
        WindowShot("editor-profiler");
        Click(bottom, "Fechar Profiler");
        Click(tools, "Vista da cena"); DrawFrame();
        Check(!ViewingGame && view.Size == host.Size, "Restaurar vista de edição");
        Click(bottom, "Mensagens, avisos e diagnósticos"); Check(tab == 2, "Abrir Console");
        ClearLogs(); Log("Verificação de física"); assetFilter.Text = "fisica"; Log("Verificação de física"); Log("Outro evento");
        Click(bottom, "Agrupar mensagens iguais");
        Check(ConsoleLines().Count == 1 && ConsoleLines()[0].repeat == 2 && LogText().Contains("×2"), "Preservar filtro e agrupar mensagens repetidas");
        Click(bottom, ConsoleLines()[0].entry.ToString());
        Check(logFocus == ConsoleLines()[0].entry.Id, "Selecionar o grupo para ler a mensagem do Console");
        Click(bottom, "Agrupar mensagens iguais"); assetFilter.Clear(); ClearLogs();
        Log("Teste"); LogWarning("Teste", "Renderização");
        string consoleStack = Environment.StackTrace.ReplaceLineEndings("\n");
        LogRuntime("Teste", true, false, "Teste.cs(7,3)", consoleStack);
        Click(bottom, "Mostrar somente avisos");
        Check(ConsoleLines().Count == 1 && LogText().Contains("Renderização"), "Separar avisos no Console");
        Click(bottom, "Mostrar somente erros"); assetFilter.Text = "Teste.cs";
        Check(ConsoleLines().Count == 1 && LogText().Contains(consoleStack), "Pesquisar origem e preservar pilha");
        assetFilter.Clear(); Click(bottom, "Mostrar somente mensagens");
        Check(ConsoleLines().Count == 1 && ConsoleLines()[0].entry.Level == ConsoleLevel.Message, "Filtrar mensagens comuns");
        Click(bottom, "Todas as mensagens"); ClearLogs();
        Log("Cena carregada • Prisma");
        Log("Compilação dos scripts C# concluída.");
        Log("Iluminação da cena • Luz direcional ativa. As alterações feitas durante a prévia são descartadas ao voltar à edição.");
        Click(bottom, logs[^1].ToString());
        DrawFrame(); WindowShot("editor-console");
        ClearLogs();
        Click(bottom, "Biblioteca do projeto"); Check(tab == 1, "Retornar ao Projeto");
        Click(bottom, "Scripts"); Check(folder == "scripts" && Entries("scripts").Count() == 2, "Scripts na biblioteca");
        Click(bottom, "Materiais"); Click(bottom, "Material_Lua"); Check(materialId == key, "Selecionar material pelo projeto");
        Check(LessonNames.Length >= 8 && Enumerable.Range(0, LessonNames.Length).All(i => Instructions(i).Count >= 3),
            "Tutoriais de cena, animação, testes e distribuição das fontes");
        OpenLesson(4); DrawFrame(); WindowShot("editor-tutorial");
        Click(tutorials, "Avançar");
        Check(lessonStep == 1 && Instructions(lesson)[lessonStep].Label == "Abrir Pincel de objetos", "Abrir a etapa do pincel na aula de cenário");
        OpenLesson(0); Click(tutorials, "Selecionar 01_Bloco_Verde");
        Check(selected == block && lessonStep == 0, "Tutorial com seleção de objeto");
        Click(tutorials, "Avançar"); Click(tutorials, "Enquadrar o objeto");
        Check(lessonStep == 1 && lens != null, "Tutorial com enquadramento"); EndLesson();
        string file = Path.Combine(test!, "edicao.somnium");
        SaveTo(file); using (var service = new NativeSession())
        {
            var check = await service.ValidateAsync(Read(file));
            Check(check.Item("materials", key).S("color") == "#eb7656" && check.Item("scenes", scene.S("id"))!.Item("entities", block)!["mesh"].S("material") == key,
                "Salvar e validar o projeto com os vínculos");
            Check(check.Item("scenes", scene.S("id"))!.Item("entities", b)!.S("parent") == group, "Reabrir hierarquia com pai");
        }
        ClientSize = new Size(1100, 680); DrawFrame(); WindowShot("editor-compacto");
        Check(!tutorials.Visible && host.Width > 380 && right.Width >= 250 && bottom.Visible, "Adaptação à janela compacta");
        ClientSize = previous; ResetLayout();
        if (!warp)
        {
            string html = Path.Combine(test!, "Prisma.html"), copy = Path.Combine(test!, "Prisma.somnium");
            await PublishFile(1, html, originalProject);
            var document = File.ReadAllText(html);
            Check(document.Contains("id=\"somnium-runtime\"") && !document.Contains("id=\"somnium-compiler\"") &&
                !document.Contains("SOMNIUM_PAYLOAD") && !document.Contains("SOMNIUM_MANAGED_ASSETS"), "Exportação HTML com C# compilado");
            await PublishFile(3, copy, originalProject);
            Check(Read(copy).Objects("scripts").All(t => t.S("code").Length > 0), "Cópia de autoria com fontes C#");
            if (args.Contains("--exports"))
            {
                var zip = Path.Combine(test!, "Prisma-Windows.zip");
                await PublishFile(2, zip, originalProject);
                using var archive = System.IO.Compression.ZipFile.OpenRead(zip);
                Check(archive.GetEntry("Jogar.exe") != null && archive.GetEntry("Jogo.json") != null &&
                    archive.GetEntry("Runtime/compiler.bin") == null && !archive.Entries.Any(e => e.FullName.StartsWith("Library/")),
                    "Pacote ZIP do jogo com separação entre editor e jogador");
            }
        }
        var result = new { adapter = gpu!.Adapter, passed = checks.Count, checks };
        File.WriteAllText(Path.Combine(test!, "editor.json"), JsonSerializer.Serialize(result, Pretty));
    }
    async Task VerifyMaterialPrograms(Action<bool, string> check)
    {
        var model = new GraphModel(GraphModel.Preset("checker"));
        string program = MaterialProgram.Generate(model.Data);
        check(program.Contains("floor(") && program.Contains("albedo = clamp("), "Gerar HLSL a partir de conexões");
        bool rejected = false;
        try { model.Connect("out", "tiles", "a"); } catch (InvalidDataException) { rejected = true; }
        check(rejected && MaterialProgram.Generate(model.Data) == program, "Rejeitar ciclos e manter o grafo anterior");
        model.Insert("invert", 678, 91); string inverted = MaterialProgram.Generate(model.Data);
        model.Undo(false); check(MaterialProgram.Generate(model.Data) == program, "Desfazer inserção no grafo");
        model.Undo(true); check(MaterialProgram.Generate(model.Data) == inverted, "Refazer conexão");
        foreach (var op in MaterialProgram.Ops)
        {
            var sample = new GraphModel(null);
            sample.Insert(op.key, 0, 0); sample.SetOutput(); gpu!.CompileMaterial(sample.Data);
        }
        check(gpu!.ProgramCount >= MaterialProgram.Ops.Length, "Compilar cada operação do grafo no dispositivo");
        gpu.ReloadShaders();
        check(gpu.ProgramCount == 0, "Recarregar o pipeline e limpar as variantes antigas");
        var color = new GraphModel(null); color.Insert("color", 30, 33);
        color.Edit("color", "#ff0000"); color.SetOutput();
        SetSurface(CurrentMaterial!, "unlit", true);
        SetSurface(CurrentMaterial!, "graph", color.Data.DeepClone());
        DrawFrame();
        var red = previewImage!.GetPixel(192, 192);
        check(red.R > 245 && red.B < 12 && red.G < 12, "Executar um shader vermelho e ler seus pixels");
        color.Edit("color", "#00ff00"); SetSurface(CurrentMaterial!, "graph", color.Data.DeepClone());
        DrawFrame(); var green = previewImage!.GetPixel(192, 192);
        check(green.G > 245 && green.B < 12 && green.R < 12, "Trocar variante sem recriar o dispositivo");
        SetSurface(CurrentMaterial!, "graph", GraphModel.Preset("checker"));
        using (var editor = new GraphEditor(project, CurrentMaterial!, warp))
        {
            editor.StartPosition = FormStartPosition.Manual; editor.Location = new Point(-16000, -16000);
            editor.FormBorderStyle = FormBorderStyle.None;
            editor.Show(this); await Task.Yield();
            editor.DrawPreview(); using var image = editor.CaptureEditor();
            check(image.GetPixel(image.Width - 160, 143) != image.GetPixel(image.Width - 14, 48), "Exibir prévia compilada no grafo");
            image.Save(Path.Combine(test!, "editor-grafo.png"), ImageFormat.Png);
            editor.Close();
        }
        PickEntity(scene.Objects("entities").First(e => e.S("name") == "Piso").S("id"));
        var mat = project.Objects("materials").First(m => m.S("name") == "Material_Lua"); ApplyMaterial(mat.S("id"));
        using var service = new NativeSession();
        var validated = await service.ValidateAsync(project);
        var restored = validated.Item("scenes", scene.S("id"))!.Item("entities", selected)!["mesh"]!["graph"]!.AsObject();
        check(MaterialProgram.Generate(restored) == program, "Serializar o grafo com o material aplicado");
        if (!warp && !args.Contains("--graph")) await PublishFile(1, Path.Combine(test!, "Web-Graph.html"), validated);
    }
}
