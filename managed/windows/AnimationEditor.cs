// SPDX-License-Identifier: MIT
using System.Numerics;
using Timer = System.Windows.Forms.Timer;

namespace Somnium.Windows;

// Os editores de animação e de eventos compartilham escolhas compactas,
// inclusive o comportamento nativo de busca por digitação e de teclado.
internal sealed class AuthoringChoice : ComboBox
{
    public AuthoringChoice(int width)
    {
        Font = Face(12.5f);
        Width = width;
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = 18;
        FlatStyle = FlatStyle.Flat;
        BackColor = Hex("#292929");
        ForeColor = Hex("#dedede");
        MaxDropDownItems = 15;
    }
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        bool selected = e.State.HasFlag(DrawItemState.Selected) && !e.State.HasFlag(DrawItemState.ComboBoxEdit);
        using var fill = new SolidBrush(selected ? Hex("#2c5d87") : BackColor);
        var bounds = e.Bounds;
        e.Graphics.FillRectangle(fill, bounds);
        if (e.Index < 0 || e.Index >= Items.Count) return;
        bounds.Inflate(-3, 0);
        PaintText(e.Graphics, GetItemText(Items[e.Index]) ?? "", bounds, 12.5f, Enabled ? ForeColor : Color.Gray);
    }
}

internal sealed partial class Studio
{
    void OpenAnimation()
    {
        if (busy || game != null) return;
        if (ActiveEntity is not JsonObject obj) { Log("Selecione um objeto para editar a animação."); return; }
        bool resume = timer.Enabled;
        timer.Stop();
        try
        {
            using var window = new AnimationEditor(project, scene, obj, lens, warp);
            if (window.ShowDialog(this) == DialogResult.OK && window.Modified)
            {
                var document = window.Document;
                Change(() => obj["animator"] = document);
                Log($"Animação de {obj.S("name")} aplicada. Use Ctrl + S para salvar o projeto.");
            }
        }
        catch (Exception ex) { Failure(ex); }
        finally
        {
            if (resume && !IsDisposed) timer.Start();
            needsFrame = true;
        }
    }
}

internal sealed partial class AnimationEditor : Form
{
    readonly JsonObject project, preview, source, target;
    readonly JsonObject? editorLens;
    readonly bool warp;
    AnimationClip clip;
    readonly string original;
    string? pendingError;
    readonly AnimationTimeline timeline;
    readonly DirectView display = new();
    readonly Surface toolbar = new(), properties = new(), tabs = new(), footer = new();
    readonly Timer timer = new() { Interval = 16 };
    readonly Stopwatch clock = new();
    SceneRenderer? renderer;
    JsonObject? lens;
    double elapsed;
    bool playing, syncing, renderPending, reverse;
    int selected = -1, track;
    double cursor;
    AnimationClip.Key? clipboard;
    readonly ComboBox channel, interpolation, projection;
    readonly NumericUpDown duration, keyTime, value;
    readonly CheckBox loop, pingpong, automatic, retime, snap;
    readonly Button play, remove, add, undo, redo, curveTab, trackTab;
    readonly Label status, position, count;
    readonly record struct Snapshot(string Json, int Track, double Time, int Selected);
    readonly List<Snapshot> history = [], future = [];

    static readonly Color PanelBase = Hex("#383838"), Dark = Hex("#272727"), On = Hex("#315f85"),
        Ordinary = Hex("#505050"), Letters = Hex("#d2d2d2");

    public JsonObject Document => clip.Document();
    public bool Modified => original != Document.ToJsonString();

