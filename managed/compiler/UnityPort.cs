// SPDX-License-Identifier: MIT
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Somnium.Compiler;

public static partial class Builder
{
    // O importador grava a adaptação. O compilador direto aplica as mesmas regras
    // em memória aos arquivos Unity, sem alterar os textos do projeto.
    private sealed class PortBehaviour : CSharpSyntaxRewriter
    {
        public override SyntaxNode? VisitIdentifierName(IdentifierNameSyntax node)
        {
            var name = node.Identifier.ValueText;
            return name is "MonoBehaviour" or "UnityEngine"
                ? SyntaxFactory.IdentifierName(name == "MonoBehaviour" ? "SomniumBehaviour" : "Somnium").WithTriviaFrom(node)
                : base.VisitIdentifierName(node);
        }

        public override SyntaxNode? VisitQualifiedName(QualifiedNameSyntax node) =>
            Flatten(node)
                ? SyntaxFactory.ParseName(node.ToString().StartsWith("global::", StringComparison.Ordinal) ?
                    "global::Somnium" : "Somnium").WithTriviaFrom(node)
                : base.VisitQualifiedName(node);

        public override SyntaxNode? VisitMemberAccessExpression(MemberAccessExpressionSyntax node) =>
            Flatten(node)
                ? SyntaxFactory.ParseExpression(node.ToString().StartsWith("global::", StringComparison.Ordinal) ?
                    "global::Somnium" : "Somnium").WithTriviaFrom(node)
                : base.VisitMemberAccessExpression(node);

        private static bool Flatten(SyntaxNode node) => node.ToString() is
            "UnityEngine.SceneManagement" or "global::UnityEngine.SceneManagement" or
            "UnityEngine.Serialization" or "global::UnityEngine.Serialization" or
            "UnityEngine.Rendering" or "global::UnityEngine.Rendering" or
            "UnityEngine.Rendering.Universal" or "global::UnityEngine.Rendering.Universal" or
            "UnityEngine.Rendering.HighDefinition" or "global::UnityEngine.Rendering.HighDefinition";

        public override SyntaxNode? VisitCompilationUnit(CompilationUnitSyntax node)
        {
            var result = (CompilationUnitSyntax)base.VisitCompilationUnit(node)!;
            var duplicates = result.Usings.Where(u => u.Alias == null && u.Name?.ToString() == "Somnium" &&
                u.StaticKeyword.IsKind(SyntaxKind.None) && u.GlobalKeyword.IsKind(SyntaxKind.None)).Skip(1).ToArray();
            return result.RemoveNodes(duplicates, SyntaxRemoveOptions.KeepExteriorTrivia);
        }
    }

