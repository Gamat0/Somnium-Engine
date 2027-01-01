// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed partial class ComponentPalette : Form
    {
        sealed record Entry(string Caption, string Icon, string Note, ComponentOption? Item);
        const int RowsTop = 105, RowHeight = 32, Footer = 39;
        readonly string[] tabs = ["Categorias", "Favoritos", "Recentes"];
        readonly string[] tabIcons = ["layers", "star", "history"];
        readonly string target, preferences;
        readonly List<ComponentOption> options;
        readonly List<string> recent = [];
        readonly HashSet<string> favorites = [];
        readonly List<Entry> visible = [];
        readonly DockSurface layout = new() { Dock = DockStyle.Fill, AccessibleName = "Componentes disponíveis" };
        readonly TextBox filter = Input("", 150);
        int index, tab, offset;
        string group = "", notice = "";
        int PageHeight => ClientSize.Height - RowsTop - Footer;
        bool Home => group == "" && Query == "" && tab == 0;
        string Query => filter.Text.Trim();
        internal ComponentOption? Choice { get; private set; }

        public ComponentPalette(Studio owner, JsonObject entity)
        {
            int n = owner.SelectedObjects.Count();
            target = n > 1 ? $"{n} objetos" : entity.S("name");
            options = owner.AvailableComponents(entity);
            preferences = Path.Combine(owner.Documents, "Preferencias", "Componentes.json");
            ReadPreferences();
            Text = "Adicionar componente";
            BackColor = Chrome.Body;
            Font = Face(13);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            var point = Cursor.Position;
            if (!owner.Bounds.Contains(point)) point = owner.PointToScreen(new(owner.ClientSize.Width / 2, owner.ClientSize.Height / 2));
            Rectangle area = Screen.FromPoint(point).WorkingArea;
            ClientSize = new(Math.Clamp(area.Width - 16, 320, 404), Math.Clamp(area.Height - 16, 310, 503));
            Location = owner.Automated ? new Point(-16000, -16000) : new Point(
                Math.Clamp(point.X - Width / 2, area.Left, Math.Max(area.Left, area.Right - Width)),
                Math.Clamp(point.Y - 20, area.Top, Math.Max(area.Top, area.Bottom - Height)));
            Controls.Add(layout);
            layout.Render = Draw;
            layout.Report = owner.Failure;
            layout.Wheel = (delta, _) => ScrollList(offset + delta);
            filter.PlaceholderText = "Buscar por nome, categoria ou API…";
            filter.Name = "component-query";
            filter.AccessibleName = "Buscar componente";
            filter.BorderStyle = BorderStyle.None;
            filter.SetBounds(35, 44, Width - 74, 19);
            filter.ForeColor = Chrome.Light;
            filter.BackColor = Chrome.Field;
            layout.Controls.Add(filter);
            filter.TextChanged += (_, _) => Rebuild();
            Shown += (_, _) => filter.Focus();
            if (!owner.Automated) Deactivate += (_, _) => { if (Visible) Close(); };
            Rebuild();
        }

        void ReadPreferences()
        {
            try
            {
                var f = new FileInfo(preferences);
                if (!f.Exists || f.Length > 524288 || f.Attributes.HasFlag(FileAttributes.ReparsePoint)) return;
                var data = Read(preferences);
                foreach (var id in data.A("favorites").Take(128)) if (id != null) favorites.Add(id.ToString());
                foreach (var id in data.A("recent").Take(16)) if (id != null) recent.Add(id.ToString());
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or JsonException or InvalidCastException)
            { Debug.WriteLine(e.Message); }
        }
        void SavePreferences()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(preferences)!);
                string temp = preferences + "." + Id() + ".tmp";
                try
                {
                    File.WriteAllText(temp, JsonSerializer.Serialize(new { favorites = favorites.Order(), recent }));
                    File.Move(temp, preferences, true);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            { notice = "Não foi possível salvar as preferências."; Debug.WriteLine(e.Message); }
        }
        void ScrollList(int value)
        {
            offset = Math.Clamp(value, 0, Math.Max(0, visible.Count * RowHeight - PageHeight));
            layout.Invalidate();
        }
        void SelectRow(int value)
        {
            index = Math.Clamp(value, 0, Math.Max(0, visible.Count - 1));
            int target = index * RowHeight;
            ScrollList(target < offset ? target : Math.Max(offset, target + RowHeight - PageHeight));
        }
        static string GroupIcon(string group) => group switch
        {
            "C#" => "script",
            "Área de transferência" => "duplicate",
            "Animação" => "animation",
            "Áudio" => "sound",
            "Efeitos" => "particles",
            "Cenário" => "grid",
            "Navegação" => "target",
            "Renderização" => "camera",
            "Lógica" => "link",
            "Interface" => "ui",
            _ => "collider"
        };
        void Rebuild()
        {
            visible.Clear(); offset = index = 0;
            string q = Query;
            if (Home)
            {
                foreach (var category in options.GroupBy(x => x.Group).OrderBy(g => g.Key == "Área de transferência" ? 0 : 1)
                    .ThenBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase))
                    visible.Add(new(category.Key == "C#" ? "Scripts C#" : category.Key,
                        category.All(item => item.Icon == "script") ? "script" : GroupIcon(category.Key),
                        category.Count().ToString(), null));
            }
            else
            {
                IEnumerable<ComponentOption> source = options;
                if (tab == 1) source = source.Where(x => favorites.Contains(x.Id));
                if (tab == 2) source = source.Where(x => recent.Contains(x.Id));
                if (q != "") source = source.Where(item => item.Matches(q));
                else if (group != "") source = source.Where(item => item.Group == group);
                source = tab == 2 ? source.OrderBy(x => recent.IndexOf(x.Id)) :
                    source.OrderBy(x => x.Block != null).ThenBy(x => q != "" && (SearchMatch(x.Title, q) || SearchMatch(x.Alias, q)) ? 0 : 1)
                    .ThenBy(x => x.Order).ThenBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase);
                foreach (var item in source) visible.Add(new(item.Title, item.Icon, item.Alias, item));
            }
            layout.Invalidate();
        }
        void Tab(int value)
        {
            tab = value; group = ""; filter.Clear(); Rebuild(); filter.Focus();
        }
        void Back()
        {
            string previous = group;
            if (Query.Length != 0) filter.Clear();
            else if (group.Length != 0 || tab != 0)
            {
                Tab(0);
                SelectRow(visible.FindIndex(entry => entry.Caption == (previous == "C#" ? "Scripts C#" : previous)));
            }
            filter.Focus();
        }
        void Open(int row)
        {
            if (row < 0 || row >= visible.Count) return;
            SelectRow(row);
            var entry = visible[row];
            if (entry.Item is not ComponentOption item)
            {
                group = entry.Caption == "Scripts C#" ? "C#" : entry.Caption;
                Rebuild(); filter.Focus(); return;
            }
            if (item.Block != null) { filter.Focus(); return; }
            Choice = item;
            if (item.AllowsFavorite)
            {
                recent.Remove(item.Id); recent.Insert(0, item.Id);
                if (recent.Count > 16) recent.RemoveRange(16, recent.Count - 16);
                SavePreferences();
            }
            Close();
        }
        void Favorite(int row)
        {
            if (row < 0 || row >= visible.Count || visible[row].Item is not { AllowsFavorite: true } item) return;
            notice = "";
            if (!favorites.Remove(item.Id))
            {
                if (favorites.Count >= 128) { notice = "O limite é de 128 favoritos."; layout.Invalidate(); return; }
                favorites.Add(item.Id);
            }
            SavePreferences();
            if (tab == 1) Rebuild();
            SelectRow(row); filter.Focus();
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keys)
        {
            switch (keys)
            {
                case Keys.Control | Keys.D: Favorite(index); break;
                case Keys.Control | Keys.D1: Tab(0); break;
                case Keys.Control | Keys.D2: Tab(1); break;
                case Keys.Control | Keys.D3: Tab(2); break;
                case Keys.Control | Keys.F: filter.Focus(); filter.SelectAll(); break;
                case Keys.Up: SelectRow(index - 1); break;
                case Keys.Down: SelectRow(index + 1); break;
                case Keys.PageUp: SelectRow(index - PageHeight / RowHeight); break;
                case Keys.PageDown: SelectRow(index + PageHeight / RowHeight); break;
                case Keys.Escape: Close(); break;
                case Keys.Enter: Open(index); break;
                case Keys.Right when Home: Open(index); break;
                case Keys.Back or Keys.Left when Query == "": Back(); break;
                case Keys.Alt | Keys.Left: Back(); break;
                default: return base.ProcessCmdKey(ref msg, keys);
            }
            return true;
        }

        void Draw(Sheet s)
        {
            s.Fill(s.Bounds, Chrome.Body);
            s.Fill(new(1, 1, s.W - 2, 32), Chrome.Head);
            s.Fill(new(1, 1, s.W - 2, 2), Chrome.Highlight);
            s.Icon("component", 11, 10, 16);
            s.Label("Adicionar componente", new(34, 3, 159, 29), Chrome.Light, 13, true);
            s.Label(target, new(194, 3, s.W - 235, 29), Chrome.Text, 12, false, 2);
            s.IconButton("close", new(s.W - 31, 5, 25, 25), "Fechar (Esc)", Close);
            s.Fill(new(10, 39, s.W - 20, 27), Chrome.Field, 3);
            s.Box(new(10, 39, s.W - 20, 27), filter.Focused ? Chrome.Highlight : Chrome.Line);
            s.Icon("search", 15, 45, 15);
            if (Query.Length != 0) s.IconButton("close", new(s.W - 35, 41, 22, 22), "Limpar busca", () => { filter.Clear(); filter.Focus(); });
            if (group == "" || Query != "")
            {
                for (int i = 0; i < tabs.Length; i++)
                {
                    int current = i, x = 10 + i * (s.W - 20) / 3;
                    var r = new Rectangle(x, 72, (s.W - 20) / 3, 28);
                    if (s.Hot(r) || i == tab) s.Fill(r, i == tab ? Chrome.Head : Chrome.Button, 2);
                    if (i == tab) s.Rule(r.Left, 99, r.Width, Chrome.Highlight);
                    s.Icon(tabIcons[i], x + 9, 79, 14, i == tab ? Chrome.Light : Chrome.Quiet);
                    s.Label(tabs[i], new(x + 28, 72, r.Width - 30, 28), i == tab ? Color.White : Chrome.Text, 12.5f, i == tab);
                    s.Area(r, tabs[i] + "  ·  Ctrl+" + (i + 1), () => Tab(current));
                }
            }
            else
            {
                var r = new Rectangle(9, 72, s.W - 18, 28);
                if (s.Hot(r)) s.Fill(r, Chrome.Button, 2);
                s.Icon("left", 12, 78, 16);
                s.Label(group == "C#" ? "Scripts C#" : group, new(36, 72, r.Width - 42, 28), Chrome.Light, 13, true);
                s.Area(r, "Voltar às categorias", Back);
            }
            s.Rule(1, 103, s.W - 2);
            var clip = s.G.Save();
            s.G.SetClip(new Rectangle(1, RowsTop, s.W - 2, PageHeight), CombineMode.Intersect);
            int end = s.W - (visible.Count * RowHeight > PageHeight ? 17 : 6);
            int start = offset / RowHeight;
            for (int i = start; i < visible.Count; i++)
            {
                int row = i, y = RowsTop + i * RowHeight - offset;
                if (y >= s.H - Footer) break;
                var entry = visible[i];
                var r = new Rectangle(5, y, end - 5, RowHeight);
                bool active = index == i, blocked = entry.Item?.Block != null;
                if (active || s.Hot(r)) s.Fill(r, active ? Chrome.Blue : Chrome.Button, 2);
                DrawComponentSymbol(s, entry.Icon, 13, y + 7, 18, blocked ? Chrome.Quiet : Chrome.Light);
                var ink = blocked ? Chrome.Quiet : active ? Color.White : Chrome.Light;
                int reserve = entry.Item == null ? 62 : entry.Note == "" ? 36 : Math.Min(185, (end - 40) / 2 + 30);
                s.Label(entry.Caption, new(41, y, end - reserve - 41, RowHeight), ink, 13, entry.Item == null);
                if (entry.Note != "")
                    s.Label(entry.Note, new(end - reserve, y, reserve - 33, RowHeight), active ? Chrome.Light : Chrome.Quiet, 12, false, 2);
                s.Area(r, entry.Item?.Block ?? entry.Item?.FullName ?? entry.Caption, () => Open(row));
                if (entry.Item == null) s.Icon("next", end - 22, y + 9, 15);
                else if (entry.Item.AllowsFavorite)
                {
                    bool on = favorites.Contains(entry.Item.Id);
                    s.IconButton("star", new(end - 27, y + 3, 25, 26), (on ? "Remover dos favoritos" : "Adicionar aos favoritos") + " · " + entry.Caption,
                        () => Favorite(row), color: on ? Hex("#FFCC62") : active ? Chrome.Light : Chrome.Dim);
                }
            }
            if (visible.Count == 0)
            {
                string empty = Query != "" ? "Nenhum componente encontrado." :
                    tab == 1 ? "Nenhum favorito disponível nesta seleção." : "Nenhum componente recente disponível.";
                s.Icon(tab == 1 ? "star" : "search", s.W / 2 - 12, RowsTop + 49, 24, Chrome.Quiet);
                s.Label(empty, new(8, RowsTop + 81, s.W - 16, 23), Chrome.Light, 13, true, 1);
                s.Label(tab == 1 ? "Use a estrela na lista de componentes." : "Escolha outra categoria ou altere a busca.",
                    new(8, RowsTop + 104, s.W - 16, 21), Chrome.Text, 12, false, 1);
            }
            s.G.Restore(clip);
            s.Scrollbar(new(s.W - 13, RowsTop, 11, PageHeight), visible.Count * RowHeight, offset, ScrollList);
            int bottom = s.H - Footer;
            s.Fill(new(1, bottom, s.W - 2, Footer - 1), Chrome.Field);
            var currentItem = visible.ElementAtOrDefault(index)?.Item;
            string hint = notice != "" ? notice : currentItem?.Block ?? (Home ?
                "↑ ↓   Escolher       →   Abrir categoria       Esc   Fechar" : "Enter   Adicionar       Ctrl+D   Favorito       Esc   Fechar");
            s.Label(hint, new(10, bottom, s.W - 20, Footer), currentItem?.Block != null || notice != "" ? Warn : Chrome.Text, 12, false, 1);
            s.Box(s.Bounds, Chrome.Black);
        }
    }
}
