// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    ShortcutMap shortcuts = new();
    string ShortcutPath => Path.Combine(Documents, "Preferencias", "Atalhos.json");
    void LoadShortcuts()
    {
        try { shortcuts = ShortcutMap.Load(ShortcutPath); }
        catch (Exception e) when (e is IOException or JsonException or InvalidDataException or UnauthorizedAccessException)
        {
            Log("Atalhos padrão restaurados. " + e.Message, true);
        }
    }
    void EditShortcuts()
    {
        if (!CanEdit) return;
        using var window = new ShortcutDialog(shortcuts);
        if (window.ShowDialog(this) != DialogResult.OK) return;
        window.Edited.Save(ShortcutPath);
        shortcuts = window.Edited; top.Invalidate(); view.Focus();
        Log("Atalhos do editor atualizados.");
    }
    bool OptionalShortcut(string id)
    {
        switch (id)
        {
            case "vertexHold":
                if (EditingView && currentTool == SceneTool.Move && viewportDrag == DragKind.None)
                {
                    vertexHeld = shortcuts[id] & Keys.KeyCode;
                    vertexCursor = view.PointToClient(Cursor.Position); needsFrame = true;
                }
                break;
            case "vertexMode": ToggleVertices(); break;
            case "gridToggle": ToggleSnap(); break;
            case "gridAlign": AlignToGrid(GridAxes.All); break;
            case "gridOptions": GridOptions(); break;
            case "createEmpty": CreateEntity("empty"); break;
            case "createChild": CreateEmptyChild(); break;
            case "visibility": ToggleTreeVisibility(selection.ToArray()); break;
            case "isolate": IsolateHierarchy(); break;
            case "lockBranch": ToggleBranchLock(); break;
            case "invertSelection":
            case "clearSelection":
            case "selectChildren":
            case "selectPrefabRoot":
            case "previousSelection":
            case "nextSelection":
                ApplySelectionCommand(id); break;
            case "focusScene": ViewTab(false); break;
            case "focusGame": ViewTab(true); break;
            case "focusInspector":
            case "focusHierarchy":
            case "focusConsole":
            case "focusProject":
                if (immersive) { immersive = false; LayoutEditor(); }
                if (id is "focusConsole" or "focusProject")
                {
                    int index = id == "focusConsole" ? 2 : 1;
                    RestoreDock(bottom);
                    if (!showProject || tab != index) ShowTab(index);
                    bottom.Focus();
                }
                else
                {
                    bool inspector = id == "focusInspector";
                    var panel = inspector ? right : left;
                    RestoreDock(panel);
                    if (!(inspector ? showInspector : showHierarchy)) TogglePane(inspector ? "inspector" : "hierarchy");
                    panel.Focus();
                }
                break;
            case "reload": ReloadFolder(); break;
            case "settings": ProjectProperties(); break;
            case "audit": AuditProject(); break;
            case "pasteChildLocal": PasteAsChildLocal(); break;
            case "defaultParent": SetDefaultParent(); break;
            case "clearParent": ClearDefaultParent(); break;
            case "toRoot": MoveSelectionToRoot(); break;
            case "animation": OpenAnimation(); break;
            case "states": OpenStateMachine(); break;
            case "director": OpenDirector(); break;
            case "logic": OpenLogic(); break;
            case "splines": OpenSplines(); break;
            case "monitor": OpenScriptMonitor(); break;
            case "maps": OpenTextureLab(); break;
            case "layers": OpenLayers(); break;
            case "lod": OpenLevels(); break;
            case "scatter": OpenScatter(); break;
            case "composition": OpenComposition(); break;
            case "atlas": OpenAtlas(); break;
            case "componentTemplates": OpenComponentTemplates(); break;
            case "model": OpenModeling(); break;
            case "physics": OpenPhysics(); break;
            case "terrain": OpenLandscape(); break;
            case "shader": OpenGraph(); break;
            case "effects": OpenEffects(); break;
            case "volumes": OpenVolumes(); break;
            case "ui": OpenCanvas(); break;
            case "sprites": OpenSprite(); break;
            case "audio": OpenMixer(); break;
            case "replay": OpenPlayTests(); break;
            case "packages": OpenPackages(); break;
            case "frameDebug": FrameDebugger(); break;
            case "workshop": OpenWorkshop(); break;
            default: return false;
        }
        return true;
    }
}

