// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    int editLayers = 65535;
    static int LayerIndex(JsonObject obj) => Math.Clamp((int)obj.N("renderLayer"), 0, 15);
    static string DefaultLayerName(int i) => i == 0 ? "Padrão" : "Camada " + i;
    string LayerName(int i) => project["layerNames"] is JsonArray list && list.Count == 16 ?
        list[i]?.ToString() ?? DefaultLayerName(i) : DefaultLayerName(i);
    string MaskLabel(int mask) => mask switch
    {
        0 => "Nenhuma",
        65535 => "Todas",
        _ => string.Join(", ", Enumerable.Range(0, 16).Where(i => (mask & (1 << i)) != 0).Select(LayerName))
    };
    void SetObjectLayer(IEnumerable<JsonObject> objects, int i)
    {
        var targets = objects.Where(o => o.Root == project && LayerIndex(o) != i).ToArray();
        if (targets.Length == 0 || i is < 0 or > 15) return;
        Change(() => { foreach (var o in targets) o["renderLayer"] = i; });
    }
    void ObjectLayerMenu(JsonObject[] objects)
    {
        var list = new List<(string, Action)>();
        foreach (int i in Enumerable.Range(0, 16))
        {
            string tick = objects.All(o => LayerIndex(o) == i) ? "✓  " : "     ";
            list.Add((tick + i.ToString("00") + "    " + LayerName(i), () => SetObjectLayer(objects, i)));
        }
        list.Add(("Editar camadas…", OpenLayers)); MenuAt(list);
    }
    void LayerCameraMenu(JsonObject obj, string property = "cullingMask")
    {
        if (obj["camera"] is not JsonObject camera || !CanEdit) return;
        int mask = (int)camera.N(property, 65535);
        void Set(int value)
        {
            if (value != mask && obj.Root == project) Change(() => camera[property] = value);
        }
        var list = new List<(string, Action)> { ("Todas", () => Set(65535)), ("Nenhuma", () => Set(0)) };
        foreach (int i in Enumerable.Range(0, 16))
            list.Add((((mask & (1 << i)) != 0 ? "✓  " : "     ") + LayerName(i), () => Set(mask ^ (1 << i))));
        if (property == "cullingMask") list.Add(("Editar camadas…", () => EditLayers(obj.S("id"))));
        MenuAt(list);
    }
    void OpenLayers() => EditLayers(ActiveEntity?["camera"] != null ? selected : scene.S("camera"));
    void EditLayers(string camera)
    {
        if (!CanEdit) return;
        var names = Enumerable.Range(0, 16).Select(LayerName).ToArray();
        using var dialog = new LayerWindow(names, scene, editLayers, camera);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        ApplyLayers(names, dialog);
        if (dialog.FilterIndex >= 0) FilterLayer(dialog.FilterIndex);
        view.Focus();
    }
    void ApplyLayers(string[] before, LayerWindow dialog)
    {
        var names = dialog.Names;
        bool renamed = !before.SequenceEqual(names);
        var edits = scene.Objects("entities").Where(e => e["camera"] != null && dialog.Masks.TryGetValue(e.S("id"), out int value)
            && value != e["camera"].N("cullingMask", 65535)).ToArray();
        editLayers = dialog.VisibleMask;
        if (renamed || edits.Length > 0) Change(() =>
        {
            if (renamed) project["layerNames"] = JsonSerializer.SerializeToNode(names);
            foreach (var obj in edits) obj["camera"]!["cullingMask"] = dialog.Masks[obj.S("id")];
        });
        needsFrame = true; top.Invalidate(); RebuildTree();
    }
    void FilterLayer(int layer)
    {
        showHierarchy = true; LayoutEditor(); search.Text = "l:" + layer; search.Focus();
    }
    void FilterLayers() => MenuAt(Enumerable.Range(0, 16).Select(i => (LayerName(i), (Action)(() => FilterLayer(i)))));
    void FilterTags()
    {
        var tags = scene.Objects("entities").Select(e => e.S("tag")).Where(t => t != "").Distinct().Order().ToArray();
        if (tags.Length == 0) { Log("A cena não possui objetos com etiqueta."); return; }
        MenuAt(tags.Select(t => (t, (Action)(() => search.Text = "tag:" + t))));
    }
}

