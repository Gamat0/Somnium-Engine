// SPDX-License-Identifier: MIT
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
namespace Somnium.Compiler;

public static partial class Builder
{
    private static MetadataReference? toolReference;
    public static void ToolReference(byte[] data) => toolReference = MetadataReference.CreateFromImage(data);

    // A descoberta resolve símbolos no Roslyn, sem executar inicializadores ou atributos do usuário.
    private static bool FindCommands(CSharpCompilation compilation, List<object> commands, List<object> diagnostics)
    {
        bool valid = true;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var tree in compilation.SyntaxTrees)
        {
            var model = compilation.GetSemanticModel(tree);
            foreach (var node in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (model.GetDeclaredSymbol(node) is not IMethodSymbol method) continue;
                var attr = method.GetAttributes().FirstOrDefault(a =>
                    a.AttributeClass?.ToDisplayString() == "Somnium.Editor.MenuItemAttribute" &&
                    a.AttributeClass.ContainingAssembly.Name == "Somnium.Editor");
                if (attr == null) continue;
                string path = (attr.ConstructorArguments.FirstOrDefault().Value as string)?.Trim() ?? "";
                var pos = node.Identifier.GetLocation().GetLineSpan().StartLinePosition;
                void Issue(string message)
                {
                    valid = false;
                    if (diagnostics.Count < 150)
                        diagnostics.Add(new { file=tree.FilePath,line=pos.Line+1,column=pos.Character+1,length=node.Identifier.Span.Length,
                            code="SOM101", severity="error",message });
                }
                if (path.Length is 0 or > 96 || path.Any(char.IsControl) || path.Split('/').Any(string.IsNullOrWhiteSpace))
                { Issue("Use um caminho como Modelar/Escada, com até 96 caracteres."); continue; }
                if (!names.Add(path)) { Issue("Já existe o comando "+path+"."); continue; }
                var parameters = method.Parameters;
                if (!method.IsStatic || !method.ReturnsVoid || method.IsAsync || method.IsGenericMethod ||
                    method.DeclaredAccessibility != Accessibility.Public || method.ContainingType.IsGenericType ||
                    method.ContainingType.ContainingType!=null || method.IsExtern || parameters.Length is < 1 or > 13 ||
                    parameters[0].Type.ToDisplayString()!="Somnium.Editor.EditorContext" ||
                    parameters.Any(p=>p.RefKind!=RefKind.None))
                {
                    Issue("Declare um método public static void, com EditorContext como primeiro argumento e até 12 opções.");
                    continue;
                }
                var args = new List<object>();
                foreach(var arg in parameters.Skip(1)){
                    var type=arg.Type.ToDisplayString();
                    if(type is not ("int" or "float" or "double" or "string" or "bool") ||
                        !arg.HasExplicitDefaultValue || arg.ExplicitDefaultValue==null ||
                        arg.ExplicitDefaultValue is double d&&!double.IsFinite(d) ||
                        arg.ExplicitDefaultValue is float f&&!float.IsFinite(f))
                    { Issue("O parâmetro "+arg.Name+" precisa de um valor inicial int, float, double, string ou bool."); break; }
                    args.Add(new {name=arg.Name, type, value=arg.ExplicitDefaultValue});
                }
                commands.Add(new {path,file=tree.FilePath,line=pos.Line+1,method=method.Name,parameters=args});
                if(commands.Count>256) { Issue("O projeto excedeu 256 comandos de editor.");return false; }
            }
        }
        return valid;
    }
}
