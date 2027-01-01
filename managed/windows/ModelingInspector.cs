// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal sealed partial class ModelingEditor
{
    readonly List<(Button Button, Func<ModelingState, bool> Test)> enabled = [];
    readonly Panel[] contextual = new Panel[4];
    readonly ModelingNumber[] vector = new ModelingNumber[3], dimensions = new ModelingNumber[3];
    readonly Button[] shapeButtons = new Button[ModelingShapes.Shapes.Length];
    Button smoothing = null!, swatch = null!, shapeChange = null!;
    ModelingChoice transform = null!;
    ModelingNumber amount = null!, inset = null!, detail = null!;
    Label pivot = null!, shapeLabel = null!;
    int chosenShape;

    static void Heading(Control panel, string text, int y)
    {
        var caption = panel.Add(Caption("   " + text, 282, 25, Fore, 12, true), 5, y);
        caption.BackColor = Bar;
    }

    static Label Hint(Control panel, string text, int y, int height = 25)
    {
        var label = panel.Add(Caption(text, 266, height, Sub, 12), 13, y);
        label.AutoEllipsis = false;
        return label;
    }

    static ModelingNumber NumberField(Control panel, string text, int x, int y, int w, decimal min, decimal max,
        decimal start, decimal step = .1m, int digits = 2)
    {
        var input = panel.Add(new ModelingNumber(text, w, min, max, start, step, digits), x, y);
        Tips.SetToolTip(input, text);
        return input;
    }

    static void Coordinates(Control panel, ModelingNumber[] boxes, int y, bool size)
    {
        Color[] labels = [Hex("#f18f8d"), Hex("#a9d378"), Hex("#87b9fe")];
        for (int i = 0; i < 3; i++)
        {
            string name = "XYZ"[i].ToString();
            panel.Add(Caption(name, 18, 23, labels[i], 12, true), 12 + i * 91, y);
            boxes[i] = NumberField(panel, (size ? "Dimensão " : "Transformar ") + name, 28 + i * 91, y, 70,
                size ? .01m : -10000m, 10000, size ? 1 : 0);
        }
    }

    static Vector3 ReadValues(ModelingNumber[] boxes) => new((float)boxes[0].Value, (float)boxes[1].Value, (float)boxes[2].Value);
    static void ResetValues(ModelingNumber[] boxes, decimal value)
    {
        foreach (var field in boxes) field.Value = value;
    }

    Button Operation(Control panel, string text, int x, int y, int w, Action click,
        Func<ModelingState, bool> check, string? hint = null)
    {
        var button = ButtonAt(panel, text, x, y, w, click, hint);
        enabled.Add((button, check));
        return button;
    }

    void SelectAllParts(bool invert) => SelectPart(s => s with
    {
        Selected = Enumerable.Range(0, s.Count).Where(id => !invert || !s.Selected.Contains(id)).ToHashSet()
    });

    void SetupEdit()
    {
        var page = pages[0];
        Heading(page, "Transformar seleção", 6);
        pivot = Hint(page, "", 34);
        Coordinates(page, vector, 62, false);
        transform = page.Add(Combo(155, ["Mover", "Girar em graus", "Escalar por fator"]), 12, 95);
        transform.SelectedIndexChanged += (_, _) => ResetValues(vector, transform.SelectedIndex == 2 ? 1 : 0);
        Operation(page, "Transformar", 172, 93, 108, Precise, s => s.Selected.Count != 0);
        ButtonAt(page, "Selecionar tudo", 12, 128, 132, () => SelectAllParts(false), "Ctrl+A");
        ButtonAt(page, "Inverter seleção", 148, 128, 132, () => SelectAllParts(true), "Ctrl+I");

        for (int i = 0; i < contextual.Length; i++)
            contextual[i] = page.Add(new Panel { Size = new(287, 270), BackColor = Body }, 0, 164);
        var faces = contextual[(int)ModelingMode.Face];
        Heading(faces, "Operações de face", 0);
        faces.Add(Caption("Distância", 77, 23, Sub, 12), 12, 34);
        amount = NumberField(faces, "Distância de extrusão", 87, 34, 77, -1000, 1000, .25m, .05m);
        Operation(faces, "Extrudar", 168, 32, 112, () => Edit(s => s.Extrude((float)amount.Value)), Any,
            "Criar uma tampa e paredes apenas no contorno da seleção.");
        faces.Add(Caption("Recuo %", 77, 23, Sub, 12), 12, 65);
        inset = NumberField(faces, "Recuo por face em porcentagem", 87, 65, 77, .1m, 99.9m, 20, 5, 1);
        Operation(faces, "Recuar", 168, 63, 112, () => Edit(s => s.Inset((float)inset.Value / 100)), Any);
        Operation(faces, "Relevo", 12, 95, 132, () => Edit(s => s.Inset((float)inset.Value / 100, (float)amount.Value)), Any,
            "Aplicar o recuo e a distância em uma só operação.");
        Operation(faces, "Subdividir", 148, 95, 132, () => Edit(s => s.Divide()), Any);
        Operation(faces, "Triangular", 12, 125, 132, () => Edit(s => s.Triangulate()), Any);
        Operation(faces, "Unir coplanares", 148, 125, 132, () => Edit(s => s.Merge()), s => s.Selected.Count > 1);
        Operation(faces, "Inverter normal", 12, 155, 132, () => Edit(s => s.Flip()), Any);
        Operation(faces, "Duplicar", 148, 155, 132, () => Edit(s => s.Duplicate()), Any, "Duplicar as faces   •   Ctrl+D");
        Operation(faces, "+ Vizinhas", 12, 185, 132, () => SelectPart(s => s.Grow(false)), Any, "Expandir a seleção em uma faixa");
        Operation(faces, "− Vizinhas", 148, 185, 132, () => SelectPart(s => s.Grow(true)), Any, "Contrair a seleção em uma faixa");
        Operation(faces, "Conectadas", 12, 215, 132, () => SelectPart(s => s.Connected(s.Selected.First(), false, false)), Any);
        Operation(faces, "Excluir faces", 148, 215, 132, () => Edit(s => s.Remove()), Some, "Delete");

        var edges = contextual[(int)ModelingMode.Edge];
        Heading(edges, "Operações de aresta", 0);
        Operation(edges, "Cortar em anel", 12, 34, 132, () => Edit(s => s.Divide(true)), s => s.Selected.Count == 1);
        Operation(edges, "Dividir arestas", 148, 34, 132, () => Edit(s => s.Divide()), Any);
        Operation(edges, "Fechar abertura", 12, 65, 132, () => Edit(s => s.Cap(View.Tint)), Any);
        Operation(edges, "Excluir faces", 148, 65, 132, () => Edit(s => s.Remove()), Any, "Excluir todas as faces ligadas às arestas escolhidas");
        Operation(edges, "Criar ponte", 12, 96, 132, () => Edit(s => s.Bridge(View.Tint, false)), s => s.Selected.Count == 2);
        Operation(edges, "Ligar anéis", 148, 96, 132, () => Edit(s => s.Bridge(View.Tint, true)), s => s.Selected.Count == 2);
        Chamfer(edges, 127);
        Hint(edges, "Selecione uma aresta para cortar o anel ou fechar uma abertura. Para ligar anéis, selecione uma aresta em cada abertura.", 167, 68);

        var vertices = contextual[(int)ModelingMode.Vertex];
        Heading(vertices, "Operações de vértice", 0);
        Operation(vertices, "Soldar no centro", 12, 34, 132, () => Edit(s => s.Weld()), s => s.Selected.Count >= 2);
        Operation(vertices, "Excluir faces", 148, 34, 132, () => Edit(s => s.Remove()), Any, "Excluir as faces ligadas aos vértices escolhidos");
        Operation(vertices, "Alinhar os vértices à grade", 12, 65, 268, () => Edit(s => s.Transform(p =>
        {
            float step = View.Step;
            return new(MathF.Round(p.X / step) * step, MathF.Round(p.Y / step) * step, MathF.Round(p.Z / step) * step);
        })), Any);
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            Operation(vertices, "Aplanar " + "XYZ"[i], 12 + 91 * i, 96, 86, () => Edit(s =>
            {
                var pivot = s.Bounds().Pivot;
                return s.Transform(p => { p[k] = pivot[k]; return p; });
            }), s => s.Selected.Count >= 2);
        }
        Chamfer(vertices, 127);
        Hint(vertices, "Arraste no vazio para selecionar por retângulo. Ative Raio X para alcançar vértices atrás das faces visíveis.", 167, 70);

        var whole = contextual[(int)ModelingMode.Object];
        Heading(whole, "Objeto", 0);
        Chamfer(whole, 34);
        ButtonAt(whole, "Suavizar forma   •   Catmull–Clark", 12, 65, 268, () => Edit(s => s.Refine()),
            "Subdividir e suavizar a geometria em uma etapa.");
        for (int i = 0; i < 3; i++)
        {
            int axis = i;
            ButtonAt(whole, "Inverter " + "XYZ"[axis], 12 + 91 * i, 96, 86, () => Edit(s => s.Mirror(axis)),
                "Espelhar e preservar a orientação da superfície");
        }
        ButtonAt(whole, "Adicionar forma", 12, 127, 132, () => Page(1));
        ButtonAt(whole, "Cor da malha", 148, 127, 132, () => Page(2));
        Hint(whole, "As transformações alteram a geometria local. A posição e a escala do objeto na cena permanecem iguais.", 167, 66);

        Heading(page, "Malha", 420);
        smoothing = ButtonAt(page, "Suavizar normais", 12, 452, 268, () => Edit(s => s.Smooth()));
        ButtonAt(page, "Centralizar", 12, 483, 132, () => Edit(s => s.Center(false), true), "Centralizar a malha na origem local");
        ButtonAt(page, "Base no solo", 148, 483, 132, () => Edit(s => s.Center(true), true), "Mover a base para Y = 0 e centralizar em X e Z");
        Hint(page, "A edição altera apenas a malha. Confira colisores e encaixes no inspetor da cena.", 516, 50);

        static bool Any(ModelingState s) => s.Selected.Count > 0;
        static bool Some(ModelingState s) => s.Selected.Count > 0 && s.Selected.Count < s.Count;
        void Chamfer(Panel target, int y)
        {
            target.Add(Caption("Chanfro %", 77, 23, Sub, 12), 12, y + 2);
            var amount = NumberField(target, "Fração do chanfro", 87, y + 2, 77, 1, 49, 12, 1, 1);
            Operation(target, "Chanfrar", 168, y, 112, () => Edit(s => s.Chamfer((float)amount.Value / 100)), Any);
        }
    }

    void Precise()
    {
        var delta = ReadValues(vector);
        int kind = transform.SelectedIndex;
        bool applied = Edit(s => kind switch
        {
            0 => s.Move(delta),
            1 => s.Rotate(UnitX, delta.X).Rotate(UnitY, delta.Y).Rotate(UnitZ, delta.Z),
            _ => s.Scale(delta)
        });
        if (applied) ResetValues(vector, kind == 2 ? 1 : 0);
    }

    void SetupShapes()
    {
        var page = pages[1];
        Heading(page, "Primitivas", 6);
        for (int i = 0; i < shapeButtons.Length; i++)
        {
            int k = i;
            var (key, name) = ModelingShapes.Shapes[i];
            var b = ButtonAt(page, "", 9 + 69 * (i % 4), 39 + 68 * (i / 4), 67, () => ChooseShape(k), name);
            b.AccessibleName = name;
            b.Height = 66;
            b.Image = ModelingIcons.Shape(key);
            b.ImageAlign = ContentAlignment.TopCenter;
            b.Disposed += (_, _) => b.Image?.Dispose();
            b.Paint += (_, e) => PaintText(e.Graphics, name, new(0, 43, b.Width, 20), name.Length > 9 ? 10 : 11, Fore, false,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            shapeButtons[i] = b;
        }
        Heading(page, "Dimensões locais", 318);
        Coordinates(page, dimensions, 352, true);
        page.Add(Caption("Segmentos", 105, 23, Sub, 12), 12, 383);
        detail = NumberField(page, "Segmentos, dentes ou degraus", 118, 383, 73, 3, 64, 12, 1, 0);
        ButtonAt(page, "Restaurar", 195, 381, 85, () => { ResetValues(dimensions, 1); detail.Value = 12; });
        shapeLabel = Hint(page, "", 415, 30);
        shapeChange = ButtonAt(page, "", 12, 451, 268, () => Shape(false));
        shapeChange.BackColor = Chosen;
        ButtonAt(page, "Adicionar à malha", 12, 482, 268, () => Shape(true));
        Hint(page, "Adicionar posiciona a nova peça ao lado da atual e já seleciona suas faces para edição.", 517, 52);
        ChooseShape(0);
    }

    internal void ChooseShape(int id)
    {
        chosenShape = id;
        for (int i = 0; i < shapeButtons.Length; i++) Active(shapeButtons[i], i == id);
        var (shape, name) = ModelingShapes.Shapes[id];
        detail.Enabled = shape is not ("box" or "plane" or "floor" or "ramp" or "pyramid" or "crystal");
        shapeLabel.Text = name + "   ·   " + (shape == "stairs" ? "degraus" : shape == "gear" ? "dentes" :
            detail.Enabled ? "segmentos ajustáveis" : "forma simples");
        shapeChange.Text = "Substituir por " + name.ToLowerInvariant();
    }

    internal void Shape(bool append)
    {
        var size = ReadValues(dimensions);
        bool ok = Edit(s =>
        {
            var shape = ModelingShapes.Make(ModelingShapes.Shapes[chosenShape].Key, size, (int)detail.Value, View.Tint);
            return append ? s.Append(shape) : ModelingState.Start(shape);
        }, true);
        if (!ok) return;
        View.SetTool(ModelingTool.Move);
        Page(0);
    }

    void SetupColor()
    {
        var page = pages[2];
        Heading(page, "Cor do pincel", 6);
        swatch = ButtonAt(page, "", 12, 41, 268, PickColor, "Escolher uma cor personalizada");
        swatch.Height = 42;
        swatch.Font = Face(13, true, "Consolas");
        int[] palette =
        [
            0xf4f0e5, 0xd3d5d5, 0xadb3b8, 0x798590, 0x505b66, 0x282f3a,
            0xffd88c, 0xf5ae55, 0xe87a42, 0xcd5447, 0x9d4741, 0x633641,
            0xefb98d, 0xc78a69, 0x986148, 0x734931, 0x514137, 0x362d2d,
            0xd5e9a1, 0xa7cc69, 0x78ae5f, 0x509261, 0x338475, 0x284f48,
            0x93e3d9, 0x63c3c6, 0x4fa5c4, 0x4884b1, 0x445a91, 0x283557,
            0xeec7df, 0xde8eae, 0xb77cb4, 0x885fab, 0x7353a2, 0x4d3d72
        ];
        for (int i = 0; i < palette.Length; i++)
        {
            int rgb = palette[i];
            var color = ButtonAt(page, "", 12 + (i % 6) * 45, 94 + (i / 6) * 34, 42,
                () => { View.Tint = rgb; Sync(); }, $"#{rgb:X6}");
            color.BackColor = Color.FromArgb(255, Color.FromArgb(rgb));
            color.Height = 31;
            color.FlatAppearance.MouseOverBackColor = ControlPaint.Light(color.BackColor);
            color.AccessibleName = $"Cor #{rgb:X6}";
        }
        Operation(page, "Amostra da face", 12, 309, 132, () =>
        {
            var state = Document.Current;
            View.Tint = state.Mesh.Faces[state.Selected.First()].Rgb; Sync();
        }, s => s.Mode == ModelingMode.Face && s.Selected.Count != 0);
        ButtonAt(page, "Outra cor…", 148, 309, 132, PickColor);
        Operation(page, "Aplicar à seleção", 12, 348, 268, () => Edit(s => s.Paint(View.Tint)),
            s => s.Selected.Count > 0 && s.Mode is ModelingMode.Face or ModelingMode.Object);
        ButtonAt(page, "Pintar por arraste   •   C", 12, 379, 268, () => SetTool(ModelingTool.Paint));
        Hint(page, "Escolha a cor e arraste sobre a malha. O pincel pinta as faces visíveis. Cada pincelada ocupa uma etapa no histórico.", 417, 78);
        Hint(page, "As cores são gravadas no próprio GLB e acompanham a malha exportada.", 496, 55);
    }

    void PickColor()
    {
        using var dialog = new ColorDialog { Color = currentColor.BackColor, FullOpen = true };
        if (dialog.ShowDialog(this) == DialogResult.OK) { View.Tint = dialog.Color.ToArgb() & 0xffffff; Sync(); }
    }

    void UpdateEdit()
    {
        var s = Document.Current;
        var p = s.Bounds().Pivot;
        for (int k = 0; k < 3; k++) if (Math.Abs(p[k]) < .005f) p[k] = 0;
        pivot.Text = s.Selected.Count == 0 ? "Selecione parte da malha."
            : $"Pivô      X {p.X:0.##}       Y {p.Y:0.##}       Z {p.Z:0.##}";
        for (int i = 0; i < contextual.Length; i++) contextual[i].Visible = i == (int)s.Mode;
        foreach (var item in enabled) item.Button.Enabled = item.Test(s);
        smoothing.Text = s.Mesh.Smooth ? "Normais suaves" : "Normais planas";
        Active(smoothing, s.Mesh.Smooth);
        swatch.BackColor = currentColor.BackColor;
        swatch.FlatAppearance.MouseOverBackColor = ControlPaint.Light(swatch.BackColor);
        swatch.ForeColor = swatch.BackColor.GetBrightness() > .54f ? Color.Black : Color.White;
        swatch.Text = $"#{View.Tint:X6}";
    }
}
