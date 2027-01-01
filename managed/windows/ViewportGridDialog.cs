// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed class GridDialog : Form
    {
        readonly NumericUpDown spacing, move, turn, scale;
        readonly ComboBox mode;
        readonly CheckBox[] axes;
        readonly CheckBox group;
        bool align;

        public GridDialog(Studio studio)
        {
            Text = "Grade e encaixe   ·   Cena";
            ClientSize = new(464, 445);
            FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None; ShowInTaskbar = false; MinimizeBox = MaximizeBox = false;
            BackColor = Chrome.Body; ForeColor = Chrome.Light; Font = Face(13);
            void Label(string title, int y, bool heading = false) =>
                this.Add(Caption(title, 424, 22, heading ? Chrome.Light : Chrome.Text, heading ? 14 : 12.5f, heading), 20, y);
            NumericUpDown Number(string title, int y, decimal n, decimal min, decimal max, decimal step, int digits)
            {
                this.Add(Caption(title, 252, 23, Chrome.Text, 13), 20, y);
                return this.Add(new NumericUpDown
                {
                    Minimum = min, Maximum = max, DecimalPlaces = digits, Increment = step, Value = n,
                    Width = 146, AccessibleName = title, BackColor = Chrome.Field, ForeColor = Chrome.Light,
                    BorderStyle = BorderStyle.FixedSingle, TextAlign = HorizontalAlignment.Right
                }, 298, y);
            }
            CheckBox Check(string text, int x, int y, int width, bool value) =>
                this.Add(new CheckBox { Text = text, Checked = value, Width = width, Height = 24, FlatStyle = FlatStyle.Flat }, x, y);
            Button ActionButton(string label, int x, int width, Action run, bool primary = false)
            {
                var button = this.Add(Btn(label, width, run, primary), x, 395);
                button.TabStop = true;
                return button;
            }
            Label("Movimento na Cena", 13, true);
            this.Add(Caption("Encaixe ao arrastar", 178, 24, Chrome.Text, 13), 20, 44);
            mode = this.Add(new ComboBox { Width = 232, AccessibleName = "Encaixe ao arrastar",
                DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                BackColor = Chrome.Field, ForeColor = Chrome.Light }, 212, 44);
            mode.Items.AddRange(["Livre", "Incrementos", "Grade absoluta"]);
            mode.SelectedIndex = !studio.snapEnabled ? 0 : studio.absoluteSnap ? 2 : 1;
            spacing = Number("Grade mundial (unidades)", 80, studio.gridStep, 1, 10000, 1, 0);
            move = Number("Incremento de posição (unidades)", 111, (decimal)studio.snapUnit, .001m, 10000, .05m, 3);
            turn = Number("Incremento de rotação (graus)", 142, (decimal)studio.rotationStep, .1m, 360, 1, 1);
            scale = Number("Incremento de escala (%)", 173, (decimal)studio.scaleStep * 100, .1m, 1000, 1, 1);
            Label("Em Local, o movimento usa incrementos. Ctrl inverte o encaixe.", 205);
            this.Add(new Panel { BackColor = Chrome.Line, Size = new(424, 1) }, 20, 239);
            Label("Alinhar a seleção à grade mundial", 252, true);
            axes = Enumerable.Range(0, 3).Select(i => Check("XYZ"[i].ToString(), 22 + 70 * i, 283, 60,
                ((int)studio.gridAxes & (1 << i)) != 0)).ToArray();
            var all = this.Add(Btn("Todos os eixos", 146, () => { foreach (var axis in axes) axis.Checked = true; }), 298, 280);
            all.TabStop = true;
            group = Check("Manter distâncias do grupo", 22, 318, 410, studio.alignAsGroup);
            var hint = this.Add(Caption("", 424, 24, Chrome.Quiet, 12.5f), 20, 345);
            CancelButton = ActionButton("Cancelar", 20, 108, () => DialogResult = DialogResult.Cancel);
            AcceptButton = ActionButton("Aplicar", 193, 102, () => DialogResult = DialogResult.OK);
            var confirm = ActionButton("Alinhar seleção", 303, 141, () => { align = true; DialogResult = DialogResult.OK; }, true);
            bool available = studio.ViewportRoots().Any();
            void UpdateState()
            {
                bool any = axes.Any(x => x.Checked);
                confirm.Enabled = available && any;
                hint.Text = !available ? "Selecione um objeto visível, ativo e desbloqueado." :
                    !any ? "Marque ao menos um eixo." : !group.Checked ? "Cada raiz selecionada vai para o ponto de grade mais próximo." :
                    studio.centerMode ? "O centro do grupo determina um único deslocamento." : "O pivô ativo determina um único deslocamento.";
            }
            foreach (var box in axes.Append(group)) box.CheckedChanged += (_, _) => UpdateState();
            UpdateState();
        }

        public void Apply(Studio studio)
        {
            studio.gridStep = (int)spacing.Value;
            studio.snapUnit = (float)move.Value;
            studio.rotationStep = (float)turn.Value;
            studio.scaleStep = (float)(scale.Value / 100);
            studio.snapEnabled = mode.SelectedIndex != 0;
            if (studio.snapEnabled) studio.absoluteSnap = mode.SelectedIndex == 2;
            studio.alignAsGroup = group.Checked;
            var mask = (GridAxes)0;
            for (int i = 0; i < axes.Length; i++) if (axes[i].Checked) mask |= (GridAxes)(1 << i);
            if (mask != 0) studio.gridAxes = mask;
            if (align) studio.AlignToGrid(mask, group.Checked);
        }
    }
}
