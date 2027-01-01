// SPDX-License-Identifier: MIT
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;

namespace Somnium.Windows;

// Índice textual da API distribuída com o compilador. PEReader lê tabelas da DLL
// oficial. Nenhum assembly é carregado no editor e nenhum script é executado.
internal sealed class ScriptCompletion
{
    internal sealed record Suggestion(string Name, string Text, int Backtrack = 0)
    {
        public override string ToString() => Name;
    }

    public static readonly Lazy<ScriptCompletion> Index = new(() => new ScriptCompletion(
        ScriptWorkspace.ReadApi(Path.Combine(Root, "Runtime"))));

    readonly Dictionary<string, List<Suggestion>> groups = new(StringComparer.Ordinal);
    readonly Dictionary<string, string> parents = new();
    readonly List<Suggestion> globals = [];
    readonly Dictionary<string, List<Suggestion>> modules = new()
    {
        ["Events"] = [],
        ["Pool"] = []
    };

    ScriptCompletion(byte[] assembly)
    {
        using var reader = new PEReader(new MemoryStream(assembly, false));
        var metadata = reader.GetMetadataReader();
        foreach (var handle in metadata.TypeDefinitions)
        {
            var type = metadata.GetTypeDefinition(handle);
            if (!type.Attributes.HasFlag(TypeAttributes.Public)) continue;
            string ns = metadata.GetString(type.Namespace);
            if (ns is not ("Somnium" or "Somnium.Events" or "Somnium.Pool")) continue;
            string name = metadata.GetString(type.Name);
            if (name.EndsWith("Attribute")) globals.Add(new(name[..^9], name[..^9]));
            var suggestions = ns == "Somnium" ? globals : modules[ns["Somnium.".Length..]];
            var parameters = type.GetGenericParameters();
            if (parameters.Count == 0) suggestions.Add(new(name, name));
            else
            {
                string simple = name.Split('`')[0];
                var args = parameters.Select(p => metadata.GetString(metadata.GetGenericParameter(p).Name));
                suggestions.Add(new(simple + "<" + string.Join(", ", args) + ">",
                    simple + "<" + new string(',', parameters.Count - 1) + ">", parameters.Count));
            }
            var parent = type.BaseType;
            if (parent.Kind == HandleKind.TypeSpecification)
            {
                // ListPool<T> herda Get e Release da especialização CollectionPool<List<T>, T>.
                var blob = metadata.GetBlobReader(metadata.GetTypeSpecification((TypeSpecificationHandle)parent).Signature);
                if (blob.ReadSignatureTypeCode() == SignatureTypeCode.GenericTypeInstance &&
                    blob.ReadSignatureTypeCode() == SignatureTypeCode.TypeHandle) parent = blob.ReadTypeHandle();
            }
            if (parent.Kind == HandleKind.TypeDefinition && !parent.IsNil)
                parents[name] = metadata.GetString(metadata.GetTypeDefinition((TypeDefinitionHandle)parent).Name);
            var instance = groups["@" + name] = [];
            var shared = groups[name] = [];
            foreach (var fieldHandle in type.GetFields())
            {
                var field = metadata.GetFieldDefinition(fieldHandle);
                if ((field.Attributes & FieldAttributes.FieldAccessMask) != FieldAttributes.Public ||
                    field.Attributes.HasFlag(FieldAttributes.SpecialName)) continue;
                string key = metadata.GetString(field.Name);
                (field.Attributes.HasFlag(FieldAttributes.Static) ? shared : instance).Add(new(key, key));
            }
            foreach (var methodHandle in type.GetMethods())
            {
                var method = metadata.GetMethodDefinition(methodHandle);
                if ((method.Attributes & MethodAttributes.MemberAccessMask) != MethodAttributes.Public) continue;
                var list = method.Attributes.HasFlag(MethodAttributes.Static) ? shared : instance;
                string key = metadata.GetString(method.Name);
                if (method.Attributes.HasFlag(MethodAttributes.SpecialName))
                {
                    if (key.StartsWith("get_")) list.Add(new(key[4..], key[4..]));
                    continue;
                }
                bool generic = method.GetGenericParameters().Count > 0;
                bool args = method.GetParameters().Any(p => metadata.GetParameter(p).SequenceNumber > 0);
                list.Add(new(key + (generic ? "<T>()" : "()"), key + (generic ? "<>()" : "()"),
                    generic ? 3 : args ? 1 : 0));
            }
        }
        globals.AddRange(Members("SomniumBehaviour"));
        if (groups.TryGetValue("SomniumBehaviour", out var common)) globals.AddRange(common);
    }

