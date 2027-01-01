// SPDX-License-Identifier: MIT
using System.Numerics;
using Timer = System.Windows.Forms.Timer;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenEffects()
    {
        if (busy || game != null) return;
        bool resume = timer.Enabled;
        timer.Stop();
        try
        {
            using var window = new EffectsEditor(project, scene, Catalog, ActiveEntity, lens, warp);
            if (window.ShowDialog(this) != DialogResult.OK || !window.Modified) return;
            var applied = window.Session;
            Change(() =>
            {
                project = applied.Project;
                scene = applied.Scene;
                selected = applied.Selected;
            });
            Log("Ambiente, iluminação e efeitos atualizados.");
        }
        catch (Exception ex) { Failure(ex); }
        finally
        {
            if (resume && !IsDisposed) timer.Start();
            needsFrame = true;
        }
    }
}

internal sealed partial class EffectsEditor : Form
{
    enum Section { World, Light, Particles, Surface }
    readonly record struct Choice(string Id, string Label)
    {
        public override string ToString() => Label;
    }
    public EffectsSession Session { get; }
    public bool Modified => Session.Project.B("shadows") != original.B("shadows") ||
        !JsonNode.DeepEquals(Session.Scene, source);
    readonly JsonObject original, source;
    readonly JsonObject? editorLens;
    readonly bool warp;
    static readonly Color Bar = Hex("#292929"), FieldBg = Hex("#232323"), Body = Hex("#383838"),
        TextColor = Hex("#dddddd"), Quiet = Hex("#bfbfbf"), BlueTint = Hex("#2c5d87"), Amber = Hex("#eac181");
    readonly Surface toolbar = new() { BackColor = Bar }, header = new() { BackColor = Body },
        pages = new() { BackColor = Bar }, inspector = new() { BackColor = Body, AutoScroll = true },
        footer = new() { BackColor = Bar }, transport = new() { BackColor = Bar };
    readonly DirectView view = new();
    readonly AuthoringChoice objects, camera;
    readonly Button back, forward, accept, pause, compare;
    readonly Button[] tabs;
    readonly CheckBox active, shadowsGrid, showEffects;
    readonly Label status, statistics, time;
    readonly Timer timer = new() { Interval = 33 };
    readonly Stopwatch clock = new();
    SceneRenderer? renderer;
    Section section;
    string? graphicsError, notice;
    int geometryVersion;
    bool dirty = true, syncing, before, orbit, dynamicScene;
    Point cursor;
    float yaw = 28, pitch = -18, distance = 1;

