// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Somnium;

// O monitor só percorre campos de instâncias já construídas no processo do jogo.
// Não chama getters, métodos, conversores ou ToString definidos pelo projeto.
internal sealed class ObservedField
{
    internal readonly string Key, Kind;
    private readonly FieldInfo info;
    private readonly ScriptField? serialized;
    private readonly RangeAttribute? range;
    private readonly MinAttribute? minimum;
    private readonly string tip;

    internal ObservedField(FieldInfo field, string kind, bool editable)
    {
        info = field;
        Key = field.DeclaringType!.FullName + "." + field.Name;
        Kind = kind;
        if (editable) serialized = new ScriptField(field);
        range = field.GetCustomAttribute<RangeAttribute>();
        minimum = field.GetCustomAttribute<MinAttribute>();
        tip = field.GetCustomAttribute<TooltipAttribute>()?.tooltip ?? "";
    }

    internal static string? KindOf(Type t)
    {
        if (typeof(Object).IsAssignableFrom(t)) return "GameObject";
        if (t == typeof(bool)) return "bool";
        if (t == typeof(int)) return "int";
        if (t == typeof(float)) return "float";
        if (t == typeof(double)) return "double";
        if (t == typeof(string)) return "string";
        if (t.IsEnum) return "enum";
        if (t == typeof(short) || t == typeof(ushort) || t == typeof(byte) || t == typeof(sbyte) ||
            t == typeof(uint) || t == typeof(long) || t == typeof(ulong) || t == typeof(decimal) || t == typeof(char) ||
            t == typeof(Vector2) || t == typeof(Vector3) || t == typeof(Vector4) ||
            t == typeof(Vector2Int) || t == typeof(Vector3Int) || t == typeof(Quaternion) ||
            t == typeof(Color) || t == typeof(Color32) || t == typeof(GameObject)) return t.Name;
        return null;
    }

    internal void Write(SomniumBehaviour script, JsonElement value)
    {
        if (serialized == null) throw new InvalidOperationException("Campo somente para leitura.");
        if (Kind == "string" && (value.GetString() ?? "").Length > 4096)
            throw new ArgumentException("O texto excede 4.096 caracteres.");
        var parsed = serialized.Parse(value);
        if (Kind == "GameObject" && value.GetString() is { Length: > 0 } id &&
            ((parsed is Component part ? part.gameObject : parsed as GameObject) is not { } target ||
             target.id != id || target.Removed || target.PendingDestroy))
            throw new InvalidOperationException("O objeto de destino saiu da cena.");
        serialized.Write(script, parsed);
    }

    internal object Read(SomniumBehaviour script, bool present)
    {
        object? raw = info.GetValue(script);
        bool full = true;
        object? value = raw switch
        {
            null when Kind is "string" or "GameObject" => "",
            GameObject obj => obj.id,
            Component part => part.gameObject.id,
            Enum e => Enum.Format(info.FieldType, e, "G"),
            Vector2 v => new float[] { v.x, v.y },
            Vector3 v => new float[] { v.x, v.y, v.z },
            Vector4 v => new float[] { v.x, v.y, v.z, v.w },
            Vector2Int v => new int[] { v.x, v.y },
            Vector3Int v => new int[] { v.x, v.y, v.z },
            Quaternion q => new float[] { q.x, q.y, q.z, q.w },
            Color color => new float[] { color.r, color.g, color.b, color.a },
            Color32 bytes => new int[] { bytes.r, bytes.g, bytes.b, bytes.a },
            // A passagem por JSON não deve arredondar inteiros de 64 bits.
            long or ulong or decimal => Convert.ToString(raw, CultureInfo.InvariantCulture),
            char c => c.ToString(),
            _ => raw
        };
        if (value is string { Length: > 4096 } text)
        {
            value = text[..4096] + "…";
            full = false;
        }
        if (value is float f && !float.IsFinite(f) || value is double d && !double.IsFinite(d) ||
            value is float[] array && array.Any(n => !float.IsFinite(n)))
        {
            value = raw is float or double ? Convert.ToString(raw, CultureInfo.InvariantCulture) : "(componente não finito)";
            full = false;
        }
        static float? Bound(float? n) => n.HasValue && float.IsFinite(n.Value) ? n : null;
        return new
        {
            key = Key, name = info.Name, declaring = info.DeclaringType!.Name, kind = Kind, value,
            writable = serialized != null && present, complete = full, isNull = raw == null && Kind == "string",
            min = Bound(range?.min ?? minimum?.min), max = Bound(range?.max),
            tooltip = tip.Length <= 512 ? tip : tip[..512]
        };
    }
}

internal sealed partial class ScriptType
{
    private ObservedField[]? observed;
    internal ObservedField[] Observed
    {
        get
        {
            if (observed != null) return observed;
            List<ObservedField> result = [];
            HashSet<string> inspector = new(StringComparer.Ordinal);
            for (var t = Type; t != null && t != typeof(SomniumBehaviour); t = t.BaseType)
            {
                foreach (var member in t.GetFields(Declared))
                {
                    if (member.IsStatic || member.IsLiteral || member.IsDefined(typeof(CompilerGeneratedAttribute)) ||
                        ObservedField.KindOf(member.FieldType) is not string kind) continue;
                    bool editable = ScriptField.SerializableValue(member) && inspector.Add(member.Name) &&
                        !member.IsDefined(typeof(HideInInspector));
                    result.Add(new ObservedField(member, kind, editable));
                }
            }
            return observed = result.ToArray();
        }
    }
}

internal static partial class Runtime
{
    internal static string MonitorScripts(string json)
    {
        if (json.Length > 65536) throw new ArgumentException("Solicitação do monitor grande demais.");
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
        var request = document.RootElement;
        string Read(string name) => request.TryGetProperty(name, out var value) ? value.GetString() ?? "" : "";
        var command = Read("command");
        int offset = request.TryGetProperty("offset", out var n) ? n.GetInt32() : 0;
        if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
        if (command == "list")
        {
            List<object> rows = [];
            int total = 0;
            foreach (var owner in Objects.Values)
            {
                if (owner.Removed || owner.PendingDestroy) continue;
                foreach (var (id, instance) in owner.Instances)
                {
                    if (total++ < offset || rows.Count >= 512) continue;
                    rows.Add(new
                    {
                        owner = owner.id, component = id, type = instance.Info.Type.FullName,
                        active = instance.Active, present = instance.Present, enabled = instance.Script.enabled
                    });
                }
            }
            return JsonSerializer.Serialize(new { rows, total });
        }
        if (!Objects.TryGetValue(Read("owner"), out var entity) || entity.Removed || entity.PendingDestroy ||
            !entity.Instances.TryGetValue(Read("component"), out var target))
            throw new InvalidOperationException("A instância saiu da cena.");
        var fields = target.Info.Observed;
        bool present = target.Present && !entity.Suppressed;
        if (command == "read")
        {
            var rows = fields.Skip(offset).Take(64).Select(f => f.Read(target.Script, present)).ToArray();
            return JsonSerializer.Serialize(new { rows, total = fields.Length, active = target.Active, present });
        }
        if (command is not ("write" or "probe")) throw new ArgumentException("Operação de monitor inválida.");
        string key = Read("key");
        var field = Array.Find(fields, f => f.Key == key) ?? throw new ArgumentException("Campo ausente na classe.");
        if (command == "write")
        {
            if (!present) throw new InvalidOperationException("O objeto está inativo na cena.");
            field.Write(target.Script, request.GetProperty("value"));
        }
        return JsonSerializer.Serialize(new { field = field.Read(target.Script, present) });
    }
}
