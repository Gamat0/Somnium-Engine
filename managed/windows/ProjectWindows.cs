// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    WindowInstance? projectInstance;
    void Browse()
    {
        try { DesktopLauncher.OpenEditor(DesktopLauncher.PickProject(this), warp); }
        catch (Exception e) { Failure(e); }
    }
    void Template(string key)
    {
        if (busy) return;
        try { DesktopLauncher.OpenEditor(DesktopLauncher.PickTemplate(this, key), warp); }
        catch (Exception e) { Failure(e); }
    }
    void OpenFile(string path)
    {
        try { DesktopLauncher.OpenEditor(ProjectRequest.Open(path), warp); }
        catch (Exception e) { Failure(e); }
    }
    void OpenHub()
    {
        try { DesktopLauncher.OpenHub(warp); }
        catch (Exception e) { Failure(e); }
    }
    async Task OpenInitialProject(ProjectRequest request)
    {
        switch (request.Kind)
        {
            case ProjectKind.Template:
                var data = Read(DesktopLauncher.TemplatePath(request.Source));
                data["id"] = Id();
                if (request.Title != null)
                {
                    if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Length > 256)
                        throw new InvalidDataException("O nome do projeto precisa ter de 1 a 256 caracteres.");
                    data["name"] = request.Title;
                }
                LoadProject(data); WelcomeStudy(request.Source);
                break;
            case ProjectKind.Model:
                var model = await CreateFromModel(request.Source, request.Title ?? "");
                if (!IsDisposed) LoadProject(model);
                break;
            case ProjectKind.Recovery:
                await RestoreSnapshot(Read(request.Source));
                break;
            case ProjectKind.File:
                var path = request.Source;
                HubProjects.RequireOutsideTrash(path);
                var tree = ProjectTree.Matches(path) ? new ProjectTree(Path.GetDirectoryName(path)!) : null;
                var stamp = File.GetLastWriteTimeUtc(path);
                using (var service = new NativeSession())
                {
                    byte[]? digest = null;
                    var validated = await service.ValidateAsync(tree?.ReadProject() ?? ReadPortable(path, out digest));
                    if (IsDisposed) return;
                    LoadProject(validated, path); written = stamp; portableDigest = digest; sourceFolder = tree; UpdateTitle();
                    if (request.Lesson != null && Array.IndexOf(StudyKeys, request.Lesson) is int study && study >= 0
                        && project.Objects("scripts").Any(s => s.S("name") == StudyScripts[study])) WelcomeStudy(request.Lesson);
                    RecentProjects.Remember(Documents, path, project, gpu);
                }
                break;
        }
    }

    internal bool BindProject(string path)
    {
        projectInstance = WindowInstance.TryAcquire(ProjectRequest.Key(path), this);
        return projectInstance != null;
    }

    // O nome antigo continua reservado se Salvar como falhar.
    void WriteProject(string path, Action write)
    {
        if (projectInstance != null && string.Equals(filename, path, StringComparison.OrdinalIgnoreCase))
        {
            write();
            RecentProjects.Remember(Documents, path, project, gpu, Hub.VersionName);
            return;
        }
        var next = WindowInstance.TryAcquire(ProjectRequest.Key(path), this)
            ?? throw new IOException("Esse projeto já está aberto em outro editor. Escolha outro arquivo.");
        try { write(); }
        catch { next.Dispose(); throw; }
        projectInstance?.Dispose();
        projectInstance = next;
        RecentProjects.Remember(Documents, path, project, gpu, Hub.VersionName);
    }
}
