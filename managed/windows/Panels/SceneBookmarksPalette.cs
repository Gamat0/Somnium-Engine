// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed partial class SceneBookmarkPalette : Form
    {
        const int ListTop = 75, Row = 32, Footer = 80;
        readonly Studio studio;
        readonly bool quickSave;
        readonly DockSurface panel = new() { Dock = DockStyle.Fill, AccessibleName = "Enquadramentos da cena" };
        readonly TextBox nameBox = SearchBox("Nome do enquadramento");
        BookmarkAction mode;
        string notice = "";
        int index, offset;
        int PageHeight => ClientSize.Height - ListTop - Footer;
        int Count => studio.SceneBookmarkCount;
        SceneBookmark? Current => studio.sceneBookmarks.ElementAtOrDefault(index);
        bool Browsing => mode == BookmarkAction.Browse;

        public SceneBookmarkPalette(Studio owner, bool save)
        {
            studio = owner; quickSave = save;
            Text = "Favoritos de câmera";
            Font = Face(13); BackColor = Chrome.Body;
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
            var center = owner.view.PointToScreen(new(owner.view.Width / 2, owner.view.Height / 2));
            var screen = Screen.FromPoint(center).WorkingArea;
            ClientSize = new(424, Math.Clamp(screen.Height - 20, 305, 411));
            Location = owner.Automated ? new(-16000, -16000) : new(
                Math.Clamp(center.X - Width / 2, screen.Left, Math.Max(screen.Left, screen.Right - Width)),
                Math.Clamp(center.Y - Height / 2, screen.Top, Math.Max(screen.Top, screen.Bottom - Height)));
            Controls.Add(panel);
            panel.Render = Draw; panel.Report = owner.Failure;
            panel.Wheel = (delta, _) => { if (Browsing) ScrollList(offset + delta); };
            nameBox.Visible = false; nameBox.MaxLength = BookmarkNameLimit;
            nameBox.SetBounds(15, ClientSize.Height - Footer + 9, 210, 18);
            panel.Controls.Add(nameBox);
            Shown += (_, _) =>
            {
                panel.Focus();
                if (quickSave) Begin(BookmarkAction.Save);
            };
        }

        void ScrollList(int value)
        {
            offset = Math.Clamp(value, 0, Math.Max(0, Count * Row - PageHeight));
            panel.Invalidate();
        }
        void SelectRow(int row)
        {
            index = Math.Clamp(row, 0, Math.Max(0, Count - 1));
            notice = "";
            int y = index * Row;
            ScrollList(y < offset ? y : Math.Max(offset, y + Row - PageHeight));
        }
        void Restore(int row)
        {
            if (!Browsing || row < 0 || row >= Count) return;
            SelectRow(row);
            notice = studio.RestoreSceneBookmark(index);
            if (notice == "") Close();
            else panel.Invalidate();
        }
        void Begin(BookmarkAction action)
        {
            if (!Browsing || studio.bookmarkError != "" || action != BookmarkAction.Save && Current == null) return;
            if (action == BookmarkAction.Save && Count >= BookmarkLimit)
            {
                notice = $"O limite é de {BookmarkLimit} favoritos por cena."; panel.Invalidate(); return;
            }
            if (studio.previewGame && action is BookmarkAction.Save or BookmarkAction.Update) studio.ViewTab(false);
            mode = action; notice = "";
            SelectRow(index);
            if (mode is BookmarkAction.Save or BookmarkAction.Rename)
            {
                int number = Count + 1;
                while (studio.sceneBookmarks.Any(m => m.Name.Equals("Vista " + number, StringComparison.OrdinalIgnoreCase))) number++;
                nameBox.Text = mode == BookmarkAction.Save ? "Vista " + number : Current!.Name;
                nameBox.Visible = true; nameBox.Focus(); nameBox.SelectAll();
            }
            panel.Invalidate();
        }
        void CancelEdit()
        {
            if (Browsing || quickSave && mode == BookmarkAction.Save) { Close(); return; }
            mode = BookmarkAction.Browse;
            nameBox.Visible = false; panel.Focus(); SelectRow(index);
        }
        void Confirm()
        {
            if (Browsing) { Restore(index); return; }
            notice = studio.ChangeSceneBookmark(mode, index, nameBox.Text);
            if (notice != "")
            {
                if (nameBox.Visible) nameBox.Focus();
                panel.Invalidate(); return;
            }
            if (mode == BookmarkAction.Save) index = Count - 1;
            if (quickSave && mode == BookmarkAction.Save) studio.Log("Enquadramento salvo   ·   " + Current!.Name);
            CancelEdit();
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { CancelEdit(); return true; }
            if (keyData == Keys.Enter) { Confirm(); return true; }
            if (!Browsing) return base.ProcessCmdKey(ref msg, keyData);
            switch (keyData)
            {
                case Keys.Control | Keys.N: Begin(BookmarkAction.Save); break;
                case Keys.Control | Keys.U: Begin(BookmarkAction.Update); break;
                case Keys.F2: Begin(BookmarkAction.Rename); break;
                case Keys.Delete: Begin(BookmarkAction.Remove); break;
                case Keys.Home: SelectRow(0); break;
                case Keys.End: SelectRow(Count - 1); break;
                case Keys.Up: SelectRow(index - 1); break;
                case Keys.Down: SelectRow(index + 1); break;
                case Keys.PageUp: SelectRow(index - PageHeight / Row); break;
                case Keys.PageDown: SelectRow(index + PageHeight / Row); break;
                case >= Keys.D1 and <= Keys.D9: Restore(keyData - Keys.D1); break;
                default: return base.ProcessCmdKey(ref msg, keyData);
            }
            return true;
        }

        void Draw(Sheet s)
        {
            s.Fill(s.Bounds, Chrome.Body);
            s.Fill(new(1, 1, s.W - 2, 33), Chrome.Head);
            s.Rule(1, 1, s.W - 2, Chrome.Active);
            s.Icon("star", 11, 10, 16, Hex("#FFCC62"));
            s.Label(Text, new(34, 2, 155, 31), Chrome.Light, 13, true);
            s.Label(studio.scene.S("name"), new(195, 2, s.W - 232, 31), Chrome.Text, 12, false, 2);
            s.IconButton("close", new(s.W - 31, 5, 25, 25), "Fechar favoritos", Close);
            s.Button("Salvar enquadramento", new(9, 41, 174, 26), "Salvar enquadramento   Ctrl + N",
                Browsing && studio.bookmarkError == "" ? () => Begin(BookmarkAction.Save) : null, symbol: "plus");
            s.Label(Count == 1 ? "1 favorito" : $"{Count} favoritos", new(188, 41, s.W - 200, 26), Chrome.Quiet, 12, false, 2);
            s.Rule(1, ListTop - 2, s.W - 2);
            if (Count == 0)
            {
                int y = ListTop + PageHeight / 2;
                s.Icon("camera", s.W / 2 - 13, y - 40, 26, Chrome.Quiet);
                s.Label(studio.bookmarkError == "" ? "Nenhum favorito nesta cena" : "Favoritos indisponíveis",
                    new(10, y - 7, s.W - 20, 21), Chrome.Light, 13, true, 1);
                if (studio.bookmarkError == "")
                    s.Label("Use Ctrl+N para guardar a vista atual.", new(10, y + 15, s.W - 20, 20), Chrome.Text, 12, false, 1);
            }
            else DrawList(s);
            DrawFooter(s);
            s.Box(s.Bounds, Chrome.Black);
        }

        void DrawList(Sheet s)
        {
            var clip = s.G.Save();
            s.G.SetClip(new Rectangle(1, ListTop, s.W - 2, PageHeight), CombineMode.Intersect);
            int end = s.W - (Count * Row > PageHeight ? 16 : 5);
            for (int i = offset / Row; i < Count; i++)
            {
                int row = i, y = ListTop + i * Row - offset;
                if (y >= s.H - Footer) break;
                var item = studio.sceneBookmarks[i];
                bool selected = i == index;
                var rect = new Rectangle(5, y, end - 5, Row - 1);
                if (selected || Browsing && s.Hot(rect)) s.Fill(rect, selected ? Chrome.Blue : Chrome.Button, 2);
                if (i < 9) s.Label((i + 1).ToString(), new(8, y, 22, Row), selected ? Chrome.Text : Chrome.Quiet, 12, false, 1);
                else s.Icon("camera", 12, y + 9, 14, Chrome.Quiet);
                s.Label(item.Name, new(35, y, end - 204, Row), Chrome.Light, 13, selected);
                s.Label(item.Caption(), new(end - 165, y, 128, Row), selected ? Chrome.Light : Chrome.Quiet, 12, false, 2);
                if (Browsing) s.Area(rect, item.Name, () => SelectRow(row), twice: () => Restore(row));
                s.IconButton("target", new(end - 31, y + 3, 26, 25), "Restaurar " + item.Name, Browsing ? () => Restore(row) : null);
            }
            s.G.Restore(clip);
            if (Browsing) s.Scrollbar(new(s.W - 13, ListTop, 11, PageHeight), Count * Row, offset, ScrollList);
        }

        void DrawFooter(Sheet s)
        {
            int y = s.H - Footer;
            s.Fill(new(1, y, s.W - 2, Footer - 1), Chrome.Field);
            s.Rule(1, y, s.W - 2);
            string status = studio.bookmarkError != "" ? studio.bookmarkError : notice;
            if (Browsing)
            {
                bool available = Current != null;
                s.Button("Atualizar", new(10, y + 9, 87, 25), "Atualizar com a vista atual   Ctrl + U", available ? () => Begin(BookmarkAction.Update) : null);
                s.Button("Renomear", new(102, y + 9, 88, 25), "Renomear   F2", available ? () => Begin(BookmarkAction.Rename) : null);
                s.Button("Remover", new(195, y + 9, 84, 25), "Remover   Del", available ? () => Begin(BookmarkAction.Remove) : null);
                s.Button("Restaurar", new(293, y + 9, 121, 25), "Restaurar   Enter", available ? () => Restore(index) : null, available, "target");
            }
            else
            {
                if (nameBox.Visible)
                {
                    s.Fill(new(10, y + 5, 221, 26), Chrome.Field);
                    s.Box(new(10, y + 5, 221, 26), Chrome.Active);
                }
                else s.Label(Current?.Name ?? "", new(12, y + 4, 220, 28), Chrome.Light, 13, true);
                string action = mode switch
                {
                    BookmarkAction.Remove => "Remover", BookmarkAction.Update => "Atualizar",
                    BookmarkAction.Rename => "Renomear", _ => "Salvar"
                };
                s.Button("Cancelar", new(237, y + 5, 80, 26), "Cancelar   Esc", CancelEdit);
                s.Button(action, new(323, y + 5, 91, 26), action + "   Enter", Confirm, true);
            }
            string hint = mode switch
            {
                BookmarkAction.Remove => "Remover este favorito do perfil local?",
                BookmarkAction.Update => "Substituir este favorito pela vista atual da Cena?",
                BookmarkAction.Save or BookmarkAction.Rename => "Digite um nome e pressione Enter para confirmar.",
                _ when Current is { } item => $"X  {item.X:0.##}     Y  {item.Y:0.##}     Z  {item.Z:0.##}     ·     Foco  {item.Depth:0.##} u",
                _ => "Os favoritos ficam no perfil local, separados por cena."
            };
            s.Label(status != "" ? status : hint, new(8, y + 36, s.W - 16, 21), status != "" ? Chrome.Error : Chrome.Text, 12, false, 1);
            s.Label(Browsing ? "↑ ↓   Escolher       1–9   Abrir       Enter   Restaurar       Esc   Fechar" : "Esc   Cancelar",
                new(8, y + 56, s.W - 16, 19), Chrome.Quiet, 11.5f, false, 1);
        }
    }
}
