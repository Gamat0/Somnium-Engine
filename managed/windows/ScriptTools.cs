// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    static JsonObject NewScriptComponent(string id) => new()
    {
        ["id"] = Id(), ["script"] = id, ["enabled"] = true, ["values"] = new JsonObject()
    };

    static void Attach(JsonObject obj, JsonObject file)
    {
        obj["components"] ??= new JsonArray();
        if (obj.A("components").Count >= 64) return;
        obj.A("components").Add(NewScriptComponent(file.S("id")));
    }

    void ShowInternalEditor(JsonObject file, bool create, int line, int column)
    {
        if (busy || game != null) return;
        var files = ScriptSnapshot().ToList();
        string id = file.S("id");
        if (create) files.Add(ScriptSource.Read(file));
        if (!files.Any(f => f.Id == id)) return;
        string? bind = create ? ActiveEntity?.S("id") : null;
        string scope = create && bind != null ? "Anexar a " + ActiveEntity!.S("name") : project.S("name");
        bool Apply(ScriptSource[] sources, ScriptAnalysis? analysis, bool save)
        {
            ScriptWorkspace.Validate(sources);
            var current = ScriptSnapshot().ToDictionary(s => s.Id);
            var updates = sources.Where(s => !current.TryGetValue(s.Id, out var prev) || s.Code != prev.Code).ToArray();
            if (updates.Length > 0)
            {
                var obj = bind == null ? null : scene.Item("entities", bind);
                if (obj?.A("components").Count >= 64)
                    throw new InvalidOperationException("O objeto selecionado já possui 64 componentes C#.");
                Change(() =>
                {
                    ScriptWorkspace.Apply(project, updates);
                    if (obj != null) Attach(obj, project.Item("scripts", id)!);
                    bind = null;
                });
            }
            if (analysis != null) AcceptAnalysis(analysis, false);
            if (save) return Save();
            return true;
        }
        void Diagnostics(ScriptAnalysis analysis)
        {
            foreach (var issue in analysis.Issues) LogDiagnostic(issue);
            if (analysis.Success) Log("C# compilado   ·   " + analysis.Sources.Length + " arquivos");
        }
        IEnumerable<ScriptIssue> Bindings(ScriptAnalysis result)
        {
            foreach (var issue in result.Bindings(project)) yield return issue;
            if (bind != null && !result.Types.ContainsKey(id))
                yield return new(file.S("name"), 1, 1, 0, "Somnium",
                    "Para anexar, defina uma classe que herde de SomniumBehaviour com o nome do arquivo.", true);
        }
        using var editor = new ScriptWorkbench(files, id, create, scope,
            cachedAnalysis?.Sources.SequenceEqual(files) == true ? cachedAnalysis : null, Apply, Diagnostics, Bindings);
        editor.ShowAt(this, line, column);
    }

    void ExportScriptWorkspace()
    {
        if (busy || game != null) return;
        using var picker = new FolderBrowserDialog
        {
            Description = "Escolha onde criar a pasta de fontes C#",
            UseDescriptionForTitle = true,
            InitialDirectory = Documents
        };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        string parent = picker.SelectedPath;
        var snapshot = new JsonObject
        {
            ["id"] = project.S("id"),
            ["name"] = project.S("name"),
            ["version"] = project.S("version"),
            ["scripts"] = project["scripts"]!.DeepClone()
        };
        Run("Preparando projeto C#…", async () =>
        {
            string directory = await Task.Run(() => ScriptWorkspace.Export(snapshot, parent, Path.Combine(Root, "Runtime")));
            Log("Projeto C# criado em " + directory);
            if (MessageBox.Show(this, "Projeto.csproj e fontes salvos em " + directory + "\n\nAbrir a pasta?",
                "Somnium   •   C#", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                Process.Start(new ProcessStartInfo(directory) { UseShellExecute = true });
        });
    }

    void ImportScriptWorkspace()
    {
        if (busy || game != null) return;
        using var picker = new FolderBrowserDialog
        {
            Description = "Selecione o projeto C# ou a pasta Scripts",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false,
            InitialDirectory = Documents
        };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        string path = picker.SelectedPath;
        Run("Conferindo arquivos C#…", async () =>
        {
            var original = project.DeepClone().AsObject();
            var updates = await Task.Run(() => ScriptWorkspace.Compare(original, path));
            if (updates.Count == 0) { Log("Nenhum arquivo C# foi alterado na pasta."); return; }
            using var compare = new ScriptCompare(original, updates);
            if (compare.ShowDialog(this) != DialogResult.OK || compare.Selected.Length == 0) return;
            var patch = compare.Selected;
            ScriptWorkspace.Apply(original, patch);
            using var session = new NativeSession();
            Log("Compilando arquivos externos…");
            var result = await session.CompileAsync(original);
            if (IsDisposed) return;
            Remember();
            ScriptWorkspace.Apply(project, patch);
            AcceptAnalysis(new ScriptAnalysis(ScriptSnapshot(), result.Objects("types").ToDictionary(t => t.S("id")),
                result.Objects("diagnostics").Select(ScriptIssue.From).ToList(), result["nativeMethods"] as JsonObject), true);
            RefreshEditor();
            ShowTab(0);
            Log($"{patch.Length} arquivos C# importados   ·   Ctrl + Z desfaz a importação");
        });
    }
}

internal sealed class ScriptCompare : Form
{
    public ScriptSource[] Selected { get; private set; } = [];

    public ScriptCompare(JsonObject project, List<ScriptUpdate> updates, bool live = false)
    {
        Text = "Somnium   /   Importar scripts C#";
        BackColor = Hex("#383838"); ForeColor = Hex("#D6D6D6"); Font = Face(13);
        ClientSize = new Size(1024, 610); MinimumSize = new Size(720, 410);
        StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
        var header = this.Add(Caption("Selecione os arquivos externos que deseja importar. Os conflitos começam desmarcados.",
            Width - 32, 32, ForeColor, 13, true), 14, 4);
        header.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        var choices = this.Add(new CheckedListBox
        {
            Size = new Size(Width - 48, 118),
            BorderStyle = BorderStyle.None,
            ForeColor = ForeColor,
            BackColor = Hex("#292929"),
            CheckOnClick = true,
            IntegralHeight = false,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        }, 14, 41);
        foreach (var update in updates) choices.Items.Add(update.Status + "   •   " + update.Source.Name, !update.Conflict);

        var split = this.Add(new SplitContainer
        {
            Size = new Size(Width - 48, ClientSize.Height - 222),
            SplitterDistance = (Width - 48) / 2,
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
        }, 14, 166);
        TextBox Source(Control parent, string title)
        {
            var label = Caption(title, 150, 23, ForeColor, 13, true);
            label.Dock = DockStyle.Top;
            var box = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                WordWrap = false,
                ScrollBars = ScrollBars.Both,
                BorderStyle = BorderStyle.None,
                Font = Face(13, false, "Consolas"),
                BackColor = Hex("#222222"),
                ForeColor = ForeColor,
                Dock = DockStyle.Fill,
                MaxLength = 0
            };
            parent.Controls.Add(box);
            parent.Controls.Add(label);
            return box;
        }
        var old = Source(split.Panel1, "Versão do editor");
        var external = Source(split.Panel2, "Versão externa");
        choices.SelectedIndexChanged += (_, _) =>
        {
            if (choices.SelectedIndex < 0) return;
            var update = updates[choices.SelectedIndex];
            old.Text = project.Item("scripts", update.Source.Id).S("code", "Novo arquivo.").ReplaceLineEndings();
            external.Text = update.Source.Code.ReplaceLineEndings();
        };
        choices.SelectedIndex = 0;
        var apply = this.Add(Btn(live ? "Aplicar ao projeto" : "Compilar e importar", 165, () =>
        {
            Selected = choices.CheckedIndices.Cast<int>().Select(i => updates[i].Source).ToArray();
            if (Selected.Length > 0) DialogResult = DialogResult.OK;
        }, true), ClientSize.Width - 180, ClientSize.Height - 44);
        var cancel = this.Add(Btn("Cancelar", 96, () => DialogResult = DialogResult.Cancel), apply.Left - 105, apply.Top);
        apply.Anchor = cancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        apply.Enabled = choices.CheckedItems.Count > 0;
        choices.ItemCheck += (_, e) => apply.Enabled =
            choices.CheckedIndices.Count + (e.NewValue == CheckState.Checked ? 1 : -1) > 0;
        CancelButton = cancel;
    }
}
