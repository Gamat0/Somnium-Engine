// SPDX-License-Identifier: MIT
using System.Numerics;
using static Somnium.Windows.ModelingEditor;

namespace Somnium.Windows;

internal sealed partial class SplineEditor
{
    readonly ModelingNumber[,] coordinates = new ModelingNumber[3, 3];
    readonly Button[] parts = new Button[3], profiles = new Button[3];
    ModelingNumber indexBox = null!, scaleBox = null!, bank = null!, resolution = null!, sides = null!,
        widthBox = null!, heightBox = null!, repeat = null!, copies = null!, duration = null!, lateral = null!, lift = null!;
    ModelingChoice mode = null!, preset = null!, images = null!, targetBox = null!, facing = null!;
    Label indexCount = null!, dimension = null!, textureInfo = null!, spacing = null!, targetInfo = null!;
    Button closed = null!, remove = null!, add = null!, stripe = null!, level = null!, caps = null!,
        tint = null!, border = null!, ends = null!, anchor = null!, markers = null!, loop = null!,
        pingPong = null!, scatter = null!, animate = null!, useObject = null!;
    PictureBox icon = null!;
    SplineTexture? thumbnail;
    internal SplineState State => Document.Current;

    static void Heading(Control parent, string title, int y)
    {
        var label = parent.Add(Caption("   " + title, 296, 25, Fore, 12, true), 5, y);
        label.BackColor = Bar;
    }
    static Label LabelAt(Control parent, string text, int x, int y, int width = 139, int height = 24)
    {
        var label = parent.Add(Caption(text, width, height, Sub, 12), x, y);
        label.AutoEllipsis = false;
        return label;
    }
    ModelingNumber Number(Control panel, string text, int x, int y, int w, decimal min, decimal max,
        decimal initial, decimal step, int digits, Action<decimal> apply)
    {
        var field = panel.Add(new ModelingNumber(text, w, min, max, initial, step, digits), x, y);
        Tips.SetToolTip(field, text);
        field.Accepted += () => { if (!syncing && !saving) apply(field.Value); };
        return field;
    }
    void Next(int by)
    {
        int count = State.Path.Knots.Length;
        View.Select((State.Index + count + by) % count);
        View.Focus();
    }
    void SplitSelected()
    {
        Edit(s => s.Split(Math.Min(s.Path.Segments - 1, s.Index), .5f));
        View.Focus();
    }

