// SPDX-License-Identifier: MIT
using System.Numerics;
using static Somnium.Windows.ModelingEditor;

namespace Somnium.Windows;

internal sealed partial class SplineEditor : Form
{
    static readonly Color Body = Hex("#383838"), Bar = Hex("#414141"), Field = Hex("#252525"),
        Normal = Hex("#505050"), Chosen = Hex("#40668c"), Fore = Hex("#e4e4e4"), Sub = Hex("#c0c3c6");
    internal readonly SplineViewport View;
    internal readonly SplineDocument Document;
    readonly SplineSource source;
    readonly JsonObject project;
    readonly Func<SplineSave, Task> commit;
    readonly string sceneId;
    readonly JsonObject[] entities, pictures;
    readonly Button undo, redo, grid, snap, mesh, controls, frames, preview;
    readonly Button[] tools = new Button[4], tabs = new Button[3];
    readonly Panel[] pages = new Panel[3];
    readonly Label status;
    readonly TextBox fileName;
    readonly ModelingChoice destination;
    readonly List<SplineOutput> outputs = [];
    bool syncing, saving;
    public SplineOutput Saved { get; private set; }

    public SplineEditor(SplineSource opened, JsonObject project, JsonObject scene, string current, bool warp, Func<SplineSave, Task> onCommit)
    {
        source = opened;
        this.project = project;
        sceneId = scene.S("id");
        commit = onCommit;
        entities = scene.Objects("entities").ToArray();
        pictures = project.Objects("assets").Where(a => a.S("kind") == "image").ToArray();
        Document = new(opened.Curve);
        Text = "Curvas Bézier 3D   •   Somnium";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false; MinimizeBox = false;
        BackColor = Field; ForeColor = Fore; Font = Face(13);
        AutoScaleMode = AutoScaleMode.None;
        MinimumSize = new(1010, 636);
        var bounds = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new(Math.Min(1290, bounds.Width - 60), Math.Min(800, bounds.Height - 70));
        int w = ClientSize.Width, h = ClientSize.Height;
        const int inspector = 322;
        int x = w - inspector;
        View = this.Add(new SplineViewport(Document, warp) { Size = new(x - 1, h - 185) }, 0, 76);
        View.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom;
        var header = this.Add(new Panel { Size = new(w, 40), BackColor = Bar }, 0, 0);
        header.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
        ButtonAt(header, "Abrir GLB…", 8, 6, 89, OpenFile, "Abrir uma curva da Somnium   •   Ctrl+O");
        ButtonAt(header, "Exportar GLB", 99, 6, 104, ExportFile, "Salvar arquivo independente   •   Ctrl+Shift+S");
        undo = IconButton(header, "Undo", "", 215, 6, 34, () => History(false), "Desfazer   •   Ctrl+Z");
        redo = IconButton(header, "Redo", "", 250, 6, 34, () => History(true), "Refazer   •   Ctrl+Y");
        tools[0] = IconButton(header, "Move", "Mover", 299, 6, 79, () => SetTool(SplineTool.Move), "Mover um ponto ou uma alça   •   W");
        tools[1] = ButtonAt(header, "+ Ponto", 379, 6, 67, () => SetTool(SplineTool.Add), "Clicar para adicionar um ponto   •   A");
        tools[2] = IconButton(header, "Pan", "", 447, 6, 35, () => SetTool(SplineTool.Pan), "Navegar   •   Q");
        tools[3] = IconButton(header, "Paint", "Traçar", 483, 6, 88, () => SetTool(SplineTool.Draw), "Desenhar uma curva à mão livre   •   D");
        header.Add(Caption("Plano", 49, 25, Sub, 12), 589, 7);
        var plane = header.Add(new ModelingChoice(123, ["Solo    XZ", "Tela", "Frente    XY", "Lateral    YZ"]), 634, 8);
        plane.SelectedIndexChanged += (_, _) => Toggle(() => View.Plane = (SplinePlane)plane.SelectedIndex);
        var viewMode = header.Add(new ModelingChoice(114, ["Iluminado", "Cores", "Normais", "UV", "Aramado"]), w - 211, 8);
        viewMode.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        viewMode.SelectedIndexChanged += (_, _) =>
        {
            DrawFlags[] flags = [0, DrawFlags.Albedo, DrawFlags.Normals, DrawFlags.UV, DrawFlags.Wireframe];
            Toggle(() => View.Display = flags[viewMode.SelectedIndex]);
        };
        preview = ButtonAt(header, "Prévia", w - 89, 6, 81, () => Toggle(() => View.Clean = !View.Clean), "Ocultar controles   •   P");
        preview.Anchor = AnchorStyles.Top | AnchorStyles.Right;

        var toolbar = this.Add(new Panel { Size = new(x - 1, 34), BackColor = Body }, 0, 41);
        toolbar.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        grid = ButtonAt(toolbar, "Grade", 8, 4, 57, () => Toggle(() => View.Grid = !View.Grid), "G");
        snap = ButtonAt(toolbar, "Encaixe", 66, 4, 68, () => Toggle(() => View.Snap = !View.Snap), "S ou Ctrl durante o arraste");
        var step = toolbar.Add(new ModelingChoice(71, ["0,01", "0,05", "0,1", "0,25", "0,5", "1", "2", "5"]), 136, 5);
        step.SelectedIndex = 3;
        step.SelectedIndexChanged += (_, _) =>
        {
            float[] units = [.01f, .05f, .1f, .25f, .5f, 1, 2, 5];
            Toggle(() => View.Step = units[step.SelectedIndex]);
        };
        mesh = ButtonAt(toolbar, "Malha", 221, 4, 61, () => Toggle(() => View.ShowMesh = !View.ShowMesh));
        controls = ButtonAt(toolbar, "Curva", 283, 4, 60, () => Toggle(() => View.ControlsVisible = !View.ControlsVisible));
        frames = ButtonAt(toolbar, "Orientação", 344, 4, 88, () => Toggle(() =>
        {
            View.FramesVisible = !View.FramesVisible;
            if (View.FramesVisible) View.ControlsVisible = true;
        }), "Exibir os eixos transversais ao longo da curva");
        var focus = ButtonAt(toolbar, "Focar", x - 142, 4, 64, () => View.Frame(false), "Enquadrar seleção   •   F");
        var all = ButtonAt(toolbar, "Tudo", x - 76, 4, 65, () => View.Frame(true), "Enquadrar curva   •   Home");
        focus.Anchor = all.Anchor = AnchorStyles.Right | AnchorStyles.Top;

        var tabsBar = this.Add(new Panel { Size = new(inspector, 34), BackColor = Body }, x, 41);
        tabsBar.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        string[] labels = ["Pontos", "Perfil", "Percurso"];
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            tabs[i] = ButtonAt(tabsBar, labels[i], 5 + 104 * i, 4, 103, () => Page(k));
            pages[i] = this.Add(new Panel { BackColor = Body, AutoScroll = true, Size = new(inspector, h - 148) }, x, 76);
            pages[i].Anchor = AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom;
        }
        SetupTransport(View.Width, h - 108);
        status = this.Add(Caption("", w - 18, 26, Sub, 12), 9, h - 71);
        status.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        var footer = this.Add(new Panel { BackColor = Bar, Size = new(w, 45) }, 0, h - 45);
        footer.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        footer.Add(Caption("Nome", 46, 27, Sub, 12), 11, 8);
        fileName = footer.Add(Input(source.Name, w - 708), 59, 11);
        fileName.MaxLength = 252; fileName.BackColor = Field;
        fileName.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        var label = footer.Add(Caption("Destino", 60, 27, Sub, 12), w - 628, 8);
        label.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        var destinations = new List<string>();
        void Option(SplineOutput output, string title) { outputs.Add(output); destinations.Add(title); }
        Option(SplineOutput.Scene, "Criar malha e novo objeto na cena");
        Option(SplineOutput.Library, "Criar apenas o GLB da curva");
        if (source.Resource != "") Option(SplineOutput.Update,
            $"Atualizar curva original   ·   {source.References} {(source.References == 1 ? "vínculo" : "vínculos")}");
        if (entities.Length > 0)
        {
            Option(SplineOutput.Scatter, "Distribuir cópias visuais pela curva");
            Option(SplineOutput.Animate, "Criar trajetória no objeto escolhido");
        }
        destination = footer.Add(new ModelingChoice(330, destinations.ToArray()), w - 561, 10);
        destination.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        if (source.Resource != "") destination.SelectedIndex = outputs.IndexOf(SplineOutput.Update);
        var cancel = ButtonAt(footer, "Cancelar", w - 212, 9, 90, Close);
        var apply = ButtonAt(footer, "Aplicar", w - 119, 9, 108, Confirm, "Aplicar ao projeto   •   Ctrl+Enter");
        cancel.Anchor = apply.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        apply.BackColor = Chosen; apply.Font = Face(12, true);
        SetupKnots(); SetupShape(); SetupPath(current);
        destination.SelectedIndexChanged += (_, _) =>
        {
            if (syncing) return;
            bool scatter = Target == SplineOutput.Scatter;
            View.Markers = scatter;
            if (scatter || Target == SplineOutput.Animate) Page(2);
            View.RefreshCurve();
        };
        View.Changed += Sync;
        Page(0); Sync();
        if (source.Note != "") status.Text = source.Note;
        Shown += (_, _) => View.Focus();
        FormClosing += (_, e) =>
        {
            if (saving && DialogResult != DialogResult.OK) { e.Cancel = true; return; }
            if (DialogResult != DialogResult.OK && Document.Changed &&
                MessageBox.Show(this, "Descartar as alterações da curva que ainda não foram aplicadas ao projeto?", "Curvas",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) e.Cancel = true;
        };
    }

