// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed partial class VolumeWindow
    {
        void Header(Sheet s)
        {
            s.Fill(s.Bounds, Chrome.Black);
            s.Button("Cena", new(7, 6, 75, 24), "Câmera do editor", () => { gameCamera = false; RefreshPreview(); }, !gameCamera, "scene");
            s.Button("Jogo", new(84, 6, 75, 24), "Câmera do jogo", () => { gameCamera = true; RefreshPreview(); }, gameCamera, "game");
            s.IconButton("sun", new(166, 6, 26, 24), "Iluminação da prévia", () => { showLight = !showLight; RefreshPreview(); }, showLight);
            s.Button("Original", new(204, 6, 88, 24), "Comparar sem volumes   Espaço", () => { original = true; RefreshPreview(); }, original);
            s.Button("Resultado", new(294, 6, 90, 24), "Comparar com volumes   Espaço", () => { original = false; RefreshPreview(); }, !original);
            s.IconButton("undo", new(397, 6, 27, 24), "Desfazer   Ctrl+Z", past.Count > 0 ? () => Undo(false) : null);
            s.IconButton("redo", new(426, 6, 27, 24), "Refazer   Ctrl+Y", future.Count > 0 ? () => Undo(true) : null);
            s.Button("Predefinições", new(470, 6, 127, 24), "Escolher aparência", Profile != null ? ChooseLook : null, drop: true);
            s.Button("Cancelar", new(s.W - 223, 6, 91, 24), "Descartar rascunho", () => DialogResult = DialogResult.Cancel);
            s.Button("Aplicar à cena", new(s.W - 126, 6, 118, 24), "Aplicar volumes   Ctrl+S", () => DialogResult = DialogResult.OK, true, "check");
        }
        void Footer(Sheet s)
        {
            s.Fill(s.Bounds, Chrome.Head); s.Icon("info", 5, 4);
            s.Label(note, new(27, 0, s.W - 42, 23)); s.Area(s.Bounds, note, null);
        }
        void LayerList(Sheet s)
        {
            s.Fill(s.Bounds, Chrome.Body); s.Fill(new(0, 0, s.W, 24), Chrome.Head);
            s.Icon("layer", 6, 4); s.Label("Volumes", new(28, 1, 94, 21), Chrome.Light, 13, true);
            s.Button("+  Global", new(119, 2, 72, 20), "Criar volume global", () => Add());
            s.Button("+  Local", new(194, 2, 72, 20), "Criar volume esférico na câmera", () => Add(true));
            s.Button("↑", new(271, 2, 22, 20), "Menor prioridade", selected > 0 ? () => Shift(-1) : null);
            s.Button("↓", new(295, 2, 22, 20), "Maior prioridade", selected < List.Count - 1 ? () => Shift(1) : null);
            s.IconButton("close", new(s.W - 29, 1, 25, 22), "Remover volume", Profile == null ? null : () => Change(() =>
            {
                List.RemoveAt(selected); selected = Math.Min(selected, List.Count - 1);
            }));
            layers.Clamp(List.Count * 22, 89);
            var st = s.G.Save(); s.G.SetClip(new Rectangle(0, 24, s.W, 92));
            for (int k = 0; k < List.Count; k++)
            {
                int i = k, y = 25 + 22 * k - layers.Offset;
                if (y < 3 || y >= s.H) continue;
                var p = List[i]!.AsObject(); var r = new Rectangle(0, y, s.W - 12, 22);
                s.Fill(r, i == selected ? Chrome.Blue : s.Hot(r) ? Chrome.Over : i % 2 == 0 ? Chrome.Row : Chrome.Body);
                s.IconButton("eye", new(2, y, 24, 22), "Ativar volume", () => Change(() => p["enabled"] = !p.B("enabled")),
                    false, false, p.B("enabled") ? Chrome.Light : Chrome.Dim);
                s.Label(p.S("name"), new(28, y, s.W - 173, 22), Chrome.Light, 13);
                s.Label(p.B("local") ? p["boxSize"] == null ? "Esfera" : "Caixa" : "Global", new(s.W - 140, y, 59, 22));
                s.Label(p.N("weight").ToString("P0"), new(s.W - 82, y, 59, 22), Chrome.Light, 12, false, 2);
                s.Area(new(27, y, s.W - 43, 22), "Selecionar " + p.S("name"), () => { selected = i; panel.Offset = 0; RefreshPreview(); }, () =>
                {
                    var name = Ask(this, "Nome do volume", p.S("name"));
                    if (!string.IsNullOrWhiteSpace(name) && name.Length <= 256) Change(() => p["name"] = name.Trim());
                });
            }
            s.G.Restore(st);
            s.Scrollbar(new(s.W - 12, 25, 12, 89), List.Count * 22, layers.Offset, y => { layers.Offset = y; layers.Invalidate(); });
            if (List.Count == 0) s.Label("Adicione um volume para começar.", new(8, 36, s.W - 16, 28), Chrome.Quiet, 13);
        }
        static readonly string[][] Wheels = [
            ["liftR", "liftG", "liftB", "liftW"],
            ["gammaR", "gammaG", "gammaB", "gammaW"],
            ["gainR", "gainG", "gainB", "gainW"],
        ];
        static readonly string[] EffectChannels = ["exposure", "contrast", "saturation", "temperature", "whiteTint",
            "hue", "filmic", "tint", "bloom", "threshold", "spread", "vignette", "vignetteColor",
            "vignetteSmoothness", "vignetteX", "vignetteY", "distortion", "fringe", "grain",
            "lensX", "lensY", "lensAxisX", "lensAxisY", "lensScale", "bloomTint", "grainResponse",
            "mixRR", "mixRG", "mixRB", "mixGR", "mixGG", "mixGB", "mixBR", "mixBG", "mixBB",
            "splitShadows", "splitHighlights", "splitBalance", .. Wheels.SelectMany(w => w)];
        static string[]? WheelFor(string key) => Wheels.FirstOrDefault(w => w.Contains(key));
        void Properties(Sheet s)
        {
            s.Fill(s.Bounds, Chrome.Body);
            if (Profile is not JsonObject p) return;
            bool boxShape = p["boxSize"] != null;
            int height = 1242 + Wheels.Length * 5 * 25 + (p.B("local") ? boxShape ? 300 : 175 : 0);
            panel.Clamp(height, s.H);
            int y = 3 - panel.Offset, right = s.W - 21;
            bool Applies(string key)
            {
                var wheel = WheelFor(key);
                if (p["overrides"] is not JsonArray mask)
                    return wheel == null || wheel.Any(k => p[k] != null);
                return mask.Any(c => wheel?.Contains(c!.ToString()) ?? c!.ToString() == key);
            }
            void Include(string key)
            {
                if (!EffectChannels.Contains(key)) return;
                var wheel = WheelFor(key);
                foreach (string field in wheel ?? [key])
                {
                    if (wheel != null) p[field] ??= field.EndsWith('W') ? 0 : 1;
                    if (p["overrides"] is JsonArray mask && !mask.Any(c => c!.ToString() == field))
                        mask.Add(field);
                }
            }
            void Title(string key, string label, int row)
            {
                if (!EffectChannels.Contains(key)) { s.Label(label, new(12, row, 103, 23)); return; }
                bool on = Applies(key);
                Rectangle rect = new(8, row + 6, 12, 12);
                s.Fill(rect, on ? Chrome.Blue : Chrome.Field, 2);
                if (on) s.Icon("check", rect.X, rect.Y, 12);
                else s.Box(rect, Chrome.Quiet);
                s.Label(label, new(24, row, 91, 23), on ? Chrome.Text : Chrome.Quiet, 12);
                s.Area(new(5, row, 110, 23), (on ? "Herdar " : "Substituir ") + label, () => Change(() =>
                {
                    if (!on) { Include(key); return; }
                    if (p["overrides"] == null)
                        p["overrides"] = new JsonArray(EffectChannels.Where(Applies).Select(k => (JsonNode)k).ToArray());
                    var mask = p.A("overrides");
                    var fields = WheelFor(key) ?? [key];
                    for (int i = mask.Count - 1; i >= 0; i--)
                        if (fields.Contains(mask[i]!.ToString())) mask.RemoveAt(i);
                }));
            }
            void Swatch(string key, string label, string fallback)
            {
                Title(key, label, y);
                var chip = new Rectangle(117, y + 3, right - 117, 17);
                string color = p.S(key, fallback);
                s.Fill(chip, Hex(color)); s.Box(chip, Chrome.Line);
                s.Area(chip, color, () =>
                {
                    using var choice = new ColorDialog { FullOpen = true, Color = Hex(color) };
                    if (choice.ShowDialog(this) == DialogResult.OK)
                        Change(() => { Include(key); p[key] = $"#{choice.Color.R:X2}{choice.Color.G:X2}{choice.Color.B:X2}"; });
                });
                y += 25;
            }
            void Header(string name, string icon)
            {
                s.Fill(new(0, y, s.W - 13, 22), Chrome.Head);
                s.Rule(0, y, s.W - 13, Chrome.Line); s.Icon(icon, 8, y + 3);
                s.Label(name, new(32, y, 258, 22), Chrome.Light, 12.5f, true); y += 25;
            }
            void Slider(string key, string title, double min = 0, double max = 1, int axis = -1)
            {
                double fallback = key switch { "mixRR" or "mixGG" or "mixBB" or "lensAxisX" or "lensAxisY" or "lensScale" => 1,
                    "vignetteX" or "vignetteY" or "lensX" or "lensY" => .5, "vignetteSmoothness" => .44,
                    _ when WheelFor(key) != null && !key.EndsWith('W') => 1, _ => 0 };
                double n = axis < 0 ? p.N(key, fallback) : SceneData.Number(p[key]?[axis]);
                double floor = min, ceiling = max;
                // O campo aceita a extensão do mundo. A barra usa uma escala manejável na cena.
                if (axis >= 0 && key != "boxRotation")
                {
                    double span = Math.Min(100000, Math.Max(25, Math.Ceiling(Math.Abs(n) / 25) * 25));
                    min = key == "boxSize" ? .01 : -span; max = span;
                }
                else if (key is "radius" or "falloff") max = Math.Min(100000, Math.Max(100, Math.Ceiling(n / 100) * 100));
                int row = y; y += 25;
                var r = new Rectangle(117, row + 2, right - 183, 20);
                var box = new Rectangle(right - 57, row + 2, 57, 19);
                Title(key, title, row);
                s.Fill(new(r.X, row + 10, r.Width, 3), Chrome.Line);
                int point = (int)Math.Round(Math.Clamp((n - min) / (max - min), 0, 1) * (r.Width - 9));
                s.Fill(new(r.X, row + 10, point, 3), Chrome.Active);
                s.Fill(new(r.X + point, row + 5, 9, 14), s.Hot(r) ? Color.White : Chrome.Text, 3);
                s.Fill(box, Chrome.Field, 2); s.Box(box, Chrome.Line);
                s.Label(n.ToString("0.###"), new(box.X + 3, row, box.Width - 7, 23), Chrome.Light, 12.3f, false, 2);
                void Set(double val)
                {
                    val = Math.Clamp(Math.Round(val, 4), floor, ceiling);
                    Include(key);
                    if (axis < 0) p[key] = val;
                    else { p[key] ??= new JsonArray(0, 0, 0); p[key]![axis] = val; }
                }
                double Value(int x) => min + (max - min) * Math.Clamp((x - r.Left - 4.5) / (r.Width - 9), 0, 1);
                bool touched = false;
                s.Area(r, title + "  ·  Ajustar", () => Change(() => Set(Value(panel.MouseAt.X))), slide: (a, b, end) =>
                {
                    if (!touched) { SavePoint(); touched = true; original = false; }
                    Set(Value(b.X)); panel.Invalidate(); if (end || watch.ElapsedMilliseconds > 18) { RefreshPreview(end); watch.Restart(); }
                }, cursor: Cursors.SizeWE);
                s.Area(box, title, () =>
                {
                    var text = Ask(this, title, Print(n));
                    if (text == null) return;
                    if (!TryValue(text, out double next) || next < floor || next > ceiling) Notice("Informe um número entre " + Print(floor) + " e " + Print(ceiling) + ".");
                    else Change(() => Set(next));
                });
            }
            Header("Influência", "target");
            Slider("weight", "Peso");
            var owner = draft.Item("entities", p.S("owner"));
            s.Label("Objeto", new(12, y, 102, 22));
            s.Button(owner.S("name", "Independente"), new(117, y + 1, right - 117, 20),
                "Seguir o objeto sem mover o volume. Para soltar o vínculo, escolha Independente.", ChooseOwner, drop: true);
            y += 25;
            s.Label("Camada", new(12, y, 102, 22));
            int layer = owner == null ? Math.Clamp((int)p.N("layer"), 0, 15) : LayerIndex(owner);
            s.Button(app.LayerName(layer), new(117, y + 1, right - 117, 20),
                owner != null ? "A camada acompanha o objeto vinculado" : "Camada usada pela máscara de volumes da câmera",
                owner != null ? null : () => app.MenuAt(Enumerable.Range(0, 16).Select(i => ((i == layer ? "✓ " : "") + app.LayerName(i),
                    (Action)(() => Change(() => p["layer"] = i))))), drop: true);
            y += 25;
            s.Label("Forma", new(12, y, 102, 22));
            s.Button("Global", new(117, y + 1, 68, 20), "Toda a cena", () => Change(() => p["local"] = false), !p.B("local"));
            s.Button("Esfera", new(188, y + 1, 68, 20), "Região esférica",
                () => Change(() => { p["local"] = true; p.Remove("boxSize"); p.Remove("boxRotation"); }), p.B("local") && !boxShape);
            s.Button("Caixa", new(259, y + 1, right - 259, 20), "Caixa orientada",
                () => Change(() => { p["local"] = true; p["boxSize"] ??= new JsonArray(10, 10, 10); }), p.B("local") && boxShape);
            y += 25;
            if (p.B("local"))
            {
                s.Button("Usar posição da câmera", new(117, y + 1, right - 117, 20), "Mover volume para a câmera da prévia",
                    () => Change(() => p["center"] = Coordinates(CameraPosition())), false, "camera");
                y += 25;
                for (int i = 0; i < 3; i++) Slider("center", "Centro " + "XYZ"[i], -100000, 100000, i);
                if (boxShape)
                {
                    for (int i = 0; i < 3; i++) Slider("boxSize", "Tamanho " + "XYZ"[i], .01, 100000, i);
                    for (int i = 0; i < 3; i++) Slider("boxRotation", "Rotação " + "XYZ"[i], -180, 180, i);
                }
                else Slider("radius", "Raio", .01, 100000);
                Slider("falloff", "Transição", 0, 100000);
                s.Label("Atenuação", new(12, y, 102, 22));
                s.Button("Suave", new(117, y + 1, 106, 20), "Interpolação suave", () => Change(() => p["quadraticFalloff"] = false), !p.B("quadraticFalloff"));
                s.Button("Quadrática", new(226, y + 1, right - 226, 20), "Distância ao quadrado", () => Change(() => p["quadraticFalloff"] = true), p.B("quadraticFalloff"));
                y += 25;
            }
            Header("Ajuste de cor", "material");
            Slider("exposure", "Exposição EV", -6, 6);
            Slider("contrast", "Contraste", -1, 1);
            Slider("saturation", "Saturação", -1, 1);
            Slider("temperature", "Temperatura", -1, 1);
            Slider("whiteTint", "Verde / rosa", -1, 1);
            Slider("hue", "Matiz", -1, 1);
            Slider("filmic", "Curva fílmica");
            Swatch("tint", "Filtro de cor", "#ffffff");
            Header("Bloom", "sun");
            Slider("bloom", "Intensidade", 0, 4);
            Slider("threshold", "Limiar", 0, 8);
            Slider("spread", "Dispersão", .25, 4);
            Swatch("bloomTint", "Cor do brilho", "#ffffff");
            Header("Vinheta", "camera");
            Slider("vignette", "Vinheta");
            Swatch("vignetteColor", "Cor da vinheta", "#000000");
            Slider("vignetteSmoothness", "Suavidade", .01);
            Slider("vignetteX", "Centro X");
            Slider("vignetteY", "Centro Y");
            Header("Óptica e película", "camera");
            Slider("distortion", "Distorção", -1, 1);
            Slider("lensX", "Centro X");
            Slider("lensY", "Centro Y");
            Slider("lensAxisX", "Eixo X");
            Slider("lensAxisY", "Eixo Y");
            Slider("lensScale", "Escala", .01, 5);
            Slider("fringe", "Aberração");
            Slider("grain", "Granulação");
            Slider("grainResponse", "Resposta");
            Header("Misturador RGB   /   saída ← entrada", "material");
            Slider("mixRR", "R ← R", -2, 2);
            Slider("mixRG", "R ← G", -2, 2);
            Slider("mixRB", "R ← B", -2, 2);
            Slider("mixGR", "G ← R", -2, 2);
            Slider("mixGG", "G ← G", -2, 2);
            Slider("mixGB", "G ← B", -2, 2);
            Slider("mixBR", "B ← R", -2, 2);
            Slider("mixBG", "B ← G", -2, 2);
            Slider("mixBB", "B ← B", -2, 2);
            Header("Tonalização dividida", "sun");
            Swatch("splitShadows", "Sombras", "#808080");
            Swatch("splitHighlights", "Realces", "#808080");
            Slider("splitBalance", "Balanço", -1, 1);
            Header("Lift (sombras)", "material");
            Slider("liftR", "Lift R", 0, 2);
            Slider("liftG", "Lift G", 0, 2);
            Slider("liftB", "Lift B", 0, 2);
            Slider("liftW", "Lift W", -1, 1);
            Header("Gamma (meios-tons)", "material");
            Slider("gammaR", "Gamma R", 0, 2);
            Slider("gammaG", "Gamma G", 0, 2);
            Slider("gammaB", "Gamma B", 0, 2);
            Slider("gammaW", "Gamma W", -1, 1);
            Header("Gain (luzes)", "material");
            Slider("gainR", "Gain R", 0, 2);
            Slider("gainG", "Gain G", 0, 2);
            Slider("gainB", "Gain B", 0, 2);
            Slider("gainW", "Gain W", -1, 1);
            s.Scrollbar(new(s.W - 12, 0, 12, s.H), height, panel.Offset, k => { panel.Offset = k; panel.Invalidate(); });
        }
        void Histogram(Sheet s)
        {
            s.Fill(s.Bounds, Chrome.Field); s.Fill(new(0, 0, s.W, 23), Chrome.Head);
            s.Label("Histograma   /   RGB", new(10, 1, 183, 21), Chrome.Light, 12.5f, true);
            s.Label($"Canal no limite em {scale:P1} da amostra", new(s.W - 293, 1, 281, 21), Chrome.Text, 12, false, 2);
            int w = s.W - 34, h = s.H - 54;
            for (int i = 0; i <= 4; i++)
            {
                s.Rule(17, 32 + h * i / 4, w, Chrome.Body);
                s.Col(17 + w * i / 4, 32, h, Chrome.Body);
            }
            s.G.SmoothingMode = SmoothingMode.AntiAlias;
            for (int c = 0; c < 3; c++)
            {
                var color = c == 0 ? Hex("#FF766F") : c == 1 ? Hex("#5BE391") : Hex("#68AEFF");
                using var pen = new Pen(Color.FromArgb(220, color), 1.45f);
                using var area = new SolidBrush(Color.FromArgb(43, color));
                PointF[] points = new PointF[130]; points[0] = new(17, 32 + h); points[129] = new(17 + w, 32 + h);
                for (int j = 0; j < 128; j++) points[j + 1] = new(17 + j * w / 127f,
                    32 + h - h * (float)(Math.Log(1 + histogram[c, j]) / Math.Log(1 + peak)));
                s.G.FillPolygon(area, points); s.G.DrawLines(pen, points);
            }
            for (int i = 0; i <= 4; i++) s.Label(Math.Min(i * 64, 255).ToString(), new(2 + i * w / 4, s.H - 21, 30, 19), Chrome.Quiet, 11.5f, false, 1);
        }
    }
}