    public AnimationEditor(JsonObject project, JsonObject scene, JsonObject obj, JsonObject? editorCamera, bool warp)
    {
        this.project = project;
        this.warp = warp;
        source = obj;
        preview = scene.DeepClone().AsObject();
        target = preview.Item("entities", obj.S("id")) ?? throw new InvalidDataException("Objeto ausente.");
        editorLens = editorCamera?.DeepClone().AsObject();
        lens = editorLens;
        clip = new AnimationClip(obj, obj["animator"] as JsonObject);
        original = clip.Document().ToJsonString();
        track = clip.Keys.Count == 0 ? 0 : clip.Keys[0].Track;
        timeline = new AnimationTimeline(clip);

        Text = "Animação   /   " + obj.S("name") + "   —   Somnium";
        ShowInTaskbar = false;
        Font = Face(12.5f);
        KeyPreview = true;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Hex("#151515"); ForeColor = Letters;
        AutoScaleMode = AutoScaleMode.None;
        MinimumSize = new Size(858, 611);
        ClientSize = new Size(1060, 678);
        Controls.AddRange([toolbar, properties, display, tabs, timeline, footer]);
        toolbar.BackColor = footer.BackColor = Hex("#222222");
        properties.BackColor = tabs.BackColor = PanelBase;
        display.BackColor = Dark;
        Glyph(toolbar, "first", "Início  ·  Home", () => Seek(track, 0, -1), 8);
        Glyph(toolbar, "previous", "Chave anterior  ·  ,", () => Jump(-1), 39);
        play = Glyph(toolbar, "play", "Reproduzir ou pausar  ·  Espaço", Toggle, 70);
        Glyph(toolbar, "next", "Próxima chave  ·  .", () => Jump(1), 101);
        Glyph(toolbar, "last", "Fim  ·  End", () => Seek(track, clip.Duration, -1), 132);
        position = toolbar.Add(Caption("", 151, 24, Letters, 12), 172, 6);
        toolbar.Add(Caption("Duração (s)", 70, 24, Letters, 12), 329, 6);
        duration = Spinner(toolbar, 402, 7, 76, .01m, 3600, 3, .1m);
        duration.ValueChanged += (_, _) => ResizeClip();
        retime = Flag(toolbar, "Ajustar chaves", 491, 7, 114);
        retime.Checked = true;
        Tips.SetToolTip(retime, "Redimensionar os tempos de todas as chaves quando a duração mudar.");
        undo = Glyph(toolbar, "undo", "Desfazer  ·  Ctrl + Z", () => Restore(false), 624);
        redo = Glyph(toolbar, "redo", "Refazer  ·  Ctrl + Y", () => Restore(true), 655);

        properties.Add(Caption("Propriedades da chave", 200, 26, Letters, 13, true), 11, 3);
        channel = List(properties, clip.EnabledTracks.Select(t => AnimationClip.Labels[t]).ToArray(), 11, 32, 202);
        channel.SelectedIndexChanged += (_, _) =>
        {
            if (!syncing && channel.SelectedIndex >= 0) Seek(clip.EnabledTracks[channel.SelectedIndex], cursor, -1);
        };
        properties.Add(Caption("Tempo (s)", 80, 23, Letters, 12), 11, 64);
        keyTime = Spinner(properties, 94, 64, 119, 0, 3600, 5, 1m / 60);
        properties.Add(Caption("Valor", 80, 23, Letters, 12), 11, 92);
        value = Spinner(properties, 94, 92, 119, -1000000, 1000000, 5, .1m);
        properties.Add(Caption("Transição", 81, 23, Letters, 12), 11, 120);
        interpolation = List(properties, AnimationClip.CurveLabels, 94, 120, 119);
        interpolation.SelectedIndex = 1;
        Tips.SetToolTip(interpolation, "Curva entre a chave atual e a próxima chave da mesma propriedade.");
        keyTime.ValueChanged += (_, _) => { if (!syncing) { if (selected >= 0) EditKey(); else Seek(track, (double)keyTime.Value, -1); } };
        value.ValueChanged += (_, _) => { if (!syncing && selected >= 0) EditKey(); };
        interpolation.SelectedIndexChanged += (_, _) => { if (!syncing && selected >= 0) EditKey(); };
        add = properties.Add(Command("+ Chave", 103, Put, true), 11, 153);
        remove = properties.Add(Command("Remover", 94, DeleteKey), 119, 153);
        properties.Add(Caption("Reprodução", 191, 25, Letters, 13, true), 11, 188);
        automatic = Flag(properties, "Iniciar junto com o objeto", 11, 215, 207);
        loop = Flag(properties, "Repetir", 11, 240, 88);
        pingpong = Flag(properties, "Ida e volta", 106, 240, 106);
        foreach (var flag in new[] { automatic, loop, pingpong })
            flag.CheckedChanged += (_, _) =>
            {
                if (syncing) return;
                Pause(); Remember(); clip.Loop = loop.Checked; clip.PingPong = pingpong.Checked; clip.Auto = automatic.Checked;
            };

        trackTab = tabs.Add(Command("Quadros", 86, () => SetCurves(false)), 6, 4);
        curveTab = tabs.Add(Command("Curvas", 74, () => SetCurves(true)), 94, 4);
        snap = Flag(tabs, "Encaixar em 60 Hz", 180, 5, 135);
        snap.Checked = true;
        snap.CheckedChanged += (_, _) => timeline.Snap = snap.Checked;
        tabs.Add(Command("Enquadrar tudo", 115, () => timeline.Fit()), 323, 4);
        count = tabs.Add(Caption("", 200, 24, Letters, 12), 455, 4);
        projection = List(tabs, ["Vista do editor", "Câmera do jogo", "Enquadrar objeto"], 0, 5, 159);
        projection.SelectedIndex = 0;
        projection.SelectedIndexChanged += (_, _) => QueueFrame();
        status = footer.Add(Caption("", 630, 26, Letters, 12), 11, 5);
        var cancel = footer.Add(Command("Cancelar", 86, () => DialogResult = DialogResult.Cancel), 0, 6);
        cancel.Name = "Cancel"; CancelButton = cancel;
        var ok = footer.Add(Command("Aplicar", 93, () => DialogResult = DialogResult.OK, true), 0, 6);
        ok.Name = "Accept";
        timeline.Seek += Seek;
        timeline.AddKey += Put;
        timeline.RemoveKey += DeleteKey;
        timeline.BeginDrag += Remember;
        timeline.DragKey += (id, t, v) =>
        {
            var key = clip.Keys[id];
            clip.Put(key with { Time = t, Value = v ?? key.Value }, id);
            SelectPosition(track, t, id);
        };
        timeline.Hint += ShowHint;
        timer.Tick += Advance;
        display.Resize += (_, _) => QueueFrame();
        display.Paint += (_, _) => QueueFrame();
        KeyDown += Keyboard;
        Resize += (_, _) => LayoutPanes();
        Shown += (_, _) =>
        {
            LayoutPanes();
            try
            {
                renderer = new SceneRenderer(display.Handle, display.Width, display.Height, Path.Combine(Root, "Shaders"), warp);
                renderer.Warning += s => { pendingError = s; ShowHint(""); };
                DrawFrame();
            }
            catch (Exception ex) { RenderError(ex); }
        };
        LayoutPanes(); SelectPosition(track, 0, clip.At(track, 0)); SetCurves(false);
        timer.Start();
    }

