// SPDX-License-Identifier: MIT
using Microsoft.CodeAnalysis;
using Somnium.Events;

namespace Somnium.Compiler;

public static partial class Builder
{
    // O gerador de fontes chama apenas AdaptUnity. Carregue a API nativa só
    // quando o editor compilar scripts para alimentar o Inspetor.
    private static class NativeEvents
    {
        internal static readonly Dictionary<string, object[]> Methods = EventTargets.NativeMethods.ToDictionary(
            entry => entry.Key, entry => entry.Value.Select(method => (object)new
            {
                name = method.Name,
                parameters = method.GetParameters().Select(p => EventTargets.TypeName(p.ParameterType)).ToArray()
            }).ToArray(), StringComparer.Ordinal);
    }

    private static string EventTypeName(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol array)
            return EventTypeName(array.ElementType) + "[" + new string(',', array.Rank - 1) + "]";
        if (type.TypeKind == TypeKind.Dynamic) return "object";
        if (type is not INamedTypeSymbol named) return type.Name;
        named = named.TupleUnderlyingType ?? named;
        Stack<INamedTypeSymbol> chain = new();
        for (var t = named; t != null; t = t.ContainingType) chain.Push(t);
        string prefix = "";
        for (var ns = named.ContainingNamespace; !ns.IsGlobalNamespace; ns = ns.ContainingNamespace)
            prefix = ns.MetadataName + "." + prefix;
        var name = prefix + string.Join("+", chain.Select(t => t.MetadataName));
        return EventTargets.NamedType(name, named.ContainingAssembly.Name == "Somnium",
            chain.SelectMany(t => t.TypeArguments).Select(EventTypeName).ToArray());
    }

    private static IEnumerable<INamedTypeSymbol> ScriptHierarchy(INamedTypeSymbol script)
    {
        for (var type = script; type != null && type.ContainingAssembly.Name != "Somnium"; type = type.BaseType)
            yield return type;
    }

    private static string[]? EventParameters(ITypeSymbol fieldType)
    {
        for (var t = fieldType as INamedTypeSymbol; t != null; t = t.BaseType)
            if (t.Name == "UnityEvent" && t.Arity <= 4 && t.ContainingType == null &&
                t.ContainingAssembly.Name == "Somnium" && t.ContainingNamespace.ToDisplayString() == "Somnium.Events")
                return t.TypeArguments.Select(EventTypeName).ToArray();
        return null;
    }

    private static object[] EventFields(INamedTypeSymbol script, out List<string> hiddenEvents)
    {
        hiddenEvents = [];
        HashSet<string> seen = new(StringComparer.Ordinal);
        List<object> result = [];
        foreach (var type in ScriptHierarchy(script))
        foreach (var field in type.GetMembers().OfType<IFieldSymbol>())
        {
            if (field.IsStatic || field.IsConst || field.IsImplicitlyDeclared || field.Type.IsAbstract ||
                EventParameters(field.Type) is not { } parameters) continue;
            var attributes = field.GetAttributes();
            AttributeData? Attr(string name) => attributes.FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == name);
            if ((field.DeclaredAccessibility != Accessibility.Public && Attr("Somnium.SerializeField") == null) ||
                Attr("System.NonSerializedAttribute") != null ||
                Attr("System.ObsoleteAttribute") != null || !seen.Add(field.Name)) continue;
            var aliases = attributes.Where(a => a.AttributeClass?.ToDisplayString() == "Somnium.FormerlySerializedAsAttribute")
                .Select(a => a.ConstructorArguments.FirstOrDefault().Value).OfType<string>().ToArray();
            // Um campo oculto continua serializado. Reserve os nomes anteriores
            // para que os vínculos não apareçam como campos ausentes no editor.
            if (Attr("Somnium.HideInInspector") != null)
            {
                hiddenEvents.Add(field.Name);
                hiddenEvents.AddRange(aliases);
                continue;
            }
            string? Text(string name) => Attr(name)?.ConstructorArguments.FirstOrDefault().Value as string;
            result.Add(new
            {
                name = field.Name, parameters, aliases,
                tooltip = Text("Somnium.TooltipAttribute"), header = Text("Somnium.HeaderAttribute")
            });
        }
        return result.ToArray();
    }

    private static object[] EventMethods(INamedTypeSymbol script)
    {
        static bool Obsolete(ISymbol symbol) =>
            symbol.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.ObsoleteAttribute");
        List<object> result = [];
        HashSet<(string, string)> seen = [];
        foreach (var type in ScriptHierarchy(script))
        foreach (var method in type.GetMembers().OfType<IMethodSymbol>())
        {
            if (method.MethodKind is not (MethodKind.Ordinary or MethodKind.PropertySet) ||
                method.DeclaredAccessibility != Accessibility.Public || method.IsStatic || method.IsGenericMethod ||
                method.Parameters.Length > 4 || method.Parameters.Any(p => p.RefKind != RefKind.None ||
                    p.Type.IsRefLikeType || p.Type.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer)) continue;
            var parameters = method.Parameters.Select(p => EventTypeName(p.Type)).ToArray();
            // Uma sobrescrita assíncrona ou obsoleta também oculta a assinatura
            // da base. O Player resolve a assinatura a partir da classe concreta.
            if (!seen.Add((method.MetadataName, string.Join("\0", parameters))) || !method.ReturnsVoid ||
                method.IsAbstract || method.IsExtern || method.IsVararg || method.IsInitOnly || method.IsAsync ||
                method.PartialImplementationPart?.IsAsync == true || Obsolete(method) ||
                method.AssociatedSymbol is IPropertySymbol property && (property.IsIndexer || Obsolete(property))) continue;
            result.Add(new { name = method.MetadataName, parameters });
        }
        return result.ToArray();
    }
}
