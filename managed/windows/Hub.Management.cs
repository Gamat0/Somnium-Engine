// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Hub
{
    sealed record Installation(string File, string Version, bool Current, bool Manual);
    readonly List<Installation> editors = [];
    static Installation? EditorAt(string root, bool current, bool manual)
    {
        string path = Path.Combine(root, "Somnium.Editor.exe");
        if (!File.Exists(path) || !File.Exists(Path.Combine(root, "Somnium.dll")) ||
            !File.Exists(Path.Combine(root, "Library", "catalog.json")) || File.Exists(Path.Combine(root, "Jogo.json"))) return null;
        HubProjects.CheckLinks(path);
        var version = FileVersionInfo.GetVersionInfo(path);
        if (version.ProductName != "Somnium Engine" || string.IsNullOrEmpty(version.ProductVersion)) return null;
        return new(path, version.ProductVersion.Split('+')[0], current, manual);
    }
    static bool InstallationFolder(string name) =>
        name.StartsWith("Somnium-", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Windows-", StringComparison.OrdinalIgnoreCase)
        || Version.TryParse(name.Split('-')[0], out _);
    void LoadEditors()
    {
        editors.Clear();
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var local = new DirectoryInfo(Root);
        void Consider(string path, bool current = false, bool manual = false)
        {
            try
            {
                path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
                if (candidates.Add(path) && EditorAt(path, current, manual) is { } install) editors.Add(install);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.ComponentModel.Win32Exception) { Debug.WriteLine(ex.Message); }
        }
        Consider(Root, true);
        if (local.Parent != null)
        {
            foreach (var d in local.Parent.EnumerateDirectories().Where(d => !d.Attributes.HasFlag(FileAttributes.ReparsePoint) &&
                InstallationFolder(d.Name)))
                Consider(d.FullName);
        }
        foreach (string path in Pref.Editors.Where(s => !string.IsNullOrWhiteSpace(s))) Consider(path, manual: true);
    }
    void LocateEditor()
    {
        string? location = app.PickFolder(Root, "Escolher a pasta de uma instalação Somnium");
        if (location == null) return;
        if (EditorAt(location, false, true) == null) throw new IOException("Escolha a pasta que contém o editor, os componentes e a biblioteca da Somnium.");
        if (!editors.Any(e => string.Equals(e.File, Path.Combine(location, "Somnium.Editor.exe"), StringComparison.OrdinalIgnoreCase)))
        { Pref.Editors.Add(location); app.SavePreferences(); }
        LoadEditors(); Invalidate();
    }
    void ChooseVersion(HubProject project, Point point)
    {
        LoadEditors();
        var choices = new List<(string, Action?)>();
        foreach (var install in editors)
        {
            string tag = install.Current ? "  ·  Atual" : "  ·  " + Path.GetFileName(Path.GetDirectoryName(install.File));
            choices.Add(("Somnium " + install.Version + tag, () => LaunchVersion(install, project)));
        }
        if (choices.Count > 0) choices.Add(("", null));
        choices.Add(("Localizar outra instalação…", () => { LocateEditor(); ChooseVersion(project, point); }));
        Popup(point, choices.ToArray());
    }
    void LaunchVersion(Installation install, HubProject? project = null)
    {
        if (project != null)
        {
            HubProjects.RequireOutsideTrash(project.Path);
            if (!File.Exists(project.Path)) throw new IOException("O projeto não foi encontrado. Atualize a biblioteca com F5.");
            if (WindowInstance.Activate(ProjectRequest.Key(project.Path))) return;
        }
        if (install.Current)
        {
            if (project == null) app.Browse(); else app.OpenFile(project.Path);
            return;
        }
        string location = Path.GetDirectoryName(install.File)!;
        if (EditorAt(location, false, install.Manual) != install) throw new IOException("Atualize a lista de instalações com F5.");
        string origin = project == null ? "" : $"Projeto · {project.Name}\nÚltimo salvamento local · " +
            (project.SavedEditor == "" ? "sem registro" : "Somnium " + project.SavedEditor) + "\n";
        if (MessageBox.Show(app, origin + $"Abrir com Somnium {install.Version}\nHub atual · {VersionName}\n\n" +
            "Continue somente se confiar nesta instalação. Para preservar o original, cancele e duplique o projeto no Hub antes de abrir a cópia.\n\n" +
            install.File, "Somnium " + install.Version, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
        var info = new ProcessStartInfo(install.File) { WorkingDirectory = location, UseShellExecute = false };
        if (app.Software) info.ArgumentList.Add("--warp");
        if (project != null) ProjectRequest.Open(project.Path).AddArguments(info);
        using var process = Process.Start(info);
    }
    void DrawEditors(Graphics g, int x, int w)
    {
        Heading(g, x, w, "Editores", "Versões encontradas neste computador. Escolha uma para abrir um projeto.");
        ButtonAt(g, "locate", new(x + w - 156, 25, 156, 38), "Localizar", LocateEditor, "plus", true);
        Scrolling(g, x, 126, w, Height - 139, editors.Count * 116, offset =>
        {
            for (int i = 0; i < editors.Count; i++)
            {
                var t = editors[i]; string folderName = Path.GetDirectoryName(t.File)!;
                int cy = offset + i * 116, right = x + w;
                if (cy + 116 < 126 || cy > Height) continue;
                var r = new Rectangle(x, cy, w, 102);
                Box(g, r, Tile, Border);
                Round(g, Field, new Rectangle(x + 20, cy + 22, 58, 58), 5);
                g.DrawImage(ImageOf("mark-small"), x + 29, cy + 31, 40, 40);
                TextAt(g, "Somnium " + t.Version, new(x + 98, cy + 19, 166, 28), 17, Ink, true);
                if (t.Current) Badge(g, new(x + 270, cy + 21, 61, 23), "Atual", Frost, Selected);
                TextAt(g, folderName, new(x + 98, cy + 52, w - 285, 27), 13, Secondary, false, TextFormatFlags.PathEllipsis);
                ButtonAt(g, "open-" + t.File, new(right - 167, cy + 32, 103, 38), "Abrir", () => LaunchVersion(t), "external");
                Tool(g, "options-" + t.File, new(right - 55, cy + 32, 36, 38), "more", () =>
                    Popup(new(right - 160, cy + 74), ("Abrir pasta", () => app.Folder(folderName)),
                    ("Copiar caminho", () => Clipboard.SetText(t.File)), ("Esquecer instalação", t.Manual ? () =>
                    { Pref.Editors.RemoveAll(s => string.Equals(Path.TrimEndingDirectorySeparator(s), folderName, StringComparison.OrdinalIgnoreCase)); app.SavePreferences(); LoadEditors(); }
                : null)));
            }
        });
    }
    void DrawTrash(Graphics g, int x, int w)
    {
        Heading(g, x, w, "Lixeira", "Restaure um projeto no local original ou exclua sua cópia da lixeira de forma definitiva.");
        if (trash.Count == 0)
        { Empty(g, x, 128, w, "A lixeira está vazia", "Projetos removidos apenas da lista continuam em suas pastas.", "Ver projetos", Projects, "trash"); return; }
        Scrolling(g, x, 125, w, Height - 139, trash.Count * 109, offset =>
        {
            for (int i = 0; i < trash.Count; i++)
            {
                int cy = offset + i * 109;
                if (cy + 109 < 125 || cy > Height) continue;
                var t = trash[i];
                Box(g, new(x, cy, w, 96), Tile, Border);
                Glyph(g, t.Folder ? "projects" : "save", x + 20, cy + 35, Secondary, 25);
                TextAt(g, t.Title, new(x + 62, cy + 10, w - 350, 27), 16, Ink, true);
                TextAt(g, t.Location, new(x + 62, cy + 38, w - 353, 20), 12, Secondary, false, TextFormatFlags.PathEllipsis);
                TextAt(g, "Movido em " + t.When.ToLocalTime().ToString("dd/MM/yyyy  HH:mm"), new(x + 62, cy + 60, w - 352, 22), 12, Quiet);
                ButtonAt(g, "restore-" + t.Token, new(x + w - 276, cy + 29, 132, 37), "Restaurar", () => app.RestoreProject(t), "undo");
                ButtonAt(g, "erase-" + t.Token, new(x + w - 133, cy + 29, 115, 37), "Excluir…", () => app.DeleteForever(t), "trash", danger: true);
            }
        });
    }
    CodeProgram scriptEditor = new();
    string? codePath;
    void ReadCodeProgram()
    {
        scriptEditor = CodeProgram.ReadFrom(app.Documents);
        codePath = scriptEditor.Locate();
    }
    void DrawScriptEditor(Graphics g, int x, int y, int w)
    {
        void Choose(CodeProgram value)
        {
            value.SaveTo(app.Documents);
            ReadCodeProgram();
            Invalidate();
        }
        void BrowseCode()
        {
            if (CodeProgram.Pick(app) is { } chosen) Choose(chosen);
        }
        Box(g, new(x, y, w, 102), Tile, Border);
        TextAt(g, "Editor de scripts C#", new(x + 20, y + 13, w - 390, 28), 16, Ink, true);
        string hint = scriptEditor.Internal ? "Os arquivos .cs serão abertos no editor da Somnium." :
            codePath ?? "VS Code indisponível. A Somnium usará o editor interno.";
        TextAt(g, hint, new(x + 20, y + 59, w - 40, 25), 13,
            scriptEditor.Internal ? Secondary : codePath == null ? Warn : Frost, false, TextFormatFlags.PathEllipsis);
        int left = x + w - 345;
        ButtonAt(g, "useCode", new(left, y + 12, 96, 35), "VS Code",
            () => Choose(scriptEditor with { Internal = false }), active: !scriptEditor.Internal);
        ButtonAt(g, "useInternal", new(left + 99, y + 12, 96, 35), "Interno",
            () => Choose(scriptEditor with { Internal = true }), active: scriptEditor.Internal);
        ButtonAt(g, "findCode", new(left + 205, y + 12, 123, 35), "Localizar",
            () => Popup(new(left + 205, y + 47), ("Escolher Code.exe…", BrowseCode),
                ("Detectar automaticamente", () => Choose(new()))), drop: true);
    }
    void DrawOptions(Graphics g, int x, int w)
    {
        Heading(g, x, w, "Preferências", "As alterações são salvas automaticamente neste computador.");
        Scrolling(g, x, 120, w, Height - 130, 642, offset =>
        {
            int y = offset;
            Box(g, new(x, y, w, 112), Tile, Border);
            TextAt(g, "Pasta padrão dos projetos", new(x + 20, y + 14, w - 242, 26), 16, Ink, true);
            TextAt(g, app.ProjectFolder, new(x + 20, y + 47, w - 265, 23), 13, Frost, false, TextFormatFlags.PathEllipsis);
            TextAt(g, "Mudar a pasta não move os projetos existentes.", new(x + 20, y + 78, w - 240, 20), 12, Secondary);
            ButtonAt(g, "resetDestination", new(x + w - 247, y + 36, 105, 38), "Redefinir", () =>
            { Pref.DefaultFolder = ""; app.SavePreferences(); LoadRecents(); }, enabled: Pref.DefaultFolder != "");
            ButtonAt(g, "setDestination", new(x + w - 132, y + 36, 115, 38), "Alterar", () =>
            {
                string? to = app.PickFolder(app.ProjectFolder, "Pasta padrão para novos projetos");
                if (to == null) return;
                HubProjects.CheckDestination(to); Pref.DefaultFolder = to;
                app.SavePreferences(); LoadRecents();
            }, "projects");
            y += 130;
            DrawScriptEditor(g, x, y, w);
            y += 116;
            void Option(string id, string name, string detail, bool value, Action change)
            {
                var r = new Rectangle(x, y, w, 86);
                Box(g, r, hover == id ? Hot : Tile, Border);
                TextAt(g, name, new(x + 20, y + 13, w - 115, 26), 15, Ink, true);
                TextAt(g, detail, new(x + 20, y + 43, w - 116, 27), 13, Secondary);
                Round(g, value ? ActionBlue : Border, new Rectangle(x + w - 70, y + 31, 48, 25), 13);
                Round(g, value ? Color.White : Secondary, new Rectangle(x + w - (value ? 44 : 66), y + 35, 17, 17), 9);
                Hit(id, r, () => { change(); app.SavePreferences(); });
                y += 99;
            }
            Option("folderFormat", "Criar em pasta por padrão", "Desative para começar com um arquivo .somnium portátil.", Pref.FolderProject, () => Pref.FolderProject = !Pref.FolderProject);
            Option("starSort", "Mostrar favoritos primeiro", "Mantenha os favoritos no início da grade e da lista.", Pref.FavoritesFirst, () => Pref.FavoritesFirst = !Pref.FavoritesFirst);
            Option("gridView", "Exibir projetos em grade", "Desative para ver os caminhos dos projetos na lista.", Pref.Cards, () => Pref.Cards = !Pref.Cards);
            Option("software", "Usar renderização por software", "Direct3D 12 WARP para os próximos editores abertos pelo Hub.", Pref.Software, () => Pref.Software = !Pref.Software);
        });
    }
}
