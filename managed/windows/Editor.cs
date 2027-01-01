// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    readonly DockSurface top = new(), left = new(), right = new(), bottom = new(),
        status = new(), tools = new(), details = new(), tutorials = new(), previewPanel = new();
    readonly TextBox search = SearchBox("Buscar na hierarquia"), assetFilter = SearchBox("Buscar recursos");
    readonly Surface[] splits = [new(), new(), new(), new()];
    string adapter = "", perf = "", message = "";
    bool errorMessage, previewGame, editingLayout, inspectLocked;
    int tab;
    float leftRatio = .144f, inspectorRatio = .211f, lessonRatio = .234f, assetsRatio = .33f;
    bool showLessons = true, showProject = true, showInspector = true, showHierarchy = true;
    // A lista aberta explicitamente em uma janela estreita não muda o layout salvo.
    bool compactLessonList;
    bool ViewingGame => player || covers || previewGame;
    bool CanEdit => !player && !covers && game == null && !busy;

    static TextBox SearchBox(string hint) => new()
    {
        BorderStyle = BorderStyle.None,
        BackColor = Chrome.Field,
        ForeColor = Chrome.Light,
        Font = Face(12),
        PlaceholderText = hint,
        AccessibleName = hint,
        ShortcutsEnabled = true
    };
    void BuildEditor()
    {
        space.BackColor = Chrome.Border; space.Controls.AddRange([top, left, right, bottom, status, tools, tutorials]);
        foreach (var panel in new[] { top, left, right, bottom, status, tools, details, tutorials, previewPanel })
        {
            panel.Report = Failure;
            // O foco também pode mudar pelo teclado ou por um campo filho.
            panel.Enter += (_, _) => panel.Invalidate();
            panel.Leave += (_, _) => panel.Invalidate();
        }
        top.Render = PaintHeader; status.Render = PaintStatus; tools.Render = PaintTabs;
        left.Render = PaintTree; bottom.Render = PaintBrowser;
        right.Render = PaintInspectorHeader; details.Render = PaintInspector;
        tutorials.Render = PaintLessons; previewPanel.Render = PaintPreview;
        left.AccessibleName = "Hierarquia"; right.AccessibleName = "Inspetor"; tools.AccessibleName = "Cena e jogo";
        bottom.AccessibleName = "Projeto e console"; tutorials.AccessibleName = "Tutoriais";
        details.AccessibleName = "Propriedades"; top.AccessibleName = "Menu e ferramentas";
        left.Wheel = (d, p) => { left.Offset = Math.Max(0, left.Offset + d); left.Invalidate(); };
        bottom.Wheel = ScrollBrowser;
        details.Wheel = ScrollInspector;
        tutorials.Wheel = (d, p) => { tutorials.Offset = Math.Max(0, tutorials.Offset + d); tutorials.Invalidate(); };
        right.Controls.AddRange([details, previewPanel]);
        BuildInspectorFilter(); BindDockFocus();
        left.Add(search, 46, 29);
        BindHierarchyControls();
        search.TextChanged += (_, _) => { left.Offset = 0; RebuildTree(); };
        bottom.Add(assetFilter, 120, 28);
        assetFilter.TextChanged += (_, _) =>
        {
            if (DiagnosticSearch) diagnosticDirty = true;
            bottom.Offset = 0; bottom.Invalidate();
        };
        foreach (var field in new[] { search, assetFilter })
        {
            field.GotFocus += (_, _) => field.Parent?.Invalidate();
            field.LostFocus += (_, _) => field.Parent?.Invalidate();
            field.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { field.Clear(); view.Focus(); e.SuppressKeyPress = true; } };
        }
        for (int i = 0; i < splits.Length; i++) BindSplitter(i);
        space.Controls.Add(cameraWindow);
        BuildPreview(); BuildGameView(); BuildSecondView(); BindAssetDrop();
    }
    void BindSplitter(int i)
    {
        var splitter = splits[i];
        splitter.BackColor = Chrome.Border;
        splitter.Cursor = i == 3 ? Cursors.HSplit : Cursors.VSplit;
        space.Controls.Add(splitter);
        void ShowHandle() => splitter.BackColor = splitter.Capture ? Chrome.Active :
            splitter.ClientRectangle.Contains(splitter.PointToClient(Cursor.Position)) ? Chrome.Highlight : Chrome.Border;
        splitter.MouseEnter += (_, _) => ShowHandle();
        splitter.MouseLeave += (_, _) => ShowHandle();
        splitter.MouseCaptureChanged += (_, _) => ShowHandle();
        splitter.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) splitter.Capture = true; };
        splitter.MouseMove += (_, e) =>
        {
            if (!splitter.Capture || !e.Button.HasFlag(MouseButtons.Left)) return;
            var point = space.PointToClient(splitter.PointToScreen(e.Location));
            float x = point.X / (float)space.Width;
            switch (i)
            {
                case 0: leftRatio = Math.Clamp(x, .09f, .31f); break;
                case 1: inspectorRatio = Math.Clamp((tutorials.Visible ? tutorials.Left : space.Width) / (float)space.Width - x, .16f, .44f); break;
                case 2: lessonRatio = Math.Clamp(1 - x, .1f, .33f); break;
                case 3: assetsRatio = Math.Clamp((space.Height - 23 - point.Y) / (float)space.Height, .16f, .64f); break;
            }
            LayoutEditor();
        };
        splitter.DoubleClick += (_, _) => ResetLayout();
    }
    void ResetLayout()
    {
        leftRatio = .144f; inspectorRatio = .211f; lessonRatio = .234f; assetsRatio = .33f;
        compactLessonList = false;
        maximizedDock = null; paneSplit = PaneSplit.Single; viewRatio = .5f; DisposeSecondView();
        showLessons = showProject = showInspector = showHierarchy = true; immersive = false;
        LayoutEditor();
    }
    void LayoutEditor()
    {
        if (editingLayout || !space.Visible || space.Width < 10 || space.Height < 10) return;
        editingLayout = true;
        space.SuspendLayout();
        try
        {
            bool fill = player || covers || immersive;
            if (fill)
            {
                foreach (Control c in space.Controls) if (c != cameraWindow) c.Visible = c == host;
                host.Bounds = space.ClientRectangle; Fit(); return;
            }
            const int header = 56, foot = 23, gap = 3;
            int w = space.Width, h = space.Height, body = h - header - foot;
            if (maximizedDock != null)
            {
                LayoutFocusedDock(maximizedDock, new(0, header, w, body), foot);
                return;
            }
            host.Visible = tools.Visible = true;
            int l = showHierarchy ? Math.Clamp((int)(w * leftRatio), 178, Math.Max(178, w / 4)) : 0;
            int r = showInspector ? Math.Clamp((int)(w * inspectorRatio), 288, Math.Max(288, w / 3)) : 0;
            int lesson = showLessons && w >= 1270 ? Math.Clamp((int)(w * lessonRatio), 195, Math.Max(195, w / 3)) : 0;
            if (showLessons && w < 1270 && (this.lesson >= 0 || compactLessonList))
            {
                lesson = Math.Min(297, w - l - r - 346);
                if (lesson < 240) { r = 0; lesson = 297; }
            }
            int minCenter = Math.Min(536, (int)(w * .4f));
            if (w < 1270 && lesson > 0) minCenter = 346;
            if (w - l - r - lesson < minCenter) lesson = Math.Max(0, w - l - r - minCenter);
            if (lesson < 160) lesson = 0;
            r = Math.Min(r, w - l - lesson - 340);
            l = Math.Min(l, w - r - lesson - 340);
            int first = l > 0 ? l + gap : 0;
            int rightX = w - r - lesson;
            int end = rightX - (r > 0 || lesson > 0 ? gap : 0);
            int b = showProject ? Math.Clamp((int)(assetsRatio * h), 124, body - 222) : 0;
            int splitY = h - foot - b;
            int above = splitY - header - (b > 0 ? gap : 0);
            void Place(Control p, int x, int y, int width, int height, bool visible = true)
            {
                p.Visible = visible && width > 0 && height > 0;
                if (p.Visible) p.SetBounds(x, y, width, height);
            }
            Place(top, 0, 0, w, header);
            LayoutViews(new(first, header, end - first, above));
            Place(left, 0, header, l, above, l > 0);
            Place(right, rightX, header, r - (lesson > 0 ? gap : 0), body, r > 0);
            Place(tutorials, w - lesson, header, lesson, body, lesson > 0);
            Place(bottom, 0, splitY, end, b, b > 0);
            Place(status, 0, h - foot, w, foot);
            Place(splits[0], l, header, gap, above, l > 0);
            Place(splits[1], end, header, gap, body, r > 0);
            Place(splits[2], w - lesson - gap, header, gap, body, lesson > 0);
            Place(splits[3], 0, splitY - gap, end, gap, b > 0);
            search.SetBounds(46, 29, Math.Max(34, l - 78), 16);
            ArrangeBrowser();
            ArrangeInspector();
            Fit();
            needsFrame = true;
        }
        finally { space.ResumeLayout(true); editingLayout = false; }
    }
    void ToggleTutorials()
    {
        bool open = !tutorials.Visible;
        maximizedDock = null;
        compactLessonList = open && space.Width < 1270;
        showLessons = open;
        LayoutEditor();
        if (open) tutorials.Focus();
    }
    void RevealInspector()
    {
        maximizedDock = null;
        showInspector = true;
        LayoutEditor();
        if (!right.Visible && tutorials.Visible && space.Width < 1270)
        {
            showLessons = false;
            LayoutEditor();
        }
    }
    void TogglePane(string which)
    {
        maximizedDock = null;
        switch (which)
        {
            case "lessons": compactLessonList = false; showLessons = !showLessons; break;
            case "project": if (DebuggingFrame) ShowTab(1); showProject = !showProject; break;
            case "hierarchy": showHierarchy = !showHierarchy; break;
            case "inspector":
                if (!right.Visible) { RevealInspector(); return; }
                showInspector = false; break;
        }
        LayoutEditor(); space.Invalidate(true);
    }
    void ViewTab(bool camera)
    {
        if (!camera) ReleaseGamePointer();
        CancelFlight();
        if (maximizedDock != tools) maximizedDock = null;
        previewGame = camera; tools.Invalidate(); secondTabs.Invalidate(); needsFrame = true; LayoutEditor(); view.Focus();
    }
    // A sessão local pode virar uma partida de rede. Guarde o estado de
    // edição uma única vez, depois de o runtime aceitar a cena.
    (bool Preview, bool Immersive, DockSurface? Dock)? beforePlay;
    void SetMode(bool playing)
    {
        if (!playing) ReleaseGamePointer();
        if (player || covers) return;
        if (playing)
        {
            SetFollowMode(true);
            beforePlay ??= (previewGame, immersive, maximizedDock);
            if (DebuggingFrame) ShowTab(1);
            maximizedDock = null;
            if (maximizeOnPlay) immersive = true;
            previewGame = true;
        }
        else if (game == null)
        {
            RestoreDiagnosticSelection();
            SetFollowMode(false);
            (_, immersive, maximizedDock) = beforePlay ?? (false, false, null);
            previewGame = false;
            beforePlay = null;
        }
        search.Enabled = !playing; assetFilter.Enabled = !playing || tab == 2 || DiagnosticSearch;
        foreach (var p in new[] { top, left, right, bottom, status, tools, details, tutorials, previewPanel }) p.Invalidate();
        RebuildTree(); Inspect(); LayoutEditor();
    }
    void RefreshEditor()
    {
        if (player || covers) return;
        hudPreview = null;
        UpdateTitle(); SyncSelection(); RebuildTree(); PrepareScripts(); Inspect();
        top.Invalidate(); status.Invalidate(); tools.Invalidate(); bottom.Invalidate(); tutorials.Invalidate();
        needsFrame = true;
    }
    void PaintStatus(Sheet s)
    {
        s.Fill(s.Bounds, Chrome.Field);
        s.Rule(0, 0, s.W, Chrome.Border);
        int offset = s.W >= 1240 ? 310 : 260;
        s.Col(s.W - offset - 338, 5, 13, Chrome.Head);
        s.Col(s.W - offset - 20, 5, 13, Chrome.Head);
        s.Col(s.W - 51, 5, 13, Chrome.Head);
        void StatusItem(int x, int width, string symbol, string text, string tip, Action click, bool error = false)
        {
            var bounds = new Rectangle(x, 1, width, 21);
            bool hot = s.Hot(bounds);
            if (hot) s.Fill(bounds, s.Down(bounds) ? Chrome.Pressed : Chrome.Head);
            var color = error ? Chrome.Error : hot ? Chrome.Light : Chrome.Quiet;
            s.Icon(symbol, x + 5, 4, 15, color);
            s.Label(text, new(x + 25, 0, width - 31, 22), color, 12);
            s.Area(bounds, tip, click);
        }
        // O último aviso pode já ser de sucesso. Mantenha o total de erros
        // acessível até que o usuário limpe o Console.
        int errorCount = logs.Count(entry => entry.Error);
        int end = s.W - offset - 338;
        int badgeWidth = errorCount == 0 ? 0 : errorCount < 100 ? 48 : 60;
        StatusItem(0, end - badgeWidth, errorMessage ? "error" : "console", message.Replace('\n', ' '), message,
            () => RevealConsole(false), errorMessage);
        if (errorCount > 0)
        {
            var badge = new Rectangle(end - badgeWidth, 1, badgeWidth, 21);
            s.Fill(badge, s.Hot(badge) ? Chrome.Head : Color.FromArgb(26, Chrome.Error));
            s.Icon("error", badge.Left + 4, 4, 15);
            s.Label(errorCount.ToString(), new(badge.Left + 20, 1, badgeWidth - 24, 21), Chrome.Error, 12, true, 1);
            s.Area(badge, "Mostrar somente erros no Console", () => RevealConsole(true));
        }
        StatusItem(s.W - offset - 337, 317, "performance", perf, shortcuts.Tip("profiler", "Profiler"), ShowProfiler);
        StatusItem(s.W - offset - 19, offset - 32, "graphics", adapter, "Informações do dispositivo gráfico", DeviceInfo);
        s.IconButton("book", new(s.W - 49, 1, 23, 20), "Guia da Somnium", Guide);
        s.IconButton("info", new(s.W - 24, 1, 22, 20), "Diagnóstico e informações da GPU", DeviceInfo);
    }
    void RevealConsole(bool onlyErrors)
    {
        ShowTab(2);
        consoleFilter = null; errorsOnly = onlyErrors;
        logFocus = logs.LastOrDefault(entry => !onlyErrors || entry.Error)?.Id ?? -1;
        bottom.Offset = int.MaxValue / 2;
        bottom.Invalidate();
    }
    void DeviceInfo() => MessageBox.Show(this, $"Somnium Engine   {Application.ProductVersion.Split('+')[0]}\n\n{adapter}\n{view.Width} × {view.Height} px\n{perf}\n\nC++20   ·   C#   ·   HLSL\nLicença MIT", "Somnium", MessageBoxButtons.OK, MessageBoxIcon.Information);
    bool EditorKeys(KeyEventArgs e)
    {
        if (TransformKey(e.KeyCode, e.Modifiers)) return true;
        if (e.KeyData == Keys.Escape && maximizedDock != null && !search.Focused && !assetFilter.Focused
            && !inspectorFilter.Focused && activeField?.Focused != true && viewportDrag == DragKind.None && viewportMenu == ViewMenu.None)
        {
            RestoreDock(); return true;
        }
        if (ProjectBrowserKey(e.KeyData)) return true;
        bool typing = search.Focused || assetFilter.Focused || inspectorFilter.Focused || activeField?.Focused == true;
        if (!typing && !previewGame && RelativeNavigation && ViewportKey(e.KeyData)) return true;
        var command = shortcuts.Find(e.KeyData);
        if (command == null)
        {
            if (typing || e.KeyData != Keys.Escape) return false;
            if (immersive) { immersive = false; LayoutEditor(); return true; }
            return !previewGame && ViewportKey(e.KeyData);
        }
        if (shortcuts.HierarchyOnly(command.Id) && !left.Focused) return false;
        Keys shortcut = command.Default;
        if (typing)
        {
            if ((e.KeyData & Keys.Control) == 0 && e.KeyCode is not (>= Keys.F1 and <= Keys.F12)) return false;
            if (shortcut is not (Keys.F1 or Keys.F5 or Keys.F6 or Keys.F9 or
                (Keys.Control | Keys.S) or (Keys.Control | Keys.Shift | Keys.S) or (Keys.Control | Keys.O) or
                (Keys.Control | Keys.K) or (Keys.Control | Keys.Shift | Keys.B) or (Keys.Control | Keys.Return))) return false;
            if (activeField?.Focused == true) view.Focus();
        }
        return ExecuteShortcut(command);
    }
    bool ExecuteShortcut(ShortcutMap.Entry command)
    {
        Keys shortcut = command.Default;
        if (command.SelectionSlot is int slot)
        {
            if (command.StoresSelection) SaveHierarchySet(slot); else RecallHierarchySet(slot);
            return true;
        }
        switch (shortcut)
        {
            case Keys.None: return OptionalShortcut(command.Id);
            case Keys.F5: Play(); break;
            case Keys.F6: ShowMatchWindow(); break;
            case Keys.F9: ShowProfiler(); break;
            case Keys.F1: Guide(); break;
            case Keys.F2: RenameObject(); break;
            case Keys.Control | Keys.N: NewSceneMenu(); break;
            case Keys.Control | Keys.O: Browse(); break;
            case Keys.Control | Keys.S: Save(); break;
            case Keys.Control | Keys.Shift | Keys.S: Save(true); break;
            case Keys.Control | Keys.Z: History(false); break;
            case Keys.Control | Keys.Y:
            case Keys.Control | Keys.Shift | Keys.Z: History(true); break;
            case Keys.Control | Keys.D: Duplicate(); break;
            case Keys.Control | Keys.C: CopySelection(); break;
            case Keys.Control | Keys.V: PasteSelection(); break;
            case Keys.Control | Keys.Shift | Keys.V: PasteAsChild(); break;
            case Keys.Control | Keys.Shift | Keys.G: CreateEmptyParent(); break;
            case Keys.Control | Keys.Alt | Keys.S: HierarchySetsMenu(); break;
            case Keys.Control | Keys.A: SelectAllObjects(); break;
            case Keys.Control | Keys.B: OpenSceneBookmarks(); break;
            case Keys.Control | Keys.F: RestoreDock(left); showHierarchy = true; LayoutEditor(); search.Focus(); search.SelectAll(); break;
            case Keys.Control | Keys.K: QuickFind(); break;
            case Keys.Control | Keys.Shift | Keys.A: ComponentMenu(); break;
            case Keys.Control | Keys.P: Play(); break;
            case Keys.Control | Keys.Shift | Keys.B: Export(); break;
            case Keys.Control | Keys.Return: CompileScripts(); break;
            case Keys.Shift | Keys.Space: ToggleCurrentDock(); break;
            case Keys.Delete: DeleteObject(); break;
            default: return !previewGame && ViewportKey(shortcut);
        }
        return true;
    }
}
