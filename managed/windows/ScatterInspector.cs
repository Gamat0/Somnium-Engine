// SPDX-License-Identifier: MIT
using static Somnium.Windows.ModelingEditor;

namespace Somnium.Windows;

internal sealed partial class ScatterEditor
{
    internal ScatterChoice Sources = null!, Targets = null!;
    internal ModelingNumber Radius = null!, Gap = null!, Amount = null!, Seed = null!, ScaleFrom = null!, ScaleTo = null!,
        TurnFrom = null!, TurnTo = null!, HeightOffset = null!, Slope = null!;
    internal Button AlignSlope = null!, Ground = null!, EraseType = null!, VisibleOnly = null!;
    Button pickSource = null!, pickSurface = null!;
    readonly Dictionary<ModelingNumber, ScatterSlider> sliders = [];
    Label details = null!;

    static string[] Disambiguate(IEnumerable<string> labels)
    {
        Dictionary<string, int> counts = new(StringComparer.OrdinalIgnoreCase);
        return labels.Select(text =>
        {
            int n = counts[text] = counts.GetValueOrDefault(text) + 1;
            return n == 1 ? text : text + "   (" + n + ")";
        }).ToArray();
    }

    void Inspector(Panel side)
    {
        Button Picker(int y, ScatterTool mode, string hint)
        {
            var button = ButtonAt(side, "", 274, y, 31, () => Tool(View.Tool == mode ? ScatterTool.Paint : mode), hint);
            button.AccessibleName = hint;
            button.Height = 24;
            var image = new Bitmap(18, 18, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(image))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var pen = new Pen(Fore, 1.6f) { LineJoin = LineJoin.Round, EndCap = LineCap.Round };
                using var head = new Pen(Fore, 4.5f) { EndCap = LineCap.Round };
                g.DrawLines(pen, new PointF[] { new(8, 5), new(2, 11), new(2, 15), new(6, 15), new(12, 9) });
                g.DrawLine(pen, 7, 4, 13, 10);
                g.DrawLine(head, 10, 7, 14, 3);
            }
            button.Image = image;
            button.Disposed += (_, _) => image.Dispose();
            return button;
        }
        Panel Section(int y, string title, string note = "")
        {
            var bar = side.Add(new Panel { Size = new(Sidebar - 18, 27), BackColor = Bar }, 0, y);
            bar.Add(Caption(title, 187, 26, Fore, 12, true), 12, 0);
            if (note != "")
            {
                var tag = bar.Add(Caption(note, 140, 26, Sub, 11), 166, 0);
                tag.TextAlign = ContentAlignment.MiddleRight;
            }
            return bar;
        }
        void TextAt(string caption, string hint, int y)
        {
            var label = side.Add(Caption(caption, 99, 24, Sub, 12), 13, y);
            Tips.SetToolTip(label, hint);
        }
        ModelingNumber Number(string label, int x, int y, int w, decimal min, decimal max, decimal value, decimal step, int digits)
        {
            var field = side.Add(new ModelingNumber(label, w, min, max, value, step, digits), x, y);
            field.Accepted += () => ReadSettings(field);
            return field;
        }
        ModelingNumber Slider(string title, string label, int y, decimal min, decimal max, decimal value,
            decimal step, int digits, bool log = true)
        {
            TextAt(title, label, y);
            var slider = side.Add(new ScatterSlider(label, min, max, log), 111, y);
            var field = Number(label, 221, y, 84, min, max, value, step, digits);
            sliders.Add(field, slider);
            slider.Display(value);
            slider.Adjusted += v => { field.Value = v; ReadSettings(field); };
            return field;
        }

