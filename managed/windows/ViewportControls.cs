// SPDX-License-Identifier: MIT
using System.Drawing.Text;
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    enum SceneTool { Hand, Move, Rotate, Scale, Rect, Transform }
    enum ViewMenu { None, Space, Options, Camera, Flight, Orientation }
    enum ViewIcon
    {
        Space, Hand, Move, Rotate, Scale, Rect, Transform, Snap, Pivot, Focus, Options,
        Grid, Lighting, Sky, Effects, Gizmos, Camera, Lock, Unlock, Local
    }

    sealed record ViewButton(string Key, RectangleF Area, string Tip, Action Run);
    readonly List<ViewButton> viewButtons = [];
    SceneTool currentTool = SceneTool.Move;
    ViewMenu viewportMenu;
    bool gridVisible = true, sceneLight = true, sceneSky = true, sceneEffects = true, showHandles = true;
    bool orientationLock, localAxes, centerMode = true, snapEnabled, compactTools, compactOptions;
    int gridStep = 1;
    float snapUnit = .25f;
    Bitmap? toolsImage;
    int overlayHash;
    string hoverName = "";

    void DisposeViewport()
    {
        toolsImage?.Dispose();
        toolsImage = null;
        viewButtons.Clear(); handles.Clear();
    }

    void LeaveViewport()
    {
        if (RelativeNavigation && view.Capture) return;
        if (!view.Capture) flightKeys.Clear();
        if (hoverName != "" || vertexCursor != null) { hoverName = ""; vertexCursor = null; needsFrame = true; }
        if (!view.IsDisposed)
        {
            Tips.SetToolTip(view, "");
            if (gameCursor == null) view.Cursor = Cursors.Default;
        }
    }

    void ResetViewport()
    {
        vertexMode = false; vertexHeld = Keys.None; vertexCursor = null;
        ReleaseFollow();
        EndEditDrag(true);
        DisposeViewport();
        LeaveViewport();
        currentTool = SceneTool.Move;
        viewportMenu = ViewMenu.None;
        orientationLock = localAxes = snapEnabled = compactTools = compactOptions = false;
        LeavePlanarView();
        gridVisible = sceneLight = sceneSky = sceneEffects = showHandles = centerMode = true;
        gridStep = project.S("template") == "prism" ? 5 : 1;
        snapUnit = .25f; rotationStep = 15; scaleStep = .1f;
        absoluteSnap = alignAsGroup = false;
        gridAxes = GridAxes.All;
        focusDepth = 12;
        needsFrame = true;
    }

    bool ViewportKey(Keys keyData)
    {
        if (!EditingView) return false;
        var code = keyData & Keys.KeyCode;
        if (RelativeNavigation && code is Keys.W or Keys.A or Keys.S or Keys.D or Keys.Q or Keys.E)
        {
            if (viewportDrag == DragKind.Look) flightKeys.Add(code);
            return true;
        }
        if (code == Keys.Escape && (viewportDrag != DragKind.None || viewportMenu != ViewMenu.None))
        {
            viewportMenu = ViewMenu.None;
            EndEditDrag(true);
            needsFrame = true;
            return true;
        }
        if (viewportDrag != DragKind.None) return false;
        if (keyData == Keys.Escape && vertexMode) { ToggleVertices(); return true; }
        switch (keyData)
        {
            case Keys.Q: currentTool = SceneTool.Hand; break;
            case Keys.W: currentTool = SceneTool.Move; break;
            case Keys.E: currentTool = SceneTool.Rotate; break;
            case Keys.R: currentTool = SceneTool.Scale; break;
            case Keys.T: currentTool = SceneTool.Rect; break;
            case Keys.Y: currentTool = SceneTool.Transform; break;
            case Keys.F: FocusSelection(); break;
            case Keys.Shift | Keys.F: ToggleFollowSelection(); break;
            case Keys.G: gridVisible = !gridVisible; break;
            case Keys.X: localAxes = !localAxes; break;
            case Keys.Home: ResetViewCamera(); break;
            case Keys.NumPad5: SwitchProjection(); break;
            case Keys.NumPad1: AlignView(3); break;
            case Keys.NumPad3: AlignView(1); break;
            case Keys.NumPad7: AlignView(2); break;
            case Keys.NumPad1 | Keys.Control: AlignView(-3); break;
            case Keys.NumPad3 | Keys.Control: AlignView(-1); break;
            case Keys.NumPad7 | Keys.Control: AlignView(-2); break;
            case Keys.F | Keys.Control | Keys.Shift: AlignGameCamera(); break;
            default: return false;
        }
        viewportMenu = ViewMenu.None;
        needsFrame = true;
        return true;
    }

    void AlignGameCamera() => AlignSceneCamera(GameLens());
    void AlignSceneCamera(JsonObject? target)
    {
        if (target == null || target.B("locked")) return;
        var parent = ParentWorld(target);
        if (!Matrix4x4.Invert(parent, out var inverse)) return;
        var eye = EyePose();
        var local = Vector3.Transform(eye.Translation, inverse);
        var parentTurn = scene.Item("entities", target.S("parent")) is { } ancestor
            ? SceneData.CameraPose(scene, ancestor).Turn : Quaternion.Identity;
        var angles = SceneData.CameraAngles(Quaternion.Inverse(parentTurn) * Quaternion.CreateFromRotationMatrix(eye));
        var settings = EditingCamera()["camera"]!;
        Change(() =>
        {
            target["position"] = Coordinates(local);
            target["rotation"] = Coordinates(angles);
            foreach (var key in new[] { "projection", "size", "fov" })
                if (settings[key] is { } value) target["camera"]![key] = value.DeepClone();
        });
    }

    void SetHomeCamera()
    {
        if (GameLens() == null) return;
        var next = EditingCamera().DeepClone();
        next["focusDepth"] = focusDepth;
        Change(() => scene["editorView"] = next);
    }

    ViewButton? ButtonAt(Point p) => viewButtons.LastOrDefault(b => b.Area.Contains(p));
    void UpdateHover(Point point)
    {
        var button = ButtonAt(point);
        if (UsingVertices)
        {
            vertexCursor = button == null ? point : null;
            needsFrame = true;
        }
        var grip = button == null ? HandleAt(point) : null;
        var hover = button?.Key ?? grip?.Key ?? "";
        if (hover != hoverName)
        {
            hoverName = hover; needsFrame = true;
            Tips.SetToolTip(view, button?.Tip ?? grip?.Tip ?? "");
        }
        view.Cursor = button != null || currentTool == SceneTool.Hand ? Cursors.Hand : grip != null ? Cursors.SizeAll : Cursors.Default;
    }

    Bitmap? ViewportOverlay()
    {
        if (gpu == null || view.Width < 2 || view.Height < 2) return null;
        gpu.ShowGrid = gridVisible;
        gpu.GridXY = FlatView;
        gpu.GridScale = gridStep;
        gpu.Lighting = sceneLight;
        gpu.ShowSky = sceneSky;
        gpu.ShowEffects = sceneEffects;

        // O dispositivo reutiliza a textura do bitmap enquanto a referência
        // permanecer igual. Não há upload por quadro com ferramentas paradas.
        var hash = new HashCode();
        hash.Add(view.Size); hash.Add(scene); hash.Add(hoverName); hash.Add(EyePose());
        var settings = (lens ?? GameLens())?["camera"];
        hash.Add(settings.N("size")); hash.Add(settings.N("fov")); hash.Add(IsOrtho);
        hash.Add(UsingVertices); hash.Add(vertexCursor); hash.Add(vertexFrom); hash.Add(vertexTo);
        hash.Add(viewportDrag); hash.Add(currentTool); hash.Add(viewportMenu);
        if (viewportDrag != DragKind.None) { hash.Add(dragStart); hash.Add(dragPoint); hash.Add(transformReadout); }
        if (viewportDrag == DragKind.Look) hash.Add(FlightSpeed);
        if (viewportMenu == ViewMenu.Flight) hash.Add(flight);
        hash.Add(gridVisible); hash.Add(gridStep); hash.Add(snapEnabled); hash.Add(snapUnit); hash.Add(absoluteSnap);
        hash.Add(orientationLock); hash.Add(FlatView); hash.Add(localAxes); hash.Add(centerMode); hash.Add(showHandles);
        hash.Add(scene.S("sky")); hash.Add(scene.S("sun"));
        hash.Add(sceneLight); hash.Add(sceneSky); hash.Add(sceneEffects); hash.Add(compactTools); hash.Add(compactOptions);
        hash.Add(selected); hash.Add(SelectedIds.Count); hash.Add(game == null); hash.Add(following != null);
        var camera = CameraSource();
        PreviewHash(ref hash, camera); hash.Add(cameraVisible);
        TransformTarget[] active = showHandles && game == null && SelectedIds.Count > 0 ? ViewportRoots().ToArray() : [];
        foreach (var t in active) { hash.Add(t.Entity); hash.Add(t.World); }
        var guide = active.Length == 1 ? gpu.SpriteGuide(active[0].Entity.S("id")) : null;
        if (guide is { } light) { hash.Add(light.CenterRadii); hash.Add(light.DirectionAngles); }
        int next = hash.ToHashCode();
        if (toolsImage != null && overlayHash == next) return toolsImage;
        DisposeViewport();
        overlayHash = next;
        toolsImage = new Bitmap(view.Width, view.Height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(toolsImage);
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        CameraFrustum(g, camera);
        if (active.Length > 0) DrawGizmos(g, active, guide);
        DrawVertexAnchor(g, active);
        if (viewportDrag == DragKind.Marquee)
        {
            var bounds = SelectionRect();
            using var brush = new SolidBrush(Color.FromArgb(32, 83, 159, 255));
            using var pen = new Pen(Color.FromArgb(198, 153, 209, 255));
            g.FillRectangle(brush, bounds);
            g.DrawRectangle(pen, bounds);
        }
        if (camera != null) CameraCard(g, camera);
        if (game == null && view.Width >= 150 && view.Height >= 110) DrawSceneBars(g);
        if (viewportDrag == DragKind.Look || transformReadout != "" || UsingVertices)
        {
            string note = viewportDrag == DragKind.Look ? $"Voo   {FlightSpeed:0.##} u/s" +
                (view.Width >= 470 ? "    ·    WASD   Q E    ·    Shift    ·    Roda" : "") :
                transformReadout != "" ? transformReadout : view.Width < 420 ? "Vértices" : "Vértices   ·   Shift para usar o pivô";
            int w = (int)Math.Ceiling(g.MeasureString(note, Face(12)).Width) + 18;
            var box = new RectangleF(Math.Max(0, (view.Width - w) / 2), UpperBar ? StripTop : 6, w, 22);
            Round(g, ViewBar, box, 3);
            ViewText(g, note, box, Color.White);
        }
        return toolsImage;
    }

    static readonly Color ViewBar = Color.FromArgb(244, 46, 46, 46), ViewInk = Color.FromArgb(217, 217, 217),
        ViewBase = Color.FromArgb(66, 66, 66), ViewActive = Color.FromArgb(53, 96, 139), ViewHot = Color.FromArgb(94, 94, 94);
    static readonly Color[] AxisColors = [Hex("#ee5353"), Hex("#a6e84f"), Hex("#4c8de9")];

    static void ViewText(Graphics g, string text, RectangleF box, Color color, float size = 12, bool left = false, bool bold = false)
    {
        using var style = new StringFormat
        {
            Alignment = left ? StringAlignment.Near : StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };
        using var brush = new SolidBrush(color);
        g.DrawString(text, Face(size, bold), brush, box, style);
    }

    void ToggleMenu(ViewMenu menu) => viewportMenu = viewportMenu == menu ? ViewMenu.None : menu;

    bool LabeledTools => view.Width >= 600 && view.Height >= 210;
    int ViewInset => view.Height >= 215 && view.Width >= 300 ? 8 : 3;
    bool UpperBar => LabeledTools && view.Height >= 310;
    int OptionsHeight => view.Height >= 215 ? 29 : 24;
    // Limite inferior livre para a prévia de câmera e as ferramentas verticais.
    int OptionsTop => view.Height - ViewInset - (UpperBar ? 0 : OptionsHeight);
    int StripTop => ViewInset + (UpperBar ? OptionsHeight + 6 : 0);
    int MenuY(int height) => UpperBar ? Math.Min(StripTop, OptionsTop - height - 4) : OptionsTop - height - 6;

    void DrawSceneBars(Graphics g)
    {
        int height = view.Height, inset = ViewInset, top = StripTop;
        // Em áreas estreitas, o referencial volta ao seletor da barra vertical.
        bool labeled = LabeledTools && !compactOptions;
        int start = labeled ? 15 : height >= 230 ? 42 : 30;
        int cell = Math.Clamp((OptionsTop - top - start - 11) / 7, 0, 26);
        int boxHeight = compactTools || cell < 12 ? 15 : start + 7 * cell + 6;
        const int stripWidth = 36;
        void Bar(RectangleF area)
        {
            Round(g, Color.FromArgb(98, 0, 0, 0), new(area.X, area.Y + 1.5f, area.Width, area.Height), 4);
            Round(g, Color.FromArgb(28, 28, 28), area, 4);
            area.Inflate(-1, -1);
            Round(g, ViewBar, area, 3);
        }
        Bar(new(inset, top, stripWidth, boxHeight));
        void Grip(string key, RectangleF zone, bool vertical, Action run)
        {
            using var ink = new SolidBrush(hoverName == key ? Color.White : Color.FromArgb(151, 151, 151));
            for (int i = -2; i <= 2; i += 2)
                for (int j = -1; j <= 1; j += 2)
                    g.FillRectangle(ink, (int)(zone.X + zone.Width / 2) + (vertical ? j : i) * 2 - 1,
                        (int)(zone.Y + zone.Height / 2) + (vertical ? i : j) * 2 - 1, 2, 2);
            viewButtons.Add(new(key, zone, "Recolher ou mostrar ferramentas", run));
        }
        Grip("tools", new RectangleF(inset, top, stripWidth, 15), false, () => compactTools = !compactTools);
        void Tool(ViewIcon icon, RectangleF box, bool active, string tip, Action click, bool flat = false, string caption = "")
        {
            string key = icon.ToString();
            bool hot = hoverName == key;
            if (!flat || hot || active) Round(g, hot ? (active ? Chrome.Blue : ViewHot) : active ? ViewActive : ViewBase, box, 2);
            float side = Math.Min(17, Math.Min(box.Height, box.Width) - 2);
            float left = caption.Length > 0 ? 5 : (box.Width - side) / 2;
            var ink = active || hot ? Color.White : ViewInk;
            SceneIcon(g, icon, box.X + left, box.Y + (box.Height - side) / 2, side, ink);
            if (caption.Length > 0)
                ViewText(g, caption, new(box.X + 24, box.Y, box.Width - 25, box.Height), ink, 12, true);
            viewButtons.Add(new(key, box, tip, click));
        }
        if (boxHeight > 16)
        {
            if (!labeled)
            {
                int size = start - 16;
                Tool(localAxes ? ViewIcon.Local : ViewIcon.Space, new(inset + 2, top + 14, stripWidth - 4, size), localAxes,
                    "Referencial global ou local    X", () => ToggleMenu(ViewMenu.Space), true);
                using var caret = new SolidBrush(ViewInk);
                int mid = top + 13 + size / 2;
                g.FillPolygon(caret, new PointF[] { new(inset + 27, mid), new(inset + 33, mid), new(inset + 30, mid + 3) });
            }
            string[] tips = ["Navegar    Q", "Mover    W", "Rotacionar    E", "Escalar    R", "Retângulo    T", "Transformar    Y"];
            for (int i = 0; i < tips.Length; i++)
            {
                var tool = (SceneTool)i;
                Tool(ViewIcon.Hand + i, new(inset + 3, top + start + i * cell, stripWidth - 6, cell - 1), tool == currentTool, tips[i], () => currentTool = tool, true);
            }
            using var line = new Pen(Color.FromArgb(85, 85, 85));
            g.DrawLine(line, inset + 5, top + start + 6 * cell, inset + stripWidth - 5, top + start + 6 * cell);
            Tool(ViewIcon.Snap, new(inset + 3, top + start + 6 * cell + 2, stripWidth - 6, cell - 1), snapEnabled,
                (absoluteSnap && !localAxes ? "Grade absoluta" : "Encaixe incremental") + "    Ctrl inverte ao arrastar", ToggleSnap, true);
        }

        int width = Math.Clamp((view.Width - 2 * inset - 18) / 9, 14, 30);
        int row = (UpperBar ? inset : OptionsTop) + 3, rowHeight = OptionsHeight - 6;
        int total = labeled ? 7 * width + 224 : 9 * width;
        Bar(new(inset, row - 3, compactOptions ? 17 : 18 + total, rowHeight + 6));
        Grip("options", new(inset, row, 15, rowHeight), true, () => compactOptions = !compactOptions);
        if (!compactOptions)
        {
            int at = inset + 15;
            void Option(ViewIcon icon, string tip, bool active, Action click, string label = "")
            {
                int size = label.Length > 0 ? (icon == ViewIcon.Gizmos ? 76 : 74) : width;
                Tool(icon, new(at, row, size - 1, rowHeight), active, tip, click, caption: label);
                at += size;
            }
            Option(ViewIcon.Pivot, "Pivô da seleção ou centro do grupo", !labeled && centerMode,
                () => centerMode = !centerMode, labeled ? centerMode ? "Centro" : "Pivô" : "");
            if (labeled)
                Option(localAxes ? ViewIcon.Local : ViewIcon.Space, "Referencial global ou local    X", viewportMenu == ViewMenu.Space,
                    () => ToggleMenu(ViewMenu.Space), localAxes ? "Local" : "Global");
            Option(ViewIcon.Focus, following != null ? "Parar de acompanhar a seleção" : "Enquadrar seleção    F",
                following != null, following != null ? ReleaseFollow : FocusSelection);
            Option(ViewIcon.Options, "Ajustes da grade e do encaixe", viewportMenu == ViewMenu.Options, () => ToggleMenu(ViewMenu.Options));
            Option(ViewIcon.Grid, "Mostrar grade    G", gridVisible, () => gridVisible = !gridVisible);
            Option(ViewIcon.Lighting, "Iluminação da cena", sceneLight, () => sceneLight = !sceneLight);
            Option(ViewIcon.Sky, "Céu da cena", sceneSky, () => sceneSky = !sceneSky);
            Option(ViewIcon.Effects, "Efeitos de partículas", sceneEffects, () => sceneEffects = !sceneEffects);
            Option(ViewIcon.Gizmos, "Alças de transformação", showHandles, () => showHandles = !showHandles, labeled ? "Gizmos" : "");
            Option(ViewIcon.Camera, "Vistas, navegação livre e câmera de jogo", viewportMenu is ViewMenu.Camera or ViewMenu.Flight, () => ToggleMenu(ViewMenu.Camera));
        }
        if (view.Width > 190 && height >= 170)
        {
            DrawOrientation(g);
            Tool(orientationLock ? ViewIcon.Lock : ViewIcon.Unlock, new(view.Width - 34, 16, 20, 19), orientationLock,
                "Bloquear orientação da câmera", ToggleOrientationLock, true);
        }
        if (viewportMenu != ViewMenu.None) DrawViewMenu(g);
    }

    void DrawViewMenu(Graphics g)
    {
        if (viewportMenu == ViewMenu.Flight) { DrawFlightMenu(g); return; }
        const int lineHeight = 22;
        var rows = new List<(string Label, bool Active, Action? Run)>();
        if (viewportMenu == ViewMenu.Orientation)
        {
            int aligned = AlignedDirection();
            foreach (int d in new[] { 1, 2, 3, -1, -2, -3 })
                rows.Add((DirectionName(d) + "    " + (d < 0 ? "−" : "+") + "XYZ"[Math.Abs(d) - 1],
                    aligned == d, orientationLock ? null : () => AlignView(d)));
            rows.Add(("Perspectiva", !IsOrtho, orientationLock ? null : () => { if (IsOrtho) SwitchProjection(); }));
            rows.Add(("Ortográfica", IsOrtho, orientationLock ? null : () => { if (!IsOrtho) SwitchProjection(); }));
            rows.Add(("Bloquear orientação", orientationLock, ToggleOrientationLock));
        }
        if (viewportMenu == ViewMenu.Space)
        {
            rows.Add(("Eixos globais", !localAxes, () => localAxes = false));
            rows.Add(("Eixos locais", localAxes, () => localAxes = true));
            rows.Add(("Centro do grupo", centerMode, () => centerMode = true));
            rows.Add(("Pivô ativo", !centerMode, () => centerMode = false));
        }
        if (viewportMenu == ViewMenu.Camera)
        {
            rows.Add(("Vista inicial    Home", false, orientationLock ? null : ResetViewCamera));
            rows.Add(("Acompanhar seleção", following != null, ToggleFollowSelection));
            rows.Add(("Vista da câmera de jogo", lens == null, orientationLock ? null : ViewGameCamera));
            rows.Add(("Vista 2D no plano XY", FlatView, orientationLock ? null : TogglePlanarView));
            rows.Add(("Salvar vista inicial", false, SetHomeCamera));
            rows.Add(("Navegação livre…", false, () => viewportMenu = ViewMenu.Flight));
            rows.Add(("Prévia da câmera", cameraVisible, TogglePreviewCamera));
            if (GameLens() is { } source && !source.B("locked")) rows.Add(("Alinhar câmera de jogo", false, AlignGameCamera));
            rows.Add((IsOrtho ? "Usar perspectiva" : "Usar ortográfica", false, orientationLock ? null : SwitchProjection));
            rows.Add(("Bloquear orientação", orientationLock, ToggleOrientationLock));
        }
        if (viewportMenu == ViewMenu.Options)
        {
            rows.Add(("Grade e encaixe…", false, GridOptions));
            rows.Add(("Alinhar seleção   XYZ", false, () => AlignToGrid(GridAxes.All)));
            rows.Add(("Encaixar vértices", vertexMode, ToggleVertices));
            rows.Add(("Grade absoluta", snapEnabled && absoluteSnap, () => { absoluteSnap = true; snapEnabled = true; }));
            foreach (int step in new[] { 1, 2, 5, 10 }) rows.Add(($"Grade   {step} u", gridStep == step, () => gridStep = step));
            foreach (float unit in new[] { .1f, .25f, .5f, 1 }) rows.Add(($"Encaixe   {unit:0.##} u", !absoluteSnap && snapEnabled && unit == snapUnit, () => { snapUnit = unit; absoluteSnap = false; snapEnabled = true; }));
        }
        int h = Math.Clamp((OptionsTop - 11) / rows.Count, 8, lineHeight);
        int w = Math.Min(209, view.Width - 10);
        bool side = viewportMenu == ViewMenu.Space && (!LabeledTools || compactOptions);
        string anchor = viewportMenu switch
        {
            ViewMenu.Space => localAxes ? "Local" : "Space",
            ViewMenu.Camera => "Camera", ViewMenu.Orientation => "orientation-menu", _ => "Options"
        };
        int left = (int)(viewButtons.LastOrDefault(b => b.Key == anchor)?.Area.Left ?? ViewInset);
        int x = Math.Clamp(side ? ViewInset + 43 : left, 5, view.Width - w - 5);
        int y = side ? Math.Min(StripTop + 14, OptionsTop - h * rows.Count - 4) : MenuY(h * rows.Count);
        if (viewportMenu == ViewMenu.Orientation) y = Math.Min(134, OptionsTop - h * rows.Count - 4);
        var area = new RectangleF(x - 3, y - 3, w + 6, h * rows.Count + 6);
        Round(g, Color.FromArgb(253, 44, 44, 44), area, 4);
        viewButtons.Add(new("menu", area, "", () => viewportMenu = ViewMenu.None));
        foreach (var row in rows)
        {
            var rect = new RectangleF(x, y, w, h);
            var ink = row.Run == null ? Chrome.Quiet : Color.White;
            if (row.Run != null && hoverName == row.Label) Round(g, ViewActive, rect, 1);
            if (row.Active) ViewText(g, "✓", new RectangleF(x, y, 21, h), ink);
            ViewText(g, row.Label, new RectangleF(x + 22, y, w - 22, h), ink, Math.Min(12, h - 1), true);
            viewButtons.Add(new(row.Label, rect, row.Run == null ? "Desbloqueie a orientação para mudar de vista" : row.Label,
                () => { if (row.Run != null) { viewportMenu = ViewMenu.None; row.Run(); } }));
            y += h;
        }
    }
}
