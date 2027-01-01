// SPDX-License-Identifier: MIT
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Somnium.Events;

namespace Somnium;

// Metadados pertencem à classe. Valores originais e alterações do inspetor pertencem à instância.
internal sealed class ScriptField(FieldInfo member)
{
    private readonly RangeAttribute? range = member.GetCustomAttribute<RangeAttribute>();
    private readonly MinAttribute? minimum = member.GetCustomAttribute<MinAttribute>();
    private readonly string[] previousNames = member.GetCustomAttributes<FormerlySerializedAsAttribute>()
        .Select(a => a.oldName).ToArray();
    internal string Name => member.Name;
    internal object? Read(SomniumBehaviour script) => member.GetValue(script);
    internal void Write(SomniumBehaviour script, object? value) => member.SetValue(script, value);

    internal bool TryRead(JsonElement values, out JsonElement value)
    {
        if (values.TryGetProperty(Name, out value)) return true;
        foreach (var key in previousNames)
            if (values.TryGetProperty(key, out value)) return true;
        return false;
    }

    private static bool Serialized(FieldInfo field) =>
        !field.IsStatic && !field.IsLiteral &&
        (field.IsPublic || field.IsDefined(typeof(SerializeField))) &&
        !field.IsDefined(typeof(NonSerializedAttribute));

    internal static bool IsEvent(FieldInfo field)
    {
        if (!typeof(UnityEventBase).IsAssignableFrom(field.FieldType) || field.FieldType.IsAbstract ||
            !Serialized(field) || field.IsDefined(typeof(ObsoleteAttribute)) ||
            field.IsDefined(typeof(CompilerGeneratedAttribute))) return false;
        // A classe base isolada não define a assinatura de Invoke.
        for (var t = field.FieldType; t != typeof(UnityEventBase); t = t.BaseType!)
        {
            var type = t.IsGenericType ? t.GetGenericTypeDefinition() : t;
            if (type == typeof(UnityEvent) || type == typeof(UnityEvent<>) || type == typeof(UnityEvent<,>) ||
                type == typeof(UnityEvent<,,>) || type == typeof(UnityEvent<,,,>)) return true;
        }
        return false;
    }

    internal void InitializeEvent(SomniumBehaviour script)
    {
        if (Read(script) != null || member.IsInitOnly) return;
        try { Write(script, Activator.CreateInstance(member.FieldType, nonPublic: true)); }
        catch (Exception ex) { Runtime.Report(script.gameObject.id, $"{script.GetType().Name}.{Name}", ex); }
    }

    internal void ApplyEvent(SomniumBehaviour script, JsonElement events)
    {
        if (Read(script) is not UnityEventBase instance) return;
        var bindings = default(JsonElement);
        if (events.ValueKind == JsonValueKind.Object) TryRead(events, out bindings);
        instance.BindPersistent(bindings);
    }

    // HideInInspector controla a edição. A cena e as cópias ainda carregam o valor.
    internal static bool SerializableValue(FieldInfo field) =>
        !field.IsInitOnly && Serialized(field) &&
        (field.FieldType == typeof(int) || field.FieldType == typeof(float) || field.FieldType == typeof(double) ||
         field.FieldType == typeof(bool) || field.FieldType == typeof(string) || field.FieldType == typeof(Vector2) ||
         field.FieldType == typeof(Vector3) || field.FieldType == typeof(Color) || typeof(Object).IsAssignableFrom(field.FieldType));

    private static float Single(JsonElement element)
    {
        float value = element.GetSingle();
        return float.IsFinite(value) ? value : throw new FormatException("Número fora do intervalo.");
    }

    internal object? Parse(JsonElement value)
    {
        var type = member.FieldType;
        if (type == typeof(string)) return value.GetString() ?? "";
        if (type == typeof(bool)) return value.GetBoolean();
        if (typeof(Object).IsAssignableFrom(type))
        {
            if (value.GetString() is not { Length: > 0 } id || GameObject.Find(id) is not { } obj) return null;
            return type.IsInstanceOfType(obj) ? obj : obj.GetComponent(type);
        }
        if (type == typeof(Color) && value.ValueKind == JsonValueKind.String)
            return Color.FromHex(value.GetString()!);
        if (type == typeof(Vector2) && value.GetArrayLength() == 2)
            return new Vector2(Single(value[0]), Single(value[1]));
        if (type == typeof(Vector3) && value.GetArrayLength() == 3)
            return new Vector3(Single(value[0]), Single(value[1]), Single(value[2]));
        if (type == typeof(Color) && value.GetArrayLength() is 3 or 4)
            return new Color(Single(value[0]), Single(value[1]), Single(value[2]),
                value.GetArrayLength() == 4 ? Single(value[3]) : 1f);

        var n = value.GetDouble();
        if (!double.IsFinite(n)) throw new FormatException("Número fora do intervalo.");
        if (range != null) n = Math.Clamp(n, range.min, range.max);
        if (minimum != null) n = Math.Max(n, minimum.min);
        if (type == typeof(double)) return n;
        if (type == typeof(float) && float.IsFinite((float)n)) return (float)n;
        if (type == typeof(int) && n == Math.Truncate(n)) return checked((int)n);
        throw new FormatException($"Valor incompatível com {type.Name}.");
    }
}

internal sealed class Inspector(SomniumBehaviour script, ScriptField[] fields, ScriptField[] eventFields)
{
    private static readonly object Missing = new();
    private readonly object?[] defaults = fields.Select(f => f.Read(script)).ToArray();
    private readonly object?[] previous = fields.Select(_ => (object?)Missing).ToArray();
    private bool? previousEnabled;
    internal void InitiallyEnabled() => previousEnabled = true;

    internal void Apply(JsonElement component)
    {
        bool enabled = !component.TryGetProperty("enabled", out var state) || state.ValueKind != JsonValueKind.False;
        if (enabled != previousEnabled) script.enabled = enabled;
        previousEnabled = enabled;

        if (eventFields.Length != 0)
        {
            component.TryGetProperty("events", out var events);
            foreach (var field in eventFields) field.ApplyEvent(script, events);
        }

        component.TryGetProperty("values", out var values);
        for (int i = 0; i < fields.Length; i++)
        {
            var field = fields[i];
            try
            {
                object? value = Missing;
                if (values.ValueKind == JsonValueKind.Object && field.TryRead(values, out var json))
                {
                    // A remoção da primeira instância não deve redirecionar uma referência
                    // existente para uma segunda instância do mesmo tipo no mesmo objeto.
                    if (previous[i] is Component bound && !bound.OwnerRemoved &&
                        json.ValueKind == JsonValueKind.String && json.ValueEquals(bound.gameObject.id)) continue;
                    value = field.Parse(json);
                }
                // Uma sincronização causada por outro objeto não deve desfazer mudanças feitas em Update.
                if (Equals(value, previous[i])) continue;
                field.Write(script, ReferenceEquals(value, Missing) ? defaults[i] : value);
                previous[i] = value;
            }
            catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException or InvalidOperationException)
            {
                Host.Send("warn", script.gameObject.id,
                    $"{script.GetType().Name}.{field.Name} · Valor de inspetor inválido. O valor anterior foi mantido.");
            }
        }
    }
}
