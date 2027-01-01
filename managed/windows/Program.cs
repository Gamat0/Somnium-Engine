// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        try
        {
            // As preferências do sistema continuam valendo para o Player e o alto contraste.
            if (!SystemInformation.HighContrast && !args.Contains("--covers") && args.FirstOrDefault() != "--try-template"
                && !File.Exists(Path.Combine(AppContext.BaseDirectory, "Jogo.json")))
            {
                Application.SetColorMode(SystemColorMode.Dark);
                ToolStripManager.Renderer = new Studio.DarkMenuRenderer();
            }
            return DesktopLauncher.Run(args);
        }
        catch (Exception ex)
        {
            int test = Array.IndexOf(args, "--test");
            if (test >= 0 && args.Length > test + 1)
            {
                Directory.CreateDirectory(args[test + 1]);
                File.WriteAllText(Path.Combine(args[test + 1], "error.txt"), ex.ToString());
            }
            else if (!args.Contains("--covers"))
                MessageBox.Show(ex.Message, "Somnium • Windows", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }
}
