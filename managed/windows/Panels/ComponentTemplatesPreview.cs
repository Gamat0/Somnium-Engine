// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class ComponentTemplatesDialog
{
    const TextFormatFlags Wrapped = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix |
        TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping;
    const TextFormatFlags Inline = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix |
        TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping;
    const int LineHeight = 17;
    string preview = "";
    Color[] ink = [];
    int[] lines = [];

    static int Paragraph(Sheet s, string text, int x, int y, int width, Color tone, float px = 12.5f)
    {
        var font = Face(px);
        int height = TextRenderer.MeasureText(s.G, text, font, new Size(width, int.MaxValue), Wrapped).Height;
        if (y < s.H && y + height >= 0)
            TextRenderer.DrawText(s.G, text, font, new Rectangle(x, y, width, height), tone, Wrapped);
        return height;
    }

    void DrawHeading(Sheet s)
    {
        s.Fill(s.Bounds, Chrome.Field);
        s.Icon("script", 12, 11, 21);
        s.Label("Modelos de componente", new(43, 0, 233, s.H), Chrome.Light, 15, true);
        int x = filters.Width;
        s.Col(x, 10, s.H - 20, Chrome.Button);
        s.Label($"{filtered.Length} de {ComponentTemplates.All.Length} modelos",
            new(x + 15, 0, 156, s.H), Chrome.Text);
        string target = entity == null ? "Somente arquivo" : entity.S("name");
        int room = Math.Clamp(TextRenderer.MeasureText(s.G, target, Face(12.5f, true)).Width + 8, 52, s.W / 3);
        s.Label("Destino ao aplicar", new(s.W - room - 181, 0, 132, s.H), Chrome.Quiet, align: 2);
        s.Icon(entity == null ? "folder" : "cube", s.W - room - 39, 13, 16);
        s.Label(target, new(s.W - room - 15, 0, room, s.H), Chrome.Light, 12.5f, true);
    }

    void DrawList(Sheet s)
    {
        int extent = filtered.Length * Tile;
        list.Clamp(extent, s.H);
        if (extent == 0)
        {
            s.Label("Nenhum modelo encontrado", new(8, 18, s.W - 16, 24), Chrome.Light, align: 1);
            s.Button("Limpar filtros", new((s.W - 142) / 2, 52, 142, 26), "Exibir todos os modelos",
                () => { categories.SelectedIndex = 0; search.Clear(); });
            return;
        }
        int width = s.W - (extent > s.H ? 10 : 0);
        for (int i = 0; i < filtered.Length; i++)
        {
            int y = i * Tile - list.Offset;
            if (y + Tile <= 0 || y >= s.H) continue;
            var t = filtered[i];
            bool chosen = model == t;
            var bounds = new Rectangle(0, y, width, Tile);
            s.Fill(bounds, chosen ? Chrome.Blue : s.Hot(bounds) ? Chrome.Selected : Chrome.Body);
            s.Rule(0, y + Tile - 1, width, Chrome.Field);
            s.Icon(t.Icon, 12, y + 13, 20, chosen ? Color.White : Chrome.Light);
            s.Label(t.Title, new(43, y + 4, width - 50, 21), chosen ? Color.White : Chrome.Light, 13, true);
            s.Label(t.Hook, new(43, y + 24, width - 50, 18), chosen ? Chrome.Light : Chrome.Text, 12);
            s.Area(bounds, $"{t.Category} • {t.Class}.cs", () => Pick(t), () => { Pick(t); Open(); });
        }
        Scrollbar(s, list, extent);
    }

    void DrawOverview(Sheet s)
    {
        if (model == null) return;
        s.Icon(model.Icon, 15, 11, 20);
        s.Label(model.Title, new(44, 5, s.W - 190, 31), Chrome.Light, 17, true);
        s.Label(model.Category, new(s.W - 136, 5, 118, 31), Chrome.Text, 12.5f, align: 2);
        Paragraph(s, model.Description, 16, 36, s.W - 38, Chrome.Light, 13);
    }

    void DrawCodeTab(Sheet s)
    {
        s.Fill(s.Bounds, Chrome.Head);
        s.Icon("script", 11, 6, 17);
        string title = filename != "" ? filename : model != null ? names.Suggest(model) + ".cs" : "Código";
        s.Label(title, new(35, 0, s.W - 145, s.H), Chrome.Light, 12.5f, true);
        s.Label("Prévia", new(s.W - 102, 0, 89, s.H), Chrome.Text, align: 2);
    }

    void SetPreview(string source)
    {
        if (preview == source) return;
        preview = source;
        ink = Enumerable.Repeat(CSharpColors.Body, source.Length).ToArray();
        CSharpColors.Colorize(source, 0, source.Length,
            (start, count, color) => Array.Fill(ink, color, start, count));
        var starts = new List<int>();
        for (int p = 0; p < source.Length; p++)
            if (p == 0 || source[p - 1] == '\n') starts.Add(p);
        lines = starts.ToArray();
        code.AccessibleDescription = source;
        code.Invalidate();
    }

    void DrawCode(Sheet s)
    {
        s.Fill(s.Bounds, Chrome.Line);
        if (model == null) return;
        s.Fill(new(0, 0, 38, s.H), Chrome.Split);
        s.Col(38, 0, s.H, Chrome.Black);
        var font = Face(13, false, "Consolas");
        float advance = TextRenderer.MeasureText(s.G, new string('M', 80), font,
            new Size(int.MaxValue, int.MaxValue), Inline).Width / 80f;
        int max = Math.Max(12, (int)((s.W - 61) / advance));
        int y = 6 - code.Offset;

        // A quebra é só visual. Os números e a sintaxe continuam referenciando
        // o código original, inclusive quando o usuário escolhe nomes longos.
        for (int i = 0; i < lines.Length; i++)
        {
            int start = lines[i], end = (i + 1 < lines.Length ? lines[i + 1] : preview.Length) - 1;
            bool first = true;
            do
            {
                int indent = first ? 0 : 6;
                int last = Math.Min(start + max - indent, end);
                if (last < end)
                {
                    int split = preview.LastIndexOf(' ', last, last - start);
                    if (split > start + max / 3) last = split;
                }
                if (y < s.H && y + LineHeight >= 0)
                {
                    if (first) s.Label((i + 1).ToString(), new(0, y, 30, LineHeight), Chrome.Quiet, 12, align: 2);
                    int p = start;
                    while (p < last)
                    {
                        int q = p + 1;
                        while (q < last && ink[q] == ink[p]) q++;
                        int x = 49 + (int)Math.Round((p - start + indent) * advance);
                        TextRenderer.DrawText(s.G, preview[p..q], font, new Point(x, y + 1), ink[p], Inline);
                        p = q;
                    }
                }
                start = last;
                while (start < end && preview[start] == ' ') start++;
                y += LineHeight;
                first = false;
            } while (start < end);
        }
        codeExtent = y + 6 + code.Offset;
        Scrollbar(s, code, codeExtent);
    }

    void DrawGuide(Sheet s)
    {
        if (model == null) return;
        const int x = 14;
        int width = s.W - 36, y = -guide.Offset;
        void Section(string label, string icon)
        {
            s.Fill(new(0, y, s.W, Tab), Chrome.Head);
            s.Icon(icon, 11, y + 7, 15, Chrome.Light);
            s.Label(label, new(35, y, width - 20, Tab), Chrome.Light, 12.5f, true);
            s.Rule(0, y + Tab, s.W, Chrome.Split);
            y += Tab + 12;
        }
        Section("Requisitos", "settings");
        foreach (var requirement in model.Requirements)
        {
            s.Icon("right", x - 4, y + 1, 13, Chrome.Quiet);
            y += Paragraph(s, requirement, x + 13, y, width - 13, Chrome.Light) + 9;
        }
        if (model.Hint(project, entity) is string hint)
        {
            var warning = Hex("#EFCA87");
            s.Icon("info", x - 2, y, 15, warning);
            y += Paragraph(s, hint, x + 20, y, width - 20, warning) + 10;
        }
        Section("Campos no Inspetor", "component");
        foreach (var f in model.Fields)
        {
            int cap = Math.Min(width / 2, TextRenderer.MeasureText(s.G, f.Display, Face(12)).Width + 8);
            s.Label(f.Name, new(x, y, width - cap - 5, 20), Chrome.Light, 12.5f, true);
            var rect = new Rectangle(s.W - cap - 21, y, cap, 20);
            s.Fill(rect, Chrome.Field, 2);
            s.Label(f.Display, rect, CSharpColors.Body, 12, align: 1);
            string range = f.Range == "" ? "" : " • " + f.Range.Replace("f", "").Replace(", ", " a ");
            s.Area(new(0, y, s.W - 10, 20), f.Kind + " " + f.Name + " = " + f.Display + range, null);
            y += 22;
            y += Paragraph(s, f.Tip + range, x, y, width, Chrome.Text, 12) + 11;
        }
        Section("Teste rápido", "play");
        y += Paragraph(s, model.Exercise, x, y, width, Chrome.Light) + 16;
        guideExtent = y + guide.Offset;
        Scrollbar(s, guide, guideExtent);
    }

    static void Scrollbar(Sheet s, DockSurface target, int extent)
    {
        int before = target.Offset;
        target.Clamp(extent, s.H);
        if (before != target.Offset) target.Invalidate();
        s.Scrollbar(new(s.W - 10, 0, 10, s.H), extent, target.Offset,
            n => { target.Offset = n; target.Invalidate(); });
    }
}