    void SetupKnots()
    {
        var page = pages[0];
        Heading(page, "Traçado inicial", 6);
        preset = page.Add(new ModelingChoice(165, ["Curva em S", "Reta", "Círculo", "Circuito", "Hélice", "Ondulação"]), 12, 39);
        ButtonAt(page, "Usar traçado", 182, 37, 111, () =>
        {
            Stop();
            Edit(_ => new(SplineCurve.Preset(preset.SelectedIndex), 0), true);
            SetTool(SplineTool.Move);
        }, "Substituir a curva da janela pelo traçado escolhido. A ação pode ser desfeita.");
        Heading(page, "Ponto de controle", 74);
        ButtonAt(page, "‹", 12, 108, 31, () => Next(-1), "Anterior   •   PgUp");
        indexBox = Number(page, "Índice do ponto", 48, 110, 66, 1, SplineCurve.Limit, 1, 1, 0,
            i => View.Select(Math.Min((int)i, State.Path.Knots.Length) - 1));
        indexCount = LabelAt(page, "", 119, 109, 50);
        ButtonAt(page, "›", 167, 108, 31, () => Next(1), "Próximo   •   PgDn");
        remove = ButtonAt(page, "Excluir", 203, 108, 90, () => Edit(s => s.Remove()), "Remover ponto   •   Delete");

        string[] partNames = ["Posição", "Entrada", "Saída"];
        Color[] axisColor = [Hex("#f2948e"), Hex("#a9d572"), Hex("#91bcfc")];
        for (int p = 0; p < parts.Length; p++)
        {
            int row = p, y = 148 + p * 53;
            var part = (SplinePart)p;
            parts[p] = ButtonAt(page, partNames[p], 12, y, 74, () =>
            {
                View.Select(State.Index, part); SetTool(SplineTool.Move);
            });
            parts[p].Height = 20;
            string caption = p == 0 ? "Coordenadas locais" : "Distância relativa ao ponto";
            LabelAt(page, caption, 95, y - 2, 201);
            for (int i = 0; i < 3; i++)
            {
                int axis = i;
                string letter = "XYZ"[i].ToString();
                var label = LabelAt(page, letter, 12 + 95 * i, y + 23, 15);
                label.ForeColor = axisColor[i]; label.Font = Face(12, true);
                coordinates[p, i] = Number(page, partNames[row] + " " + letter, 27 + 95 * i, y + 23, 75,
                    -199999, 199999, 0, .1m, 3, value => Edit(s =>
                    {
                        var position = s.Knot.Position(part);
                        position[axis] = (float)value + (part == SplinePart.Point ? 0 : s.Knot.Point[axis]);
                        return (s with { Part = part }).Move(position);
                    }));
            }
        }
        LabelAt(page, "Tangentes", 12, 311, 98);
        mode = page.Add(new ModelingChoice(172, ["Automáticas", "Lineares", "Espelhadas", "Alinhadas", "Livres"]), 121, 311);
        mode.SelectedIndexChanged += (_, _) => Edit(s => s.Mode((SplineMode)mode.SelectedIndex));
        LabelAt(page, "Largura local", 12, 345);
        scaleBox = Number(page, "Multiplicador de largura no ponto", 165, 345, 128, .01m, 100, 1, .05m, 2,
            value => Edit(s => s.Profile((float)value, s.Knot.Roll)));
        LabelAt(page, "Inclinação em graus", 12, 376);
        bank = Number(page, "Giro do perfil em torno da tangente", 165, 376, 128, -3600, 3600, 0, 5, 1,
            value => Edit(s => s.Profile(s.Knot.Scale, (float)value)));

        Heading(page, "Editar curva", 411);
        ButtonAt(page, "Dividir segmento", 12, 445, 138, SplitSelected, "Inserir um ponto preservando o traçado   •   Insert");
        add = ButtonAt(page, "Estender", 154, 445, 139, () =>
        {
            Edit(s => s.Append(), true); View.Focus();
        }, "Estender pela tangente do último ponto");
        ButtonAt(page, "Inverter sentido", 12, 476, 138, () => Edit(s => s.Reverse()));
        closed = ButtonAt(page, "Fechar curva", 154, 476, 139, () => Modify(p => p with { Closed = !p.Closed }));
        LabelAt(page, "Clique duas vezes na linha para inserir um ponto. Os losangos ajustam as alças de entrada e saída.", 12, 513, 280, 60);
    }

    void SyncKnots()
    {
        var state = State;
        var knot = state.Knot;
        indexBox.Value = state.Index + 1;
        indexCount.Text = "de " + state.Path.Knots.Length;
        for (int id = 0; id < 3; id++)
        {
            Active(parts[id], (int)state.Part == id);
            var v = id == 0 ? knot.Point : id == 1 ? knot.In : knot.Out;
            for (int i = 0; i < 3; i++) coordinates[id, i].Value = (decimal)v[i];
        }
        remove.Enabled = state.Path.Knots.Length > (state.Path.Closed ? 3 : 2);
        add.Enabled = !state.Path.Closed && state.Path.Knots.Length < SplineCurve.Limit;
        mode.SelectedIndex = (int)knot.Mode;
        bank.Value = (decimal)knot.Roll; scaleBox.Value = (decimal)knot.Scale;
        closed.Text = state.Path.Closed ? "Curva fechada" : "Fechar curva";
        Active(closed, state.Path.Closed);
    }

    void Modify(Func<SplineCurve, SplineCurve> change) => Edit(s => s with { Path = change(s.Path) });

