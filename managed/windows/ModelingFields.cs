// SPDX-License-Identifier: MIT
using System.ComponentModel;

namespace Somnium.Windows;

internal sealed partial class ModelingEditor
{
    sealed class ChoiceMenu : ToolStripRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(Bar);
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var line = new Pen(Field);
            e.Graphics.DrawRectangle(line, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            using var fill = new SolidBrush(e.Item.Selected ? Chosen : Bar);
            e.Graphics.FillRectangle(fill, new Rectangle(Point.Empty, e.Item.Size));
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var box = new Rectangle(5, 0, e.Item.Width - 10, e.Item.Height);
            PaintText(e.Graphics, e.Text ?? "", box, 12, Fore);
        }
    }

    // As listas e os campos da janela acompanham o tema escuro do editor.
    // Mantemos a entrada numérica em um TextBox nativo para seleção e colagem.
    internal sealed class ModelingChoice : Control
    {
        readonly string[] labels;
        int selected;
        internal event EventHandler? SelectedIndexChanged;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal int SelectedIndex
        {
            get => selected;
            set
            {
                int next = Math.Clamp(value, 0, labels.Length - 1);
                if (next == selected) return;
                Text = labels[selected = next]; Invalidate();
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        internal ModelingChoice(int width, string[] labels)
        {
            this.labels = labels;
            Size = new(width, 24);
            SetStyle(ControlStyles.Selectable | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Font = Face(12); BackColor = Field; ForeColor = Fore;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.ComboBox;
            TabStop = true;
            Text = labels[0];
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Field);
            using var line = new Pen(Focused ? Hex("#729bca") : Hex("#282828"));
            g.DrawRectangle(line, 0, 0, Width - 1, Height - 1);
            PaintText(g, Text, new(4, 0, Width - 23, Height), 12, Fore);
            int x = Width - 12, y = Height / 2;
            g.FillPolygon(Brushes.Gainsboro, new Point[] { new(x - 4, y - 2), new(x + 4, y - 2), new(x, y + 2) });
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnClick(EventArgs e) { base.OnClick(e); ShowList(); }
        protected override bool IsInputKey(Keys keys) => keys is Keys.Up or Keys.Down or Keys.Home or Keys.End || base.IsInputKey(keys);
        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Up: SelectedIndex--; break;
                case Keys.Down when !e.Alt: SelectedIndex++; break;
                case Keys.Home: SelectedIndex = 0; break;
                case Keys.End: SelectedIndex = labels.Length - 1; break;
                case Keys.Space: case Keys.Enter: case Keys.F4: case Keys.Down: ShowList(); break;
                default: base.OnKeyDown(e); return;
            }
            e.SuppressKeyPress = true;
        }
        void ShowList()
        {
            Focus();
            var menu = new ContextMenuStrip
            {
                BackColor = Bar,
                ForeColor = Fore,
                ShowImageMargin = false,
                ShowCheckMargin = false,
                Renderer = new ChoiceMenu(),
                Padding = new(1),
                Font = Face(12)
            };
            for (int i = 0; i < labels.Length; i++)
            {
                var item = new ToolStripMenuItem((i == selected ? "✓   " : "     ") + labels[i])
                {
                    AutoSize = false,
                    Width = Math.Max(105, Width),
                    Height = 25,
                    ForeColor = Fore,
                    BackColor = Bar
                };
                menu.Items.Add(item);
            }
            menu.ItemClicked += (_, e) =>
            {
                if (e.ClickedItem != null) SelectedIndex = menu.Items.IndexOf(e.ClickedItem);
            };
            menu.Closed += (_, _) => menu.Dispose();
            menu.Show(this, new(0, Height));
        }
    }

    internal sealed class ModelingNumber : Control
    {
        readonly TextBox field;
        readonly decimal min, max, step;
        readonly int digits;
        decimal current;
        internal event Action? Accepted;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal decimal Value
        {
            get { Commit(); return current; }
            set
            {
                current = Math.Clamp(decimal.Round(value, digits), min, max);
                this.field.Text = current.ToString("F" + digits, CultureInfo.CurrentCulture);
            }
        }

        internal ModelingNumber(string name, int width, decimal minimum, decimal maximum, decimal start, decimal step, int digits)
        {
            min = minimum; max = maximum; this.step = step; this.digits = digits;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Size = new(width, 24); Font = Face(12);
            AccessibleName = name; AccessibleRole = AccessibleRole.SpinButton;
            BackColor = Field; ForeColor = Fore; TabStop = false;
            field = this.Add(new TextBox
            {
                Font = Face(12),
                Width = width - 21,
                BorderStyle = BorderStyle.None,
                BackColor = Field,
                ForeColor = Fore,
                MaxLength = 16,
                AccessibleName = name
            }, 4, 4);
            Tips.SetToolTip(field, name);
            field.GotFocus += (_, _) => Invalidate();
            field.LostFocus += (_, _) => { Accept(); Invalidate(); };
            field.KeyDown += (_, e) =>
            {
                switch (e.KeyCode)
                {
                    case Keys.Up: Step(1); break;
                    case Keys.Down: Step(-1); break;
                    case Keys.Escape: Value = current; break;
                    case Keys.Enter: Accept(); break;
                    default: return;
                }
                field.SelectAll();
                e.SuppressKeyPress = true;
            };
            Value = start;
        }

        void Commit()
        {
            const NumberStyles style = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign;
            Value = decimal.TryParse(field.Text.Trim().Replace(',', '.'), style, CultureInfo.InvariantCulture, out var v) ? v : current;
        }

        void Accept()
        {
            decimal before = current;
            Commit();
            if (before != current) Accepted?.Invoke();
        }

        void Step(int direction)
        {
            decimal before = current;
            Commit();
            Value = current + direction * step * (ModifierKeys.HasFlag(Keys.Shift) ? 10 : 1);
            if (before != current) Accepted?.Invoke();
            field.SelectAll();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            field.Focus();
            if (e.X >= Width - 17) Step(e.Y < Height / 2 ? 1 : -1);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Field);
            using var line = new Pen(ContainsFocus ? Hex("#729bca") : Hex("#282828"));
            g.DrawRectangle(line, 0, 0, Width - 1, Height - 1);
            using var panel = new SolidBrush(Body);
            g.FillRectangle(panel, Width - 16, 1, 15, Height - 2);
            int x = Width - 9, y = Height / 2;
            var fill = Enabled ? Brushes.Silver : Brushes.Gray;
            g.FillPolygon(fill, new Point[] { new(x - 3, y - 2), new(x + 3, y - 2), new(x, y - 6) });
            g.FillPolygon(fill, new Point[] { new(x - 3, y + 2), new(x + 3, y + 2), new(x, y + 6) });
        }
    }
}
