// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// A classe pode se repetir no mesmo objeto. O nome não identifica uma instância.
internal sealed record LiveScript(string Scene, string Owner, string Component, string Source, string Name,
    string Type, bool Active, bool Present, bool Enabled)
{
    public bool Same(LiveScript? other) =>
        other != null && Scene == other.Scene && Owner == other.Owner && Component == other.Component && Source == other.Source;

    public string Status => !Present ? "Inativo" : Active ? "Ativo" : !Enabled ? "Desativado" : "Suspenso";

    public JsonObject? FindComponent(JsonObject? scene)
    {
        if (scene == null || scene.S("id") != Scene || Source.Length == 0) return null;
        var part = scene.Item("entities", Owner)?.Item("components", Component);
        return part.S("script") == Source ? part : null;
    }

    public bool BelongsTo(JsonObject project) =>
        project.Item("scripts", Source) != null && FindComponent(project.Item("scenes", Scene)) != null;
}

internal sealed record LiveValue(string Key, string Name, string Declaring, string Kind, JsonNode Value,
    bool Writable, bool Complete, bool IsNull, string Tooltip, double? Min, double? Max)
{
    public static LiveValue Read(JsonObject item) => new(
        item.S("key"), item.S("name"), item.S("declaring"), item.S("kind"),
        item["value"]?.DeepClone() ?? throw new InvalidDataException("O campo não retornou um valor."),
        item.B("writable"), item.B("complete"), item.B("isNull"), item.S("tooltip"),
        item["min"] == null ? null : item.N("min"), item["max"] == null ? null : item.N("max"));

    static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    bool Integral => Kind is "int" or "Int16" or "UInt16" or "UInt32" or "Int64" or "UInt64" or "Byte" or "SByte";
    public bool Ordered => Integral || Kind is "float" or "double" or "Decimal";
    public bool Copyable => Writable && Complete && !IsNull;
    public string[] Operators => Ordered ? ["Mudou", "==", "!=", ">", ">=", "<", "<="] : ["Mudou", "==", "!="];

    public static string Describe(JsonNode value, string kind, JsonObject? scene = null)
    {
        if (value is JsonArray v) return string.Join("; ", v.Select(n => n!.ToString()));
        if (kind == "bool") return value.GetValue<bool>() ? "Verdadeiro" : "Falso";
        if (kind == "GameObject" && scene != null)
        {
            var id = value.ToString();
            return id.Length == 0 ? "Nenhum" : scene.Item("entities", id)?.S("name") ?? "(ausente) " + id;
        }
        return value.ToString();
    }

    public string Display(JsonObject? scene = null) => IsNull ? "null" : Describe(Value, Kind, scene);
    public string Hint => Kind switch
    {
        "Vector2" or "Vector2Int" => "X ; Y",
        "Vector3" or "Vector3Int" => "X ; Y ; Z",
        "Vector4" or "Quaternion" => "X ; Y ; Z ; W",
        "Color" => "R ; G ; B ; A ou #RRGGBBAA",
        "Color32" => "R ; G ; B ; A em bytes",
        "GameObject" => "Objeto desta cena",
        _ when Min != null && Max != null => $"[Range]  {Min} a {Max}",
        _ => Kind
    };

    static double Number(string raw)
    {
        if (double.TryParse(raw.Trim().Replace(',', '.'), NumberStyles.Float, Invariant, out var n) && double.IsFinite(n))
            return n;
        throw new InvalidDataException("Digite um número finito.");
    }

    static decimal Exact(string raw)
    {
        if (decimal.TryParse(raw.Trim().Replace(',', '.'), NumberStyles.Float, Invariant, out var n)) return n;
        throw new InvalidDataException("Digite um número dentro do intervalo permitido.");
    }

    public JsonNode Parse(string raw)
    {
        switch (Kind)
        {
            case "string": case "enum": return JsonValue.Create(raw);
            case "Char":
                if (raw.Length != 1) throw new InvalidDataException("Digite um caractere.");
                return JsonValue.Create(raw);
            case "GameObject": return JsonValue.Create(raw);
            case "bool":
                if (raw is "true" or "Verdadeiro") return JsonValue.Create(true);
                if (raw is "false" or "Falso") return JsonValue.Create(false);
                throw new InvalidDataException("Escolha Verdadeiro ou Falso.");
            case "Color" when raw.StartsWith('#'):
                if (raw.Length is not (7 or 9) || !raw[1..].All(Uri.IsHexDigit))
                    throw new InvalidDataException("Cor inválida. Use #RRGGBB ou #RRGGBBAA.");
                JsonArray result = [];
                for (int i = 1; i < raw.Length; i += 2)
                    result.Add(byte.Parse(raw.AsSpan(i, 2), NumberStyles.HexNumber, Invariant) / 255f);
                if (result.Count == 3) result.Add(1f);
                return result;
            case "Vector2":
            case "Vector3":
            case "Vector4":
            case "Quaternion":
            case "Color":
            case "Color32":
            case "Vector2Int":
            case "Vector3Int":
                int count = Kind switch { "Vector2" or "Vector2Int" => 2, "Vector3" or "Vector3Int" => 3, _ => 4 };
                string[] parts = raw.Split(';', StringSplitOptions.TrimEntries);
                if (parts.Length != count) throw new InvalidDataException($"Separe {count} números por ponto e vírgula.");
                JsonArray values = [];
                foreach (var part in parts)
                {
                    var n = Number(part);
                    if (Kind is "Vector2Int" or "Vector3Int" or "Color32")
                    {
                        if (n != Math.Truncate(n) || n < int.MinValue || n > int.MaxValue ||
                            Kind == "Color32" && (n < 0 || n > 255)) throw new InvalidDataException("Componente inteiro inválido.");
                        values.Add((int)n);
                    }
                    else if (float.IsFinite((float)n)) values.Add((float)n);
                    else throw new InvalidDataException("Componente fora do intervalo.");
                }
                return values;
            case "float":
                float f = (float)Number(raw);
                if (!float.IsFinite(f)) throw new InvalidDataException("Número fora do intervalo de float.");
                return JsonValue.Create(f);
            case "double": return JsonValue.Create(Number(raw));
            case "Decimal": return JsonValue.Create(Exact(raw).ToString(Invariant));
            default:
                if (!Integral) throw new InvalidDataException("Tipo de campo desconhecido.");
                var d = Exact(raw);
                if (d != decimal.Truncate(d)) throw new InvalidDataException("Digite um número inteiro.");
                if (Kind is "Int64" or "UInt64") return JsonValue.Create(d.ToString(Invariant));
                if (Kind == "int" && (d < int.MinValue || d > int.MaxValue))
                    throw new InvalidDataException("Valor fora do intervalo de int.");
                return JsonValue.Create(d);
        }
    }

    public bool Match(string op, JsonNode target, bool nullTarget = false)
    {
        if (!Complete) throw new InvalidDataException("O campo não contém um valor completo para comparar.");
        if (Kind == "string" && (IsNull || nullTarget))
            return op == "==" ? IsNull == nullTarget : IsNull != nullTarget;
        int delta = !Ordered ? JsonNode.DeepEquals(Value, target) ? 0 : 1 :
            Kind is "float" or "double" ? Number(Value.ToString()).CompareTo(Number(target.ToString())) :
            Exact(Value.ToString()).CompareTo(Exact(target.ToString()));
        return op switch
        {
            "==" => delta == 0,
            "Mudou" or "!=" => delta != 0,
            ">" when Ordered => delta > 0,
            ">=" when Ordered => delta >= 0,
            "<" when Ordered => delta < 0,
            "<=" when Ordered => delta <= 0,
            _ => throw new InvalidDataException("Comparação inválida para o tipo de campo.")
        };
    }

    public JsonNode ForDesign(JsonObject scene)
    {
        if (!Copyable || Name.Length is 0 or > 256)
            throw new InvalidDataException($"O campo {Name} não pode ser copiado.");
        if (Kind == "GameObject" && Value.ToString() is { Length: > 0 } id && scene.Item("entities", id) == null)
            throw new InvalidDataException($"O objeto apontado por {Name} só existe na simulação.");
        if (Kind == "string" && Value.ToString().Length > 2048)
            throw new InvalidDataException($"O campo {Name} excede os 2.048 caracteres de um projeto.");
        // O Inspetor limita números e cores durante edição. Uma cópia deve preservar o
        // valor da simulação, inclusive alfa e frações, ou avisar que isso é impossível.
        foreach (var number in Value is JsonArray channels ? channels : new JsonArray(Value.DeepClone()))
        {
            if (number?.GetValueKind() != JsonValueKind.Number) continue;
            double n = Number(number.ToString());
            if (Math.Abs(n) > 1_000_000 || Ordered && (n < Min || n > Max))
                throw new InvalidDataException($"O valor de {Name} está fora do intervalo do Inspetor.");
        }
        return Value.DeepClone();
    }
}