    void SetupShape()
    {
        var page = pages[1];
        Heading(page, "Perfil da malha", 6);
        string[] names = ["Estrada", "Tubo", "Fita"];
        for (int i = 0; i < profiles.Length; i++)
        {
            var shape = (SplineShape)i;
            string name = names[i];
            var button = ButtonAt(page, "", 12 + 95 * i, 40, 91, () =>
            {
                Modify(p => p with { Shape = shape, Level = shape == SplineShape.Road });
                View.Focus();
            }, name);
            button.Height = 68; button.AccessibleName = name;
            button.Paint += (_, e) => DrawProfile(e.Graphics, shape, name);
            profiles[i] = button;
        }
        dimension = LabelAt(page, "Largura", 12, 120);
        widthBox = Number(page, "Largura ou diâmetro", 165, 120, 128, .01m, 10000, 1, .1m, 2,
            v => Modify(p => p with { Width = (float)v }));
        LabelAt(page, "Espessura", 12, 150);
        heightBox = Number(page, "Espessura da estrada", 165, 150, 128, .001m, 1000, .1m, .01m, 3,
            v => Modify(p => p with { Height = (float)v }));
        LabelAt(page, "Lados do tubo", 12, 180);
        sides = Number(page, "Segmentos radiais", 165, 180, 128, 3, 48, 12, 1, 0,
            v => Modify(p => p with { Sides = (int)v }));
        LabelAt(page, "Divisões por trecho", 12, 210);
        resolution = Number(page, "Resolução longitudinal por segmento", 165, 210, 128, 2, 64, 20, 1, 0,
            v => Modify(p => p with { Resolution = (int)v }));
        stripe = ButtonAt(page, "Faixas", 12, 244, 82, () => Modify(p => p with { Stripe = !p.Stripe }));
        caps = ButtonAt(page, "Tampas", 98, 244, 82, () => Modify(p => p with { Caps = !p.Caps }));
        level = ButtonAt(page, "Nivelar", 184, 244, 109, () => Modify(p => p with { Level = !p.Level }),
            "Manter a direção transversal paralela ao chão antes de aplicar a inclinação do ponto");
        Heading(page, "Aparência e UV", 282);
        LabelAt(page, "Cor da superfície", 12, 316);
        tint = ButtonAt(page, "", 165, 315, 128, () => PickColor(false));
        LabelAt(page, "Cor das faixas", 12, 347);
        border = ButtonAt(page, "", 165, 346, 128, () => PickColor(true));
        LabelAt(page, "Repetir a cada", 12, 379);
        repeat = Number(page, "Distância entre repetições da textura", 165, 379, 128, .01m, 10000, 2, .25m, 2,
            v => Modify(p => p with { Repeat = (float)v }));
        images = page.Add(new ModelingChoice(281, ["Sem imagem", "Imagem incorporada", .. pictures.Select(p => p.S("name"))]), 12, 415);
        images.SelectedIndexChanged += (_, _) =>
        {
            if (syncing) return;
            int selected = images.SelectedIndex;
            if (selected == 0) { Modify(p => p with { Texture = null }); return; }
            if (selected == 1) { Sync(); return; }
            LoadTexture(() => pictures[selected - 2]);
        };
        icon = page.Add(new PictureBox { BackColor = Field, Size = new(70, 61) }, 12, 448);
        icon.Disposed += (_, _) => icon.Image?.Dispose();
        textureInfo = LabelAt(page, "", 91, 447, 202, 29);
        ButtonAt(page, "Arquivo…", 91, 481, 96, ChooseTexture);
        ButtonAt(page, "Remover", 190, 481, 103, () => Modify(p => p with { Texture = null }));
        LabelAt(page, "A cor multiplica a imagem. Use branco para preservar suas cores. O GLB inclui uma cópia PNG.", 12, 518, 283, 58);
    }

