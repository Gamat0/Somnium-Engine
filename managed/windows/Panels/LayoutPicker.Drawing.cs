// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed partial class LayoutPicker
    {
        void Draw(Sheet s)
        {
            bool browse = editing == Operation.Browse;
            s.Fill(s.Bounds, Chrome.Body);
            s.Fill(new(1, 1, s.W - 2, 31), Chrome.Head);
            s.Rule(1, 1, s.W - 2, Chrome.Active);
            s.Icon("layout", 10, 8, 17);
            s.Label(Text, new(34, 2, 180, 29), Chrome.Light, 13, true);
            s.IconButton("close", new(s.W - 29, 4, 24, 23), "Fechar", () => DialogResult = DialogResult.Cancel);
            s.Fill(new(1, 32, s.W - 2, Header - 32), Chrome.Toolbar);
            s.Label("Layouts disponíveis", new(11, 32, 170, 30), Chrome.Quiet, 12);
            s.Button("Salvar atual…", new(Divider - 121, 36, 113, 22), "Salvar um novo layout   Ctrl+N",
                browse && store != null ? () => Edit(Operation.Create) : null, symbol: "plus");
            s.Label(Custom ? "Meu layout" : "Layout de fábrica", new(Divider + 14, 32, s.W - Divider - 28, 30), Chrome.Quiet, 12);
            s.Rule(1, Header - 1, s.W - 2); s.Col(Divider, 32, s.H - Footer - 32);
            var clip = s.G.Save(); int w = Divider - (items.Count * Row > Page ? 12 : 0);
            s.G.SetClip(new Rectangle(1, Header, w - 1, Page));
            for (int i = offset / Row; i < items.Count && i * Row - offset < Page; ++i)
            {
                int at = i, y = Header + i * Row - offset;
                var item = items[i];
                var r = new Rectangle(1, y, w - 1, Row);
                s.Fill(r, i == index ? Chrome.Blue : browse && s.Hot(r) ? Chrome.Selected : i % 2 == 0 ? Chrome.Body : Chrome.Row);
                if (i == LayoutNames.Length) s.Rule(1, y, w - 1, Chrome.Border);
                if (i == index) s.Fill(new(1, y, 2, Row), Chrome.Active);
                string icon = i >= LayoutNames.Length ? "save" : i switch
                {
                    4 => "history", 5 => "material", 6 => "expand", _ => "layout"
                };
                s.Icon(icon, 10, y + 8, 15);
                s.Label(item.Name, new(34, y, w - 62, Row), i == index ? Color.White : Chrome.Light, 12.5f);
                if (store?.Current.Startup == item.Id) s.Icon("star", w - 24, y + 8, 15, Hex("#FFCC62"));
                if (browse) s.Area(r, item.Name, () => SelectRow(at), twice: () => { SelectRow(at); Apply(); });
            }
            s.G.Restore(clip);
            if (browse) s.Scrollbar(new(Divider - 12, Header, 12, Page), items.Count * Row, offset, ScrollList);
            int x = Divider + 14, width = s.W - x - 14, foot = s.H - Footer;
            s.Label(Current.Name, new(x, Header + 2, width, 32), Chrome.Light, 14, true);
            var preview = new Rectangle(x, Header + 36, width, Math.Min(166, Page - 147));
            DrawDiagram(s, preview);
            int info = preview.Bottom + 3;
            string caption = (int)Current.Data.N("split") switch { 1 => "Em colunas", 2 => "Em linhas", _ => "Vista única" };
            if (Custom) caption += "   ·   " + ReadGameFormatLayout(Current.Data).Name;
            s.Label(caption, new(x, info, width, 22), Chrome.Text, 12, false, 1);
            bool start = Current.Id == store?.Current.Startup;
            var set = new Rectangle(x, foot - 76, width, 26);
            if (s.Hot(set) && browse && store != null) s.Fill(set, Chrome.Head, 2);
            s.Icon("star", x + 7, set.Y + 5, 16, start ? Hex("#FFCC62") : Chrome.Quiet);
            s.Label(start ? "Layout inicial do editor" : "Usar ao iniciar o editor", new(x + 30, set.Y, width - 36, set.Height),
                start ? Color.White : Chrome.Text);
            s.Area(set, "Alternar layout inicial   Ctrl+D", browse && store != null ? ToggleStartup : null);
            if (Custom)
            {
                bool can = browse && store != null;
                s.Button("Atualizar", new(x, foot - 37, 88, 23), "Substituir pela disposição atual   Ctrl+U", can ? () => Edit(Operation.Replace) : null);
                s.Button("Renomear", new(x + 93, foot - 37, 94, 23), "Renomear   F2", can ? () => Edit(Operation.Rename) : null);
                s.Button("Remover", new(x + 192, foot - 37, width - 192, 23), "Remover   Del", can ? () => Edit(Operation.Delete) : null);
            }
            else s.Label("Para personalizar, salve uma cópia do layout atual.", new(x + 3, foot - 45, width - 6, 32), Chrome.Quiet, 11.8f, false, 1);
            DrawActions(s, foot);
            s.Box(s.Bounds, Chrome.Border);
        }

        void DrawDiagram(Sheet s, Rectangle box)
        {
            var data = Current.Data;
            // As miniaturas usam as mesmas proporções gravadas nos arquivos de layout.
            int Extent(string field, string ratio, double fallback, int length, double max)
            {
                if (!data.B(field, true)) return 0;
                double value = data.N(ratio, fallback);
                return (int)(length * Math.Clamp(double.IsFinite(value) ? value : fallback, .1, max));
            }
            void Pane(Rectangle r, string text, Color shade)
            {
                if (r.Width < 3 || r.Height < 5) return;
                s.Fill(Rectangle.Inflate(r, -1, -1), shade, 1);
                s.Rule(r.X + 2, r.Y + 2, r.Width - 4, Color.FromArgb(62, Color.White));
                if (r.Height >= 18) s.Label(text, r, Chrome.Light, 11.4f, false, 1);
            }
            s.Fill(box, Chrome.Border);
            var b = Rectangle.Inflate(box, -3, -3);
            int l = Extent("showHierarchy", "leftRatio", .144, b.Width, .25);
            int r = Extent("showInspector", "inspectorRatio", .211, b.Width, .33);
            int t = Extent("showLessons", "lessonRatio", .234, b.Width, .33);
            int h = Extent("showProject", "assetsRatio", .33, b.Height, .64);
            int split = (int)data.N("split");
            var main = new Rectangle(b.X + l, b.Y, b.Width - l - r - t, b.Height - h);
            var other = Rectangle.Empty;
            double f = data.N("viewRatio", .5);
            f = Math.Clamp(double.IsFinite(f) ? f : .5, .25, .75);
            if (split == 1)
            {
                main.Width = (int)(main.Width * f);
                other = new(main.Right, main.Top, b.Right - r - t - main.Right, main.Height);
            }
            if (split == 2)
            {
                main.Height = (int)(main.Height * f);
                other = new(main.Left, main.Bottom, main.Width, b.Bottom - h - main.Bottom);
            }
            Pane(new(b.X, b.Y, l, b.Height - h), "H", Chrome.Head);
            Pane(new(b.Right - t - r, b.Y, r, b.Height), "Insp.", Chrome.Button);
            Pane(new(b.Right - t, b.Y, t, b.Height), "Tut.", Chrome.Head);
            Pane(new(b.X, b.Bottom - h, b.Width - r - t, h), index == 4 ? "Profiler" : "Projeto", Chrome.Selected);
            bool gameFirst = data.B("previewGame", !Custom && app.previewGame);
            Pane(main, gameFirst ? "Jogo" : "Cena", Chrome.Blue);
            Pane(other, gameFirst ? "Cena" : "Jogo", Hex("#465969"));
        }

        void DrawActions(Sheet s, int foot)
        {
            s.Fill(new(1, foot, s.W - 2, Footer - 1), Chrome.Toolbar);
            s.Rule(1, foot, s.W - 2);
            int y = foot + 8;
            if (editing == Operation.Browse)
            {
                s.Button("Carregar arquivo…", new(9, y, 141, 25), "Carregar layout…", () => Choose(app.LoadLayout), symbol: "open");
                s.Button("Exportar atual…", new(155, y, 135, 25), "Salvar layout em arquivo…", () => Choose(app.SaveLayout), symbol: "save");
                s.Button("Painéis e janelas", new(295, y, 129, 25), "Painéis e janelas", () => Choose(app.WindowMenu));
                s.Button("Aplicar", new(s.W - 136, y, 126, 25), "Aplicar layout   Enter", Apply, true);
            }
            else
            {
                if (Naming)
                {
                    var rect = new Rectangle(9, y, s.W - 230, 26);
                    s.Fill(rect, Chrome.Field, 2); s.Box(rect, Chrome.Active);
                }
                else
                {
                    string question = editing == Operation.Delete ? "Remover do perfil" : "Substituir pela disposição atual";
                    s.Label(question + "   ·   " + Current.Name + "?", new(11, y, s.W - 232, 26), Chrome.Light);
                }
                s.Button("Cancelar", new(s.W - 214, y, 95, 25), "Cancelar", () => Edit(Operation.Browse));
                string label = editing switch { Operation.Replace => "Atualizar", Operation.Delete => "Remover", _ => "Salvar" };
                s.Button(label, new(s.W - 113, y, 103, 25), "Confirmar", Commit, true);
            }
            string hint = editing == Operation.Browse ? "↑ ↓   Selecionar        Enter   Aplicar        Ctrl+N   Salvar atual        Esc   Fechar" :
                "Enter   Confirmar        Esc   Cancelar";
            s.Label(notice == "" ? hint : notice, new(11, y + 27, s.W - 22, 29), notice == "" ? Chrome.Quiet : Chrome.Light, 12);
        }
    }
}
