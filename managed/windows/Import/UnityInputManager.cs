// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Somnium.Windows;

// Subconjunto textual de InputManager.asset. Nunca expande referências, lê outros arquivos
// ou executa scripts. Somente uma lista de registros escalares sob InputManager/m_Axes.
internal sealed class UnityInputManager
{
    internal const int MaxAxes = 256;
    internal const int MaxBytes = 1024 * 1024;
    internal JsonArray Axes { get; } = [];
    internal bool? PhysicalKeys { get; private set; }
    internal HashSet<string> Names { get; } = new(StringComparer.Ordinal);
    static readonly UTF8Encoding Utf8 = new(false, true);
    static InvalidDataException Error(int line, string reason) =>
        new($"InputManager.asset, linha {line} — {reason}");

    internal static UnityInputManager Open(string file)
    {
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length > MaxBytes) throw new InvalidDataException("InputManager.asset excede 1 MiB.");
        var bytes = new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        try { return Parse(Utf8.GetString(bytes)); }
        catch (DecoderFallbackException)
        {
            throw new InvalidDataException("Use o InputManager.asset em texto UTF-8 do diretório ProjectSettings.");
        }
    }

    internal static UnityInputManager Parse(string source)
    {
        if (source.Length > MaxBytes || Utf8.GetByteCount(source) > MaxBytes)
            throw new InvalidDataException("InputManager.asset excede 1 MiB.");
        var result = new UnityInputManager();
        using var reader = new StringReader(source.TrimStart('\uFEFF'));
        var headers = new HashSet<string>(StringComparer.Ordinal);
        var fields = new Dictionary<string, (int Line, string Value)>(StringComparer.Ordinal);
        bool root = false, list = false, document = false;
        int line = 0, start = 0, indent = -1;
        void Finish()
        {
            if (start == 0) return;
            var axis = Axis(fields, start);
            result.Axes.Add(axis);
            result.Names.Add(axis["name"]!.GetValue<string>());
            fields.Clear();
            start = 0;
        }
        while (reader.ReadLine() is { } raw)
        {
            line++;
            if (raw.Length > 8192 || raw.Any(char.IsControl)) throw Error(line, "Linha muito longa ou com caracteres de controle.");
            string s = raw.TrimStart(' ');
            int spaces = raw.Length - s.Length;
            s = s.TrimEnd(' ');
            if (s == "" || s.StartsWith('#')) continue;
            if (!root)
            {
                if (spaces == 0 && !document && (s == "%YAML 1.1" || s == "%TAG !u! tag:unity3d.com,2011:")) continue;
                if (spaces == 0 && !document && s.StartsWith("--- !u!13 &", StringComparison.Ordinal) &&
                    long.TryParse(s.AsSpan(11), NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
                { document = true; continue; }
                if (spaces != 0 || s != "InputManager:")
                    throw Error(line, "Escolha ProjectSettings/InputManager.asset em texto, com a raiz InputManager.");
                root = true;
                continue;
            }
            if (list && (s == "-" || s.StartsWith("- ", StringComparison.Ordinal)))
            {
                if (spaces is not (2 or 4) || indent != -1 && spaces != indent)
                    throw Error(line, "Recuo inválido na lista de eixos.");
                Finish();
                if (result.Axes.Count == MaxAxes) throw Error(line, "O projeto admite no máximo 256 entradas de eixo.");
                start = line;
                indent = spaces;
                s = s[1..].TrimStart(' ');
                if (s == "") continue;
                spaces += 2;
            }
            int colon = s.IndexOf(':');
            if (colon <= 0) throw Error(line, "Esperado um campo com valor simples.");
            string key = s[..colon], value = s[(colon + 1)..].Trim(' ');
            if (spaces == 2)
            {
                if (list && start == 0) throw Error(line, "Lista incompleta. Use m_Axes: [] para uma lista vazia.");
                Finish();
                list = false;
                if (!headers.Add(key)) throw Error(line, "Campo repetido em InputManager.");
                switch (key)
                {
                    case "m_Axes":
                        if (value is not ("" or "[]")) throw Error(line, "A lista m_Axes deve estar em linhas separadas.");
                        list = value == "";
                        break;
                    case "m_UsePhysicalKeys": result.PhysicalKeys = Flag(value, line, key); break;
                    case "m_ObjectHideFlags" or "serializedVersion":
                        Integer(value, line, key, int.MaxValue);
                        break;
                    default: throw Error(line, "Campo não reconhecido na raiz do InputManager.");
                }
                continue;
            }
            if (!list || start == 0 || spaces != indent + 2) throw Error(line, "Campo fora de uma entrada de m_Axes.");
            if (key is not ("serializedVersion" or "m_Name" or "descriptiveName" or "descriptiveNegativeName" or
                "negativeButton" or "positiveButton" or "altNegativeButton" or "altPositiveButton" or
                "gravity" or "dead" or "sensitivity" or "snap" or "invert" or "type" or "axis" or "joyNum"))
                throw Error(line, "Campo de eixo não reconhecido.");
            if (!fields.TryAdd(key, (line, value))) throw Error(line, $"Campo {key} repetido no mesmo eixo.");
        }
        if (!headers.Contains("m_Axes")) throw Error(Math.Max(1, line), "A lista m_Axes não foi encontrada.");
        if (list && start == 0) throw Error(line, "Lista incompleta. Use m_Axes: [] para uma lista vazia.");
        Finish();
        return result;
    }

    static int Integer(string raw, int line, string field, int limit)
    {
        if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n >= 0 && n <= limit) return n;
        throw Error(line, $"{field} deve ser um inteiro entre 0 e {limit}.");
    }
    static bool Flag(string raw, int line, string field) => raw switch
    {
        "0" or "false" => false, "1" or "true" => true,
        _ => throw Error(line, $"{field} deve ser 0 ou 1.")
    };
    static string Text(string raw, int line, string field, int max)
    {
        string value;
        if (raw.StartsWith('"'))
        {
            var sb = new StringBuilder();
            int i = 1;
            while (i < raw.Length && raw[i] != '"')
            {
                char ch = raw[i++];
                if (ch != '\\') { sb.Append(ch); continue; }
                if (i >= raw.Length) throw Error(line, $"Escape incompleto em {field}.");
                char code = raw[i++];
                if (code is '"' or '\\' or '/') { sb.Append(code); continue; }
                int digits = code switch { 'u' => 4, 'x' => 2, 'U' => 8, _ => 0 };
                if (digits == 0 || i + digits > raw.Length ||
                    !int.TryParse(raw.AsSpan(i, digits), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int n)
                    || !Rune.IsValid(n)) throw Error(line, $"Escape inválido em {field}.");
                sb.Append(char.ConvertFromUtf32(n)); i += digits;
            }
            if (i != raw.Length - 1) throw Error(line, $"Aspas inválidas em {field}.");
            value = sb.ToString();
        }
        else if (raw.StartsWith('\''))
        {
            if (raw.Length < 2 || !raw.EndsWith('\'') || raw[1..^1].Replace("''", "").Contains('\''))
                throw Error(line, $"Aspas inválidas em {field}.");
            value = raw[1..^1].Replace("''", "'");
        }
        else
        {
            if (raw.Length > 0 && raw[0] is '&' or '*' or '!' or '|' or '>' or '{' ||
                raw.Contains(" #", StringComparison.Ordinal) || raw.Contains(": ", StringComparison.Ordinal))
                throw Error(line, $"Valor composto em {field}. Use texto entre aspas.");
            value = raw;
        }
        if (value.Length > max || value.Any(c => char.IsControl(c) || c is '\u2028' or '\u2029'))
            throw Error(line, $"{field} aceita até {max} caracteres sem controles.");
        if (field == "m_Name" && (value.Length == 0 || value.Trim() != value))
            throw Error(line, "O nome do eixo precisa de 1 a 64 caracteres sem espaços nas extremidades.");
        return value;
    }

    static JsonObject Axis(Dictionary<string, (int Line, string Value)> fields, int start)
    {
        int Index(string key, int max) => fields.TryGetValue(key, out var f) ? Integer(f.Value, f.Line, key, max) : 0;
        bool Toggle(string key, bool fallback) => fields.TryGetValue(key, out var f) ? Flag(f.Value, f.Line, key) : fallback;
        string Label(string key, int max = 64) => fields.TryGetValue(key, out var f) ? Text(f.Value, f.Line, key, max) : "";
        double Number(string key, double fallback, int max = 10000)
        {
            if (!fields.TryGetValue(key, out var f)) return fallback;
            if (!double.TryParse(f.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)
                || !double.IsFinite(n) || n < 0 || n > max)
                throw Error(f.Line, $"{key} precisa ser um número de 0 a {max}.");
            return n;
        }
        if (!fields.ContainsKey("m_Name")) throw Error(start, "Entrada sem m_Name.");
        _ = Index("serializedVersion", int.MaxValue);
        int type = Index("type", 2);
        return new JsonObject
        {
            ["name"] = Label("m_Name"),
            ["type"] = type switch { 0 => "buttons", 1 => "mouse", _ => "joystick" },
            ["negativeButton"] = Label("negativeButton"), ["positiveButton"] = Label("positiveButton"),
            ["altNegativeButton"] = Label("altNegativeButton"), ["altPositiveButton"] = Label("altPositiveButton"),
            ["gravity"] = Number("gravity", type == 0 ? 3 : 0),
            ["dead"] = Number("dead", type switch { 0 => .001, 1 => 0, _ => .19 }, 1),
            ["sensitivity"] = Number("sensitivity", type switch { 0 => 3, 1 => .1, _ => 1 }),
            ["snap"] = Toggle("snap", type == 0), ["invert"] = Toggle("invert", false),
            ["axis"] = Index("axis", type == 1 ? 3 : 27), ["joyNum"] = Index("joyNum", 8),
            ["descriptiveName"] = Label("descriptiveName", 128),
            ["descriptiveNegativeName"] = Label("descriptiveNegativeName", 128)
        };
    }

    // As entradas de mesmo nome são um grupo. O teclado e o controle podem compartilhar o eixo.
    internal JsonArray Combine(JsonArray current, bool replaceAll)
    {
        var merged = new JsonArray();
        if (!replaceAll)
            foreach (var old in current)
                if (!Names.Contains(old!["name"]!.GetValue<string>())) merged.Add(old.DeepClone());
        foreach (var axis in Axes) merged.Add(axis!.DeepClone());
        return merged;
    }
}
