// SPDX-License-Identifier: MIT
using System.Numerics;
using Timer = System.Windows.Forms.Timer;
namespace Somnium.Windows;

internal sealed class LevelWindow : Form
{
    readonly JsonObject project, scene, example;
    readonly JsonObject[] parents;
    readonly bool warp;
    readonly DirectView surface = new() { Size = new Size(500, 376), Visible = false };
    readonly PictureBox preview = new() { Size = new Size(500, 376), BackColor = Chrome.Split, Cursor = Cursors.SizeWE };
    readonly Label metric = Caption("", 495, 26, Chrome.Light, 12.5f);
    readonly Label note = Caption("", 595, 33, Chrome.Quiet, 12);
    readonly Label labelSize = Caption("", 90, 23, Chrome.Text, 12.5f, true);
    readonly ListBox members = new()
    {
        DrawMode = DrawMode.OwnerDrawFixed,
        BackColor = Chrome.Body,
        ForeColor = Chrome.Text,
        Size = new Size(409, 165),
        Font = Face(13),
        ItemHeight = 27,
        BorderStyle = BorderStyle.None,
        SelectionMode = SelectionMode.MultiExtended,
        IntegralHeight = false
    };
    readonly EditorChoice group = new(412), assignment = new(188);
    readonly NumericUpDown count, size;
    readonly NumericUpDown[] numbers = new NumericUpDown[6];
    readonly Label[] labels = new Label[6], units = new Label[6];
    readonly LevelStrip strip = new();
    readonly Timer redraw = new() { Interval = 24 };
    readonly Button apply, remove;
    readonly CheckBox orthographic;
    SceneRenderer? renderer;
    bool changing, dirty;
    int last, dragX;
    float yaw = 26, oldYaw;
    float fraction = .72f;
    internal LevelDraft Draft { get; private set; } = null!;
    internal bool RemoveGroup { get; private set; }
    internal int ActiveLevel { get; private set; }
    internal int Triangles => renderer!.TriangleCount;
    internal int HiddenObjects => renderer!.HiddenByDetail;
    internal int ShadowCalls => renderer!.ShadowBatches;

