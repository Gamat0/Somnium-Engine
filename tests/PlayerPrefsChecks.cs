// SPDX-License-Identifier: MIT
using System.Text.Json.Nodes;
using Somnium.Windows;

internal static class PlayerPrefsChecks
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    private static async Task Main()
    {
        // O harness cria o projeto e os diretórios temporários antes deste programa.
        var source = JsonNode.Parse(File.ReadAllText("project.json"))!.AsObject();
        using var game = new NativeSession("Runtime") { Muted = true };
        var errors = new List<string>();
        game.Log += (text, error) => { if (error) errors.Add(text); };
        var code = await game.CompileAsync(source);

        async Task Run(string? folder, string project, string mode)
        {
            errors.Clear();
            var copy = source.DeepClone().AsObject();
            copy["id"] = project;
            copy["scenes"]![0]!["entities"]![0]!["components"]![0]!["values"]!["mode"] = mode;
            game.SaveDirectory = folder;
            await game.StartAsync(copy, scripts: code);
            await game.TickAsync(1, new GameInput());
            Check(game.State["kernel"]?.ToString() == "C++ x64", "O teste precisa do núcleo nativo.");
            Check(game.State["message"]?.ToString() == mode,
                $"Falha no perfil {folder}/{project} durante {mode}. " + string.Join("\n", errors));
        }

        await Run("perfil-A", "jogo-A", "empty");
        Check(!Directory.Exists("perfil-A"), "Ler criou dados.");
        await Run("perfil-A", "jogo-A", "write");
        Check(errors.Count == 0, string.Join("\n", errors));
        string file = Directory.GetFiles("perfil-A", "*.prefs.json").Single();
        string progress = Directory.GetFiles("perfil-A", "*.json").Single(x => x != file);
        string numeric = File.ReadAllText(progress);
        var data = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
        Check(data["version"]!.GetValue<int>() == 1 && data["entries"]!.AsArray().Count == 6, "Formato incorreto.");
        Check(!Directory.EnumerateFiles("perfil-A", "*.tmp").Any(), "Arquivo temporário abandonado.");
        await Run("perfil-B", "jogo-A", "empty");
        await Run("perfil-A", "jogo-B", "empty");
        await Run(null, "jogo-A", "write");
        await Run(null, "jogo-A", "empty");
        await Run("perfil-A", "jogo-A", "read");
        await Run("perfil-A", "jogo-A", "clear");
        await Run("perfil-A", "jogo-A", "cleared");
        Check(numeric == File.ReadAllText(progress), "DeleteAll alterou Game.Save.");
        foreach (string invalid in new[] { "{", """{"version":9,"entries":[]}""", new string('A', 262145) })
        {
            File.WriteAllText(file, invalid);
            await Run("perfil-A", "jogo-A", "write");
            Check(errors.Any(text => text.Contains("PlayerPrefs")) && File.ReadAllText(file) == invalid,
                "O arquivo inválido foi sobrescrito ou não houve aviso.");
        }
        Console.WriteLine("PlayerPrefs • NativeSession, C++ x64, perfis, projetos, modo em memória e proteção de dados.");
    }
}
