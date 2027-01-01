// SPDX-License-Identifier: MIT
using static Somnium.Windows.ModelingEditor;

namespace Somnium.Windows;

internal sealed partial class ScatterEditor : Form
{
    static readonly Color Body = Hex("#383838"), Bar = Hex("#414141"), Field = Hex("#252525"),
        Normal = Hex("#505050"), Chosen = Hex("#40668c"), Fore = Hex("#e4e4e4"), Sub = Hex("#c0c3c6");
    internal readonly ScatterViewport View;
    internal readonly ScatterDocument Document;
    internal readonly ScatterPreview Thumbnail;
    internal readonly ScatterSelector Selector;
    readonly Func<string, Task> apply;
    readonly Button[] tools;
    readonly Button undo, redo, projection, grid, clean, clear, accept;
    readonly Label stats, status;
    readonly TextBox name;
    bool syncing, saving, measured;
    const int Sidebar = 334;

    public ScatterEditor(JsonObject project, ScatterDocument document, bool warp, Func<string, Task> onCommit)
    {
        Document = document; apply = onCommit;
        Text = "Pincel de objetos   •   Somnium";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false; MinimizeBox = false;
        BackColor = Field; ForeColor = Fore; Font = Face(13);
        AutoScaleMode = AutoScaleMode.None;
        MinimumSize = new(970, 580);
        var bounds = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new(Math.Min(1310, bounds.Width - 54), Math.Min(810, bounds.Height - 64));
        int w = ClientSize.Width, h = ClientSize.Height;
        int x = w - Sidebar;

        View = this.Add(new ScatterViewport(project, document, warp) { Size = new(x - 1, h - 113) }, 0, 41);
        View.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        var header = this.Add(new Panel { Size = new(w, 40), BackColor = Bar }, 0, 0);
        header.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        tools = [
            IconButton(header, "Paint", "Pintar", 9,6,85, () => Tool(ScatterTool.Paint), "Pintar cópias   •   B"),
            ButtonAt(header, "Borracha", 95,6,81, () => Tool(ScatterTool.Erase), "Remover cópias   •   E ou Shift"),
            IconButton(header, "Pan", "", 177,6,36, () => Tool(ScatterTool.Pan), "Deslocar a vista   •   Q")
        ];
        undo = IconButton(header, "Undo", "", 226, 6, 34, () => History(false), "Desfazer traço   •   Ctrl+Z");
        redo = IconButton(header, "Redo", "", 261, 6, 34, () => History(true), "Refazer traço   •   Ctrl+Y");
        ButtonAt(header, "Enquadrar", 309, 6, 84, () => Toggle(() => View.Frame(false)), "F para focar o alvo. Home para ver tudo.");
        ButtonAt(header, "Topo", 394, 6, 58, () => Toggle(() => { View.Align(1); View.Frame(false); }), "Vista superior   •   Num 7");
        ButtonAt(header, "3D", 453, 6, 44, () => Toggle(View.Perspective), "Restaurar o ângulo inicial");
        projection = ButtonAt(header, "Persp", 498, 6, 64, () => Toggle(() => View.Align(-1)), "Alternar projeção   •   Num 5");
        grid = ButtonAt(header, "Grade", 575, 6, 63, () => Toggle(() => View.Grid = !View.Grid), "Mostrar a grade   •   G");
        var shading = header.Add(new ModelingChoice(144, ["Iluminado", "Arestas", "Cores", "Normais"]), w - 252, 8);
        shading.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        shading.SelectedIndexChanged += (_, _) => Toggle(() =>
        {
            View.Clean = false;
            View.Shading = shading.SelectedIndex switch
            {
                1 => SceneShading.ShadedWire,
                2 => SceneShading.Albedo,
                3 => SceneShading.Normals,
                _ => SceneShading.Shaded
            };
        });
        clean = ButtonAt(header, "Prévia", w - 101, 6, 92, () => Toggle(() => View.Clean = !View.Clean), "Ocultar controles   •   P");
        clean.Anchor = AnchorStyles.Top | AnchorStyles.Right;

        var side = this.Add(new Panel { BackColor = Body, AutoScroll = true, Size = new(Sidebar, h - 113) }, x, 41);
        side.Anchor = AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom;
        Thumbnail = side.Add(new ScatterPreview(project, document, warp), 13, 101);
        Inspector(side);
        Selector = this.Add(new ScatterSelector(View, side.Size), x, 41);
        Sources.Click += (_, _) => Selector.Open(Sources);
        Targets.Click += (_, _) => Selector.Open(Targets);
        Selector.VisibleChanged += (_, _) => side.Visible = !Selector.Visible;
        status = this.Add(Caption("", w - 240, 26, Sub, 12), 10, h - 72);
        status.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        stats = this.Add(Caption("", 216, 26, Sub, 12), w - 225, h - 72);
        stats.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        stats.TextAlign = ContentAlignment.MiddleRight;
        var footer = this.Add(new Panel { BackColor = Bar, Size = new(w, 45) }, 0, h - 45);
        footer.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        footer.Add(Caption("Grupo", 54, 27, Sub, 12), 11, 8);
        name = footer.Add(Input("Pintura de objetos", w - 635), 60, 11);
        name.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        name.MaxLength = 256; name.BackColor = Field;
        clear = ButtonAt(footer, "Limpar pintura", w - 563, 9, 118, () => Toggle(Document.Clear),
            "Remover todas as cópias desta sessão. Pode ser desfeito.");
        var count = footer.Add(Caption("", 175, 27, Fore, 12), w - 435, 9);
        count.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        count.TextAlign = ContentAlignment.MiddleCenter;
        var cancel = ButtonAt(footer, "Cancelar", w - 249, 9, 96, CancelEdit, "Descartar a prévia");
        accept = ButtonAt(footer, "Aplicar grupo", w - 152, 9, 142, () => _ = Confirm(), "Adicionar em uma ação   •   Ctrl+Enter");
        clear.Anchor = cancel.Anchor = accept.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        accept.BackColor = Chosen; accept.Font = Face(12, true);
        void Update()
        {
            Sync();
            count.Text = $"{Document.Count:N0}  /  {Document.Capacity:N0} cópias";
        }
        View.Changed += Update;
        View.ChangeRadius += ResizeBrush;
        Update();
        Shown += (_, _) => View.Focus();
        FormClosing += (_, e) =>
        {
            if (saving && DialogResult != DialogResult.OK) { e.Cancel = true; return; }
            if (DialogResult == DialogResult.None && Document.Count > 0 &&
                MessageBox.Show(this, "Descartar a pintura ainda não aplicada?", "Pincel de objetos",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                e.Cancel = true;
        };
    }

    static void Active(Button button, bool active) => button.BackColor = active ? Chosen : Normal;
    void Toggle(Action action)
    {
        if (saving || View.InGesture) return;
        action(); View.RefreshView(); View.Focus();
    }
    internal void Tool(ScatterTool tool) => Toggle(() => { View.Tool = tool; View.Clean = false; });
    void History(bool forward) => Toggle(() => Document.History(forward));

    void Sync()
    {
        if (syncing || saving) return;
        syncing = true;
        try
        {
            undo.Enabled = Document.CanUndo; redo.Enabled = Document.CanRedo;
            accept.Enabled = clear.Enabled = Document.Count != 0 && !View.InGesture && View.Ready;
            projection.Text = View.Orthographic ? "Orto" : "Persp";
            Active(projection, View.Orthographic);
            Active(clean, View.Clean); Active(grid, View.Grid);
            Active(pickSource, View.Tool == ScatterTool.SampleSource);
            Active(pickSurface, View.Tool == ScatterTool.SampleSurface);
            for (int i = 0; i < tools.Length; i++) Active(tools[i], (int)View.Tool == i && !View.Clean);
            if (View.Ready)
            {
                Thumbnail.Choose(View.Brush.Source);
                if (!measured) { measured = true; FitSource(); }
            }
            stats.Text = $"{View.Triangles:N0} triângulos   •   {View.Batches:N0} lotes";
            status.ForeColor = Document.Notice != "" || !View.Ready ? Warn : Sub;
            status.Text = View.Status;
        }
        finally { syncing = false; }
    }

    internal async Task Confirm()
    {
        if (saving || View.InGesture || Document.Count == 0) return;
        try
        {
            saving = true;
            Enabled = false; UseWaitCursor = true;
            status.Text = "Verificando o grupo e o projeto…";
            await apply(name.Text);
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            Enabled = true;
            status.ForeColor = Warn; status.Text = ex.Message;
            MessageBox.Show(this, ex.Message, "Pincel de objetos", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { saving = false; Enabled = true; UseWaitCursor = false; }
    }

    internal void CancelEdit()
    {
        if (saving) return;
        View.CancelGesture();
        DialogResult = DialogResult.Cancel;
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (Selector.Opened) return Selector.Key(keyData) || base.ProcessCmdKey(ref msg, keyData);
        if (keyData == Keys.Escape && View.InGesture) { View.CancelGesture(); return true; }
        if (saving || View.InGesture) return base.ProcessCmdKey(ref msg, keyData);
        if (keyData == (Keys.Control | Keys.Enter)) { _ = Confirm(); return true; }
        if (ActiveControl is TextBoxBase or ModelingChoice or ModelingNumber or ScatterChoice || name.ContainsFocus)
            return base.ProcessCmdKey(ref msg, keyData);
        return Shortcut(keyData) || base.ProcessCmdKey(ref msg, keyData);
    }

    internal bool Shortcut(Keys key)
    {
        switch (key)
        {
            case Keys.Control | Keys.Z: History(false); break;
            case Keys.Control | Keys.Y:
            case Keys.Control | Keys.Shift | Keys.Z: History(true); break;
            case Keys.Q: Tool(ScatterTool.Pan); break;
            case Keys.B: Tool(ScatterTool.Paint); break;
            case Keys.E: Tool(ScatterTool.Erase); break;
            case Keys.I: Tool(ScatterTool.SampleSource); break;
            case Keys.T: Tool(ScatterTool.SampleSurface); break;
            case Keys.P: clean.PerformClick(); break;
            case Keys.G: grid.PerformClick(); break;
            case Keys.F: Toggle(() => View.Frame(false)); break;
            case Keys.Home: Toggle(() => View.Frame(true)); break;
            case Keys.NumPad7: Toggle(() => View.Align(1)); break;
            case Keys.NumPad1: Toggle(() => View.Align(2)); break;
            case Keys.NumPad3: Toggle(() => View.Align(0)); break;
            case Keys.NumPad5: projection.PerformClick(); break;
            case Keys.OemOpenBrackets: ResizeBrush(1 / 1.15f); break;
            case Keys.OemCloseBrackets: ResizeBrush(1.15f); break;
            case Keys.Escape: Tool(ScatterTool.Paint); break;
            default: return false;
        }
        return true;
    }
}
