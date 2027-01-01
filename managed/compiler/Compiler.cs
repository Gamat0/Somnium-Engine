// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Somnium.Compiler;

// A leitura do Inspetor é estática. Abrir um projeto não executa construtores fornecidos pelo jogo.
public static partial class Builder
{
    private static readonly List<MetadataReference> references = [];
    public static void Reference(byte[] data) => references.Add(MetadataReference.CreateFromImage(data));

    private static string? Supported(ITypeSymbol type)
    {
        for (var t = type; t != null; t = t.BaseType)
            if (t.ToDisplayString().TrimEnd('?') == "Somnium.Object") return "GameObject";
        return type.ToDisplayString().TrimEnd('?') switch
        {
            "int" => "int",
            "float" => "float",
            "double" => "double",
            "bool" => "bool",
            "string" => "string",
            "Somnium.Vector2" => "Vector2",
            "Somnium.Vector3" => "Vector3",
            "Somnium.Color" => "Color",
            _ => null
        };
    }

    private static object? InitialValue(string kind, ExpressionSyntax? expr, SemanticModel? model)
    {
        object zero = kind switch
        {
            "string" or "GameObject" => "",
            "bool" => false,
            "Vector2" => new float[2],
            "Vector3" => new float[3],
            "Color" => new float[] {0,0,0,0},
            _ => 0
        };
        if (expr == null || model == null) return zero;
        var constant = model.GetConstantValue(expr);
        if (constant.HasValue)
        {
            return constant.Value switch
            {
                float value when !float.IsFinite(value) => null,
                double value when !double.IsFinite(value) => null,
                _ => constant.Value ?? zero
            };
        }
        if (expr is BaseObjectCreationExpressionSyntax creation && creation.ArgumentList != null &&
            kind is "Vector2" or "Vector3" or "Color")
        {
            int length = kind == "Vector2" ? 2 : kind == "Vector3" ? 3 : 4;
            float[] result = new float[length];
            var args = creation.ArgumentList.Arguments;
            var constructed = model.GetTypeInfo(creation).Type?.ToDisplayString();
            if (kind == "Color")
            {
                if (constructed is not ("Somnium.Color" or "Somnium.Color32" or "Somnium.Vector4")) return null;
                if (constructed == "Somnium.Color" && args.Count == 3) result[3] = 1;
            }
            if (args.Count > result.Length) return null;
            for (int i = 0; i < args.Count; ++i)
            {
                var arg = model.GetConstantValue(args[i].Expression);
                if (!arg.HasValue || args[i].NameColon != null) return null;
                float number = Convert.ToSingle(arg.Value, CultureInfo.InvariantCulture);
                if (!float.IsFinite(number)) return null;
                result[i] = constructed == "Somnium.Color32" ? number / 255f : number;
            }
            return result;
        }
        // O símbolo resolve aliases e "using static". O único tipo consultado
        // em execução é Color da própria API, nunca o tipo informado pelo script.
        if (kind == "Color" && model.GetSymbolInfo(expr).Symbol is IPropertySymbol { IsStatic: true } property &&
            property.ContainingType.ToDisplayString() == "Somnium.Color" &&
            property.ContainingAssembly.Name == typeof(Color).Assembly.GetName().Name)
        {
            var preset = typeof(Color).GetProperty(property.Name,
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (preset?.GetValue(null) is Color color) return color.a == 1 ? color.ToHex() : new int[4];
        }
        if (expr is MemberAccessExpressionSyntax member)
        {
            string label = member.Name.Identifier.ValueText;
            if (kind == "Vector3") return label switch
            {
                "forward" => new int[]{0,0,-1}, "back" => new int[]{0,0,1}, "one" => new int[]{1,1,1}, "up" => new int[]{0,1,0}, "down" => new int[]{0,-1,0},
                "right" => new int[]{1,0,0}, "left" => new int[]{-1,0,0}, "zero" => new int[3], _ => null
            };
            if (kind == "Vector2") return label switch
            {
                "one" => new int[]{1,1}, "up" => new int[]{0,1}, "down" => new int[]{0,-1},
                "right" => new int[]{1,0}, "left" => new int[]{-1,0}, "zero" => new int[2], _ => null
            };
        }
        return null;
    }

