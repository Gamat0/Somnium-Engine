// SPDX-License-Identifier: MIT
using Timer = System.Windows.Forms.Timer;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void ReloadHlsl()
    {
        if (!CanEdit || gpu == null) return;
        gpu.ReloadShaders(); previewRenderer?.ReloadShaders(); secondGpu?.ReloadShaders(); ReleaseCamera(false); previewKey = ""; needsFrame = true;
        Log("Scene.hlsl recompilado pelo Direct3D 12.");
    }
    void OpenGraph()
    {
        if (!CanEdit) return;
        var mat = CurrentMaterial ?? project.Item("materials", (ActiveEntity?["mesh"]).S("material"));
        if (mat == null)
        {
            var entries = project.Objects("materials").Select(m => (m.S("name"), (Action)(() => { ChooseMaterial(m.S("id")); OpenGraph(); })));
            MenuAt(entries.Prepend(("Criar material…", () => { NewMaterial(); if (CurrentMaterial != null) OpenGraph(); })));
            return;
        }
        using var editor = new GraphEditor(project, mat, warp);
        if (editor.ShowDialog(this) != DialogResult.OK) return;
        if (editor.ClearGraph) ClearGraph(mat);
        else
        {
            gpu?.CompileMaterial(editor.Model.Data);
            SetSurface(mat, "graph", editor.Model.Data.DeepClone());
        }
        ChooseMaterial(mat.S("id"));
    }
    void ClearGraph(JsonObject mat)
    {
        if (mat["graph"] == null) return;
        Change(() =>
        {
            mat.Remove("graph");
            foreach (var mesh in LinkedMeshes(mat.S("id"))) mesh.Remove("graph");
        });
    }
}

