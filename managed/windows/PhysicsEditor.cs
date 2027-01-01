// SPDX-License-Identifier: MIT
using System.Numerics;
using Timer = System.Windows.Forms.Timer;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenPhysics()
    {
        if (busy || game != null) return;
        bool resume = timer.Enabled;
        timer.Stop();
        try
        {
            using var window = new PhysicsEditor(project, scene, Catalog, selected, lens, warp);
            if (window.ShowDialog(this) != DialogResult.OK || !window.Model.Modified) return;
            int index = project.A("scenes").IndexOf(scene);
            if (index < 0) throw new InvalidDataException("A cena original não está mais aberta.");
            Change(() =>
            {
                scene = window.Model.Scene;
                project.A("scenes")[index] = scene;
                selected = window.Model.Selected;
            });
            Log("Configurações de física e navegação aplicadas.");
        }
        catch (Exception ex) { Failure(ex); }
        finally
        {
            if (resume && !IsDisposed) timer.Start();
            needsFrame = true;
        }
    }
}

internal sealed partial class PhysicsEditor : Form
{
    enum Section { Body, Layers, Agent, Joints }
    readonly record struct Choice(string Id, string Label)
    {
        public override string ToString() => Label;
    }
    static readonly Color Background = Hex("#383838"), Bar = Hex("#292929"), FieldBg = Hex("#232323"),
        Letters = Hex("#dddddd"), Quiet = Hex("#bfbfbf"), AccentBlue = Hex("#2c5d87"), Amber = Hex("#f3c579");
    readonly Surface toolbar = new() { BackColor = Bar }, heading = new() { BackColor = Background },
        pages = new() { BackColor = Bar }, inspector = new() { BackColor = Background, AutoScroll = true },
        footer = new() { BackColor = Bar }, readout = new() { BackColor = Background };
    readonly AuthoringChoice objects, projection;
    readonly Button play, step, stop, undo, redo, apply;
    readonly Button[] tabs;
    readonly CheckBox showColliders, showAgents, showGrid, trace;
    readonly Label status, coordinates, stats, angularSpeed;
    readonly JsonObject project;
    readonly JsonObject? editorLens;
    readonly string? runtimeDir;
    readonly bool warp;
    readonly DirectView view = new();
    readonly PhysicsOverlay overlay = new();
    readonly Timer timer = new() { Interval = 15 };
    readonly Stopwatch clock = new();
    public PhysicsModel Model { get; }
    public bool Editable => preview == null;
    SceneRenderer? renderer;
    PhysicsPreview? preview;
    Section section;
    bool busy, running, syncing, dirty = true;
    bool TopView => projection.SelectedIndex == 1;
    bool Ortho => projection.SelectedIndex is 0 or 1;
    string? warning, renderError;
    double debt;
    Vector3 center;
    float viewSize = 10;
    int handle = -1;
    bool panning;
    Point lastPoint;
    Vector3 startOffset, startHalf, origin, pressed;
    JsonObject VisibleScene => preview is { Ready: true } ? preview.Scene : Model.Scene;