        var library = Document.Library;
        var surfaceBar = Section(0, "Superfície de pintura");
        VisibleOnly = ButtonAt(surfaceBar, "Só visível", 199, 2, 106,
            () => Switch(View.Brush with { VisibleOnly = !View.Brush.VisibleOnly }),
            "Impedir que o pincel atravesse as outras malhas da cena.");
        VisibleOnly.Height = 23;
        Targets = side.Add(new ScatterChoice(257, Disambiguate(library.Targets.Select(t =>
            t.Shape == "terrain" ? t.Name + "   ·   Terreno" : t.Name))), 13, 35);
        Targets.SelectedIndex = library.DefaultTarget;
        Targets.AccessibleName = "Superfície";
        Tips.SetToolTip(Targets, "Escolha um terreno, uma malha estática ou todas as superfícies visíveis.");
        pickSurface = Picker(35, ScatterTool.SampleSurface, "Escolher superfície na vista   •   T ou Ctrl+Shift+clique");
        var sourceBar = Section(66, "Origem da cópia");
        var fit = ButtonAt(sourceBar, "Ajustar pincel", 199, 2, 106, () => Toggle(FitSource),
            "Calcular raio e espaçamento a partir do tamanho da origem");
        fit.Height = 23; fit.BringToFront();
        Sources = side.Add(new ScatterChoice(159, Disambiguate(library.Sources.Select(s => s.Label))), 111, 101);
        Sources.SelectedIndex = library.DefaultSource;
        Sources.AccessibleName = "Origem";
        Tips.SetToolTip(Sources, "Malhas visíveis da cena e formas simples da Somnium.");
        pickSource = Picker(101, ScatterTool.SampleSource, "Escolher origem na vista   •   I ou Ctrl+clique");
        details = side.Add(Caption("", 195, 23, Sub, 12), 111, 127);
        var hint = side.Add(Caption("Cópia visual, sem lógica,\nfísica ou áudio.", 194, 38, Sub, 12), 111, 150);
        hint.TextAlign = ContentAlignment.TopLeft;

        Section(198, "Pincel", "Unidades da cena");
        Radius = Slider("Raio", "Raio do pincel e da borracha", 233, .05m, 1000m, 1.65m, .1m, 2);
        Gap = Slider("Espaçamento", "Distância mínima entre os pontos de contato das cópias", 263, .01m, 1000m, .74m, .05m, 2);
        Amount = Slider("Por toque", "Número máximo de cópias por amostra do traço", 293, 1, 64, 5, 1, 0, false);
        TextAt("Semente", "Número que define a distribuição", 323);
        Seed = Number("Semente", 111, 323, 103, 0, 99999999, 1471, 1, 0);
        var change = ButtonAt(side, "Sortear", 221, 322, 84, () =>
        {
            Seed.Value = Random.Shared.Next(100000000);
            ReadSettings(Seed);
            View.Focus();
        }, "Trocar a semente dos próximos traços");
        change.Height = 25;

