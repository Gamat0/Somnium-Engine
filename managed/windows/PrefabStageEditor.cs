// SPDX-License-Identifier: MIT
using System.Numerics;
using Timer = System.Windows.Forms.Timer;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenPrefabStage(string id)
    {
        if (busy || game != null) return;
        var source = project.Item("prefabs", id);
        if (source == null) { Log("O prefab escolhido não está no projeto.", true); return; }
        bool resume = timer.Enabled;
        timer.Stop();
        try
        {
            var plan = new PrefabOperations(project, scene.S("id"), ScriptFieldKind);
            var stage = new PrefabStageModel(plan, id, Catalog, ScriptFields);
            using var window = new PrefabStageEditor(stage, warp, types: scriptTypes, native: cachedAnalysis?.NativeMethods);
            if (window.ShowDialog(this) != DialogResult.OK || window.Result is not { } result) return;
            int index = project.A("prefabs").IndexOf(source);
            if (index < 0 || !JsonNode.DeepEquals(source, plan.Project.Item("prefabs", id)))
                throw new InvalidDataException("A definição original mudou enquanto o prefab estava aberto. Confira o arquivo antes de editar novamente.");
            // As instâncias das cenas conservam sua posição e suas alterações.
            Change(() => project.A("prefabs")[index] = result);
            Log("Prefab " + stage.Title + " aplicado. Use Atualizar todas as instâncias para propagar as alterações.");
        }
        catch (Exception error) { Failure(error); }
        finally
        {
            if (resume && !IsDisposed) timer.Start();
            needsFrame = true;
        }
    }
}

internal sealed partial class PrefabStageEditor : Form
{
    static readonly Color Main = Hex("#383838"), Bar = Hex("#292929"), Field = Hex("#222222"), Letters = Hex("#dedede"),
        Quiet = Hex("#bfbfbf"), SelectBlue = Hex("#2c5d87"), Alert = Hex("#ffb28e"), PaleBlue = Hex("#90caff");
    readonly Surface top = new() { BackColor = Bar }, left = new() { BackColor = Main }, right = new() { BackColor = Main, AutoScroll = true },
        center = new() { BackColor = Bar }, tabs = new() { BackColor = Main }, viewportFooter = new() { BackColor = Bar },
        footer = new() { BackColor = Main };
    readonly DirectView view = new();
    readonly TreeView hierarchy = new()
    {
        BorderStyle = BorderStyle.None,
        BackColor = Hex("#323232"),
        ForeColor = Letters,
        Font = Face(12.5f),
        ItemHeight = 23,
        Indent = 15,
        ShowLines = false,
        FullRowSelect = true,
        HideSelection = false,
        ShowNodeToolTips = true,
        AllowDrop = true,
        AccessibleName = "Hierarquia do prefab",
        DrawMode = TreeViewDrawMode.OwnerDrawAll
    };
    readonly Dictionary<string, TreeNode> rows = [];
    readonly TextBox search;
    readonly ImageList icons = new() { ImageSize = new Size(16, 16), ColorDepth = ColorDepth.Depth32Bit };
    readonly Label crumb, status, stats, selectionName, info;
    readonly Button cancel, apply, undo, redo, child, copy, remove, earlier, later, flat, grid, lit, hudToggle;
    readonly Button[] tools, pages;
    readonly CheckBox preserve, snap;
    readonly Timer timer = new() { Interval = 32 };
    readonly bool warp;
    readonly string? runtimeDir;
    bool syncing, closing, busy, dirty = true;
    string? error, warning, renderError;
    CancellationTokenSource? validation;
    RuleEntry? clipboard;
    int page;
    public PrefabStageModel Stage { get; }
    public JsonObject? Result { get; private set; }

