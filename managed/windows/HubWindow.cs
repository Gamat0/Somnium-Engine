// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// O Hub tem seu próprio ciclo de mensagens. Nenhuma cena ou sessão de jogo é
// criada aqui ao abrir um projeto. O editor continua mesmo depois de fechar o Hub.
internal sealed partial class HubWindow : Form
{
    internal readonly string Documents;
    internal readonly JsonObject Catalog;
    internal readonly Hub LibraryPanel;
    internal readonly HubPreferences Preferences;
    readonly bool warp;
    internal bool Software => warp || Preferences.Software;
    internal string ProjectFolder => Preferences.Projects(Documents);
    bool importing;
    int? lastEditor;
    string ModelsFolder => Path.Combine(Documents, "Modelos");
    internal bool HasRecovery
    {
        get
        {
            try
            {
                var path = Path.Combine(Documents, "Recuperação");
                return Directory.Exists(path) && Directory.EnumerateFiles(path, "*.somnium").Any();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
        }
    }

    internal HubWindow(string documents, bool warp)
    {
        Documents = documents;
        this.warp = warp;
        Preferences = HubPreferences.Load(documents);
        Catalog = Read(Library("catalog.json"));
        Text = "Somnium Hub";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor = Bg; ForeColor = Ink; Font = Face(); AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new(900, 580);
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        Size = new(Math.Min(1380, area.Width - 64), Math.Min(860, area.Height - 64));
        if (DesktopLauncher.Offscreen) { StartPosition = FormStartPosition.Manual; Location = new(-16000, -16000); ShowInTaskbar = false; }
        Controls.Add(LibraryPanel = new Hub(this));
        Shown += (_, _) => LibraryPanel.Focus();
        Activated += async (_, _) =>
        {
            // Ao fechar o editor, o Windows pode ativar o Hub antes de liberar
            // o registro daquele arquivo. Atualize após a troca de janela.
            await Task.Delay(180);
            if (!IsDisposed && !importing && ActiveForm == this) LibraryPanel.LoadRecents();
        };
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyData == Keys.F1) Guide();
            else if (e.KeyData == Keys.F5) HandleAction(() =>
            {
                // No assistente de exemplos F5 testa o modelo com o estilo escolhido.
                if (!LibraryPanel.Shortcut(Keys.F5)) LibraryPanel.LoadRecents();
            });
            else if (e.KeyData == (Keys.Control | Keys.O)) Browse();
            else if (e.KeyData == (Keys.Control | Keys.N)) LibraryPanel.NewProject();
            else if (LibraryPanel.Shortcut(e.KeyData)) { }
            else return;
            e.SuppressKeyPress = true;
        };
        AllowDrop = true;
        static bool CanDrop(string path) => Studio.IsProjectPath(path) || HubProjects.UnityRoot(path) != null;
        DragEnter += (_, e) => e.Effect = !importing && e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: 1 } files
            && CanDrop(files[0]) ? DragDropEffects.Copy : DragDropEffects.None;
        DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: 1 } files && CanDrop(files[0]))
                OpenFile(files[0]);
        };
    }

    internal void HandleAction(Action action)
    {
        if (importing) return;
        try { action(); }
        catch (Exception ex) { WarnUser(ex); }
    }
    void WarnUser(Exception ex)
    {
        if (DesktopLauncher.Offscreen) throw new InvalidOperationException(ex.Message, ex);
        if (!IsDisposed) MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
    internal void OpenFile(string path) => HandleAction(() =>
    {
        Launch(ProjectRequest.Open(path));
    });
    internal void Browse() => HandleAction(() => Launch(DesktopLauncher.PickProject(this)));
    internal void ShowRecovery() => HandleAction(() => Launch(Studio.PickRecovery(this, Documents)));
    void Launch(ProjectRequest? request)
    {
        if (request == null) return;
        if (request.Kind == ProjectKind.File) HubProjects.RequireOutsideTrash(request.Source);
        lastEditor = DesktopLauncher.OpenEditor(request, Software);
        if (lastEditor != null) RefreshAfterOpen(request);
    }
    internal void Guide() => HandleAction(() => { using var guide = new Studio.GuideWindow(); guide.ShowDialog(this); });
    internal void ShowDirectory() => Folder(ProjectFolder);
    internal void OpenModelsFolder() => Folder(ModelsFolder);
    internal void Folder(string path) => HandleAction(() =>
    {
        Directory.CreateDirectory(path);
        using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    });

    internal List<UserTemplate> ReadTemplates() => TemplateShelf.ReadTemplates(ModelsFolder);
    internal async void ImportTemplate()
    {
        if (importing) return;
        using var dialog = new OpenFileDialog { Filter = "Projeto editável Somnium|*.somnium", Title = "Adicionar à biblioteca de modelos" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        importing = UseWaitCursor = true;
        try
        {
            using var service = new NativeSession();
            var data = await service.ValidateAsync(Read(dialog.FileName));
            if (IsDisposed) return;
            TemplateShelf.StoreTemplate(ModelsFolder, Software, data, data.S("name"));
            LibraryPanel.ReloadTemplates(true);
        }
        catch (Exception ex) { WarnUser(ex); }
        finally { importing = false; if (!IsDisposed) UseWaitCursor = false; }
    }
}