        Section(357, "Variação", "Mínimo     /     Máximo");
        TextAt("Escala ×", "Multiplicador uniforme da escala original", 391);
        ScaleFrom = Number("Escala mínima", 111, 391, 91, .01m, 100m, .78m, .05m, 2);
        ScaleTo = Number("Escala máxima", 214, 391, 91, .01m, 100m, 1.22m, .05m, 2);
        TextAt("Giro °", "Giro aleatório em torno do eixo vertical da cópia", 421);
        TurnFrom = Number("Giro mínimo", 111, 421, 91, -360, 360, 0, 5, 1);
        TurnTo = Number("Giro máximo", 214, 421, 91, -360, 360, 360, 5, 1);
        Slope = Slider("Inclinação °", "Inclinação máxima aceita. Use 90° para paredes e 180° para tetos.",
            451, 0, 180, 55, 5, 1, false);
        TextAt("Elevação", "Distância à superfície na direção de apoio da base", 481);
        HeightOffset = Number("Elevação", 111, 481, 91, -1000, 1000, 0, .05m, 2);
        var reset = ButtonAt(side, "Restaurar", 214, 480, 91, ResetVariation, "Restaurar os intervalos de variação");
        reset.Height = 25;
        AlignSlope = ButtonAt(side, "Alinhar à normal", 13, 513, 144,
            () => Switch(View.Brush with { Align = !View.Brush.Align }), "Inclinar as cópias na direção da face atingida");
        Ground = ButtonAt(side, "Apoiar a base", 159, 513, 146,
            () => Switch(View.Brush with { Ground = !View.Brush.Ground }), "Desligue para posicionar a origem no contato.");
        Section(550, "Borracha", "E   /   Shift");
        EraseType = ButtonAt(side, "Apagar somente esta origem", 13, 584, 292,
            () => Switch(View.Brush with { EraseType = !View.Brush.EraseType }),
            "Restrinja a borracha ao objeto escolhido em Origem da cópia.");
        side.Add(Caption("As malhas originais ficam intactas.", 292, 31, Sub, 12), 13, 612);
        Targets.SelectedIndexChanged += (_, _) =>
        {
            ReadSettings();
            if (View.Ready && !View.Sampling) View.Frame(false);
            View.Focus();
        };
        Sources.SelectedIndexChanged += (_, _) =>
        {
            ReadSettings();
            View.Focus();
        };
        View.Sampled += (index, surface) =>
        {
            View.Tool = surface ? ScatterTool.SampleSurface : ScatterTool.SampleSource;
            if (surface) Targets.SelectedIndex = index;
            else Sources.SelectedIndex = index;
            Tool(ScatterTool.Paint);
        };
        ShowSwitches();
    }

    void ShowSwitches()
    {
        Active(AlignSlope, View.Brush.Align);
        Active(Ground, View.Brush.Ground);
        Active(EraseType, View.Brush.EraseType);
        Active(VisibleOnly, View.Brush.VisibleOnly);
        string Mark(bool value, string text) => value ? "✓  " + text : text;
        AlignSlope.Text = Mark(View.Brush.Align, "Alinhar à normal");
        Ground.Text = Mark(View.Brush.Ground, "Apoiar a base");
        EraseType.Text = Mark(View.Brush.EraseType, "Apagar somente esta origem");
        VisibleOnly.Text = Mark(View.Brush.VisibleOnly, "Só visível");
        var source = Document.Library.Sources[View.Brush.Source];
        details.Text = $"{source.Kind}    •    Camada {source.Layer}";
    }
    void Switch(ScatterBrush next)
    {
        View.Brush = next;
        ShowSwitches();
        View.RefreshView(); View.Focus();
    }
    void ResetVariation()
    {
        ScaleFrom.Value = .78m; ScaleTo.Value = 1.22m;
        TurnFrom.Value = 0; TurnTo.Value = 360;
        HeightOffset.Value = 0; Slope.Value = 55;
        ReadSettings();
        View.Focus();
    }
    void FitSource()
    {
        if (!View.Ready) return;
        try
        {
            var box = Document.Template(View.Brush.Source).Extent;
            var size = box.High - box.Low;
            float distance = Math.Max(size.X, size.Z);
            Gap.Value = (decimal)Math.Clamp(distance * 1.12f, .01f, 1000);
            Radius.Value = Math.Max(.05m, Gap.Value * 2.1m);
            ReadSettings();
        }
        catch (InvalidDataException ex) { status.Text = ex.Message; }
    }
    void ResizeBrush(float factor)
    {
        var next = Radius.Value * (decimal)factor;
        if (decimal.Round(next, 2) == Radius.Value) next += factor < 1 ? -.01m : .01m;
        Radius.Value = next;
        ReadSettings(Radius);
    }

    internal void ReadSettings(ModelingNumber? changed = null)
    {
        if (View.InGesture) return;
        if (ScaleFrom.Value > ScaleTo.Value)
        {
            if (changed == ScaleFrom) ScaleTo.Value = ScaleFrom.Value;
            else ScaleFrom.Value = ScaleTo.Value;
        }
        if (TurnFrom.Value > TurnTo.Value)
        {
            if (changed == TurnFrom) TurnTo.Value = TurnFrom.Value;
            else TurnFrom.Value = TurnTo.Value;
        }
        View.Brush = View.Brush with
        {
            Source = Sources.SelectedIndex,
            Target = Document.Library.Targets[Targets.SelectedIndex].Id,
            Radius = (float)Radius.Value,
            Gap = (float)Gap.Value,
            Amount = (int)Amount.Value,
            Seed = (int)Seed.Value,
            ScaleFrom = (float)ScaleFrom.Value,
            ScaleTo = (float)ScaleTo.Value,
            TurnFrom = (float)TurnFrom.Value,
            TurnTo = (float)TurnTo.Value,
            Height = (float)HeightOffset.Value,
            Slope = (float)Slope.Value
        };
        foreach (var (field, slider) in sliders) slider.Display(field.Value);
        ShowSwitches();
        View.RefreshView();
    }
}