    // Não converter outras propriedades chamadas position/rotation nem Find de coleções.
    private sealed class PortMembers(SemanticModel model) : CSharpSyntaxRewriter
    {
        public override SyntaxNode? VisitIdentifierName(IdentifierNameSyntax node)
        {
            var replacement = node.Identifier.ValueText switch
            {
                "position" => "worldPosition", "rotation" => "worldRotation", "eulerAngles" => "worldEulerAngles",
                "forward" => "worldForward", "right" => "worldRight", "up" => "worldUp",
                "Translate" => "TranslateRelative", "Rotate" => "RotateRelative",
                "TransformDirection" => "TransformWorldDirection",
                "InverseTransformDirection" => "InverseTransformWorldDirection",
                "Find" => "FindActive",
                "CircleCast" => "UnityCircleCast", "CircleCastAll" => "UnityCircleCastAll",
                "CapsuleCast" => "UnityCapsuleCast", "CapsuleCastAll" => "UnityCapsuleCastAll",
                "BoxCast" => "UnityBoxCast", "BoxCastAll" => "UnityBoxCastAll",
                "BoxCastNonAlloc" => "UnityBoxCastNonAlloc",
                "CircleCastNonAlloc" => "UnityCircleCastNonAlloc",
                "CapsuleCastNonAlloc" => "UnityCapsuleCastNonAlloc",
                "Raycast" => "UnityRaycast", "RaycastAll" => "UnityRaycastAll",
                "RaycastNonAlloc" => "UnityRaycastNonAlloc",
                "Linecast" => "UnityLinecast",
                "SphereCast" => "UnitySphereCast", "SphereCastAll" => "UnitySphereCastAll",
                "SphereCastNonAlloc" => "UnitySphereCastNonAlloc",
                "SweepTest" => "UnitySweepTest", "SweepTestAll" => "UnitySweepTestAll",
                "AddForce" => "UnityAddForce", "AddRelativeForce" => "UnityAddRelativeForce",
                "OverlapCircle" => "UnityOverlapCircle",
                "mousePosition" => "mouseScreenPosition",
                "relativeVelocity" => "unityRelativeVelocity",
                "impulse" => "unityImpulse",
                _ => null
            };
            if (replacement == null) return node;
            var info = model.GetSymbolInfo(node);
            var owner = (info.Symbol ?? info.CandidateSymbols.FirstOrDefault())?.ContainingType;
            var expected = replacement switch
            {
                "FindActive" => "Somnium.GameObject",
                "UnityAddForce" or "UnityAddRelativeForce" when owner?.ToDisplayString() == "Somnium.Rigidbody2D" => "Somnium.Rigidbody2D",
                "UnitySweepTest" or "UnitySweepTestAll" or "UnityAddForce" or "UnityAddRelativeForce" => "Somnium.Rigidbody",
                "UnityBoxCastNonAlloc" when owner?.ToDisplayString() == "Somnium.Physics2D" => "Somnium.Physics2D",
                "UnityCapsuleCast" or "UnityCapsuleCastAll" or "UnityCapsuleCastNonAlloc"
                    when owner?.ToDisplayString() == "Somnium.Physics" => "Somnium.Physics",
                "UnityCircleCastNonAlloc" or "UnityCapsuleCastNonAlloc" => "Somnium.Physics2D",
                "UnityBoxCastNonAlloc" or "UnitySphereCast" or "UnitySphereCastAll" or
                "UnityRaycast" or "UnityRaycastAll" or "UnityRaycastNonAlloc" or
                "UnitySphereCastNonAlloc" or "UnityLinecast" => "Somnium.Physics",
                "UnityBoxCast" or "UnityBoxCastAll" when owner?.ToDisplayString() == "Somnium.Physics" => "Somnium.Physics",
                "UnityCircleCast" or "UnityCircleCastAll" or "UnityOverlapCircle" or
                "UnityCapsuleCast" or "UnityCapsuleCastAll" or "UnityBoxCast" or "UnityBoxCastAll" => "Somnium.Physics2D",
                "mouseScreenPosition" => "Somnium.Input",
                "unityRelativeVelocity" when owner?.ToDisplayString() == "Somnium.Collision2D" => "Somnium.Collision2D",
                "unityRelativeVelocity" => "Somnium.Collision",
                "unityImpulse" when owner?.ToDisplayString() == "Somnium.ContactPoint" => "Somnium.ContactPoint",
                "unityImpulse" => "Somnium.Collision",
                _ => "Somnium.Transform"
            };
            if (owner?.ToDisplayString() != expected || owner.ContainingAssembly.Name != "Somnium") return node;
            return SyntaxFactory.IdentifierName(replacement).WithTriviaFrom(node);
        }
    }

    internal static void AdaptUnity(List<SyntaxTree> trees, IEnumerable<MetadataReference>? workspace = null)
    {
        var changed = new List<int>();
        for (int i = 0; i < trees.Count; ++i)
        {
            var tree = trees[i];
            var root = tree.GetRoot();
            if (!root.DescendantNodes().OfType<IdentifierNameSyntax>().Any(n =>
                    n.Identifier.ValueText is "UnityEngine" or "MonoBehaviour") ||
                tree.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error)) continue;
            trees[i] = tree.WithRootAndOptions(new PortBehaviour().Visit(root)!, tree.Options);
            changed.Add(i);
        }
        if (changed.Count == 0) return;
        var model = CSharpCompilation.Create("Somnium.Port", trees, workspace ?? references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, concurrentBuild: false));
        foreach (var i in changed)
        {
            var tree = trees[i];
            var root = new PortMembers(model.GetSemanticModel(tree)).Visit(tree.GetRoot())!;
            trees[i] = tree.WithRootAndOptions(root, tree.Options);
        }
    }

    public static string PortSources(string json)
    {
        using var document = JsonDocument.Parse(json);
        var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp14);
        var trees = new List<SyntaxTree>();
        var ids = new List<string>();
        foreach (var source in document.RootElement.EnumerateArray())
        {
            var name = source.GetProperty("name").GetString()!;
            ids.Add(source.GetProperty("id").GetString()!);
            trees.Add(CSharpSyntaxTree.ParseText(source.GetProperty("code").GetString()!, options, name));
        }
        AdaptUnity(trees);
        var converted = trees.Select((tree, i) => new { id = ids[i], name = tree.FilePath, code = tree.GetRoot().ToFullString() });
        return JsonSerializer.Serialize(new { scripts = converted });
    }
}
