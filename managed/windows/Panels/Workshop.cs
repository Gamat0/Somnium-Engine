// SPDX-License-Identifier: MIT
using System.Numerics;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    string toolFingerprint = "";
    string[] extensionPaths = [];
    void ExtensionMenu()
    {
        var items = new List<(string, Action)> { ("Gerenciar extensões C#…", () => OpenWorkshop()) };
        if (project.A("editorTools").Count > 0)
        {
            if (project.A("editorTools").ToJsonString() == toolFingerprint)
            {
                foreach (string path in extensionPaths) items.Add((path, () => OpenWorkshop(path)));
            }
            else items.Add(("Carregar comandos do projeto", () => Run("Lendo atributos de editor…", async () =>
            {
                using var session = new NativeSession();
                var result = await session.InspectToolsAsync(project.A("editorTools"));
                if (!result.B("ok"))
                {
                    foreach (var d in result.Objects("diagnostics")) Log(ScriptIssue.From(d).ToString(), true);
                    return;
                }
                IndexTools(result);
                if (!IsDisposed) BeginInvoke(ExtensionMenu);
            })));
        }
        MenuAt(items);
    }
    void IndexTools(JsonObject result)
    {
        extensionPaths = result.Objects("commands").Select(c => c.S("path")).ToArray();
        toolFingerprint = project.A("editorTools").ToJsonString();
    }
    void OpenWorkshop(string path = "")
    {
        if (!CanEdit) return;
        using var form = new Workshop(this, path);
        if (form.ShowDialog(this) == DialogResult.OK) AcceptTools(form);
    }
    void AcceptTools(Workshop form)
    {
        var files = form.Sources;
        var output = form.Output;
        bool changed = !JsonNode.DeepEquals(project.A("editorTools"), files);
        if (changed || output != null) Change(() =>
        {
            if (changed)
            {
                if (files.Count == 0) project.Remove("editorTools"); else project["editorTools"] = files;
            }
            if (output == null) return;
            int index = scene.GetElementIndex();
            scene = output["scene"]!.DeepClone().AsObject();
            project.A("scenes")[index] = scene;
            var ids = output.A("selection").Select(x => x!.ToString()).ToList();
            inspectLocked = false; selectedAsset = materialId = "";
            string primary = ids.LastOrDefault() ?? "";
            RestoreSelection(ids, primary, primary);
            hiddenDirty = true; previewKey = "";
        });
        if (form.Analysis != null && form.Analysis.B("ok")) IndexTools(form.Analysis);
        if (output == null)
        {
            Log(changed ? "Extensões atualizadas no projeto." : "Menu de extensões carregado."); return;
        }
        foreach (var line in output.A("messages")) Log(line!.ToString());
        FinishSelecting(); if (selection.Count > 0) { ViewTab(false); FocusSelection(); }
        Log("Comando aplicado. Ctrl+Z desfaz a operação.");
    }

    sealed partial class Workshop : Form
    {
        readonly Studio studio;
        readonly string requested;
        readonly DockSurface bar = new(), labels = new(), gutter = new(), status = new();
        readonly ListBox files = List(), commands = List(), issues = List();
        readonly Panel options = new() { AutoScroll = true, BackColor = Chrome.Body };
        readonly Panel middle = new() { BackColor = Chrome.Field };
        readonly DirectView preview = new();
        readonly List<ScriptSource> sources;
        readonly Dictionary<string, ScriptCodeBox> buffers = [];
        readonly List<ScriptIssue> diagnostics = [];
        readonly Dictionary<string, Func<JsonNode>> fields = [];
        readonly Button testButton, applyButton;
        string note = "Revise o código antes de executar uma extensão.", summary = "", loaded = "";
        bool failed, working, ready, allowClose;
        NativeSession? worker;
        SceneRenderer? renderer;
        JsonObject? focus;
        public JsonObject? Analysis { get; private set; }
        public JsonObject? Output { get; private set; }
        public JsonArray Sources => new(sources.Select(f =>
        {
            string body = buffers[f.Id].Text;
            return (JsonNode)(body.ReplaceLineEndings("\n") == f.Code.ReplaceLineEndings("\n") ? f : f with { Code = body }).ToJson();
        }).ToArray());
        public int ActionCount => commands.Items.Count;
        public bool CanApply => Output != null && applyButton.Enabled;
        ScriptCodeBox? Editor => buffers.GetValueOrDefault(loaded);
        JsonObject? Current => Analysis?.Objects("commands").ElementAtOrDefault(commands.SelectedIndex);
        static ListBox List() => new()
        {
            BackColor = Chrome.Body,
            ForeColor = Chrome.Light,
            Font = Face(13),
            IntegralHeight = false,
            BorderStyle = BorderStyle.None,
            HorizontalScrollbar = true
        };
        public Workshop(Studio app, string initial)
        {
            studio = app; requested = initial;
            sources = app.project.Objects("editorTools").Select(ScriptSource.Read).ToList();
            Font = Face(13); ForeColor = Chrome.Text; BackColor = Chrome.Black; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent; AutoScaleMode = AutoScaleMode.None; KeyPreview = true;
            Text = "Extensões do editor   /   " + app.project.S("name") + "   •   Somnium";
            MinimumSize = new Size(950, 605); ClientSize = new Size(1170, 710);
            testButton = Btn("Executar prévia", 125, () => _ = PreviewAsync(), true);
            applyButton = Btn("Aplicar à cena", 126, () => End(true), false);
            testButton.Enabled = applyButton.Enabled = false;
            Controls.Add(labels);
            labels.Controls.AddRange([bar, files, commands, middle, issues, options, preview, status, testButton, applyButton]);
            middle.Controls.Add(gutter);
            foreach (var p in new[] { bar, labels, status, gutter }) p.Report = e => Notice(e.Message, true);
            bar.Render = PaintBar; labels.Render = PaintLabels; status.Render = PaintStatus;
            gutter.Render = s => Editor?.DrawNumbers(s.G, s.Bounds, diagnostics.Where(i => i.File == files.Text));
            files.SelectedIndexChanged += (_, _) => SwitchFile();
            commands.SelectedIndexChanged += (_, _) => ReadOptions();
            issues.DoubleClick += (_, _) =>
            {
                if (issues.SelectedIndex < 0) return;
                var d = diagnostics[issues.SelectedIndex]; int i = sources.FindIndex(f => f.Name == d.File);
                if (i >= 0) { files.SelectedIndex = i; Editor?.Locate(d.Line, d.Column, d.Length); }
            };
            preview.Paint += (_, _) => { if (renderer != null) DrawPreview(); };
            FormClosing += (_, e) =>
            {
                if (allowClose) return;
                if (working) { worker?.Dispose(); e.Cancel = true; Notice("Comando interrompido."); return; }
                if (!JsonNode.DeepEquals(studio.project.A("editorTools"), Sources) &&
                    MessageBox.Show(this, "Descartar as alterações nas extensões?", "Somnium", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                        MessageBoxDefaultButton.Button2) != DialogResult.Yes) e.Cancel = true;
            };
            KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Escape) { Close(); }
                else if (working) return;
                else if (e.Control && e.KeyCode == Keys.S) End(false);
                else if (e.Control && e.KeyCode == Keys.Enter) _ = CompileAsync();
                else if (e.Control && e.KeyCode is Keys.Z or Keys.Y && Editor?.Focused == true) Editor.Replay(e.KeyCode == Keys.Y);
                else if (e.KeyCode == Keys.F5 && testButton.Enabled) _ = PreviewAsync();
                else return;
                e.SuppressKeyPress = true;
            };
            foreach (var file in sources) AddBuffer(file);
            if (files.Items.Count > 0) files.SelectedIndex = 0;
            ready = true; Resize += (_, _) => LayoutControls(); LayoutControls();
            Shown += (_, _) =>
            {
                DrawPreview();
                if (!studio.Automated && files.Items.Count > 0) _ = CompileAsync();
            };
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { renderer?.Dispose(); renderer = null; worker?.Dispose(); }
            base.Dispose(disposing);
        }
        const int Side = 193, RightSide = 294, Head = 43, Foot = 26;
        void LayoutControls()
        {
            int w = ClientSize.Width, h = ClientSize.Height, r = w - RightSide, baseY = h - Foot, m = baseY - Head;
            labels.Bounds = ClientRectangle;
            bar.SetBounds(0, 0, w, 37);
            files.SetBounds(1, Head + 18, Side - 2, m / 2 - 23);
            commands.SetBounds(1, Head + m / 2 + 23, Side - 2, m / 2 - 23);
            middle.SetBounds(Side + 2, Head + 18, r - Side - 5, m - 144);
            gutter.SetBounds(0, 0, 45, middle.Height);
            foreach (var buffer in buffers.Values) buffer.SetBounds(46, 0, middle.Width - 46, middle.Height);
            issues.SetBounds(Side + 2, baseY - 98, middle.Width, 97);
            options.SetBounds(r, Head + 18, RightSide - 1, m - 283);
            preview.SetBounds(r + 1, baseY - 236, RightSide - 3, 180);
            testButton.SetBounds(r + 9, baseY - 41, 135, 29);
            applyButton.SetBounds(r + 149, baseY - 41, 135, 29);
            status.SetBounds(0, baseY + 2, w, Foot - 2);
            Invalidate(true);
        }
        void PaintLabels(Sheet s)
        {
            int r = s.W - RightSide, end = s.H - Foot;
            void Label(string title, int x, int y, int w, string icon)
            {
                s.Fill(new(x, y, w, 22), Chrome.Head); s.Icon(icon, x + 6, y + 3, 16);
                s.Label(title, new(x + 27, y, w - 32, 22), Chrome.Light, 12.5f, true);
            }
            Label("Arquivos C#", 1, 39, Side - 2, "script");
            Label("Comandos", 1, Head + (end - Head) / 2 + 1, Side - 2, "tools");
            Label(files.Text == "" ? "Código da extensão" : files.Text, Side + 2, 39, r - Side - 5, "script");
            Label($"Diagnósticos   ({diagnostics.Count})", Side + 2, end - 121, r - Side - 5, "console");
            Label("Parâmetros", r, 39, RightSide - 1, "settings");
            Label(Output == null ? "Cena original" : summary, r, end - 259, RightSide - 1, "camera");
        }
        void PaintBar(Sheet s)
        {
            s.Fill(s.Bounds, Chrome.Black);
            int x = 6;
            void Button(string name, int width, Action run, string icon = "")
            {
                s.Button(name, new(x, 6, width, 25), name, !working ? run : null, false, icon); x += width + 3;
            }
            Button("Novo", 70, () => NewFile(false), "plus");
            Button("Exemplo", 76, () => NewFile(true));
            Button("Importar", 84, ReadFile, "open");
            Button("Exportar", 83, WriteFile);
            Button("Renomear", 86, RenameFile);
            Button("Excluir", 63, RemoveFile);
            x += 12;
            Button("Compilar    Ctrl+Enter", 161, () => _ = CompileAsync(), "script");
            s.Button("Guardar fontes", new(s.W - 239, 6, 138, 25), "Guardar o código no projeto sem aplicar a prévia", working ? null : () => End(false), false, "save");
            s.Button(working ? "Interromper" : "Fechar", new(s.W - 96, 6, 90, 25), "Fechar", () => Close());
        }
        void PaintStatus(Sheet s)
        {
            s.Fill(s.Bounds, Chrome.Head); s.Icon(failed ? "error" : "info", 5, 3, 16);
            s.Label(note, new(26, 1, s.W - 41, 21), failed ? Chrome.Error : Chrome.Light, 12.5f);
            s.Area(s.Bounds, note, null, () => MessageBox.Show(this, note, "Somnium"));
        }
        void Notice(string message, bool error = false)
        {
            note = message; failed = error; status.Invalidate();
        }
        void SwitchFile()
        {
            if (Editor != null) Editor.Visible = false;
            loaded = files.SelectedIndex < 0 ? "" : sources[files.SelectedIndex].Id;
            if (Editor != null) { Editor.Visible = true; Editor.Focus(); }
            labels.Invalidate(); gutter.Invalidate();
        }
        void AddBuffer(ScriptSource file)
        {
            var box = new ScriptCodeBox();
            box.LoadSource(file.Code);
            buffers[file.Id] = box; middle.Controls.Add(box); box.Visible = false;
            box.ContentEdited += () => { if (ready && !working) InvalidateAnalysis(); };
            box.PositionChanged += () => gutter.Invalidate();
            files.Items.Add(file.Name);
        }
        void InvalidateAnalysis()
        {
            Analysis = null; commands.Items.Clear(); issues.Items.Clear(); diagnostics.Clear(); ReadOptions();
            Notice("Código alterado. Ctrl+Enter para compilar.");
        }
        void Include(ScriptSource file)
        {
            if (sources.Count >= 128) throw new InvalidDataException("O projeto já tem 128 extensões.");
            ScriptWorkspace.Validate(sources.Append(file));
            sources.Add(file); AddBuffer(file); files.SelectedIndex = sources.Count - 1;
            LayoutControls(); InvalidateAnalysis();
        }
        void NewFile(bool example)
        {
            if (example)
            {
                if (!sources.Any(f => f.Name.Equals("Atelie.cs", StringComparison.OrdinalIgnoreCase)))
                    Include(new(Id(), "Atelie.cs", File.ReadAllText(Library("Atelie.txt"))));
                else files.SelectedIndex = sources.FindIndex(f => f.Name.Equals("Atelie.cs", StringComparison.OrdinalIgnoreCase));
                return;
            }
            string? name = Ask(this, "Nome da ferramenta C#", "MinhaFerramenta");
            if (string.IsNullOrWhiteSpace(name)) return;
            string type = ScriptWorkspace.FileName(name.EndsWith(".cs") ? name : name + ".cs")[..^3];
            Include(new(Id(), type + ".cs", $$"""
                using Somnium.Editor;

                public static class {{type}}
                {
                    [MenuItem("Ferramentas/{{type}}")]
                    public static void Executar(EditorContext cena, string nome = "Meu cubo")
                    {
                        var cubo = cena.Create("box", nome);
                        cubo.Set("mesh", "color", "#43cda7");
                        cena.Select(cubo);
                    }
                }
                """));
        }
        void ReadFile()
        {
            using var dialog = new OpenFileDialog { Filter = "Ferramenta C#|*.cs" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            if (new FileInfo(dialog.FileName).Length > 1_000_000) throw new InvalidDataException("O arquivo é muito grande.");
            Include(new(Id(), ScriptWorkspace.FileName(Path.GetFileName(dialog.FileName)), File.ReadAllText(dialog.FileName)));
        }
        void WriteFile()
        {
            if (Editor == null) return;
            using var dialog = new SaveFileDialog { Filter = "Ferramenta C#|*.cs", FileName = files.Text };
            if (dialog.ShowDialog(this) == DialogResult.OK) File.WriteAllText(dialog.FileName, Editor.Text);
        }
        void RenameFile()
        {
            int i = files.SelectedIndex;
            if (i < 0) return;
            string? name = Ask(this, "Nome do arquivo da extensão", sources[i].Name);
            if (string.IsNullOrWhiteSpace(name)) return;
            var next = sources[i] with { Name = ScriptWorkspace.FileName(name.EndsWith(".cs") ? name : name + ".cs") };
            ScriptWorkspace.Validate(sources.Where((_, k) => k != i).Append(next));
            sources[i] = next; files.Items[i] = next.Name; labels.Invalidate(); InvalidateAnalysis();
        }
        void RemoveFile()
        {
            int i = files.SelectedIndex;
            if (i < 0 || MessageBox.Show(this, "Excluir " + files.Text + " das extensões deste projeto?", "Somnium", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            var id = sources[i].Id;
            files.SelectedIndex = -1; sources.RemoveAt(i); files.Items.RemoveAt(i);
            buffers[id].Dispose(); buffers.Remove(id);
            files.SelectedIndex = Math.Min(i, sources.Count - 1); InvalidateAnalysis();
        }
        void End(bool apply)
        {
            if (working || apply && Output == null) return;
            try { ScriptWorkspace.Validate(Sources.OfType<JsonObject>().Select(ScriptSource.Read)); }
            catch (Exception e) { Notice(e.Message, true); return; }
            if (!apply) Output = null;
            allowClose = true; DialogResult = DialogResult.OK;
        }
    }
}
