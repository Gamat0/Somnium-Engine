// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Os testes não tocam no perfil da IDE nem iniciam um editor instalado.
    // Usam a geração e leitura reais dos arquivos, incluindo a API de runtime.
    async Task VerifyCodeIntegration(Action<bool, string> check)
    {
        LoadProject(Read(Library("flat.somnium")));
        CreateEntity("empty");
        string id = Id();
        const string a = "using Somnium;\npublic class Ação : SomniumBehaviour\n{\n    public int valor = 7;\n}\n";
        var file = new ScriptSource(id, "Ação.cs", a).ToJson();
        string ReadCode() => project.Item("scripts", id).S("code");
        var executable = new CodeProgram().Locate();
        // Somente inspecionar o comando. Não instalar nada no perfil usado pela suíte.
        string installation = Path.Combine(test!, "VS Code de teste " + Guid.NewGuid().ToString("N"));
        string fakeExe = Path.Combine(installation, "Code.exe");
        string fakeCli = Path.Combine(installation, "abc1234567", "resources", "app", "out", "cli.js");
        Directory.CreateDirectory(Path.GetDirectoryName(fakeCli)!);
        Directory.CreateDirectory(Path.Combine(installation, "bin"));
        File.WriteAllText(fakeExe, "");
        File.WriteAllText(fakeCli, "");
        File.WriteAllText(Path.Combine(installation, "bin", "code.cmd"), @"%~dp0..\abc1234567\resources\app\out\cli.js");
        var install = CodeProgram.InstallInfo(fakeExe, CodePackage);
        check(!install.UseShellExecute && install.CreateNoWindow && install.FileName == fakeExe &&
            install.Environment["ELECTRON_RUN_AS_NODE"] == "1" &&
            install.ArgumentList.SequenceEqual([fakeCli, "--install-extension", CodePackage]),
            "Comando de instalação do VSIX pela CLI do VS Code sem executar comandos do projeto");
        string exe = executable ?? Path.Combine(test!, "Programa de teste", "Code.exe");
        var previous = CodeProgram.ReadFrom(Documents);
        try
        {
            var configured = new CodeProgram(true, exe);
            configured.SaveTo(Documents);
            check(CodeProgram.ReadFrom(Documents) == configured && !CodeProgram.IsCode("Code.exe") &&
                !CodeProgram.IsCode(Application.ExecutablePath), "Preferência de editor local e recusa de executáveis de projeto");
        }
        finally { previous.SaveTo(Documents); }
        string start = project.ToJsonString();
        try { LaunchCode(exe, file, true, 1, 1, _ => throw new IOException("teste")); }
        catch (IOException error) when (error.Message == "teste") { }
        check(project.ToJsonString() == start && codeWorkspace == null, "Uma falha ao iniciar a IDE não deixa componentes órfãos");
        ProcessStartInfo info = null!;
        LaunchCode(exe, file, true, 4, 16, x => info = x);
        var session = codeWorkspace!;
        string path = Path.Combine(session.Sources.FullName, "Ação.cs");
        check(!info.UseShellExecute && info.FileName == exe && info.WorkingDirectory == session.Folder &&
            info.ArgumentList.SequenceEqual([session.Folder, "--goto", path + ":4:16"]),
            "VS Code recebe pasta, arquivo acentuado, linha e coluna sem passar pelo shell");
        check(ReadCode() == a && ActiveEntity!.Objects("components").Single().S("script") == id &&
            File.ReadAllText(path) == a && File.Exists(Path.Combine(session.Folder, "Projeto.csproj")) &&
            File.Exists(Path.Combine(session.Folder, "Somnium.dll")), "Criar, anexar e exportar o script com a API da Somnium");
        File.WriteAllText(Path.Combine(test!, "code-launch.json"), JsonSerializer.Serialize(new
        { program = executable, arguments = info.ArgumentList, workspace = session.Folder, file = path }, Pretty));
        string component = ActiveEntity!.A("components")[0].S("id");
        ActiveEntity!.A("components")[0]!["values"]!["valor"] = 93;
        int history = undo.Count;
        LaunchCode(exe, file, false, 0, 0, x => info = x);
        check(codeWorkspace == session && info.ArgumentList.Last().EndsWith(":1:1") && undo.Count == history,
            "Reabrir o script reutiliza a pasta e não altera o histórico");
        string b = a.Replace("7;", "42;");
        File.WriteAllText(path, b);
        CheckCodeChanges();
        check(ReadCode() == b && undo.Count == history + 1 && ActiveEntity!.A("components")[0].S("id") == component,
            "A volta ao editor atualiza o código sem trocar os IDs dos componentes");
        History(false);
        CheckCodeChanges();
        check(ReadCode() == a && undo.Count == history && File.ReadAllText(path) == b, "Desfazer a importação é estável e preserva o .cs");
        History(true);
        string c = b.Replace("42;", "17;");
        File.WriteAllText(path, c);
        CheckCodeChanges();
        check(ReadCode() == c && undo.Count == history + 2, "Duas edições externas consecutivas avançam a base de comparação");
        check(ScriptStatus == "Compilando alterações do VS Code…", "O Inspetor identifica a compilação iniciada pela IDE");
        // Aguarde o analisador real do editor. Não substitua o resultado por uma compilação do teste.
        for (int i = 0; i < 600 && cachedAnalysis == null && ScriptStatus != "Erro na análise de scripts"; i++)
            await Task.Delay(50);
        check(ScriptMetadataReady && cachedAnalysis?.Success == true && ScriptStatus == "Compilado" &&
            scriptTypes[id].Objects("fields").Single().N("initial") == 17 &&
            ActiveEntity!.A("components")[0]!["values"].N("valor") == 93,
            "Recompilar automaticamente o código externo atualiza o padrão e mantém o valor serializado da instância");
        using var worker = new NativeSession();
        string savedFile = Path.Combine(test!, "Código com espaços.somnium");
        SaveTo(savedFile);
        var reopened = await worker.ValidateAsync(Read(savedFile));
        check(reopened.Item("scripts", id).S("code") == c &&
            reopened.Objects("scenes").SelectMany(s => s.Objects("entities")).SelectMany(o => o.Objects("components"))
                .Single(c => c.S("id") == component)["values"].N("valor") == 93,
            "Ao reabrir o arquivo, o código atualizado e a edição do componente permanecem juntos");
        File.WriteAllText(path, c.ReplaceLineEndings("\r\n"));
        CheckCodeChanges();
        check(ReadCode() == c && undo.Count == history + 2, "Não gerar edição só por trocar LF por CRLF");
        Change(() => project.Item("scripts", id)!["code"] = a);
        File.WriteAllText(path, b);
        string extra = Path.Combine(session.Sources.FullName, "Novo.cs");
        File.WriteAllText(extra, "public class Novo {}");
        var changes = session.Compare(ScriptSnapshot());
        CheckCodeChanges();
        check(changes.Count == 2 && changes[0].Conflict && changes[1].Created && ReadCode() == a &&
            ScriptSnapshot().Length == 1 && File.ReadAllText(path) == b, "Conflitos e arquivos novos exigem revisão explícita");
        File.WriteAllBytes(path, [0xff, 0xfe, 0x00]);
        bool invalid = false;
        try { session.Compare(ScriptSnapshot()); } catch (InvalidDataException) { invalid = true; }
        check(invalid && ReadCode() == a, "Dados externos inválidos não alteram o projeto");
        File.WriteAllText(path, c);
        File.Delete(extra);
        LaunchCode(exe, project.Item("scripts", id), false, 3, 1, x => info = x);
        check(codeWorkspace != session && File.ReadAllText(path) == c &&
            File.ReadAllText(Path.Combine(codeWorkspace!.Sources.FullName, "Ação.cs")) == a,
            "Editar localmente e reabrir preserva a cópia externa anterior");
        var otherWorkspace = codeWorkspace!;
        var second = new ScriptSource(Id(), "Segundo.cs", "using Somnium; public class Segundo : SomniumBehaviour {}");
        LaunchCode(exe, second.ToJson(), true, 1, 1, x => info = x);
        check(codeWorkspace == otherWorkspace && File.ReadAllText(Path.Combine(otherWorkspace.Sources.FullName, second.Name)) == second.Code
            && SyncCode() == 0, "Adicionar outro script mantém a mesma pasta e as demais abas da IDE");
        LoadProject(reopened);
        check(codeWorkspace == null && ReadCode() == c, "Trocar de projeto desconecta a pasta anterior");
        await VerifyScriptRequirements(check, worker);
    }

    async Task VerifyScriptRequirements(Action<bool, string> check, NativeSession worker)
    {
        LoadProject(Read(Library("space.somnium")));
        CreateEntity("empty");
        string primary = selected;
        JsonObject AddFile(string name, string source)
        {
            var f = new ScriptSource(Id(), name + ".cs", "using UnityEngine;\n" + source).ToJson();
            project.A("scripts").Add(f);
            return f;
        }
        var sound = AddFile("SomMotor", """
            [AddComponentMenu(""), RequireComponent(typeof(AudioSource))]
            public class SomMotor : MonoBehaviour {}
            """);
        var motor = AddFile("Motor", """
            [DisallowMultipleComponent, AddComponentMenu("Veículos/Motor do carro", -10)]
            [RequireComponent(typeof(SomMotor), typeof(Rigidbody), typeof(CapsuleCollider))]
            public class Motor : MonoBehaviour { public float potencia = 60; }
            """);
        var cycle = AddFile("Pista", "[RequireComponent(typeof(Pista))] public class Pista : MonoBehaviour {}");
        var analysis = await ScriptAnalysis.Analyze(worker, ScriptSnapshot());
        Expect(analysis.Success, string.Join(Environment.NewLine, analysis.Issues));
        AcceptAnalysis(analysis, false);
        var options = AvailableComponents(ActiveEntity!);
        var command = options.Single(o => o.Title == "Motor do carro");
        PickFromViewport("", false);
        check(!showSceneProperties && InspectedObject == null && selection.Count == 0,
            "Limpar pela Cena esvazia a seleção e o Inspetor");
        PickEntity(primary);
        var dragged = Entries("scripts").Single(e => e.Id == motor.S("id"));
        var end = bottom.PointToClient(details.PointToScreen(new Point(20, 20)));
        DropAsset(dragged, end, false);
        check(dropAllowed && dropHint.Contains("Motor") && ActiveEntity!.A("components").Count == 0,
            "Arrastar do Projeto mostra o destino sem editar o objeto");
        DropAsset(dragged, end, true);
        check(dropHint == "" && ActiveEntity!.A("components").Count == 2, "Soltar no Inspetor anexa script e dependências");
        History(false);
        check(ActiveEntity!.A("components").Count == 0, "Desfazer o arraste remove o conjunto inteiro");
        command = AvailableComponents(ActiveEntity!).Single(o => o.Title == "Motor do carro");
        check(command.Group == "Veículos" && command.Order == -10 && command.Matches("Motor.cs")
            && options.All(o => !o.Id.EndsWith("/" + sound.S("id"))), "Personalizar categoria, nome, ordem e visibilidade de componentes C#");
        int count = undo.Count;
        command.Run();
        var obj = ActiveEntity!;
        check(obj["sound"] != null && obj["collider"].S("shape") == "capsule" && obj["collider"].S("type") == "dynamic" &&
            obj.Objects("components").Select(c => c.S("script")).SequenceEqual([sound.S("id"), motor.S("id")]) &&
            undo.Count == count + 1, "RequireComponent resolve dependências C# e nativas em uma única edição");
        var validated = await worker.ValidateAsync(project);
        check(validated.Item("scenes", scene.S("id"))!.Item("entities", primary)!.A("components").Count == 2,
            "O projeto com componentes exigidos pode ser reaberto");
        check(AvailableComponents(obj).Single(o => o.Title == "Motor do carro").Block != null,
            "DisallowMultipleComponent bloqueia inclusão duplicada na paleta");
        CopyComponent(obj, "components", obj.Objects("components").Last());
        bool rejected = false;
        try { await PasteComponents(componentData!, [primary]); }
        catch (InvalidDataException) { rejected = true; }
        componentData = null;
        check(rejected && undo.Count == count + 1, "Colar como novo também respeita instâncias exclusivas");
        AttachScript(cycle);
        check(obj.A("components").Count == 2 && undo.Count == count + 1, "Rejeitar ciclos sem criar componentes parciais");
        History(false);
        check(ActiveEntity!["sound"] == null && ActiveEntity!["collider"] == null && ActiveEntity!.A("components").Count == 0,
            "Desfazer reverte o conjunto de dependências");
        CreateEntity("empty");
        var other = ActiveEntity!;
        other["parent"] = primary;
        PickManyFromViewport([other.S("id"), primary], false);
        string prior = project.ToJsonString();
        count = undo.Count;
        AttachScript(project.Item("scripts", motor.S("id"))!);
        check(undo.Count == count && prior == project.ToJsonString(), "Uma dependência física inválida cancela todo o lote");
    }
}