    internal LevelWindow(JsonObject project, JsonObject scene, JsonObject[] parents, string initial, JsonObject example, bool warp)
    {
        this.project = project; this.scene = scene; this.parents = parents; this.example = example; this.warp = warp;
        Text = "Níveis de detalhe   ·   Somnium"; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog; KeyPreview = true; MinimizeBox = MaximizeBox = false;
        ClientSize = new(962, 616); StartPosition = FormStartPosition.CenterParent;
        Font = Face(13); BackColor = Chrome.Head; ForeColor = Chrome.Text;
        Label Title(string title, int x, int y, int w, int px = 13, bool bold = false) =>
            this.Add(Caption(title, w, 25, bold ? Chrome.Light : Chrome.Text, px, bold), x, y);
        Button ActionAt(string text, int x, int y, int w, Action click, bool primary = false)
        {
            var b = this.Add(Btn(text, w, click), x, y); b.Height = 28; b.TabStop = true;
            b.Font = Face(12.5f, primary); b.BackColor = primary ? Chrome.Blue : Chrome.Row; b.ForeColor = Chrome.Light; return b;
        }
        NumericUpDown Value(string description, int x, int y, int width, decimal min, decimal max, int digits)
        {
            return this.Add(new NumericUpDown
            {
                Width = width,
                BackColor = Chrome.Field,
                ForeColor = Chrome.Light,
                Font = Face(13),
                Minimum = min,
                Maximum = max,
                Increment = digits == 0 ? 1 : digits == 3 ? .1m : .5m,
                BorderStyle = BorderStyle.FixedSingle,
                AccessibleName = description,
                DecimalPlaces = digits
            }, x, y);
        }
        Title("Níveis de detalhe", 15, 10, 235, 16, true);
        Title("Grupo", 15, 43, 144, 13, true);
        this.Add(group, 16, 72); group.AccessibleName = "Grupo de objetos";
        group.Items.Add("+   Exemplo   /   Pinheiro");
        foreach (var parent in parents) group.Items.Add(parent.S("name") + (parent["lodGroup"] == null ? "" : "    ·    LOD"));
        Title("Altura local", 15, 108, 105);
        size = Value("Altura local", 121, 110, 117, .001m, 100000, 3);
        Title("Níveis", 268, 108, 70); count = Value("Quantidade de níveis", 351, 110, 76, 1, 6, 0);
        Title("Altura mínima na tela", 15, 145, 309, 13, true);
        for (int i = 0; i < 6; i++)
        {
            int x = 16 + i % 3 * 140, y = 174 + i / 3 * 57;
            labels[i] = Title("LOD " + i, x, y, 130, 12, true); labels[i].ForeColor = LevelStrip.Colors[i];
            numbers[i] = Value("Altura mínima do LOD " + i, x, y + 25, 92, 0, 100, 1);
            units[i] = Title("%", x + 95, y + 22, 22, 12); int index = i;
            numbers[i].ValueChanged += (_, _) =>
            {
                if (changing) return;
                Draft.SetLimit(index, (float)numbers[index].Value / 100);
                SetFields(); Changed();
            };
        }
        Title("Filhos diretos", 15, 298, 200, 13, true);
        this.Add(members, 17, 328); members.AccessibleName = "Objetos do grupo";
        members.DrawItem += DrawMember;
        members.SelectedIndexChanged += (_, _) => ChooseAssignment();
        Title("Atribuir à seleção", 15, 502, 207, 12);
        this.Add(assignment, 239, 503); assignment.AccessibleName = "Nível da seleção";
        assignment.SelectionChangeCommitted += (_, _) =>
        {
            if (assignment.SelectedIndex < 0) return;
            AssignSelected(assignment.SelectedIndex - 1);
        };
        Title("Prévia isolada", 446, 10, 237, 14, true);
        orthographic = this.Add(new CheckBox { Text = "Ortográfica", Size = new Size(102, 22), Font = Face(12.5f) }, 738, 12);
        orthographic.CheckedChanged += (_, _) => Schedule();
        ActionAt("Enquadrar", 852, 8, 94, () => { fraction = .72f; yaw = 26; Schedule(); });
        this.Add(preview, 447, 44);
        this.Add(metric, 447, 422);
        Title("Arraste a régua ou use a roda para mudar a distância.", 447, 457, 402, 12);
        this.Add(labelSize, 855, 457);
        this.Add(strip, 447, 486);
        strip.Moved = value => { fraction = value; Schedule(); };
        preview.MouseWheel += (_, e) => { fraction = Math.Clamp(fraction * MathF.Pow(1.13f, e.Delta / 120f), .001f, 1.6f); Schedule(); };
        preview.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) { dragX = e.X; oldYaw = yaw; preview.Capture = true; } };
        preview.MouseMove += (_, e) => { if (preview.Capture) { yaw = oldYaw + (e.X - dragX) * .6f; Schedule(); } };
        preview.MouseUp += (_, _) => preview.Capture = false;
        this.Add(new Panel { Size = new(932, 1), BackColor = Chrome.Split }, 15, 554);
        this.Add(note, 15, 569);
        remove = ActionAt("Remover grupo", 600, 571, 124, () => { RemoveGroup = true; DialogResult = DialogResult.OK; });
        var cancel = ActionAt("Cancelar", 732, 571, 92, () => DialogResult = DialogResult.Cancel);
        cancel.DialogResult = DialogResult.Cancel; CancelButton = cancel;
        apply = ActionAt("Aplicar", 832, 571, 114, () => DialogResult = DialogResult.OK, true);
        size.ValueChanged += (_, _) => { if (!changing) { Draft.Group["size"] = (double)size.Value; Changed(); } };
        count.ValueChanged += (_, _) => { if (!changing) { Draft.SetCount((int)count.Value); SetFields(); ChooseAssignment(); Changed(); } };
        group.SelectionChangeCommitted += (_, _) =>
        {
            if (dirty && MessageBox.Show(this, "Descartar os ajustes e trocar o grupo em edição?", Text, MessageBoxButtons.YesNo) != DialogResult.Yes)
            {
                group.SelectedIndex = last; return;
            }
            SwitchGroup(group.SelectedIndex);
        };
        redraw.Tick += (_, _) => { redraw.Stop(); RenderPreview(); };
        KeyDown += (_, e) => { if (e.Control && e.KeyCode == Keys.Enter && apply.Enabled) { e.SuppressKeyPress = true; DialogResult = DialogResult.OK; } };
        Shown += (_, _) => RenderPreview();
        SwitchGroup(1 + Array.FindIndex(parents, e => e.S("id") == initial));
    }

    internal void SwitchGroup(int at)
    {
        last = at; group.SelectedIndex = at; dirty = false;
        Draft = new LevelDraft(at == 0 ? example : scene, at == 0 ? example.Objects("entities").First() : parents[at - 1], at == 0);
        remove.Visible = at != 0 && Draft.Original["lodGroup"] != null;
        apply.Text = at == 0 ? "Inserir exemplo" : "Aplicar";
        SetFields();
        members.BeginUpdate(); members.Items.Clear();
        foreach (var obj in Draft.Children) members.Items.Add(obj.S("name"));
        members.EndUpdate(); members.SelectedIndex = members.Items.Count > 0 ? 0 : -1; ChooseAssignment();
        Schedule();
    }
    void SetFields()
    {
        changing = true;
        count.Value = Draft.Heights.Count; size.Value = Math.Clamp((decimal)Draft.Group.N("size", 1), .001m, 100000);
        for (int i = 0; i < 6; i++)
        {
            bool active = i < Draft.Heights.Count; units[i].Visible = labels[i].Visible = numbers[i].Visible = active;
            if (active)
            {
                numbers[i].Value = Math.Clamp((decimal)Draft.Threshold(i) * 100, 0, 100);
                labels[i].Text = "LOD " + i + "    ·    " + Draft.Children.Count(x => x["lodIndex"] != null && x.N("lodIndex") == i);
            }
        }
        changing = false;
    }
    void ChooseAssignment()
    {
        if (assignment.Items.Count != Draft.Heights.Count + 1)
        {
            assignment.Items.Clear(); assignment.Items.Add("Sempre visível");
            for (int i = 0; i < Draft.Heights.Count; i++) assignment.Items.Add("LOD " + i);
        }
        var values = members.SelectedIndices.Cast<int>().Select(Draft.Level).Distinct().ToArray();
        assignment.SelectedIndex = values.Length == 1 && values[0] < Draft.Heights.Count ? values[0] + 1 : -1;
        assignment.Enabled = values.Length > 0;
    }
    internal void AssignSelected(int level)
    {
        foreach (int i in members.SelectedIndices) Draft.SetLevel(i, level);
        SetFields(); ChooseAssignment(); Changed();
    }
    void Changed() { dirty = true; members.Invalidate(); Schedule(); }
    void Schedule() { if (Visible && !IsDisposed) redraw.Start(); }
    void DrawMember(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Draft.Children.Length) return;
        int level = Draft.Level(e.Index);
        var rect = e.Bounds;
        using var b = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? Chrome.Blue : e.Index % 2 == 0 ? Chrome.Body : Chrome.Row);
        e.Graphics.FillRectangle(b, rect);
        using var tag = new SolidBrush(level < 0 ? Chrome.Quiet : LevelStrip.Colors[level]);
        e.Graphics.FillRectangle(tag, rect.Left + 7, rect.Top + 8, 10, 10);
        PaintText(e.Graphics, members.Items[e.Index]!.ToString()!, new(rect.Left + 23, rect.Top, rect.Width - 121, rect.Height), 12.5f, Chrome.Light);
        PaintText(e.Graphics, level < 0 ? "Sempre" : "LOD " + level, new(rect.Right - 84, rect.Top, 82, rect.Height), 12, Chrome.Light, true);
    }
    internal void RenderPreview(float? ratio = null)
    {
        try
        {
            if (ratio != null) fraction = Math.Clamp((float)ratio, .001f, 1.6f);
            renderer ??= new SceneRenderer(surface.Handle, surface.Width, surface.Height, Path.Combine(Root, "Shaders"), warp);
            var obj = Draft.Members[0]; var center = SceneData.Vec(obj["position"]);
            var scale = Vector3.Abs(SceneData.Vec(obj["scale"], Vector3.One));
            float reference = (float)Draft.Group.N("size") * MathF.Max(.001f, MathF.Max(scale.X, MathF.Max(scale.Y, scale.Z)));
            const float tilt = -11;
            var q = Quaternion.CreateFromYawPitchRoll(yaw * MathF.PI / 180, tilt * MathF.PI / 180, 0);
            var distance = orthographic.Checked ? reference * 3 : reference / (2 * fraction * MathF.Tan(25 * MathF.PI / 180));
            var pos = center + Vector3.Transform(new Vector3(0, 0, distance), q);
            var camera = new JsonObject
            {
                ["position"] = new JsonArray(pos.X, pos.Y, pos.Z),
                ["rotation"] = new JsonArray(tilt, yaw, 0),
                ["camera"] = new JsonObject { ["projection"] = orthographic.Checked ? "orthographic" : "perspective", ["size"] = reference / fraction, ["fov"] = 50 }
            };
            renderer.Render(project, Draft.Scene, 0, null, camera);
            using var old = preview.Image; preview.Image = renderer.Capture();
            var selected = renderer.Levels[Draft.Id]; ActiveLevel = selected.Index;
            string title = ActiveLevel < 0 ? "Oculto" : "LOD " + ActiveLevel;
            metric.Text = $"{title}    ·    {renderer.TriangleCount:N0} triângulos    ·    {renderer.HiddenByDetail} objetos ocultos    ·    Direct3D 12";
            strip.Display(Draft, selected.Fraction);
            labelSize.Text = selected.Fraction.ToString("P1", CultureInfo.CurrentCulture);
            var unused = Enumerable.Range(0, Draft.Heights.Count).Where(i => !Draft.Children.Any(c => c.N("lodIndex", -1) == i)).ToArray();
            note.Text = unused.Length > 0 ? "Faixas sem filhos atribuídos   ·   " + string.Join(", ", unused.Select(i => "LOD " + i)) :
                Draft.Example ? "O exemplo será inserido na origem da cena. Arraste a imagem para girar." : "A seleção de detalhe afeta o desenho. Física e scripts continuam ativos.";
            note.ForeColor = unused.Length > 0 ? Warn : Chrome.Quiet; apply.Enabled = true;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidDataException or IOException or InvalidOperationException)
        {
            note.Text = ex.Message; note.ForeColor = Warn; apply.Enabled = false;
        }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { redraw.Dispose(); renderer?.Dispose(); surface.Dispose(); preview.Image?.Dispose(); }
        base.Dispose(disposing);
    }
}

