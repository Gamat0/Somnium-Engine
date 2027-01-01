// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed partial class SearchWindow
    {
        void DrawList(Sheet s, int edge)
        {
            int end = edge - (results.Count * Row > Page ? 12 : 0);
            var state = s.G.Save();
            s.G.SetClip(new Rectangle(1, TopY, end - 1, Page));
            for (int i = offset / Row; i < results.Count && i * Row < offset + Page; ++i)
            {
                int at = i, y = TopY + i * Row - offset;
                var item = results[i];
                Rectangle rect = new(1, y, end - 1, Row);
                bool on = index == i;
                s.Fill(rect, on ? Chrome.Blue : s.Hot(rect) ? Chrome.Selected : i % 2 == 0 ? Chrome.Body : Chrome.Row);
                if (on) s.Fill(new(1, y, 2, Row), Chrome.Active);
                if (item.File is { Kind: "materials" } mat) DrawBrowserMaterial(s, mat, 9, y + 5, 19);
                else DrawComponentSymbol(s, item.Icon, 10, y + 6, 17);
                int tail = Math.Clamp(end / 3, 112, 168);
                int titleWidth = end - 41 - tail;
                if (usage != null && item.Entity.S("parent") != "" && titleWidth > 242)
                {
                    int before = item.Path.LastIndexOf(" / ", StringComparison.Ordinal);
                    if (before > 0)
                    {
                        var branch = item.Path[..before];
                        int pivot = branch.LastIndexOf(" / ", StringComparison.Ordinal);
                        if (pivot >= 0) branch = branch[(pivot + 3)..];
                        int nameWidth = Math.Min(titleWidth * 2 / 3, TextRenderer.MeasureText(item.Name, Face(13)).Width + 8);
                        s.Label(" /  " + branch, new(35 + nameWidth, y, titleWidth - nameWidth, Row),
                            on ? Chrome.Text : Chrome.Quiet, 12);
                        titleWidth = nameWidth;
                    }
                }
                s.Label(item.Name, new(35, y, titleWidth, Row), on ? Color.White : Chrome.Light, 13);
                var label = item.Shortcut != "" ? item.Shortcut : item.Type;
                if (item.Entity != null && usage == null)
                {
                    var breadcrumb = item.Path.LastIndexOf(" / ", StringComparison.Ordinal);
                    if (breadcrumb > 0)
                    {
                        label = item.Path[..breadcrumb];
                        int parent = label.LastIndexOf(" / ", StringComparison.Ordinal);
                        if (parent > 0) label = label[(parent + 3)..];
                    }
                }
                s.Label(label, new(end - tail, y, tail - 10, Row), on ? Chrome.Light : Chrome.Quiet, 12, false, 2);
                s.Area(rect, usage == null ? item.Path : item.Path + "   ·   " + item.Type, () => { SelectRow(at); query.Focus(); }, twice: () => Open(at));
            }
            if (results.Count == 0)
            {
                string empty = usage != null && catalog.Count == 0 ? "Nenhum objeto usa este item" : Scope switch
                {
                    SearchGroup.Recent when app.recentSearch.Count == 0 => "Nenhum item recente neste projeto",
                    SearchGroup.Components when app.ActiveEntity == null => "Selecione um objeto na Hierarquia",
                    _ => "Nenhum resultado"
                };
                int y = TopY + Page / 2;
                s.Icon("search", end / 2 - 14, y - 52, 28, Chrome.Quiet);
                s.Label(empty, new(6, y - 16, end - 12, 26), Chrome.Light, 13, true, 1);
                if (usage == null || query.Text != "") s.Button("Mostrar tudo", new((end - 125) / 2, y + 21, 125, 24), "Limpar filtros", () => { Clear(); ChangeTab(0); });
            }
            s.G.Restore(state);
            s.Scrollbar(new(edge - 12, TopY, 12, Page), results.Count * Row, offset, ScrollList);
        }

        void DrawProperties(Sheet s, SearchEntry item, int x, int y, int width, int bottom)
        {
            void Pair(string caption, string value)
            {
                if (value.Length == 0 || y + 23 > bottom) return;
                s.Rule(x, y, width, Chrome.Head);
                int lead = Math.Min(93, width * 2 / 5);
                s.Label(caption, new(x + 3, y, lead, 23), Chrome.Quiet, 12);
                s.Label(value, new(x + lead + 6, y, width - lead - 10, 23), Chrome.Light, 12, false, 2);
                s.Area(new(x, y, width, 23), caption + "   " + value, null);
                y += 23;
            }
            if (item.Entity is { } obj)
            {
                Pair("Camada", app.LayerName(LayerIndex(obj)));
                Pair("Tag", obj.S("tag") == "" ? "Sem tag" : obj.S("tag"));
                Pair("Estado", obj.B("active", true) ? "Ativo" : "Inativo");
                if (obj.B("locked")) Pair("Edição", "Bloqueada");
            }
            else if (item.File is { } entry)
            {
                var file = entry.Data;
                switch (entry.Kind)
                {
                    case "materials":
                        Pair("Cor base", file.S("color", "#FFFFFF").ToUpperInvariant());
                        Pair("Iluminação", file.B("unlit") ? "Sem iluminação" : "Metálica (PBR)");
                        if (!file.B("unlit"))
                        {
                            Pair("Metálico", file.N("metalness").ToString("0.###"));
                            Pair("Suavidade", (1 - file.N("roughness", .75)).ToString("0.###"));
                        }
                        break;
                    case "scenes":
                        Pair("Modo", file.S("mode")); Pair("Objetos", file.A("entities").Count.ToString());
                        Pair("Cena ativa", file == app.scene ? "Sim" : "Não"); break;
                    case "scripts":
                        Pair("Linguagem", "C#");
                        Pair("Linhas", (1 + file.S("code").Count(c => c == '\n')).ToString()); break;
                    case "prefabs": Pair("Objetos", file.A("entities").Count.ToString()); break;
                    case "textures": case "audio": case "models":
                        Pair("Formato", Path.GetExtension(entry.Label).TrimStart('.').ToUpperInvariant());
                        if (file.N("width") > 0 && file.N("height") > 0)
                            Pair("Dimensões", $"{file.N("width")} × {file.N("height")}");
                        break;
                }
            }
            else if (item.Group == SearchGroup.Components)
            {
                int n = app.SelectedIds.Count;
                Pair("Seleção", n > 1 ? n + " objetos" : app.ActiveEntity.S("name"));
            }
            else Pair("Atalho", item.Shortcut);
        }
        void DrawDetails(Sheet s, int start)
        {
            int w = s.W - start - 2, x = start + 1, y = TopY, end = y + Page;
            s.Fill(new(x, y, w, Page), Chrome.Toolbar);
            s.Col(start, y, Page);
            s.Fill(new(x, y, w, 24), Chrome.Head);
            s.Label(Current?.Type ?? (usage != null ? "Vínculos" : reference != null ? "Seleção" : "Filtros disponíveis"), new(x + 10, y, w - 20, 24), Chrome.Light, 12.5f, true);
            if (Current is not { } item)
            {
                if (usage != null)
                {
                    string note = catalog.Count == 0 ? "Só entram os vínculos de objetos da cena atual. Scripts podem criar outros vínculos ao jogar." : "Tente outro nome ou remova o filtro para ver todos os objetos.";
                    TextRenderer.DrawText(s.G, note, Face(12), new Rectangle(x + 15, y + 46, w - 30, 94), Chrome.Text,
                        TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter);
                    return;
                }
                if (reference != null)
                {
                    s.Label("Altere a busca para ver itens compatíveis.", new(x + 10, y + 52, w - 20, 26), Chrome.Quiet, 12, false, 1);
                    s.Button("Limpar busca", new(x + 24, y + 91, w - 48, 24), "Limpar busca", Clear);
                    return;
                }
                (string prefix, string name)[] hints =
                [
                    ("h:", "Objetos da cena"), ("p:", "Recursos do projeto"), (">", "Comandos do editor"),
                    ("c:", "Adicionar componente"), ("t:", "Filtrar por tipo")
                ];
                int yy = y + 32;
                foreach (var (prefix, title) in hints)
                {
                    var r = new Rectangle(x, yy, w, 29);
                    if (s.Hot(r)) s.Fill(r, Chrome.Head);
                    s.Label(prefix, new(x + 15, yy, 29, 29), Chrome.Active, 13, true);
                    s.Label(title, new(x + 49, yy, w - 60, 29), Chrome.Light);
                    s.Area(r, title, () => { tab = SearchGroup.All; query.Text = prefix; query.SelectionStart = prefix.Length; query.Focus(); });
                    yy += 29;
                }
                return;
            }
            int size = Math.Clamp(Page - 199, 37, 96);
            int top = y + 34, mid = x + w / 2;
            if (item.File is { Kind: "materials" } material) DrawBrowserMaterial(s, material, mid - size / 2, top, size);
            else if (item.File is { Kind: "scripts" }) DrawBrowserScript(s, mid - size / 2, top, size);
            else
            {
                Bitmap? img = null;
                if (item.File is { Kind: "textures" } texture) img = app.Thumb(texture.Data);
                if (item.File is { Kind: "models" } model)
                {
                    app.visibleModelCells = 0;
                    img = app.ModelThumb(model);
                }
                if (img != null)
                {
                    float scale = size / (float)Math.Max(img.Width, img.Height);
                    int width = Math.Max(1, (int)(img.Width * scale)), height = Math.Max(1, (int)(img.Height * scale));
                    s.G.DrawImage(img, mid - width / 2, top + (size - height) / 2, width, height);
                }
                else
                {
                    int iconSize = Math.Min(size, 58);
                    DrawComponentSymbol(s, item.Icon, mid - iconSize / 2, top + (size - iconSize) / 2, iconSize);
                }
            }
            top += size + 3;
            s.Label(item.Name, new(x + 6, top, w - 12, 23), Chrome.Light, 13.5f, true, 1);
            s.Area(new(x + 4, top, w - 8, 23), item.Name, null);
            int infoEnd = end - (item.Reveal != null ? 77 : 45);
            var box = new Rectangle(x + 13, top + 26, w - 26, Math.Max(18, Math.Min(52, infoEnd - top - 30)));
            TextRenderer.DrawText(s.G, item.Path, Face(12), box, Chrome.Text, TextFormatFlags.HorizontalCenter |
                TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            s.Area(box, item.Path, null);
            if (box.Bottom + 23 <= infoEnd) DrawProperties(s, item, x + 13, box.Bottom, w - 26, infoEnd);
            if (item.Reveal != null)
            {
                string action = item.Entity == null ? "Mostrar no Projeto" : "Mostrar na Hierarquia";
                s.Button(action, new(x + 13, end - 67, w - 26, 24), action + "   Ctrl+Enter", () => Open(index, true), symbol: "target");
            }
            s.Button(item.Verb, new(x + 13, end - 36, w - 26, 25), item.Verb + "   Enter", () => Open(index), on: true);
        }
    }
}