    public EffectsEditor(JsonObject project, JsonObject scene, JsonObject catalog, JsonObject? entity,
        JsonObject? editorLens, bool warp)
    {
        original = project;
        source = scene;
        this.editorLens = editorLens;
        this.warp = warp;
        Session = new EffectsSession(project, scene, catalog, entity.S("id"));
        Text = "Iluminação e efeitos   /   " + scene.S("name") + "   —   Somnium";
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        KeyPreview = true;
        Font = Face(12.5f);
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Hex("#151515");
        ForeColor = TextColor;
        MinimumSize = new Size(928, 618);
        ClientSize = new Size(1088, 665);
        Controls.AddRange([toolbar, header, pages, inspector, view, transport, footer]);
        toolbar.Add(Caption("Objeto", 50, 24, TextColor, 12.5f), 9, 6);
        objects = toolbar.Add(new AuthoringChoice(245) { AccessibleName = "Objeto da cena" }, 62, 6);
        active = Flag(toolbar, "Ativo", 317, 7, 67);
        var add = Command(toolbar, "+ Luz", 391, 6, 70, () => LightMenu(false));
        Tips.SetToolTip(add, "Criar uma luz independente na cena");
        Command(toolbar, "+ Emissor", 465, 6, 96, () => Create("particles"));
        back = Command(toolbar, "Desfazer", 580, 6, 76, () => History(false));
        forward = Command(toolbar, "Refazer", 660, 6, 76, () => History(true));
        compare = Command(toolbar, "Ver original", 760, 6, 127, Compare);
        Tips.SetToolTip(compare, "Alternar a prévia entre a cena original e a edição atual");
        camera = header.Add(new AuthoringChoice(167) { AccessibleName = "Câmera da prévia" }, 7, 4);
        camera.Items.AddRange(["Vista do editor", "Câmera do jogo", "Enquadrar objeto"]);
        camera.SelectedIndex = editorLens == null ? 1 : 0;
        shadowsGrid = Flag(header, "Grade", 189, 5, 72);
        showEffects = Flag(header, "Partículas", 266, 5, 99);
        showEffects.Checked = true;
        Tips.SetToolTip(showEffects, "Mostrar os emissores só nesta prévia");
        statistics = header.Add(Caption("", 222, 24, Quiet, 12), 366, 4);
        tabs = [Command(pages, "Ambiente", 5, 4, 87, () => OpenSection(Section.World)),
            Command(pages, "Luz", 94, 4, 60, () => OpenSection(Section.Light)),
            Command(pages, "Partículas", 156, 4, 96, () => OpenSection(Section.Particles)),
            Command(pages, "Malha", 254, 4, 76, () => OpenSection(Section.Surface))];
        pause = Command(transport, "Pausar", 7, 5, 80, Toggle);
        Command(transport, "Reiniciar", 91, 5, 81, ResetClock);
        time = transport.Add(Caption("0,00 s", 90, 24, Quiet, 12), 185, 5);
        transport.Add(Caption("Botão direito para orbitar   •   Roda para aproximar", 310, 24, Quiet, 12), 268, 5);
        status = footer.Add(Caption("", 650, 30, Quiet, 12.5f), 10, 5);
        var cancel = Command(footer, "Cancelar", 0, 8, 86, () => DialogResult = DialogResult.Cancel);
        cancel.Name = "Cancel";
        CancelButton = cancel;
        accept = Command(footer, "Aplicar", 0, 8, 98, () => DialogResult = DialogResult.OK, true);

        objects.SelectedIndexChanged += (_, _) =>
        {
            if (syncing || objects.SelectedItem is not Choice selected) return;
            SelectTarget(selected.Id);
        };
        active.CheckedChanged += (_, _) =>
        {
            if (!syncing && Session.Target is { } obj) Commit(() => Session.Field(obj, "active", active.Checked));
        };
        foreach (var flag in new[] { showEffects, shadowsGrid }) flag.CheckedChanged += (_, _) => dirty = true;
        camera.SelectedIndexChanged += (_, _) => dirty = true;
        view.MouseDown += (_, e) =>
        {
            view.Focus();
            if (e.Button == MouseButtons.Left && renderer?.Pick(e.X, e.Y, true) is string hit &&
                Session.Scene.Item("entities", hit) != null) SelectTarget(hit);
            if (e.Button == MouseButtons.Right && Session.Target != null)
            {
                orbit = view.Capture = true;
                cursor = e.Location;
                camera.SelectedIndex = 2;
            }
        };
        view.MouseCaptureChanged += (_, _) => { if (!view.Capture) orbit = false; };
        view.MouseMove += (_, e) =>
        {
            if (!orbit || Session.Scene.S("mode") == "2D") return;
            yaw -= (e.X - cursor.X) * .45f;
            pitch = Math.Clamp(pitch - (e.Y - cursor.Y) * .45f, -88, 88);
            cursor = e.Location;
            dirty = true;
        };
        view.MouseUp += (_, _) => orbit = view.Capture = false;
        view.MouseWheel += (_, e) =>
        {
            if (Session.Target == null) return;
            camera.SelectedIndex = 2;
            distance = Math.Clamp(distance * MathF.Pow(.84f, e.Delta / 120f), .08f, 24);
            dirty = true;
        };
        view.Resize += (_, _) => dirty = true;
        view.Paint += (_, _) => dirty = true;
        KeyDown += Shortcuts;
        Resize += (_, _) => Arrange();
        Shown += (_, _) =>
        {
            try
            {
                renderer = new SceneRenderer(view.Handle, view.Width, view.Height, Path.Combine(Root, "Shaders"), warp);
                renderer.Warning += text => { notice = text; UpdateStatus(); };
                clock.Start();
                Render();
                timer.Start();
            }
            catch (Exception ex) { RenderFailure(ex); }
        };
        timer.Tick += (_, _) =>
        {
            if (dirty || clock.IsRunning && dynamicScene) Render();
            if (clock.IsRunning) time.Text = $"{clock.Elapsed.TotalSeconds:0.00} s";
        };
        Arrange();
        SelectTarget(Session.Selected);
    }

    static Button Command(Control parent, string title, int x, int y, int w, Action execute, bool main = false)
    {
        var button = parent.Add(Btn(title, w, execute), x, y);
        button.TabStop = true;
        button.Height = 24;
        button.Font = Face(12.5f);
        button.ForeColor = Color.WhiteSmoke;
        button.BackColor = main ? BlueTint : Hex("#505050");
        button.FlatAppearance.MouseOverBackColor = main ? Hex("#477da8") : Hex("#626262");
        return button;
    }
    static CheckBox Flag(Control parent, string title, int x, int y, int width) =>
        parent.Add(new CheckBox
        {
            Text = title,
            FlatStyle = FlatStyle.Flat,
            Font = Face(12.5f),
            ForeColor = TextColor,
            Size = new Size(width, 22)
        }, x, y);

