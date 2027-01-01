// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed partial class HierarchySetPalette : Form
    {
        const int TopBar = 64, Footer = 82;
        static readonly int[] Order = [1, 2, 3, 4, 5, 6, 7, 8, 9, 0];
        readonly Studio studio;
        readonly LocalSets sets;
        readonly DockSurface panel = new() { Dock = DockStyle.Fill, AccessibleName = "Conjuntos de seleção da cena" };
        readonly TextBox nameBox = SearchBox("Nome do conjunto");
        readonly int[] counts = new int[SetSlotCount];
        readonly string[] previews = new string[SetSlotCount];
        SetAction mode;
        int slot = 1;
        string notice = "";
        HierarchySet? Current => sets.Data.Slots[slot];
        bool Browsing => mode == SetAction.Browse;
        int Row => (ClientSize.Height - TopBar - Footer) / SetSlotCount;

        public HierarchySetPalette(Studio owner, LocalSets data)
        {
            studio = owner; sets = data;
            Text = "Conjuntos de seleção"; Font = Face(13); BackColor = Chrome.Body;
            FormBorderStyle = FormBorderStyle.None; AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
            var center = owner.PointToScreen(new(owner.ClientSize.Width / 2, owner.ClientSize.Height / 2));
            var screen = Screen.FromPoint(center).WorkingArea;
            int row = Math.Clamp((screen.Height - 20 - TopBar - Footer) / SetSlotCount, 20, 29);
            ClientSize = new(468, TopBar + row * SetSlotCount + Footer);
            Location = owner.Automated ? new(-16000, -16000) : new(
                Math.Clamp(center.X - Width / 2, screen.Left, Math.Max(screen.Left, screen.Right - Width)),
                Math.Clamp(center.Y - Height / 2, screen.Top, Math.Max(screen.Top, screen.Bottom - Height)));
            Controls.Add(panel);
            panel.Render = Draw; panel.Report = studio.Failure;
            nameBox.Visible = false; nameBox.MaxLength = SetNameLimit;
            nameBox.SetBounds(15, ClientSize.Height - Footer + 11, 238, 19);
            panel.Controls.Add(nameBox);
            foreach (int digit in Order) UpdateRow(digit);
            Shown += (_, _) => panel.Focus();
        }

        void UpdateRow(int digit)
        {
            var item = sets.Data.Slots[digit];
            var found = item?.Members.Where(studio.treeById.ContainsKey).ToArray() ?? [];
            counts[digit] = found.Length;
            previews[digit] = string.Join("   ·   ", found.Take(4).Select(id => studio.treeById[id].S("name"))) +
                (found.Length > 4 ? "   …" : "");
        }

        void Choose(int digit)
        {
            slot = digit; notice = ""; panel.Invalidate();
        }

        void Open(int digit)
        {
            Choose(digit);
            notice = studio.RestoreHierarchySet(sets, slot);
            if (notice == "") Close();
        }

        void Begin(SetAction action)
        {
            if (!Browsing || action != SetAction.Store && Current == null) return;
            if (action == SetAction.Store && studio.selection.Count == 0)
            {
                notice = "Selecione objetos na Hierarquia antes de guardar."; panel.Invalidate(); return;
            }
            mode = action; notice = "";
            if (action == SetAction.Rename || action == SetAction.Store && Current == null)
            {
                nameBox.Text = Current?.Name ?? $"Seleção {slot}";
                nameBox.Visible = true; nameBox.Focus(); nameBox.SelectAll();
            }
            panel.Invalidate();
        }

        void CancelEdit()
        {
            if (Browsing) { Close(); return; }
            mode = SetAction.Browse; nameBox.Visible = false; panel.Focus(); Choose(slot);
        }

        void Confirm()
        {
            if (Browsing) { Open(slot); return; }
            string name = nameBox.Visible ? nameBox.Text : Current?.Name ?? "";
            notice = studio.WriteHierarchySet(sets, slot, mode, name);
            if (notice != "") { panel.Invalidate(); return; }
            UpdateRow(slot); CancelEdit();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { CancelEdit(); return true; }
            if (keyData == Keys.Enter) { Confirm(); return true; }
            if (!Browsing) return base.ProcessCmdKey(ref msg, keyData);
            int row = Array.IndexOf(Order, slot);
            switch (keyData)
            {
                case Keys.Home: Choose(Order[0]); break;
                case Keys.End: Choose(Order[^1]); break;
                case Keys.Up: Choose(Order[Math.Max(0, row - 1)]); break;
                case Keys.Down: Choose(Order[Math.Min(Order.Length - 1, row + 1)]); break;
                case >= Keys.D0 and <= Keys.D9: Open(keyData - Keys.D0); break;
                case >= Keys.NumPad0 and <= Keys.NumPad9: Open(keyData - Keys.NumPad0); break;
                case Keys.Control | Keys.S: Begin(SetAction.Store); break;
                case Keys.F2: Begin(SetAction.Rename); break;
                case Keys.Delete: Begin(SetAction.Clear); break;
                default: return base.ProcessCmdKey(ref msg, keyData);
            }
            return true;
        }

        void Draw(Sheet s)
        {
            s.Fill(s.Bounds, Chrome.Body);
            s.Fill(new(1, 1, s.W - 2, 33), Chrome.Head);
            s.Rule(1, 1, s.W - 2, Chrome.Active);
            s.Icon("hierarchy", 11, 10, 16, Chrome.Active);
            s.Label(Text, new(34, 2, 182, 31), Chrome.Light, 13, true);
            s.Label(studio.scene.S("name"), new(218, 2, s.W - 254, 31), Chrome.Text, 12, false, 2);
            s.IconButton("close", new(s.W - 31, 5, 25, 25), "Fechar conjuntos", Close);
            s.Label("Seleção atual   ·   " + SetSize(studio.selection.Count), new(12, 34, 225, 28), Chrome.Text, 12);
            s.Label("Perfil local desta cena", new(250, 34, s.W - 264, 28), Chrome.Quiet, 12, false, 2);
            s.Rule(1, TopBar - 2, s.W - 2);
            for (int i = 0; i < Order.Length; i++) DrawRow(s, Order[i], TopBar + i * Row);
            DrawFooter(s);
            s.Box(s.Bounds, Chrome.Black);
        }

        void DrawRow(Sheet s, int digit, int y)
        {
            bool chosen = slot == digit;
            var item = sets.Data.Slots[digit];
            int count = counts[digit], total = item?.Members.Length ?? 0;
            var rect = new Rectangle(5, y, s.W - 10, Row - 1);
            if (chosen || Browsing && s.Hot(rect)) s.Fill(rect, chosen ? Chrome.Blue : Chrome.Button, 2);
            s.Label(digit.ToString(), new(9, y, 23, Row), chosen ? Chrome.Light : Chrome.Quiet, 12, true, 1);
            s.Label(item?.Name ?? "Vazio", new(40, y, s.W - 264, Row),
                chosen || item != null ? Chrome.Light : Chrome.Dim, 13, chosen);
            if (item != null)
            {
                string size = count == total ? SetSize(total) : $"{count} de {total}";
                s.Label(size, new(s.W - 225, y, 84, Row), count < total ? Warn : chosen ? Chrome.Light : Chrome.Text, 12, false, 2);
                string key = ShortcutMap.KeyName(studio.shortcuts["recallSet" + digit]);
                s.Label(key, new(s.W - 137, y, 93, Row), chosen ? Chrome.Text : Chrome.Quiet, 12, false, 2);
            }
            if (!Browsing) return;
            s.Area(rect, item == null ? "Guardar nesta posição" : item.Name + "   ·   " + previews[digit],
                () => Choose(digit), twice: () => { Choose(digit); if (item == null) Begin(SetAction.Store); else Open(digit); });
            var button = new Rectangle(s.W - 35, y + 1, 26, Row - 3);
            if (item != null)
                s.IconButton("target", button, "Selecionar conjunto " + digit, count > 0 ? () => Open(digit) : null);
            else s.IconButton("plus", button, "Guardar na posição " + digit,
                studio.selection.Count > 0 ? () => { Choose(digit); Begin(SetAction.Store); } : null);
        }

        void DrawFooter(Sheet s)
        {
            int y = s.H - Footer;
            s.Fill(new(1, y, s.W - 2, Footer - 1), Chrome.Field); s.Rule(1, y, s.W - 2);
            string store = Current == null ? "Guardar" : "Atualizar";
            string hint;
            if (Browsing)
            {
                bool available = counts[slot] != 0;
                s.Button(store, new(10, y + 8, 102, 26), store + " seleção   Ctrl + S", studio.selection.Count > 0 ? () => Begin(SetAction.Store) : null);
                s.Button("Renomear", new(118, y + 8, 94, 26), "Renomear   F2", Current == null ? null : () => Begin(SetAction.Rename));
                s.Button("Limpar", new(218, y + 8, 82, 26), "Limpar posição   Del", Current == null ? null : () => Begin(SetAction.Clear));
                s.Button("Selecionar", new(311, y + 8, 147, 26), "Selecionar   Enter", available ? () => Open(slot) : null, available, "target");
                hint = Current == null ? "Escolha uma posição para guardar a seleção atual." :
                    !available ? "Os objetos deste conjunto já não estão na cena." : previews[slot];
            }
            else
            {
                if (nameBox.Visible) s.Box(new(10, y + 6, 250, 27), Chrome.Active);
                else s.Label(Current!.Name, new(12, y + 6, 243, 27), Chrome.Light, 13, true);
                string action = mode == SetAction.Clear ? "Limpar" : mode == SetAction.Rename ? "Renomear" : store;
                s.Button("Cancelar", new(268, y + 6, 85, 27), "Cancelar   Esc", CancelEdit);
                s.Button(action, new(359, y + 6, 99, 27), action + "   Enter", Confirm, true);
                hint = nameBox.Visible ? "Digite o nome do conjunto e confirme com Enter." : mode == SetAction.Clear
                    ? $"Limpar a posição {slot}? Os objetos ficarão na cena."
                    : $"Substituir o conjunto {slot} pela seleção atual de {SetSize(studio.selection.Count)}?";
            }
            s.Label(notice != "" ? notice : hint, new(10, y + 37, s.W - 20, 21), notice == "" ? Chrome.Text : Chrome.Error, 12, false, 1);
            string keys = studio.shortcuts.Tip("saveSet" + slot, "Guardar") + "       " + studio.shortcuts.Tip("recallSet" + slot, "Selecionar");
            s.Label(Browsing ? "No editor       " + keys : "Esc   Cancelar", new(8, y + 58, s.W - 16, 19), Chrome.Quiet, 11.5f, false, 1);
        }
    }
}
