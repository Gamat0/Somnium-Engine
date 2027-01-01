// SPDX-License-Identifier: MIT
using System.Runtime.InteropServices;
namespace Somnium.Windows;

internal sealed partial class HubWindow
{
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(nint hwnd, System.Text.StringBuilder text, int capacity);
    [DllImport("user32.dll")] static extern bool PostMessage(nint hwnd, uint msg, nint wparam, nint lparam);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(nint hwnd, int command);
    [DllImport("user32.dll")] static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);

    // O teste percorre os cartões do Hub e inicia os executáveis distribuídos.
    // O perfil temporário é herdado apenas pelos processos desta execução.
    internal static int CheckWindows(string output, bool warp)
    {
        string docs = Path.Combine(output, "Perfil");
        if (Directory.Exists(docs)) throw new IOException("Use uma pasta nova para o teste do Hub.");
        string projects = Directory.CreateDirectory(Path.Combine(docs, "Projetos")).FullName;
        Environment.SetEnvironmentVariable("SOMNIUM_TEST_ROOT", docs);
        Environment.SetEnvironmentVariable("SOMNIUM_TEST_OFFSCREEN", "1");
        string first = Path.Combine(projects, "Ateliê de Órbitas.somnium");
        string folder = Path.Combine(projects, "Jardim de luz");
        var second = new ProjectTree(folder);
        var flat = Read(Library("flat.somnium")); flat["name"] = "Ateliê de Órbitas";
        var space = Read(Library("space.somnium")); space["name"] = "Jardim de luz";
        var checks = new List<string>();
        void Check(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException(label);
            checks.Add(label);
        }
        var launched = new List<Process>();
        using var hub = new HubWindow(docs, warp) { ClientSize = new Size(1280, 768) };
        using var instance = WindowInstance.TryAcquire(DesktopLauncher.HubKey, hub)
            ?? throw new InvalidOperationException("Perfil de teste já em uso.");
        Exception? failure = null;
        int recentCount = 0;

        async Task Until(Func<bool> condition, string label)
        {
            var clock = Stopwatch.StartNew();
            while (!condition())
            {
                if (clock.Elapsed.TotalSeconds > 35 || Directory.EnumerateFiles(docs, "error-*.txt").Any())
                    throw new InvalidOperationException(label);
                await Task.Delay(80);
            }
        }
        void Paint(string name)
        {
            hub.LibraryPanel.LoadRecents();
            using var shot = new Bitmap(hub.ClientSize.Width, hub.ClientSize.Height);
            hub.LibraryPanel.DrawToBitmap(shot, hub.LibraryPanel.ClientRectangle);
            shot.Save(Path.Combine(output, name + ".png"), ImageFormat.Png);
        }
        async Task<(Process process, nint handle)> SelectProject(string path)
        {
            hub.lastEditor = null;
            hub.LibraryPanel.ExerciseProject(path);
            var editor = Process.GetProcessById(hub.lastEditor ?? throw new InvalidOperationException("Editor não iniciado."));
            launched.Add(editor);
            // Adquira o handle enquanto a janela ainda existe para consultar o código de saída depois.
            _ = editor.SafeHandle;
            string key = ProjectRequest.Key(path);
            string recent = Path.Combine(docs, "Preferencias", "Recentes");
            recentCount++;
            await Until(() => editor.HasExited || (WindowInstance.HandleFor(key) != 0 && Directory.Exists(recent)
                && Directory.EnumerateFiles(recent, "*.json").Count() == recentCount), "Carregamento do projeto " + path);
            nint handle = WindowInstance.HandleFor(key);
            GetWindowThreadProcessId(handle, out uint pid);
            Check(!editor.HasExited && editor.Id != Environment.ProcessId && pid == editor.Id
                && editor.ProcessName == "Somnium.Editor" && hub.Visible && hub.Text == "Somnium Hub", "Editor independente de " + Path.GetFileName(path));
            return (editor, handle);
        }

        (Process process, nint handle) remaining = default;
        hub.Shown += async (_, _) =>
        {
            try
            {
                Check(WindowInstance.HandleFor(DesktopLauncher.HubKey) == hub.Handle, "Hub registrado no perfil de teste");
                Paint("hub-bem-vindo");
                Check(RecentProjects.List(docs).Count == 0, "A primeira execução oferece modelos sem gerar projetos");
                string unity = Path.Combine(output, "Estação da Unity");
                string assets = Directory.CreateDirectory(Path.Combine(unity, "Assets")).FullName;
                string settings = Directory.CreateDirectory(Path.Combine(unity, "ProjectSettings")).FullName;
                string metadata = Path.Combine(settings, "ProjectVersion.txt");
                Check(HubProjects.UnityRoot(assets) == unity && HubProjects.UnityRoot(settings) == null &&
                    HubProjects.UnityEditorVersion(unity) == null, "Reconhecer Assets sem versão");
                File.WriteAllText(metadata, "m_EditorVersionWithRevision: 2022.3.4f1 (ab199f00)\r\n");
                Check(HubProjects.UnityEditorVersion(unity) == "2022.3.4f1", "Versão alternativa sem a revisão");
                File.WriteAllText(metadata, "m_EditorVersion: valor inválido\n");
                Check(HubProjects.UnityEditorVersion(unity) == null, "Versão inválida fica desconhecida");
                File.WriteAllText(metadata, "m_EditorVersion: 6000.7.1f1\n" + new string(' ', 16384));
                Check(HubProjects.UnityEditorVersion(unity) == null, "Limite de tamanho dos metadados da Unity");
                File.WriteAllText(metadata, "m_EditorVersionWithRevision: 2022.3.4f1 (ab199f00)\r\nm_EditorVersion: 6000.7.1f1\r\n");
                var original = File.ReadAllBytes(metadata);
                bool advised = false;
                try { hub.Register(unity); }
                catch (IOException e) { advised = e.Message.Contains("6000.7.1f1") && e.Message.Contains("Importar da Unity"); }
                Check(advised && File.ReadAllBytes(metadata).SequenceEqual(original) &&
                    Directory.GetFiles(unity, "*", SearchOption.AllDirectories).Length == 1 &&
                    RecentProjects.List(docs).Count == 0, "Migração preserva origem e biblioteca");
                foreach (var args in new[] { new[] { "--open=" + assets }, new[] { unity } })
                {
                    bool explained = false;
                    try { ProjectRequest.Parse(args); }
                    catch (IOException e)
                    {
                        explained = e.Message.Contains("6000.7.1f1") && e.Message.Contains("Somnium " + Hub.VersionName) &&
                            e.Message.Contains("Importar da Unity");
                    }
                    Check(explained && File.ReadAllBytes(metadata).SequenceEqual(original),
                        "O atalho explica origem e destino da conversão sem alterar a pasta da Unity");
                }
                File.WriteAllText(Path.Combine(unity, ProjectTree.Entry), "{}");
                Check(HubProjects.UnityRoot(unity) == null, "Manifesto nativo prevalece sobre pastas homônimas");
                File.WriteAllText(first, flat.ToJsonString());
                second.Save(space);
                var refresh = new KeyEventArgs(Keys.F5);
                hub.OnKeyDown(refresh);
                Check(refresh.SuppressKeyPress, "A janela recebe F5 na biblioteca");
                hub.LibraryPanel.VerifyHubInteraction(Check);
                Paint("hub");
                var one = await SelectProject(first);
                Paint("primeiro-editor");
                ShowWindowAsync(one.handle, 6);
                await Until(() => IsIconic(one.handle), "Minimizar o editor");
                hub.LibraryPanel.ExerciseProject(first);
                await Until(() => !IsIconic(one.handle), "Restaurar o editor");
                Check(hub.lastEditor == null && !one.process.HasExited, "Novo clique restaura o editor minimizado sem outra instância");
                remaining = await SelectProject(second.Manifest);
                Paint("dois-editores");
                Check(one.process.Id != remaining.process.Id && !one.process.HasExited, "Dois projetos simultâneos enquanto o Hub permanece aberto");
                Check(DesktopLauncher.OpenEditor(ProjectRequest.Open(folder), warp) == null
                    && WindowInstance.HandleFor(ProjectRequest.Key(folder)) == remaining.handle, "Pasta e índice ativam o mesmo editor");
                Check(RecentProjects.List(docs).Count(p => p.Open) == 2, "Os dois cartões indicam projetos abertos");
                PostMessage(one.handle, 0x0010, 0, 0);
                await Until(() => one.process.HasExited, "Encerrar primeiro editor");
                Check(one.process.ExitCode == 0 && hub.Visible && !remaining.process.HasExited &&
                    !WindowInstance.IsOpen(ProjectRequest.Key(first)), "Fechar um editor preserva o outro e o Hub");
                Paint("editor-fechado");
                hub.LibraryPanel.VerifyManagement(Check, Paint, first, second.Manifest, output);
                hub.LibraryPanel.VerifyTagNavigation(Check, Paint);
                hub.lastEditor = null;
                var studyFile = hub.LibraryPanel.ExerciseStudy(Check);
                var studyProcess = Process.GetProcessById(hub.lastEditor ?? throw new InvalidOperationException("O assistente não iniciou o editor."));
                launched.Add(studyProcess);
                _ = studyProcess.SafeHandle;
                await Until(() => studyProcess.HasExited || RecentProjects.List(docs).Any(p =>
                    p.Path == studyFile && p.Open && p.Preview != null && File.Exists(p.Preview)), "Abrir o estudo no editor");
                var studyHandle = WindowInstance.HandleFor(ProjectRequest.Key(studyFile));
                GetWindowThreadProcessId(studyHandle, out uint studyPid);
                Check(studyPid == studyProcess.Id && !studyProcess.HasExited && !remaining.process.HasExited &&
                    HubProjects.ReadProject(studyFile).S("name") == "Meu estudo do bosque", "Criar no assistente abre o projeto em outro editor e gera uma miniatura");
                PostMessage(studyHandle, 0x0010, 0, 0);
                await Until(() => studyProcess.HasExited, "Fechar a janela do estudo");
                Check(studyProcess.ExitCode == 0 && File.Exists(studyFile), "Fechar o estudo não perde o projeto criado");
                var study = ProjectRequest.Open(studyFile) with { Lesson = "forest" };
                var studyArgs = new ProcessStartInfo();
                study.AddArguments(studyArgs);
                Check(ProjectRequest.Parse(studyArgs.ArgumentList.ToArray()) == study, "Encaminhar a aula junto com o arquivo de projeto");
                int known = RecentProjects.List(docs).Count;
                hub.LibraryPanel.StartPreviewTest();
                var trial = Process.GetProcessById(hub.LibraryPanel.LastPreview ?? throw new InvalidOperationException("Prévia não iniciada."));
                launched.Add(trial);
                _ = trial.SafeHandle;
                string trialKey = DesktopLauncher.PreviewKey("tides","moon");
                nint handle = 0;
                await Until(() =>
                {
                    if (trial.HasExited) return true;
                    handle = WindowInstance.HandleFor(trialKey);
                    if (handle == 0) return false;
                    var caption = new System.Text.StringBuilder(256);
                    GetWindowText(handle, caption, caption.Capacity);
                    return caption.ToString().EndsWith("Jardim das Marés   ·   Luar");
                }, "Iniciar a prévia interativa em outra janela");
                GetWindowThreadProcessId(handle, out uint trialPid);
                Check(!trial.HasExited && trialPid == trial.Id && hub.Visible, "Testar modelo abre uma janela de jogo separada");
                var preview = new KeyEventArgs(Keys.F5);
                hub.OnKeyDown(preview);
                Check(preview.SuppressKeyPress && hub.LibraryPanel.LastPreview == null && WindowInstance.HandleFor(trialKey)==handle,
                    "F5 restaurou a mesma prévia sem iniciar um segundo jogo");
                PostMessage(handle, 0x0010, 0, 0);
                await Until(() => trial.HasExited, "Fechar prévia do Hub");
                Check(trial.ExitCode == 0, $"Encerrar o jogo temporário · código {trial.ExitCode}");
                int after = RecentProjects.List(docs).Count;
                Check(after == known, $"Preservar o total de recentes · antes {known} e depois {after}");
                Check(!Directory.EnumerateFileSystemEntries(projects, "Jardim das Marés*").Any(),
                    "Prévia não cria um projeto");
                var parsed = new ProjectRequest(ProjectKind.Template, "prism", "Órbita \"A\" --test");
                var info = new ProcessStartInfo();
                parsed.AddArguments(info);
                Check(ProjectRequest.Parse(info.ArgumentList.ToArray()) == parsed, "Nome com espaços, aspas e opções preservado");
            }
            catch (Exception ex) { failure = ex; }
            finally { hub.Close(); }
        };
        try
        {
            Application.Run(hub);
            if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
            var last = remaining.process ?? throw new InvalidOperationException("Segundo editor ausente.");
            Check(hub.IsDisposed && !last.WaitForExit(400) &&
                WindowInstance.HandleFor(ProjectRequest.Key(second.Manifest)) == remaining.handle, "Fechar o Hub preserva o projeto aberto");
            PostMessage(remaining.handle, 0x0010, 0, 0);
            Check(last.WaitForExit(12000) && last.ExitCode == 0, "Último editor encerra de forma independente");
            Check(File.ReadAllText(first) == flat.ToJsonString() && JsonNode.DeepEquals(new ProjectTree(folder).ReadProject(), space),
                "Abrir e fechar os projetos preserva o conteúdo");
            File.WriteAllText(Path.Combine(output, "hub.json"), JsonSerializer.Serialize(new
            {
                hub = Environment.ProcessId,
                editors = launched.Take(2).Select(p => p.Id),
                createdEditor = launched[2].Id,
                passed = checks.Count,
                checks
            }, new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }
        finally
        {
            foreach (var child in launched)
            {
                if (!child.HasExited) { child.Kill(true); child.WaitForExit(10000); }
                child.Dispose();
            }
        }
    }
}

internal sealed partial class Hub
{
    internal void VerifyHubInteraction(Action<bool, string> check)
    {
        var size = app.ClientSize;
        using var shot = new Bitmap(Width, Height);
        void Render() => DrawToBitmap(shot, ClientRectangle);
        Render();
        check(visibleIds.Length == 2 && Shortcut(Keys.Home) && keyboard && selected == visibleIds[0],
            "F5 carrega os dois projetos e Início seleciona o primeiro");
        bool undone = false;
        Notify("Teste de aviso", () => undone = true); Render();
        var noticeArea = hits.Single(h => h.label == "notice").area;
        foreach (var mouse in new[] { MouseButtons.Left, MouseButtons.Right })
            OnMouseClick(new MouseEventArgs(mouse, 1, noticeArea.X + 8, noticeArea.Y + 8, 0));
        check(!undone && keyboard && selected == visibleIds[0], "O aviso intercepta ambos os botões sem afetar a seleção");
        ExerciseProject("undoNotice"); Render();
        check(undone && notice == null, "O botão Desfazer continua acessível sobre o aviso");
        Shortcut(Keys.Home);
        OnMouseClick(new MouseEventArgs(MouseButtons.Left, 1, 1, 1, 0));
        check(!keyboard && selected == "" && !Shortcut(Keys.Delete) && !Shortcut(Keys.F2),
            "Um clique no fundo desativa excluir e renomear");

        var button = hits.Single(h => h.label == "new").area;
        var move = new MouseEventArgs(MouseButtons.None, 0, button.X + 6, button.Y + 6, 0);
        OnMouseMove(move);
        check(Cursor == Cursors.Hand && !string.IsNullOrEmpty(Tips.GetToolTip(this)), "Botão do Hub mostra cursor e dica");
        OnMouseLeave(EventArgs.Empty);
        bool Cleared() => hover == "" && Cursor == Cursors.Default && string.IsNullOrEmpty(Tips.GetToolTip(this));
        check(Cleared(), "Sair do Hub limpa cursor e dica");
        OnMouseMove(move);
        OnMouseWheel(new MouseEventArgs(MouseButtons.None, 0, move.X, move.Y, -120));
        check(Cleared(), "A roda limpa o destaque e a dica anteriores");

        Navigate(HubPage.Models); Render();
        check(Shortcut(Keys.Home) && Shortcut(Keys.Right) && Shortcut(Keys.Up) && selected == visibleIds[1],
            "Seta para cima na primeira linha mantém a coluna");
        Shortcut(Keys.End);
        string last = selected;
        int wide = columns;
        app.ClientSize = new(900, 580); Render();
        check(columns < wide && selected == last && keyboard && hits.Any(h => h.label == last && h.area.Height > 0),
            "A grade compacta mantém o último modelo selecionado à vista");
        check(Shortcut(Keys.Up) && selected == visibleIds[visibleIds.Length - 1 - columns] &&
            Shortcut(Keys.Down) && selected == last, "As setas percorrem as novas colunas");
        app.ClientSize = size; Projects(); Render();
    }

    internal void VerifyTagNavigation(Action<bool, string> check, Action<string> paint)
    {
        using var shot = new Bitmap(Width, Height);
        void Render() => DrawToBitmap(shot, ClientRectangle);
        bool cards = Pref.Cards;
        Pref.Cards = false;
        Render();
        var boreal = recents.Single(p => p.Name == "Estação Boreal");
        ExerciseProject("tag-row-" + boreal.Path + "|Protótipo");
        check(Filtered().Single().Path == boreal.Path && projectTag == "Protótipo", "Clicar na etiqueta da linha filtra sem abrir o projeto");
        Render(); ExerciseProject("favorites");
        projectFilter = "Pasta"; search.Text = "estacao";
        paint("hub-etiquetas");
        check(Filtered().Single().Path == boreal.Path && hits.Any(h => h.label == "clear-tag"),
            "Combinar etiqueta, favoritos, formato e busca sem acentos");
        ExerciseProject("clear-tag");
        check(projectTag == null && favorites && projectFilter == "Pasta" && search.Text == "estacao",
            "Remover uma etiqueta preserva os outros critérios");
        Render(); ExerciseProject("tag-side-Plataforma"); Render();
        check(visibleIds.Length == 0 && hits.Any(h => h.label == "empty"), "Conflito de filtros oferece limpar a seleção");
        ExerciseProject("clear-projects"); Render();
        check(visibleIds.Length == recents.Count && search.Text == "" && !favorites && projectTag == null && projectFilter == "",
            "Limpar tudo recupera a biblioteca");
        ExerciseProject("tag-side-");
        check(Filtered().Count == untaggedCount && untaggedCount > 0 && Filtered().All(p => Pref.TagsFor(p.Path).Length == 0),
            "Sem etiquetas mostra somente projetos ainda não classificados");
        ClearProjectFilters(); Pref.Cards = true; Render();
        ExerciseProject("tag-row-" + boreal.Path + "|Protótipo");
        app.ClientSize = new(900, 580);
        paint("hub-etiquetas-compacto");
        check(visibleIds.Single() == boreal.Path && hits.Any(h => h.label == "tag-more-" + boreal.Path && !h.area.IsEmpty),
            "Etiqueta da grade e acesso às demais etiquetas na janela compacta");
        ExerciseProject("tag-row-" + boreal.Path + "|Protótipo");
        check(projectTag == null && Filtered().Count == recents.Count, "Repetir a etiqueta volta a mostrar todos os projetos");
        app.ClientSize = new(1280, 768); Pref.Cards = cards; Render();
    }

    internal void StartPreviewTest()
    {
        StartCreator(templates.Single(t => t.Key == "tides"));
        using var shot = new Bitmap(Width,Height);
        DrawToBitmap(shot,ClientRectangle);
        ExerciseProject("look-moon");
        ExerciseProject("try-template");
    }

    internal void ExerciseProject(string path)
    {
        var hit = hits.Single(h => h.label == path && !h.area.IsEmpty).area;
        OnMouseClick(new MouseEventArgs(MouseButtons.Left, 1, hit.X + hit.Width / 2, hit.Y + hit.Height / 2, 0));
    }
}
