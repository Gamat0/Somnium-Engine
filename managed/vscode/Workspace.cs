// SPDX-License-Identifier: MIT
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Somnium.Compiler;

// Uma instância por pasta. Não há Assembly.Load, MSBuild, execução de geradores
// do projeto ou emissão de código. A DLL da pasta só entra como metadados.
[SupportedOSPlatform("browser")]
public static partial class Bridge
{
    public static void Main() { }
    [JSExport] public static void Reference(byte[] bytes) => Builder.Reference(bytes);
    [JSExport] public static void Update(string json) => Builder.Update(json);
    [JSExport] public static string Request(string kind, string file, int offset) =>
        JsonSerializer.Serialize(Builder.Request(kind, file, offset));
}

public static partial class Builder
{
    static readonly List<MetadataReference> references = [];
    static readonly CSharpParseOptions parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp14);
    static readonly Dictionary<string, Document> documents = new(StringComparer.OrdinalIgnoreCase);
    static CSharpCompilation? workspace;
    public static void Reference(byte[] bytes) => references.Add(MetadataReference.CreateFromImage(bytes));

    // Roslyn e o VS Code contam posições em unidades UTF-16. Uma adaptação
    // pode trocar mais de um identificador na mesma linha de um script Unity.
    sealed class Document
    {
        public SyntaxTree Original { get; }
        public SyntaxTree Names { get; }
        public SyntaxTree Tree { get; private set; }
        public bool Unity => Original != Names;
        TextChange[] changes = [];

        public Document(string name, string text)
        {
            Original = CSharpSyntaxTree.ParseText(text, parseOptions, name);
            Names = Tree = Original;
            if (!text.Contains("UnityEngine") && !text.Contains("MonoBehaviour")) return;
            // O compilador normal só adapta uma árvore completa. Durante a
            // edição também precisamos resolver "transform." e "rb.AddForce(".
            var root = Original.GetRoot();
            if (root.DescendantNodes().OfType<IdentifierNameSyntax>().Any(n =>
                n.Identifier.ValueText is "UnityEngine" or "MonoBehaviour"))
                Names = Original.WithRootAndOptions(new PortBehaviour().Visit(root)!, parseOptions);
        }

        public void Adapt(CSharpCompilation compilation)
        {
            var root = new PortMembers(compilation.GetSemanticModel(Names)).Visit(Names.GetRoot())!;
            Tree = Names.WithRootAndOptions(root, parseOptions);
            changes = [.. Tree.GetChanges(Original)];
        }

        public int Position(int original)
        {
            int delta = 0;
            foreach (var change in changes)
            {
                if (original <= change.Span.Start) break;
                var length = change.NewText?.Length ?? 0;
                if (original < change.Span.End)
                    return delta + change.Span.Start + Math.Min(original - change.Span.Start, length);
                delta += length - change.Span.Length;
            }
            return original + delta;
        }

        int Offset(int pos)
        {
            int delta = 0;
            foreach (var change in changes)
            {
                int start = change.Span.Start + delta;
                if (pos <= start) break;
                int length = change.NewText?.Length ?? 0;
                if (pos < start + length) return change.Span.Start + Math.Min(pos - start, change.Span.Length);
                delta += length - change.Span.Length;
            }
            return pos - delta;
        }

        public int[] Span(TextSpan span) => [Offset(span.Start), Offset(span.End)];
        public int[] Lines(TextSpan span)
        {
            var text = Original.GetText();
            var start = text.Lines.GetLinePosition(Offset(span.Start));
            var end = text.Lines.GetLinePosition(Offset(span.End));
            return [start.Line, start.Character, end.Line, end.Character];
        }
    }

    internal static void Update(string json)
    {
        var changed = JsonSerializer.Deserialize<Dictionary<string, string?>>(json)!;
        foreach (var (name, text) in changed)
        {
            if (text == null) documents.Remove(name);
            else documents[name] = new(name, text);
        }
        if (workspace == null)
        {
            workspace = CSharpCompilation.Create("Somnium.Game", references: references,
                options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
                    optimizationLevel: OptimizationLevel.Release, concurrentBuild: false, allowUnsafe: false));
            if (!workspace.ReferencedAssemblyNames.Any(a => a.Name == "Somnium") ||
                workspace.GetTypeByMetadataName("Somnium.SomniumBehaviour") == null)
                throw new InvalidDataException("A pasta não contém uma API Somnium.dll compatível.");
        }
        var removed = workspace.SyntaxTrees.Where(t => changed.ContainsKey(t.FilePath)).ToArray();
        workspace = workspace.RemoveSyntaxTrees(removed)
            .AddSyntaxTrees(documents.Values.Where(d => changed.ContainsKey(d.Original.FilePath)).Select(d => d.Names));
        var unity = documents.Values.Where(d => d.Unity).ToArray();
        if (unity.Length == 0) return;
        var names = workspace.RemoveAllSyntaxTrees().AddSyntaxTrees(documents.Values.Select(d => d.Names));
        foreach (var doc in unity) doc.Adapt(names);
        workspace = names.RemoveAllSyntaxTrees().AddSyntaxTrees(documents.Values.Select(d => d.Tree));
    }

    internal static object? Request(string kind, string file, int offset)
    {
        if (workspace == null) throw new InvalidOperationException("Aguardando os scripts do projeto.");
        if (kind == "diagnostics")
            return workspace.GetDiagnostics().Where(d => d.Location.IsInSource &&
                    d.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning)
                .Take(500).Select(d => new {
                    file = d.Location.SourceTree!.FilePath,
                    range = documents[d.Location.SourceTree!.FilePath].Lines(d.Location.SourceSpan),
                    code = d.Id, message = d.GetMessage(), error = d.Severity == DiagnosticSeverity.Error
                }).ToArray();
        if (kind == "types") return ApiTypes(workspace).Select(t => t.Name).Distinct().Order().ToArray();
        if (kind == "api") return DescribeType(workspace, file);
        if (!documents.TryGetValue(file, out var document)) return null;
        var position = document.Position(Math.Clamp(offset, 0, document.Original.Length));
        var model = workspace.GetSemanticModel(document.Tree);
        return new Cursor(document, model, position).Resolve(kind);
    }
}
