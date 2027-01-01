// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class SettingsDialog
{
    int axisRow;
    static readonly string[] axisLabels = ["Teclado ou botão", "Movimento do mouse", "Eixo de controle"];
    static readonly string[] mouseChannels = ["Horizontal · X", "Vertical · Y", "Roda vertical", "Roda horizontal"];
    static readonly string[] stickChannels = ["Esquerdo · X", "Esquerdo · Y", "Direito · X", "Direito · Y", "Gatilho esquerdo", "Gatilho direito"];

    void ShowAxis(int row, bool rename = false)
    {
        axisRow = Math.Clamp(row, 0, Math.Max(0, data.Axes.Count - 1));
        if (active != "axes" || nav.SelectedItem == null) SelectCategory("axes");
        else BuildPage(categories.Single(item => item.Id == "axes"));
        if (rename && page.Controls["name"] is TextBox box) { box.Focus(); box.SelectAll(); }
    }

    void AxisPage()
    {
        int count = data.Axes.Count;
        bool canAdd = count < SettingsModel.AxisLimit;
        void Add(string type) => ShowAxis(data.AddAxis(type), true);
        void ActionButton(string caption, string name, int width, int offset, Action action, bool enabled, bool primary = false)
        {
            var button = page.Add(Command(caption, width, action, primary), PageWidth - offset, 12);
            button.Anchor = AnchorStyles.Right | AnchorStyles.Top;
            button.Enabled = enabled;
            button.Name = name;
        }
        Section($"Eixos personalizados   ·   {count} de {SettingsModel.AxisLimit}", 13, 295);
        ActionButton("+ Novo eixo", "addAxis", 107, 289, () => Add("buttons"), canAdd, true);
        ActionButton("Duplicar", "duplicateAxis", 90, 177, () => ShowAxis(data.AddAxis(duplicate: axisRow), true), canAdd && count > 0);
        ActionButton("Excluir", "deleteAxis", 80, 82, () =>
        {
            data.RemoveAxis(axisRow);
            ShowAxis(axisRow);
            Note("Eixo removido da cópia em edição. Aplicar confirma a alteração.");
        }, count > 0);

        if (count == 0)
        {
            Describe("Os eixos padrão estão ativos. Escolha a fonte para criar um eixo ou use o nome de um padrão para substituí-lo.", 47, 43);
            for (int i = 0; i < axisLabels.Length; i++)
            {
                string type = SettingsModel.AxisTypes[i];
                var create = page.Add(Command(axisLabels[i], 190, () => Add(type)), 21 + i * 199, 99);
                create.Name = "newAxis-" + type;
            }
            Section("Como configurar", 148);
            Describe("1. Dê um nome ao eixo, como Movimento. Escolha os botões negativo e positivo ou um canal analógico.", 181, 38);
            Describe("2. Use Duplicar para associar outra fonte ao mesmo nome. Ajuste a resposta e clique em Aplicar.", 221, 38);
            Describe("3. Leia o valor em C# com Input.GetAxis(\"Movimento\") ou Input.GetAxisRaw(\"Movimento\").", 261, 38);
            Section("Nomes disponíveis sem configuração", 314);
            Describe("Horizontal, Vertical, Mouse X, Mouse Y, Mouse ScrollWheel, Fire1, Fire2, Fire3, Jump, Submit, Cancel e as ações do projeto.", 346, 42);
            return;
        }

        axisRow = Math.Clamp(axisRow, 0, count - 1);
        var axis = data.Axes[axisRow]!.AsObject();
        int typeIndex = Array.IndexOf(SettingsModel.AxisTypes, axis.S("type"));
        ComboBox Selector(string label, string key, int y, string[] choices, int index)
        {
            FieldName(label, y);
            var box = page.Add(Choice(PageWidth - FieldX - 8), FieldX, y);
            box.Name = key;
            box.AccessibleName = label;
            box.Anchor = Wide;
            box.Items.AddRange(choices);
            box.SelectedIndex = index;
            return box;
        }
        string Title(int i)
        {
            var record = data.Axes[i]!;
            int kind = Array.IndexOf(SettingsModel.AxisTypes, record.S("type"));
            string source = kind < 0 ? "?" : axisLabels[kind];
            return $"{i + 1:000}    {record.S("name")}     ·     {source}";
        }
        var list = Selector("Eixo em edição", "axisList", 49, Enumerable.Range(0, count).Select(Title).ToArray(), axisRow);
        bool refreshing = false;
        list.SelectedIndexChanged += (_, _) =>
        {
            if (!refreshing && list.SelectedIndex >= 0 && list.SelectedIndex != axisRow) ShowAxis(list.SelectedIndex);
        };
        TextBox Entry(string label, string key, int y, int limit = 64)
        {
            var box = Edit(label, axis, key, y);
            box.MaxLength = limit;
            box.AccessibleName = label;
            return box;
        }
        var name = Entry("Nome no script", "name", 79);
        name.TextChanged += (_, _) =>
        {
            refreshing = true;
            try { list.Items[axisRow] = Title(axisRow); list.Invalidate(); }
            finally { refreshing = false; }
            if (data.AxisError() is { } issue) Note($"Eixo {issue.Row + 1}   ·   " + issue.Error, true);
            else Note("Use o mesmo nome em mais de um eixo para combinar fontes. Um nome padrão substitui apenas esse padrão.");
        };
        var source = Selector("Tipo de entrada", "type", 109, axisLabels, typeIndex);
        source.SelectedIndexChanged += (_, _) =>
        {
            if (source.SelectedIndex < 0) return;
            data.SetAxisType(axisRow, SettingsModel.AxisTypes[source.SelectedIndex]);
            ShowAxis(axisRow);
            page.Controls["type"]?.Focus();
        };

        int y = 145;
        if (typeIndex == 0)
        {
            Section("Botões   ·   use um código, nome de tecla ou ação por campo", y);
            Entry("Negativo", "negativeButton", y + 32).PlaceholderText = "KeyA";
            Entry("Positivo", "positiveButton", y + 60).PlaceholderText = "KeyD";
            Entry("Negativo alternativo", "altNegativeButton", y + 88).PlaceholderText = "ArrowLeft";
            Entry("Positivo alternativo", "altPositiveButton", y + 116).PlaceholderText = "ArrowRight";
            Describe("Use d, left shift, joystick 1 button 0 ou pad:jump. Mouse1 indica o botão do meio e Mouse2 o direito. Com espaço, mouse 1 indica o direito e mouse 2 o do meio.", y + 141, 42);
            y += 190;
        }
        else
        {
            bool mouse = typeIndex == 1;
            string[] labels = mouse ? mouseChannels : stickChannels;
            var channels = Enumerable.Range(0, mouse ? 4 : 28)
                .Select(i => $"{i}   ·   " + (i < labels.Length ? labels[i] : "Canal adicional")).ToArray();
            Section(mouse ? "Movimento do mouse" : "Controle analógico", y);
            var channel = Selector("Canal", "axis", y + 33, channels, (int)axis.N("axis"));
            channel.SelectedIndexChanged += (_, _) => { if (channel.SelectedIndex >= 0) axis["axis"] = channel.SelectedIndex; };
            y += 65;
            if (!mouse)
            {
                var devices = Enumerable.Range(0, 9).Select(i => i == 0 ? "Todos os controles" : "Controle " + i).ToArray();
                var device = Selector("Dispositivo", "joyNum", y, devices, (int)axis.N("joyNum"));
                device.SelectedIndexChanged += (_, _) => { if (device.SelectedIndex >= 0) axis["joyNum"] = device.SelectedIndex; };
                Describe("A disponibilidade dos canais adicionais depende do dispositivo e do suporte da plataforma.", y + 29, 36);
                y += 72;
            }
        }
        Section("Resposta do eixo", y, 162);
        var reset = page.Add(Command("Restaurar resposta", 154, () =>
        {
            data.SetAxisType(axisRow, axis.S("type"), reset: true);
            ShowAxis(axisRow);
        }), PageWidth - 156, y - 1);
        reset.Name = "resetAxis";
        reset.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        void Parameter(string label, string key, int top, int max, decimal step, string tip)
        {
            var n = Number(label, axis, key, top, 0, max, 4, step);
            n.AccessibleName = label;
            Tips.SetToolTip(n, tip);
            var info = page.Add(Caption(tip, PageWidth - 362, 23, Chrome.Quiet, 12), 357, top);
            info.Anchor = Wide;
            Tips.SetToolTip(info, tip);
        }
        Parameter("Gravidade", "gravity", y + 32, 10000, .1m, "Retorno a zero ao soltar os botões.");
        Parameter("Zona morta", "dead", y + 60, 1, .001m, "Intervalo ignorado ao redor de zero.");
        Parameter("Sensibilidade", "sensitivity", y + 88, 10000, .1m, "Velocidade de resposta ou ganho.");
        void Option(string label, string key, int x, int width)
        {
            var check = page.Add(new CheckBox
            {
                Name = key, Text = label, Width = width, Height = 23, Checked = axis.B(key),
                Font = Face(12.5f), ForeColor = Chrome.Light, FlatStyle = FlatStyle.Flat
            }, x, y + 114);
            check.CheckedChanged += (_, _) => axis[key] = check.Checked;
        }
        Option("Zerar ao trocar de direção (Snap)", "snap", FieldX, 238);
        Option("Inverter", "invert", FieldX + 247, 130);
        Entry("Descrição positiva", "descriptiveName", y + 144, 128);
        Entry("Descrição negativa", "descriptiveNegativeName", y + 172, 128);
        Describe("Use o nome exato em Input.GetAxis ou Input.GetAxisRaw. Duplique o eixo para associar outra fonte ao mesmo nome.", y + 201, 40);
    }
}
