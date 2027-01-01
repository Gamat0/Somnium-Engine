// SPDX-License-Identifier: MIT
using System.Text.RegularExpressions;

namespace Somnium.Windows;

// A análise é estática. Ler o valor inicial no Inspetor nunca cria uma instância
// de uma classe do projeto. Valores calculados só existem quando se joga.
internal sealed record ScriptField(string Name, string Label, string Kind, string Tooltip,
    string Header, double? Min, double? Max, JsonNode? Value, JsonNode? Initial, bool Overridden)
{
    public int Spacing { get; init; }
    public bool TextArea { get; init; }
    public int MinLines { get; init; }
    public int MaxLines { get; init; }

    internal static string LabelOf(string name)
    {
        string label = Regex.Replace(name.TrimStart('_').Replace('_', ' '), @"(?<=\p{Ll})(?=\p{Lu})", " ");
        return label.Length == 0 ? name : char.ToUpperInvariant(label[0]) + label[1..];
    }
    public static ScriptField From(JsonObject spec, JsonObject instance)
    {
        string name = spec.S("name"), kind = spec.S("kind");
        string label = LabelOf(name);
        var initial = spec["initial"];
        var existing = instance["values"]?[name];
        bool incompatible = existing != null && kind switch
        {
            "Vector2" => existing is not JsonArray { Count: 2 },
            "Vector3" => existing is not JsonArray { Count: 3 },
            "Color" => HexColor(existing) == null,
            "bool" => existing.GetValueKind() is not (JsonValueKind.True or JsonValueKind.False),
            "string" or "GameObject" => existing.GetValueKind() != JsonValueKind.String,
            "int" => !Number(existing, out double i) || i != Math.Truncate(i),
            _ => !Number(existing, out _)
        };
        var value = incompatible ? initial : existing ?? initial;
        if (kind == "Color")
        {
            initial = HexColor(initial);
            value = HexColor(value);
        }
        // O editor exibe um ponto de partida, mas só o grava após uma alteração explícita.
        value ??= kind switch
        {
            "string" or "GameObject" => JsonValue.Create(""),
            "Color" => JsonValue.Create("#000000"),
            "Vector2" => new JsonArray(0, 0),
            "Vector3" => new JsonArray(0, 0, 0),
            "bool" => JsonValue.Create(false),
            _ => JsonValue.Create(0)
        };
        string tooltip = spec.S("tooltip");
        if (initial == null)
            tooltip = (tooltip + "  Valor inicial calculado pelo script ao iniciar.").Trim();
        if (incompatible)
            tooltip = (tooltip + "  O tipo mudou. Redefina o campo para descartar o valor anterior.").Trim();
        bool area = kind == "string" && spec["minLines"] != null;
        int minLines = area || kind == "string" && spec["lines"] != null
            ? (int)Math.Clamp(spec.N(area ? "minLines" : "lines"), 1, 12) : 0;
        var field = new ScriptField(name, label, kind, tooltip, spec.S("header"),
            spec["min"] == null ? null : spec.N("min"), spec["max"] == null ? null : spec.N("max"),
            value.DeepClone(), initial?.DeepClone(), existing != null)
        {
            Spacing = (int)Math.Round(Math.Clamp(spec.N("space"), 0, 128)),
            TextArea = area, MinLines = minLines,
            MaxLines = area ? (int)Math.Clamp(spec.N("maxLines"), minLines, 12) : minLines
        };
        if (kind is "int" or "double" or "float" or "string")
        {
            if (incompatible) return field with { Warning = "Tipo incompatível em " + label + ". O valor original foi mantido." };
            try
            {
                if (kind == "string") CheckText(value.ToString());
                else field = field with { NumericValue = field.ReadNumber(value.ToString(), false) };
            }
            catch (InvalidDataException ex) { return field with { Warning = ex.Message }; }
        }
        return field;
    }

    public const int TextLimit = 65_536;
    public const string TextLimitMessage = "O texto aceita até 65.536 unidades UTF-16.";
    public string Warning { get; init; } = "";
    public double NumericValue { get; private init; }
    // Só o trecho visível é enviado ao desenho. A caixa de edição recebe o texto completo.
    public static string Preview(string text)
    {
        const int limit = 4096;
        if (text.Length <= limit) return text;
        int end = char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit;
        return text[..end] + "…";
    }

    public static string ProjectText(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');
    public static string WindowsText(string text) => ProjectText(text).Replace("\n", "\r\n");

    public static void CheckText(string text)
    {
        if (text.Length > TextLimit) throw new InvalidDataException(TextLimitMessage);
        if (text.Contains('\0')) throw new InvalidDataException("O campo contém um caractere nulo. O texto original foi mantido.");
    }

    public (double Low, double High) Limits()
    {
        double low = Min ?? double.MinValue, high = Max ?? double.MaxValue;
        if (Kind == "int")
        {
            low = Math.Max(int.MinValue, Math.Ceiling(low));
            high = Math.Min(int.MaxValue, Math.Floor(high));
        }
        if (Kind == "float")
        {
            low = (float)Math.Max(float.MinValue, low);
            high = (float)Math.Min(float.MaxValue, high);
        }
        if (!double.IsFinite(low) || !double.IsFinite(high) || low > high)
            throw new InvalidDataException("Intervalo [Range] ou [Min] inválido em " + Label + ".");
        return (low, high);
    }

    // A entrada textual é lida diretamente no tipo do campo, inclusive em notação científica.
    // Somente a API de normalização ajusta valores aos atributos, como nas versões anteriores.
    double ReadNumber(string text, bool constrain)
    {
        string token = text.Trim().Replace(',', '.');
        const NumberStyles style = NumberStyles.Float;
        var culture = CultureInfo.InvariantCulture;
        double raw;
        if (Kind == "int" && int.TryParse(token, style, culture, out int integer)) raw = integer;
        else if (Kind == "float" && float.TryParse(token, style, culture, out float single) && float.IsFinite(single)) raw = single;
        else if (Kind == "double" && double.TryParse(token, style, culture, out double number) && double.IsFinite(number)) raw = number;
        else throw new InvalidDataException(Kind == "int"
            ? Label + " exige um inteiro entre -2147483648 e 2147483647."
            : Label + " exige um número finito do tipo " + Kind + ".");
        if (raw == 0 && token.TakeWhile(c => c is not ('e' or 'E')).Any(c => c is >= '1' and <= '9'))
            throw new InvalidDataException("Valor pequeno demais para " + Label + " (" + Kind + ").");
        var (low, high) = Limits();
        if (!constrain && (raw < low || raw > high))
            throw new InvalidDataException(Max == null ? Label + " exige no mínimo " + Format(low) + "."
                : Label + " deve ficar entre " + Format(low) + " e " + Format(high) + ".");
        return Math.Clamp(raw, low, high);
    }

    public JsonNode ParseNumber(string text, bool constrain = false)
    {
        double n = ReadNumber(text, constrain);
        return Kind switch
        {
            "int" => JsonValue.Create((int)n)!,
            "float" => JsonValue.Create((float)n)!,
            _ => JsonValue.Create(n)!
        };
    }

    public string Format(double value) => Kind == "float"
        ? ((float)value).ToString("R", CultureInfo.InvariantCulture)
        : value.ToString("R", CultureInfo.InvariantCulture);

    static bool Number(JsonNode? value, out double result)
    {
        result = 0;
        return value?.GetValueKind() == JsonValueKind.Number &&
            double.TryParse(value.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out result) &&
            double.IsFinite(result);
    }

    static string? HexColor(JsonNode? node)
    {
        if (node is JsonArray array && array.Count is 3 or 4)
        {
            string hex = "#";
            foreach (var channel in array)
            {
                if (!Number(channel, out double f)) return null;
                hex += ((int)Math.Round(Math.Clamp(f, 0, 1) * 255)).ToString("X2");
            }
            return hex;
        }
        return node is JsonValue && Regex.IsMatch(node.ToString(), @"\A#[0-9a-fA-F]{6}(?:[0-9a-fA-F]{2})?\z")
            ? node.ToString() : null;
    }

    public JsonNode? Normalize(JsonNode? value, JsonObject scene)
    {
        if (value == null) return null;
        switch (Kind)
        {
            case "bool" when value.GetValueKind() is JsonValueKind.True or JsonValueKind.False:
                return value.DeepClone();
            case "GameObject" when value.GetValueKind() == JsonValueKind.String:
                string id = value.ToString();
                if (id != "" && scene.Item("entities", id) == null)
                    throw new InvalidDataException("A referência precisa apontar para um objeto da cena atual.");
                return JsonValue.Create(id);
            case "string" when value.GetValueKind() == JsonValueKind.String:
                CheckText(value.ToString());
                return value.DeepClone();
            case "Color":
                if (HexColor(value) is string color)
                {
                    // Conservar o alfa quando o seletor de cor só devolve RGB.
                    if (color.Length == 7 && Value?.ToString() is { Length: 9 } prior) color += prior[7..];
                    return JsonValue.Create(color);
                }
                break;
            case "Vector2":
            case "Vector3":
                if (value is JsonArray v && v.Count == (Kind == "Vector2" ? 2 : 3) &&
                    v.All(n => Number(n, out double f) && Math.Abs(f) <= 1_000_000))
                    return v.DeepClone();
                break;
            case "float":
            case "double":
            case "int":
                if (value.GetValueKind() != JsonValueKind.Number) break;
                return ParseNumber(value.ToString(), constrain: true);
        }
        throw new InvalidDataException("Valor inválido para " + Name + " (" + Kind + ").");
    }
}

internal sealed partial class Studio
{
    IEnumerable<ScriptField> ScriptFields(JsonObject component)
    {
        if (scriptTypes.TryGetValue(component.S("script"), out var metadata))
            foreach (var spec in metadata.Objects("fields"))
                yield return ScriptField.From(spec, component);
    }

    string? ScriptFieldKind(string scriptId, string fieldName) =>
        scriptTypes.TryGetValue(scriptId, out var type)
            ? type.Objects("fields").FirstOrDefault(f => f.S("name") == fieldName)?["kind"]?.ToString() : null;

    void SetScriptValue(JsonObject component, ScriptField field, JsonNode? value)
    {
        if (busy || game != null || !ReferenceEquals(component.Root, project)) return;
        try
        {
            var normalized = field.Normalize(value, scene);
            if (JsonNode.DeepEquals(component["values"]?[field.Name], normalized)) return;
            Change(() =>
            {
                component["values"] ??= new JsonObject();
                var fields = component["values"]!.AsObject();
                if (normalized == null) fields.Remove(field.Name);
                else fields[field.Name] = normalized;
            });
        }
        catch (InvalidDataException ex) { Log(ex.Message, true); }
    }
}
