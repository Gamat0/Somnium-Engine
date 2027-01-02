// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class HubWindow
{
    async void RefreshAfterOpen(ProjectRequest request)
    {
        if (request.Kind != ProjectKind.File) return;
        for (int n = 0; n < 15; n++)
        {
            await Task.Delay(350);
            if (IsDisposed) return;
            if (!WindowInstance.IsOpen(ProjectRequest.Key(request.Source))) continue;
            LibraryPanel.LoadRecents();
            await Task.Delay(1600);
            if (!IsDisposed) LibraryPanel.LoadRecents();
            return;
        }
    }
    internal string? PickFolder(string suggested, string title)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = title,
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true,
            InitialDirectory = Directory.Exists(suggested) ? suggested : Path.GetDirectoryName(suggested) ?? ""
        };
        return dialog.ShowDialog(this) == DialogResult.OK ? dialog.SelectedPath : null;
    }
    internal void SavePreferences()
    {
        Preferences.Save(Documents);
        LibraryPanel.Invalidate();
    }
    internal void Favorite(HubProject project)
    {
        var key = RecentProjects.Hash(project.Path);
        if (!Preferences.Stars.Remove(key)) Preferences.Stars.Add(key);
        SavePreferences();
    }
    internal void EditTags(HubProject project)
    {
        string? input = Ask(this, "Etiquetas separadas por vírgulas", string.Join(", ", Preferences.TagsFor(project.Path)));
        if (input == null) return;
        Preferences.SetTags(project.Path, input);
        LibraryPanel.RefreshTags();
        SavePreferences();
    }
    internal void ShowInFolder(HubProject project)
    {
        if (!HubProjects.Exists(project.Location)) throw new IOException("Atualize a biblioteca com F5.");
        var info = new ProcessStartInfo("explorer.exe") { UseShellExecute = false, Arguments = "/select,\"" + project.Location + "\"" };
        using var process = Process.Start(info);
    }
    internal void OpenRecent(HubProject project)
    {
        if (!project.Unavailable || WindowInstance.IsOpen(ProjectRequest.Key(project.Path)))
        {
            OpenFile(project.Path);
            return;
        }
        if (project.Access == ProjectAccess.Unreadable || File.Exists(project.Path))
        {
            LibraryPanel.LoadRecents();
            if (!LibraryPanel.Available(project.Path))
                throw new IOException("Confira o acesso ao projeto e à cena inicial. Atualize com F5 após corrigir o problema.\n" + project.Path);
            OpenFile(project.Path);
            return;
        }
        using var dialog = new OpenFileDialog
        {
            Title = "Localizar projeto • " + project.Name, RestoreDirectory = true,
            Filter = project.IsFolder ? "Projeto em pasta|Projeto.somnium.json" : "Projeto portátil|*.somnium",
            InitialDirectory = ProjectFolder, FileName = Path.GetFileName(project.Path)
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        string path = dialog.FileName;
        bool tagsMerged = RecentProjects.Relink(Documents, Preferences, project, path);
        LibraryPanel.Projects();
        LibraryPanel.Notify(tagsMerged ? "Local do projeto atualizado." : "Local atualizado. Mantidas as etiquetas do destino.",
            () => OpenFile(path), "Abrir");
    }
    internal void Register(string path)
    {
        HubProjects.CheckSource(path);
        path = ProjectRequest.ProjectPath(path);
        HubProjects.RequireOutsideTrash(path);
        if (!Studio.IsProjectPath(path)) throw new IOException("Selecione um arquivo .somnium ou a pasta que contém " + ProjectTree.Entry + ".");
        var project = HubProjects.ReadProject(path);
        bool registered = RecentProjects.Remember(Documents, path, project);
        LibraryPanel.Projects();
        if (!registered || !LibraryPanel.Available(path))
            throw new IOException("Não foi possível registrar o projeto no perfil do Hub.");
    }
    internal void AddProject(bool folder)
    {
        string? path = folder ? PickFolder(ProjectFolder, "Adicionar projeto em pasta") : DesktopLauncher.PickProject(this)?.Source;
        if (path != null) Register(path);
    }
    internal void CreateProject(string input, string name, string directory, bool folder, string? lesson, string look = "original")
    {
        HubProjects.RequireOutsideTrash(input);
        var doc = HubProjects.ReadProject(input);
        TemplateLooks.Apply(doc, Catalog, look);
        string file = HubProjects.Create(Documents, doc, name, directory, folder);
        LibraryPanel.Projects();
        Launch(ProjectRequest.Open(file) with { Lesson = lesson });
    }
    internal void RenameTitle(HubProject project)
    {
        string? name = Ask(this, "Renomear título • o caminho será mantido", project.Name);
        if (name == null || name.Trim() == project.Name) return;
        HubProjects.Rename(this, Documents, project, name);
        LibraryPanel.LoadRecents();
    }
    internal void HideProject(HubProject project)
    {
        RecentProjects.Hide(Documents, project.Path);
        LibraryPanel.LoadRecents();
        LibraryPanel.Notify("Removido da lista. Os arquivos foram mantidos.", () =>
        {
            RecentProjects.Hide(Documents, project.Path, false);
            LibraryPanel.LoadRecents();
        });
    }
    internal void DeleteProject(HubProject project)
    {
        if (project.Open) throw new IOException("Feche o projeto no editor antes de continuar.");
        using var dialog = new HubDeleteDialog(project.Name, project.Location, false, project.IsFolder);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var item = HubTrash.Send(this, Documents, project);
        LibraryPanel.LoadRecents();
        LibraryPanel.Notify("Projeto movido para a lixeira do Hub.", () => RestoreProject(item));
    }
    internal void RestoreProject(TrashedProject item)
    {
        HubTrash.Restore(this, Documents, item);
        LibraryPanel.LoadRecents();
        LibraryPanel.Notify("Projeto restaurado no local original.", LibraryPanel.Projects, "Ver projetos");
    }
    internal void DeleteForever(TrashedProject item)
    {
        using var dialog = new HubDeleteDialog(item.Title, item.Location, true, item.Folder);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        HubTrash.Erase(this, Documents, item);
        if (!HubProjects.Exists(item.Original))
        {
            Preferences.Stars.Remove(RecentProjects.Hash(item.Original));
            Preferences.Labels.Remove(RecentProjects.Hash(item.Original));
        }
        SavePreferences();
        LibraryPanel.LoadRecents();
    }
}

