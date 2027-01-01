// SPDX-License-Identifier: MIT
using Microsoft.Win32;

namespace Somnium.Windows;

// A escolha é do usuário deste computador. O projeto e seus scripts nunca
// escolhem o programa executado nem fornecem argumentos de linha de comando.
internal sealed record CodeProgram(bool Internal = false, string? Executable = null)
{
    static string Config(string documents) => Path.Combine(documents, "Preferencias", "EditorCSharp.json");
    internal static CodeProgram ReadFrom(string documents)
    {
        try
        {
            var file = new FileInfo(Config(documents));
            if (file.Exists && file.Length < 16384)
                return JsonSerializer.Deserialize<CodeProgram>(File.ReadAllText(file.FullName)) ?? new();
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException)
        { Debug.WriteLine(error.Message); }
        return new();
    }

    internal void SaveTo(string documents)
    {
        string file = Config(documents);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string temp = file + "." + Id() + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(this));
            File.Move(temp, file, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    internal static bool IsCode(string? path) =>
        !string.IsNullOrWhiteSpace(path) && Path.IsPathFullyQualified(path) &&
        (string.Equals(Path.GetFileName(path), "Code.exe", StringComparison.OrdinalIgnoreCase) ||
         string.Equals(Path.GetFileName(path), "Code - Insiders.exe", StringComparison.OrdinalIgnoreCase)) &&
        File.Exists(path);

    internal static CodeProgram? Pick(IWin32Window owner)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Localizar o Visual Studio Code",
            Filter = "Visual Studio Code|Code.exe;Code - Insiders.exe", CheckFileExists = true
        };
        if (dialog.ShowDialog(owner) != DialogResult.OK) return null;
        if (!IsCode(dialog.FileName)) throw new InvalidDataException("Escolha Code.exe ou Code - Insiders.exe.");
        return new(false, dialog.FileName);
    }

    internal string? Locate()
    {
        if (Executable != null) return IsCode(Executable) ? Executable : null;
        foreach (string suffix in new[] { "", " - Insiders" })
        {
            string name = "Code" + suffix + ".exe";
            foreach (string hive in new[] { "HKEY_CURRENT_USER", "HKEY_LOCAL_MACHINE" })
            {
                try
                {
                    string key = hive + @"\Software\Microsoft\Windows\CurrentVersion\App Paths\" + name;
                    var path = (Registry.GetValue(key, "", null) as string)?.Trim('"');
                    if (IsCode(path)) return path;
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
                { Debug.WriteLine(error.Message); }
            }
            foreach (string folder in new[] {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) })
            {
                var path = Path.Combine(folder, "Microsoft VS Code" + suffix, name);
                if (IsCode(path)) return path;
            }
            // Inclui instalações em outros discos registradas apenas pelo bin\code.cmd.
            foreach (string entry in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            {
                string bin = Path.TrimEndingDirectorySeparator(entry.Trim().Trim('"'));
                if (!Path.IsPathFullyQualified(bin) || !Path.GetFileName(bin).Equals("bin", StringComparison.OrdinalIgnoreCase)) continue;
                string path = Path.Combine(Path.GetDirectoryName(bin)!, name);
                if (IsCode(path)) return path;
            }
        }
        return null;
    }

    // O comando de instalação pertence à cópia local do VS Code. Versões
    // recentes guardam a CLI sob uma pasta com o prefixo da revisão.
    internal static ProcessStartInfo InstallInfo(string program, string package)
    {
        if (!IsCode(program)) throw new FileNotFoundException("Localize o Code.exe pelo menu Editor de scripts.");
        var folder = Path.GetDirectoryName(program)!;
        var cli = Path.Combine(folder, "resources", "app", "out", "cli.js");
        if (!File.Exists(cli))
        {
            var launcher = Path.Combine(folder, "bin",
                Path.GetFileName(program).Contains("Insiders", StringComparison.OrdinalIgnoreCase) ?
                    "code-insiders.cmd" : "code.cmd");
            if (File.Exists(launcher) && new FileInfo(launcher).Length < 65536)
            {
                var revision = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(launcher),
                    @"\\([0-9a-fA-F]{7,40})\\resources\\app\\out\\cli\.js");
                if (revision.Success)
                    cli = Path.Combine(folder, revision.Groups[1].Value, "resources", "app", "out", "cli.js");
            }
        }
        if (!File.Exists(cli)) throw new FileNotFoundException("A instalação do VS Code não contém a ferramenta de linha de comando.");
        if (!File.Exists(package)) throw new FileNotFoundException("O pacote da extensão não está nesta instalação da Somnium.");
        var info = new ProcessStartInfo(program)
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = folder,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        info.Environment.Remove("VSCODE_DEV");
        info.Environment["ELECTRON_RUN_AS_NODE"] = "1";
        info.ArgumentList.Add(cli);
        info.ArgumentList.Add("--install-extension");
        info.ArgumentList.Add(Path.GetFullPath(package));
        return info;
    }

    internal static ProcessStartInfo LaunchInfo(string program, string workspace, string? name, int line, int column)
    {
        var info = new ProcessStartInfo(program) { UseShellExecute = false, WorkingDirectory = workspace };
        // Sem --reuse-window, para não substituir a pasta ativa de outro projeto.
        info.ArgumentList.Add(workspace);
        if (name != null)
        {
            var file = Path.Combine(workspace, "Scripts", ScriptWorkspace.FileName(name));
            info.ArgumentList.Add("--goto");
            info.ArgumentList.Add($"{file}:{Math.Max(1, line)}:{Math.Max(1, column)}");
        }
        return info;
    }
}
