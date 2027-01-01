// SPDX-License-Identifier: MIT
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Somnium.Windows;

internal sealed record ScriptUpdate(ScriptSource Source, bool Created, bool Conflict)
{
    public string Status => Created ? "Novo" : Conflict ? "Conferir conflito" : "Atualização";
}

// A biblioteca do compilador é a mesma do editor Web. A DLL Somnium.dll ao lado
// do editor Windows contém a interface do aplicativo, portanto não serve como API.
internal static class ScriptWorkspace
{
    const int TotalBytes = 32 * 1024 * 1024;
    static readonly UTF8Encoding Utf8 = new(false, true);
    static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    public static string FileName(string name)
    {
        name = name.Normalize();
        if (!Regex.IsMatch(name, @"\A[\p{L}_][\p{L}\p{N}_]{0,79}\.cs\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
            || Regex.IsMatch(name, @"\A(?:con|prn|aux|nul|com[1-9¹²³]|lpt[1-9¹²³])\.cs\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            throw new InvalidDataException("Use um nome válido de classe C# e até 80 caracteres. Arquivo " +
                name[..Math.Min(name.Length, 100)]);
        return name[..^3] + ".cs";
    }

    static string CheckText(string name, string code)
    {
        if (code.Length > 250_000 || code.Contains('\0'))
            throw new InvalidDataException(name + " contém dados inválidos ou excede 250 mil caracteres.");
        return code;
    }

    public static void Validate(IEnumerable<ScriptSource> files)
    {
        int total = 0;
        HashSet<string> names = new(Names);
        foreach (var file in files)
        {
            if (!names.Add(FileName(file.Name))) throw new InvalidDataException("Nome já utilizado. " + file.Name);
            if (names.Count > 512) throw new InvalidDataException("O projeto aceita 512 arquivos C#.");
            total += Utf8.GetByteCount(CheckText(file.Name, file.Code));
            if (total > TotalBytes) throw new InvalidDataException("O limite de 32 MiB de código foi ultrapassado.");
        }
    }

    static string Fingerprint(string code) =>
        Convert.ToHexString(SHA256.HashData(Utf8.GetBytes(code.ReplaceLineEndings("\n"))));

    public static byte[] ReadApi(string runtime) => ReadLibrary(runtime, "runtime.bin", "Somnium.dll");

    static byte[] ReadLibrary(string runtime, string archive, string name)
    {
        using var zip = ZipFile.OpenRead(Path.Combine(runtime, archive));
        var api = zip.GetEntry(name);
        if (api == null || api.Length is < 64 or > 16 * 1024 * 1024)
            throw new InvalidDataException(name + " ausente no runtime da Somnium.");
        using var input = api.Open();
        var bytes = new byte[api.Length];
        input.ReadExactly(bytes);
        return bytes;
    }

    internal static bool UsesAdapter(IEnumerable<ScriptSource> files) =>
        files.Any(f => f.Code.Contains("UnityEngine") || f.Code.Contains("MonoBehaviour"));

    public static string Export(JsonObject project, string folder, string runtime, bool live = false)
    {
        var files = project.Objects("scripts").Select(ScriptSource.Read).ToList();
        Validate(files);
        var api = ReadApi(runtime);
        bool unity = UsesAdapter(files);
        var adapter = unity ? ReadLibrary(runtime, "compiler.bin", "Somnium.Compiler.dll") : null;
        string license = File.ReadAllText(Path.Combine(runtime, "Licencas.txt"));
        int notices = license.IndexOf("\nlicenses/", StringComparison.Ordinal);
        if (notices > 0) license = license[..notices];
        // Uma nova pasta a cada exportação. Nunca sobrescrever fontes já abertas numa IDE.
        string label = Regex.Replace(project.S("name"), @"[^\p{L}\p{N}_-]+", "-").Trim('-');
        if (label.Length > 28) label = label[..28];
        string output = Path.Combine(folder, live ? $"Somnium-{label}-{DateTime.Now:yyyyMMdd-HHmmss}-{Id()[..6]}" :
            $"Somnium-CSharp-{DateTime.Now:yyyyMMdd-HHmmss}");
        if (Directory.Exists(output)) output += "-" + Id()[..6];
        string staging = output + ".part-" + Id();
        string scripts = Directory.CreateDirectory(Path.Combine(staging, "Scripts")).FullName;
        File.WriteAllBytes(Path.Combine(staging, "Somnium.dll"), api);
        if (adapter != null) File.WriteAllBytes(Path.Combine(staging, "Somnium.Compiler.dll"), adapter);
        File.WriteAllText(Path.Combine(staging, "Projeto.csproj"), ProjectFile(unity));
        var guide = live ? Readme.Replace("No editor, importe a pasta de scripts.",
            "Ao voltar à Somnium, os .cs conhecidos são atualizados. Para novos arquivos, use Revisar alterações do VS Code.") : Readme;
        File.WriteAllText(Path.Combine(staging, "LEIA-ME.txt"), guide + (unity ? "\n\n" + UnityGuide : ""));
        File.WriteAllText(Path.Combine(staging, "LICENCA-Somnium.txt"), license);
        File.WriteAllText(Path.Combine(staging, ".gitignore"), "bin/\nobj/\nGerados/\n.vs/\n*.user\n*.suo\n");
        var manifest = new
        {
            format = 1,
            engine = Application.ProductVersion,
            framework = "net10.0",
            language = "C# 14",
            project = new { id = project.S("id"), name = project.S("name"), version = project.S("version") },
            scripts = files.Select(f => new { id = f.Id, name = FileName(f.Name), sha256 = Fingerprint(f.Code) })
        };
        File.WriteAllText(Path.Combine(staging, "Somnium.json"),
            JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
        foreach (var file in files)
            File.WriteAllText(Path.Combine(scripts, FileName(file.Name)), file.Code, Utf8);
        Directory.Move(staging, output);
        return output;
    }

    static string ReadText(string path, int limit)
    {
        var file = new FileInfo(path);
        if ((file.Attributes & FileAttributes.ReparsePoint) != 0 || file.Length > limit)
            throw new InvalidDataException("Arquivo grande demais ou link em " + file.Name);
        using var input = File.OpenRead(path);
        // Tamanho conferido de novo na própria stream para manter a leitura limitada.
        if (input.Length > limit) throw new InvalidDataException("Arquivo grande demais. " + file.Name);
        byte[] bytes = new byte[input.Length];
        input.ReadExactly(bytes);
        try { return Utf8.GetString(bytes).TrimStart('\uFEFF'); }
        catch (DecoderFallbackException) { throw new InvalidDataException("Salve o arquivo como UTF-8. " + file.Name); }
    }

    static DirectoryInfo ScriptsDirectory(string chosen)
    {
        var parent = new DirectoryInfo(Path.GetFullPath(chosen));
        if (Directory.Exists(Path.Combine(parent.FullName, "Scripts")))
            parent = new DirectoryInfo(Path.Combine(parent.FullName, "Scripts"));
        if (!parent.Exists || parent.Parent == null || !Names.Equals(parent.Name, "Scripts") ||
            (parent.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("Selecione a pasta Scripts ou a pasta que contém Projeto.csproj.");

        return parent;
    }

    internal static Dictionary<string, string> ReadSources(DirectoryInfo parent)
    {
        int bytes = 0;
        var sources = new Dictionary<string, string>(Names);
        foreach (var info in parent.EnumerateFiles("*.cs", SearchOption.TopDirectoryOnly))
        {
            string name = FileName(info.Name);
            var code = CheckText(name, ReadText(info.FullName, 1_000_003));
            if (!sources.TryAdd(name, code)) throw new InvalidDataException("Arquivo repetido. " + name);
            if (sources.Count > 512) throw new InvalidDataException("A pasta excede 512 arquivos.");
            bytes += Utf8.GetByteCount(code);
            if (bytes > TotalBytes) throw new InvalidDataException("A pasta de fontes excede 32 MiB.");
        }
        return sources;
    }

    public static List<ScriptUpdate> Compare(JsonObject project, string chosen)
    {
        var parent = ScriptsDirectory(chosen);
        var original = project.Objects("scripts").Select(ScriptSource.Read).ToList();
        Validate(original);
        var local = original.ToDictionary(s => FileName(s.Name), Names);
        var baseline = new Dictionary<string, string>(Names);
        string manifest = Path.Combine(parent.Parent!.FullName, "Somnium.json");
        if (File.Exists(manifest))
        {
            var meta = JsonNode.Parse(ReadText(manifest, 512 * 1024))?.AsObject();
            if (meta?["project"].S("id") == project.S("id"))
            {
                foreach (var f in meta.Objects("scripts"))
                    if (local.TryGetValue(f.S("name"), out var src) && f.S("id") == src.Id)
                        baseline[f.S("name")] = f.S("sha256");
            }
        }

        var sources = ReadSources(parent);
        List<ScriptUpdate> changes = [];
        foreach (var (name, code) in sources)
        {
            if (!local.TryGetValue(name, out var old))
            {
                changes.Add(new(new(Id(), name, code), true, false));
                continue;
            }
            string incoming = Fingerprint(code), current = Fingerprint(old.Code);
            baseline.TryGetValue(name, out var exported);
            // As alterações feitas só no editor permanecem intactas e um conflito
            // exige escolha explícita. Sem manifesto não há versão-base confiável.
            if (incoming == current || incoming == exported) continue;
            changes.Add(new(old with { Code = code }, false, current != exported));
        }
        if (sources.Count == 0) throw new InvalidDataException("A pasta Scripts não tem arquivos .cs.");
        return changes.OrderByDescending(c => c.Conflict).ThenBy(c => c.Source.Name, Names).ToList();
    }

    public static void Apply(JsonObject project, IReadOnlyList<ScriptSource> updates)
    {
        var all = project.Objects("scripts").Select(ScriptSource.Read).ToDictionary(s => s.Id);
        foreach (var file in updates) all[file.Id] = file;
        Validate(all.Values);
        foreach (var file in updates)
        {
            if (project.Item("scripts", file.Id) is JsonObject existing) existing["code"] = file.Code;
            else project.A("scripts").Add(file.ToJson());
        }
    }

    static string ProjectFile(bool unity) => $"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <OutputType>Library</OutputType>
            <AssemblyName>Somnium.Game</AssemblyName>
            <LangVersion>14.0</LangVersion>
            <ImplicitUsings>disable</ImplicitUsings>
            <Nullable>disable</Nullable>
            <AllowUnsafeBlocks>false</AllowUnsafeBlocks>
            <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
            <Deterministic>true</Deterministic>
            {(unity ? UnityProperties : "")}
          </PropertyGroup>
          <ItemGroup>
            {(unity ? UnityFiles : "<Compile Include=\"Scripts/*.cs\" />")}
            <Reference Include="Somnium">
              <HintPath>Somnium.dll</HintPath>
              <Private>false</Private>
            </Reference>
          </ItemGroup>
          {(unity ? UnityCheck : "")}
        </Project>
        """;

    const string UnityProperties = """
        <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
            <CompilerGeneratedFilesOutputPath>Gerados</CompilerGeneratedFilesOutputPath>
            <WarningsAsErrors>$(WarningsAsErrors);CS8032;CS8784;CS8785;CS9057</WarningsAsErrors>
        """;

    const string UnityFiles = """
        <AdditionalFiles Include="Scripts/*.cs" />
            <Analyzer Include="Somnium.Compiler.dll" />
        """;

    const string UnityCheck = """
        <Target Name="ConferirAdaptador" BeforeTargets="CoreCompile">
            <Error Condition="!Exists('Somnium.Compiler.dll')" Text="Mantenha Somnium.Compiler.dll na pasta do projeto." />
          </Target>
          <Target Name="ConferirFontesSomnium" AfterTargets="CoreCompile" Condition="'$(DesignTimeBuild)' != 'true'">
            <ItemGroup><FonteSomnium Include="Scripts/*.cs" /></ItemGroup>
            <Error Condition="!Exists('$(CompilerGeneratedFilesOutputPath)/Somnium.Compiler/Somnium.Compiler.WorkspaceGenerator/%(FonteSomnium.Filename).cs')"
                   Text="O adaptador não gerou %(FonteSomnium.Filename).cs. Reconstrua o projeto com o SDK .NET 10 e o compilador exportado." />
          </Target>
        """;

    const string UnityGuide = """
        Este projeto contém fontes Unity. Mantenha Somnium.Compiler.dll na raiz.
        Edite os originais em Scripts. A cada dotnet build Projeto.csproj, o gerador
        Roslyn do SDK .NET 10 adapta os scripts para a API Somnium. Consulte as cópias
        em Gerados. Alterações nessas cópias são descartadas e não são importadas.
        A extensão Somnium • Scripts C# oferece sugestões diretamente nos originais,
        inclusive para a parte compatível de UnityEngine e MonoBehaviour.
        """;

    const string Readme = """
        Somnium   /   Scripts C#

        Abra Projeto.csproj no Visual Studio ou esta pasta inteira no VS Code.
        Para sugestões sem SDK, instale Somnium • Scripts C# pelo menu Scripts >
        Editor de scripts > Instalar assistência C# no VS Code ou pelo arquivo VSIX.
        Em Scripts, use Ctrl+Espaço para completar, F12 para ir à definição e
        Ctrl+Shift+Espaço para consultar os parâmetros da chamada.
        Para verificar localmente com o SDK .NET 10, execute dotnet build Projeto.csproj.
        A simulação da Somnium executa uma parte das APIs disponíveis no SDK.

        Mantenha Somnium.dll e Somnium.json na raiz. Salve as fontes em UTF-8 na pasta Scripts.
        Um script anexável usa uma classe derivada de SomniumBehaviour com o mesmo nome do arquivo.

        No editor, importe a pasta de scripts. Confira as alterações e compile antes de jogar.
        O nome identifica cada arquivo. Um nome novo cria um script. Arquivos ausentes são preservados.
        O editor importa somente fontes .cs e ignora o projeto e os binários externos.

        Guarde também o projeto .somnium completo para preservar suas cenas e recursos.
        """;
}
