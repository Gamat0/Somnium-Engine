// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    enum PaneSplit { Single, Columns, Rows }
    PaneSplit paneSplit;
    float viewRatio = .5f;
    readonly DockSurface secondTabs = new();
    readonly Surface secondHost = new() { BackColor = Color.Black }, viewDivider = new() { BackColor = Chrome.Black };
    readonly DirectView secondView = new();
    readonly HudLayer secondHud = new();
    SceneRenderer? secondGpu;
    Rectangle viewportArea;
    bool splitAcross;
    void BuildSecondView()
    {
        secondHost.Controls.Add(secondView);
        secondTabs.AccessibleName = "Vista secundária";
        secondTabs.Render = PaintSecondTabs; secondTabs.Report = Failure;
        space.Controls.AddRange([secondTabs, secondHost, viewDivider]);
        secondView.DoubleClick += (_, _) => ViewTab(!previewGame);
        secondView.Paint += (_, _) => needsFrame = true;
        secondView.MouseClick += (_, e) => { if (e.Button == MouseButtons.Right) SplitMenu(); };
        Tips.SetToolTip(secondView, "Clique duas vezes para tornar esta a vista principal.");
        viewDivider.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) viewDivider.Capture = true; };
        viewDivider.MouseMove += (_, e) =>
        {
            if (!viewDivider.Capture || !e.Button.HasFlag(MouseButtons.Left)) return;
            var p = space.PointToClient(viewDivider.PointToScreen(e.Location));
            viewRatio = Math.Clamp(splitAcross ? (p.X - viewportArea.X) / (float)viewportArea.Width :
                (p.Y - viewportArea.Y) / (float)viewportArea.Height, .25f, .75f);
            LayoutEditor();
        };
        viewDivider.DoubleClick += (_, _) => { viewRatio = .5f; LayoutEditor(); };
    }
    void DisposeSecondView() { secondGpu?.Dispose(); secondGpu = null; secondHud.Reset(); }
    void Split(PaneSplit value)
    {
        maximizedDock = null; paneSplit = value; viewRatio = .5f; immersive = false;
        if (value != PaneSplit.Single) showLessons = false;
        else DisposeSecondView();
        LayoutEditor(); tools.Invalidate(); secondTabs.Invalidate();
    }
    void LayoutViews(Rectangle area)
    {
        const int gap = 4, label = 24; viewportArea = area;
        bool both = maximizedDock == null && paneSplit != PaneSplit.Single;
        splitAcross = area.Width >= 605 && (paneSplit == PaneSplit.Columns || area.Height < 386);
        both &= splitAcross || area.Height >= 345;
        secondHost.Visible = secondTabs.Visible = viewDivider.Visible = both;
        int w = area.Width, h = area.Height;
        if (both)
        {
            int x = area.X, y = area.Y, rightWidth = w, lowerHeight = h;
            if (splitAcross)
            {
                w = Math.Clamp((int)(area.Width * viewRatio), 300, area.Width - 300 - gap);
                x += w + gap; rightWidth = area.Width - w - gap;
                viewDivider.SetBounds(x - gap, y, gap, h); viewDivider.Cursor = Cursors.VSplit;
            }
            else
            {
                h = Math.Clamp((int)(area.Height * viewRatio), 169, area.Height - 167 - gap);
                y += h + gap; lowerHeight = area.Height - h - gap;
                viewDivider.SetBounds(x, y - gap, w, gap); viewDivider.Cursor = Cursors.HSplit;
            }
            secondTabs.SetBounds(x, y, rightWidth, label);
            secondHost.SetBounds(x, y + label, rightWidth, lowerHeight - label);
            secondView.Bounds = previewGame ? secondHost.ClientRectangle : GamePreviewBounds(secondHost.ClientSize);
        }
        int extra = ViewingGame ? 22 : 0;
        tools.SetBounds(area.X, area.Y, w, label);
        gamebar.Visible = ViewingGame;
        if (ViewingGame) gamebar.SetBounds(area.X, area.Y + label, w, extra);
        host.SetBounds(area.X, area.Y + label + extra, w, h - label - extra);
    }
    void PaintSecondTabs(Sheet s)
    {
        s.Fill(s.Bounds, Chrome.Black);
        string label = previewGame ? "Cena" : "Jogo";
        s.Tab(0, 84, label, previewGame ? "scene" : "game", true, secondView.Focused, () => ViewTab(!previewGame));
        s.Area(new(0, 0, 84, 24), "Tornar principal", () => ViewTab(!previewGame), context: SplitMenu,
            slide: (a, b, last) => { if (last && tools.ClientRectangle.Contains(tools.PointToClient(secondTabs.PointToScreen(b)))) Split(PaneSplit.Single); });
        if (!previewGame)
        {
            GameFormatButton(s, secondTabs, new(91, 3, Math.Min(170, s.W - 165), 18));
        }
        s.IconButton("layout", new(s.W - 68, 1, 23, 22), "Dividir a área da cena", SplitMenu);
        s.IconButton("next", new(s.W - 46, 1, 23, 22), "Trocar as vistas", () => ViewTab(!previewGame));
        s.IconButton("close", new(s.W - 23, 1, 22, 22), "Recolher vista", () => Split(PaneSplit.Single));
    }
    void DragTab(bool gameTab, Point end, bool released)
    {
        var point = space.PointToClient(tools.PointToScreen(end));
        bool inside = viewportArea.Contains(point);
        if (!released) { tools.Cursor = inside ? Cursors.SizeAll : Cursors.No; return; }
        tools.Cursor = Cursors.Default;
        if (!inside) return;
        if (secondHost.Visible && secondHost.Bounds.Contains(point)) { ViewTab(!previewGame); return; }
        if (point.Y < tools.Bottom + 8) return;
        bool bottom = point.Y > viewportArea.Top + .62 * viewportArea.Height;
        Split(bottom ? PaneSplit.Rows : PaneSplit.Columns);
        ViewTab(!gameTab);
    }
    void RenderSecondary(JsonObject target, double time)
    {
        if (player || covers || !secondHost.Visible || secondView.Width < 2 || secondView.Height < 2) return;
        try
        {
            secondGpu ??= new SceneRenderer(secondView.Handle, secondView.Width, secondView.Height, Path.Combine(Root, "Shaders"), warp);
            if (secondGpu.Width != secondView.Width || secondGpu.Height != secondView.Height) secondGpu.Resize(secondView.Width, secondView.Height);
            bool sceneView = previewGame;
            secondGpu.ShowGrid = sceneView && gridVisible; secondGpu.GridScale = gridStep;
            secondGpu.GridXY = sceneView ? FlatView : null;
            secondGpu.LayerMaskOverride = sceneView ? editLayers : null;
            secondGpu.Lighting = !sceneView || sceneLight; secondGpu.ShowSky = !sceneView || sceneSky;
            secondGpu.ShowEffects = !sceneView || sceneEffects; secondGpu.SelectedId = sceneView ? selected : null;
            secondGpu.Selection = sceneView && selection.Count > 1 ? selection : null;
            secondGpu.Hidden.Clear(); if (sceneView) secondGpu.Hidden.UnionWith(hiddenObjects);
            Bitmap? overlay = null;
            if (!sceneView && !hideUI)
                overlay = game == null ? secondHud.Preview(secondView.Size, project, HudPreview()) : secondHud.Draw(secondView.Size, project, game, paused);
            SetBodyMotion(secondGpu);
            secondGpu.Render(project, target, time, overlay, sceneView ? lens : null, sceneView ? null : game?.State.S("hiddenId"));
        }
        catch (Exception ex)
        {
            if (Automated) throw;
            Split(PaneSplit.Single); Log("Vista secundária   " + ex.Message, true);
        }
    }
    void SplitMenu() => MenuAt([
        ("Somente uma vista",()=>Split(PaneSplit.Single)),("Lado a lado",()=>Split(PaneSplit.Columns)),
        ("Uma acima da outra",()=>Split(PaneSplit.Rows)),("Trocar as vistas",()=>ViewTab(!previewGame))
    ]);
    void ApplyLayout(int index)
    {
        ResetLayout();
        ApplyDockGeometry(StandardLayouts().ElementAt(index).Data);
        if (index == 4) ShowProfiler();
        if (index == 5) ShowFolder("materials");
        LayoutEditor(); space.Invalidate(true);
    }
}
