// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    CodeWorkspace? codeWorkspace;
    bool checkingCode;
    bool installingCodeExtension;
    static string CodePackage => Path.Combine(Root, "VSCode", "Somnium-CSharp.vsix");

    void ScriptEditorMenu()
    {
        var pref = CodeProgram.ReadFrom(Documents);
        void Set(CodeProgram value)
        {
            value.SaveTo(Documents);
            if (value.Internal) codeWorkspace = null;
            Log(value.Internal ? "Scripts C#   ·   editor interno" : value.Locate() is string path ?
                "Visual Studio Code   ·   " + path : "VS Code não encontrado. A Somnium usará o editor interno.");
        }
        void BrowseCode()
        {
            if (CodeProgram.Pick(this) is { } selected) Set(selected);
        }
        string Pick(bool active, string name) => (active ? "✓  " : "     ") + name;
        var items = new List<(string, Action)> { (Pick(!pref.Internal, "Visual Studio Code"), () => Set(pref with { Internal = false })),
            (Pick(pref.Internal, "Editor interno"), () => Set(pref with { Internal = true })),
            ("Localizar Code.exe…", BrowseCode), ("Detectar automaticamente", () => Set(new())) };
        if (File.Exists(CodePackage))
            items.Add(("Instalar assistência C# no VS Code…", InstallCodeExtension));
        if (codeWorkspace is { } session)
        {
            items.Add(("Mostrar pasta de scripts", () =>
                Process.Start(new ProcessStartInfo(session.Folder) { UseShellExecute = true })));
            items.Add(("Desconectar pasta do VS Code", () =>
            {
                codeWorkspace = null;
                Log("Sincronização encerrada. Arquivos preservados em " + session.Folder);
            }));
        }
        MenuAt(items, 2, 4);
    }

    async void InstallCodeExtension()
    {
        if (installingCodeExtension || Automated) return;
        installingCodeExtension = true;
        try
        {
            var exe = CodeProgram.ReadFrom(Documents).Locate();
            if (exe == null) throw new FileNotFoundException("Localize o Code.exe pelo menu Editor de scripts.");
            using var process = Process.Start(CodeProgram.InstallInfo(exe, CodePackage))
                ?? throw new IOException("Não foi possível iniciar o VS Code.");
            Log("Instalando a assistência C# no VS Code…");
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            var details = (await output + "\n" + await error).Trim();
            if (IsDisposed || Disposing) return;
            if (process.ExitCode != 0)
                throw new IOException("O VS Code recusou a instalação. " + details[..Math.Min(details.Length, 600)]);
            Log("Assistência C# instalada. Abra um script e pressione Ctrl+Espaço para consultar a API.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or
            System.ComponentModel.Win32Exception or ArgumentException)
        {
            if (!IsDisposed && !Disposing)
                Log(ex.Message + " No VS Code, use Instalar do VSIX e escolha " + CodePackage, true);
        }
        finally { installingCodeExtension = false; }
    }

    void ShowScriptEditor(JsonObject file, bool create, int line, int column)
    {
        if (!CanEdit) return;
        var pref = CodeProgram.ReadFrom(Documents);
        if (!pref.Internal && OpenInVSCode(file, create, line, column, fallback: true)) return;
        ShowInternalEditor(file, create, line, column);
    }

    void OpenCodeFolder() => OpenInVSCode(null);

    bool OpenInVSCode(JsonObject? file, bool create = false, int line = 1, int column = 1, bool fallback = false)
    {
        if (!CanEdit || Automated) return false;
        try
        {
            string? exe = CodeProgram.ReadFrom(Documents).Locate();
            if (exe == null) throw new FileNotFoundException("VS Code indisponível. Use Scripts > Editor de scripts > Localizar Code.exe.");
            LaunchCode(exe, file, create, line, column, info =>
            {
                using var process = Process.Start(info) ?? throw new IOException("Não foi possível iniciar o VS Code.");
            });
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or
            ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Log(ex.Message + (fallback ? " Abrindo o editor interno." : ""), true);
            return false;
        }
    }

    void LaunchCode(string exe, JsonObject? file, bool create, int line, int column, Action<ProcessStartInfo> launch)
    {
        var owner = create ? ActiveEntity : null;
        if (owner?.A("components").Count >= 64)
            throw new InvalidOperationException("O objeto selecionado já possui 64 componentes C#.");
        if (file != null && !create && project.Item("scripts", file.S("id")) == null)
            throw new InvalidOperationException("O script não pertence ao projeto atual.");
        var pending = SyncCode();
        var current = ScriptSnapshot();
        var added = create ? ScriptSource.Read(file!) : null;
        ScriptSource[] files = added == null ? current : [.. current, added];
        ScriptWorkspace.Validate(files);
        var workspace = codeWorkspace;
        bool appended = added != null && pending == 0 && workspace?.TryAppend(current, added) == true;
        if (!appended && (workspace == null || !workspace.Matches(files)))
        {
            if (pending != 0)
                throw new InvalidOperationException("Há alterações externas pendentes. Use Scripts > Revisar alterações do VS Code.");
            workspace = CodeWorkspace.Create(project, files, Documents, Path.Combine(Root, "Runtime"));
        }
        launch(CodeProgram.LaunchInfo(exe, workspace!.Folder, file?.S("name"), line, column));
        // Não crie um componente vazio se a IDE não pôde ser iniciada.
        codeWorkspace = workspace;
        if (added != null)
        {
            if (appended) workspace.Accept([added]);
            Change(() =>
            {
                ScriptWorkspace.Apply(project, [added]);
                if (owner != null) { Attach(owner, file!); expanded.Add("components"); }
            });
        }
        Log(pending > 0 ? "VS Code   ·   Há alterações para revisar no menu Scripts." :
            "VS Code   ·   " + (file?.S("name") ?? workspace.Folder) + "   ·   Salve e volte à Somnium para atualizar.");
    }

    void ReviewCode()
    {
        if (codeWorkspace == null) { Log("Abra um script ou a pasta do projeto no VS Code primeiro."); return; }
        CheckCodeChanges(true);
    }

    int codeCheckVersion;
    async void CheckCodeChanges(bool review = false)
    {
        var workspace = codeWorkspace;
        if (workspace == null || checkingCode || IsDisposed || Disposing) return;
        int ticket = ++codeCheckVersion;
        int last = review || Automated ? 0 : 1;
        for (int pass = 0; pass <= last; pass++)
        {
            // O salvamento automático ao perder foco pode terminar depois de Activated.
            // Releia somente se a sessão continuar aberta e a primeira leitura não trouxe um lote.
            if (pass != 0)
            {
                await Task.Delay(450);
                if (IsDisposed || Disposing || ticket != codeCheckVersion || workspace != codeWorkspace ||
                    checkingCode || !Enabled || ActiveForm != this) return;
            }
            if (!CanEdit || !space.Visible) continue;
            int before = analysisVersion;
            try
            {
                if (SyncCode(review) != 0 || before != analysisVersion) return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
            {
                if (pass == last) Log("VS Code   ·   " + ex.Message, true);
            }
        }
    }

    int SyncCode(bool review = false)
    {
        if (codeWorkspace == null || checkingCode) return 0;
        if (codeWorkspace.ProjectId != project.S("id")) { codeWorkspace = null; return 0; }
        checkingCode = true;
        try
        {
            var changes = codeWorkspace.Compare(ScriptSnapshot());
            if (changes.Count == 0)
            {
                if (review) Log("VS Code   ·   Nenhuma alteração para importar.");
                return 0;
            }
            var patch = changes.Where(c => !c.Created && !c.Conflict).Select(c => c.Source).ToArray();
            if (review)
            {
                using var compare = new ScriptCompare(project, changes, live: true);
                if (compare.ShowDialog(this) != DialogResult.OK) return changes.Count;
                patch = compare.Selected;
            }
            if (patch.Length > 0)
            {
                // Valide o lote antes de criar histórico. A análise normal da
                // Somnium atualiza o Inspetor e aponta erros de sintaxe no Console.
                var all = ScriptSnapshot().ToDictionary(s => s.Id);
                foreach (var source in patch) all[source.Id] = source;
                ScriptWorkspace.Validate(all.Values);
                if (activeField?.Focused == true) view.Focus();
                Change(() => ScriptWorkspace.Apply(project, patch));
                codeWorkspace.Accept(patch);
                Log($"VS Code   ·   {patch.Length} arquivo(s) atualizado(s). Compilando C#… Ctrl+Z desfaz. Ctrl+S salva o projeto.");
            }
            int pending = changes.Count - patch.Length;
            if (pending > 0) Log($"VS Code   ·   {pending} arquivo(s) novo(s) ou em conflito. Use Scripts > Revisar alterações do VS Code.");
            return pending;
        }
        finally { checkingCode = false; }
    }
}