    IEnumerable<Suggestion> Members(string owner, bool shared = false)
    {
        while (groups.TryGetValue(shared ? owner : "@" + owner, out var members))
        {
            foreach (var member in members) yield return member;
            if (!parents.TryGetValue(owner, out var parent)) break;
            owner = parent;
        }
    }

    IEnumerable<Suggestion> ModuleTypes(string code)
    {
        string root = code.Contains("using UnityEngine;") || code.Contains("using UnityEngine.")
            ? "UnityEngine." : "Somnium.";
        foreach (var (module, types) in modules)
        {
            string qualifier = root + module + ".";
            bool imported = code.Contains("using " + root + module + ";");
            foreach (var item in types)
                yield return imported ? item : item with { Text = qualifier + item.Text };
        }
    }

    // Converte a aridade escrita no código para o nome do tipo usado nos metadados.
    static string TypeKey(string name, ReadOnlySpan<char> arguments)
    {
        if (arguments.IsEmpty) return name;
        int depth = 0, count = 1;
        foreach (char c in arguments)
            if (c == '<') ++depth;
            else if (c == '>') --depth;
            else if (depth == 1 && c == ',') ++count;
        return name + "`" + count;
    }

    static readonly string[] callbacks = ["Awake", "OnEnable", "Start", "FixedUpdate", "Update", "LateUpdate",
        "OnDisable", "OnDestroy", "OnClick", "OnInteract", "OnCollisionEnter", "OnCollisionExit", "OnTriggerEnter", "OnTriggerExit"];

    static IEnumerable<Suggestion> Callbacks(string line)
    {
        string pad = line[..(line.Length - line.TrimStart().Length)];
        bool withVoid = line.Trim() == "void";
        if (!withVoid && line.Trim().Length != 0) yield break;
        foreach (string name in callbacks)
        {
            string args = name.StartsWith("OnTrigger") ? "Collider other" : name.StartsWith("OnCollision") ?
                "Collision collision" : name == "OnInteract" ? "GameObject other" : "";
            string ending = "\n" + pad + "}";
            string snippet = (withVoid ? "" : "void ") + name + "(" + args + ")\n" + pad + "{\n" + pad + "    " + ending;
            yield return new(name + "()    •    evento", snippet, ending.Length);
        }
    }

    public Suggestion[] Find(string code, int caret, out int first)
    {
        static bool Word(char c) => c == '_' || char.IsLetterOrDigit(c);
        first = Math.Clamp(caret, 0, code.Length);
        while (first > 0 && Word(code[first - 1])) first--;
        string prefix = code[first..caret];
        IEnumerable<Suggestion> candidates;
        if (first > 0 && code[first - 1] == '.')
        {
            int start = first - 1;
            int depth = 0;
            while (start > 0 && (depth > 0 || code[start - 1] == '>'))
            {
                char c = code[--start];
                if (c == '>') ++depth;
                if (c == '<') --depth;
                if (c is '\n' or ';') break;
            }
            int end = start;
            while (start > 0 && Word(code[start - 1])) start--;
            string receiver = TypeKey(code[start..end], code.AsSpan(end, first - 1 - end));
            if (receiver is "Somnium" or "UnityEngine") candidates = modules.Keys.Select(k => new Suggestion(k, k));
            else if (modules.TryGetValue(receiver, out var types)) candidates = types;
            else if (groups.ContainsKey(receiver)) candidates = Members(receiver, true);
            else
            {
                string? type = receiver switch
                {
                    "this" => "SomniumBehaviour",
                    "transform" => "Transform",
                    "gameObject" => "GameObject",
                    _ => null
                };
                if (type == null)
                {
                    // Use o nome exato da variável para não consumir "public readonly" como um tipo.
                    if (receiver.Length > 0 && end == first - 1)
                    {
                        var pattern = @"\b(\w+)(<[\w.,<>?\[\] ]+>)?\??\s+" + Regex.Escape(receiver) + @"\b";
                        foreach (Match m in Regex.Matches(code[..start], pattern, RegexOptions.NonBacktracking))
                        {
                            var key = TypeKey(m.Groups[1].Value, m.Groups[2].ValueSpan);
                            if (groups.ContainsKey(key)) type = key;
                        }
                    }
                }
                candidates = type != null ? Members(type) : [];
            }
        }
        else
        {
            int line = first == 0 ? 0 : code.LastIndexOf('\n', first - 1) + 1;
            candidates = globals.Concat(ModuleTypes(code)).Concat(Callbacks(code[line..first]));
        }
        return candidates.Where(item => item.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .DistinctBy(item => item.Name).OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