// Cancelar tem o foco inicial. A confirmação definitiva só é liberada
// depois de digitar o nome exibido e não há exclusão coletiva.
internal sealed class HubDeleteDialog : Form
{
    internal readonly Button Confirm, Cancel;
    internal readonly TextBox? TitleInput;
    internal HubDeleteDialog(string title, string path, bool permanent, bool folder)
    {
        Text = permanent ? "Excluir definitivamente" : "Lixeira da Somnium";
        ClientSize = new Size(520, permanent ? 338 : 276);
        BackColor = Pane; ForeColor = Ink; Font = Face();
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        this.Add(Caption(permanent ? "Excluir definitivamente?" : "Mover para a lixeira?", 472, 34, Ink, 21, true), 24, 19);
        this.Add(Caption(title, 472, 27, Accent, 15, true), 24, 62);
        var route = this.Add(Caption(path, 470, 52, Muted, 13), 24, 91);
        route.AutoEllipsis = true; route.TextAlign = ContentAlignment.TopLeft;
        Tips.SetToolTip(route, path);
        string kind = folder ? "A pasta do projeto e seu conteúdo" : "O arquivo do projeto";
        var detail = this.Add(Caption(permanent ? "Esta ação não pode ser desfeita. Para confirmar, digite o título do projeto exatamente como aparece acima."
            : kind + " irá para a lixeira do Hub. Você poderá restaurar o projeto no mesmo local.", 468, 60, permanent ? Warn : Ink, 14), 24, 143);
        detail.TextAlign = ContentAlignment.TopLeft;
        Cancel = this.Add(Btn("Cancelar", 105, () => DialogResult = DialogResult.Cancel), 192, ClientSize.Height - 59);
        Confirm = this.Add(Btn(permanent ? "Excluir definitivamente" : "Mover para a lixeira", 184,
            () => DialogResult = DialogResult.OK), 310, ClientSize.Height - 59);
        Confirm.BackColor = Hex("#A53243"); Confirm.FlatAppearance.MouseOverBackColor = Hex("#C94255");
        Confirm.Height = Cancel.Height = 36;
        Confirm.TabStop = Cancel.TabStop = true; CancelButton = Cancel;
        if (permanent)
        {
            Confirm.Enabled = false;
            TitleInput = this.Add(Input("", 468), 24, 210);
            TitleInput.TextChanged += (_, _) => Confirm.Enabled = TitleInput.Text == title;
        }
        ActiveControl = Cancel;
    }
}