    internal SplineOutput Target => outputs[destination.SelectedIndex];
    static void Active(Button button, bool active) => button.BackColor = active ? Chosen : Normal;
    void Toggle(Action action)
    {
        action(); View.RefreshCurve(); View.Focus();
    }
    internal void Page(int index)
    {
        for (int i = 0; i < pages.Length; i++)
        {
            Active(tabs[i], i == index); pages[i].Visible = i == index;
        }
        if (Visible) View.Focus();
    }
    internal void SetTool(SplineTool tool)
    {
        View.CancelGesture();
        View.Tool = tool; View.Clean = false; View.ControlsVisible = true;
        View.RefreshCurve(); View.Focus();
    }
    void History(bool forward)
    {
        Stop(); View.CancelGesture(); Document.History(forward); View.RefreshCurve(); View.Focus();
    }
    internal void Sync()
    {
        if (syncing) return;
        syncing = true;
        try
        {
            undo.Enabled = Document.CanUndo; redo.Enabled = Document.CanRedo;
            Active(grid, View.Grid); Active(snap, View.Snap); Active(mesh, View.ShowMesh);
            Active(controls, View.ControlsVisible); Active(frames, View.FramesVisible); Active(preview, View.Clean);
            for (int i = 0; i < tools.Length; i++) Active(tools[i], (int)View.Tool == i);
            SyncKnots(); SyncShape(); SyncPath(); UpdateTime();
            status.ForeColor = Document.Notice == "" ? Sub : Warn;
            status.Text = View.Status != "" ? View.Status : View.Clean ? "Prévia   •   Pressione P para voltar à edição."
                : View.Tool == SplineTool.Add ? "Clique no plano para acrescentar um ponto ou na curva para subdividir um segmento."
                : View.Tool == SplineTool.Draw ? "Arraste para substituir o traçado. Solte perto do início para fechar a curva. Segure Shift para estender uma curva aberta."
                : Target == SplineOutput.Scatter ? "A prévia indica as posições das cópias. O objeto de origem permanece na cena."
                : Target == SplineOutput.Animate ? "Espaço reproduz a prévia. A trajetória ficará disponível no editor de animação do objeto."
                : "Arraste os pontos ou os losangos das tangentes. Segure Ctrl para encaixar e Shift para ajuste fino. Esc cancela o gesto.";
        }
        finally { syncing = false; }
    }
    internal bool Edit(Func<SplineState, SplineState> action, bool frame = false)
    {
        if (syncing || saving || View.InGesture) return false;
        bool ok = Document.Apply(action);
        if (ok && frame) View.Frame(true);
        else View.RefreshCurve();
        return ok;
    }