internal sealed class ShortcutDialog : Form
{
    readonly TextBox filter = Input("", 263);
    readonly ListBox list = new()
    {
        Size = new(802, 364),
        ForeColor = Chrome.Light,
        BackColor = Chrome.Body,
        BorderStyle = BorderStyle.None,
        IntegralHeight = false,
        ItemHeight = 28,
        DrawMode = DrawMode.OwnerDrawFixed,
        Font = Face(13),
        AccessibleName = "Atalhos do editor"
    };
    readonly Label sets = Caption("", 555, 31, Chrome.Light, 12);
    readonly Label status = Caption("", 770, 26, Chrome.Quiet, 12.5f);
    readonly CheckBox changed = new() { Text = "Somente alterações", Font = Face(12.5f), Size = new Size(156, 23), ForeColor = Chrome.Light };
    readonly Button assign, reset, clear;
    bool listening;
    public ShortcutMap Edited { get; private set; }
    ShortcutMap.Entry? Selected => list.SelectedItem as ShortcutMap.Entry;
    public ShortcutDialog(ShortcutMap profile)
    {
        Edited = profile.Clone();
        Text = "Atalhos de teclado   ·   Somnium";
        ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent; AutoScaleMode = AutoScaleMode.None;
        BackColor = Chrome.Head; ForeColor = Chrome.Light; Font = Face(13); ClientSize = new(824, 592);
        MaximizeBox = false; MinimizeBox = false; FormBorderStyle = FormBorderStyle.FixedDialog;
        this.Add(Caption("Perfil", 64, 34, Chrome.Light, 15, true), 16, 6);
        var profiles = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 268,
            AccessibleName = "Perfil de atalhos", BackColor = Chrome.Field, ForeColor = Chrome.Light, FlatStyle = FlatStyle.Flat };
        profiles.Items.AddRange(["Somnium", "Unity (Windows)"]);
        profiles.SelectedIndex = Edited.Unity ? 1 : 0;
        this.Add(profiles, 82, 12);
        profiles.SelectedIndexChanged += (_, _) =>
        {
            Edited.Unity = profiles.SelectedIndex == 1;
            RefreshRows();
            status.Text = "Cada perfil mantém suas alterações. Aplicar salva os dois e ativa o selecionado.";
        };
        this.Add(changed, 376, 13);
        filter.PlaceholderText = "Buscar comando ou tecla"; filter.BackColor = Chrome.Field; filter.ForeColor = Chrome.Light;
        filter.AccessibleName = filter.PlaceholderText; this.Add(filter, 548, 12);
        var head = this.Add(new Panel { BackColor = Chrome.Split, Size = new(802, 25) }, 11, 47);
        foreach (var (s, x, w) in new[] { ("Categoria", 14, 140), ("Comando", 155, 320), ("Atalho atual", 480, 155), ("Padrão", 647, 145) })
            head.Add(Caption(s, w, 25, Chrome.Quiet, 12, true), x, 0);
        this.Add(list, 11, 72);
        this.Add(status, 17, 443);
        Button ActionButton(string name, int x, int y, int width, Action action, bool primary = false)
        {
            var b = Btn(name, width, action); b.TabStop = true;
            b.BackColor = primary ? Chrome.Blue : Chrome.Row; b.ForeColor = Chrome.Light; b.Font = Face(13, primary);
            b.FlatAppearance.MouseOverBackColor = primary ? Hex("#3178B9") : Chrome.Field;
            b.Paint += (_, e) =>
            {
                if (b.Enabled || SystemInformation.HighContrast) return;
                var area = Rectangle.Inflate(b.ClientRectangle, -2, -2);
                using var brush = new SolidBrush(Chrome.Field);
                e.Graphics.FillRectangle(brush, area);
                TextRenderer.DrawText(e.Graphics, b.Text, b.Font, area, Chrome.Quiet,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            };
            return this.Add(b, x, y);
        }
        assign = ActionButton("Gravar atalho", 12, 475, 149, Record, true);
        clear = ActionButton("Remover", 168, 475, 116, () => SetKey(Keys.None));
        reset = ActionButton("Restaurar tecla", 291, 475, 142, () => { if (Selected != null) SetKey(Edited.Standard(Selected)); });
        ActionButton("Restaurar perfil", 665, 475, 146, () =>
        {
            if (MessageBox.Show(this, $"Restaurar todos os atalhos de {profiles.Text}? O outro perfil será preservado.",
                "Restaurar perfil", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Edited.ResetCurrent(); RefreshRows();
        });
        this.Add(new Panel { BackColor = Chrome.Line, Size = new(824, 1) }, 0, 520);
        this.Add(sets, 16, 539);
        ActionButton("Cancelar", 578, 539, 110, () => DialogResult = DialogResult.Cancel);
        ActionButton("Aplicar", 696, 539, 115, () => DialogResult = DialogResult.OK, true);
        list.DrawItem += DrawRow; list.SelectedIndexChanged += (_, _) => UpdateControls();
        list.DoubleClick += (_, _) => Record();
        filter.TextChanged += (_, _) => RefreshRows(); changed.CheckedChanged += (_, _) => RefreshRows();
        RefreshRows();
    }
    void DrawRow(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= list.Items.Count) return;
        var entry = (ShortcutMap.Entry)list.Items[e.Index];
        var key = Edited[entry.Id]; var standard = Edited.Standard(entry); bool modified = key != standard;
        bool selected = (e.State & DrawItemState.Selected) != 0;
        using var brush = new SolidBrush(selected ? Chrome.Blue : e.Index % 2 == 0 ? Chrome.Body : Chrome.Row);
        e.Graphics.FillRectangle(brush, e.Bounds);
        void Col(string text, int x, int width, Color color, bool strong = false) => TextRenderer.DrawText(e.Graphics, text, Face(13, strong),
            new Rectangle(x, e.Bounds.Y, width, 28), selected ? Color.White : color,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        Col(entry.Group, 14, 138, Chrome.Quiet); Col(entry.Name, 155, 320, Chrome.Light);
        Col(key == Keys.None ? "—" : ShortcutMap.KeyName(key), 480, 162, modified ? Hex("#84C3FF") : Chrome.Light, modified);
        Col(standard == Keys.None ? "—" : ShortcutMap.KeyName(standard), 647, 132, Chrome.Quiet);
    }
    void RefreshRows()
    {
        string Range(string prefix)
        {
            if (Enumerable.Range(0, 10).Any(i => Edited.Customized(prefix + i)))
                return "personalizado";
            return ShortcutMap.KeyName(Edited[prefix + "0"]) + "–9";
        }
        sets.Text = $"Conjuntos    •    Recuperar {Range("recallSet")}    •    Guardar {Range("saveSet")}";
        var current = Selected;
        list.BeginUpdate(); list.Items.Clear();
        foreach (var row in ShortcutMap.All)
        {
            if (changed.Checked && Edited.Standard(row) == Edited[row.Id]) continue;
            string text = row.Group + " " + row.Name + " " + ShortcutMap.KeyName(Edited[row.Id]);
            if (!filter.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(word => CultureInfo.CurrentCulture.CompareInfo
                    .IndexOf(text, word, CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreCase) >= 0)) continue;
            list.Items.Add(row);
        }
        if (list.Items.Count > 0) list.SelectedIndex = current == null ? 0 : Math.Max(0, list.Items.IndexOf(current));
        list.EndUpdate(); UpdateControls();
    }
    void UpdateControls()
    {
        listening = false; assign.Text = "Gravar atalho";
        assign.Enabled = Selected != null; reset.Enabled = Selected != null && Edited.Standard(Selected) != Edited[Selected.Id]; clear.Enabled = Selected != null && Edited[Selected.Id] != Keys.None;
        if (Selected != null && Edited.HierarchyOnly(Selected.Id))
        {
            status.Text = "No padrão Somnium, este atalho funciona com a Hierarquia em foco.";
            return;
        }
        status.Text = list.Items.Count == 0 ? "Nenhum comando encontrado." : $"{list.Items.Count} comandos    ·    Clique duas vezes em um comando para definir um atalho.";
    }
    void Record()
    {
        if (Selected == null) return;
        if (listening) { UpdateControls(); return; }
        listening = true; assign.Text = "Cancelar gravação"; list.Focus();
        status.Text = "Digite a combinação para “" + Selected.Name + "”. Pressione Esc para cancelar.";
    }
    void SetKey(Keys data)
    {
        if (Selected == null) return;
        if (!ShortcutMap.Allowed(data)) { status.Text = "Tecla indisponível. Tente outra combinação ou pressione Esc."; return; }
        var conflict = Edited.Find(data);
        if (conflict != null && conflict != Selected && MessageBox.Show(this,
            $"O atalho {ShortcutMap.KeyName(data)} pertence a “{conflict.Name}”. Trocar os atalhos dos dois comandos?",
            "Combinação em uso", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) { UpdateControls(); return; }
        Edited.Assign(Selected.Id, data, true); RefreshRows();
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (listening)
        {
            if (keyData == Keys.Escape) UpdateControls();
            else if ((keyData & Keys.KeyCode) is not (Keys.ControlKey or Keys.ShiftKey or Keys.Menu)) SetKey(keyData);
            return true;
        }
        if (keyData == Keys.Escape) { DialogResult = DialogResult.Cancel; return true; }
        if (keyData == Keys.Enter && list.Focused) { Record(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
