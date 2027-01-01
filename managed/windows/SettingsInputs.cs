// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class SettingsDialog
{
    readonly Dictionary<string, TextBox> actionBoxes = [];
    readonly Dictionary<string, Control> actionLabels = [];
    readonly List<TextBox> actionNames = [];
    Label? inputStatus;

    void Inputs()
    {
        actionBoxes.Clear();
        actionNames.Clear();
        actionLabels.Clear();
        Section("Ações da engine", 13, 317);
        var axes = page.Add(Command("Eixos de entrada", 129, () => SelectCategory("axes")), PageWidth - 312, 12);
        axes.Name = "openAxes";
        axes.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        var restore = page.Add(Command("Restaurar os 7 padrões", 175, () =>
        {
            listening = null;
            foreach (var action in SettingsModel.Actions) actionBoxes[action.Key].Text = action.Default;
            InputStatus();
        }), PageWidth - 177, 12);
        restore.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        Describe("Use vírgulas para separar alternativas. Capturar lê a próxima tecla. Esc cancela a captura.", 43, 29);
        int y = 78;
        foreach (var action in SettingsModel.Actions)
        {
            var label = page.Add(Caption(action.Label + "   ·   " + action.Key, 150, 24, Chrome.Light, 12.5f), 22, y);
            Tips.SetToolTip(label, "Ação do jogo   " + action.Key + "   ·   " + action.Default + "   ·   pad:" + action.Key);
            actionLabels.Add(action.Key, label);
            BindingRow(action.Key, data.Inputs, action.Key, y, action.Default);
            y += 35;
        }
        inputStatus = Describe("", y, 35);
        y += 43;
        Section($"Ações adicionais   ·   {data.NamedActions.Count} de {SettingsModel.ActionLimit}", y, 183);
        var add = page.Add(Command("+ Nova ação", 175, NewInput, true), PageWidth - 177, y - 1);
        add.Name = "addAction";
        add.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        add.Enabled = data.NamedActions.Count < SettingsModel.ActionLimit;
        Describe("Escolha nomes para os scripts, como Esquiva em Input.GetButton(\"Esquiva\"). Renomear uma ação exige atualizar o código.", y + 28, 36);
        y += 72;
        for (int row = 0; row < data.NamedActions.Count; row++)
        {
            var action = data.NamedActions[row]!.AsObject();
            string key = "binding" + row;
            var label = page.Add(Box(action.S("name"), 144, 48), 22, y + 1);
            label.Name = "action" + row;
            Tips.SetToolTip(label, "Nome exato usado por Input.GetButton, Input.GetButtonDown e Input.GetButtonUp.");
            label.TextChanged += (_, _) => { action["name"] = label.Text; InputStatus(); };
            actionLabels.Add(key, label);
            actionNames.Add(label);
            BindingRow(key, action, "bindings", y, null, row);
            y += 35;
        }
        InputStatus();
        Section("Controle", y + 9);
        Describe("Os sete comandos originais mantêm o direcional e os botões A, B e X. Em Dispositivos, escolha entre os cinco botões do mouse e os 16 do controle. Os gatilhos ativam na metade do curso.", y + 39, 50);
    }

    void BindingRow(string key, JsonObject owner, string property, int y, string? fallback, int row = -1)
    {
        int x = PageWidth - 283;
        var box = page.Add(Box(owner.S(property), x - 185), 175, y + 1);
        box.Anchor = Wide;
        box.Name = key;
        box.PlaceholderText = "KeyQ,Mouse3,pad:y";
        Tips.SetToolTip(box, "Teclas ou botões alternativos. Exemplo   KeyQ,Mouse3,pad:y");
        actionBoxes.Add(key, box);
        box.TextChanged += (_, _) =>
        {
            owner[property] = box.Text;
            InputStatus();
        };
        box.GotFocus += (_, _) => { listening = null; InputStatus(); };
        var listen = page.Add(Command("Capturar", 82, () =>
        {
            listening = listening == key ? null : key;
            InputStatus();
            if (listening != null) Note("Pressione a próxima tecla para " + actionLabels[key].Text + ". Esc cancela.");
            else Note();
        }), x, y - 1);
        listen.Name = "capture-" + key;
        var devices = page.Add(Command("Dispositivos ▾", 111, () => { }), x + 87, y - 1);
        devices.Name = "devices-" + key;
        devices.Click += (_, _) => ShowDevices(devices, key);
        var last = page.Add(Command(fallback == null ? "Excluir" : "Padrão", 78, () =>
        {
            listening = null;
            if (fallback == null) RemoveInput(row);
            else { box.Text = fallback; InputStatus(); }
        }), x + 203, y - 1);
        last.Name = "reset-" + key;
        listen.Anchor = devices.Anchor = last.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        Tips.SetToolTip(last, fallback ?? "Excluir a ação desta cópia das configurações.");
    }

    void NewInput()
    {
        try
        {
            int index = data.AddInputAction();
            BuildPage(categories.Single(item => item.Id == "input"));
            RevealInput(index);
            Note("Digite um nome e escolha os comandos da nova ação.");
        }
        catch (InvalidDataException ex) { Note(ex.Message, true); }
    }

    void RemoveInput(int row)
    {
        data.RemoveInputAction(row);
        BuildPage(categories.Single(item => item.Id == "input"));
        RevealInput(Math.Min(row, data.NamedActions.Count - 1));
        Note("A ação foi removida da cópia em edição. Cancelar preserva o projeto original.");
    }

    void RevealInput(int index)
    {
        if ((uint)index >= actionNames.Count) return;
        page.ScrollControlIntoView(actionNames[index]);
        actionNames[index].Focus();
        actionNames[index].SelectAll();
    }

    void ShowDevices(Button button, string key)
    {
        listening = null;
        InputStatus();
        var menu = new ContextMenuStrip
        {
            ShowImageMargin = false,
            ShowCheckMargin = true,
            Font = Face(12.5f),
            BackColor = Chrome.Head,
            ForeColor = Chrome.Light,
            Renderer = new InputMenuRenderer()
        };
        string[] labels = ["Mouse esquerdo", "Mouse do meio", "Mouse direito", "Mouse lateral 1", "Mouse lateral 2"];
        void AddItem(string label, string code)
        {
            var box = actionBoxes[key];
            bool automatic = code == "pad:" + key;
            var item = new ToolStripMenuItem(automatic ? label + "   (fixo)" : label)
            {
                ShortcutKeyDisplayString = code,
                Checked = automatic || box.Text.Split(',', StringSplitOptions.TrimEntries).Contains(code),
                Enabled = !automatic
            };
            item.Click += (_, _) =>
            {
                try
                {
                    box.Text = SettingsModel.ToggleDevice(box.Text, code);
                    Note("Mapeamento atualizado. Use Aplicar para confirmar.");
                }
                catch (InvalidDataException ex) { Note(ex.Message, true); }
            };
            menu.Items.Add(item);
        }
        for (int i = 0; i < labels.Length; i++) AddItem(labels[i], "Mouse" + i);
        menu.Items.Add(new ToolStripSeparator());
        foreach (var (_, code, label) in GameInput.PadButtons) AddItem("Controle     " + label, code);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Limpar comandos", null, (_, _) => actionBoxes[key].Clear());
        menu.Closed += (_, _) => menu.Dispose();
        menu.Show(button, 0, button.Height);
    }

    sealed class InputMenuRenderer : ToolStripProfessionalRenderer
    {
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            using var brush = new SolidBrush(e.Item.Selected ? Chrome.Blue : Chrome.Head);
            e.Graphics.FillRectangle(brush, new Rectangle(Point.Empty, e.Item.Size));
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(Chrome.Black);
            e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }
    }

    void InputStatus()
    {
        if (inputStatus == null || inputStatus.IsDisposed) return;
        var issue = data.InputError();
        string warning = issue?.Error ?? data.InputWarning();
        inputStatus.ForeColor = listening != null ? Hex("#ACCFF6") : issue != null ? Chrome.Error :
            warning.Length == 0 ? Chrome.Text : Hex("#FFCD87");
        inputStatus.Text = listening != null && actionLabels.TryGetValue(listening, out var label) ?
            "Pressione a tecla para " + label.Text + ". Esc cancela." :
            warning.Length > 0 ? warning : "Você pode associar várias entradas à mesma ação. Exemplo   KeyQ,Mouse3,pad:y";
        Tips.SetToolTip(inputStatus, inputStatus.Text);
        foreach (var (key, box) in actionBoxes) box.BackColor = key == listening ? Chrome.Blue : Chrome.Split;
        for (int row = 0; row < actionNames.Count; row++)
            actionNames[row].ForeColor = issue?.Row == row ? Chrome.Error : Chrome.Light;
    }

    void AddCode(string action, string code)
    {
        var box = actionBoxes[action];
        try
        {
            if (actionLabels[action] is TextBox && !SettingsModel.KnownCode(code))
                throw new InvalidDataException("A tecla " + code + " não tem um código portátil para esta ação.");
            box.Text = SettingsModel.AddBinding(box.Text, code);
            Note("Mapeamento atualizado. Use Aplicar para confirmar.");
        }
        catch (InvalidDataException ex) { Note(ex.Message, true); }
    }

    internal void CaptureBinding(Keys code)
    {
        if (listening == null) return;
        string action = listening;
        listening = null;
        if (code is not (Keys.Escape or Keys.None)) AddCode(action, GameInput.Code(code));
        else Note();
        InputStatus();
    }
}