internal sealed class LevelStrip : Control
{
    internal static readonly Color[] Colors = [Hex("#76C28E"), Hex("#54A1DE"), Hex("#CB94D9"), Hex("#EAB366"), Hex("#69CFC5"), Hex("#DA8787")];
    internal Action<float>? Moved;
    float[] limits = []; float current;
    internal LevelStrip() { Size = new Size(500, 54); DoubleBuffered = true; Cursor = Cursors.SizeWE; AccessibleName = "Distância da câmera de prévia"; }
    internal void Display(LevelDraft data, float value)
    {
        limits = Enumerable.Range(0, data.Heights.Count).Select(data.Threshold).ToArray();
        current = value; Invalidate();
    }
    int X(float value) => Math.Clamp((int)((1 - MathF.Sqrt(MathF.Max(value, 0))) * (Width - 2)), 1, Width - 2);
    protected override void OnPaint(PaintEventArgs e)
    {
        int start = 0;
        for (int i = 0; i <= limits.Length; i++)
        {
            int end = i == limits.Length ? Width : X(limits[i]);
            var color = i == limits.Length ? Hex("#875050") : Colors[i];
            using var b = new SolidBrush(color);
            if (end - start > 1) e.Graphics.FillRectangle(b, start, 12, end - start - 1, 28);
            if (end - start > 39) PaintText(e.Graphics, i == limits.Length ? "Oculto" : "LOD " + i, new(start, 12, end - start, 28), 11.5f,
                i == limits.Length ? Chrome.Light : Chrome.Head, true, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
            start = end;
        }
        int x = X(current);
        e.Graphics.DrawLine(Pens.Black, x + 1, 10, x + 1, 43); e.Graphics.DrawLine(Pens.White, x, 9, x, 44);
        e.Graphics.FillPolygon(Brushes.White, new Point[] { new(x - 6, 3), new(x + 6, 3), new(x, 12) });
    }
    void MoveTo(int x) { float t = 1 - Math.Clamp(x / (float)Width, 0, 1); Moved?.Invoke(Math.Max(.001f, t * t)); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Capture = true; MoveTo(e.X); } }
    protected override void OnMouseMove(MouseEventArgs e) { if (Capture) MoveTo(e.X); }
    protected override void OnMouseUp(MouseEventArgs e) { Capture = false; }
}