    public PhysicsEditor(JsonObject project, JsonObject scene, JsonObject catalog, string selected,
        JsonObject? editorLens, bool warp, string? runtimeDir = null)
    {
        this.project = project;
        this.editorLens = editorLens;
        this.runtimeDir = runtimeDir;
        this.warp = warp;
        Model = new PhysicsModel(scene, catalog, selected);
        Text = "Física e navegação   /   " + scene.S("name") + "   —   Somnium";
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        Font = Face(12.5f);
        ForeColor = Letters;
        BackColor = Hex("#151515");
        KeyPreview = true;
        MinimumSize = new Size(937, 644);
        ClientSize = new Size(1110, 679);
        Controls.AddRange([toolbar, heading, view, pages, inspector, readout, footer]);
        toolbar.Add(Caption("Objeto", 53, 24, Letters, 12.5f), 9, 6);
        objects = toolbar.Add(new AuthoringChoice(239) { AccessibleName = "Objeto físico" }, 63, 6);
        play = Command(toolbar, "Simular", 318, 6, 96, () => _ = BeginPreview(false), true);
        step = Command(toolbar, "Passo", 417, 6, 71, () => _ = BeginPreview(true));
        stop = Command(toolbar, "Parar", 491, 6, 66, EndPreview);
        undo = Command(toolbar, "Desfazer", 574, 6, 80, () => History(false));
        redo = Command(toolbar, "Refazer", 657, 6, 80, () => History(true));
        var focus = Command(toolbar, "Enquadrar", 751, 6, 110, FocusTarget);
        Tips.SetToolTip(focus, "Centralizar a vista no objeto selecionado   •   F");
        Tips.SetToolTip(play, "Simular com o núcleo da Somnium em uma sessão sem scripts, áudio e regras do projeto");
        Tips.SetToolTip(step, "Avançar um passo de 1/60 s");
        Tips.SetToolTip(stop, "Descartar o movimento e voltar à edição");
        projection = heading.Add(new AuthoringChoice(150) { AccessibleName = "Projeção da prévia" }, 7, 4);
        projection.Items.AddRange(["Frente   /   XY", "Topo   /   XZ", "Vista do editor", "Câmera do jogo"]);
        projection.SelectedIndex = !Model.Flat && Model.Agent != null ? 1 : 0;
        showColliders = Flag(heading, "Colisores", 172, 5, 90);
        showAgents = Flag(heading, "Agentes", 266, 5, 81);
        showGrid = Flag(heading, "Grade", 351, 5, 67);
        trace = Flag(heading, "Trajeto", 423, 5, 81);
        showColliders.Checked = showAgents.Checked = trace.Checked = true;
        Tips.SetToolTip(showGrid, "Mostrar a grade de busca do agente selecionado");
        Tips.SetToolTip(trace, "Traçar o deslocamento real da seleção durante a prévia");
        tabs = [Command(pages, "Corpo", 5, 4, 68, () => SwitchPage(Section.Body)),
            Command(pages, "Camadas", 76, 4, 91, () => SwitchPage(Section.Layers)),
            Command(pages, "Agente", 170, 4, 75, () => SwitchPage(Section.Agent)),
            Command(pages, "Juntas", 248, 4, 75, () => SwitchPage(Section.Joints))];
        coordinates = readout.Add(Caption("", 330, 28, Letters, 12), 9, 2);
        stats = readout.Add(Caption("", 260, 28, Letters, 12), 342, 2);
        status = footer.Add(Caption("", 650, 32, Quiet, 12), 10, 4);
        angularSpeed = footer.Add(Caption("", 180, 32, Amber, 12, true), 665, 4);
        angularSpeed.TextAlign = ContentAlignment.MiddleRight;
        angularSpeed.Visible = false;
        Tips.SetToolTip(angularSpeed, Model.Flat
            ? "Velocidade angular atual no eixo Z. O sinal indica o sentido do giro."
            : "Módulo da velocidade angular atual do corpo nos três eixos.");
        var cancel = Command(footer, "Cancelar", 0, 8, 86, () => DialogResult = DialogResult.Cancel);
        cancel.Name = "Cancel";
        CancelButton = cancel;
        apply = Command(footer, "Aplicar", 0, 8, 98, () => DialogResult = DialogResult.OK, true);
        objects.SelectedIndexChanged += (_, _) =>
        {
            if (!syncing && Editable && objects.SelectedItem is Choice item) SelectTarget(item.Id);
        };
        projection.SelectedIndexChanged += (_, _) => { dirty = true; UpdateButtons(); };
        foreach (var flag in new[] { showColliders, showAgents, showGrid, trace }) flag.CheckedChanged += (_, _) => dirty = true;
        view.MouseDown += Press;
        view.MouseMove += Motion;
        view.MouseUp += (_, _) => Release();
        view.MouseCaptureChanged += (_, _) => { if (!view.Capture) Release(); };
        view.MouseWheel += (_, e) =>
        {
            if (!Ortho || renderer == null) return;
            var position = renderer.WorldPoint(e.X, e.Y, center);
            float scale = viewSize;
            viewSize = Math.Clamp(viewSize * MathF.Pow(.82f, e.Delta / 120f), .08f, 9900f);
            center += (position - center) * (1 - viewSize / scale);
            dirty = true;
        };
        view.Resize += (_, _) => dirty = true;
        view.Paint += (_, _) => dirty = true;
        KeyDown += Keyboard;
        KeyUp += (_, e) => preview?.Controls.Release(e.KeyCode);
        Deactivate += (_, _) => preview?.Controls.Clear();
        Resize += (_, _) =>
        {
            dirty = true;
            overlay.ClearPicking();
            if (WindowState == FormWindowState.Minimized)
            {
                Release();
                return;
            }
            Arrange();
        };
        Shown += (_, _) =>
        {
            try
            {
                renderer = new SceneRenderer(view.Handle, view.Width, view.Height, Path.Combine(Root, "Shaders"), warp);
                renderer.Warning += text => { warning = text; UpdateButtons(); };
                Render();
            }
            catch (Exception ex) { RenderFailure(ex); }
            timer.Start();
        };
        timer.Tick += (_, _) => _ = Pulse();
        Arrange();
        SelectTarget(Model.Selected);
    }
    static Button Command(Control parent, string title, int x, int y, int width, Action task, bool main = false)
    {
        var b = parent.Add(Btn(title, width, task), x, y);
        b.Height = 24;
        b.TabStop = true;
        b.Font = Face(12.5f);
        b.ForeColor = Color.WhiteSmoke;
        b.BackColor = main ? AccentBlue : Hex("#505050");
        b.FlatAppearance.MouseOverBackColor = main ? Hex("#477da8") : Hex("#626262");
        return b;
    }
    static CheckBox Flag(Control parent, string title, int x, int y, int width) =>
        parent.Add(new CheckBox
        {
            Text = title,
            Font = Face(12.5f),
            FlatStyle = FlatStyle.Flat,
            ForeColor = Letters,
            Size = new Size(width, 22)
        }, x, y);
    void Arrange()
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        toolbar.SetBounds(0, 0, w, 36);
        heading.SetBounds(0, 38, w - 334, 32);
        view.SetBounds(0, 71, w - 334, h - 148);
        readout.SetBounds(0, h - 75, w - 334, 33);
        stats.Width = readout.Width - 349;
        pages.SetBounds(w - 332, 38, 332, 32);
        inspector.SetBounds(w - 332, 71, 332, h - 113);
        footer.SetBounds(0, h - 40, w, 40);
        footer.Controls["Cancel"]!.Left = w - 204;
        apply.Left = w - 109;
        angularSpeed.Left = w - 220 - angularSpeed.Width;
        ArrangeStatus();
    }
    void ArrangeStatus() => status.Width = ClientSize.Width - 224 -
        (angularSpeed.Visible ? angularSpeed.Width + 8 : 0);
    void SelectTarget(string id)
    {
        if (!Editable) return;
        Model.Select(id);
        section = Model.Agent != null ? Section.Agent : Section.Body;
        if (section == Section.Agent) projection.SelectedIndex = Model.Flat ? 0 : 1;
        RefreshModel();
        FocusTarget();
    }
    void SwitchPage(Section tab)
    {
        Model.EndEdit();
        section = tab;
        if (section == Section.Agent && Model.Agent != null) projection.SelectedIndex = Model.Flat ? 0 : 1;
        BuildInspector();
        UpdateButtons();
        dirty = true;
    }
    void RefreshModel()
    {
        syncing = true;
        objects.BeginUpdate();
        try
        {
            objects.Items.Clear();
            int current = -1;
            var items = Model.Scene.Objects("entities").ToList();
            var names = items.GroupBy(o => o.S("name")).ToDictionary(g => g.Key, g => g.Count());
            foreach (var entity in items)
            {
                var label = entity.S("name");
                if (names[label] > 1) label += "   ·   " + (objects.Items.Count + 1);
                if (entity["agent"] != null) label += "   /   Agente";
                else if (entity["collider"].B("sensor")) label += "   /   Gatilho";
                else if (entity["collider"] != null) label += "   /   Corpo";
                if (entity.S("id") == Model.Selected) current = objects.Items.Count;
                objects.Items.Add(new Choice(entity.S("id"), label));
            }
            objects.SelectedIndex = current;
        }
        finally { objects.EndUpdate(); syncing = false; }
        BuildInspector();
        UpdateButtons();
        dirty = true;
    }
    void UpdateButtons()
    {
        bool edit = Editable;
        inspector.Enabled = pages.Enabled = objects.Enabled = edit;
        step.Enabled = !busy && !running;
        play.Enabled = !busy || running;
        play.Text = running ? "Pausar" : edit ? "Simular" : "Continuar";
        stop.Enabled = !edit;
        undo.Enabled = edit && Model.CanUndo;
        redo.Enabled = edit && Model.CanRedo;
        apply.Enabled = edit && Model.CanUndo;
        string? note = renderError ?? warning;
        if (note == null && !edit)
            note = preview?.Ready == true ? "Simulação isolada sem scripts nem regras do projeto. Parar devolve a cena à edição." : "Preparando simulação isolada…";
        if (note == null && Model.Target is { } obj && !obj.B("active")) note = "Objeto inativo. Ative-o no inspetor principal antes de simular.";
        if (note == null && section == Section.Agent && Model.Agent is { } agent)
        {
            if (Model.Collider.S("type") == "static") note = "Um corpo estático não se desloca. Selecione Dinâmico ou Cinemático.";
            else if (PhysicsBounds.Goal(Model.Scene, agent) is not { } goal) note = "Nenhum jogador ativo. Escolha um alvo na cena.";
            else if (goal == Model.Target) note = "O próprio agente é o jogador. Escolha outro objeto como alvo.";
            else if (goal.S("parent") != "") note = "O núcleo usa a posição local do alvo. Para coordenação em espaço mundial, escolha uma raiz.";
            else if (agent.N("stop") >= agent.N("range")) note = "A distância de parada deve ser menor que o alcance de busca.";
        }
        status.ForeColor = note == null || !edit && warning == null && renderError == null ? Quiet : Amber;
        status.Text = note ?? (!Ortho || Model.Flat && TopView ?
            (Model.Flat ? "Escolha Frente para editar o corpo e a âncora no plano XY." :
                "Escolha Frente ou Topo para editar os volumes diretamente na prévia.") :
            section == Section.Joints && Model.Joint != null ?
                "Arraste o ponto azul para mover a âncora. Use F para enquadrar a junta." :
            Model.Collider?["triangleMesh"] != null ?
                "Arraste o centro branco para deslocar a malha. Ajuste o tamanho pela escala do objeto. A roda aproxima." :
                "Arraste o centro branco para deslocar o colisor ou as alças amarelas para redimensioná-lo. A roda aproxima.");
        Tips.SetToolTip(status, status.Text);
    }
    void UpdateReadout()
    {
        var obj = VisibleScene.Item("entities", Model.Selected);
        bool showSpin = preview is { Ready: true } && obj?["collider"] is JsonObject collider &&
            collider.S("type") != "static" && renderError == null && warning == null;
        if (angularSpeed.Visible != showSpin)
        {
            angularSpeed.Visible = showSpin;
            ArrangeStatus();
        }
        if (showSpin)
        {
            var spin = SceneData.Vec(obj!["collider"]?["angularVelocity"]);
            double degrees = (Model.Flat ? spin.Z : spin.Length()) * PhysicsRotation.Degrees;
            angularSpeed.Text = $"Giro atual    {(Math.Abs(degrees) < .05 ? 0 : degrees):0.0} °/s";
        }
        if (obj == null) { coordinates.Text = stats.Text = ""; return; }
        var p = PhysicsBounds.Read(obj, Model.Flat);
        static string Axis(float v) => (Math.Abs(v) < .005f ? 0 : v).ToString("0.##");
        var focus = p.Focus;
        string point = $"{Axis(focus.X)}    {Axis(focus.Y)}" + (Model.Flat ? "" : $"    {Axis(focus.Z)}");
        coordinates.Text = $"Centro    {point}";
        stats.Text = preview != null ? $"{preview.Time:0.00} s    •    {preview.Contacts} {(preview.Contacts == 1 ? "contato" : "contatos")}    •    Q {preview.Frame}" :
            p.Terrain ? $"Terreno    {p.Mesh!.Triangles:N0} triângulos" :
            obj["collider"] == null ? "Sem colisor" :
            p.Mesh != null ? PhysicsMesh.Summary(obj["collider"]?["triangleMesh"]) :
            p.CapsuleAxis >= 0 ? $"Raio   {p.Radius:0.###}   •   Altura   {2 * p.Half[p.CapsuleAxis]:0.###}" :
            p.Round ? $"Raio   {p.Half.X:0.###}" :
            $"Caixa    {p.Half.X * 2:0.###} × {p.Half.Y * 2:0.###}" + (Model.Flat ? "" : $" × {p.Half.Z * 2:0.###}");
    }
    void ChangeBody(Action edit, bool rebuild = false)
    {
        if (syncing || !Editable) return;
        string previous = Model.Selected;
        int scroll = section is Section.Body or Section.Joints ? -inspector.AutoScrollPosition.Y : 0;
        warning = null;
        try
        {
            edit();
            if (rebuild) RefreshModel(); else UpdateButtons();
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException)
        {
            warning = ex.Message;
            RefreshModel();
        }
        if (scroll > 0 && previous == Model.Selected && (rebuild || warning != null))
            inspector.AutoScrollPosition = new Point(0, scroll);
        dirty = true;
    }
    void History(bool forward)
    {
        if (!Editable || !(forward ? Model.CanRedo : Model.CanUndo)) return;
        string previous = Model.Selected;
        ChangeBody(() => Model.History(forward), true);
        if (previous != Model.Selected) FocusTarget();
    }
    void FocusTarget()
    {
        if (!Ortho) projection.SelectedIndex = !Model.Flat && section == Section.Agent ? 1 : 0;
        var obj = VisibleScene.Item("entities", Model.Selected);
        viewSize = 9;
        center = Vector3.Zero;
        if (obj != null)
        {
            var bounds = PhysicsBounds.Read(obj, Model.Flat);
            center = bounds.Focus;
            var extent = Vector3.Abs(bounds.Axis(0)) * bounds.Half.X + Vector3.Abs(bounds.Axis(1)) * bounds.Half.Y;
            if (!Model.Flat) extent += Vector3.Abs(bounds.Axis(2)) * bounds.Half.Z;
            viewSize = Math.Clamp(Math.Max(7, 4.2f * Math.Max(extent.X, TopView ? extent.Z : extent.Y)), .1f, 9000);
            if (section == Section.Joints && obj["collider"]?["joint"] is JsonObject connection)
            {
                var axis = PhysicsModel.AnchorPoint(VisibleScene, connection) - center;
                if (TopView) axis.Y = 0; else axis.Z = 0;
                center += axis * .5f; viewSize = Math.Clamp(Math.Max(viewSize, axis.Length() * 1.65f), .1f, 9900);
            }
            else if (obj["agent"] is JsonObject agent && PhysicsBounds.Goal(VisibleScene, agent) is { } goal)
            {
                var delta = SceneData.Vec(goal["position"]) - center;
                if (TopView) delta.Y = 0; else delta.Z = 0;
                center += delta * .5f;
                viewSize = Math.Clamp(Math.Max(viewSize, delta.Length() * 1.4f), .1f, 9900);
            }
        }
        dirty = true;
    }
    JsonObject? Lens()
    {
        if (!Ortho) return projection.SelectedIndex == 2 ? editorLens : null;
        var position = center + (TopView ? Vector3.UnitY : Vector3.UnitZ) * 1500;
        return new JsonObject
        {
            ["position"] = new JsonArray(position.X, position.Y, position.Z),
            ["rotation"] = new JsonArray(TopView ? -90 : 0, 0, 0),
            ["camera"] = new JsonObject { ["projection"] = "orthographic", ["size"] = viewSize, ["fov"] = 55 }
        };
    }

    void Press(object? sender, MouseEventArgs e)
    {
        // A restauração e o fim da prévia podem ocorrer entre dois pulsos.
        // Recalcule a projeção antes de usar a primeira posição do mouse.
        if (!Drawable || renderer == null) return;
        view.Focus();
        if (dirty) Render();
        if (renderer == null || !Drawable) return;
        if (Ortho && e.Button == MouseButtons.Middle)
        {
            panning = view.Capture = true;
            lastPoint = e.Location;
            return;
        }
        if (e.Button != MouseButtons.Left || !Editable) return;
        int hit = overlay.Hit(e.Location);
        if (hit >= 0 && Ortho && Model.Target is { } obj)
        {
            var bounds = PhysicsBounds.Read(obj, Model.Flat);
            Model.EndEdit();
            handle = hit;
            startOffset = SceneData.Vec(hit == 3 ? obj["collider"]?["joint"]?["anchor"] : obj["collider"]?["offset"]);
            startHalf = bounds.Half;
            origin = bounds.Focus;
            pressed = renderer.WorldPoint(e.X, e.Y, origin);
            view.Capture = true;
            return;
        }
        var id = overlay.Pick(e.Location) ?? renderer.Pick(e.X, e.Y);
        if (id != null) SelectTarget(id);
    }
    void Motion(object? sender, MouseEventArgs e)
    {
        if (renderer == null) return;
        if (panning)
        {
            center += renderer.WorldPoint(lastPoint.X, lastPoint.Y, center) - renderer.WorldPoint(e.X, e.Y, center);
            lastPoint = e.Location;
            dirty = true;
            return;
        }
        if (handle >= 0 && Editable)
        {
            var delta = renderer.WorldPoint(e.X, e.Y, origin) - pressed;
            ChangeBody(() => Model.Drag(handle, startOffset, startHalf, delta, TopView));
            return;
        }
        view.Cursor = overlay.Hit(e.Location) switch
        {
            0 or 3 => Cursors.SizeAll,
            1 or 2 or 4 => Cursors.Cross,
            _ => Cursors.Default
        };
    }
    void Release()
    {
        bool drag = handle >= 0;
        handle = -1;
        panning = false;
        if (view.Capture) view.Capture = false;
        if (drag && !Disposing) { Model.EndEdit(); BuildInspector(); }
    }

    async Task BeginPreview(bool single)
    {
        if (running)
        {
            running = false;
            clock.Stop();
            preview?.Controls.Clear();
            UpdateButtons();
            return;
        }
        if (busy) return;
        warning = null;
        PhysicsPreview? attempt = preview;
        try
        {
            if (preview == null)
            {
                attempt = preview = new PhysicsPreview(Model.Scene, Model.Selected, runtimeDir);
                busy = true;
                UpdateButtons();
                await attempt.StartAsync(project);
                if (attempt != preview || IsDisposed) return;
                busy = false;
            }
            debt = 0;
            clock.Restart();
            running = !single;
            UpdateButtons();
            view.Focus();
            if (single) await Advance(1);
            dirty = true;
        }
        catch (Exception ex)
        {
            if (attempt != preview || IsDisposed) return;
            warning = ex.Message;
            EndPreview();
        }
    }
    async Task Advance(int steps)
    {
        if (busy || preview is not { Ready: true } world) return;
        busy = true;
        if (!running) UpdateButtons();
        try
        {
            await world.StepAsync(steps);
            if (world == preview) dirty = true;
        }
        catch (Exception ex)
        {
            if (world != preview || IsDisposed) return;
            warning = ex.Message;
            EndPreview();
        }
        finally
        {
            if (world == preview && !IsDisposed)
            {
                busy = false;
                if (!running) UpdateButtons();
            }
        }
    }
    async Task Pulse()
    {
        if (running && !busy)
        {
            debt = Math.Min(6, debt + clock.Elapsed.TotalSeconds * 60);
            clock.Restart();
            if (debt >= 1)
            {
                int steps = (int)debt;
                debt -= steps;
                await Advance(steps);
            }
            else if (preview?.BodyMotion is { Count: > 0 }) dirty = true;
        }
        if (dirty && !IsDisposed && Drawable) Render();
    }
    void EndPreview()
    {
        StopWorker();
        UpdateButtons();
        dirty = true;
    }
    void StopWorker()
    {
        busy = running = false;
        clock.Reset();
        var old = preview;
        preview = null;
        old?.Dispose();
    }
    bool Drawable => WindowState != FormWindowState.Minimized && view.Width >= 2 && view.Height >= 2;

    void Render()
    {
        if (!Drawable)
        {
            // Nenhum quadro foi produzido. Guarde a atualização para a restauração.
            overlay.ClearPicking();
            dirty = true;
            return;
        }
        dirty = false;
        UpdateReadout();
        if (renderer == null) return;
        var scene = VisibleScene;
        var fog = scene["fog"];
        try
        {
            if (renderer.Width != view.Width || renderer.Height != view.Height) renderer.Resize(view.Width, view.Height);
            var camera = Lens();
            renderer.ShowSky = renderer.Lighting = !Ortho;
            renderer.ShowEffects = false;
            renderer.SetBodyMotion(running ? preview?.BodyMotion : null, debt);
            if (Ortho) scene["fog"] = 0;
            renderer.PrepareView(project, scene, camera);
            var bitmap = overlay.Draw(renderer, scene, Model.Selected, trace.Checked ? preview?.Trail : null,
                showColliders.Checked, showAgents.Checked, showGrid.Checked,
                Editable && Ortho && !(Model.Flat && TopView), TopView);
            renderer.Render(project, scene, preview?.Time ?? 0, bitmap, camera);
        }
        catch (Exception ex) { RenderFailure(ex); }
        finally { if (Ortho) scene["fog"] = fog; }
    }
    void RenderFailure(Exception ex)
    {
        overlay.ClearPicking();
        renderError = "Prévia indisponível   •   " + ex.Message;
        renderer?.Dispose();
        renderer = null;
        UpdateButtons();
    }
    void Keyboard(object? sender, KeyEventArgs e)
    {
        if (preview != null)
        {
            if (e.KeyCode == Keys.Escape) EndPreview();
            else if (view.Focused && running) preview.Controls.Press(e.KeyCode);
            else return;
        }
        else if (e.Control && e.KeyCode == Keys.Z) History(false);
        else if (e.Control && e.KeyCode == Keys.Y) History(true);
        else if (e.Control && e.KeyCode == Keys.S && apply.Enabled) DialogResult = DialogResult.OK;
        else if (view.Focused && e.KeyCode == Keys.F) FocusTarget();
        else return;
        e.Handled = true;
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && preview != null)
        {
            EndPreview();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            StopWorker();
            renderer?.Dispose();
            renderer = null;
            overlay.Dispose();
        }
        base.Dispose(disposing);
    }
}
