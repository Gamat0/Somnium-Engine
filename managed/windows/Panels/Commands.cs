// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    Bitmap? smallLogo;
    Rectangle? openingMenu, activeMenu;
    // A origem vale só para o primeiro menu aberto pelo clique. Submenus e
    // menus de contexto continuam a usar a posição corrente do ponteiro.
    void FromHeader(Rectangle area, Action open)
    {
        openingMenu = area;
        try { open(); }
        finally { openingMenu = null; }
    }
    void PaintProjectState(Sheet s, int afterMenu)
    {
        // A faixa de menus fica livre para a localização mesmo na janela mínima.
        int room = s.W - afterMenu - 12;
        int stateWidth = game != null && paused ? 161 : 125;
        if (room < stateWidth) return;
        var state = new Rectangle(s.W - stateWidth - 3, 0, stateWidth, 20);
        int projectWidth = Math.Min(255, room - state.Width - 6);
        if (projectWidth >= 85)
        {
            var settings = new Rectangle(state.Left - projectWidth - 5, 0, projectWidth, 20);
            if (CanEdit && s.Hot(settings)) s.Fill(settings, s.Down(settings) ? Chrome.Blue : Chrome.Button);
            s.Icon("settings", settings.Left + 4, 3, 14, CanEdit ? Chrome.Text : Chrome.Dim);
            s.Label(project.S("name"), new(settings.Left + 23, 0, settings.Width - 27, 20), Chrome.Text, 12);
            s.Area(settings, "Preferências de projeto   ·   " + project.S("name"), CanEdit ? ProjectProperties : null);
        }
        s.Col(state.Left - 3, 4, 12, Chrome.Head);
        if (game != null)
        {
            s.Icon(paused ? "pause" : "game", state.X + 7, 3, 14, paused ? Warn : Accent);
            s.Label(paused ? $"Pausa   ·   quadro {game.State.N("frame"):0}" : "Modo de jogo",
                new(state.X + 26, 0, state.Width - 27, 20), paused ? Warn : Accent, 12);
            return;
        }
        bool canSave = CanEdit && unsavedProject;
        if (canSave && s.Hot(state)) s.Fill(state, s.Down(state) ? Chrome.Blue : Chrome.Button);
        var ink = unsavedProject ? Warn : Success;
        s.Icon(unsavedProject ? "save" : "check", state.X + 7, 3, 14, ink);
        s.Label(unsavedProject ? "Salvar projeto" : "Projeto salvo", new(state.X + 26, 0, state.Width - 27, 20), ink, 12);
        s.Area(state, unsavedProject ? shortcuts.Tip("save", "Salvar alterações") : filename ?? "Projeto salvo",
            canSave ? () => Save() : null);
    }
    void PaintHeader(Sheet s)
    {
        var playTint = paused ? Warn : Accent;
        s.Fill(s.Bounds, game == null ? Chrome.Toolbar : Hex("#606060"));
        s.Fill(new(0, 0, s.W, 20), Ui.Bg);
        s.Rule(0, 20, s.W, Chrome.Border);
        s.Rule(0, 21, s.W, game == null ? Chrome.Head : playTint);
        s.Rule(0, s.H - 1, s.W, Chrome.Border);
        int x = 1;
        void Item(string name, int width, Action action, bool available = true)
        {
            Rectangle area = new(x, 0, width, 20);
            bool open = area == activeMenu;
            if (open || available && s.Hot(area)) s.Fill(area, open || s.Down(area) ? Chrome.Blue : Chrome.Button);
            s.Label(name, area, open ? Color.White : available ? Chrome.Light : Chrome.Dim, 12.2f, false, 1);
            s.Area(area, name, available ? () => FromHeader(area, action) : null); x += width;
        }
        Item("Arquivo", 56, FileMenu, CanEdit);
        Item("Editar", 46, EditMenu, CanEdit);
        Item("Recursos", 64, AssetsMenu, CanEdit);
        Item("GameObject", 81, ObjectsMenu, CanEdit);
        Item("Componente", 85, ComponentMenu, CanEdit);
        Item("Cena", 41, ScenesMenu, CanEdit);
        Item("Ferramentas", 83, ToolsMenu, CanEdit);
        Item("Extensões", 69, ExtensionMenu, CanEdit);
        Item("Tutoriais", 61, LessonMenu);
        Item("Janela", 50, WindowMenu);
        Item("Ajuda", 44, HelpMenu);
        PaintProjectState(s, x);
        var logoArea = new Rectangle(5, 25, 86, 25);
        if (s.Hot(logoArea)) s.Fill(logoArea, Chrome.TabHover, 4);
        if (smallLogo == null)
        {
            using var logo = Image.FromFile(Library("mark-small.png"));
            smallLogo = new Bitmap(logo, new Size(18, 18));
        }
        s.G.DrawImageUnscaled(smallLogo, 8, 28);
        s.Label("Somnium", new(30, 25, 61, 25), Chrome.Light, 12.5f, true);
        s.Area(logoArea, "Abrir Hub", OpenHub);
        // Faixas independentes mantêm a reprodução no centro ao redimensionar a janela.
        void Group(int left, int width, bool dark = false)
        {
            s.Fill(new(left, 25, width, 25), Chrome.Border, 3);
            s.Fill(new(left + 1, 26, width - 2, 23), dark ? Chrome.Field : Chrome.Body, 2);
            if (!dark) s.Rule(left + 3, 26, width - 6, Chrome.ToolHover);
        }
        void Drop(string icon, string title, int start, int width, Action action)
        {
            Group(start, width);
            var r = new Rectangle(start + 1, 26, width - 2, 23);
            if (activeMenu == r || s.Hot(r)) s.Fill(r, s.ControlFill(r, activeMenu == r, true), 2);
            s.Icon(icon, start + 6, 30, 15);
            s.Label(title, new(start + 26, 26, width - 42, 23), Chrome.Light);
            s.Icon("drop", r.Right - 16, 31, 13);
            s.Area(r, title, () => FromHeader(r, action));
        }
        s.Col(95, 27, 21, Chrome.Border);
        s.Col(96, 27, 21, Chrome.Head);
        Group(104, 47);
        s.IconButton("save", new(105, 26, 27, 23), shortcuts.Tip("save", "Salvar projeto"), CanEdit ? () => Save() : null);
        s.Col(132, 26, 23, Chrome.Field);
        s.IconButton("drop", new(133, 26, 17, 23), "Arquivo", CanEdit ? FileMenu : null);
        Drop("package", "Recursos", 155, 99, () => { if (CanEdit) AssetsMenu(); else ShowTab(1); });
        Group(258, 32);
        s.IconButton("export", new(259, 26, 30, 23), shortcuts.Tip("export", "Exportar jogo"), CanEdit ? Export : null);
        void Scripts() { if (CanEdit) ScriptsMenu(); else ShowTab(0); }
        bool wide = s.W > 1120;
        if (wide) Drop("script", "Scripts", 294, 87, Scripts);
        else
        {
            Group(294, 39);
            var scriptArea = new Rectangle(295, 26, 37, 23);
            if (activeMenu == scriptArea || s.Hot(scriptArea))
                s.Fill(scriptArea, s.ControlFill(scriptArea, activeMenu == scriptArea, true), 2);
            s.Icon("script", 298, 30, 16);
            s.Icon("drop", 315, 31, 13);
            s.Area(scriptArea, "Scripts", () => FromHeader(scriptArea, Scripts));
        }
        s.IconButton("scriptMonitor", new(wide ? 386 : 336, 26, 28, 23), "Monitor C#", busy ? null : OpenScriptMonitor);

        int playbackWidth = wide ? 145 : 109;
        int cx = (s.W - playbackWidth + 1) / 2;
        int place = wide ? 428 : 374;
        int size = Math.Min(218, cx - place - 14);
        if (size >= 38)
        {
            s.Col(place - 7, 28, 19, Chrome.Border);
            var current = new Rectangle(place, 26, size, 23);
            if (CanEdit && (activeMenu == current || s.Hot(current)))
                s.Fill(current, s.ControlFill(current, activeMenu == current, true), 2);
            s.Icon("scene", place + 5, 30, 15);
            if (size >= 80) s.Label(scene.S("name"), new(place + 26, 26, size - 43, 23), Chrome.Text);
            s.Icon("drop", current.Right - 15, 31, 13, CanEdit ? Chrome.Text : Chrome.Dim);
            s.Area(current, "Cenas do projeto   ·   " + scene.S("name"), CanEdit ? () => FromHeader(current, ScenesMenu) : null);
        }
        Group(cx, playbackWidth);
        void Playback(int i, string icon, string tip, Action? run, bool active)
        {
            bool labelled = wide && i == 0;
            int left = cx + 1 + i * 36 + (wide && i > 0 ? 36 : 0);
            var r = new Rectangle(left, 26, labelled ? 71 : 35, 23);
            if (i > 0) s.Col(left - 1, 26, 23, Chrome.Line);
            var fill = s.ControlFill(r, active, run != null);
            if (i == 0 && run != null && !active && !s.Down(r))
                fill = s.Hot(r) ? ActionHover : ActionFill;
            if (active && !s.Down(r)) fill = s.Hot(r) ? Chrome.ToggleHover : Chrome.Blue;
            s.Fill(r, fill, 2);
            s.Rule(left + 1, 26, r.Width - 2, s.Down(r) ? Chrome.Line : active ? playTint : i == 0 && run != null ? Chrome.Highlight : Chrome.ToolHover);
            var ink = run == null ? Chrome.Dim : Color.White;
            s.Icon(icon, left + (labelled ? 6 : 9), 29, 17, ink);
            if (labelled) s.Label(active ? "Parar" : "Jogar", new(left + 26, 26, 44, 23), ink, 12, true);
            s.Area(r, tip, run);
        }
        Playback(0, game == null ? "play" : "stop", shortcuts.Tip("play", game == null ? "Jogar" : "Parar"), busy ? null : Play, game != null);
        bool mayPause = !busy && game is { Replica: false } && game.State.S("status") == "playing";
        Playback(1, "pause", shortcuts.Tip("pause", paused ? "Continuar" : "Pausar"), mayPause ? () => { Pause(!paused); view.Focus(); } : null, paused);
        Playback(2, "step", shortcuts.Tip("step", "Avançar um quadro"), mayPause ? () => Run("Avançar", SingleStep) : null, false);

        int end = s.W;
        Drop("layout", "Layout", end - 148, 85, LayoutMenu);
        int edge = end - 154;
        if (s.W >= 1240 && CanEdit)
        {
            Drop("layers", "Camadas", edge - 100, 100, OpenLayers);
            edge -= 106;
        }
        int afterPlayback = cx + playbackWidth + 12;
        int reach = edge - 141 - afterPlayback;
        if (maximizedDock != null)
        {
            int width = reach >= 222 ? 109 : 30;
            var restore = new Rectangle(afterPlayback, 26, width, 23);
            var tip = shortcuts.Tip("maximize", "Restaurar painel");
            if (width >= 100) s.Button("Restaurar", restore, tip, () => RestoreDock(), true, symbol: "layout");
            else s.IconButton("layout", restore, tip, () => RestoreDock(), true);
            reach -= width + 8;
        }
        int searchWidth = Math.Clamp(reach, 31, 202);
        int searchX = edge - searchWidth;
        var searchBox = new Rectangle(searchX, 26, searchWidth, 23);
        Group(searchX, searchWidth, dark: true);
        if (CanEdit && s.Hot(searchBox)) s.Box(searchBox, Chrome.Active);
        s.Icon("search", searchX + 7, 30, 15, CanEdit ? Chrome.Text : Chrome.Dim);
        if (searchWidth >= 72)
        {
            s.Label("Buscar", new(searchX+27, 26, 53, 23), Chrome.Quiet, 12);
            var key = ShortcutMap.KeyName(shortcuts["quick"]);
            if (searchWidth >= 134 && key.Length <= 7)
            {
                var shortcut = new Rectangle(searchBox.Right - 53, 29, 48, 17);
                s.Fill(shortcut, Chrome.Head, 3);
                s.Label(key, shortcut, Chrome.Text, 11, false, 1);
            }
        }
        s.Area(searchBox, shortcuts.Tip("quick", "Busca rápida"), CanEdit ? QuickFind : null);
        int historyX = searchX - 141;
        Group(historyX, 63);
        s.IconButton("undo", new(historyX+1, 26, 30, 23), shortcuts.Tip("undo", "Desfazer"), CanEdit && undo.Count > 0 ? () => History(false) : null);
        s.Col(historyX+31, 26, 23, Chrome.Field);
        s.IconButton("redo", new(historyX+32, 26, 30, 23), shortcuts.Tip("redo", "Refazer"), CanEdit && redo.Count > 0 ? () => History(true) : null);
        s.IconButton("open", new(historyX+68, 26, 30, 23), "Abrir pasta de projetos", ShowDirectory);
        s.IconButton("history", new(historyX+102, 26, 30, 23), "Histórico", CanEdit ? HistoryMenu : null);
        s.IconButton("help", new(end - 60, 26, 28, 23), shortcuts.Tip("guide", "Ajuda"), HelpMenu);
        s.IconButton("more", new(end - 28, 26, 26, 23), "Opções", WindowMenu);
    }
    void PaintTabs(Sheet s)
    {
        s.Fill(s.Bounds, Chrome.Black);
        var x = s.Tab(0, 78, "Cena", "scene", !previewGame, view.Focused, () => ViewTab(false), "Vista da cena");
        x = s.Tab(x, 78, "Jogo", "game", previewGame, view.Focused, () => ViewTab(true), "Prévia da câmera do jogo");
        if (s.W >= 406) x = s.Tab(x, 102, "Animação", "animation", false, false, CanEdit ? OpenAnimation : null, "Abrir linha do tempo");
        int end = s.W - 28;
        if (!previewGame)
        {
            if (end - x >= 165)
            {
                s.Button("Stats", new(end - 48, 3, 48, 18), "Estatísticas", ToggleStats, statsVisible);
                end -= 52;
            }
            int extra = end - x;
            if (extra >= 222)
            {
                s.Button(ShadeNames[(int)shading], new(end - 131, 3, 131, 18), "Modo de desenho", ShadingMenu, drop: true);
                end -= 135;
            }
            else if (extra >= 113)
            {
                s.IconButton("material", new(end - 22, 2, 22, 20), "Modo de desenho", ShadingMenu);
                end -= 24;
            }
            if (end - x >= 183)
            {
                s.Button("Iluminação", new(end - 113, 3, 113, 18), "Céu, sol e iluminação", SolarMenu, symbol: "sun", drop: true);
                end -= 117;
            }
            else if (end - x >= 87)
            {
                s.IconButton("sun", new(end - 22, 2, 22, 20), "Céu, sol e iluminação", SolarMenu);
                end -= 24;
            }
            if (end - x >= 61)
            {
                s.IconButton("star", new(end - 24, 2, 23, 20), shortcuts.Tip("bookmarks", "Favoritos de câmera"),
                    CanUseSceneBookmarks ? OpenSceneBookmarks : null, color: SceneBookmarkCount != 0 ? Hex("#FFCC62") : Chrome.Text,
                    context: CanUseSceneBookmarks ? SaveSceneBookmark : null);
                end -= 27;
            }
            if (end - x >= 33)
                s.Button("2D", new(end - 32, 3, 32, 18), PlanarViewTip, EditingView && !orientationLock ? TogglePlanarView : null, FlatView);
        }
        else if (end - x >= 154)
        {
            string label = gameFormat == ProjectFormat ? $"{project.N("width"):0} × {project.N("height"):0}" : gameFormat.Name;
            s.Label(label, new(end - 154, 0, 148, 24), Chrome.Quiet, 12, false, 2);
        }
        s.Area(new(0, 0, 78, 24), "Vista da cena", () => ViewTab(false), twice: () => ToggleDock(tools),
            context: SplitMenu, slide: (a, b, last) => DragTab(false, b, last));
        s.Area(new(78, 0, 78, 24), "Prévia da câmera do jogo", () => ViewTab(true), twice: () => ToggleDock(tools),
            context: SplitMenu, slide: (a, b, last) => DragTab(true, b, last));
        s.IconButton("more", new(s.W - 24, 1, 22, 22), "Opções da vista", () =>
            MenuAt([(maximizedDock == tools ? "Restaurar painel" : "Maximizar painel",()=>ToggleDock(tools)),
                ("Ampliar vista   F11",()=>{maximizedDock=null;immersive=true;LayoutEditor();view.Focus();}),
                ("Favoritos de câmera…\tCtrl+B",OpenSceneBookmarks),
                ("Câmera da cena",()=>{ViewTab(false);ResetViewCamera();}),
                ("Câmera de jogo",()=>ViewTab(true)),("Propriedades da cena",()=>PickEntity("")),
                ("Iluminação…",SolarMenu),("Modo de desenho…",ShadingMenu),
                (statsVisible ? "Ocultar estatísticas" : "Estatísticas",ToggleStats),
                ("Diagnóstico de sombras",ShowShadowDiagnostics),("Diagnóstico de física",ShowBodyDiagnostics),
                ("Depurar quadro",FrameDebugger),("Dividir área de trabalho",SplitMenu),("Capturar imagem…",CaptureView)]));
    }
    void CaptureView()
    {
        if (gpu == null) return;
        using var dlg = new SaveFileDialog { Filter = "Imagem PNG|*.png", DefaultExt = "png", FileName = SafeName(scene.S("name")) + ".png", OverwritePrompt = true };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        DrawFrame(); using var b = gpu.Capture(); b.Save(dlg.FileName, ImageFormat.Png); Log("Imagem gravada em " + dlg.FileName);
    }
    void FileMenu() => MenuAt([
        ("Novo projeto…",OpenHub),("Nova cena…\tCtrl+N",NewSceneMenu),("Abrir projeto…\tCtrl+O",Browse),("Salvar\tCtrl+S",()=>Save()),
        ("Salvar como…\tCtrl+Shift+S",()=>Save(true)),("Salvar em pasta…",ExportTree),
        ("Salvar como modelo…",SaveAsTemplate),
        ("Recarregar pasta",ReloadFolder),("Mostrar no Explorador",OpenCurrentDirectory),
        ("Recuperar versão…",ShowRecovery),("Abrir pasta de projetos",ShowDirectory),
        ("Verificar projeto",AuditProject),("Configurar projeto…",ProjectProperties),("Exportar jogo…\tCtrl+Shift+B",Export),
        ("Abrir Hub",OpenHub),("Fechar editor",Close)], 3, 7, 11, 14);
    void EditMenu() => MenuAt(EditEntries(), 2, 7, 9, 15);
    (string, Action)[] EditEntries() => [
        ("Desfazer\tCtrl+Z",()=>History(false)),("Refazer\tCtrl+Y",()=>History(true)),("Selecionar tudo\tCtrl+A",SelectAllObjects),
        ("Inverter seleção\t@invertSelection",()=>ApplySelectionCommand("invertSelection")),
        ("Limpar seleção\t@clearSelection",()=>ApplySelectionCommand("clearSelection")),
        ("Selecionar filhos\t@selectChildren",()=>ApplySelectionCommand("selectChildren")),
        ("Selecionar raiz do prefab\t@selectPrefabRoot",()=>ApplySelectionCommand("selectPrefabRoot")),
        ("Seleção anterior\t@previousSelection",()=>ApplySelectionCommand("previousSelection")),
        ("Próxima seleção\t@nextSelection",()=>ApplySelectionCommand("nextSelection")),
        ("Copiar\tCtrl+C",CopySelection),("Colar\tCtrl+V",PasteSelection),("Colar como filho\tCtrl+Shift+V",PasteAsChild),
        ("Duplicar\tCtrl+D",Duplicate),(RenameSelectionLabel,RenameObject),("Conjuntos de seleção…\tCtrl+Alt+S",HierarchySetsMenu),
        ("Excluir\tDel",DeleteObject),("Atalhos de teclado…",EditShortcuts),("Preferências de projeto…",ProjectProperties)];
    void AssetsMenu() => MenuAt([("Importar arquivo…",ImportFile),("Importar da Unity…",ImportTextScene),("Importar eixos da Unity…",ImportInputManager),
        ("Novo material…",NewMaterial),
        ("Novo script C#…",NewScript),("Modelagem 3D…",OpenModeling),("Prefabs",PrefabMenu),("Biblioteca do projeto",()=>ShowFolder("root")),
        ("Gerador de mapas de superfície…",OpenTextureLab),("Gerenciador de pacotes…",OpenPackages),("Pasta de projetos",ShowDirectory)], 3, 7);
    void ObjectsMenu() => MenuAt(ObjectEntries(), 10, 14, 18);
    (string, Action)[] ObjectEntries() => [("Criar objeto…",CreateMenu),("Vazio\t@createEmpty",()=>CreateEntity("empty")),
        ("Criar filho vazio\t@createChild",CreateEmptyChild),
        ("Terreno…",CreateTerrain),
        ("Cubo",()=>CreateEntity("box")),("Esfera",()=>CreateEntity("sphere")),("Luz",()=>CreateEntity("light")),
        ("Luz global 2D",()=>CreateEntity("global2d")),("Luz local 2D",()=>CreateEntity("spot2d")),
        ("Câmera",()=>CreateEntity("camera")),("Criar pai vazio\tCtrl+Shift+G",CreateEmptyParent),
        ("Definir pai…",ParentMenu),("Mover para a raiz",MoveSelectionToRoot),("Agrupar seleção",GroupObjects),
        ("Alinhar e distribuir…",ArrangeMenu),("Enquadrar seleção\tF",FocusSelection),
        (following == null ? "Acompanhar seleção\tShift+F" : "Parar de acompanhar\tShift+F",
            () => { ViewTab(false); ToggleFollowSelection(); }),("Prefabs",PrefabMenu),
        ("Ocultar ou revelar seleção\t@visibility",()=>ToggleTreeVisibility(selection.ToArray())),
        (isolationSnapshot == null ? "Isolar seleção\t@isolate" : "Sair do isolamento\t@isolate",IsolateHierarchy),
        ("Bloquear ou desbloquear ramo\t@lockBranch",ToggleBranchLock)];
    void ScriptsMenu() => MenuAt([("Novo script C#…",NewScript),("Ver arquivos",()=>ShowTab(0)),("Compilar\tCtrl+Enter",CompileScripts),
        ("Modelos de componente…",OpenComponentTemplates),
        ("Monitor C#",OpenScriptMonitor),("Abrir projeto no VS Code",OpenCodeFolder),("Revisar alterações do VS Code…",ReviewCode),
        ("Editor de scripts",ScriptEditorMenu),("Exportar para IDE…",ExportScriptWorkspace),("Importar da IDE…",ImportScriptWorkspace)],5,8);
    void ToolsMenu() => MenuAt([("Animação",OpenAnimation),("Controlador de animação…",OpenStateMachine),("Direção de cena…",OpenDirector),("Scripts C#",ScriptsMenu),("Prefabs",PrefabMenu),
        ("Regras do jogo…",OpenRules),("Lógica visual…",OpenLogic),("Mapa de blocos e terreno…",OpenLandscape),("Modelagem 3D…",OpenModeling),
        ("Curvas e caminhos…",OpenSplines),("Pincel de objetos…",OpenScatter),("Níveis de detalhe (LOD)…",OpenLevels),("Mapas de superfície…",OpenTextureLab),
        ("Editor de sprites…",OpenSprite),("Atlas de sprites…",OpenAtlas),("Interface do jogo…",OpenCanvas),("Profiler\tF9",ShowProfiler),
        ("Mixer de áudio…",OpenMixer),("Luzes e efeitos…",OpenEffects),("Grafo de material…",OpenGraph),
        ("Volumes e pós-processamento…",OpenVolumes),("Testes de jogo…",OpenPlayTests),("Multiplayer…\tF6",ShowMatchWindow),
        ("Física e navegação…",OpenPhysics),("Gerenciador de pacotes…",OpenPackages),("Depurar quadro",FrameDebugger),("Modo de desenho…",ShadingMenu),
        ("Recompilar Scene.hlsl",ReloadHlsl),
        ("Extensões do editor em C#…",()=>OpenWorkshop()),
        ("Organizar objetos",ArrangeMenu),("Capturar cena…",CaptureView),("Buscar\tCtrl+K",QuickFind),
        ("Executar\tF5",Play),("Propriedades do projeto…",ProjectProperties)]);
    void WindowMenu()
    {
        string Label(bool yes, string name) => (yes ? "✓  " : "     ") + name;
        var items = new List<(string, Action)>{
            (Label(showHierarchy,"Hierarquia") + "\t@focusHierarchy",()=>TogglePane("hierarchy")),
            ("Cena\t@focusScene",()=>ViewTab(false)),("Jogo\t@focusGame",()=>ViewTab(true)),
            (Label(showProject && projectTabOpen,"Projeto") + "\t@focusProject",()=>ShowTab(1)),("Console\t@focusConsole",()=>ShowTab(2)),("Profiler\tF9",ShowProfiler),
            ("Depurador de quadro",FrameDebugger),("Monitor C#",OpenScriptMonitor),
            ("Camadas de renderização…",OpenLayers),
            (Label(right.Visible,"Inspetor") + "\t@focusInspector",()=>TogglePane("inspector")),
            (Label(tutorials.Visible,"Tutoriais"),ToggleTutorials),
            (maximizedDock != null ? "Restaurar painel\tShift+Espaço" : "Maximizar painel\tShift+Espaço",ToggleCurrentDock),
            ("Maximizar vista\tF11",()=>{maximizedDock=null;immersive=true;LayoutEditor();view.Focus();}),
            ("Layouts",LayoutMenu),("Dividir área de trabalho",SplitMenu),("Layout completo",ResetLayout),
            ("Salvar layout…",SaveLayout),("Carregar layout…",LoadLayout)
        };
        MenuAt(items);
    }
    void HelpMenu() => MenuAt([("Guia do Windows\tF1", Guide), ("Tutoriais", LessonMenu), ("Sobre a Somnium", DeviceInfo)]);
    void HistoryMenu()
    {
        var list = new List<(string, Action)>();
        for (int k = 0; k < undo.Count; k++)
        {
            var item = undo[undo.Count - 1 - k]; int moves = k + 1;
            string name = item.Json != null
                ? JsonNode.Parse(item.Json).Item("scenes", item.Scene)?.Item("entities", item.Primary).S("name", "Cena") ?? "Projeto"
                : item.Members.Length switch
                {
                    0 => "Limpar seleção",
                    1 => "Selecionar " + project.Item("scenes", item.Scene)?.Item("entities", item.Primary).S("name", "objeto"),
                    _ => $"Selecionar {item.Members.Length} objetos"
                };
            list.Add(($"Desfazer {moves}   ·   {name}", () => { for (int j = 0; j < moves; j++) History(false); }));
        }
        if (redo.Count > 0) list.Add(("Refazer", () => History(true)));
        if (list.Count == 0) Log("Ainda não há alterações no histórico."); else MenuAt(list);
    }

    void SaveLayout()
    {
        using var dlg = new SaveFileDialog { Filter = "Layout da Somnium|*.layout.json", FileName = "Meu layout.layout.json" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        File.WriteAllText(dlg.FileName, SerializeLayout()); Log("Layout salvo.");
    }
    string SerializeLayout() => JsonSerializer.Serialize(new
        {
            leftRatio,
            inspectorRatio,
            lessonRatio,
            assetsRatio,
            showProject,
            showInspector,
            showHierarchy,
            showLessons,
            split = (int)paneSplit,
            viewRatio,
            gameSize,
            gameFormat = GameFormatLayout(),
            previewGame,
            gridVisible,
            showHandles,
            localAxes,
            centerMode,
            compactTools,
            compactOptions,
            assetSpacing,
            assetTree,
            lastGridSize,
            lastListSize,
            browserOrder = (int)browserSort,
            descending,
            folderFraction
        }, Pretty);
    void LoadLayout()
    {
        using var dlg = new OpenFileDialog { Filter = "Layout da Somnium|*.layout.json" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        ApplyLayoutData(Read(dlg.FileName));
    }
    void ApplyLayoutData(JsonObject data)
    {
        ApplyDockGeometry(data);
        RestoreGameFormat(data);
        if (game == null && data.ContainsKey("previewGame")) previewGame = data.B("previewGame");
        gridVisible = data.B("gridVisible", gridVisible); showHandles = data.B("showHandles", showHandles);
        localAxes = data.B("localAxes", localAxes); centerMode = data.B("centerMode", centerMode);
        compactTools = data.B("compactTools", compactTools); compactOptions = data.B("compactOptions", compactOptions);
        RestoreBrowserLayout(data);
        LayoutEditor(); space.Invalidate(true);
    }
    void ApplyDockGeometry(JsonObject data)
    {
        float Get(string key, float fallback, float min, float max)
        {
            double value = data.N(key, fallback);
            return double.IsFinite(value) ? (float)Math.Clamp(value, min, max) : fallback;
        }
        leftRatio = Get("leftRatio", .144f, .09f, .31f);
        inspectorRatio = Get("inspectorRatio", .211f, .16f, .44f);
        lessonRatio = Get("lessonRatio", .234f, .1f, .33f);
        assetsRatio = Get("assetsRatio", .33f, .16f, .64f);
        showProject = data.B("showProject", true); showHierarchy = data.B("showHierarchy", true);
        showInspector = data.B("showInspector", true); showLessons = data.B("showLessons", true);
        paneSplit = (PaneSplit)Math.Clamp((int)data.N("split"), 0, 2);
        viewRatio = Get("viewRatio", .5f, .25f, .75f);
        if (paneSplit == PaneSplit.Single) DisposeSecondView();
        maximizedDock = null; immersive = false;
    }
    ToolStripMenuItem CommandItem(string title, Action run)
    {
        var parts = title.Split('\t', 2);
        var item = new ToolStripMenuItem(parts[0].Replace("&", "&&")) { ToolTipText = parts[0] };
        if (parts.Length == 2) item.ShortcutKeyDisplayString = shortcuts.Menu(parts[1]);
        item.Click += (_, _) => { try { run(); } catch (Exception ex) { Failure(ex); } };
        return item;
    }
    void MenuAt(IEnumerable<(string, Action)> entries, params int[] separators)
    {
        if (busy) return;
        var anchor = openingMenu;
        openingMenu = null;
        var menu = new ContextMenuStrip
        {
            ShowImageMargin = false,
            Font = Face(13),
            BackColor = Chrome.Head,
            ForeColor = Chrome.Light,
            Renderer = new DarkMenuRenderer(),
            Padding = new Padding(1, 3, 1, 3)
        };
        int index = 0;
        foreach (var (title, run) in entries)
        {
            if (separators.Contains(index++)) menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(CommandItem(title, run));
        }
        if (menu.Items.Count == 0) { menu.Dispose(); Log("Nenhuma opção disponível para esta seleção."); return; }
        menu.Closed += (_, _) =>
        {
            if (anchor != null) { activeMenu = null; top.Invalidate(); }
            if (!IsDisposed) BeginInvoke(menu.Dispose);
        };
        if (anchor is Rectangle area)
        {
            activeMenu = area;
            top.Invalidate();
            menu.Show(top, area.Left, area.Bottom);
        }
        else menu.Show(Cursor.Position);
    }
    internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(Chrome.Head);
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var p = new Pen(Chrome.Line); e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            using var b = new SolidBrush(e.Item.Selected && e.Item.Enabled ? Chrome.Blue : Chrome.Head);
            e.Graphics.FillRectangle(b, 0, 0, e.Item.Width, e.Item.Height);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using var pen = new Pen(Chrome.Toolbar);
            int y = e.Item.Height / 2;
            e.Graphics.DrawLine(pen, 7, y, e.Item.Width - 7, y);
        }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Chrome.Light;
            base.OnRenderArrow(e);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            bool shortcut = e.Item is ToolStripMenuItem item && e.Text != item.Text && e.Text == item.ShortcutKeyDisplayString;
            e.TextColor = !e.Item.Enabled ? Chrome.Dim : e.Item.Selected ? Color.White : shortcut ? Chrome.Quiet :
                e.Item.ForeColor.GetBrightness() < .4f ? Chrome.Light : e.Item.ForeColor;
            base.OnRenderItemText(e);
        }
    }
}
