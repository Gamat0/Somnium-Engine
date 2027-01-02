// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Hub
{
    internal string ExerciseStudy(Action<bool, string> check)
    {
        void Render()
        {
            using var shot = new Bitmap(Width, Height);
            DrawToBitmap(shot, ClientRectangle);
        }
        Projects(); Render(); ExerciseProject("learn"); Render(); ExerciseProject("forest");
        title.Text = "Meu estudo do bosque"; Render();
        check(page == HubPage.Create && chosen?.Key == "forest" && folder && hits.Any(t => t.label == "create"), "Selecionar um estudo na página Aprender");
        string path = Path.Combine(app.ProjectFolder, title.Text, ProjectTree.Entry);
        ExerciseProject("create"); Render();
        check(page == HubPage.Projects && File.Exists(path), "O botão Criar projeto grava o índice e volta à biblioteca");
        return path;
    }
    internal void VerifyProjectAccess(Action<bool, string> check, Action<string> paint, string output)
    {
        string profile = app.Documents;
        if (!DesktopLauncher.Offscreen || Path.GetFullPath(profile) != Path.GetFullPath(Path.Combine(output, "Perfil")))
            throw new IOException("O teste de disponibilidade exige um perfil isolado.");
        string area = Path.Combine(output, "Locais");
        var source = Read(Library("space.somnium"));
        string file = HubProjects.Create(profile, source, "Projeto em trânsito", area, false);
        string other = HubProjects.Create(profile, source, "Outro projeto", area, false);
        string tree = HubProjects.Create(profile, source, "Projeto em pasta", area, true);
        HubProject Find(string path) => RecentProjects.List(profile).Single(p => p.Path == path);
        static bool Refused(Action action)
        {
            try { action(); return false; }
            catch (IOException) { return true; }
        }

        string extended = file.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + file[2..] : @"\\?\" + file;
        File.WriteAllText(file + ".lock", "resíduo sem editor");
        using var owner = new Form();
        using var visitor = new Form();
        using (var lease = WindowInstance.TryAcquire(ProjectRequest.Key(file), owner))
        {
            using var duplicate = WindowInstance.TryAcquire(ProjectRequest.Key(extended), visitor);
            check(lease != null && duplicate == null && !DesktopLauncher.NeedsEditor(extended),
                "O caminho estendido não abre um segundo editor, mesmo antes de criar a janela");
            check(DesktopLauncher.NeedsEditor(other), "Arquivos diferentes têm reservas independentes");
            owner.Dispose();
            check(DesktopLauncher.NeedsEditor(file) && File.Exists(file + ".lock"), "Liberar a janela dispensa apagar marcas antigas");
        }
        using (var exclusive = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None))
            check(Find(file).Access == ProjectAccess.Unreadable, "Uma entrada recente não mascara um arquivo sem acesso");
        check(!Find(file).Unavailable, "O próximo carregamento reconhece a volta do acesso");
        string originalText = File.ReadAllText(other);
        File.WriteAllText(other, "{}");
        check(Find(other).Access == ProjectAccess.Unreadable, "Registro conhecido com conteúdo inválido continua identificável");
        File.WriteAllText(other, originalText);

        var folder = new ProjectTree(Path.GetDirectoryName(tree)!);
        string initial = folder.Resolve(Read(tree)["files"].Item("scenes", source.S("start"))!.S("path"));
        File.Move(initial, initial + ".ausente");
        check(Find(tree).Access == ProjectAccess.Unreadable, "A cena inicial ausente invalida a disponibilidade mesmo com o índice intacto");
        File.Move(initial + ".ausente", initial);
        check(!Find(tree).Unavailable, "A cena inicial restaurada volta a aparecer");

        Pref.Stars.Add(RecentProjects.Hash(file));
        Pref.SetTags(file, "Roteiro, Protótipo");
        app.SavePreferences();
        string moved = Path.Combine(area, "Outro local.somnium");
        byte[] original = File.ReadAllBytes(file);
        File.Move(file, moved);
        var old = Find(file);
        using (var busy = WindowInstance.TryAcquire(ProjectRequest.Key(file), visitor))
            check(busy != null && Refused(() => RecentProjects.Relink(profile, Pref, old, moved)),
                "Uma reserva feita após a consulta também impede a troca do registro");
        check(old.Access == ProjectAccess.Missing && !old.Open && Refused(() => DesktopLauncher.NeedsEditor(file)),
            "Um arquivo movido continua visível sem iniciar um editor vazio");
        check(Refused(() => RecentProjects.Relink(profile, Pref, old, other)) && Find(file).Unavailable && Pref.Starred(file),
            "Escolher outro projeto não troca o vínculo nem os favoritos");
        RecentProjects.Hide(profile, file);
        check(!RecentProjects.List(profile).Any(p => p.Path == file), "Ocultar também funciona com o disco ausente");
        RecentProjects.Hide(profile, file, false);
        var size = app.ClientSize;
        bool cards = Pref.Cards;
        Projects(); projectFilter = "Indisponíveis"; Pref.Cards = false;
        app.ClientSize = new Size(900, 580);
        paint("hub-indisponivel-lista");
        check(Filtered().Single().Path == file && hits.All(h => h.label != "version-" + file) &&
            Shortcut(Keys.Home) && !Shortcut(Keys.F2) && !Shortcut(Keys.Delete) && !Shortcut(Keys.Control | Keys.D),
            "Indisponíveis não permitem renomear, excluir, duplicar ou trocar a versão");
        Pref.Cards = true;
        paint("hub-indisponivel-grade");
        check(hits.Any(h => h.label == file), "O cartão para localizar o projeto continua acessível");
        Pref.Cards = cards; app.ClientSize = size;
        Pref.SetTags(moved, "Produção, roteiro");
        RecentProjects.Relink(profile, Pref, old, moved);
        var prefs = HubPreferences.Load(profile);
        check(!Find(moved).Unavailable && Find(moved).SavedEditor == VersionName &&
            !RecentProjects.List(profile).Any(p => p.Path == file) && File.ReadAllBytes(moved).SequenceEqual(original),
            "Localizar o original preserva o conteúdo e o editor de gravação sem duplicar o registro");
        check(prefs.Starred(moved) && !prefs.Starred(file) && prefs.TagsFor(file).Length == 0 &&
            prefs.TagsFor(moved).SequenceEqual(["Produção", "roteiro", "Protótipo"]),
            "Favorito e etiquetas acompanham o projeto localizado");
        Pref.Stars.Remove(RecentProjects.Hash(moved)); Pref.Labels.Remove(RecentProjects.Hash(moved)); app.SavePreferences();
        string next = Path.Combine(area, "Projeto em outra pasta");
        Directory.Move(folder.DirectoryName, next);
        var absent = Find(tree);
        string manifest = Path.Combine(next, ProjectTree.Entry);
        Pref.SetTags(tree, "Original");
        Pref.SetTags(manifest, "Um, Dois, Três, Quatro, Cinco");
        check(!RecentProjects.Relink(profile, Pref, absent, next) && Pref.TagsFor(manifest).Length == 5 &&
            Pref.TagsFor(tree).Single() == "Original", "Preservar os dois conjuntos e sinalizar se não couberem juntos");
        Pref.Labels.Remove(RecentProjects.Hash(manifest)); Pref.Labels.Remove(RecentProjects.Hash(tree)); app.SavePreferences();
        check(absent.Access == ProjectAccess.Missing && Find(manifest).IsFolder && !Find(manifest).Unavailable &&
            !RecentProjects.List(profile).Any(p => p.Path == tree), "Localizar a pasta pela identidade do manifesto");
        foreach (string item in new[] { moved, manifest, other }) RecentProjects.Hide(profile, item);
        Projects();
    }

    internal void VerifyManagement(Action<bool, string> check, Action<string> paint, string first, string opened, string output)
    {
        string profile = app.Documents, store = app.ProjectFolder;
        if (Path.GetFullPath(profile) != Path.GetFullPath(Path.Combine(output, "Perfil")) || !DesktopLauncher.Offscreen)
            throw new IOException("Os testes de lixeira exigem um perfil isolado.");
        HubProject Find(string path) => RecentProjects.List(profile, store).Single(p => p.Path == path);
        void Block(Action command, string test)
        {
            bool refused = false;
            try { command(); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or JsonException) { refused = true; }
            check(refused, test);
        }
        void Render()
        {
            using var bmp = new Bitmap(Width, Height);
            DrawToBitmap(bmp, ClientRectangle);
        }
        VerifyProjectAccess(check, paint, output);
        Block(() => HubTrash.Send(app, profile, Find(opened)), "A lixeira protege projetos abertos em outro editor");
        Block(() => HubProjects.Rename(app, profile, Find(opened), "Outro título"), "Renomear não disputa o arquivo com outro editor");
        Block(() => HubProjects.Target(store, "../externo", true), "Nomes de projeto não permitem sair da pasta");
        Block(() => HubProjects.Target(store, "COM1.txt", false), "Rejeitar nomes de dispositivo");
        Block(() => HubProjects.Target(store, "Ateliê de Órbitas", false), "Não sobrescrever portátil existente");
        Block(() => HubProjects.Target(store, "Jardim de luz", true), "Não sobrescrever pasta existente");
        Block(() => HubProjects.Target(Path.GetDirectoryName(opened)!, "Interno", true), "Evitar aninhar projetos");
        Block(() => HubProjects.Target(Path.GetDirectoryName(Library("prism.somnium"))!, "Exemplo", true), "Impedir criação dentro da instalação");
        var damaged = Path.Combine(store, "Exemplo inválido.somnium");
        File.WriteAllText(damaged, "{");
        Block(() => HubProjects.ReadProject(damaged), "Recusar um documento inválido sem alterar seu conteúdo");
        check(File.ReadAllText(damaged) == "{" && !RecentProjects.List(profile).Any(p => p.Path == damaged), "A biblioteca continua operando com um arquivo inválido");
        File.WriteAllText(damaged, """{"id":"incompleto","start":"cena","scenes":{}}""");
        Block(() => app.Register(damaged), "Recusar índice de cenas com formato incompatível");
        var intact = RecentProjects.List(profile, store);
        check(intact.Any(p => p.Path == first) && intact.All(p => p.Path != damaged),
            "Um arquivo com lista de cenas inválida não impede a abertura da biblioteca");
        File.Delete(damaged);
        app.HideProject(Find(first));
        check(!Filtered().Any(p => p.Path == first) && File.Exists(first), "Remover da lista preserva o arquivo");
        app.Register(first);
        check(Filtered().Any(p => p.Path == first) && !Find(first).Open, "Adicionar à biblioteca sem iniciar o editor");
        check(InstallationFolder("1.2.3") && InstallationFolder("1.2.3-beta") &&
            InstallationFolder("Windows-1.2.3") && InstallationFolder("Somnium-1.2.3") && !InstallationFolder("Projetos"),
            "Procurar versões instaladas e pacotes ao lado do Hub");
        var prism = Read(Library("prism.somnium"));
        string file = HubProjects.Create(profile, prism, "Prisma", store, false);
        var created = HubProjects.ReadProject(file);
        check(created.S("id") != prism.S("id") && JsonNode.DeepEquals(created["scenes"], prism["scenes"]), "Portátil independente do modelo");
        check(Find(first).SavedEditor == "" && Find(file).SavedEditor == VersionName && Find(file).Version == prism.S("version"),
            "O editor local só aparece como origem após gravar o projeto e a versão do jogo permanece separada");
        RecentProjects.Remember(profile, file, created, savedEditor: "0.12.0");
        app.HideProject(Find(file));
        app.Register(file);
        var prior = Find(file);
        check(prior.SavedEditor == "0.12.0" && VersionHint(prior).Contains("Somnium 0.12.0") &&
            VersionHint(prior).Contains("Abrir com Somnium " + VersionName), "Reabrir não muda o editor da última gravação");
        File.SetLastWriteTimeUtc(file, File.GetLastWriteTimeUtc(file).AddMinutes(-2));
        check(Find(file).SavedEditor == "", "Uma revisão externa não herda a versão do editor anterior");
        RecentProjects.Remember(profile, file, created, savedEditor: "0.12.0");
        var beforeRename = File.ReadAllBytes(file);
        HubProjects.Rename(app, profile, Find(file), "Prisma • Primeiros passos");
        check(Find(file).Name == "Prisma • Primeiros passos" && Directory.GetFiles(Path.Combine(profile, "Backups"), "*.somnium")
            .Any(p => File.ReadAllBytes(p).SequenceEqual(beforeRename)), "Renomear mantém o caminho e uma cópia anterior");
        string tree = HubProjects.Create(profile, Read(Library("archipelago.somnium")), "Ilhas de Âmbar", store, true);
        var treeRoot = Path.GetDirectoryName(tree)!;
        string extra = Path.Combine(treeRoot, "Documento pessoal.txt");
        File.WriteAllText(extra, "não pertence ao índice");
        Block(() => HubTrash.Send(app, profile, Find(tree)), "Bloquear pasta com arquivos que não fazem parte do projeto");
        check(File.ReadAllText(extra) == "não pertence ao índice" && File.Exists(tree), "O arquivo alheio e a pasta estão intactos");
        File.Delete(extra);
        var folderDoc = HubProjects.ReadProject(tree);
        HubProjects.Rename(app, profile, Find(tree), "Ilhas de Âmbar • Aventura");
        check(Find(tree).Name == "Ilhas de Âmbar • Aventura" && JsonNode.DeepEquals(folderDoc["scenes"], HubProjects.ReadProject(tree)["scenes"]),
            "Alterar título no índice preserva cenas da pasta");
        var originalBytes = Directory.EnumerateFiles(treeRoot, "*", SearchOption.AllDirectories).ToDictionary(p => p, File.ReadAllBytes);
        var treeBin = HubTrash.Send(app, profile, Find(tree));
        check(!Directory.Exists(treeRoot) && File.Exists(treeBin.Manifest) && HubTrash.List(profile).Contains(treeBin),
            "Mover o projeto em pasta para a lixeira local");
        Block(() => HubProjects.RequireOutsideTrash(treeBin.Manifest), "Impedir abertura da carga na lixeira");
        var bytes = File.ReadAllBytes(file);
        var portableBin = HubTrash.Send(app, profile, Find(file));
        check(!File.Exists(file) && HubTrash.List(profile).Count == 2, "Manter duas entradas independentes na lixeira");
        Navigate(HubPage.Trash); paint("hub-lixeira");
        using (var dialog = new HubDeleteDialog(Find(first).Name, first, false, false))
        {
            check(dialog.ActiveControl == dialog.Cancel && dialog.CancelButton == dialog.Cancel, "O foco inicial da confirmação fica em Cancelar");
        }
        using (var dialog = new HubDeleteDialog(portableBin.Title, portableBin.Location, true, false))
        {
            dialog.TitleInput!.Text = "outro";
            check(!dialog.Confirm.Enabled, "Sem confirmação definitiva com o título errado");
            dialog.TitleInput.Text = portableBin.Title;
            check(dialog.Confirm.Enabled, "Habilitar exclusão definitiva apenas com o título exato");
        }
        File.WriteAllText(file, "outro conteúdo");
        Block(() => HubTrash.Restore(app, profile, portableBin), "Restaurar nunca substitui um destino ocupado");
        check(File.ReadAllText(file) == "outro conteúdo" && File.Exists(portableBin.Stored), "Conflito preserva ambos os conteúdos");
        File.Delete(file);
        HubTrash.Restore(app, profile, portableBin); HubTrash.Restore(app, profile, treeBin);
        check(File.ReadAllBytes(file).SequenceEqual(bytes) && originalBytes.All(kv => File.ReadAllBytes(kv.Key).SequenceEqual(kv.Value))
            && HubTrash.List(profile).Count == 0, "Restaurar os dois formatos byte a byte");
        check(Find(file).SavedEditor == "0.12.0" && Find(tree).SavedEditor == VersionName,
            "Renomear e restaurar preserva o editor da última gravação dos dois projetos");
        foreach (bool asTree in new[] { false, true })
        {
            string copy = HubProjects.Create(profile, HubProjects.ReadProject(file), "Cópia temporária", store, asTree);
            check(HubProjects.ReadProject(copy).S("id") != created.S("id"), "Duplicação com identificação nova • " + (asTree ? "pasta" : "portátil"));
            var item = HubTrash.Send(app, profile, Find(copy));
            if (asTree)
            {
                string external = Path.Combine(item.Stored, "anexo.txt");
                File.WriteAllText(external, "preservar");
                Block(() => HubTrash.Erase(app, profile, item), "Bloquear descarte se a lixeira recebeu arquivos estranhos");
                File.Delete(external);
            }
            string local = Path.Combine(profile, "Preferencias", "Recentes", RecentProjects.Hash(copy));
            File.WriteAllBytes(local + ".jpg", [1, 2, 3]);
            HubTrash.Erase(app, profile, item);
            check(!File.Exists(local + ".jpg") && !File.Exists(local + ".json"), "Limpar miniatura e registro da cópia excluída");
            check(!HubProjects.Exists(item.Stored) && !File.Exists(item.Journal(profile)) && File.Exists(file),
                "Excluir somente a cópia indicada • " + (asTree ? "pasta" : "portátil"));
        }
        string stars = HubProjects.Create(profile, Read(Library("stars.somnium")), "Rota das Estrelas", store, false);
        string boreal = HubProjects.Create(profile, Read(Library("boreal.somnium")), "Estação Boreal", store, true);
        HubProjects.Create(profile, Read(Library("orbit.somnium")), "Órbita Zero", store, false);
        HubProjects.Create(profile, Read(Library("doors.somnium")), "As Duas Portas", store, true);
        Projects(); Render();
        app.Favorite(Find(tree)); app.Favorite(Find(stars)); app.Favorite(Find(boreal));
        check(HubPreferences.Load(profile).Starred(boreal) && Filtered().Take(3).All(p => Pref.Starred(p.Path)), "Favoritos persistem e podem vir primeiro");
        Pref.SetTags(boreal, "Protótipo, #Ação, ação");
        Pref.SetTags(tree, "Exploração"); Pref.SetTags(stars, "Plataforma");
        app.SavePreferences();
        check(HubPreferences.Load(profile).TagsFor(boreal).SequenceEqual(new[] { "Protótipo", "Ação" }), "Etiquetas locais persistem sem duplicação");
        search.Text = "#acao";
        check(Filtered().Single().Path == boreal, "Pesquisar etiqueta sem acento");
        search.Clear();
        Block(() => Pref.SetTags(tree, "1,2,3,4,5,6"), "Limitar a quantidade de etiquetas mantendo as anteriores");
        app.ClientSize = new(1280, 718);
        paint("hub-destaque");
        app.ClientSize = new(1280, 768);
        paint("hub-biblioteca");
        ExerciseProject("favorites"); check(Filtered().Count == 3, "Filtro de favoritos pelo controle da biblioteca");
        projectFilter = "2D"; check(Filtered().Single().Path == stars, "Combinar favoritos e 2D");
        favorites = false; projectFilter = "Abertos"; check(Filtered().Single().Path == opened, "Filtro de projetos em uso");
        projectFilter = ""; search.Text = "estacao"; check(Filtered().Single().Path == boreal, "Buscar ignorando acentos e caixa");
        search.Clear(); Render(); ExerciseProject("asList"); Pref.Order = 1; app.SavePreferences();
        paint("hub-lista");
        app.ClientSize = new(900, 580); paint("hub-versoes-compacto");
        check(hits.Any(h => h.label == "version-" + first && h.area.Width >= 80),
            "O seletor de versão mantém área própria na biblioteca compacta");
        app.ClientSize = new(1280, 768); Render();
        var restoredPrefs = HubPreferences.Load(profile);
        check(!restoredPrefs.Cards && restoredPrefs.Order == 1, "Preferências de lista e ordenação sobreviveram à leitura");
        check(Shortcut(Keys.End) && selected == visibleIds.Last() && Shortcut(Keys.Home) && selected == visibleIds.First(), "Selecionar com o teclado e voltar ao topo");
        ExerciseProject("asGrid"); Pref.Order = 0; app.SavePreferences();
        Navigate(HubPage.Models); paint("hub-modelos");
        check(TemplateIds().Length == 19 && templates.Count == 10 && lessons.Count == 9 &&
            templates.Concat(lessons).All(t => File.Exists(Library(t.Cover + ".png"))), "Dez modelos e nove estudos com capas incluídas");
        ExerciseProject("catEstudos"); Render();
        check(TemplateIds().SequenceEqual(lessons.Select(l => l.Key)), "O filtro Estudos inclui o Farol da Enseada e a Oficina");
        ExerciseProject("cat"); Render();
        ExerciseProject("space");
        check(page == HubPage.Create && chosen?.Key == "space" && folder, "Novo projeto usa o modelo selecionado");
        title.Text = "Minha primeira cena";
        Pick(templates.Single(t => t.Key == "prism"));
        check(title.Text == "Minha primeira cena" && Validation(out _) == null, "Trocar de modelo preserva o título digitado");
        paint("hub-criar");
        check(hits.Any(h => h.label == "look-moon"), "O assistente oferece estilos para jogos de exemplo");
        ExerciseProject("look-moon");
        paint("hub-estilos");
        check(look == "moon" && TileImage(chosen!) == "prism-moon", "Escolha visual sem alterar o nome");
        foreach (var template in templates.Where(t => t.Category == "Exemplos"))
        {
            Pick(template);
            var doc = HubProjects.ReadProject(template.File);
            string saved = doc.ToJsonString();
            TemplateLooks.Apply(doc, app.Catalog, look);
            check(doc.Objects("scenes").All(s => s.A("volumes").Last()!.S("name") == "Estilo • Luar")
                && saved == HubProjects.ReadProject(template.File).ToJsonString() &&
                app.Catalog.Objects("looks").All(l => File.Exists(Library(template.Key +
                    (l.S("key") == "original" ? "" : "-" + l.S("key")) + ".png"))),
                "Prévia e volumes independentes em " + template.Title);
        }
        check(Shortcut(Keys.Control | Keys.D4) && look == "noir", "Atalho de estilo com teclado");
        Pick(templates.Single(t => t.Key == "flat"));
        check(look == "original" && !CanStyle && !Shortcut(Keys.Control | Keys.D2), "Cena vazia não herda o estilo de um exemplo");
        Pick(templates.Single(t => t.Key == "lookout"));
        title.Text = "Jardim de luz";
        check(Validation(out _) != null, "O assistente detecta conflitos antes de gravar");
        app.ClientSize = new(900, 580);
        paint("hub-compacto");
        check(title.Bounds.Right <= Width && directory.Bounds.Bottom < Height && !hits.Any(h => h.label == "create"), "Tela compacta com criação inválida bloqueada");
        app.ClientSize = new(1280, 768);
        Duplicate(Find(stars)); paint("hub-duplicar");
        check(!folder && chosen?.File == stars && title.Text != Find(stars).Name, "Duplicar preenche uma nova cópia no formato original");
        VerifyStudies(check, paint);
        app.ClientSize = new(1280, 768);
        Navigate(HubPage.Editors); paint("hub-editores");
        check(editors.Count(e => e.Current) == 1 && editors.Single(e => e.Current).Version == VersionName, "Versão do editor local identificada");
        Navigate(HubPage.Options); paint("hub-preferencias");
        ExerciseProject("useInternal");
        check(CodeProgram.ReadFrom(profile).Internal, "Hub e editor compartilham a preferência do editor interno");
        ExerciseProject("useCode");
        check(!CodeProgram.ReadFrom(profile).Internal, "Selecionar VS Code no Hub restabelece o editor externo");
        app.ClientSize = new(900, 580); paint("hub-preferencias-compacto");
        check(hits.Count(h => h.label is "useCode" or "useInternal" or "findCode" && !h.area.IsEmpty) == 3,
            "Opções de edição C# acessíveis no Hub compacto");
        app.ClientSize = new(1280, 768); paint("hub-preferencias");
        ExerciseProject("software"); check(HubPreferences.Load(profile).Software, "Opção WARP persistida por perfil"); ExerciseProject("software");
        Projects(); paint("hub-final");
    }

    void VerifyStudies(Action<bool, string> check, Action<string> paint)
    {
        void Render()
        {
            using var shot = new Bitmap(Width, Height);
            DrawToBitmap(shot, ClientRectangle);
        }
        Navigate(HubPage.Learn); paint("hub-aprender");
        string[] expected = ["forest", "hangar", "observatory", "duet", "impact", "torque", "pipelines", "skybox", "pendulum"];
        bool AllVisible(int gap) => maxScroll == 0 && expected.All(key =>
            hits.Any(h => h.label == key && h.area.Height == stride - gap && ClientRectangle.Contains(h.area)));
        check(TemplateIds().SequenceEqual(expected) && lessons.All(l => File.Exists(l.File)),
            "Os oito estudos anteriores e a Oficina estão disponíveis offline");
        check(AllVisible(18), "Os nove estudos ficam inteiros em 1280 × 768");
        var torque = HubProjects.ReadProject(lessons.Single(l => l.Key == "torque").File);
        check(torque.S("template") == "torque" && Cover(torque.S("template")) == "torque" &&
            torque.Objects("scripts").Any(s => s.S("name") == "Rotores.cs") &&
            ProjectRequest.Parse(["--torque"]) is { Kind: ProjectKind.Template, Source: "torque" },
            "A bancada de torque contém a cena, o script, a capa e o atalho");
        var solar = HubProjects.ReadProject(lessons.Single(l => l.Key == "skybox").File);
        check(solar.S("template") == "skybox" && Cover(solar.S("template")) == "skybox" &&
            solar.Objects("scripts").Any(s => s.S("name") == "CicloSolar.cs") &&
            solar.Objects("scenes").Any(s => s.S("sky") == "skybox" && s.Item("entities", s.S("sun"))?["light"].S("type") == "sun"),
            "Farol da Enseada traz a capa, o script e a luz direcional vinculada ao Skybox");
        check(ProjectRequest.Parse(["--farol-solar"]) is { Kind: ProjectKind.Template, Source: "skybox" },
            "O atalho --farol-solar seleciona o estudo da enseada");
        foreach (string term in new[] { "Skybox", "iluminacao", "Directional Light" })
        {
            search.Text = term; Render();
            check(TemplateIds().SequenceEqual(new[] { "skybox" }), "Pesquisar o estudo por " + term);
        }
        var workshop = HubProjects.ReadProject(lessons.Single(l => l.Key == "pendulum").File);
        var code = workshop.Objects("scripts").Single(s => s.S("name") == "Oficina.cs");
        check(workshop.S("template") == "pendulum" && Cover(workshop.S("template")) == "pendulum" &&
            workshop.Objects("scenes").SelectMany(s => s.Objects("entities")).Any(e => e.S("name") == "Comandos" &&
            e.Objects("components").Any(c => c.S("script") == code.S("id"))),
            "A Oficina identifica a capa e vincula Oficina.cs ao objeto Comandos");
        foreach (string term in new[] { "Oficina", "pendulo", "HingeJoint" })
        {
            search.Text = term; Render();
            check(TemplateIds().SequenceEqual(new[] { "pendulum" }), "Encontrar a Oficina por " + term);
        }
        search.Clear(); app.ClientSize = new(900, 580); Render();
        check(AllVisible(10) && Shortcut(Keys.End) && selected == "pendulum" && Shortcut(Keys.Left) && selected == "skybox",
            "Em 900 × 580 os nove estudos ficam visíveis e Fim e Esquerda chegam à Oficina e ao Farol");
        paint("hub-farol-compacto");
        ExerciseProject("skybox"); Render();
        check(page == HubPage.Create && chosen?.Key == "skybox" && category == "Estudos" &&
            title.Text == "Farol da Enseada" && hits.Any(h => h.label == "skybox" && h.area.Height == stride - 15),
            "A criação mantém o Farol da Enseada visível e selecionado");
        Navigate(HubPage.Learn); Render();
        check(Shortcut(Keys.End) && selected == "pendulum" && Shortcut(Keys.Enter), "Abrir a Oficina pelo teclado");
        paint("hub-oficina-compacto");
        check(page == HubPage.Create && chosen?.Key == "pendulum" && category == "Estudos" &&
            title.Text == "Oficina de luz e movimento" && hits.Any(h => h.label == "pendulum" && h.area.Height == stride - 15),
            "A criação mantém a Oficina visível e selecionada");
    }
}
