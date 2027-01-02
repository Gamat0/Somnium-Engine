// SPDX-License-Identifier: MIT
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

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
    // A reserva é do caminho efetivo, inclusive por junção, nome curto ou prefixo estendido.
    // O arquivo pode ser substituído a cada salvamento. Seu identificador em disco não é estável.
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    static extern SafeFileHandle CreateFileW(string path, uint access, FileShare share, nint security,
        FileMode mode, uint flags, nint template);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern uint GetFinalPathNameByHandleW(SafeFileHandle file, [Out] char[] name, uint capacity, uint flags);

    static string RegistrationPath(string path)
    {
        // Acesso só aos metadados. Para Salvar como, resolva o ancestral que já existe.
        const uint BackupSemantics = 0x02000000;
        string? current = path;
        while (current != null)
        {
            using var handle = CreateFileW(current, 0, FileShare.ReadWrite | FileShare.Delete, 0, FileMode.Open, BackupSemantics, 0);
            if (handle.IsInvalid)
            {
                if (Marshal.GetLastWin32Error() is not (2 or 3)) break;
                current = Path.GetDirectoryName(current);
                continue;
            }
            char[] buffer = new char[512];
            uint count = GetFinalPathNameByHandleW(handle, buffer, (uint)buffer.Length, 0);
            if (count >= buffer.Length && count <= 32768)
            {
                buffer = new char[count];
                count = GetFinalPathNameByHandleW(handle, buffer, (uint)buffer.Length, 0);
            }
            if (count > 0 && count < buffer.Length)
                path = Path.Join(new string(buffer, 0, (int)count), path[current.Length..]);
            break;
        }
        if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) return @"\\" + path[8..];
        return path.StartsWith(@"\\?\", StringComparison.Ordinal) && path.Length > 6 && path[5] == ':' ? path[4..] : path;
    }
    internal static string Key(string path) => "editor/" + RegistrationPath(ProjectPath(path)).ToUpperInvariant();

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
        if (request is { Kind: ProjectKind.File } && !NeedsEditor(request.Source)) return 0;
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
    // O registro atômico em BindProject continua decidindo uma corrida entre dois processos.
    internal static bool NeedsEditor(string path)
    {
        HubProjects.RequireOutsideTrash(path);
        if (WindowInstance.Activate(ProjectRequest.Key(path))) return false;
        if (!File.Exists(path))
            throw new IOException("Projeto indisponível. Atualize o Hub com F5 e use Localizar se o arquivo mudou de lugar.\n" + path);
        return true;
    }
    internal static int? OpenEditor(ProjectRequest? request, bool warp)
    {
        if (request == null || request.Kind == ProjectKind.File && !NeedsEditor(request.Source)) return null;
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
