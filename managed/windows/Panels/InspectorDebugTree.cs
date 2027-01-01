// SPDX-License-Identifier: MIT
using System.Text.Encodings.Web;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    // A árvore é uma vista do nó inspecionado. Nenhuma operação escreve nos nós.
    sealed class InspectorDebugTree
    {
        internal const int Page = 64, MaxRows = 1024, SearchLimit = 4096, CopyLimit = 65536;
        const int MaxDepth = 32, MaxKey = 256, MaxPath = 1024, PreviewLimit = 160;
        static readonly JsonSerializerOptions DisplayJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        internal sealed class Field(string key, string path, JsonNode? value, Field? parent, int index, int depth)
        {
            public string Key => key;
            public string Path => path;
            public JsonNode? Value => value;
            public Field? Parent => parent;
            public int Index => index;
            public int Depth => depth;
            public int PageStart = -1;
            public bool Pager => PageStart >= 0;
            public bool Container => value is JsonObject or JsonArray;
            public int Count => value switch { JsonObject obj => obj.Count, JsonArray array => array.Count, _ => 0 };
            public JsonValueKind Kind => value?.GetValueKind() ?? JsonValueKind.Null;
            string? preview;
            public string Preview => preview ??= Format();
            string Format()
            {
                if (value is JsonObject) return Count == 1 ? "{ 1 campo }" : $"{{ {Count} campos }}";
                if (value is JsonArray) return Count == 1 ? "[ 1 item ]" : $"[ {Count} itens ]";
                if (value is JsonValue scalar && scalar.TryGetValue<string>(out var text))
                {
                    if (text.Length <= PreviewLimit) return JsonSerializer.Serialize(text, DisplayJson);
                    int end = char.IsHighSurrogate(text[PreviewLimit - 1]) ? PreviewLimit - 1 : PreviewLimit;
                    return JsonSerializer.Serialize(text[..end] + "…", DisplayJson) + $"  ({text.Length} caracteres)";
                }
                return value?.ToJsonString() ?? "null";
            }
        }

        readonly HashSet<string> exceptions = [];
        readonly Dictionary<string, int> pages = [];
        bool expandAll;
        internal readonly List<Field> Rows = [];
        internal bool Partial { get; private set; }
        internal string Query { get; private set; } = "";
        internal bool Open(string path) => expandAll != exceptions.Contains(path);
        internal void Toggle(string path) { if (!exceptions.Add(path)) exceptions.Remove(path); }
        internal void SetAll(bool open) { expandAll = open; exceptions.Clear(); pages.Clear(); }
        internal void SetPage(string path, int start) => pages[path] = Math.Max(0, start);

        static string ChildPath(string parent, string key)
        {
            if (key.Length > 0 && (char.IsLetter(key[0]) || key[0] == '_') &&
                key.All(c => char.IsLetterOrDigit(c) || c == '_')) return parent + "." + key;
            return parent + "[" + JsonSerializer.Serialize(key, DisplayJson) + "]";
        }

        Field? Child(Field parent, int index)
        {
            string key, path;
            JsonNode? value;
            if (parent.Value is JsonObject obj)
            {
                (key, value) = obj.GetAt(index);
                if (key.Length > MaxKey) { Partial = true; return null; }
                path = ChildPath(parent.Path, key);
            }
            else
            {
                key = $"[{index}]"; path = parent.Path + key;
                value = parent.Value![index];
            }
            if (path.Length > MaxPath) { Partial = true; return null; }
            return new(key, path, value, parent, index, parent.Depth + 1);
        }

        internal void Build(JsonObject target, string filter)
        {
            Rows.Clear(); Partial = false; Query = filter.Trim();
            var root = new Field("", "$", target, null, 0, -1);
            if (Query == "") AppendBranch(root);
            else if (Exact(root, Query) is { } exact) Rows.Add(exact);
            else Search(root);
        }

        void AppendBranch(Field parent)
        {
            int n = parent.Count;
            if (n == 0) return;
            if (parent.Depth >= MaxDepth - 1 || Rows.Count >= MaxRows) { Partial = true; return; }
            int start = Math.Min(pages.GetValueOrDefault(parent.Path), (n - 1) / Page * Page);
            if (n > Page) Rows.Add(new("", parent.Path, parent.Value, parent, 0, parent.Depth + 1) { PageStart = start });
            int end = Math.Min(n, start + Page);
            for (int i = start; i < end; i++)
            {
                if (Rows.Count >= MaxRows) { Partial = true; break; }
                var child = Child(parent, i);
                if (child == null) continue;
                Rows.Add(child);
                if (child.Container && Open(child.Path)) AppendBranch(child);
            }
        }

        // A busca em largura dá prioridade aos campos do objeto e aos componentes.
        // Não percorra um mapa de milhares de células antes de examinar os demais ramos.
        void Search(Field root)
        {
            var pending = new Queue<Field>();
            pending.Enqueue(root);
            int remaining = SearchLimit;
            var terms = Query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            bool Matches(string path)
            {
                foreach (var term in terms)
                    if (matcher.IndexOf(path, term, CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreCase) < 0) return false;
                return true;
            }
            while (pending.TryDequeue(out var parent))
            {
                int count = parent.Count;
                if (parent.Depth >= MaxDepth - 1) { Partial |= count != 0; continue; }
                for (int i = 0; i < count; i++)
                {
                    if (--remaining < 0 || Rows.Count >= MaxRows) { Partial = true; return; }
                    var child = Child(parent, i);
                    if (child == null) continue;
                    if (Matches(child.Path)) Rows.Add(child);
                    if (child.Container) pending.Enqueue(child);
                }
            }
        }

        // Um caminho copiado com $ chega ao índice indicado sem enumerar o restante da coleção.
        Field? Exact(Field root, string path)
        {
            if (path.Length < 2 || path[0] != '$') return null;
            int at = 1;
            var node = root;
            while (at < path.Length && node.Depth < MaxDepth - 1)
            {
                int index;
                if (node.Value is JsonArray array && path[at] == '[')
                {
                    int end = path.IndexOf(']', at + 1);
                    if (end < 0 || !int.TryParse(path.AsSpan(at + 1, end - at - 1), NumberStyles.None,
                        CultureInfo.InvariantCulture, out index) || index >= array.Count) return null;
                    at = end + 1;
                }
                else if (node.Value is JsonObject obj)
                {
                    string name;
                    if (path[at] == '.')
                    {
                        int begin = ++at;
                        while (at < path.Length && path[at] is not ('.' or '[')) at++;
                        name = path[begin..at];
                    }
                    else if (path[at] == '[' && at + 1 < path.Length && path[at + 1] == '"')
                    {
                        int begin = ++at;
                        while (++at < path.Length && path[at] != '"') if (path[at] == '\\') at++;
                        if (at + 1 >= path.Length || path[at + 1] != ']') return null;
                        try { name = JsonSerializer.Deserialize<string>(path[begin..(at + 1)])!; }
                        catch (JsonException) { return null; }
                        at += 2;
                    }
                    else return null;
                    index = obj.IndexOf(name);
                    if (index < 0) return null;
                }
                else return null;
                if (Child(node, index) is not { } item) return null;
                node = item;
            }
            return at == path.Length ? node : null;
        }

        internal void Reveal(Field field)
        {
            var child = field;
            while (child.Parent is { } parent)
            {
                if (!Open(parent.Path)) Toggle(parent.Path);
                SetPage(parent.Path, child.Index / Page * Page);
                child = parent;
            }
        }

        // Verifique o custo antes de pedir o JSON completo. Nunca copie o texto abreviado da tela.
        internal static string? CopyText(Field field, bool path)
        {
            if (path) return field.Path;
            int nodes = SearchLimit, chars = CopyLimit;
            bool Fits(JsonNode? node, int depth)
            {
                if (--nodes < 0 || depth > MaxDepth) return false;
                if (node is JsonObject obj)
                {
                    if (obj.Count > nodes) return false;
                    foreach (var (key, child) in obj)
                        if ((chars -= key.Length) < 0 || !Fits(child, depth + 1)) return false;
                }
                else if (node is JsonArray array)
                {
                    if (array.Count > nodes) return false;
                    foreach (var child in array) if (!Fits(child, depth + 1)) return false;
                }
                else if (node is JsonValue scalar && scalar.TryGetValue<string>(out var text)) chars -= text.Length;
                return chars >= 0;
            }
            if (!Fits(field.Value, 0)) return null;
            string json = field.Value?.ToJsonString(DisplayJson) ?? "null";
            return json.Length <= CopyLimit ? json : null;
        }
    }
}