internal sealed class LayerWindow : Form
{
    internal sealed record Camera(string Id, string Name) { public override string ToString() => Name; }
    readonly TextBox[] fields = new TextBox[16];
    readonly CheckBox[] show = new CheckBox[16], render = new CheckBox[16];
    readonly EditorChoice cameras = new(253);
    readonly Label note = Caption("", 512, 42, Chrome.Quiet, 12);
    bool refreshing;
    internal Dictionary<string, int> Masks { get; } = [];
    internal int FilterIndex { get; private set; } = -1;
    internal string[] Names => fields.Select(f => f.Text.Trim()).ToArray();
    internal int VisibleMask => Mask(show);
    internal static int Mask(CheckBox[] values)
    {
        int result = 0;
        for (int i = 0; i < values.Length; i++) if (values[i].Checked) result |= 1 << i;
        return result;
    }
    void RefreshMask()
    {
        refreshing = true;
        var owner = cameras.SelectedItem as Camera;
        int mask = owner == null ? 65535 : Masks[owner.Id];
        for (int i = 0; i < 16; i++) { render[i].Enabled = owner != null; render[i].Checked = (mask & (1 << i)) != 0; }
        refreshing = false;
    }
    void OnMaskChanged()
    {
        if (!refreshing && cameras.SelectedItem is Camera item) Masks[item.Id] = Mask(render);
    }
    void Apply(int filter = -1)
    {
        var names = Names;
        if (names.Any(string.IsNullOrWhiteSpace) || names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != 16)
        {
            note.ForeColor = Warn; note.Text = "Use 16 nomes diferentes e preencha as linhas vazias."; return;
        }
        FilterIndex = filter; DialogResult = DialogResult.OK;
    }
    public LayerWindow(string[] names, JsonObject scene, int visible, string selected)
    {
        Text = "Camadas de renderização   ·   Somnium"; ShowInTaskbar = false; KeyPreview = true;
        AutoScaleMode = AutoScaleMode.None; StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog; MinimizeBox = MaximizeBox = false;
        BackColor = Chrome.Head; ForeColor = Chrome.Light; ClientSize = new(776, 613); Font = Face(13);
        this.Add(Caption("Camadas de renderização", 312, 29, Chrome.Light, 16, true), 14, 9);
        this.Add(Caption("Câmera", 71, 24, Chrome.Quiet, 13), 443, 12);
        this.Add(cameras, 508, 13);
        var objects = scene.Objects("entities").ToArray();
        foreach (var obj in objects.Where(o => o["camera"] != null))
        {
            string id = obj.S("id"); Masks[id] = (int)obj["camera"].N("cullingMask", 65535);
            cameras.Items.Add(new Camera(id, obj.S("name")));
        }
        var header = this.Add(new Panel { BackColor = Chrome.Split, Size = new(750, 26) }, 13, 52);
        foreach (var (title, x, w) in new[] { ("Nº", 12, 29), ("Nome no projeto", 60, 230), ("Cena", 352, 64), ("Câmera", 456, 85), ("Na hierarquia", 604, 137) })
            header.Add(Caption(title, w, 26, Chrome.Text, 12, true), x, 0);
        CheckBox Toggle(Control row, int x, string label, bool value) => row.Add(new CheckBox
        {
            Size = new Size(24, 22),
            Checked = value,
            AccessibleName = label,
            CheckAlign = ContentAlignment.MiddleCenter
        }, x, 3);
        for (int i = 0; i < 16; i++)
        {
            int index = i;
            var row = this.Add(new Panel { Size = new Size(750, 26), BackColor = i % 2 == 0 ? Chrome.Body : Chrome.Row }, 13, 78 + i * 26);
            row.Add(Caption(i.ToString("00"), 39, 26, Chrome.Quiet, 12), 12, 0);
            var input = row.Add(Input(names[i], 247), 60, 2); input.Font = Face(13); input.MaxLength = 48;
            input.BackColor = Chrome.Field; input.ForeColor = Chrome.Light; input.AccessibleName = "Nome da camada " + i;
            fields[i] = input;
            show[i] = Toggle(row, 360, "Mostrar na cena " + i, (visible & (1 << i)) != 0);
            render[i] = Toggle(row, 470, "Mostrar pela câmera " + i, false);
            render[i].CheckedChanged += (_, _) => OnMaskChanged();
            int n = objects.Count(o => (int)o.N("renderLayer") == index);
            if (n > 0)
            {
                var b = row.Add(Btn($"{n} {(n == 1 ? "objeto" : "objetos")}   →", 152, () => Apply(index)), 582, 2);
                b.Height = 22; b.Font = Face(12); b.ForeColor = Hex("#9FCEFF"); b.BackColor = row.BackColor;
            }
            else row.Add(Caption("0 objetos", 89, 26, Chrome.Quiet, 12), 633, 0);
        }
        cameras.SelectedIndexChanged += (_, _) => RefreshMask();
        if (cameras.Items.Count > 0) cameras.SelectedIndex = Math.Max(0, cameras.Items.Cast<Camera>().ToList().FindIndex(c => c.Id == selected));
        RefreshMask();
        void Switch(CheckBox[] list, bool value) { foreach (var b in list) if (b.Enabled) b.Checked = value; }
        Button ButtonAt(string label, int x, int y, int w, Action action, bool primary = false)
        {
            var b = this.Add(Btn(label, w, action), x, y); b.Height = 26; b.ForeColor = Chrome.Light; b.Font = Face(12.5f, primary);
            b.BackColor = primary ? Chrome.Blue : Chrome.Row; return b;
        }
        this.Add(Caption("Alterar todas", 142, 27, Chrome.Quiet, 12), 25, 504);
        ButtonAt("Sim", 322, 504, 51, () => Switch(show, true)); ButtonAt("Não", 375, 504, 51, () => Switch(show, false));
        ButtonAt("Sim", 433, 504, 51, () => Switch(render, true)); ButtonAt("Não", 486, 504, 51, () => Switch(render, false));
        this.Add(new Panel { Size = new(776, 1), BackColor = Chrome.Line }, 0, 545);
        note.Text = "A coluna Cena afeta apenas esta vista. As máscaras de câmera são salvas no projeto. Clique na contagem para filtrar a hierarquia.";
        this.Add(note, 16, 557);
        CancelButton = ButtonAt("Cancelar", 535, 564, 106, () => DialogResult = DialogResult.Cancel);
        AcceptButton = ButtonAt("Aplicar", 648, 564, 113, () => Apply(), true);
    }
    internal void Configure(int index, string name, bool editor, bool camera)
    {
        fields[index].Text = name; show[index].Checked = editor; render[index].Checked = camera;
    }
}