    private static object[] Fields(INamedTypeSymbol script, CSharpCompilation compilation, out List<object> hiddenFields)
    {
        List<object> fields = [];
        hiddenFields = [];
        HashSet<string> seen = [];
        for (INamedTypeSymbol? type = script; type != null && type.ToDisplayString() != "Somnium.SomniumBehaviour"; type = type.BaseType)
        {
            foreach (var member in type.GetMembers().OfType<IFieldSymbol>())
            {
                if (member.IsStatic || member.IsReadOnly || member.IsConst || member.IsImplicitlyDeclared) continue;
                var attrs = member.GetAttributes();
                AttributeData? Attr(string name) => attrs.FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == name);
                if (member.DeclaredAccessibility != Accessibility.Public && Attr("Somnium.SerializeField") == null) continue;
                if (Attr("System.NonSerializedAttribute") != null) continue;
                var kind = Supported(member.Type);
                if (kind == null || !seen.Add(member.Name)) continue;
                var aliases = attrs.Where(a => a.AttributeClass?.ToDisplayString() == "Somnium.FormerlySerializedAsAttribute")
                    .Select(a => a.ConstructorArguments.FirstOrDefault().Value).OfType<string>().ToArray();
                if (Attr("Somnium.HideInInspector") != null)
                {
                    // O importador precisa do tipo e dos nomes antigos. O Inspetor só percorre fields.
                    hiddenFields.Add(new { name = member.Name, kind, aliases });
                    continue;
                }
                var syntax = member.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() as VariableDeclaratorSyntax;
                var model = syntax == null ? null : compilation.GetSemanticModel(syntax.SyntaxTree);
                object? initial;
                try { initial = InitialValue(kind, syntax?.Initializer?.Value, model); }
                catch { initial = null; }
                object? AttributeValue(string name, int index = 0)
                {
                    var a = Attr("Somnium." + name + "Attribute");
                    if (a == null || a.ConstructorArguments.Length <= index) return null;
                    var value = a.ConstructorArguments[index].Value;
                    return value is float f && !float.IsFinite(f) ? null : value;
                }
                var spacing = attrs.Where(a => a.AttributeClass?.ToDisplayString() == "Somnium.SpaceAttribute")
                    .Select(a => a.ConstructorArguments.FirstOrDefault().Value).OfType<float>()
                    .Where(float.IsFinite).Sum(px => Math.Clamp((double)px, 0, 128));
                fields.Add(new
                {
                    name = member.Name, kind, initial, aliases,
                    tooltip = AttributeValue("Tooltip"), header = AttributeValue("Header"),
                    space = Math.Min(128, spacing),
                    lines = kind == "string" ? AttributeValue("Multiline") : null,
                    minLines = kind == "string" ? AttributeValue("TextArea") : null,
                    maxLines = kind == "string" ? AttributeValue("TextArea", 1) : null,
                    min = AttributeValue("Range") ?? AttributeValue("Min"), max = AttributeValue("Range", 1)
                });
            }
        }
        return fields.ToArray();
    }

