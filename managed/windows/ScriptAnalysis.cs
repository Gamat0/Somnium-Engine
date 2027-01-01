// SPDX-License-Identifier: MIT
using System.Text.RegularExpressions;

namespace Somnium.Windows;

internal sealed record ScriptIssue(string File, int Line, int Column, int Length, string Code, string Message, bool Error)
{
    public override string ToString() => (File.Length == 0 ? "" : $"{File}({Line},{Column}) · ") +
        (Code.Length == 0 ? "" : Code + " · ") + Message;

    public static ScriptIssue From(JsonObject diagnostic) => new(
        diagnostic.S("file"), (int)diagnostic.N("line"), (int)diagnostic.N("column"), (int)diagnostic.N("length"),
        diagnostic.S("code"), diagnostic.S("message"), diagnostic.S("severity") == "error");
}

// Comparamos as três propriedades de cada arquivo. Os IDs e nomes também
// importam para a resolução de classes, e não apenas o texto.
internal sealed record ScriptSource(string Id, string Name, string Code)
{
    public static ScriptSource Read(JsonObject source) => new(source.S("id"), source.S("name"), source.S("code"));
    public JsonObject ToJson() => new() { ["id"] = Id, ["name"] = Name, ["code"] = Code };
}

internal sealed record ScriptAnalysis(ScriptSource[] Sources, Dictionary<string, JsonObject> Types, List<ScriptIssue> Issues,
    JsonObject? NativeMethods = null)
{
    public bool Success => !Issues.Any(issue => issue.Error);
    public static async Task<ScriptAnalysis> Analyze(NativeSession session, ScriptSource[] sources)
    {
        if (sources.Length == 0) return new(sources, [], []);
        var result = await session.AnalyzeScriptsAsync(new JsonArray(sources.Select(s => (JsonNode)s.ToJson()).ToArray()));
        var issues = result.Objects("diagnostics").Select(ScriptIssue.From).ToList();
        if (!result.B("ok") && !issues.Any(i => i.Error))
            throw new InvalidDataException("Falha ao analisar os arquivos C#.");
        return new(sources, result.Objects("types").ToDictionary(t => t.S("id")), issues, result["nativeMethods"] as JsonObject);
    }

    // A compilação bem-sucedida não implica que uma classe foi associada
    // a cada instância existente. Mostre também os vínculos ausentes.
    public IEnumerable<ScriptIssue> Bindings(JsonObject project)
    {
        if (!Success) yield break;
        foreach (var container in project.Objects("scenes").Concat(project.Objects("prefabs")))
            foreach (var entity in container.Objects("entities"))
                foreach (var component in entity.Objects("components"))
                {
                    var id = component.S("script");
                    if (Types.ContainsKey(id)) continue;
                    var name = Sources.FirstOrDefault(s => s.Id == id)?.Name ?? "";
                    yield return new(name, 1, 1, 0, "Somnium",
                        entity.S("name") + " precisa de uma classe que herde de SomniumBehaviour.", true);
                }
    }
}

internal sealed partial class Studio
{
    readonly Dictionary<string, JsonObject> scriptTypes = [];
    ScriptSource[] observedScripts = [];
    ScriptAnalysis? cachedAnalysis;
    NativeSession? pendingAnalyzer;
    int analysisVersion;
    bool analyzerRegistered;
    bool ScriptMetadataReady { get; set; } = true;
    string ScriptStatus { get; set; } = "Sem scripts C#";

    ScriptSource[] ScriptSnapshot() => project.Objects("scripts").Select(ScriptSource.Read).ToArray();

    void ResetAnalyzer()
    {
        analysisVersion++;
        pendingAnalyzer?.Dispose();
        pendingAnalyzer = null;
    }

    void AcceptAnalysis(ScriptAnalysis analysis, bool notify, bool fromCode = false)
    {
        if (IsDisposed || !analysis.Sources.SequenceEqual(ScriptSnapshot())) return;
        ResetAnalyzer();
        observedScripts = analysis.Sources;
        cachedAnalysis = analysis;
        scriptTypes.Clear();
        foreach (var item in analysis.Types) scriptTypes.Add(item.Key, item.Value);
        ScriptMetadataReady = analysis.Success;
        var issues = analysis.Issues.Concat(analysis.Bindings(project)).ToList();
        ScriptStatus = issues.Any(issue => issue.Error) ? "Confira os erros no Console" :
            analysis.Sources.Length == 0 ? "Sem scripts C#" : "Compilado";
        if (notify || fromCode)
        {
            foreach (var issue in issues) LogDiagnostic(issue);
            if (!issues.Any(issue => issue.Error))
                Log((fromCode ? "VS Code   ·   " : "") + $"Compilação concluída   ·   {analysis.Sources.Length} arquivos C#");
            if (notify) ShowTab(2);
        }
        if (game == null && !Disposing && space.Visible) Inspect();
    }

    // Usado pela sincronização de abertura, desfazer/refazer e importação.
    // Várias alterações em sequência são agrupadas numa única análise.
    async void PrepareScripts()
    {
        if (player || covers || IsDisposed || Disposing) return;
        if (!analyzerRegistered)
        {
            FormClosed += (_, _) => ResetAnalyzer();
            analyzerRegistered = true;
        }
        var sources = ScriptSnapshot();
        if (observedScripts.SequenceEqual(sources)) return;
        ResetAnalyzer();
        observedScripts = sources;
        scriptTypes.Clear();
        cachedAnalysis = null;
        ScriptMetadataReady = sources.Length == 0;
        bool fromCode = checkingCode;
        ScriptStatus = ScriptMetadataReady ? "Sem scripts C#" : fromCode ? "Compilando alterações do VS Code…" : "Analisando C#…";
        if (ScriptMetadataReady) return;
        int version = analysisVersion;
        try
        {
            await Task.Delay(180);
            if (version != analysisVersion || IsDisposed) return;
            using var session = pendingAnalyzer = new NativeSession();
            var analysis = await ScriptAnalysis.Analyze(session, sources);
            if (version != analysisVersion || IsDisposed) return;
            pendingAnalyzer = null;
            AcceptAnalysis(analysis, !analysis.Success || analysis.Bindings(project).Any(), fromCode);
        }
        catch (Exception ex)
        {
            if (version != analysisVersion || IsDisposed) return;
            pendingAnalyzer = null;
            ScriptStatus = "Erro na análise de scripts";
            Log(ex.Message, true);
        }
    }

    void AnalyzeNow()
    {
        if (game != null || busy) return;
        ResetAnalyzer();
        var snapshot = ScriptSnapshot();
        Run("Compilando scripts C#…", async () =>
        {
            using var session = new NativeSession();
            var result = await ScriptAnalysis.Analyze(session, snapshot);
            AcceptAnalysis(result, true);
        });
    }

    bool OpenScriptDiagnostic(string line)
    {
        if (game != null || busy || line.Length == 0) return false;
        // Os prefixos de horário e de nível do Console não pertencem ao nome.
        var found = Regex.Match(line, @"(?<![\p{L}\p{N}_])(?<name>[\p{L}_][\p{L}\p{N}_]{0,79}\.cs)\((?<line>\d{1,7}),(?<col>\d{1,7})\)");
        if (!found.Success) return false;
        var file = project.Objects("scripts").FirstOrDefault(f => f.S("name") == found.Groups["name"].Value);
        if (file == null) return false;
        ShowScriptEditor(file, false, int.Parse(found.Groups["line"].Value), int.Parse(found.Groups["col"].Value));
        return true;
    }
}
