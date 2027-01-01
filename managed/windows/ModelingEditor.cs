// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class ModelingEditor : Form
{
    static readonly Color Body = Hex("#383838"), Bar = Hex("#414141"), Field = Hex("#252525"),
        Normal = Hex("#505050"), Chosen = Hex("#40668c"), Fore = Hex("#e4e4e4"), Sub = Hex("#c0c3c6");
    static readonly string[] LevelNames = ["Objeto", "Vértice", "Aresta", "Face"];
    static readonly string[] Tools = ["Navegar", "Mover", "Girar", "Escalar", "Extrudar", "Recuar", "Pincel"];
    static readonly string[] KeysByTool = ["Q", "W", "E", "R", "T", "B", "C"];
    internal readonly ModelingViewport View;
    internal readonly ModelingDocument Document;
    readonly ModelingSource source;
    readonly Func<ModelingSave, Task> commit;
    readonly string scene, entity;
    readonly bool assignedMaterial;
    readonly Button undo, redo, grid, snap, lines, through, normals, projection, preview, currentColor, apply;
    readonly Button[] modes = new Button[4], tools = new Button[7], tabs = new Button[3];
    readonly Panel[] pages = new Panel[3];
    readonly List<ModelingTarget> targets = [];
    readonly TextBox fileName;
    readonly Label status;
    readonly ModelingChoice destination;
    bool applying;
    public ModelingTarget SavedTarget { get; private set; }

    public ModelingEditor(ModelingSource loaded, string sceneId, JsonObject? current, bool warp, Func<ModelingSave, Task> onCommit)
    {
        source = loaded; scene = sceneId; entity = current.S("id"); commit = onCommit;
        assignedMaterial = current?["mesh"]?["material"] != null || current?["mesh"]?["sheet"] != null;
        Document = new(ModelingState.Start(source.Mesh));
        Text = "Modelagem 3D   •   Somnium";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        BackColor = Field;
        ForeColor = Fore;
        Font = Face(13);
        AutoScaleMode = AutoScaleMode.None;
        MinimumSize = new(996, 614);
        var screen = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new(Math.Min(1290, screen.Width - 60), Math.Min(818, screen.Height - 70));
        int w = ClientSize.Width, h = ClientSize.Height;
        const int inspector = 307;
        int x = w - inspector;
        View = this.Add(new ModelingViewport(Document, warp) { Size = new(x - 48, h - 148) }, 47, 76);
        View.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom;
        var header = this.Add(new Panel { BackColor = Bar, Size = new(w, 40) }, 0, 0);
        header.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        ButtonAt(header, "Abrir…", 9, 6, 71, OpenFile, "Abrir arquivo OBJ, GLB ou glTF   •   Ctrl+O");
        ButtonAt(header, "Exportar GLB", 82, 6, 104, ExportFile, "Exportar uma cópia independente   •   Ctrl+Shift+S");
        undo = IconButton(header, "Undo", "", 198, 6, 33, () => History(false), "Desfazer   •   Ctrl+Z");
        redo = IconButton(header, "Redo", "", 232, 6, 33, () => History(true), "Refazer   •   Ctrl+Y");
        for (int i = 0; i < modes.Length; i++)
        {
            int k = i;
            string hint = LevelNames[i] + "   •   " + (i + 1);
            modes[i] = IconButton(header, ((ModelingMode)i).ToString(), LevelNames[i], 288 + i * 99, 6, 98,
                () => { View.SetMode((ModelingMode)k); View.Focus(); }, hint);
        }
        var display = header.Add(Combo(125, ["Iluminado", "Cores", "Normais", "UV", "Aramado"]), w - 215, 8);
        display.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        display.SelectedIndexChanged += (_, _) =>
        {
            DrawFlags[] flags = [0, DrawFlags.Albedo, DrawFlags.Normals, DrawFlags.UV, DrawFlags.Wireframe];
            View.Display = flags[display.SelectedIndex]; View.RefreshView(); View.Focus();
        };
        preview = ButtonAt(header, "Prévia", w - 84, 6, 75, () => Toggle(() => View.Clean = !View.Clean),
            "Ocultar a grade e os controles   •   Espaço");
        preview.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        var toolbar = this.Add(new Panel { BackColor = Body, Size = new(x - 1, 34) }, 0, 41);
        toolbar.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        grid = ButtonAt(toolbar, "Grade", 8, 4, 55, () => Toggle(() => View.Grid = !View.Grid), "Ativar grade   •   G");
        snap = ButtonAt(toolbar, "Encaixe", 64, 4, 66, () => Toggle(() => View.Snap = !View.Snap),
            "Encaixar na grade, a 15° ou 10%   •   S ou segure Ctrl");
        var gridStep = toolbar.Add(Combo(70, ["0,01", "0,05", "0,1", "0,25", "0,5", "1", "2", "5"]), 132, 5);
        gridStep.SelectedIndex = 2;
        gridStep.SelectedIndexChanged += (_, _) =>
        {
            float[] steps = [.01f, .05f, .1f, .25f, .5f, 1, 2, 5];
            View.Step = steps[gridStep.SelectedIndex]; View.RefreshView(); View.Focus();
        };
        lines = ButtonAt(toolbar, "Linhas", 216, 4, 60, () => Toggle(() => View.Wire = !View.Wire), "Mostrar as arestas da malha");
        through = ButtonAt(toolbar, "Raio X", 277, 4, 60, () => Toggle(() => View.Through = !View.Through),
            "Selecionar através da malha por retângulo   •   X");
        normals = ButtonAt(toolbar, "Normais", 338, 4, 70, () => Toggle(() => View.Normals = !View.Normals),
            "Exibir a direção normal de cada face");
        ButtonAt(toolbar, "Focar", 421, 4, 56, () => View.Frame(), "Enquadrar seleção   •   F");
        ButtonAt(toolbar, "Tudo", 478, 4, 53, () => View.Frame(true), "Enquadrar tudo   •   Home");
        projection = ButtonAt(toolbar, "Perspectiva", x - 114, 4, 104, () => View.Align(-1, false), "Trocar projeção   •   Num 5");
        projection.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        var rail = this.Add(new Panel { BackColor = Body, Size = new(46, View.Height) }, 0, 76);
        rail.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom;
        for (int i = 0; i < tools.Length; i++)
        {
            int k = i;
            var b = IconButton(rail, ((ModelingTool)i).ToString(), "", 4, 5 + 45 * i, 38,
                () => SetTool((ModelingTool)k), Tools[i] + "   •   " + KeysByTool[i], 23);
            b.Height = 44;
            b.ImageAlign = ContentAlignment.TopCenter;
            b.Paint += (_, e) => PaintText(e.Graphics, KeysByTool[k], new(0, 26, b.Width, 16), 10, Fore, true,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            tools[i] = b;
        }
        currentColor = ButtonAt(rail, "", 8, 329, 30, () => Page(2), "Cor do pincel");
        currentColor.Height = 19;

        var tabBar = this.Add(new Panel { BackColor = Body, Size = new(inspector, 34) }, x, 41);
        tabBar.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        string[] captions = ["Editar", "Formas", "Cor"];
        for (int i = 0; i < tabs.Length; i++)
        {
            int k = i;
            tabs[i] = ButtonAt(tabBar, captions[i], 5 + i * 99, 4, 98, () => Page(k));
            pages[i] = this.Add(new Panel { BackColor = Body, Size = new(inspector, View.Height), AutoScroll = true }, x, 76);
            pages[i].Anchor = AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom;
        }
        SetupEdit(); SetupShapes(); SetupColor();
        status = this.Add(Caption("", w - 18, 26, Sub, 12), 9, h - 71);
        status.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        var footer = this.Add(new Panel { BackColor = Bar, Size = new(w, 45) }, 0, h - 45);
        footer.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        footer.Add(Caption("Nome", 50, 27, Sub, 12), 11, 8);
        fileName = footer.Add(Input(loaded.Name, w - 704), 59, 11);
        fileName.MaxLength = 252;
        fileName.BackColor = Field;
        fileName.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        var label = footer.Add(Caption("Destino", 60, 27, Sub, 12), w - 625, 8);
        label.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        var options = new List<string>();
        void Option(ModelingTarget target, string title) { targets.Add(target); options.Add(title); }
        Option(ModelingTarget.Create, "Criar recurso e novo objeto na cena");
        if (current != null && !current.B("locked")) Option(ModelingTarget.Assign, "Trocar malha de " + current.S("name"));
        Option(ModelingTarget.Library, "Criar apenas o recurso no projeto");
        if (source.Resource != "") Option(ModelingTarget.Update,
            $"Atualizar GLB original   ·   {source.References} {(source.References == 1 ? "vínculo" : "vínculos")}");
        destination = footer.Add(Combo(330, options.ToArray()), w - 561, 10);
        destination.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        if (targets.Contains(ModelingTarget.Update)) destination.SelectedIndex = targets.IndexOf(ModelingTarget.Update);
        var cancel = ButtonAt(footer, "Cancelar", w - 212, 9, 90, Close);
        cancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        apply = ButtonAt(footer, "Aplicar", w - 119, 9, 108, Confirm, "Aplicar ao projeto   •   Ctrl+Enter");
        apply.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        apply.BackColor = Chosen;
        apply.Font = Face(12, true);
        View.Changed += Sync;
        Page(0);
        Sync();
        if (source.Note != "") status.Text = source.Note;
        Shown += (_, _) => View.Focus();
        FormClosing += (_, e) =>
        {
            if (applying && DialogResult != DialogResult.OK) { e.Cancel = true; return; }
            if (DialogResult != DialogResult.OK && Document.Changed &&
                MessageBox.Show(this, "Descartar as edições que ainda não foram aplicadas ao projeto?", "Modelagem",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) e.Cancel = true;
        };
    }

    internal static Button ButtonAt(Control parent, string text, int x, int y, int width, Action click, string? hint = null)
    {
        var b = parent.Add(Btn(text, width, click, false, hint), x, y);
        b.Height = 27;
        b.Font = Face(12);
        b.ForeColor = Fore;
        b.BackColor = Normal;
        b.FlatAppearance.MouseOverBackColor = Hex("#646464");
        b.FlatAppearance.MouseDownBackColor = Chosen;
        b.Paint += (_, e) =>
        {
            if (b.Enabled) return;
            e.Graphics.Clear(Bar);
            if (b.Image != null) ControlPaint.DrawImageDisabled(e.Graphics, b.Image, (b.Width - b.Image.Width) / 2, (b.Height - b.Image.Height) / 2, Bar);
            else PaintText(e.Graphics, text, b.ClientRectangle, 12, Hex("#9b9b9b"), false, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        return b;
    }

    internal static Button IconButton(Control parent, string icon, string text, int x, int y, int width, Action run, string hint, int pixels = 18)
    {
        var b = ButtonAt(parent, text, x, y, width, run, hint);
        b.AccessibleName = hint;
        b.Image = ModelingIcons.Draw(icon, pixels);
        b.Disposed += (_, _) => b.Image?.Dispose();
        if (text.Length > 0)
        {
            b.ImageAlign = ContentAlignment.MiddleRight;
            b.TextAlign = ContentAlignment.MiddleLeft;
            b.TextImageRelation = TextImageRelation.ImageBeforeText;
        }
        return b;
    }

    static ModelingChoice Combo(int width, string[] labels) => new(width, labels);

    static void Active(Button b, bool active) => b.BackColor = active ? Chosen : Normal;

    internal void Page(int index)
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            Active(tabs[i], index == i);
            pages[i].Visible = index == i;
        }
        if (Visible) View.Focus();
    }

    void Toggle(Action action)
    {
        action(); View.RefreshView(); View.Focus();
    }
    void SetTool(ModelingTool tool)
    {
        View.SetTool(tool);
        if (tool == ModelingTool.Paint) Page(2);
        View.Focus();
    }
    void History(bool forward)
    {
        View.CancelGesture();
        Document.Undo(forward);
        View.SetMode(Document.Current.Mode);
        View.Focus();
    }

    internal void Sync()
    {
        var state = Document.Current;
        undo.Enabled = Document.CanUndo; redo.Enabled = Document.CanRedo;
        Active(grid, View.Grid); Active(snap, View.Snap); Active(lines, View.Wire);
        Active(through, View.Through); Active(normals, View.Normals); Active(preview, View.Clean);
        projection.Text = View.Camera.Ortho ? "Ortográfica" : "Perspectiva";
        for (int i = 0; i < modes.Length; ++i) Active(modes[i], i == (int)state.Mode);
        for (int i = 0; i < tools.Length; ++i) Active(tools[i], i == (int)View.Tool);
        currentColor.BackColor = Color.FromArgb(255, Color.FromArgb(View.Tint));
        UpdateEdit();
        status.ForeColor = Document.Notice != "" ? Warn : Sub;
        status.Text = View.Status != "" ? View.Status : View.Clean
            ? "Prévia   •   Pressione Espaço para voltar à edição."
            : View.Tool switch
            {
                ModelingTool.Extrude => "Extrudar   •   Arraste a seta dourada na direção da normal. Ctrl ativa o encaixe.",
                ModelingTool.Inset => "Recuar   •   Arraste a face para definir o recuo. Cada face terá seu próprio contorno.",
                ModelingTool.Paint => "Pincel   •   Arraste pelas faces para aplicar a cor. Ctrl+Z desfaz a pincelada inteira.",
                _ => "Shift ou Ctrl + clique   Seleção múltipla      •      Arraste no vazio   Seleção retangular      •      Duplo clique   Coplanares      •      Esc   Cancelar gesto"
            };
    }

    internal bool Edit(Func<ModelingState, ModelingState> edit, bool frame = false)
    {
        View.CancelGesture();
        bool ok = Document.Apply(edit);
        if (ok && frame) View.Frame(true);
        else View.RefreshView();
        View.Focus();
        return ok;
    }
    void SelectPart(Func<ModelingState, ModelingState> selection)
    {
        var before = Document.Current;
        try { Document.Select(selection(before)); View.RefreshView(); }
        catch (InvalidDataException ex) { status.ForeColor = Warn; status.Text = ex.Message; }
        View.Focus();
    }

    void OpenFile()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Abrir para modelagem",
            Filter = "Malhas editáveis|*.obj;*.glb;*.gltf;*.fbx|Wavefront OBJ|*.obj|FBX, GLB ou glTF estático|*.fbx;*.glb;*.gltf"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var mesh = ModelingFiles.Open(dlg.FileName, View.Tint, out bool editable);
            Edit(_ => ModelingState.Start(mesh), true);
            fileName.Text = Path.GetFileNameWithoutExtension(dlg.FileName);
            destination.SelectedIndex = 0;
            SetTool(ModelingTool.Move); Page(0);
            if (Path.GetExtension(dlg.FileName).Equals(".obj", StringComparison.OrdinalIgnoreCase))
                status.Text = "OBJ aberto   •   Vértices e faces originais. UV e normais recalculadas. Materiais externos ignorados.";
            else if (!editable)
                status.Text = "Cópia estática importada. Cores por face, sem texturas ou UV originais.";
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or FormatException or UnauthorizedAccessException
            or JsonException or ArgumentException or InvalidOperationException or OverflowException)
        { Error(ex.Message); }
    }

    void ExportFile()
    {
        try
        {
            using var dlg = new SaveFileDialog
            {
                Title = "Exportar malha",
                Filter = "glTF 2.0 binário|*.glb",
                DefaultExt = "glb",
                FileName = ModelingSave.FileName(fileName.Text),
                OverwritePrompt = true
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            byte[] bytes = ModelingFiles.Encode(Document.Current.Mesh);
            ModelInfo.Inspect(bytes);
            File.WriteAllBytes(dlg.FileName, bytes);
            status.Text = "GLB exportado   •   " + dlg.FileName;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException) { Error(ex.Message); }
    }

    void Error(string message)
    {
        status.ForeColor = Warn;
        status.Text = message;
        MessageBox.Show(this, message, "Modelagem", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    async void Confirm()
    {
        if (applying || View.InGesture) return;
        var target = targets[destination.SelectedIndex];
        string warning = target switch
        {
            ModelingTarget.Update when source.References > 1 => $"Atualizar a malha de todos os {source.References} vínculos deste GLB?",
            ModelingTarget.Assign when assignedMaterial => "Ao aplicar o GLB, a malha deixará de usar o material ou a folha de sprites atual. Continuar?",
            _ => ""
        };
        if (warning != "" && MessageBox.Show(this, warning, "Modelagem", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        try
        {
            var name = ModelingSave.FileName(fileName.Text);
            applying = true;
            Enabled = false;
            UseWaitCursor = true;
            status.Text = "Validando a malha e o projeto…";
            await commit(new(Document.Current.Mesh, name, target, scene, target == ModelingTarget.Create ? Id() : entity, source.Resource));
            SavedTarget = target;
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex) { Enabled = true; Error(ex.Message); }
        finally { applying = false; UseWaitCursor = false; Enabled = true; }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && View.InGesture) { View.CancelGesture(); return true; }
        if (View.InGesture || applying) return base.ProcessCmdKey(ref msg, keyData);
        if (keyData == (Keys.Control | Keys.Enter)) { Confirm(); return true; }
        if (keyData == (Keys.Control | Keys.O)) { OpenFile(); return true; }
        if (keyData == (Keys.Control | Keys.Shift | Keys.S)) { ExportFile(); return true; }
        if (ActiveControl is TextBoxBase or ModelingChoice or ModelingNumber || fileName.ContainsFocus)
            return base.ProcessCmdKey(ref msg, keyData);
        return Shortcut(keyData) || base.ProcessCmdKey(ref msg, keyData);
    }

    internal bool Shortcut(Keys keyData)
    {
        var key = keyData & Keys.KeyCode;
        bool reverse = (keyData & Keys.Control) != 0;
        if (key is Keys.NumPad1 or Keys.NumPad3 or Keys.NumPad7)
        {
            View.Align(key == Keys.NumPad1 ? 2 : key == Keys.NumPad3 ? 0 : 1, reverse); return true;
        }
        switch (keyData)
        {
            case Keys.Control | Keys.Z: History(false); break;
            case Keys.Control | Keys.Y:
            case Keys.Control | Keys.Shift | Keys.Z: History(true); break;
            case Keys.Control | Keys.A: SelectAllParts(false); break;
            case Keys.Control | Keys.I: SelectAllParts(true); break;
            case Keys.Control | Keys.D: Edit(s => s.Duplicate()); break;
            case Keys.Delete: Edit(s => s.Remove()); break;
            case Keys.D1: case Keys.D2: case Keys.D3: case Keys.D4: View.SetMode((ModelingMode)(key - Keys.D1)); break;
            case Keys.Q: SetTool(ModelingTool.Pan); break;
            case Keys.W: SetTool(ModelingTool.Move); break;
            case Keys.E: SetTool(ModelingTool.Rotate); break;
            case Keys.R: SetTool(ModelingTool.Scale); break;
            case Keys.T: SetTool(ModelingTool.Extrude); break;
            case Keys.B: SetTool(ModelingTool.Inset); break;
            case Keys.C: SetTool(ModelingTool.Paint); break;
            case Keys.F: View.Frame(); break;
            case Keys.Home: View.Frame(true); break;
            case Keys.NumPad5: View.Align(-1, false); break;
            case Keys.G: grid.PerformClick(); break;
            case Keys.S: snap.PerformClick(); break;
            case Keys.X: through.PerformClick(); break;
            case Keys.Space: preview.PerformClick(); break;
            case Keys.Escape: if (View.Clean) preview.PerformClick(); else SelectPart(s => s.Pick(-1, false)); break;
            default: return false;
        }
        return true;
    }
}
