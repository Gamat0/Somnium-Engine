// SPDX-License-Identifier: MIT
using System.Numerics;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Tanto a principal quanto uma camada podem estar abertas para edição.
    int MaxSceneVolumes()
    {
        var counts = project.Objects("scenes").ToDictionary(s => s.S("id"), s => s.A("volumes").Count);
        int limit = 16;
        string id = scene.S("id");
        foreach (var source in project.Objects("scenes"))
        {
            var ids = source.Objects("additive").Select(a => a.S("scene")).Prepend(source.S("id")).ToArray();
            if (!ids.Contains(id)) continue;
            int others = ids.Where(k => k != id).Sum(k => counts.GetValueOrDefault(k));
            limit = Math.Min(limit, 16 - others);
        }
        return Math.Max(0, limit);
    }
    void OpenVolumes()
    {
        if (!CanEdit) return;
        using var editor = new VolumeWindow(this);
        if (editor.ShowDialog(this) != DialogResult.OK || JsonNode.DeepEquals(editor.List, scene.A("volumes"))) return;
        Change(() =>
        {
            if (editor.List.Count > 0) scene["volumes"] = editor.List.DeepClone();
            else scene.Remove("volumes");
        });
    }
    sealed partial class VolumeWindow : Form
    {
        readonly Studio app;
        readonly int limit;
        readonly DockSurface bar = new(), layers = new(), panel = new(), chart = new(), info = new();
        readonly DirectView view = new();
        readonly JsonObject draft;
        readonly Stack<(string Data, int Index)> future = new();
        readonly List<(string Data, int Index)> past = [];
        readonly int[,] histogram = new int[3, 128];
        readonly Stopwatch watch = Stopwatch.StartNew();
        SceneRenderer? renderer;
        bool gameCamera, original, repainting, showLight = true;
        int selected, peak = 1;
        float scale;
        string note = "";
        public JsonArray List => draft.A("volumes");
        public JsonObject? Profile => selected >= 0 && selected < List.Count ? List[selected]?.AsObject() : null;
        public ColorVolume Result => renderer?.ColorEffects ?? default;
        public static readonly string[] Looks = ["Neutro", "Filme", "Pôr do sol", "Luar", "Prata", "Arcade", "Cinema âmbar"];
        static JsonObject CinemaAmber()
        {
            var p = ColorVolume.Neutral(Looks[6]);
            p["overrides"] = new JsonArray(Wheels.SelectMany(w => w).Select(k => (JsonNode)k).ToArray());
            p["liftR"] = 0.97; p["liftG"] = 1; p["liftB"] = 1.04; p["liftW"] = 0.01;
            p["gammaR"] = 1.05; p["gammaG"] = 1; p["gammaB"] = 0.96; p["gammaW"] = 0.03;
            p["gainR"] = 1.1; p["gainG"] = 1.02; p["gainB"] = 0.91; p["gainW"] = 0.04;
            return p;
        }
        public static JsonObject NewVolume(int look = 0) => look == 0 ? ColorVolume.Neutral(Looks[look]) : look == 6 ? CinemaAmber() : new()
        {
            ["name"] = Looks[look],
            ["enabled"] = true,
            ["weight"] = 1,
            ["local"] = false,
            ["center"] = new JsonArray(0, 0, 0),
            ["radius"] = 5,
            ["falloff"] = 4,
            ["exposure"] = look switch { 1 => -.5, 2 => -.14, 3 => -1.3, 4 => -.4, 5 => .22, _ => 0.0 },
            ["contrast"] = look switch { 1 => .14, 2 => .11, 3 => .18, 4 => .28, 5 => .2, _ => 0.0 },
            ["saturation"] = look switch { 1 => -.16, 2 => .23, 3 => -.31, 4 => -1.0, 5 => .45, _ => 0.0 },
            ["temperature"] = look switch { 1 => .15, 2 => .87, 3 => -.7, 5 => -.18, _ => 0.0 },
            ["filmic"] = look switch { 1 or 3 or 4 => 1.0, 2 or 5 => .62, _ => 0.0 },
            ["tint"] = look switch { 2 => "#ffd5b3", 3 => "#93b4ff", 5 => "#f7d8ff", _ => "#ffffff" },
            ["vignette"] = look switch { 1 => .45, 2 => .35, 3 => .65, 4 => .5, 5 => .6, _ => 0.0 },
            ["distortion"] = look == 5 ? .25 : 0,
            ["fringe"] = look == 5 ? .6 : 0,
            ["grain"] = look is 1 or 3 or 4 ? .14 : 0,
            ["bloom"] = look switch { 1 => .12, 2 => .25, 3 => .35, 5 => .55, _ => 0.0 },
            ["threshold"] = look == 3 ? .58 : 1.05,
            ["spread"] = look == 5 ? 2.2 : 1.15
        };
        public VolumeWindow(Studio owner)
        {
            app = owner; draft = owner.scene.DeepClone().AsObject();
            draft["volumes"] ??= new JsonArray();
            limit = owner.MaxSceneVolumes();
            if (List.Count == 0 && limit > 0) List.Add(NewVolume());
            foreach (var p in List.OfType<JsonObject>())
                if (p["owner"] != null && draft.Item("entities", p.S("owner")) is { } node)
                    Bind(p, node, true);
            selected = List.Count - 1; gameCamera = true;
            Text = "Volumes e pós-processamento   /   " + draft.S("name") + "   •   Somnium";
            StartPosition = FormStartPosition.CenterParent; KeyPreview = true; ShowInTaskbar = false;
            MinimumSize = new Size(936, 605); ClientSize = new Size(1204, 746); AutoScaleMode = AutoScaleMode.None;
            BackColor = Chrome.Black; Font = Face(13);
            Controls.AddRange([bar, view, layers, panel, chart, info]);
            foreach (var p in new[] { bar, layers, panel, chart, info }) p.Report = e => Notice(e.Message);
            bar.Render = Header; layers.Render = LayerList; panel.Render = Properties; chart.Render = Histogram; info.Render = Footer;
            panel.Wheel = (y, _) => { panel.Offset = Math.Max(0, panel.Offset + y); panel.Invalidate(); };
            layers.Wheel = (y, _) => { layers.Offset = Math.Max(0, layers.Offset + y); layers.Invalidate(); };
            Load += (_, _) => RefreshPreview(); view.Paint += (_, _) => { if (renderer != null) RefreshPreview(false); };
            Resize += (_, _) => LayoutWindow(); LayoutWindow();
            KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel;
                else if (e.Control && e.KeyCode == Keys.S) DialogResult = DialogResult.OK;
                else if (e.Control && e.KeyCode is Keys.Z or Keys.Y) Undo(e.KeyCode == Keys.Y);
                else if (e.KeyCode == Keys.Space) Compare();
                else return; e.SuppressKeyPress = true;
            };
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { renderer?.Dispose(); renderer = null; }
            base.Dispose(disposing);
        }
        void LayoutWindow()
        {
            int w = ClientSize.Width, h = ClientSize.Height, sidebar = 354;
            int x = w - sidebar; int slice = Math.Clamp(h / 5, 118, 155);
            bar.SetBounds(0, 0, w, 37); info.SetBounds(0, h - 24, w, 24);
            layers.SetBounds(x, 39, sidebar, 117); panel.SetBounds(x, 158, sidebar, h - 184);
            view.SetBounds(0, 39, x - 3, h - 67 - slice);
            chart.SetBounds(0, h - 26 - slice, x - 3, slice);
            if (renderer != null) RefreshPreview();
        }
        void Notice(string text) { note = text; info.Invalidate(); }
        void SavePoint()
        {
            past.Add((List.ToJsonString(), selected));
            if (past.Count > 64) past.RemoveAt(0); future.Clear();
        }
        public void Undo(bool redo)
        {
            if (redo ? future.Count == 0 : past.Count == 0) return;
            var now = (List.ToJsonString(), selected);
            var state = redo ? future.Pop() : past[^1];
            if (redo) past.Add(now); else { past.RemoveAt(past.Count - 1); future.Push(now); }
            draft["volumes"] = JsonNode.Parse(state.Data); selected = state.Index;
            RefreshPreview();
        }
        void Change(Action mutation)
        {
            SavePoint(); mutation(); original = false; RefreshPreview();
        }
        public void SetLook(int index) => SetLook(NewVolume(index));
        public void SetLook(JsonObject preset)
        {
            if (Profile == null) return;
            Change(() =>
            {
                var next = preset.DeepClone().AsObject();
                next.Remove("priority");
                foreach (string key in new[] { "enabled", "weight", "local", "center", "radius", "falloff" }) next[key] = Profile[key]?.DeepClone();
                foreach (string key in new[] { "boxSize", "boxRotation", "additionalShapes", "quadraticFalloff", "layer",
                    "owner", "ownerOrigin", "ownerScale", "ownerRotation", "priority" })
                    if (Profile[key] != null) next[key] = Profile[key]!.DeepClone();
                List[selected] = next;
            });
        }
        // Os campos editáveis usam coordenadas de mundo. Rebasear no rascunho
        // conserva a forma ao trocar ou soltar o vínculo depois de mover o objeto.
        bool Bind(JsonObject p, JsonObject? node, bool rebase = false)
        {
            if (node == null)
            {
                foreach (string key in new[] { "owner", "ownerOrigin", "ownerRotation", "ownerScale" }) p.Remove(key);
                return true;
            }
            var pose = SceneData.Transform(node) * app.ParentWorld(node);
            if (!Matrix4x4.Decompose(pose, out var scale, out var rotation, out var center)) return false;
            scale = Vector3.Abs(scale);
            var angles = Euler(Matrix4x4.CreateFromQuaternion(rotation));
            if (rebase && p["ownerOrigin"] != null)
            {
                if (SceneData.Vec(p["ownerOrigin"]) == center && SceneData.Vec(p["ownerScale"]) == scale &&
                    SceneData.Vec(p["ownerRotation"]) == angles && LayerIndex(node) == p.N("layer")) return true;
                if (!ColorVolume.TrySpace(p, new ColorVolume.Owner(pose, true, LayerIndex(node)), out var space)) return false;
                void Rebase(JsonObject shape)
                {
                    shape["center"] = Coordinates(space.Center(shape));
                    if (shape["radius"] != null)
                        shape["radius"] = Math.Clamp(SceneData.Number(shape["radius"]) * space.RadiusScale, .01f, 100000);
                    if (shape["boxSize"] == null) return;
                    shape["boxSize"] = Coordinates(Vector3.Clamp(SceneData.Vec(shape["boxSize"]) * space.Ratio, new(.01f), new(100000)));
                    shape["boxRotation"] = Coordinates(Euler(Matrix4x4.CreateFromQuaternion(space.Rotation(shape))));
                }
                Rebase(p);
                foreach (var shape in p.Objects("additionalShapes")) Rebase(shape);
            }
            p["owner"] = node.S("id"); p["layer"] = LayerIndex(node);
            p["ownerOrigin"] = Coordinates(center); p["ownerRotation"] = Coordinates(angles); p["ownerScale"] = Coordinates(scale);
            return true;
        }
        public void Link(string id)
        {
            if (Profile is not { } p || p.S("owner") == id) return;
            var node = draft.Item("entities", id);
            if (id != "" && (node == null || List.OfType<JsonObject>().Any(v => v.S("owner") == id))) return;
            var updated = p.DeepClone().AsObject();
            if (!Bind(updated, node)) { Notice("Esse objeto tem uma transformação com cisalhamento. Escolha outro objeto."); return; }
            Change(() => List[selected] = updated);
        }
        void ChooseOwner()
        {
            var taken = List.OfType<JsonObject>().Select(p => p.S("owner")).ToHashSet();
            var options = new List<(string, Action)> { ("Independente", () => Link("")) };
            foreach (var node in draft.Objects("entities").Where(n => !taken.Contains(n.S("id"))).OrderBy(n => n.S("name")))
            {
                var id = node.S("id");
                options.Add((node.S("name") + "   ·   " + app.LayerName(LayerIndex(node)) + "   /   " + id[..Math.Min(id.Length, 6)], () => Link(id)));
            }
            app.PickCommand("Objeto do volume", "Buscar por nome, camada ou identificador", options, owner: this);
        }
        void ChooseLook() => app.MenuAt(Looks.Select((title, i) => (title, (Action)(() => SetLook(i))))
            .Concat(app.Catalog.Objects("looks").Where(o => o["profile"] is JsonObject)
                .Select(o => ("Hub • " + o.S("name"), (Action)(() => SetLook(o["profile"]!.AsObject()))))));
        public void Add(bool local = false)
        {
            if (List.Count >= limit) { Notice("A cena ou uma de suas composições já usa os 16 volumes disponíveis."); return; }
            Change(() =>
            {
                var next = NewVolume();
                next["name"] = local ? "Volume local" : "Volume global"; next["local"] = local;
                if (local) next["center"] = Coordinates(CameraPosition());
                if (List.LastOrDefault() is JsonObject previous && previous.N("priority") > 0) next["priority"] = previous.N("priority");
                List.Add(next); selected = List.Count - 1;
                layers.Offset = Math.Max(0, List.Count * 22 - 66);
            });
        }
        void Shift(int d)
        {
            int next = selected + d;
            if (Profile == null || next < 0 || next >= List.Count) return;
            Change(() =>
            {
                var item = Profile;
                var other = List[next]!.AsObject();
                double priority = item.N("priority");
                item["priority"] = other.N("priority"); other["priority"] = priority;
                List.RemoveAt(selected); List.Insert(next, item); selected = next;
            });
        }
        public void Compare() { original = !original; RefreshPreview(); }
        Vector3 CameraPosition()
        {
            if (!gameCamera && app.lens != null) return SceneData.Transform(app.lens).Translation;
            var cam = app.scene.Item("entities", app.scene.S("camera"));
            return cam == null ? Vector3.Zero : (SceneData.Transform(cam) * app.ParentWorld(cam)).Translation;
        }
        public void RefreshPreview(bool sample = true)
        {
            if (repainting || !IsHandleCreated || view.Width < 2 || view.Height < 2 || Disposing || IsDisposed) return;
            try
            {
                repainting = true;
                renderer ??= new SceneRenderer(view.Handle, view.Width, view.Height, Path.Combine(Root, "Shaders"), app.warp);
                if (renderer.Width != view.Width || renderer.Height != view.Height) renderer.Resize(view.Width, view.Height);
                renderer.ShowEffects = true; renderer.Lighting = showLight;
                renderer.Render(app.project, original ? WithoutVolumes() : draft, 0, null, gameCamera ? null : app.lens);
                if (!sample) return;
                using var image = renderer.Capture();
                SampleImage(image);
                var weight = Profile == null || original ? 0 : renderer.VolumeInfluence(Profile);
                Notice($"Direct3D 12   ·   RGBA16F   ·   {image.Width} × {image.Height}   ·   Passes de composição {renderer.PostProcessPasses}   ·   Peso efetivo {weight:P0}");
                Invalidate(true);
            }
            catch (Exception ex) { Notice(ex.Message); }
            finally { repainting = false; }
        }
        JsonObject? plain;
        JsonObject WithoutVolumes()
        {
            if (plain == null) { plain = draft.DeepClone().AsObject(); plain.Remove("volumes"); }
            return plain;
        }
        void SampleImage(Bitmap image)
        {
            Array.Clear(histogram); peak = 1;
            int step = Math.Max(2, image.Width / 142);
            int sampled = 0, clipped = 0;
            for (int y = 0; y < image.Height; y += step) for (int x = 0; x < image.Width; x += step)
            {
                var color = image.GetPixel(x, y);
                histogram[0, color.R / 2]++; histogram[1, color.G / 2]++; histogram[2, color.B / 2]++;
                sampled++; if (Math.Max(color.R, Math.Max(color.G, color.B)) == 255) clipped++;
            }
            foreach (int value in histogram) peak = Math.Max(peak, value);
            scale = clipped / (float)Math.Max(1, sampled);
        }
        public Bitmap CaptureEditor()
        {
            var bitmap = new Bitmap(ClientSize.Width, ClientSize.Height); DrawToBitmap(bitmap, ClientRectangle);
            using var g = Graphics.FromImage(bitmap); using var frame = renderer!.Capture();
            g.DrawImageUnscaled(frame, view.Location); return bitmap;
        }
    }
}