internal sealed record MonitorCondition(LiveScript Script, LiveValue Field, string Operator, JsonNode Target)
{
    public static MonitorCondition Arm(LiveScript script, LiveValue value, string op, string expected)
    {
        if (!value.Complete || !value.Operators.Contains(op))
            throw new InvalidDataException("Escolha um campo e uma comparação válidos.");
        return new(script, value, op, op == "Mudou" ? value.Value.DeepClone() : value.Parse(expected));
    }

    public string Label(JsonObject scene) => Script.Name + "  /  " + Field.Name + "  " +
        (Operator == "Mudou" ? "mudou" : Operator + "  " + LiveValue.Describe(Target, Field.Kind, scene));
}

// O lote é preparado e validado antes de encerrar a prévia. Uma única troca de
// valores acontece dentro de Change(), com o histórico habitual do editor.
internal sealed class MonitorCopy
{
    readonly LiveScript script;
    readonly JsonObject values = [];
    public int Count => values.Count;
    public string Scene => script.Scene;
    public string Owner => script.Owner;
    public string Summary => string.Join(Environment.NewLine, values.Take(8).Select(kv =>
        "  " + kv.Key + "  =  " + Short(kv.Value!.ToString()))) +
        (Count > 8 ? $"\n  … e mais {Count - 8} campos" : "");
    static string Short(string text) => text.Length <= 90 ? text : text[..89] + "…";

    public MonitorCopy(JsonObject project, LiveScript instance, IEnumerable<LiveValue> fields)
    {
        script = instance;
        if (!script.BelongsTo(project)) throw new InvalidDataException("A instância só existe durante a simulação.");
        JsonObject scene = project.Item("scenes", script.Scene)!;
        var part = script.FindComponent(scene)!;
        foreach (var item in fields)
        {
            JsonNode next = item.ForDesign(scene);
            if (!JsonNode.DeepEquals(next, part["values"]?[item.Name])) values.Add(item.Name, next);
        }
        if (Count == 0) throw new InvalidDataException("Os campos marcados já têm esses valores na cena.");
    }

    public void Apply(JsonObject project)
    {
        var part = script.FindComponent(project.Item("scenes", script.Scene))
            ?? throw new InvalidDataException("O componente de destino foi alterado ou removido.");
        var result = part["values"]?.DeepClone().AsObject() ?? [];
        foreach (var pair in values) result[pair.Key] = pair.Value!.DeepClone();
        part["values"] = result;
    }
}