    static void DrawProfile(Graphics g, SplineShape shape, string name)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (shape == SplineShape.Road)
        {
            using var asphalt = new SolidBrush(Hex("#88929f"));
            g.FillPolygon(asphalt, new PointF[] { new(11, 41), new(36, 8), new(56, 8), new(80, 41) });
            using var yellow = new Pen(Hex("#edbf69"), 2);
            g.DrawLine(yellow, 46, 9, 46, 40);
            g.DrawLine(Pens.WhiteSmoke, 15, 40, 37, 9); g.DrawLine(Pens.WhiteSmoke, 76, 40, 54, 9);
        }
        else if (shape == SplineShape.Tube)
        {
            using var gradient = new LinearGradientBrush(new Point(44, 11), new Point(57, 36), Hex("#a4e6ec"), Hex("#438899"));
            g.FillPolygon(gradient, new PointF[] { new(28, 18), new(60, 6), new(70, 29), new(36, 43) });
            g.FillEllipse(gradient, 54, 6, 20, 24);
            g.FillEllipse(Brushes.LightBlue, 19, 17, 26, 27);
            g.FillEllipse(Brushes.DarkSlateGray, 22, 20, 20, 21);
        }
        else
        {
            using var path = new GraphicsPath();
            path.AddBezier(9, 23, 39, -22, 53, 50, 81, 12);
            path.AddLine(81, 12, 81, 28);
            path.AddBezier(81, 28, 53, 66, 39, -6, 9, 39);
            path.CloseFigure();
            using var gradient = new LinearGradientBrush(new Point(8, 0), new Point(81, 0), Hex("#e99c78"), Hex("#a25646"));
            g.FillPath(gradient, path);
        }
        PaintText(g, name, new(0, 45, 91, 20), 12, Fore, false, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    void PickColor(bool line)
    {
        int color = line ? State.Path.Border : State.Path.Color;
        using var dialog = new ColorDialog { FullOpen = true, Color = Color.FromArgb(255, Color.FromArgb(color)) };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        int rgb = dialog.Color.ToArgb() & 0xffffff;
        Modify(p => line ? p with { Border = rgb } : p with { Color = rgb });
    }
    void ChooseTexture()
    {
        using var file = new OpenFileDialog { Title = "Textura da curva", Filter = AssetPayload.Filter("image") };
        if (file.ShowDialog(this) != DialogResult.OK) return;
        LoadTexture(() => AssetPayload.ReadFile(file.FileName).Object(Id(), Path.GetFileName(file.FileName)));
    }

    void LoadTexture(Func<JsonObject> read)
    {
        try
        {
            var texture = SplineFile.ImageAsset(read());
            Modify(p => p with { Texture = texture });
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or FormatException or ArgumentException)
        { Sync(); Error(ex.Message); }
    }

    void SyncShape()
    {
        var path = State.Path;
        bool road = path.Shape == SplineShape.Road, tube = path.Shape == SplineShape.Tube;
        for (int i = 0; i < profiles.Length; i++) Active(profiles[i], (int)path.Shape == i);
        dimension.Text = tube ? "Diâmetro" : "Largura";
        widthBox.Value = (decimal)path.Width;
        heightBox.Value = (decimal)path.Height; heightBox.Enabled = road;
        sides.Value = path.Sides; sides.Enabled = tube;
        resolution.Value = path.Resolution; repeat.Value = (decimal)path.Repeat;
        caps.Enabled = !path.Closed && (tube || road); stripe.Enabled = road;
        Active(caps, path.Caps); Active(stripe, path.Stripe); Active(level, path.Level);
        void Swatch(Button button, int rgb)
        {
            button.Text = $"#{rgb:X6}";
            button.BackColor = Color.FromArgb(255, Color.FromArgb(rgb));
            button.FlatAppearance.MouseOverBackColor = ControlPaint.Light(button.BackColor);
            button.ForeColor = button.BackColor.GetBrightness() > .55f ? Color.Black : Color.White;
        }
        Swatch(tint, path.Color); Swatch(border, path.Border);
        int found = path.Texture == null ? -1 : Array.FindIndex(pictures, p => p.S("name") == path.Texture.Name);
        images.SelectedIndex = path.Texture == null ? 0 : found + 2;
        textureInfo.Text = path.Texture?.Name ?? "Cor sem imagem";
        if (ReferenceEquals(thumbnail, path.Texture)) return;
        thumbnail = path.Texture;
        var old = icon.Image;
        icon.Image = null;
        old?.Dispose();
        if (thumbnail == null) return;
        using var source = TextureDecoder.Decode(thumbnail.Png);
        var image = new Bitmap(icon.Width, icon.Height);
        using (var g = Graphics.FromImage(image)) FillImage(g, source, new(0, 0, image.Width, image.Height));
        icon.Image = image;
    }
}
