// SPDX-License-Identifier: MIT
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Somnium.Compiler;

public static partial class Builder
{
    static readonly SymbolDisplayFormat format = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameOnly,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        memberOptions: SymbolDisplayMemberOptions.IncludeContainingType |
            SymbolDisplayMemberOptions.IncludeType | SymbolDisplayMemberOptions.IncludeParameters |
            SymbolDisplayMemberOptions.IncludeModifiers,
        propertyStyle: SymbolDisplayPropertyStyle.ShowReadWriteDescriptor,
        localOptions: SymbolDisplayLocalOptions.IncludeType,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes |
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier |
            SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers,
        parameterOptions: SymbolDisplayParameterOptions.IncludeType |
            SymbolDisplayParameterOptions.IncludeName | SymbolDisplayParameterOptions.IncludeDefaultValue |
            SymbolDisplayParameterOptions.IncludeParamsRefOut);
    static readonly SymbolDisplayFormat declaration = format.WithMemberOptions(
        (format.MemberOptions & ~SymbolDisplayMemberOptions.IncludeContainingType) |
        SymbolDisplayMemberOptions.IncludeAccessibility);

    static bool Api(ISymbol s) => s.ContainingAssembly?.Name == "Somnium";
    static string Title(ISymbol s) =>
        s is IMethodSymbol { MethodKind: MethodKind.Constructor } ? s.ContainingType.Name : s.Name;
    static string Key(ISymbol s)
    {
        if (!Api(s)) return "";
        if (s is INamedTypeSymbol t) return t.Name;
        return s.ContainingType == null ? "" : s.ContainingType.Name + "." + Title(s);
    }
    static string Kind(ISymbol s) => s switch {
        INamedTypeSymbol t => t.TypeKind.ToString(),
        IFieldSymbol f when f.ContainingType.TypeKind == TypeKind.Enum => "EnumMember",
        IFieldSymbol { IsConst: true } => "Constant",
        ILocalSymbol or IParameterSymbol => "Variable",
        _ => s.Kind.ToString()
    };
    static bool Visible(ISymbol symbol) =>
        symbol.CanBeReferencedByName && !symbol.IsImplicitlyDeclared &&
        symbol is not (ILabelSymbol or IAssemblySymbol) &&
        symbol is not INamespaceSymbol { IsGlobalNamespace: true } &&
        symbol is not IMethodSymbol { MethodKind: not (MethodKind.Ordinary or MethodKind.LocalFunction or MethodKind.ReducedExtension) };

    static IEnumerable<INamedTypeSymbol> ApiTypes(CSharpCompilation compilation)
    {
        var assembly = compilation.GetTypeByMetadataName("Somnium.SomniumBehaviour")!.ContainingAssembly;
        return assembly.GlobalNamespace.GetNamespaceMembers().Single(n => n.Name == "Somnium")
            .GetTypeMembers().Where(s => s.DeclaredAccessibility == Accessibility.Public && Visible(s));
    }

    static object? DescribeType(CSharpCompilation compilation, string name)
    {
        var types = ApiTypes(compilation).Where(t => t.Name == name).ToArray();
        if (types.Length == 0) return null;
        return types.Select(t => new {
            name = t.Name,
            kind = t.TypeKind.ToString(),
            title = t.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
            parent = t.BaseType is { } b && Api(b) ? b.Name : null,
            members = t.GetMembers().Where(m => m.DeclaredAccessibility == Accessibility.Public &&
                (Visible(m) || m is IMethodSymbol { MethodKind: MethodKind.Constructor, IsImplicitlyDeclared: false }))
                .OrderBy(m => m.Name).ThenBy(m => m.ToDisplayString()).Select(m => new {
                    name = Title(m), key = Key(m), kind = Kind(m), text = m.ToDisplayString(declaration)
                }).ToArray()
        }).ToArray();
    }
}