    void OpenFile()
    {
        using var dialog = new OpenFileDialog { Title = "Abrir curva da Somnium", Filter = "Curva em GLB|*.glb" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var curve = SplineFile.Open(dialog.FileName);
            Stop();
            if (!Edit(_ => new(curve, 0), true)) return;
            fileName.Text = Path.GetFileNameWithoutExtension(dialog.FileName);
            destination.SelectedIndex = 0;
            Page(0); SetTool(SplineTool.Move);
        }
        catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or IOException or UnauthorizedAccessException
            or JsonException or ArgumentException or FormatException or OverflowException)
        { Error(ex.Message); }
    }
    void ExportFile()
    {
        try
        {
            using var dialog = new SaveFileDialog
            {
                Title = "Exportar curva",
                Filter = "glTF 2.0 binário|*.glb",
                DefaultExt = "glb",
                FileName = ModelingSave.FileName(fileName.Text),
                OverwritePrompt = true
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            SplineFile.Export(Document.Path, dialog.FileName);
            status.Text = "Curva exportada   •   " + dialog.FileName;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException) { Error(ex.Message); }
    }
    void Error(string reason)
    {
        status.ForeColor = Warn; status.Text = reason;
        MessageBox.Show(this, reason, "Curvas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    internal async void Confirm()
    {
        if (saving || View.InGesture) return;
        var target = Target;
        var selected = entities.FirstOrDefault(e => e.S("id") == View.Placement.EntityId);
        string warning = target switch
        {
            SplineOutput.Update when source.References > 1 => $"Atualizar a curva em todos os {source.References} vínculos do GLB original?",
            SplineOutput.Animate when selected?["animator"] != null =>
                "Substituir as trilhas de movimento do objeto e ajustar as outras chaves à nova duração?",
            _ => ""
        };
        if (warning != "" && MessageBox.Show(this, warning, "Curvas", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        try
        {
            var name = ModelingSave.FileName(fileName.Text);
            Stop(); saving = true; Enabled = false; UseWaitCursor = true;
            status.Text = "Gerando a geometria e verificando o projeto…";
            await commit(new(Document.Path, name, target, sceneId, Id(), source.Resource, View.Placement));
            Saved = target; DialogResult = DialogResult.OK;
        }
        catch (Exception ex) { Enabled = true; Error(ex.Message); }
        finally { saving = false; Enabled = true; UseWaitCursor = false; }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && View.InGesture) { View.CancelGesture(); return true; }
        if (View.InGesture || saving) return base.ProcessCmdKey(ref msg, keyData);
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
        if (key is Keys.NumPad1 or Keys.NumPad3 or Keys.NumPad7)
        {
            View.Align(key == Keys.NumPad1 ? 2 : key == Keys.NumPad3 ? 0 : 1, (keyData & Keys.Control) != 0);
            return true;
        }
        switch (keyData)
        {
            case Keys.Control | Keys.Z: History(false); break;
            case Keys.Control | Keys.Y:
            case Keys.Control | Keys.Shift | Keys.Z: History(true); break;
            case Keys.Q: SetTool(SplineTool.Pan); break;
            case Keys.W: SetTool(SplineTool.Move); break;
            case Keys.A: SetTool(SplineTool.Add); break;
            case Keys.D: SetTool(SplineTool.Draw); break;
            case Keys.F: View.Frame(false); break;
            case Keys.Home: View.Frame(true); break;
            case Keys.NumPad5: View.Align(-1, false); break;
            case Keys.G: grid.PerformClick(); break;
            case Keys.S: snap.PerformClick(); break;
            case Keys.P: preview.PerformClick(); break;
            case Keys.Space: Play(); break;
            case Keys.Escape: if (View.Clean) preview.PerformClick(); else SetTool(SplineTool.Move); break;
            case Keys.Delete: Edit(s => s.Remove()); break;
            case Keys.Insert: SplitSelected(); break;
            case Keys.PageUp: Next(-1); break;
            case Keys.PageDown: Next(1); break;
            default: return false;
        }
        return true;
    }
}
