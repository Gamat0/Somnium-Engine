// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenTextureLab()
    {
        if (!CanEdit) return;
        var material = CurrentMaterial ?? project.Item("materials", ActiveEntity?["mesh"].S("material") ?? "");
        string initial = project.Item("assets", selectedAsset).S("kind") == "image" ? selectedAsset : material.S("asset");
        using var lab = new SurfaceLab(project, material, initial, warp);
        if (lab.ShowDialog(this) != DialogResult.OK || lab.Result == null) return;
        AddSurfaceMap(lab.Result, lab.Link ? material : null, lab.Normals);
    }
    void AddSurfaceMap(JsonObject asset, JsonObject? material, bool normals)
    {
        if (!CanEdit || material != null && material.Root != project) return;
        if (project.A("assets").Count >= 2000) throw new InvalidDataException("Limite de 2.000 recursos por projeto.");
        if (System.Text.Encoding.UTF8.GetByteCount(project.ToJsonString()) + asset.ToJsonString().Length + 2048 > 96 * 1024 * 1024)
            throw new InvalidDataException("O mapa excederia 96 MiB. Tente uma resolução menor.");
        Change(() =>
        {
            project.A("assets").Add(asset);
            if (material != null)
            {
                SurfaceBake.Assign(material, asset.S("id"), normals);
                foreach (var mesh in LinkedMeshes(material.S("id"))) BindSurface(mesh, material);
            }
        });
        if (material != null) ChooseMaterial(material.S("id"));
        else ShowFolder("textures");
        Log(asset.S("name") + " adicionado às texturas. Ctrl+Z desfaz.");
    }
}

internal sealed class SurfaceLab : Form
{
    readonly JsonObject project;
    readonly JsonObject? material;
    readonly bool warp;
    readonly DirectView window = new() { Visible = false, Size = new Size(292, 292) };
    SceneRenderer? preview;
    readonly List<JsonObject> images;
    readonly PictureBox channels = new() { Size = new Size(292, 292), BackColor = Chrome.Split, SizeMode = PictureBoxSizeMode.Zoom };
    readonly PictureBox sphere = new() { Size = new Size(292, 292), BackColor = Chrome.Split, SizeMode = PictureBoxSizeMode.Zoom };
    readonly EditorChoice type = new(352), size = new(133);
    readonly EditorChoice[] sources = [new(352), new(352), new(352)], channel = [new(142), new(142), new(142)];
    readonly Label[] labels = new Label[3];
    readonly CheckBox[] invert = new CheckBox[3];
    readonly NumericUpDown[] values = new NumericUpDown[3];
    readonly Label[] tag = new Label[3];
    readonly CheckBox tile, flip, link;
    readonly NumericUpDown amplitude;
    readonly TextBox name = Input("", 352);
    readonly Label note = Caption("", 940, 30, Chrome.Quiet, 12.5f);
    readonly Label hint = Caption("", 588, 44, Chrome.Quiet, 12.5f);
    readonly Button create;
    readonly System.Windows.Forms.Timer debounce = new() { Interval = 125 };
    readonly string id = Id();
    float yaw = -32, pitch = 18;
    Point start;
    string lastName = "";
    bool initialized;
    public JsonObject? Result { get; private set; }
    public bool Normals => type.SelectedIndex == 0;
    public bool Link => link.Checked;

