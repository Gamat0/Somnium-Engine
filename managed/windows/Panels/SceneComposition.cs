// SPDX-License-Identifier: MIT
using Timer = System.Windows.Forms.Timer;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenComposition()
    {
        if (!CanEdit) return;
        if (!project.Objects("scenes").Any(o => o != scene && o.S("mode") == scene.S("mode")))
        {
            Log("Crie outra cena " + scene.S("mode") + " em Cena > Nova cena e volte à principal para compor os objetos.");
            return;
        }
        using var window = new CompositionWindow(project, scene, lens, warp);
        if (window.ShowDialog(this) == DialogResult.OK) ApplyComposition(window.Draft);
    }
    void ApplyComposition(JsonObject draft)
    {
        var links = draft["additive"] as JsonArray;
        if (draft.S("id") != scene.S("id")) throw new InvalidDataException("A cena principal mudou.");
        if (JsonNode.DeepEquals(links, scene["additive"])) return;
        Change(() =>
        {
            if (links == null || links.Count == 0) scene.Remove("additive");
            else scene["additive"] = links.DeepClone();
        });
        Log((links?.Count ?? 0) + " cenas aditivas na composição de " + scene.S("name") + ". Ctrl+Z desfaz.");
    }
}

internal sealed class CompositionWindow : Form
{
    readonly JsonObject project;
    internal readonly JsonObject Draft;
    readonly JsonObject? lens;
    readonly JsonObject[] available;
    readonly ListBox scenes = new()
    {
        DrawMode = DrawMode.OwnerDrawFixed,
        IntegralHeight = false,
        Size = new Size(337, 235),
        ItemHeight = 39,
        BorderStyle = BorderStyle.None,
        BackColor = Chrome.Body,
        ForeColor = Chrome.Light,
        Font = Face(13),
        AccessibleName = "Cenas do projeto"
    };
    readonly PictureBox frame = new() { Size = new Size(565, 318), BackColor = Chrome.Split };
    readonly DirectView port = new() { Visible = false, Size = new Size(565, 318) };
    readonly bool warp;
    readonly Label summary = Caption("", 564, 22, Chrome.Text, 12);
    readonly Label hint = Caption("", 684, 44, Chrome.Quiet, 12.5f);
    readonly Button toggle, up, down, apply;
    readonly NumericUpDown[] coordinates = new NumericUpDown[3];
    readonly EditorChoice camera = new(165);
    readonly Timer redraw = new() { Interval = 30 };
    SceneRenderer? gpu;
    bool changing;
    JsonArray Links => Draft["additive"]!.AsArray();
    JsonObject? Selected => scenes.SelectedIndex < 0 ? null : available[scenes.SelectedIndex];
    JsonObject? Link(JsonObject? obj) => obj == null ? null : Draft.Objects("additive").FirstOrDefault(a => a.S("scene") == obj.S("id"));
    internal int Calls => gpu?.DrawCount ?? 0;
    internal int Lights => gpu?.LocalLightCount ?? 0;
    internal int Count => Draft.A("entities").Count + available.Where(o => Link(o) != null).Sum(o => o.A("entities").Count);
    internal CompositionWindow(JsonObject project, JsonObject scene, JsonObject? lens, bool warp)
    {
        this.project = project; this.lens = lens; this.warp = warp;
        Draft = scene.DeepClone().AsObject(); Draft["additive"] ??= new JsonArray();
        available = project.Objects("scenes").Where(o => o.S("id") != scene.S("id") && o.S("mode") == scene.S("mode")).ToArray();
        Text = "Composição de cenas   ·   Somnium"; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog; MinimizeBox = MaximizeBox = false; KeyPreview = true;
        BackColor = Chrome.Head; ForeColor = Chrome.Text; ClientSize = new(954, 539); StartPosition = FormStartPosition.CenterParent;
        Font = Face(13);
        Label Title(string label, int x, int y, int w, int px = 13, bool bold = false) =>
            this.Add(Caption(label, w, 25, bold ? Chrome.Light : Chrome.Text, px, bold), x, y);
        Button ActionAt(string title, int x, int y, int width, Action action, bool primary = false)
        {
            var b = this.Add(Btn(title, width, action), x, y);
            b.BackColor = primary ? Chrome.Blue : Chrome.Row; b.ForeColor = Chrome.Light;
            b.Font = Face(12.5f, primary); b.Height = 28; b.TabStop = true; return b;
        }
        Title("Composição de cenas", 15, 12, 307, 16, true);
        Title("Principal    /    " + scene.S("name"), 16, 51, 336, 13, true);
        Title("Cenas " + scene.S("mode") + " do projeto", 16, 85, 331, 12);
        this.Add(scenes, 17, 114); scenes.DrawItem += DrawEntry;
        scenes.SelectedIndexChanged += (_, _) => ShowSelection();
        scenes.MouseDoubleClick += (_, e) => { if (scenes.IndexFromPoint(e.Location) >= 0) Toggle(); };
        scenes.KeyDown += (_, e) => { if (e.KeyCode == Keys.Space) { e.SuppressKeyPress = true; Toggle(); } };
        toggle = ActionAt("Adicionar à cena", 17, 357, 191, Toggle);
        up = ActionAt("Subir", 213, 357, 69, () => MoveLink(-1));
        down = ActionAt("Descer", 287, 357, 67, () => MoveLink(1));
        Title("Deslocamento das raízes", 16, 394, 327, 12);
        for (int i = 0; i < 3; i++)
        {
            int x = 17 + i * 114;
            Title("XYZ"[i].ToString(), x, 420, 19, 12, true).ForeColor = Hex(new[] { "#f69390", "#9cd691", "#85baf6" }[i]);
            var field = this.Add(new NumericUpDown
            {
                BackColor = Chrome.Field,
                ForeColor = Chrome.Light,
                Font = Face(13),
                Minimum = -1000000,
                Maximum = 1000000,
                Increment = .25m,
                DecimalPlaces = 3,
                Width = 88,
                BorderStyle = BorderStyle.FixedSingle,
                AccessibleName = "Deslocamento " + "XYZ"[i]
            }, x + 20, 422);
            int axis = i; coordinates[i] = field;
            field.ValueChanged += (_, _) =>
            {
                if (changing || Link(Selected) is not JsonObject link) return;
                link["offset"]![axis] = (double)field.Value; Schedule();
            };
        }
        Title("Prévia da composição", 371, 48, 252, 14, true);
        this.Add(camera, 773, 50); camera.AccessibleName = "Câmera de prévia";
        camera.Items.Add("Câmera de jogo");
        if (lens != null) camera.Items.Add("Vista de edição");
        camera.SelectedIndex = 0; camera.SelectedIndexChanged += (_, _) => Schedule();
        this.Add(frame, 373, 85); this.Add(summary, 372, 413);
        this.Add(new Panel { Size = new(920, 1), BackColor = Chrome.Split }, 17, 465);
        this.Add(hint, 16, 477);
        var cancel = ActionAt("Cancelar", 719, 487, 102, () => DialogResult = DialogResult.Cancel);
        cancel.DialogResult = DialogResult.Cancel; CancelButton = cancel;
        apply = ActionAt("Aplicar", 828, 487, 108, () => { if (ValidateLinks()) DialogResult = DialogResult.OK; }, true);
        foreach (var part in available) scenes.Items.Add(part.S("name"));
        if (available.Length > 0) scenes.SelectedIndex = 0;
        ShowSelection();
        redraw.Tick += (_, _) => RenderNow();
        Shown += (_, _) => RenderNow();
        KeyDown += (_, e) => { if (e.Control && e.KeyCode == Keys.Enter && apply.Enabled && ValidateLinks()) { DialogResult = DialogResult.OK; e.SuppressKeyPress = true; } };
    }
    internal void SelectPart(string id) => scenes.SelectedIndex = Array.FindIndex(available, o => o.S("id") == id);
    internal void Offset(int axis, decimal value) => coordinates[axis].Value = value;
    void ShowSelection()
    {
        changing = true;
        var item = Link(Selected);
        for (int i = 0; i < 3; i++)
        {
            coordinates[i].Enabled = item != null;
            coordinates[i].Value = item == null ? 0 : (decimal)SceneData.Number(item["offset"]?[i]);
        }
        toggle.Text = item == null ? "Adicionar à cena" : "Retirar da composição";
        toggle.Enabled = Selected != null && (item != null || Links.Count < 32);
        up.Enabled = item != null && item.GetElementIndex() > 0;
        down.Enabled = item != null && item.GetElementIndex() < Links.Count - 1;
        scenes.Invalidate(); changing = false;
    }
    internal void Toggle()
    {
        if (Selected == null) return;
        if (Link(Selected) is JsonObject item) Links.Remove(item);
        else if (Links.Count < 32) Links.Add(new JsonObject { ["scene"] = Selected.S("id"), ["offset"] = new JsonArray(0, 0, 0) });
        ShowSelection(); Schedule();
    }
    internal void MoveLink(int step)
    {
        if (Link(Selected) is not JsonObject item) return;
        int index = Math.Clamp(item.GetElementIndex() + step, 0, Links.Count - 1);
        Links.Remove(item); Links.Insert(index, item);
        ShowSelection(); Schedule();
    }
    void DrawEntry(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= available.Length) return;
        var rect = e.Bounds; var obj = available[e.Index]; var link = Link(obj);
        using var b = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? Chrome.Blue : e.Index % 2 == 0 ? Chrome.Body : Chrome.Row);
        e.Graphics.FillRectangle(b, rect);
        var ink = link == null ? Chrome.Quiet : Hex("#a4ecbd");
        PaintText(e.Graphics, link == null ? "—" : (link.GetElementIndex() + 1).ToString("00"), new(7, rect.Y, 31, rect.Height), 13, ink, true);
        PaintText(e.Graphics, obj.S("name"), new(43, rect.Y + 1, rect.Width - 47, 20), 13, Chrome.Light, true);
        PaintText(e.Graphics, obj.A("entities").Count + " objetos    ·    " + (link == null ? "disponível" : "carregamento aditivo"),
            new(43, rect.Y + 20, rect.Width - 47, 17), 11.5f, link == null ? Chrome.Quiet : Chrome.Text);
    }
    void Schedule() { if (Visible && !IsDisposed) redraw.Start(); }
    bool ValidateLinks()
    {
        var sources = available.Where(o => Link(o) != null).Append(Draft);
        int volumes = sources.Sum(o => (o["volumes"] as JsonArray)?.Count ?? 0);
        if (volumes > 16)
        {
            hint.Text = $"A composição reúne {volumes} volumes. Remova vínculos até chegar ao limite de 16.";
            hint.ForeColor = Warn; apply.Enabled = false; return false;
        }
        int lua = sources.Sum(o => o.Objects("entities").Count(e => e["script"] != null && e.B("active", true)));
        if (Count > 8192 || lua > 128)
        {
            hint.Text = "A composição ultrapassa o limite de 8.192 objetos ou 128 scripts Lua ativos.";
            hint.ForeColor = Warn; apply.Enabled = false; return false;
        }
        hint.Text = $"O céu, a gravidade e a câmera vêm da cena principal. A composição usa {volumes} de 16 volumes. Edite objetos e perfis na cena de origem.";
        hint.ForeColor = Chrome.Quiet; apply.Enabled = true; return true;
    }
    internal void RenderNow()
    {
        redraw.Stop();
        if (!ValidateLinks()) return;
        try
        {
            gpu ??= new SceneRenderer(port.Handle, frame.Width, frame.Height, Path.Combine(Root, "Shaders"), warp);
            gpu.Render(project, Draft, 0, null, camera.SelectedIndex == 1 ? lens : null);
            using var old = frame.Image; frame.Image = gpu.Capture();
            summary.Text = $"{Links.Count + 1} cenas    ·    {Count:N0} objetos    ·    {gpu.ColorBatches} lotes    ·    {gpu.LocalLightCount} luzes locais    ·    Direct3D 12";
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or InvalidDataException or ArgumentException)
        {
            hint.Text = ex.Message; hint.ForeColor = Warn; apply.Enabled = false;
        }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { redraw.Dispose(); gpu?.Dispose(); port.Dispose(); frame.Image?.Dispose(); }
        base.Dispose(disposing);
    }
}