internal sealed partial class GraphEditor : Form
{
    public GraphModel Model { get; }
    public bool ClearGraph { get; private set; }
    readonly DockSurface toolbar = new(), canvas = new(), properties = new(), notice = new();
    readonly DirectView preview = new();
    readonly TextBox hlsl = new()
    {
        ReadOnly = true,
        Multiline = true,
        BackColor = Chrome.Field,
        ForeColor = Hex("#A5D7BE"),
        BorderStyle = BorderStyle.None,
        Font = Face(12, false, "Consolas"),
        ScrollBars = ScrollBars.Both,
        WordWrap = false,
        AccessibleName = "HLSL gerado"
    };
    readonly Timer timer = new() { Interval = 42 };
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly JsonObject scene, project, mesh;
    readonly bool warp;
    SceneRenderer? renderer;
    int inspectorWidth = 334;
    string status = "", shape = "sphere";
    bool animated, valid, draggingPreview, animate = true;
    int yaw = -25, pitch = 11;
    Point beginPreview;
    public GraphEditor(JsonObject source, JsonObject material, bool software)
    {
        project = source; warp = software;
        Model = new GraphModel(material["graph"] as JsonObject);
        mesh = material.DeepClone().AsObject();
        mesh["shape"] = shape; mesh["cast"] = false;
        var camera = new JsonObject
        {
            ["id"] = "eye",
            ["position"] = new JsonArray(0, 0, 3),
            ["camera"] = new JsonObject { ["projection"] = "orthographic", ["size"] = 1.32 }
        };
        var ball = new JsonObject { ["id"] = "preview", ["mesh"] = mesh };
        var light = new JsonObject
        {
            ["id"] = "sun",
            ["position"] = new JsonArray(-2, 2.5, 2),
            ["light"] = new JsonObject { ["type"] = "sun", ["power"] = 3.3, ["color"] = "#fff6ee" }
        };
        scene = new JsonObject
        {
            ["camera"] = "eye",
            ["mode"] = "3D",
            ["background"] = "#414141",
            ["power"] = .72,
            ["ambient"] = "#c9dfed",
            ["entities"] = new JsonArray(camera, ball, light)
        };
        AutoScaleMode = AutoScaleMode.None; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent; KeyPreview = true;
        Text = "Grafo de material   /   " + material.S("name") + "   •   Somnium";
        BackColor = Chrome.Black; ForeColor = Chrome.Text; Font = Face(13);
        MinimumSize = new Size(968, 650); ClientSize = new Size(1182, 720);
        Controls.AddRange([toolbar, canvas, properties, preview, hlsl, notice]);
        toolbar.Render = PaintToolbar; canvas.Render = PaintNetwork; properties.Render = PaintProperties; notice.Render = PaintNotice;
        foreach (var panel in new[] { toolbar, canvas, properties, notice }) panel.Report = Report;
        canvas.Wheel = (delta, p) => ZoomAt(p, delta < 0 ? 1.1f : 1 / 1.1f);
        preview.MouseDown += (_, e) => { beginPreview = e.Location; draggingPreview = true; preview.Capture = true; };
        preview.MouseMove += (_, e) =>
        {
            if (!draggingPreview) return;
            yaw += e.X - beginPreview.X; pitch -= e.Y - beginPreview.Y; beginPreview = e.Location; DrawPreview();
        };
        preview.MouseUp += (_, _) => { draggingPreview = false; preview.Capture = false; };
        preview.MouseCaptureChanged += (_, _) => { if (!preview.Capture) draggingPreview = false; };
        preview.Paint += (_, _) => { if (renderer != null) DrawPreview(); };
        timer.Tick += (_, _) => { if (animate && animated && valid && WindowState != FormWindowState.Minimized) DrawPreview(); };
        Resize += (_, _) => Adjust(); Adjust();
        Load += (_, _) => { Compile(); FrameAll(); timer.Start(); };
        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.Z) Back(false);
            else if (e.Control && e.KeyCode == Keys.Y) Back(true);
            else if (e.Control && e.KeyCode == Keys.S && valid) DialogResult = DialogResult.OK;
            else if (e.KeyCode == Keys.Delete) canvas.Guard(() => Mutate(Model.Remove));
            else if (e.KeyCode == Keys.F) FrameAll();
            else if (e.KeyCode == Keys.Space) AddMenu();
            else if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel;
            else return;
            e.SuppressKeyPress = true;
        };
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { timer.Dispose(); renderer?.Dispose(); renderer = null; }
        base.Dispose(disposing);
    }
    void Adjust()
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        int split = w - inspectorWidth, ph = Math.Min(255, (int)(h * .345));
        toolbar.SetBounds(0, 0, w, 32); canvas.SetBounds(0, 34, split - 2, h - 60);
        notice.SetBounds(0, h - 24, w, 24); preview.SetBounds(split, 34, inspectorWidth, ph);
        properties.SetBounds(split, ph + 36, inspectorWidth, 229);
        hlsl.SetBounds(split + 5, ph + 266, inspectorWidth - 10, Math.Max(24, h - ph - 295));
        if (renderer != null) DrawPreview();
    }
    void Report(Exception error) { status = error.Message; notice.Invalidate(); }
    void Compile()
    {
        valid = false;
        try
        {
            if (renderer != null && renderer.ProgramCount >= 56) renderer.ClearResources();
            renderer ??= new SceneRenderer(preview.Handle, preview.Width, preview.Height, Path.Combine(Root, "Shaders"), warp);
            var code = renderer.CompileMaterial(Model.Data);
            hlsl.Text = ("// Scene.hlsl  ·  surfaceColor\n" + code + "\n    return albedo;").ReplaceLineEndings();
            mesh["graph"] = Model.Data.DeepClone();
            animated = Model.Nodes.Any(n => n.S("op") == "time");
            valid = true; status = $"HLSL compilado   •   {Model.Nodes.Count()} nós   •   {renderer.Adapter}";
            DrawPreview();
        }
        catch (Exception ex) { Report(ex); }
        Invalidate(true);
    }
    public void DrawPreview()
    {
        if (renderer == null || !valid || preview.Width < 1 || preview.Height < 1) return;
        try
        {
            if (renderer.Width != preview.Width || renderer.Height != preview.Height) renderer.Resize(preview.Width, preview.Height);
            mesh["shape"] = shape;
            scene.Item("entities", "preview")!["rotation"] = new JsonArray(pitch, yaw, 0);
            scene.Item("entities", "eye")!["camera"]!["size"] = shape == "box" ? 1.65 : 1.2;
            renderer.Render(project, scene, clock.Elapsed.TotalSeconds);
        }
        catch (Exception ex) { valid = false; Report(ex); toolbar.Invalidate(); }
    }
    internal Bitmap CaptureEditor()
    {
        if (!valid || renderer == null || hlsl.Text.Length < 32) throw new InvalidDataException("Prévia sem programa válido. " + status);
        var shot = new Bitmap(ClientSize.Width, ClientSize.Height);
        DrawToBitmap(shot, ClientRectangle);
        if (renderer != null) { using var pic = renderer.Capture(); using var g = Graphics.FromImage(shot); g.DrawImageUnscaled(pic, preview.Location); }
        return shot;
    }
    void Select(string key) { Model.Active = key; canvas.Invalidate(); properties.Invalidate(); toolbar.Invalidate(); }
    void Mutate(Action run) { run(); Compile(); }
    void Back(bool next) => Mutate(() => Model.Undo(next));
    void OptionsMenu(IEnumerable<(string, Action)> entries)
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false, Font = Face(13), BackColor = Chrome.Head, ForeColor = Chrome.Light };
        foreach (var (title, act) in entries)
        {
            var item = new ToolStripMenuItem(title); item.Click += (_, _) => canvas.Guard(act); menu.Items.Add(item);
        }
        menu.Closed += (_, _) => { if (!IsDisposed) BeginInvoke(menu.Dispose); };
        menu.Show(Cursor.Position);
    }
    void AddMenu(Point? point = null)
    {
        var pos = point ?? new Point(canvas.Width / 2 - 70, Math.Max(42, canvas.Height / 2 - 30));
        var local = Local(pos);
        OptionsMenu(MaterialProgram.Ops.Select(entry => (entry.label, (Action)(() =>
        {
            var at = local;
            if (!point.HasValue && Model.Selected is JsonObject n)
            {
                at = new((int)n.N("x") + (entry.inputs == 0 ? 0 : 197), (int)n.N("y") + (entry.inputs == 0 ? 146 : 27));
                while (Model.Nodes.Any(other => Math.Abs(other.N("x") - at.X) < 140 && Math.Abs(other.N("y") - at.Y) < 93)) at.Y += 125;
            }
            Mutate(() => Model.Insert(entry.key, at.X, at.Y)); FrameAll();
        }))));
    }
    void Presets()
    {
        var list = new[]{("Entrada original","base"),("Xadrez","checker"),("Faixas de cor","stripes"),
            ("Pulso no tempo","pulse"),("Gradiente vertical","gradient"),("Monocromático","gray"),("Normais","normal")};
        OptionsMenu(list.Select(i => (i.Item1, (Action)(() => { Mutate(() => Model.Load(i.Item2)); FrameAll(); }))));
    }
    void SaveCode()
    {
        using var file = new SaveFileDialog { Filter = "Shader HLSL|*.hlsl", FileName = "Material.hlsl" };
        if (file.ShowDialog(this) != DialogResult.OK) return;
        var template = File.ReadAllText(Path.Combine(Root, "Shaders", "Scene.hlsl"));
        File.WriteAllText(file.FileName, template.Replace("/*SOMNIUM_SURFACE*/", MaterialProgram.Generate(Model.Data)));
        status = "Shader HLSL completo exportado."; notice.Invalidate();
    }
    void PaintToolbar(Sheet s)
    {
        s.Fill(s.Bounds, Chrome.Head);
        s.Button("Criar nó", new(6, 4, 94, 24), "Criar nó   Espaço", () => AddMenu(), false, "plus", true);
        s.Button("Exemplos", new(105, 4, 97, 24), "Exemplos de redes", Presets, drop: true);
        s.IconButton("undo", new(214, 4, 27, 24), "Desfazer", Model.HasUndo ? () => Back(false) : null);
        s.IconButton("redo", new(243, 4, 27, 24), "Refazer", Model.HasRedo ? () => Back(true) : null);
        s.IconButton("target", new(280, 4, 30, 24), "Enquadrar todos   F", FrameAll);
        s.Button("Usar como saída", new(320, 4, 130, 24), "Cor final", () => Mutate(Model.SetOutput), Model.Output == Model.Active, "link");
        s.IconButton("remove", new(454, 4, 28, 24), "Excluir nó   Del", () => Mutate(Model.Remove));
        s.Button("Exportar HLSL", new(494, 4, 131, 24), "Exportar o programa completo", valid ? SaveCode : null, false, "export");
        s.Button("Remover grafo", new(s.W - 313, 4, 112, 24), "Voltar ao shader padrão", () => { ClearGraph = true; DialogResult = DialogResult.OK; });
        s.Button("Cancelar", new(s.W - 193, 4, 88, 24), "Cancelar", () => DialogResult = DialogResult.Cancel);
        s.Button("Aplicar", new(s.W - 99, 4, 93, 24), "Aplicar material   Ctrl + S", valid ? () => DialogResult = DialogResult.OK : null, valid, "check");
    }
    void PaintNotice(Sheet s)
    {
        s.Fill(s.Bounds, Chrome.Field); s.Icon(valid ? "check" : "error", 6, 4);
        s.Label(status, new(27, 0, s.W - 70, 23), valid ? Chrome.Text : Chrome.Error);
        s.Label($"{zoom * 100:0}%", new(s.W - 56, 1, 50, 22), Chrome.Quiet, 11.5f, false, 2);
    }
    void PaintProperties(Sheet s)
    {
        s.Fill(s.Bounds, Chrome.Body);
        s.Fill(new(0, 0, s.W, 27), Chrome.Head);
        s.Icon("material", 6, 5); s.Label("Prévia", new(27, 1, 92, 25), Chrome.Light, 13, true);
        s.Button(shape == "sphere" ? "Esfera" : shape == "box" ? "Cubo" : "Anel", new(s.W - 142, 3, 95, 21), "Forma", () =>
            OptionsMenu([("Esfera", () => Shape("sphere")), ("Cubo", () => Shape("box")), ("Anel", () => Shape("torus"))]), drop: true);
        void Shape(string next) { shape = next; properties.Invalidate(); DrawPreview(); }
        s.IconButton(animate ? "pause" : "play", new(s.W - 37, 3, 32, 21), "Animação da prévia", animated ? () =>
        {
            animate = !animate; if (animate) clock.Start(); else clock.Stop(); properties.Invalidate();
        }
        : null);
        if (Model.Selected is JsonObject selected)
        {
            var op = selected.S("op"); var def = MaterialProgram.Info(op);
            s.Label(def.label, new(12, 34, s.W - 24, 24), Chrome.Light, 14, true);
            int y = 62;
            for (int i = 0; i < def.inputs; i++)
            {
                string slot = i == 0 ? "a" : "b";
                var src = Model.Find(selected.S(slot));
                string input = op == "step" ? (i == 0 ? "Limiar" : "Valor") : "Entrada " + slot.ToUpperInvariant();
                s.Label(input, new(12, y, 100, 21));
                string title = src == null ? "Conectar…" : NodeName(src);
                s.Button(title, new(115, y, s.W - 130, 21), "Conectar entrada", () => InputMenu(selected, slot), false, "link", true); y += 26;
            }
            if (op == "color")
            {
                s.Label("Cor", new(12, y, 90, 20)); var r = new Rectangle(115, y, s.W - 130, 21);
                s.Fill(r, Hex(selected.S("color", "#ffffff")), 2); s.Area(r, "Escolher cor", EditColor);
            }
            else if (UsesValue(op))
            {
                string label = op switch { "number" => "Valor", "mix" => "Mistura", "threshold" => "Limiar", "time" => "Velocidade", "power" => "Expoente", _ => "Frequência" };
                s.Label(label, new(12, y, 104, 20)); s.Button(selected.N("value", 1).ToString("0.####"), new(115, y, s.W - 130, 21), "Editar número", EditNumber);
            }
        }
        s.Label("Arraste os nós e ligue os conectores circulares.", new(11, 154, s.W - 18, 20), Chrome.Quiet, 12);
        s.Label("Use a roda para ampliar e F para enquadrar.", new(11, 174, s.W - 18, 20), Chrome.Quiet, 12);
        s.Fill(new(0, 202, s.W, 26), Chrome.Head); s.Icon("material", 6, 206);
        s.Label("HLSL gerado", new(27, 203, 176, 23), Chrome.Light, 12.5f, true);
    }
    static bool UsesValue(string op) => op is "number" or "time" or "mix" or "sine" or "power" or "checker" or "bands" or "threshold";
    void EditColor()
    {
        using var dlg = new ColorDialog { Color = Hex(Model.Selected.S("color", "#ffffff")), FullOpen = true };
        if (dlg.ShowDialog(this) == DialogResult.OK) Mutate(() => Model.Edit("color", $"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}"));
    }
    void EditNumber()
    {
        string? text = Ask(this, "Valor", Model.Selected.N("value", 1).ToString(CultureInfo.InvariantCulture));
        if (text == null) return;
        if (!double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) || !double.IsFinite(v) || Math.Abs(v) > 10000)
            throw new InvalidDataException("Use um valor entre −10000 e 10000.");
        Mutate(() => Model.Edit("value", v));
    }
    void InputMenu(JsonObject node, string slot) => OptionsMenu(Model.Nodes.Where(n => n != node).Select(n =>
        (NodeName(n), (Action)(() => Mutate(() => Model.Connect(n.S("id"), node.S("id"), slot))))));
    string NodeName(JsonObject node) => (Model.Nodes.TakeWhile(n => !ReferenceEquals(n, node)).Count() + 1) + "   " + MaterialProgram.Info(node.S("op")).label;
}