    void LayoutPanes()
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        int lower = Math.Max(154, Math.Min((int)(h * .36), h - 383));
        int top = h - 38 - lower - 34;
        toolbar.SetBounds(0, 0, w, 35);
        undo.Left = w - 67; redo.Left = w - 36;
        properties.SetBounds(0, 37, 225, top - 39);
        display.SetBounds(227, 37, w - 227, top - 39);
        tabs.SetBounds(0, top, w, 32);
        projection.Left = w - 168;
        timeline.SetBounds(0, top + 34, w, lower);
        footer.SetBounds(0, h - 36, w, 36);
        footer.Controls["Cancel"]!.Left = w - 194;
        footer.Controls["Accept"]!.Left = w - 102;
        status.Width = w - 220;
    }

    static ComboBox List(Control owner, string[] items, int x, int y, int width)
    {
        var control = new AuthoringChoice(width);
        control.Items.AddRange(items);
        return owner.Add(control, x, y);
    }
    static NumericUpDown Spinner(Control owner, int x, int y, int w, decimal min, decimal max, int digits, decimal step) =>
        owner.Add(new NumericUpDown
        {
            Minimum = min,
            Maximum = max,
            DecimalPlaces = digits,
            Increment = step,
            Font = Face(12.5f),
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Dark,
            ForeColor = Letters,
            Width = w,
            TextAlign = HorizontalAlignment.Right
        }, x, y);
    static CheckBox Flag(Control owner, string text, int x, int y, int w) =>
        owner.Add(new CheckBox { Text = text, Font = Face(12), ForeColor = Letters, FlatStyle = FlatStyle.Flat, Size = new Size(w, 22) }, x, y);
    static Button Command(string text, int width, Action action, bool main = false)
    {
        var b = Btn(text, width, action);
        b.TabStop = true;
        b.Font = Face(12.5f);
        b.Height = 24;
        b.BackColor = main ? On : Ordinary;
        b.ForeColor = Color.WhiteSmoke;
        b.FlatAppearance.MouseOverBackColor = main ? Hex("#477da8") : Hex("#676767");
        return b;
    }
    Button Glyph(Control owner, string icon, string title, Action command, int x)
    {
        var b = owner.Add(Command("", 30, command), x, 6);
        b.AccessibleName = title;
        Tips.SetToolTip(b, title);
        b.Paint += (_, ev) =>
        {
            var g = ev.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(b.Enabled ? Letters : Hex("#777777"));
            using var pen = new Pen(brush, 1.35f);
            if (icon is "undo" or "redo")
            {
                if (icon == "redo") { g.TranslateTransform(30, 0); g.ScaleTransform(-1, 1); }
                g.DrawArc(pen, 8, 8, 13, 11, 230, 160);
                g.FillPolygon(brush, new Point[] { new(7, 11), new(13, 11), new(10, 5) });
            }
            else if (icon == "play" && playing)
            {
                g.FillRectangle(brush, 10, 6, 3, 12); g.FillRectangle(brush, 17, 6, 3, 12);
            }
            else
            {
                if (icon is "first" or "previous") { g.TranslateTransform(30, 0); g.ScaleTransform(-1, 1); }
                g.FillPolygon(brush, new Point[] { new(11, 6), new(11, 18), new(20, 12) });
                if (icon is "first" or "last") g.FillRectangle(brush, 20, 6, 2, 12);
                if (icon is "previous" or "next") g.DrawLine(pen, 8, 6, 8, 18);
            }
        };
        return b;
    }
    void SetCurves(bool curves)
    {
        timeline.Curves = curves;
        curveTab.BackColor = curves ? On : Dark;
        trackTab.BackColor = curves ? Dark : On;
        timeline.Invalidate();
        ShowHint("");
    }
    void ShowHint(string text)
    {
        status.Text = pendingError ?? (text.Length > 0 ? text :
            timeline.Curves ? "Arraste para ajustar tempo e valor. Shift ignora o encaixe. A roda aproxima e o botão central desloca." :
            "Duplo clique cria uma chave. Arraste a régua para ver a prévia. A roda sobre a lista percorre as propriedades.");
        status.ForeColor = pendingError == null ? Letters : Warn;
    }
    void UpdateHistory()
    {
        undo.Enabled = history.Count > 0;
        redo.Enabled = future.Count > 0;
    }
    Snapshot Take() => new(Document.ToJsonString(), track, cursor, selected);
    void Remember()
    {
        history.Add(Take());
        while (history.Count > 1 && (history.Count > 50 || history.Sum(s => (long)s.Json.Length) > 12 * 1024 * 1024)) history.RemoveAt(0);
        future.Clear(); UpdateHistory();
    }
    void Restore(bool forward)
    {
        Pause();
        var from = forward ? future : history;
        if (from.Count == 0) return;
        (forward ? history : future).Add(Take());
        var old = from[^1]; from.RemoveAt(from.Count - 1);
        timeline.Clip = clip = new AnimationClip(source, JsonNode.Parse(old.Json)!.AsObject());
        SelectPosition(old.Track, old.Time, old.Selected);
    }

    void ResizeClip()
    {
        if (syncing || clip.Duration == (double)duration.Value) return;
        Pause(); Remember();
        var fraction = cursor / clip.Duration;
        clip.Resize((double)duration.Value, retime.Checked);
        double t = retime.Checked ? fraction * clip.Duration : Math.Min(cursor, clip.Duration);
        SelectPosition(track, t, clip.At(track, t));
    }
    void SelectPosition(int channelIndex, double time, int keyIndex)
    {
        cursor = Math.Clamp(time, 0, clip.Duration); track = channelIndex;
        selected = keyIndex;
        syncing = true;
        try
        {
            channel.SelectedIndex = Array.IndexOf(clip.EnabledTracks, track);
            loop.Checked = clip.Loop; pingpong.Checked = clip.PingPong; automatic.Checked = clip.Auto;
            duration.Value = (decimal)clip.Duration;
            keyTime.Maximum = (decimal)clip.Duration;
            keyTime.Value = (decimal)cursor;
            value.Value = Math.Clamp((decimal)clip.Sample(track, cursor), value.Minimum, value.Maximum);
            if (selected >= 0)
            {
                var key = clip.Keys[selected];
                value.Value = (decimal)key.Value;
                interpolation.SelectedIndex = key.Ease;
            }
            add.Text = selected < 0 ? "+ Chave" : "Duplicar";
            remove.Enabled = selected >= 0;
            position.Text = $"{cursor:0.000} s     /     Q {Math.Round(cursor * 60)}";
            count.Text = $"{clip.Keys.Count} chaves   •   {clip.Lane(track).Length} na trilha";
            timeline.SetPosition(track, cursor, selected);
            UpdateHistory();
        }
        finally { syncing = false; }
        QueueFrame();
    }
    void Seek(int channelIndex, double time, int index)
    {
        Pause();
        reverse = false;
        SelectPosition(channelIndex, time, index < 0 ? clip.At(channelIndex, time) : index);
    }
    void Jump(int direction)
    {
        var lane = clip.Lane(track);
        int index = direction > 0 ? lane.FirstOrDefault(i => clip.Keys[i].Time > cursor + 1e-7, -1) :
            lane.LastOrDefault(i => clip.Keys[i].Time < cursor - 1e-7, -1);
        Seek(track, index >= 0 ? clip.Keys[index].Time : direction > 0 ? clip.Duration : 0, index);
    }
    void Commit(AnimationClip.Key key, int index = -1)
    {
        if (index >= 0 && clip.Keys[index] == key) return;
        Pause();
        try
        {
            if (index < 0 && clip.At(key.Track, key.Time) < 0 && clip.Keys.Count >= 10000)
                throw new InvalidDataException("Limite de 10.000 chaves por clipe.");
            Remember();
            index = clip.Put(key, index);
            SelectPosition(key.Track, clip.Keys[index].Time, index);
        }
        catch (InvalidDataException ex) { ShowHint(ex.Message); }
    }
    void EditKey()
    {
        if (selected < 0) return;
        Commit(new(track, (double)keyTime.Value, (double)value.Value, interpolation.SelectedIndex), selected);
    }
    void Put()
    {
        if (selected >= 0)
        {
            double dt = 1.0 / 60;
            var occupied = new HashSet<long>(clip.Lane(track).Select(i => (long)Math.Round(clip.Keys[i].Time * 60)));
            for (int i = 1; i <= occupied.Count + 1; i++)
                foreach (int direction in new[] { 1, -1 })
                {
                    double t = cursor + direction * i * dt;
                    if (t < 0 || t > clip.Duration || occupied.Contains((long)Math.Round(t * 60))) continue;
                    Commit(clip.Keys[selected] with { Time = t });
                    return;
                }
            ShowHint("Não há quadros livres para duplicar. Aumente a duração do clipe."); return;
        }
        Commit(new(track, cursor, (double)value.Value, interpolation.SelectedIndex));
    }
    void DeleteKey()
    {
        if (selected < 0) return;
        Pause(); Remember(); clip.Remove(selected); SelectPosition(track, cursor, clip.At(track, cursor));
    }
    void Toggle()
    {
        if (playing) { Pause(); return; }
        elapsed = clip.PingPong && reverse && cursor > 0 ? 2 * clip.Duration - cursor :
            cursor >= clip.Duration && !clip.PingPong ? 0 : cursor;
        playing = true;
        clock.Restart();
        play.BackColor = On;
        play.Invalidate();
    }
    void Pause()
    {
        if (!playing) return;
        playing = false; clock.Stop();
        play.BackColor = Ordinary;
        play.Invalidate();
    }
    void QueueFrame() => renderPending = true;
    void Advance(object? sender, EventArgs e)
    {
        if (playing)
        {
            var state = clip.Cursor(elapsed + clock.Elapsed.TotalSeconds);
            reverse = state.Reverse;
            SelectPosition(track, state.Time, -1);
            if (state.Ended) Pause();
        }
        if (renderPending) DrawFrame();
    }
    JsonObject FocusLens()
    {
        var transform = SceneData.Transform(target);
        var item = target;
        for (int i = 0; i < 64 && preview.Item("entities", item.S("parent")) is { } parent; i++)
        {
            transform *= SceneData.Transform(parent); item = parent;
        }
        bool flat = preview.S("mode") == "2D";
        float pitch = flat ? 0 : -22, yaw = flat ? 0 : 33;
        var orientation = Quaternion.CreateFromYawPitchRoll(yaw * MathF.PI / 180, pitch * MathF.PI / 180, 0);
        float scale = Math.Max(.1f, Math.Max(new Vector3(transform.M11, transform.M12, transform.M13).Length(), Math.Max(new Vector3(transform.M21, transform.M22, transform.M23).Length(), new Vector3(transform.M31, transform.M32, transform.M33).Length())));
        var eye = transform.Translation + Vector3.Transform(Vector3.UnitZ * (2.3f * scale + 2), orientation);
        return new JsonObject
        {
            ["position"] = new JsonArray(eye.X, eye.Y, eye.Z),
            ["rotation"] = new JsonArray(pitch, yaw, 0),
            ["camera"] = new JsonObject { ["projection"] = flat ? "orthographic" : "perspective", ["fov"] = 55, ["size"] = scale * 2.3 }
        };
    }

    void DrawFrame()
    {
        renderPending = false;
        if (renderer == null || display.Width < 2 || display.Height < 2 || WindowState == FormWindowState.Minimized) return;
        try
        {
            if (display.Size != new Size(renderer.Width, renderer.Height)) renderer.Resize(display.Width, display.Height);
            clip.Preview(target, cursor);
            lens = projection.SelectedIndex switch { 1 => null, 2 => FocusLens(), _ => editorLens };
            renderer.Render(project, preview, cursor, null, lens);
        }
        catch (Exception ex) { RenderError(ex); }
    }
    void RenderError(Exception ex)
    {
        pendingError = "Prévia indisponível   •   " + ex.Message;
        renderer?.Dispose(); renderer = null;
        ShowHint("");
    }

    void Keyboard(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.Z) Restore(false);
        else if (e.Control && e.KeyCode == Keys.Y) Restore(true);
        else if (e.Control && e.KeyCode == Keys.S) DialogResult = DialogResult.OK;
        else if (e.KeyCode == Keys.Space) Toggle();
        else if (e.KeyCode == Keys.F) projection.SelectedIndex = 2;
        else if (ActiveControl is NumericUpDown or ComboBox) return;
        else if (e.Control && e.KeyCode == Keys.C && selected >= 0) clipboard = clip.Keys[selected];
        else if (e.Control && e.KeyCode == Keys.V && clipboard is { } copy)
            Commit(copy with { Time = cursor, Track = track }, selected);
        else if (e.Control && e.KeyCode == Keys.D && selected >= 0) Put();
        else if (e.KeyCode == Keys.Delete) DeleteKey();
        else if (e.KeyCode == Keys.Home) Seek(track, 0, -1);
        else if (e.KeyCode == Keys.End) Seek(track, clip.Duration, -1);
        else if (e.KeyCode == Keys.Left) Seek(track, Math.Max(0, cursor - 1.0 / 60), -1);
        else if (e.KeyCode == Keys.Right) Seek(track, Math.Min(clip.Duration, cursor + 1.0 / 60), -1);
        else if (e.KeyCode == Keys.Oemcomma) Jump(-1);
        else if (e.KeyCode == Keys.OemPeriod) Jump(1);
        else return;
        e.SuppressKeyPress = true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose(); renderer?.Dispose(); renderer = null;
        }
        base.Dispose(disposing);
    }
}
