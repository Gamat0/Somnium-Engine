// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed class GameFormatDialog : Form
    {
        readonly TextBox title, width, height;
        internal GameFormat Choice => new("custom", title.Text.Trim(), Number(width.Text), Number(height.Text));
        static int Number(string value) => int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0;

        public GameFormatDialog(List<GameFormat> saved, string name, int w, int h, string path)
        {
            Text = "Novo formato da vista Jogo";
            FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = MinimizeBox = MaximizeBox = false;
            BackColor = Chrome.Body; ForeColor = Chrome.Light; Font = Face(13);
            AutoScaleMode = AutoScaleMode.None; ClientSize = new(400, 226);
            TextBox Field(string label, string value, int x, int y, int size, int tab)
            {
                this.Add(Caption(label, size, 20, Chrome.Text), x, y);
                var box = this.Add(Input(value, size), x, y + 22);
                box.BackColor = Chrome.Field; box.ForeColor = Chrome.Light;
                box.AccessibleName = label; box.TabIndex = tab;
                return box;
            }
            Button Button(string label, int x, int y, int size, int tab, Action action, bool primary = false)
            {
                var button = this.Add(Btn(label, size, action), x, y);
                button.Height = 26; button.TabStop = true; button.TabIndex = tab;
                button.BackColor = primary ? Chrome.Blue : Chrome.Button;
                button.FlatAppearance.MouseOverBackColor = primary ? Chrome.Highlight : Chrome.Over;
                button.Font = Face(12.5f, primary); button.ForeColor = Chrome.Light;
                return button;
            }
            title = Field("Nome", name, 15, 10, 235, 0);
            title.PlaceholderText = "Ex. Celular compacto";
            width = Field("Largura", w.ToString(), 15, 65, 72, 1);
            height = Field("Altura", h.ToString(), 95, 65, 72, 2);
            Button("Inverter", 175, 85, 75, 3, () => (width.Text, height.Text) = (height.Text, width.Text));
            var preview = this.Add(new Surface { Size = new(119, 100), BackColor = Chrome.Field }, 266, 12);
            var status = this.Add(Caption("", 370, 26, Chrome.Text, 12.5f), 15, 118);
            this.Add(Caption("A prévia muda só o enquadramento. A resolução do projeto é mantida.",
                370, 33, Chrome.Quiet, 12.5f), 15, 143);
            CancelButton = Button("Cancelar", 169, 186, 87, 5, () => DialogResult = DialogResult.Cancel);
            var save = Button("Salvar e usar", 264, 186, 121, 4, () =>
            {
                try
                {
                    SaveGameFormat(path, Choice);
                    DialogResult = DialogResult.OK;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
                {
                    status.ForeColor = Chrome.Error;
                    status.Text = ex is InvalidDataException ? ex.Message : "Não foi possível salvar o formato no perfil.";
                    Tips.SetToolTip(status, ex.Message);
                }
            }, primary: true);
            AcceptButton = save;
            preview.Paint += (_, e) =>
            {
                var format = Choice;
                if (format.Width is < 1 or > 16384 || format.Height is < 1 or > 16384) return;
                double scale = Math.Min((preview.Width - 18d) / format.Width, (preview.Height - 34d) / format.Height);
                int x = Math.Max(1, (int)Math.Round(format.Width * scale)), y = Math.Max(1, (int)Math.Round(format.Height * scale));
                var frame = new Rectangle((preview.Width - x) / 2, (preview.Height - 18 - y) / 2, x, y);
                using var fill = new SolidBrush(Chrome.Blue);
                using var line = new Pen(Chrome.Active);
                e.Graphics.FillRectangle(fill, frame); e.Graphics.DrawRectangle(line, frame);
                PaintText(e.Graphics, SettingsDialog.Ratio(format.Width, format.Height), new(0, 76, 119, 22),
                    12, Chrome.Light, true, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            void RefreshFormat()
            {
                var issue = FormatIssue(Choice, saved);
                save.Enabled = issue == null;
                status.Text = issue ?? "O formato ficará disponível em todos os seus projetos.";
                status.ForeColor = issue == null || title.TextLength == 0 ? Chrome.Text : Chrome.Error;
                Tips.SetToolTip(status, status.Text); preview.Invalidate();
            }
            foreach (var box in new[] { title, width, height }) box.TextChanged += (_, _) => RefreshFormat();
            Shown += (_, _) => { title.Focus(); title.SelectAll(); };
            RefreshFormat();
        }
    }
}