    // A paleta precisa das mesmas restrições que a VM aplicará ao iniciar.
    // Inspecione os símbolos da compilação sem carregar o assembly do jogo.
    private static object ComponentInfo(INamedTypeSymbol script)
    {
        var menu = script.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "Somnium.AddComponentMenu");
        List<string> hierarchy = [];
        string? unique = null;
        HashSet<string> required = new(StringComparer.Ordinal);
        for (var type = script; type != null && type.ToDisplayString() != "Somnium.SomniumBehaviour"; type = type.BaseType)
        {
            hierarchy.Add(type.ToDisplayString());
            foreach (var attribute in type.GetAttributes())
            {
                switch (attribute.AttributeClass?.ToDisplayString())
                {
                    case "Somnium.DisallowMultipleComponent":
                        unique = type.ToDisplayString();
                        break;
                    case "Somnium.RequireComponent":
                        foreach (var arg in attribute.ConstructorArguments)
                            if (arg.Value is ITypeSymbol dependency) required.Add(dependency.ToDisplayString());
                        break;
                }
            }
        }
        return new {
            menu = menu?.ConstructorArguments[0].Value as string,
            order = menu?.ConstructorArguments[1].Value as int? ?? 0,
            hierarchy, unique, required
        };
    }

    private static bool IsScript(INamedTypeSymbol type)
    {
        if (type.IsGenericType || type.IsAbstract || type.ContainingType != null) return false;
        for (var parent = type.BaseType; parent != null; parent = parent.BaseType)
            if (parent.ToDisplayString() == "Somnium.SomniumBehaviour") return true;
        return false;
    }

    public static string Build(string json, bool editor = false)
    {
        using var document = JsonDocument.Parse(json);
        var trees = new List<SyntaxTree>();
        var files = new Dictionary<string,string>();
        var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp14);
        foreach (var source in document.RootElement.EnumerateArray())
        {
            var name = source.GetProperty("name").GetString()!;
            files.Add(name, source.GetProperty("id").GetString()!);
            trees.Add(CSharpSyntaxTree.ParseText(source.GetProperty("code").GetString()!, options, name));
        }
        if (!editor) AdaptUnity(trees);
        var refs = editor ? references.Append(toolReference ?? throw new InvalidOperationException("API do editor ausente.")) : references;
        var compilation = CSharpCompilation.Create(editor ? "Somnium.EditorPlugin" : "Somnium.Game", trees, refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
                optimizationLevel: OptimizationLevel.Release, concurrentBuild: false,
                deterministic: true, allowUnsafe: false));
        using var output = new MemoryStream();
        var emit = compilation.Emit(output);
        var diagnostics = emit.Diagnostics
            .Where(d => d.Severity == DiagnosticSeverity.Error || d.Severity == DiagnosticSeverity.Warning)
            .OrderByDescending(d=>d.Severity).Take(100).Select(d =>
            {
                var loc = d.Location.GetLineSpan();
                var span = loc.StartLinePosition;
                return new {
                    file = loc.Path ?? "", line = span.Line + 1, column = span.Character + 1,
                    length = d.Location.SourceSpan.Length, code = d.Id,
                    severity = d.Severity == DiagnosticSeverity.Error ? "error" : "warning",
                    message = d.GetMessage(CultureInfo.InvariantCulture)
                };
            }).Cast<object>().ToList();
        var commands = new List<object>();
        bool ok = emit.Success && (!editor || FindCommands(compilation, commands, diagnostics));
        List<object> types = [];
        if (emit.Success && !editor) foreach (var tree in trees)
        {
            var model = compilation.GetSemanticModel(tree);
            var candidates = tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()
                .Select(s => model.GetDeclaredSymbol(s)).OfType<INamedTypeSymbol>().Where(IsScript).ToArray();
            var best = candidates.FirstOrDefault(c => c.Name + ".cs" == tree.FilePath) ??
                       (candidates.Length == 1 ? candidates[0] : null);
            if (best == null) continue;
            types.Add(new {
                id = files[tree.FilePath], file = tree.FilePath,
                name = best.ToDisplayString(), fields = Fields(best, compilation, out var hiddenFields), hiddenFields,
                component = ComponentInfo(best),
                events = EventFields(best, out var hiddenEvents), hiddenEvents, methods = EventMethods(best)
            });
        }
        return JsonSerializer.Serialize(new {
            ok, assembly = ok ? Convert.ToBase64String(output.ToArray()) : "",
            diagnostics, types, commands, nativeMethods = editor ? null : NativeEvents.Methods
        });
    }
}
