// SPDX-License-Identifier: MIT
// Teste da API pública usada pelo editor e pelo player, sem janela, GPU ou WebView.
import fs from 'node:fs'
import path from 'node:path'
import { execFileSync } from 'node:child_process'

const root = process.cwd()
const runtime = path.resolve('build/d3d12/Runtime')
const work = fs.mkdtempSync(path.resolve('build/session-'))
const dotnet = path.resolve('.deps/dotnet')
const run = (...args) =>
  execFileSync(path.join(dotnet, 'dotnet.exe'), args, {
    cwd: work,
    stdio: 'inherit',
    windowsHide: true,
    timeout: 180000,
    env: {
      ...process.env,
      DOTNET_ROOT: dotnet,
      DOTNET_CLI_HOME: path.resolve('.deps/dotnet_home'),
      NUGET_PACKAGES: path.resolve('.deps/nuget'),
      DOTNET_CLI_TELEMETRY_OPTOUT: '1',
      DOTNET_GENERATE_ASPNET_CERTIFICATE: 'false',
    },
  })
try {
  const player = path.join(work, 'Runtime')
  fs.mkdirSync(player)
  for (const file of fs.readdirSync(runtime)) {
    if (file !== 'compiler.bin') fs.copyFileSync(path.join(runtime, file), path.join(player, file))
  }
  fs.writeFileSync(
    path.join(work, 'Check.csproj'),
    `<Project Sdk="Microsoft.NET.Sdk">
    <PropertyGroup>
      <OutputType>Exe</OutputType><TargetFramework>net10.0-windows</TargetFramework>
      <UseWindowsForms>true</UseWindowsForms><AllowUnsafeBlocks>true</AllowUnsafeBlocks>
      <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
      <UseSharedCompilation>false</UseSharedCompilation><NuGetAudit>false</NuGetAudit>
    </PropertyGroup>
    <ItemGroup><Compile Include="../../managed/windows/Runtime/*.cs" /></ItemGroup>
  </Project>`,
  )
  fs.writeFileSync(
    path.join(work, 'Program.cs'),
    String.raw`
using System.Text.Json.Nodes;
using Somnium.Windows;

static void Check(bool ok, string message) {
    if (!ok) throw new InvalidDataException(message);
}
static async Task Reject(Func<Task> call) {
    try { await call(); }
    catch (InvalidDataException) { return; }
    throw new InvalidDataException("Entrada inválida aceita.");
}
var root = args[0];
using var game = new NativeSession(Path.Combine(root,"build/d3d12/Runtime")) { Muted = true };
var errors = new List<string>();
game.Log += (message,error) => { if (error) errors.Add(message); };
var catalog = await game.EditorToolAsync("catalog", new JsonArray("box"));
Check(catalog["3D"]!["box"]!["mesh"]!["shape"]!.ToString() == "box", "Ferramenta C# ausente.");
await Reject(() => game.ValidateAsync(new JsonObject()));
foreach (var key in new[] { "prism", "doors", "stars", "archipelago", "boreal", "orbit" }) {
    var path = Path.Combine(root, "build/d3d12/Library", key + ".somnium");
    var project = await game.ValidateAsync(JsonNode.Parse(File.ReadAllText(path))!.AsObject());
    if (key == "stars") {
        var broken = project.DeepClone().AsObject();
        broken["scripts"]![0]!["code"] = "public class Quebrado {";
        await Reject(() => game.CompileAsync(broken));
    }
    await game.StartAsync(project);
    Check(game.State["kernel"]?.ToString() == "C++ x64", "Núcleo Windows ausente.");
    var source = game.Scene;
    int draws = 0;
    await game.RunExampleAsync(key, () => {
        draws++;
        Check(game.Scene["entities"]!.AsArray().Count > 0, "Cena vazia.");
        return Task.CompletedTask;
    });
    Check(draws > 10 && game.State["result"]!.ToString().Length > 0, "Resultado ausente.");
    Check(ReferenceEquals(source, game.Scene) == (key != "orbit"), "Troca inesperada de cena.");
    Check(errors.Count == 0, string.Join(", ",errors));
    Console.WriteLine($"{key} · {draws} quadros · {game.State["result"]}");
    await game.RestartAsync();
    Check(game.State["status"]!.ToString() == "playing" && game.State["frame"]!.GetValue<int>() == 0,
          "Reinício inválido.");
    if (key == "boreal") {
        Check(game.State["hiddenId"]!.ToString() != "", "Jogador de primeira pessoa visível.");
        var camera = game.Scene["entities"]!.AsArray().OfType<JsonObject>().First(e => e["camera"] != null);
        var rotation = camera["rotation"]!.ToJsonString();
        game.Language = "en";
        var mouse = new GameInput { Look = [12, -4], Pointer = [.25, -.75] };
        await game.TickAsync(1,mouse);
        Check(game.State["resume"]!.ToString() == "Resume", "Tradução ausente.");
        Check(mouse.Look[0] == 0 && rotation != camera["rotation"]!.ToJsonString(), "Mira imóvel.");
    }
    if (key != "orbit") continue;
    var scripts = await game.CompileAsync(project);
    Check(scripts["types"]!.AsArray().Count == 5,"Classes ausentes.");
    foreach (var script in project["scripts"]!.AsArray()) script!["code"] = "";
    using var exported = new NativeSession("Runtime") { Muted = true, SaveDirectory = "partidas" };
    await Reject(() => exported.CompileAsync(project));
    await exported.StartAsync(project, scripts:scripts);
    await exported.RunExampleAsync("orbit",() => Task.CompletedTask, 29);
    await exported.StartAsync(project, scripts:scripts);
    await exported.TickAsync(1, new GameInput());
    var hud = exported.Hud;
    await exported.TickAsync(1, new GameInput());
    Check(ReferenceEquals(hud, exported.Hud), "Interface reenviada sem alterações.");
    Check(System.Text.RegularExpressions.Regex.IsMatch(exported.Hud.ToJsonString(),@"Recorde\s+6"),
          "Progresso não restaurado.");
    await exported.StartAsync(project, project["scenes"]![1]!["id"]!.ToString(), scripts:scripts);
    Check(exported.Scene["name"]!.ToString() == "Setor 7", "Cena inicial incorreta.");
    await exported.TickAsync(480, new GameInput());
    Check(exported.State["status"]!.ToString() == "lost", "Derrota ausente.");
}
Console.WriteLine("6 vitórias, ferramentas C#, diagnóstico, idioma, reinício, exportação, progresso e derrota OK.");
`,
  )
  run('build', 'Check.csproj', '--nologo', '-v:q')
  run('bin/Debug/net10.0-windows/Check.dll', root)
} finally {
  fs.rmSync(work, { recursive: true, force: true, maxRetries: 4, retryDelay: 200 })
}