    public PrefabStageEditor(PrefabStageModel stage, bool warp, string? runtimeDir = null,
        IReadOnlyDictionary<string, JsonObject>? types = null, JsonObject? native = null)
    {
        Stage = stage;
        eventTypes = types ?? new Dictionary<string, JsonObject>();
        nativeEvents = native;
        this.warp = warp;
        this.runtimeDir = runtimeDir;
        Text = "Modo de prefab   /   " + stage.Title + "   —   Somnium";
        StartPosition = FormStartPosition.CenterParent;
        Font = Face(12.5f);
        BackColor = Hex("#141414");
        ForeColor = Letters;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false; KeyPreview = true;
        MinimumSize = new Size(1148, 660);
        ClientSize = new Size(1290, 756);
        Controls.AddRange([top, left, center, view, viewportFooter, tabs, right, footer]);
        AddIcons();
        top.Add(new PictureBox { Size = new Size(20, 20), Image = icons.Images[0], SizeMode = PictureBoxSizeMode.CenterImage }, 9, 8);
        crumb = top.Add(Caption("", 267, 26, PaleBlue, 13, true), 32, 5);
        top.Add(Caption("Modo isolado", 104, 26, Quiet, 12.5f), 301, 5);
        undo = ButtonAt(top, "Desfazer", 407, 6, 81, () => History(false));
        redo = ButtonAt(top, "Refazer", 491, 6, 81, () => History(true));
        info = top.Add(Caption("", 300, 24, Quiet, 12), 588, 6);
        cancel = ButtonAt(top, "Cancelar", 0, 6, 93, Cancel);
        CancelButton = cancel;
        apply = ButtonAt(top, "Aplicar prefab", 0, 6, 126, () => _ = ApplyAsync(), true);
        left.Add(Caption("Hierarquia", 129, 30, Letters, 12.5f, true), 10, 0);
        earlier = ButtonAt(left, "↑", 171, 4, 28, () => Run(() => Stage.MoveSibling(-1)));
        later = ButtonAt(left, "↓", 201, 4, 28, () => Run(() => Stage.MoveSibling(1)));
        Tips.SetToolTip(earlier, "Subir entre irmãos");
        Tips.SetToolTip(later, "Descer entre irmãos");
        left.Add(Caption("Buscar", 48, 22, Quiet, 12), 9, 34);
        search = left.Add(Input("", 172), 57, 34);
        search.PlaceholderText = "Filtrar nome ou tag";
        search.AccessibleName = "Filtrar objetos";
        search.BackColor = Field; search.ForeColor = Letters; search.Font = Face(12.5f);
        search.TextChanged += (_, _) => { if (!syncing) BuildHierarchy(); };
        hierarchy.ImageList = icons;
        hierarchy.DrawNode += DrawTreeNode;
        left.Controls.Add(hierarchy);
        child = ButtonAt(left, "+ Filho", 8, 0, 68, ShowAdd, true);
        copy = ButtonAt(left, "Duplicar", 79, 0, 77, () => Run(Stage.Duplicate));
        remove = ButtonAt(left, "Excluir", 159, 0, 71, () => Run(Stage.Remove));
        preserve = Flag(left, "Preservar mundo", 10, 0, 202, true);
        hierarchy.AfterSelect += (_, e) =>
        {
            if (!syncing && e.Node != null) Choose(e.Node.Name, false);
        };
        hierarchy.NodeMouseDoubleClick += (_, e) => { if (e.Node != null) { Choose(e.Node.Name, false); Frame(true); } };
        hierarchy.NodeMouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Right && e.Node != null)
            {
                hierarchy.SelectedNode = e.Node;
                Choose(e.Node.Name, false);
                List<(string, Action)> items = [("Enquadrar", () => Frame(true))];
                if (child.Enabled) items.Add(("Adicionar filho", ShowAdd));
                if (copy.Enabled) items.Add(("Duplicar ramificação", copy.PerformClick));
                if (remove.Enabled) items.Add(("Excluir ramificação", remove.PerformClick));
                Popup(hierarchy, e.Location, items);
            }
        };
        hierarchy.ItemDrag += (_, e) =>
        {
            if (e.Item is TreeNode node && node.Name != Stage.RootId)
            {
                hierarchy.SelectedNode = node;
                Choose(node.Name, false);
                hierarchy.DoDragDrop(node, DragDropEffects.Move);
            }
        };
        hierarchy.DragOver += (_, e) =>
        {
            var target = hierarchy.GetNodeAt(hierarchy.PointToClient(new Point(e.X, e.Y)));
            e.Effect = e.Data?.GetData(typeof(TreeNode)) is TreeNode n && n.TreeView == hierarchy && target != null && n != target
                ? DragDropEffects.Move : DragDropEffects.None;
        };
        hierarchy.DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(typeof(TreeNode)) is not TreeNode n || n.TreeView != hierarchy) return;
            if (hierarchy.GetNodeAt(hierarchy.PointToClient(new Point(e.X, e.Y))) is not { } target) return;
            Choose(n.Name, false);
            Run(() => Stage.Reparent(target.Name, preserve.Checked));
        };
        Tips.SetToolTip(preserve, "Ao trocar o pai, mantenha posição, rotação e escala no mundo. Desmarque para preservar os valores locais.");
        tools = [ButtonAt(center,"Mover",6,4,61,()=>Tool(0)),ButtonAt(center,"Girar",69,4,58,()=>Tool(1)),
            ButtonAt(center,"Escala",129,4,62,()=>Tool(2))];
        snap = Flag(center, "Ajuste", 199, 5, 68, false);
        Tips.SetToolTip(snap, "Encaixar a cada 0,25 unidade, 15 graus ou 0,1 de escala. Ctrl também ativa o ajuste.");
        flat = ButtonAt(center, "2D", 266, 4, 40, SwitchProjection);
        grid = ButtonAt(center, "Grade", 308, 4, 58, () => { gridOn = !gridOn; Buttons(); dirty = true; });
        lit = ButtonAt(center, "Luz", 368, 4, 45, () => { lightOn = !lightOn; Buttons(); dirty = true; });
        hudToggle = ButtonAt(center, "UI", 415, 4, 40, () => { showHud = !showHud; Buttons(); dirty = true; });
        Tips.SetToolTip(hudToggle, "Mostrar a interface do prefab na prévia");
        ButtonAt(center, "Enquadrar", 458, 4, 86, () => Frame(false));
        stats = viewportFooter.Add(Caption("", 300, 26, Quiet, 12), 8, 0);
        pages = [ButtonAt(tabs,"Objeto",8,4,103,()=>SetPage(0)),
            ButtonAt(tabs,"Aparência",113,4,106,()=>SetPage(1)),
            ButtonAt(tabs,"Ações",221,4,105,()=>SetPage(2))];
        selectionName = tabs.Add(Caption("", 312, 28, PaleBlue, 13, true), 11, 33);
        status = footer.Add(Caption("", 800, 28, Quiet, 12.5f), 11, 2);
        SizeChanged += (_, _) => Arrange();
        KeyDown += Shortcuts;
        WireViewport();
        Arrange();
        flatView = Stage.Scene.S("mode") == "2D";
        RefreshEditor();
        Frame(false);
        Shown += (_, _) => StartViewport();
        timer.Tick += (_, _) => { if ((dirty || (animateAssets && ContainsFocus)) && !closing && !busy) Render(); };
    }
    static Button ButtonAt(Control host, string text, int x, int y, int w, Action click, bool active = false)
    {
        var b = host.Add(Btn(text, w, click), x, y);
        b.TabStop = true; b.Height = 24; b.Font = Face(12.5f);
        b.ForeColor = Color.WhiteSmoke;
        PaintButton(b, active);
        return b;
    }
    static void PaintButton(Button b, bool active)
    {
        b.BackColor = active ? SelectBlue : Hex("#505050");
        b.FlatAppearance.MouseOverBackColor = active ? Hex("#447aa4") : Hex("#666666");
    }
    static CheckBox Flag(Control host, string label, int x, int y, int width, bool state) =>
        host.Add(new CheckBox
        {
            Text = label,
            Font = Face(12.5f),
            FlatStyle = FlatStyle.Flat,
            ForeColor = Letters,
            Size = new Size(width, 22),
            Checked = state
        }, x, y);
    static void Popup(Control host, Point local, IEnumerable<(string Name, Action Task)> entries)
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false, BackColor = Bar, ForeColor = Letters, Font = Face(12.5f) };
        menu.Closed += (_, _) => menu.Dispose();
        foreach (var (name, action) in entries) menu.Items.Add(name, null, (_, _) => action());
        menu.Show(host, local);
    }
    void Arrange()
    {
        if (WindowState == FormWindowState.Minimized) return;
        int w = ClientSize.Width, h = ClientSize.Height;
        top.SetBounds(0, 0, w, 36); cancel.Left = w - 234; apply.Left = w - 137; info.Width = w - 834;
        left.SetBounds(0, 38, 238, h - 72);
        hierarchy.SetBounds(0, 63, 238, left.Height - 125);
        child.Top = copy.Top = remove.Top = left.Height - 56;
        preserve.Top = left.Height - 28;
        center.SetBounds(240, 38, w - 580, 32);
        view.SetBounds(240, 72, w - 580, h - 135);
        viewportFooter.SetBounds(240, h - 61, w - 580, 27);
        stats.Width = viewportFooter.Width - 14;
        tabs.SetBounds(w - 338, 38, 338, 62);
        right.SetBounds(w - 338, 100, 338, h - 134);
        footer.SetBounds(0, h - 32, w, 32); status.Width = w - 24;
        cameraDirty = dirty = true;
    }
    void AddIcons()
    {
        foreach (string color in new[] { "#81bfff", "#b9c5d2", "#e6be79", "#7db997", "#969696" })
        {
            using var icon = new Bitmap(16, 16, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(icon);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var tint = Hex(color);
            using var line = new Pen(tint, 1.25f);
            using var topSide = new SolidBrush(Color.FromArgb(190, tint));
            using var edge = new SolidBrush(Color.FromArgb(88, tint));
            g.FillPolygon(topSide, [new PointF(1.6f, 4.5f), new PointF(8, 1), new PointF(14.4f, 4.5f), new PointF(8, 8)]);
            g.FillPolygon(edge, [new PointF(1.6f, 4.5f), new PointF(8, 8), new PointF(8, 15), new PointF(1.6f, 11.5f)]);
            g.DrawPolygon(line, [new PointF(1.6f, 4.5f), new PointF(8, 1), new PointF(14.4f, 4.5f), new PointF(14.4f, 11.5f), new PointF(8, 15), new PointF(1.6f, 11.5f)]);
            g.DrawLines(line, [new PointF(1.6f, 4.5f), new PointF(8, 8), new PointF(14.4f, 4.5f)]);
            g.DrawLine(line, 8, 8, 8, 15);
            icons.Images.Add((Bitmap)icon.Clone());
        }
    }
    void ShowAdd()
    {
        List<(string, Action)> items = [("Objeto vazio", () => Run(() => Stage.Add("")))];
        foreach (var (shape, title) in PrefabStageModel.Shapes)
            if (shape != "model" || Stage.Project.Objects("assets").Any(a => a.S("kind") == "model"))
                items.Add((title, () => Run(() => Stage.Add(shape))));
        Popup(child, new Point(0, child.Height), items);
    }
    void DrawTreeNode(object? sender, DrawTreeNodeEventArgs e)
    {
        if (closing || e.Node is not { } node || e.Bounds.Height <= 0) return;
        bool chosen = node.Name == Stage.Selected;
        var g = e.Graphics;
        var rect = node.Bounds;
        int x = rect.Left, mid = rect.Top + rect.Height / 2;
        using var bg = new SolidBrush(chosen ? SelectBlue : hierarchy.BackColor);
        g.FillRectangle(bg, 0, rect.Top, hierarchy.ClientSize.Width, rect.Height);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (node.Nodes.Count > 0)
        {
            int anchor = x - 27;
            PointF[] triangle = node.IsExpanded
                ? [new(anchor - 4, mid - 2), new(anchor + 4, mid - 2), new(anchor, mid + 3)]
                : [new(anchor - 2, mid - 4), new(anchor + 3, mid), new(anchor - 2, mid + 4)];
            g.FillPolygon(Brushes.LightGray, triangle);
        }
        if (node.ImageIndex >= 0 && node.ImageIndex < icons.Images.Count) icons.Draw(g, x - 18, mid - 8, node.ImageIndex);
        PaintText(g, node.Text, new Rectangle(x, rect.Top, Math.Max(1, hierarchy.ClientSize.Width - x - 4), rect.Height),
            12.5f, chosen ? Color.White : node.ForeColor);
    }
    void BuildHierarchy()
    {
        bool was = syncing; syncing = true;
        var expanded = rows.Values.Where(n => n.IsExpanded).Select(n => n.Name).ToHashSet();
        bool first = rows.Count == 0;
        hierarchy.BeginUpdate();
        try
        {
            rows.Clear();
            hierarchy.Nodes.Clear();
            var children = Stage.Nodes.ToLookup(n => n.S("parent"));
            var query = search.Text.Trim();
            TreeNode? Build(JsonObject item, bool parentActive)
            {
                string id = item.S("id"), title = item.S("name");
                bool active = parentActive && item.B("active");
                var descendants = children[id].Select(n => Build(n, active)).OfType<TreeNode>().ToArray();
                if (query != "" && descendants.Length == 0 && !title.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                    && !item.S("tag").Contains(query, StringComparison.CurrentCultureIgnoreCase)) return null;
                var row = new TreeNode(title + (item.B("locked") ? "   •   bloqueado" : ""))
                {
                    Name = id,
                    ForeColor = !active ? Hex("#999999") : id == Stage.RootId ? PaleBlue : Letters,
                    ToolTipText = title + "   ·   " + (item.S("tag") == "" ? "Sem tag" : item.S("tag"))
                };
                row.ImageIndex = row.SelectedImageIndex = !active ? 4 : id == Stage.RootId ? 0 : item["light"] != null ? 2 : item["logic"] != null ? 3 : 1;
                row.Nodes.AddRange(descendants);
                rows[id] = row;
                return row;
            }
            var root = Build(Stage.Find(Stage.RootId), true);
            if (root != null)
            {
                hierarchy.Nodes.Add(root);
                if (query != "" || (first && rows.Count <= 80)) root.ExpandAll();
                else
                {
                    root.Expand();
                    foreach (var id in expanded) if (rows.TryGetValue(id, out var node)) node.Expand();
                }
                if (rows.TryGetValue(Stage.Selected, out var current))
                {
                    hierarchy.SelectedNode = current;
                    current.EnsureVisible();
                }
            }
        }
        finally { hierarchy.EndUpdate(); syncing = was; }
    }
    void Buttons()
    {
        if (closing) return;
        var current = Stage.Current;
        crumb.Text = "Prefabs   /   " + Stage.Title + (Stage.Modified ? "   *" : "");
        selectionName.Text = current.S("name") + (Stage.IsRoot ? "   /   Raiz" : "");
        int count = Stage.InstanceCount;
        info.Text = count == 0 ? "Sem instâncias nas cenas" : $"{count} {(count == 1 ? "instância preservada" : "instâncias preservadas")}";
        info.ForeColor = Quiet;
        undo.Enabled = !busy && Stage.CanUndo; redo.Enabled = !busy && Stage.CanRedo;
        apply.Enabled = !busy && Stage.Modified;
        apply.Text = busy ? "Validando…" : "Aplicar prefab";
        child.Enabled = !busy && !current.B("locked");
        copy.Enabled = !busy && !Stage.IsRoot;
        remove.Enabled = copy.Enabled && !current.B("locked");
        int index = Stage.SiblingIndex(out int siblings);
        earlier.Enabled = !busy && !current.B("locked") && index > 0;
        later.Enabled = !busy && !current.B("locked") && index < siblings - 1;
        left.Enabled = right.Enabled = tabs.Enabled = center.Enabled = view.Enabled = !busy;
        for (int i = 0; i < tools.Length; i++) PaintButton(tools[i], i == tool);
        for (int i = 0; i < pages.Length; i++) PaintButton(pages[i], i == page);
        PaintButton(flat, flatView); PaintButton(lit, lightOn); PaintButton(grid, gridOn); PaintButton(hudToggle, showHud);
        Message();
    }
    void Message()
    {
        var reason = error ?? renderError ?? warning;
        status.Text = reason ?? (busy ? "Conferindo a cópia no validador da Somnium…" :
            "Aplicar altera apenas o prefab. As cenas atuais conservam suas instâncias até você usar Atualizar todas as instâncias.");
        status.ForeColor = reason == null ? Quiet : Alert;
        Tips.SetToolTip(status, status.Text);
    }
    void RefreshEditor(bool rebuild = true, bool rebuildTree = true, bool preserveScroll = false)
    {
        syncing = true;
        try
        {
            renderCopy = null;
            if (rebuildTree) BuildHierarchy();
            if (rebuild) BuildInspector(preserveScroll);
            Buttons();
            dirty = true;
        }
        finally { syncing = false; }
    }
    void Choose(string id, bool syncTree = true)
    {
        if (syncing || busy || Stage.Selected == id) return;
        CancelGesture();
        error = null;
        Stage.Select(id);
        if (syncTree) search.Clear();
        RefreshEditor(true, syncTree);
    }
    void Run(Action action, bool rebuild = true, bool rebuildTree = true, bool scroll = false)
    {
        if (syncing || busy || closing) return;
        error = null;
        try
        {
            var before = Stage.Selected;
            action();
            if (before != Stage.Selected) search.Clear();
            RefreshEditor(rebuild, rebuildTree, scroll);
        }
        catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or ArgumentException or OverflowException)
        {
            error = ex.Message;
            RefreshEditor(true, true, true);
        }
    }
    void SetPage(int value)
    {
        Stage.EndEdit();
        page = value;
        RefreshEditor(true, false);
    }
    void History(bool forward)
    {
        CancelGesture();
        Run(() => Stage.History(forward));
    }
    void Cancel()
    {
        if (gesture != Gesture.None) { CancelGesture(); return; }
        validation?.Cancel();
        DialogResult = DialogResult.Cancel;
    }
    async Task ApplyAsync()
    {
        if (busy || closing || !Stage.Modified) return;
        CancelGesture();
        error = null; busy = true; Buttons();
        validation = new CancellationTokenSource();
        try
        {
            var result = await Stage.ValidateAsync(runtimeDir, validation.Token);
            if (!closing && !validation.IsCancellationRequested)
            {
                Result = result;
                DialogResult = DialogResult.OK;
            }
        }
        catch (Exception ex) { if (!closing && !validation.IsCancellationRequested) error = ex.Message; }
        finally
        {
            validation.Dispose();
            validation = null;
            busy = false;
            if (!closing) Buttons();
        }
    }
    void Shortcuts(object? sender, KeyEventArgs e)
    {
        if (busy || closing) return;
        if (e.KeyCode == Keys.Escape && gesture != Gesture.None) CancelGesture();
        else if (e.Control && e.KeyCode == Keys.S) { view.Focus(); _ = ApplyAsync(); }
        else if (e.Control && e.KeyCode == Keys.Z) History(false);
        else if (e.Control && e.KeyCode == Keys.Y) History(true);
        else if (e.Control && e.KeyCode == Keys.F) search.Focus();
        else if (ActiveControl is TextBox or ComboBox or NumericUpDown) return;
        else if (e.Control && e.KeyCode == Keys.D && copy.Enabled) copy.PerformClick();
        else if (e.KeyCode == Keys.Delete && remove.Enabled) remove.PerformClick();
        else if (e.KeyCode == Keys.F) Frame(true);
        else if (e.KeyCode == Keys.Home) Frame(false);
        else if (e.KeyCode == Keys.W) Tool(0);
        else if (e.KeyCode == Keys.E) Tool(1);
        else if (e.KeyCode == Keys.R) Tool(2);
        else if (e.KeyCode == Keys.Insert && child.Enabled) ShowAdd();
        else return;
        e.SuppressKeyPress = true;
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing && !closing)
        {
            closing = true;
            timer.Dispose();
            validation?.Cancel();
            renderer?.Dispose(); renderer = null;
            foreach (var image in overlays) image?.Dispose();
            hud.Dispose();
            hierarchy.DrawNode -= DrawTreeNode;
            hierarchy.ImageList = null;
            foreach (var picture in top.Controls.OfType<PictureBox>()) picture.Image?.Dispose();
            icons.Dispose();
        }
        base.Dispose(disposing);
    }
}

