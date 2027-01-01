// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    const int DebugFooterHeight = 26;
    int DebugViewportHeight => Math.Max(1, details.Height - DebugFooterHeight);
    int DebugContentTop => DebugTitleHeight + (debugTree.Partial ? 24 : 0);

    void PaintInspectorDebugHeader(Sheet s)
    {
        s.Fill(new(0, 24, s.W, 56), Chrome.Head);
        s.Label("{ }", new(6, 24, 21, 28), Chrome.Active, 13, true, 1);
        s.Label("Depuração", new(31, 24, 72, 28), Chrome.Light, 13, true);
        s.Label("Somente leitura", new(106, 24, s.W - 191, 28), Chrome.Text, 11.5f);
        s.Button("Normal", new(s.W - 80, 28, 74, 21), "Voltar ao modo Normal", ToggleInspectorDebug, symbol: "left");
        var box = new Rectangle(5, 55, s.W - 10, 22);
        bool filtering = inspectorFilter.TextLength > 0;
        s.Fill(box, inspectorFilter.Focused ? Chrome.Highlight : filtering ? Chrome.Active : Chrome.Line, 4);
        s.Fill(Rectangle.Inflate(box, -1, -1), Chrome.Field, 3);
        s.IconButton("search", new(6, 56, 20, 20), "Filtrar nome ou caminho   Ctrl + F", FocusInspectorFilter,
            color: filtering || inspectorFilter.Focused ? Chrome.Active : Chrome.Quiet);
        if (filtering)
        {
            var countBox = new Rectangle(s.W - 74, 56, 43, 20);
            s.Label(debugTree.Rows.Count + (debugTree.Partial ? "+" : ""), countBox, Chrome.Active, 12, true, 2);
            s.Area(countBox, "Campos encontrados", FocusInspectorFilter);
            s.IconButton("close", new(s.W - 26, 56, 20, 20), "Limpar busca de campos", () =>
            {
                inspectorFilter.Clear(); inspectorFilter.Focus();
            });
        }
        s.Rule(0, 79, s.W);
    }

    void PaintInspectorDebug(Sheet s)
    {
        int height = DebugViewportHeight, end = s.W - 11;
        int extent = DebugContentTop + debugTree.Rows.Count * DebugRowHeight + 6;
        inspectorContentHeight = extent;
        details.Clamp(extent, height);
        int offset = details.Offset;
        s.Fill(s.Bounds, Chrome.Body);
        var clip = s.G.Save();
        s.G.SetClip(new Rectangle(0, 0, s.W, height), CombineMode.Intersect);
        if (offset < DebugTitleHeight)
        {
            s.Fill(new(0, -offset, s.W, DebugTitleHeight), Chrome.Toolbar);
            s.Icon(debugIcon, 8, 6 - offset);
            s.Label(debugTitle, new(32, -offset, end - 56, DebugTitleHeight), Chrome.Light, 12.5f, true);
            s.Area(new(0, -offset, end - 22, DebugTitleHeight), debugTitle, null);
            s.IconButton("redo", new(end - 20, 4 - offset, 21, 21), "Atualizar valores da depuração", Inspect, color: Chrome.Text);
        }
        if (debugTree.Partial)
        {
            int y = DebugTitleHeight - offset;
            string note = debugTree.Query == "" ? "Exibição parcial. Recolha outros ramos." : "Busca parcial. Use o caminho completo com $.";
            s.Icon("info", 7, y + 5, 14, Warn);
            s.Label(note, new(26, y, end - 28, 24), Warn, 11.5f);
            s.Area(new(0, y, end, 24), note, null);
        }
        if (debugTree.Rows.Count == 0)
        {
            int y = DebugContentTop + 24;
            s.Label(debugTree.Query == "" ? "Nenhum campo neste item" : "Nenhum campo encontrado",
                new(6, y, end - 4, 24), Chrome.Light, 13, true, 1);
            if (debugTree.Query != "")
                s.Button("Limpar busca", new((s.W - 132) / 2, y + 32, 132, 24), "Limpar busca", inspectorFilter.Clear, symbol: "close");
        }
        int start = Math.Max(0, (offset - DebugContentTop) / DebugRowHeight);
        for (int i = start; i < debugTree.Rows.Count; i++)
        {
            int y = DebugContentTop + i * DebugRowHeight - offset;
            if (y >= height) break;
            PaintDebugRow(s, i, y, end);
        }
        s.G.Restore(clip);
        s.Scrollbar(new(s.W - 10, 0, 10, height), extent, offset, value => { details.Offset = value; details.Invalidate(); });
        s.Fill(new(0, height, s.W, DebugFooterHeight), Chrome.Field);
        s.Rule(0, height, s.W);
        if (debugIndex >= 0 && debugTree.Rows.ElementAtOrDefault(debugIndex) is { Pager: false } selectedField)
        {
            s.Label(DebugPathLabel(selectedField.Path, s.W - 65), new(8, height, s.W - 65, DebugFooterHeight), Chrome.Text, 12);
            s.Area(new(5, height, s.W - 61, DebugFooterHeight), selectedField.Path, null);
            s.IconButton("link", new(s.W - 52, height + 2, 23, 22), "Copiar caminho   Ctrl + Shift + C", () => CopyDebugField(selectedField, true));
            s.IconButton("duplicate", new(s.W - 27, height + 2, 23, 22), "Copiar valor JSON   Ctrl + C", () => CopyDebugField(selectedField, false));
        }
        else s.Label("Botão direito para copiar caminho ou valor", new(8, height, s.W - 14, DebugFooterHeight), Chrome.Quiet, 11.5f);
    }

    static string DebugPathLabel(string text, int width)
    {
        int chars = Math.Max(5, width / 7);
        return text.Length <= chars ? text : "…" + text[^(chars - 1)..];
    }

    void PaintDebugRow(Sheet s, int index, int y, int end)
    {
        var field = debugTree.Rows[index];
        var line = new Rectangle(0, y, end, DebugRowHeight);
        bool selectedRow = index == debugIndex, searchResult = debugTree.Query != "";
        bool branch = field.Container && field.Count > 0;
        int x = searchResult ? 5 : 4 + Math.Min(field.Depth * 12, Math.Max(12, end / 4));
        if (field.Pager)
        {
            int first = field.PageStart, last = Math.Min(field.Count, first + InspectorDebugTree.Page);
            s.Fill(line, Chrome.Toolbar);
            s.Label($"{first + 1} – {last} de {field.Count}", new(x + 6, y, end - x - 64, DebugRowHeight), Chrome.Text, 12);
            s.IconButton("left", new(end - 48, y + 1, 22, 21), "Página anterior de " + field.Path,
                first > 0 ? () => DebugPage(field, -1) : null);
            s.IconButton("next", new(end - 24, y + 1, 22, 21), "Próxima página de " + field.Path,
                last < field.Count ? () => DebugPage(field, 1) : null);
            return;
        }
        int split = searchResult ? end * 58 / 100 : Math.Min(end / 2, 280);
        if (selectedRow || s.Hot(line) || branch || index % 2 == 0)
            s.Fill(line, selectedRow ? Chrome.Blue : s.Hot(line) ? Chrome.Button : branch ? Chrome.Head : Chrome.Row);
        if (branch && !searchResult) s.Icon(debugTree.Open(field.Path) ? "drop" : "right", x, y + 4, 14);
        if (!searchResult) x += 17;
        int keyWidth = split - x - 4;
        string key = searchResult ? DebugPathLabel(field.Path, keyWidth) : field.Key;
        s.Label(key, new(x, y, keyWidth, DebugRowHeight), selectedRow || branch ? Chrome.Light : Chrome.Text, 12.5f, branch);
        s.Col(split, y + 3, DebugRowHeight - 6, selectedRow ? Chrome.Highlight : Chrome.Toolbar);
        Color ink = selectedRow ? Color.White : field.Kind switch
        {
            JsonValueKind.Number => Color.FromArgb(157, 210, 240),
            JsonValueKind.String => Color.FromArgb(231, 198, 154),
            JsonValueKind.True or JsonValueKind.False => Color.FromArgb(204, 183, 246),
            _ => Chrome.Quiet
        };
        string value = field.Preview;
        s.Label(value, new(split + 8, y, end - split - 10, DebugRowHeight), ink, 12.5f);
        s.Area(new(0, y, split, DebugRowHeight), field.Path, () => OpenDebugRow(field), context: () => DebugFieldMenu(field));
        s.Area(new(split, y, end - split, DebugRowHeight), field.Path + "   ·   " + value,
            () => SelectDebugRow(index), twice: () => CopyDebugField(field, false), context: () => DebugFieldMenu(field));
    }
}