    void Arrange()
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        toolbar.SetBounds(0, 0, w, 36);
        compare.Left = w - 135;
        header.SetBounds(0, 38, w - 339, 32);
        statistics.Width = header.Width - 373;
        pages.SetBounds(w - 337, 38, 337, 32);
        inspector.SetBounds(w - 337, 71, 337, h - 113);
        view.SetBounds(0, 71, w - 339, h - 149);
        transport.SetBounds(0, h - 76, w - 339, 34);
        footer.SetBounds(0, h - 40, w, 40);
        footer.Controls["Cancel"]!.Left = w - 206;
        accept.Left = w - 109;
        status.Width = w - 226;
    }

    void SelectTarget(string id)
    {
        Session.Select(id);
        distance = 1;
        yaw = 28;
        pitch = -18;
        var obj = Session.Target;
        section = obj?["particles"] != null ? Section.Particles : obj?["light"] != null ? Section.Light :
            obj?["mesh"] != null ? Section.Surface : Section.World;
        RefreshSession();
    }
    void OpenSection(Section view)
    {
        section = view;
        Session.EndEdit();
        BuildInspector();
        UpdateStatus();
    }
    void RefreshSession()
    {
        var target = Session.Target;
        syncing = true;
        objects.BeginUpdate();
        try
        {
            objects.Items.Clear();
            objects.Items.Add(new Choice("", "Ambiente da cena"));
            var sceneObjects = Session.Scene.Objects("entities").ToList();
            var counts = sceneObjects.GroupBy(obj => obj.S("name")).ToDictionary(g => g.Key, g => g.Count());
            int selectedIndex = 0;
            foreach (var obj in sceneObjects)
            {
                string title = obj.S("name");
                if (counts[title] > 1) title += $"   ·   {objects.Items.Count}";
                if (obj["light"] != null) title += "   /   Luz";
                if (obj["particles"] != null) title += "   /   Partículas";
                if (obj == target) selectedIndex = objects.Items.Count;
                objects.Items.Add(new Choice(obj.S("id"), title));
            }
            objects.SelectedIndex = selectedIndex;
            active.Enabled = target != null && (!Session.AffectsCamera(target) || !target.B("active"));
            active.Checked = target.B("active");
            Tips.SetToolTip(active, target != null && Session.AffectsCamera(target)
                ? "A câmera da cena deve permanecer ativa." : "Ativar ou desativar o objeto inteiro e seus filhos no jogo");
            dynamicScene = sceneObjects.Any(obj => obj["particles"] != null || obj["mesh"].S("shape") is "model" or "sprite");
        }
        finally { objects.EndUpdate(); syncing = false; }
        BuildInspector();
        UpdateStatus();
        dirty = true;
    }
    void UpdateStatus()
    {
        var obj = Session.Target;
        string? warning = notice ?? graphicsError;
        if (warning == null && obj != null && !Session.Enabled(obj))
            warning = obj.B("active") ? "Um objeto pai está desativado." : "Objeto inativo. Use Ativo para exibi-lo na cena.";
        if (warning == null && section == Section.Light) warning = Session.LightWarning();
        status.Text = warning ?? (before ? "Visualizando a cena original. As alterações permanecem na sessão." :
            "Clique em uma malha para selecioná-la. F enquadra o objeto. Ctrl + Z desfaz a última alteração.");
        status.ForeColor = warning == null ? Quiet : Amber;
        Tips.SetToolTip(status, status.Text);
        statistics.Text = $"{Session.LightCount} luzes   •   {Session.EmitterCount} emissores";
        back.Enabled = Session.Modified;
        forward.Enabled = Session.CanRedo;
        accept.Enabled = Session.Modified;
        compare.Enabled = before || Session.Modified;
    }
    void Commit(Action action, bool refresh = false)
    {
        if (syncing) return;
        notice = null;
        try
        {
            action();
            if (before) Compare();
            if (refresh) RefreshSession();
            else UpdateStatus();
            dirty = true;
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException)
        {
            notice = ex.Message;
            RefreshSession();
        }
    }
    void History(bool forward)
    {
        if (forward ? !Session.CanRedo : !Session.Modified) return;
        Commit(() => Session.History(forward), true);
    }
    void LightMenu(bool attach)
    {
        var menu = new ContextMenuStrip { Font = Face(12.5f), ShowImageMargin = false };
        foreach (var (type, title) in EffectsSession.LightTypes)
            menu.Items.Add(title, null, (_, _) => Create("light", type, attach));
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        menu.Show(Cursor.Position);
    }
    void Create(string component, string type = "point", bool attach = false)
    {
        Commit(() =>
        {
            Session.Create(component, type, attach);
            section = component == "particles" ? Section.Particles : Section.Light;
            if (!attach) distance = 1;
            if (component == "particles") { showEffects.Checked = true; camera.SelectedIndex = 2; }
            else if (camera.SelectedIndex == 2) camera.SelectedIndex = 1;
        }, true);
    }
    void Compare()
    {
        before = !before;
        compare.Text = before ? "Voltar à edição" : "Ver original";
        compare.BackColor = before ? BlueTint : Hex("#505050");
        dirty = true;
        UpdateStatus();
    }
    void Toggle()
    {
        if (clock.IsRunning) clock.Stop(); else clock.Start();
        pause.Text = clock.IsRunning ? "Pausar" : "Continuar";
    }
    void ResetClock()
    {
        if (clock.IsRunning) clock.Restart(); else clock.Reset();
        time.Text = "0,00 s";
        dirty = true;
    }
    JsonObject? Lens()
    {
        if (camera.SelectedIndex == 0) return editorLens;
        if (camera.SelectedIndex != 2 || Session.Target == null) return null;
        var target = Session.Target;
        var world = Session.World(target);
        bool flat = Session.Scene.S("mode") == "2D";
        float tilt = flat ? 0 : pitch, angle = flat ? 0 : yaw;
        var q = Quaternion.CreateFromYawPitchRoll(angle * MathF.PI / 180, tilt * MathF.PI / 180, 0);
        float radius = 1;
        if (Matrix4x4.Decompose(world, out var scale, out _, out _))
            radius = Math.Max(.2f, Math.Max(Math.Abs(scale.X), Math.Max(Math.Abs(scale.Y), Math.Abs(scale.Z))));
        Vector3 center = world.Translation;
        if (target["particles"] is JsonObject particles)
        {
            float life = SceneData.Number(particles["lifetime"]);
            var path = SceneData.Vec(particles["velocity"]) * life +
                Vector3.UnitY * (.5f * SceneData.Number(particles["gravity"]) * life * life);
            var extent = Math.Max(1, path.Length() * .6f + Math.Abs(SceneData.Number(particles["spread"])));
            center += Vector3.TransformNormal(path * .5f, world);
            radius *= extent;
        }
        radius = Math.Clamp(radius * distance, .03f, 900);
        var eye = center + Vector3.Transform(Vector3.UnitZ * (radius * 2.6f), q);
        return new JsonObject
        {
            ["position"] = new JsonArray(eye.X, eye.Y, eye.Z),
            ["rotation"] = new JsonArray(tilt, angle, 0),
            ["camera"] = new JsonObject { ["projection"] = flat ? "orthographic" : "perspective", ["size"] = 2.6 * radius, ["fov"] = 52 }
        };
    }
    void Render()
    {
        dirty = false;
        if (renderer == null || WindowState == FormWindowState.Minimized || view.Width < 2 || view.Height < 2) return;
        try
        {
            if (renderer.Width != view.Width || renderer.Height != view.Height) renderer.Resize(view.Width, view.Height);
            // Uma nova combinação de contagem e dispersão cria geometria. Libere
            // lotes antigos após um período de ajustes contínuos no controle.
            if (Session.GeometryVersion - geometryVersion >= 48)
            {
                renderer.ClearResources();
                geometryVersion = Session.GeometryVersion;
            }
            renderer.ShowEffects = showEffects.Checked;
            renderer.ShowGrid = shadowsGrid.Checked;
            renderer.Render(before ? original : Session.Project, before ? source : Session.Scene,
                clock.Elapsed.TotalSeconds, null, Lens());
        }
        catch (Exception ex) { RenderFailure(ex); }
    }
    void RenderFailure(Exception ex)
    {
        graphicsError = "Prévia indisponível   •   " + ex.Message;
        timer.Stop();
        renderer?.Dispose();
        renderer = null;
        UpdateStatus();
    }
    void Shortcuts(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.Z) History(false);
        else if (e.Control && e.KeyCode == Keys.Y) History(true);
        else if (e.Control && e.KeyCode == Keys.S && accept.Enabled) DialogResult = DialogResult.OK;
        else if (ActiveControl is TextBox or NumericUpDown or ComboBox) return;
        else if (e.KeyCode == Keys.Space) Toggle();
        else if (e.KeyCode == Keys.F && Session.Target != null) { camera.SelectedIndex = 2; distance = 1; dirty = true; }
        else return;
        e.SuppressKeyPress = true;
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            renderer?.Dispose();
            renderer = null;
        }
        base.Dispose(disposing);
    }
}
