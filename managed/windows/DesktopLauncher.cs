// SPDX-License-Identifier: MIT
using System.Runtime.InteropServices;

namespace Somnium.Windows;

internal enum ProjectKind { File, Template, Model, Recovery }

internal sealed record ProjectRequest(ProjectKind Kind, string Source, string? Title = null, string? Lesson = null)
{
    internal static ProjectRequest Open(string path)
    {
        HubProjects.CheckSource(path);
        return new(ProjectKind.File, ProjectPath(path));
    }
    internal static string ProjectPath(string path)
    {
        path = Path.GetFullPath(path);
        return Directory.Exists(path) ? Path.Combine(path, ProjectTree.Entry) : path;
    }
    internal static string Key(string path) => "editor/" + ProjectPath(path).ToUpperInvariant();

    internal static ProjectRequest? Parse(string[] args)
    {
        string? Get(string prefix) => args.FirstOrDefault(s => s.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
        if (Get("--open=") is string path) return Open(path) with { Lesson = Get("--lesson=") };
        if (Get("--recover=") is string backup) return new(ProjectKind.Recovery, Path.GetFullPath(backup));
        if (Get("--model=") is string model) return new(ProjectKind.Model, Path.GetFullPath(model), Get("--title="));
        if (Get("--template=") is string key) return new(ProjectKind.Template, key, Get("--title="));
        foreach (var arg in args)
        {
            string? study = arg switch
            {
                "--prisma" => "prism", "--bosque" => "forest", "--lume" => "hangar",
                "--observatorio" => "observatory", "--farois" => "duet", "--impactos" => "impact",
                "--luzes" => "pipelines", "--farol-solar" => "skybox", "--torque" => "torque",
                "--oficina" => "pendulum", _ => null
            };
            if (study != null) return new(ProjectKind.Template, study);
            if (!arg.StartsWith("--", StringComparison.Ordinal) && (Studio.IsProjectPath(arg) || HubProjects.UnityRoot(arg) != null))
                return Open(arg);
        }
        return null;
    }

    internal void AddArguments(ProcessStartInfo info)
    {
        string flag = Kind switch
        {
            ProjectKind.Template => "--template=", ProjectKind.Model => "--model=",
            ProjectKind.Recovery => "--recover=", _ => "--open="
        };
        info.ArgumentList.Add(flag + Source);
        if (Title != null) info.ArgumentList.Add("--title=" + Title);
        if (Lesson != null) info.ArgumentList.Add("--lesson=" + Lesson);
    }
}

internal static class DesktopLauncher
{
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int SetCurrentProcessExplicitAppUserModelID(string id);

    internal static string Documents => Path.GetFullPath(Environment.GetEnvironmentVariable("SOMNIUM_TEST_ROOT") ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Somnium"));
    internal static string HubKey => "hub/" + Documents.ToUpperInvariant();
    internal static bool Offscreen => Environment.GetEnvironmentVariable("SOMNIUM_TEST_ROOT") != null
        && Environment.GetEnvironmentVariable("SOMNIUM_TEST_OFFSCREEN") == "1";

    internal static int Run(string[] args)
    {
        bool player = File.Exists(Path.Combine(Root, "Jogo.json"));
        bool automated = args.Contains("--test") || args.Contains("--covers");
        bool warp = args.Contains("--warp");
        int at = Array.IndexOf(args, "--test");
        if (!player && args.Contains("--hub-checks") && at >= 0)
            return HubWindow.CheckWindows(Path.GetFullPath(args[at + 1]), warp);
        string exe = Path.GetFileName(Application.ExecutablePath);
        ProjectRequest? request = null;
        if (!player && !automated && args.FirstOrDefault() != "--try-template")
        {
            request = ProjectRequest.Parse(args);
            if (request == null && exe.Equals("Somnium.Editor.exe", StringComparison.OrdinalIgnoreCase))
            {
                SetCurrentProcessExplicitAppUserModelID("Somnium.Engine.Editor");
                request = PickProject(null);
                if (request == null) return 0;
            }
            if (request == null || exe.Equals("Somnium.Hub.exe", StringComparison.OrdinalIgnoreCase))
            {
                SetCurrentProcessExplicitAppUserModelID("Somnium.Engine.Hub");
                using var hub = new HubWindow(Documents, warp);
                using var instance = WindowInstance.TryAcquire(HubKey, hub);
                if (request != null) OpenEditor(request, warp);
                if (instance == null) return 0;
                Application.Run(hub);
                return 0;
            }
            SetCurrentProcessExplicitAppUserModelID("Somnium.Engine.Editor");
        }
        using var window = new Studio(args, request);
        bool preview = !player && !automated && args.Length >= 3 && args[0] == "--try-template";
        using var trial = preview ? WindowInstance.TryAcquire(PreviewKey(args[1],args[2]), window) : null;
        if (preview && trial == null) return 0;
        if (request is { Kind: ProjectKind.File } && !window.BindProject(request.Source)) return 0;
        Application.Run(window);
        return window.ExitCode;
    }

    internal static ProjectRequest? PickProject(Form? owner)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Abrir no Somnium Editor",
            Filter = "Projetos da Somnium|*.somnium;Projeto.somnium.json|Projeto em pasta|Projeto.somnium.json|Arquivo portátil|*.somnium",
            InitialDirectory = Path.Combine(Documents, "Projetos"), RestoreDirectory = true
        };
        return dialog.ShowDialog(owner) == DialogResult.OK ? ProjectRequest.Open(dialog.FileName) : null;
    }

    internal static ProjectRequest? PickTemplate(Form owner, string key)
    {
        string name = Read(TemplatePath(key)).S("name");
        string? title = Ask(owner, "Nome do projeto", name);
        return string.IsNullOrWhiteSpace(title) ? null : new(ProjectKind.Template, key, title);
    }
    internal static string TemplatePath(string key)
    {
        if (key.Length is 0 or > 64 || !key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            throw new InvalidDataException("Identificador de modelo inválido.");
        return Library(key + ".somnium");
    }

    internal static void OpenHub(bool warp)
    {
        if (!WindowInstance.Activate(HubKey)) Start("Somnium.Hub.exe", warp, null);
    }
    internal static int? OpenEditor(ProjectRequest? request, bool warp)
    {
        if (request == null || request.Kind == ProjectKind.File && WindowInstance.Activate(ProjectRequest.Key(request.Source))) return null;
        return Start("Somnium.Editor.exe", warp, request);
    }

    internal static string PreviewKey(string key, string look) => HubKey + "/preview/" + key + "/" + look;
    internal static int? OpenPreview(string key, string look, bool warp) =>
        WindowInstance.Activate(PreviewKey(key, look)) ? null : Start("Somnium.Editor.exe", warp, null, (key,look));

    static int Start(string host, bool warp, ProjectRequest? request, (string Key, string Look)? preview = null)
    {
        string file = Path.Combine(Root, host);
        // Uma publicação avulsa de desenvolvimento também funciona antes do empacotamento.
        if (!File.Exists(file)) file = Path.Combine(Root, "Somnium.exe");
        var info = new ProcessStartInfo(file) { UseShellExecute = false, WorkingDirectory = Root };
        if (preview is { } trial)
        {
            info.ArgumentList.Add("--try-template");
            info.ArgumentList.Add(trial.Key);
            info.ArgumentList.Add(trial.Look);
        }
        if (warp) info.ArgumentList.Add("--warp");
        request?.AddArguments(info);
        using var process = Process.Start(info) ?? throw new IOException("Não foi possível iniciar " + host);
        return process.Id;
    }
}
