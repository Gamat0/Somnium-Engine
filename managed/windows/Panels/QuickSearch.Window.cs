// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed partial class SearchWindow : Form
    {
        static readonly string[] labels = ["Tudo", "Hierarquia", "Projeto", "Comandos", "Componentes", "Recentes"];
        static readonly string[] icons = ["search", "hierarchy", "folder", "settings", "component", "history"];
        const int TopY = 99, Row = 29, Foot = 27;
        readonly Studio app;
        readonly string? reference;
        readonly SceneUsageTarget? usage;
        bool Scoped => reference != null || usage != null;
        internal bool SelectMatches { get; private set; }
        void SelectAllMatches()
        {
            if (usage == null || results.Count == 0) return;
            SelectMatches = true; DialogResult = DialogResult.OK;
        }
        readonly List<SearchEntry> catalog;
        readonly int[] counts = new int[labels.Length];
        internal readonly DockSurface panel = new() { Dock = DockStyle.Fill, AccessibleName = "Resultados da busca" };
        internal readonly TextBox query = Input("", 180);
        internal List<SearchEntry> results = [];
        internal int index;
        int offset;
        int Page => ClientSize.Height - TopY - Foot;
        SearchGroup tab;
        SearchGroup Scope => SearchPrefix(query.Text).Group ?? tab;
        SearchEntry? Current => results.Count == 0 ? null : results[index];
        internal SearchEntry? Choice { get; private set; }
        internal bool Reveal { get; private set; }
        public SearchWindow(Studio studio, List<SearchEntry>? options = null, string? current = null, string title = "Busca rápida", SceneUsageTarget? usage = null)
        {
            app = studio;
            catalog = options ?? studio.SearchIndex();
            reference = current; this.usage = usage;
            Text = title;
            BackColor = Chrome.Toolbar;
            Font = Face(13);
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            var area = Screen.FromControl(studio).WorkingArea;
            ClientSize = new(Math.Clamp(Math.Min(area.Width - 20, studio.ClientSize.Width - 48), 536, 866),
                Math.Clamp(Math.Min(area.Height - 20, studio.ClientSize.Height - 60), 342, 516));
            var center = studio.PointToScreen(new((studio.ClientSize.Width - Width) / 2, (studio.ClientSize.Height - Height) / 3));
            Location = studio.Automated ? new(-16000, -16000) : new(
                Math.Clamp(center.X, area.Left, Math.Max(area.Left, area.Right - Width)),
                Math.Clamp(center.Y, area.Top, Math.Max(area.Top, area.Bottom - Height)));
            Controls.Add(panel);
            panel.Render = Draw;
            panel.Report = app.Failure;
            panel.Wheel = (delta, _) => ScrollList(offset + delta);
            query.BorderStyle = BorderStyle.None;
            query.ForeColor = Chrome.Light;
            query.BackColor = Chrome.Field;
            query.Font = Face(14);
            query.MaxLength = 512;
            query.Name = "quick-query";
            query.AccessibleName = usage != null ? "Filtrar referências" : current != null ? "Filtrar opções" : "Buscar em toda a Somnium";
            query.PlaceholderText = usage != null ? "Filtrar por objeto, caminho ou vínculo…" : current == null ? "Buscar por nome, caminho, tipo ou comando…" : "Buscar por nome, caminho ou tipo…";
            query.SetBounds(36, 40, Width - 74, 18);
            panel.Controls.Add(query);
            query.TextChanged += (_, _) => Rebuild();
            query.GotFocus += (_, _) => panel.Invalidate();
            query.LostFocus += (_, _) => panel.Invalidate();
            Shown += (_, _) => query.Focus();
            app.modelThumbnailReady += RefreshModel;
            Rebuild();
            if (current != null) SelectRow(results.FindIndex(e => e.Id == current));
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) app.modelThumbnailReady -= RefreshModel;
            base.Dispose(disposing);
        }
        void RefreshModel()
        {
            if (!IsDisposed && Current?.File?.Kind == "models") panel.Invalidate();
        }
        void Rebuild()
        {
            results = app.QuerySearch(catalog, query.Text, tab, counts);
            SelectRow(0);
        }
        void ScrollList(int y)
        {
            offset = Math.Clamp(y, 0, Math.Max(0, results.Count * Row - Page));
            panel.Invalidate();
        }
        void SelectRow(int row)
        {
            index = Math.Clamp(row, 0, Math.Max(0, results.Count - 1));
            int y = index * Row;
            ScrollList(y < offset ? y : Math.Max(offset, y + Row - Page));
            panel.AccessibleDescription = Current == null ? "Nenhum resultado" :
                $"{index + 1} de {results.Count}, {Current.Name}, {Current.Type}, {Current.Path}";
        }
        void ChangeTab(int target)
        {
            tab = (SearchGroup)target;
            var (source, term) = SearchPrefix(query.Text);
            if (source != null) { query.Text = term; query.SelectionStart = term.Length; }
            else Rebuild();
            query.Focus();
        }
        void Clear()
        {
            query.Clear(); query.Focus();
        }
        void Open(int at, bool reveal = false)
        {
            if ((uint)at >= (uint)results.Count || reveal && results[at].Reveal == null) return;
            Choice = results[at]; Reveal = reveal;
            DialogResult = DialogResult.OK;
        }
        internal bool Navigate(Keys key)
        {
            if (Scoped && (key & Keys.KeyCode) == Keys.Tab) { query.Focus(); return true; }
            switch (key)
            {
                case Keys.Up: SelectRow(index - 1); break;
                case Keys.Down: SelectRow(index + 1); break;
                case Keys.PageDown: SelectRow(index + Page / Row); break;
                case Keys.PageUp: SelectRow(index - Page / Row); break;
                case Keys.Control | Keys.Home: SelectRow(0); break;
                case Keys.Control | Keys.End: SelectRow(results.Count - 1); break;
                case Keys.Control | Keys.F: query.Focus(); query.SelectAll(); break;
                case Keys.Tab: case Keys.Control | Keys.Tab: ChangeTab(((int)Scope + 1) % labels.Length); break;
                case Keys.Shift | Keys.Tab: case Keys.Control | Keys.Shift | Keys.Tab:
                    ChangeTab(((int)Scope + labels.Length - 1) % labels.Length); break;
                case Keys.Shift | Keys.Enter when usage != null: SelectAllMatches(); break;
                case Keys.Enter: Open(index); break;
                case Keys.Control | Keys.Enter: Open(index, true); break;
                case Keys.Escape: DialogResult = DialogResult.Cancel; break;
                default:
                    if (Scoped || (key & Keys.Modifiers) != Keys.Control || (key & Keys.KeyCode) is < Keys.D1 or > Keys.D6) return false;
                    ChangeTab((int)(key & Keys.KeyCode) - (int)Keys.D1); break;
            }
            return true;
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData) => Navigate(keyData) || base.ProcessCmdKey(ref msg, keyData);
        void Draw(Sheet s)
        {
            s.Fill(s.Bounds, Chrome.Body);
            s.Fill(new(1, 1, s.W - 2, 27), Chrome.Head);
            s.Rule(1, 1, s.W - 2, Chrome.Highlight);
            s.Icon("search", 10, 7, 15);
            s.Label(Text, new(32, 2, s.W / 2, 25), Chrome.Light, 13, true);
            s.Label(app.project.S("name"), new(s.W / 2 + 33, 2, s.W / 2 - 74, 25), Chrome.Text, 12, false, 2);
            s.Area(new(1, 1, s.W - 34, 27), "Mover janela", null, slide: (a, b, _) => {
                if (!app.Automated) Location = new(Left + b.X - a.X, Top + b.Y - a.Y);
            });
            s.IconButton("close", new(s.W - 29, 3, 24, 22), "Fechar (Esc)", () => DialogResult = DialogResult.Cancel);
            s.Fill(new(1, 28, s.W - 2, 41), Chrome.Toolbar);
            var field = new Rectangle(9, 34, s.W - 18, 29);
            s.Fill(field, Chrome.Field, 3);
            s.Box(field, query.Focused ? Chrome.Active : Chrome.Border);
            s.Area(field, "Buscar", () => query.Focus());
            s.Icon("search", 15, 41, 16, Chrome.Text);
            if (query.Text != "") s.IconButton("close", new(s.W - 35, 37, 23, 23), "Limpar busca", Clear);

            s.Fill(new(1, 69, s.W - 2, 29), Chrome.Black);
            int active = (int)Scope;
            if (usage != null)
            {
                s.Icon(usage.Icon, 11, 76, 15);
                var label = new Rectangle(34, 69, s.W - 215, 28);
                string group = usage.Kind == "entities" ? "Objeto" : FolderName(usage.Kind);
                s.Label(group + "   /   " + usage.Name, label, Chrome.Light);
                s.Area(label, usage.Name, null);
                s.Button($"Selecionar todos ({results.Count})", new(s.W - 173, 73, 164, 21),
                    "Selecionar todos os resultados   Shift+Enter", results.Count > 0 ? SelectAllMatches : null, symbol: "hierarchy");
            }
            else if (reference != null)
            {
                var previous = catalog.FirstOrDefault(item => item.Id == reference);
                s.Icon(previous?.Icon ?? "inspect", 11, 76, 15);
                s.Label("Atual   /   " + (previous?.Name ?? "Sem referência"), new(34, 69, s.W - 184, 28), Chrome.Text);
                if (previous != null) s.Button("Voltar ao atual", new(s.W - 139, 73, 129, 20), "Revelar referência atual",
                    () => { Clear(); SelectRow(results.IndexOf(previous)); }, symbol: "target");
            }
            else for (int i = 0; i < labels.Length; i++)
            {
                int id = i, x = 1 + (s.W - 2) * i / labels.Length, right = 1 + (s.W - 2) * (i + 1) / labels.Length;
                Rectangle rect = new(x, 69, right - x, 29);
                bool chosen = i == active;
                if (chosen || s.Hot(rect)) s.Fill(rect, chosen ? Chrome.Head : Chrome.Row);
                var ink = chosen ? Color.White : Chrome.Text;
                int leading = rect.Width >= 126 ? 27 : 4;
                if (leading > 4) s.Icon(icons[i], x + 7, 76, 15, ink);
                s.Label(labels[i], new(x + leading, 69, rect.Width - leading - 3, 28), ink, 12.5f, false, leading == 4 ? 1 : 0);
                if (chosen) s.Fill(new(x + 1, 96, rect.Width - 2, 2), Chrome.Active);
                s.Area(rect, $"{labels[i]} ({counts[i]})   Ctrl+{i+1}", () => ChangeTab(id));
            }
            s.Rule(1, TopY - 1, s.W - 2);
            int side = s.W - Math.Clamp(s.W / 3, 211, 267);
            DrawList(s, side);
            DrawDetails(s, side);
            s.Fill(new(1, s.H - Foot, s.W - 2, Foot - 1), Chrome.Field);
            s.Rule(1, s.H - Foot, s.W - 2);
            s.Label(results.Count == 1 ? "1 resultado" : $"{results.Count} resultados", new(11, s.H - Foot, 121, Foot), Chrome.Text, 12);
            string hints = usage != null ? (s.W < 675 ? "Enter   Enquadrar     Shift+Enter   Selecionar todos" :
                "Enter   Enquadrar        Ctrl+Enter   Localizar        Shift+Enter   Selecionar todos        Esc   Fechar") : reference != null ? "↑ ↓   Escolher        Enter   Confirmar        Esc   Cancelar" : s.W < 690 ? "Tab   Grupo       Enter   Abrir       Esc   Fechar" :
                "↑ ↓   Selecionar        Tab   Grupo        Enter   Abrir        Ctrl+Enter   Localizar        Esc   Fechar";
            s.Label(hints, new(132, s.H - Foot, s.W - 145, Foot), Chrome.Quiet, 12, false, 2);
            s.Box(s.Bounds, Chrome.Border);
        }
    }
}
