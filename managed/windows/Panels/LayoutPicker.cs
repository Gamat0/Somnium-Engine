// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed partial class LayoutPicker : Form
    {
        enum Operation { Browse, Create, Rename, Replace, Delete }
        const int Header = 63, Footer = 68, Row = 31, Divider = 267;
        readonly DockSurface panel = new() { Dock = DockStyle.Fill, AccessibleName = "Layouts disponíveis" };
        readonly TextBox input = SearchBox("Nome do layout");
        readonly Studio app;
        readonly LayoutStore? store;
        readonly List<WorkspaceLayout> items = [];
        int index, offset;
        string notice = "";
        Operation editing;
        WorkspaceLayout Current => items[index];
        int Page => panel.Height - Header - Footer;
        bool Custom => index >= LayoutNames.Length;
        bool Naming => editing is Operation.Create or Operation.Rename;
        internal Action? AfterClose { get; private set; }

        internal LayoutPicker(Studio owner, LayoutStore? library)
        {
            app = owner; store = library;
            Text = "Layouts do editor"; AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false;
            BackColor = Chrome.Body; Font = Face(13);
            StartPosition = FormStartPosition.Manual;
            var anchor = owner.top.PointToScreen(new(owner.top.Width - 15, owner.top.Height));
            var area = Screen.FromPoint(anchor).WorkingArea;
            ClientSize = new(592, Math.Clamp(area.Height - 24, 412, 488));
            Location = owner.Automated ? new(-16000, -16000) : new(
                Math.Clamp(anchor.X - Width, area.Left, Math.Max(area.Left, area.Right - Width)),
                Math.Clamp(anchor.Y, area.Top, Math.Max(area.Top, area.Bottom - Height)));
            Controls.Add(panel);
            panel.Report = owner.Failure;
            panel.Render = Draw;
            panel.Wheel = (delta, _) => ScrollList(offset + delta);
            input.MaxLength = LayoutNameLimit;
            input.Visible = false; input.AccessibleName = "Nome do layout";
            input.SetBounds(17, Height - 55, Width - 247, 18);
            panel.Controls.Add(input);
            if (library == null) notice = "Perfil inválido. Os layouts de fábrica continuam disponíveis.";
            Rebuild(library?.Current.Startup ?? "");
        }
        void Rebuild(string id)
        {
            items.Clear(); items.AddRange(StandardLayouts());
            if (store != null) items.AddRange(store.Current.Items);
            int found = items.FindIndex(p => p.Id == id);
            SelectRow(found >= 0 ? found : Math.Min(items.Count - 1, index));
        }
        void ScrollList(int y)
        {
            offset = Math.Clamp(y, 0, Math.Max(0, items.Count * Row - Page));
            panel.Invalidate();
        }
        void SelectRow(int row)
        {
            if (editing != Operation.Browse) return;
            index = Math.Clamp(row, 0, items.Count - 1);
            int y = index * Row;
            ScrollList(y < offset ? y : Math.Max(offset, y + Row - Page));
            panel.AccessibleDescription = Current.Name;
        }
        void Choose(Action action)
        {
            AfterClose = action; DialogResult = DialogResult.OK;
        }
        void Apply()
        {
            if (editing == Operation.Browse)
            {
                var item = Current;
                Choose(() => app.UseLayout(item));
            }
        }
        void Edit(Operation mode)
        {
            if (store == null || mode is not (Operation.Browse or Operation.Create) && !Custom) return;
            editing = mode; notice = "";
            input.Visible = Naming;
            if (Naming)
            {
                input.Text = mode == Operation.Rename ? Current.Name : "Meu layout";
                input.Focus(); input.SelectAll();
            }
            else panel.Focus();
            panel.Invalidate();
        }
        void Commit()
        {
            if (store == null) return;
            try
            {
                string id = Current.Id, name = Current.Name;
                switch (editing)
                {
                    case Operation.Create: id = store.Write("", input.Text, JsonNode.Parse(app.SerializeLayout())!.AsObject()); break;
                    case Operation.Rename: id = store.Write(id, input.Text, Current.Data); break;
                    case Operation.Replace: id = store.Write(id, name, JsonNode.Parse(app.SerializeLayout())!.AsObject()); break;
                    case Operation.Delete: store.Delete(id); break;
                    default: return;
                }
                Edit(Operation.Browse);
                Rebuild(id);
            }
            catch (Exception e) when (LayoutError(e)) { notice = e.Message; panel.Invalidate(); }
        }
        void ToggleStartup()
        {
            if (store == null || editing != Operation.Browse) return;
            try
            {
                bool on = store.Current.Startup != Current.Id;
                store.SetStartup(on ? Current.Id : "");
                notice = on ? "O editor usará este layout ao abrir." : "O editor voltará a abrir no padrão de fábrica.";
            }
            catch (Exception e) when (LayoutError(e)) { notice = e.Message; }
            panel.Invalidate();
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keys)
        {
            if (editing != Operation.Browse)
            {
                if (keys == Keys.Escape) Edit(Operation.Browse);
                else if (keys == Keys.Enter) Commit();
                else return base.ProcessCmdKey(ref msg, keys);
                return true;
            }
            switch (keys)
            {
                case Keys.Enter: Apply(); break;
                case Keys.Escape: DialogResult = DialogResult.Cancel; break;
                case Keys.Up: SelectRow(index - 1); break;
                case Keys.Down: SelectRow(index + 1); break;
                case Keys.Home: SelectRow(0); break;
                case Keys.End: SelectRow(items.Count - 1); break;
                case Keys.PageUp: SelectRow(index - Page / Row); break;
                case Keys.PageDown: SelectRow(index + Page / Row); break;
                case Keys.Control | Keys.N: Edit(Operation.Create); break;
                case Keys.Control | Keys.U: Edit(Operation.Replace); break;
                case Keys.Control | Keys.D: ToggleStartup(); break;
                case Keys.F2: Edit(Operation.Rename); break;
                case Keys.Delete: Edit(Operation.Delete); break;
                default: return base.ProcessCmdKey(ref msg, keys);
            }
            return true;
        }
    }
}