    public SurfaceLab(JsonObject project, JsonObject? material, string initial, bool warp)
    {
        this.project = project; this.material = material; this.warp = warp;
        images = project.Objects("assets").Where(a => a.S("kind") == "image").ToList();
        Text = "Gerador de mapas de superfície   ·   Somnium"; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; KeyPreview = true; AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(997, 585); BackColor = Chrome.Head; ForeColor = Chrome.Light; Font = Face(13);
        Controls.Add(window);
        this.Add(Caption("Mapas de superfície", 312, 27, Chrome.Light, 16, true), 17, 10);
        this.Add(type, 17, 45); type.Items.AddRange(["Normais a partir de altura", "Combinar oclusão, rugosidade e metal"]);
        type.SelectedIndex = 0;
        this.Add(new Panel { Size = new Size(1, 515), BackColor = Chrome.Line }, 384, 10);
        CheckBox Check(string title, int x, int y, int w, bool value)
        {
            var c = this.Add(new CheckBox { Text = title, Size = new Size(w, 24), ForeColor = Chrome.Light, Font = Face(12.5f), Checked = value }, x, y);
            c.CheckedChanged += (_, _) => Schedule(); return c;
        }
        NumericUpDown Number(int x, int y, int w, decimal initialValue, decimal maximum, int digits = 0)
        {
            var field = this.Add(new NumericUpDown
            {
                BackColor = Chrome.Field,
                ForeColor = Chrome.Light,
                Width = w,
                Font = Face(13),
                BorderStyle = BorderStyle.FixedSingle,
                DecimalPlaces = digits,
                Increment = digits == 0 ? 1 : .25m,
                Maximum = maximum,
                Value = initialValue
            }, x, y);
            field.ValueChanged += (_, _) => Schedule(); return field;
        }
        for (int c = 0; c < 3; c++)
        {
            int y = 83 + 97 * c;
            labels[c] = this.Add(Caption("", 342, 20, Chrome.Light, 13, true), 17, y);
            var box = this.Add(sources[c], 17, y + 24);
            box.Items.Add("Valor constante"); box.Items.AddRange(images.Select(t => t.S("name")).ToArray());
            box.SelectedIndex = c == 0 ? Math.Max(0, images.FindIndex(t => t.S("id") == initial) + 1) : 0;
            if (c == 0 && box.SelectedIndex == 0 && box.Items.Count > 1) box.SelectedIndex = 1;
            var mode = this.Add(channel[c], 17, y + 54);
            mode.Items.AddRange(["Luminância", "Vermelho", "Verde", "Azul", "Alfa"]); mode.SelectedIndex = 0;
            invert[c] = Check("Inverter", 173, y + 52, 88, false);
            tag[c] = this.Add(Caption("Valor", 38, 21, Chrome.Quiet, 12), 259, y + 54);
            values[c] = Number(299, y + 54, 70, c == 0 ? 255 : c == 1 ? 160 : 0, 255);
            box.SelectedIndexChanged += (_, _) => Schedule(); mode.SelectedIndexChanged += (_, _) => Schedule();
        }
        amplitude = Number(234, 206, 135, 4, 64, 2);
        this.Add(Caption("Intensidade", 183, 23, Chrome.Text), 17, 205);
        tile = Check("Bordas contínuas para repetição", 17, 244, 352, true);
        flip = Check("Inverter eixo Y da normal", 17, 274, 352, false);
        this.Add(Caption("Maior dimensão", 173, 22, Chrome.Quiet, 12.5f), 17, 387);
        this.Add(size, 236, 386); size.Items.AddRange(["256 px", "512 px", "1024 px", "2048 px"]); size.SelectedIndex = 1;
        this.Add(Caption("Nome da textura", 270, 22, Chrome.Quiet, 12.5f), 17, 422);
        this.Add(name, 17, 447); name.BackColor = Chrome.Field; name.ForeColor = Chrome.Light;
        link = Check("Aplicar ao material selecionado", 17, 484, 352, material != null); link.Enabled = material != null;
        this.Add(Caption("Textura gerada", 286, 25, Chrome.Light, 14, true), 401, 42);
        this.Add(Caption("Prévia do material", 286, 25, Chrome.Light, 14, true), 697, 42);
        this.Add(channels, 400, 78); this.Add(sphere, 696, 78);
        this.Add(Caption("PNG em espaço linear", 290, 26, Chrome.Quiet, 12), 400, 372);
        this.Add(Caption("Arraste a esfera para girar", 289, 26, Chrome.Quiet, 12), 696, 372);
        this.Add(hint, 400, 414);
        this.Add(Caption("Destino    " + (material?.S("name") ?? "Projeto / Texturas"), 581, 22, Chrome.Light, 13, true), 400, 464);
        this.Add(note, 400, 488); note.Width = 578;
        this.Add(new Panel { Size = new Size(997, 1), BackColor = Chrome.Line }, 0, 522);
        this.Add(Caption("A imagem original é preservada. O resultado entra no projeto como uma nova textura.", 643, 28, Chrome.Quiet, 12.5f), 17, 538);
        var cancel = this.Add(Btn("Cancelar", 116, () => DialogResult = DialogResult.Cancel), 691, 538);
        cancel.BackColor = Chrome.Row; cancel.ForeColor = Chrome.Light;
        create = this.Add(Btn("Criar textura", 158, Generate), 818, 538); create.BackColor = Chrome.Blue; create.ForeColor = Chrome.Light;
        CancelButton = cancel;
        sphere.Cursor = Cursors.SizeAll;
        sphere.MouseDown += (_, e) => { start = e.Location; sphere.Capture = true; };
        sphere.MouseMove += (_, e) =>
        {
            if (!sphere.Capture || e.Button != MouseButtons.Left) return;
            yaw += e.X - start.X; pitch = Math.Clamp(pitch + e.Y - start.Y, -88, 88); start = e.Location;
            if (last != null) try { RenderSphere(last); } catch (Exception ex) { note.Text = ex.Message; }
        };
        sphere.MouseUp += (_, _) => sphere.Capture = false;
        type.SelectedIndexChanged += (_, _) => Schedule(); size.SelectedIndexChanged += (_, _) => Schedule();
        debounce.Tick += (_, _) => Rebuild(); Shown += (_, _) => Rebuild(); initialized = true; Schedule();
    }
    JsonObject? last;
    SurfaceBake.Source[] Selected()
    {
        return Enumerable.Range(0, Normals ? 1 : 3).Select(i => new SurfaceBake.Source(
            sources[i].SelectedIndex > 0 ? images[sources[i].SelectedIndex - 1] : null,
            channel[i].SelectedIndex, invert[i].Checked, (byte)values[i].Value)).ToArray();
    }
    void Schedule()
    {
        if (!initialized) return;
        for (int c = 0; c < 3; c++)
        {
            bool show = c == 0 || !Normals;
            labels[c].Text = Normals ? "Mapa de altura" : c switch { 0 => "R    Oclusão", 1 => "G    Rugosidade", _ => "B    Metálico" };
            foreach (Control ctrl in new Control[] { labels[c], sources[c], channel[c], tag[c], values[c], invert[c] }) ctrl.Visible = show;
            channel[c].Enabled = sources[c].SelectedIndex > 0; values[c].Enabled = tag[c].Enabled = !channel[c].Enabled;
        }
        foreach (Control ctrl in Controls) if (ctrl.Text == "Intensidade" && ctrl is Label) ctrl.Visible = Normals;
        amplitude.Visible = tile.Visible = flip.Visible = Normals;
        string next = (material?.S("name") ?? "Superfície") + (Normals ? "_Normal" : "_ORM");
        if (name.Text == lastName || name.Text == "") name.Text = next;
        lastName = next;
        hint.Text = Normals ? "A altura define o relevo pela variação entre pixels vizinhos. A intensidade zero gera uma superfície lisa." :
            "O vermelho controla a oclusão, o verde a rugosidade e o azul o metal. Para usar uma textura de suavidade, marque Inverter no canal verde.";
        debounce.Stop(); debounce.Start();
    }
    Bitmap Bake(int max)
    {
        var inputs = Selected(); int w = max, h = max;
        var first = inputs.FirstOrDefault(s => s.File != null);
        if (first.File != null)
        {
            using var image = TextureDecoder.Decode(SceneData.Decode(first.File.S("data")));
            var ratio = image.Width / (double)image.Height;
            if (ratio > 1) h = Math.Max(1, (int)Math.Round(max / ratio)); else w = Math.Max(1, (int)Math.Round(max * ratio));
        }
        return SurfaceBake.Build(w, h, inputs, Normals, (float)amplitude.Value, tile.Checked, flip.Checked);
    }
    internal void Configure(bool normals, int index = 0)
    {
        type.SelectedIndex = normals ? 0 : 1; sources[0].SelectedIndex = index; Schedule(); Rebuild();
    }
    internal void Rebuild()
    {
        debounce.Stop();
        try
        {
            // Gera na resolução escolhida. A intensidade de um filtro de altura depende da vizinhança real.
            var result = Bake(256 << size.SelectedIndex);
            channels.Image?.Dispose(); channels.Image = result;
            last = SurfaceBake.Encode(result, id, CodeName());
            RenderSphere(last);
            note.Text = $"{result.Width} × {result.Height} px    ·    {SceneData.Decode(last.S("data")).Length / 1024d:0.0} KiB    ·    {preview!.Adapter}";
            create.Enabled = true;
        }
        catch (Exception ex) { last = null; note.Text = ex.Message; create.Enabled = false; }
    }
    string CodeName()
    {
        string s = Path.GetFileNameWithoutExtension(name.Text.Trim());
        if (string.IsNullOrWhiteSpace(s)) s = "Mapa";
        if (s.Length > 234) s = s[..(char.IsHighSurrogate(s[233]) ? 233 : 234)];
        string alias = s + ".png";
        for (int i = 2; images.Any(file => file.S("name").Equals(alias, StringComparison.OrdinalIgnoreCase)); i++) alias = s + " " + i + ".png";
        return alias;
    }
    void RenderSphere(JsonObject result)
    {
        preview ??= new SceneRenderer(window.Handle, 292, 292, Path.Combine(Root, "Shaders"), warp);
        var mesh = material?.DeepClone().AsObject() ?? new JsonObject { ["color"] = "#bebec0", ["roughness"] = .44, ["metalness"] = .2 };
        mesh["shape"] = "sphere"; mesh["unlit"] = false; mesh["opacity"] = 1;
        SurfaceBake.Assign(mesh, id, Normals);
        var assets = new JsonArray(result.DeepClone());
        foreach (var slot in new[] { "asset", "normalMap", "metalRoughMap", "occlusionMap", "emissionMap" })
        {
            string key = mesh.S(slot);
            if (key != "" && key != id && project.Item("assets", key) is JsonObject a && !assets.Any(f => f.S("id") == key)) assets.Add(a.DeepClone());
        }
        var camera = new JsonObject
        {
            ["id"] = "eye",
            ["position"] = new JsonArray(0, 0, 3),
            ["camera"] = new JsonObject { ["projection"] = "orthographic", ["size"] = 1.09 }
        };
        var ball = new JsonObject { ["id"] = "preview", ["rotation"] = new JsonArray(pitch, yaw, 0), ["mesh"] = mesh };
        var lamp = new JsonObject
        {
            ["id"] = "sun",
            ["position"] = new JsonArray(-2, 2.7, 2.35),
            ["light"] = new JsonObject { ["type"] = "sun", ["power"] = 3.85, ["color"] = "#fffffd" }
        };
        var studio = new JsonObject
        {
            ["entities"] = new JsonArray(camera, ball, lamp),
            ["ambient"] = "#ceced2",
            ["power"] = .42,
            ["background"] = "#515151",
            ["camera"] = "eye",
            ["mode"] = "3D"
        };
        preview.Render(new JsonObject { ["assets"] = assets }, studio, 0);
        sphere.Image?.Dispose(); sphere.Image = preview.Capture();
    }
    internal void Generate()
    {
        if (debounce.Enabled || last == null) Rebuild();
        if (last == null) return;
        last["name"] = CodeName(); Result = last; DialogResult = DialogResult.OK;
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            debounce.Dispose(); preview?.Dispose(); preview = null;
            channels.Image?.Dispose(); channels.Image = null; sphere.Image?.Dispose(); sphere.Image = null;
        }
        base.Dispose(disposing);
    }
}
