// SPDX-License-Identifier: MIT
using System.Reflection;
using System.Text.Json;

namespace Somnium.Events;

public abstract partial class UnityEventBase
{
    internal virtual Type CallbackType => typeof(UnityAction);
    internal virtual Delegate IgnoreArguments(UnityAction callback) => callback;

    // O valor gravado na cena fica separado do estado alterado pelo script.
    // Assim, sincronizar um objeto sem relação com este não reativa um vínculo.
    private readonly record struct Definition(string Target, string Component, string Method,
        string Mode, object? Value, UnityEventCallState State);

    private sealed class Binding(Definition data, Object? target, GameObject? argument,
        Delegate? callback, UnityEventCallState state)
    {
        internal readonly Definition Data = data;
        internal readonly Object? Target = target;
        internal readonly GameObject? Argument = argument;
        internal readonly Delegate? Callback = callback;
        internal UnityEventCallState State = state;
    }

    [NonSerialized] private Binding[] persistent = [];

    public int GetPersistentEventCount() => persistent.Length;
    private Binding At(int index) => (uint)index < (uint)persistent.Length
        ? persistent[index] : throw new ArgumentOutOfRangeException(nameof(index));
    public Object? GetPersistentTarget(int index) => At(index).Target is { Dead: false } target ? target : null;
    public string GetPersistentMethodName(int index) => At(index).Data.Method;
    public UnityEventCallState GetPersistentListenerState(int index) => At(index).State;
    public void SetPersistentListenerState(int index, UnityEventCallState state)
    {
        var binding = At(index);
        if (!Enum.IsDefined(state)) throw new ArgumentOutOfRangeException(nameof(state));
        if (state == binding.State) return;
        binding.State = state;
        Invalidate();
    }

    internal void BindPersistent(JsonElement rows)
    {
        int count = rows.ValueKind == JsonValueKind.Array ? rows.GetArrayLength() : 0;
        if (count == 0)
        {
            if (persistent.Length == 0) return;
            persistent = [];
            Invalidate();
            return;
        }

        var next = persistent.Length == count ? persistent : new Binding[count];
        bool changed = next != persistent;
        int i = 0;
        foreach (var row in rows.EnumerateArray())
        {
            var config = Parse(row);
            var target = Resolve(config);
            var argument = config.Mode == "GameObject" && config.Value is string id ? Existing(id) : null;
            var old = i < persistent.Length ? persistent[i] : null;
            if (old != null && old.Data == config && ReferenceEquals(old.Target, target) &&
                ReferenceEquals(old.Argument, argument))
                next[i] = old;
            else
            {
                var state = old != null && old.Data == config ? old.State : config.State;
                var callback = target == null ? null : Bind(config, target, argument);
                next[i] = new(config, target, argument, callback, state);
                changed = true;
            }
            ++i;
        }
        if (!changed) return;
        persistent = next;
        Invalidate();
    }

    private static Definition Parse(JsonElement row)
    {
        if (row.ValueKind != JsonValueKind.Object) return new("", "", "", "", null, UnityEventCallState.Off);
        string Text(string key, string missing = "") =>
            !row.TryGetProperty(key, out var node) ? missing :
            node.ValueKind == JsonValueKind.String ? node.GetString()! : "";
        var mode = Text("mode", "dynamic");
        var state = Text("state", "RuntimeOnly") switch
        {
            "EditorAndRuntime" => UnityEventCallState.EditorAndRuntime,
            "RuntimeOnly" => UnityEventCallState.RuntimeOnly,
            _ => UnityEventCallState.Off
        };
        row.TryGetProperty("argument", out var arg);
        object? value = null;
        bool missing = arg.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null;
        switch (mode)
        {
            case "dynamic": case "void": break;
            case "int" when missing: value = 0; break;
            case "int" when arg.ValueKind == JsonValueKind.Number && arg.TryGetInt32(out var n): value = n; break;
            case "float" when missing: value = 0f; break;
            case "float" when arg.ValueKind == JsonValueKind.Number && arg.TryGetSingle(out var f) && float.IsFinite(f):
                value = f;
                break;
            case "bool" when missing: value = false; break;
            case "bool" when arg.ValueKind is JsonValueKind.True or JsonValueKind.False: value = arg.GetBoolean(); break;
            case "string" or "GameObject" when missing || arg.ValueKind == JsonValueKind.String:
                value = missing ? "" : arg.GetString();
                break;
            default: mode = ""; break;
        }
        return new(Text("target"), Text("component"), Text("method"), mode, value, state);
    }

    // A busca por nome poderia redirecionar um vínculo quebrado para outro objeto.
    // "exists" usa o ID exato e inclui objetos inativos ou sem scripts.
    private static GameObject? Existing(string id) =>
        id.Length > 0 && Host.Flag(Host.Send("exists", id)) ? Runtime.Reference(id) : null;

    private static Object? Resolve(Definition config)
    {
        if (config.Component.Length == 0) return null;
        if (config.Component[0] != '$') return Runtime.EventTarget(config.Target, config.Component);
        var type = EventTargets.NativeType(config.Component);
        if (type == null || Existing(config.Target) is not { } owner) return null;
        return type == typeof(GameObject) ? owner : owner.GetComponent(type);
    }

    // A reflexão e a captura de valores constantes só ocorrem ao trocar o vínculo.
    // Invoke usa os mesmos delegados tipados dos ouvintes registrados por código.
    private Delegate? Bind(Definition config, Object target, GameObject? argument)
    {
        if (config.Method.Length == 0 || config.Mode.Length == 0) return null;
        Type[] parameters = config.Mode switch
        {
            "dynamic" => CallbackType.GetGenericArguments(),
            "void" => Type.EmptyTypes,
            "GameObject" => [typeof(GameObject)],
            _ => [config.Value!.GetType()]
        };
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.ExactBinding;
        try
        {
            var type = target.GetType();
            if (target is not SomniumBehaviour && !EventTargets.Allows(type, config.Method, parameters)) return null;
            var method = type.GetMethod(config.Method, 0, flags, null, parameters, null);
            if (method == null || target is SomniumBehaviour && !EventTargets.Allows(method)) return null;
            if (config.Mode == "dynamic") return method.CreateDelegate(CallbackType, target);

            UnityAction With<T>(T value)
            {
                var action = method.CreateDelegate<UnityAction<T>>(target);
                return () => action(value);
            }
            UnityAction WithObject()
            {
                var action = method.CreateDelegate<UnityAction<GameObject?>>(target);
                return () => action(argument is { Dead: false, PendingDestroy: false } ? argument : null);
            }
            return IgnoreArguments(config.Mode switch
            {
                "void" => method.CreateDelegate<UnityAction>(target),
                "GameObject" => WithObject(),
                "int" => With((int)config.Value!),
                "float" => With((float)config.Value!),
                "bool" => With((bool)config.Value!),
                _ => With((string)config.Value!)
            });
        }
        catch (Exception ex) when (ex is AmbiguousMatchException or ArgumentException or MemberAccessException)
        {
            // Conserve o índice e o nome se a assinatura mudou desde a edição.
            return null;
        }
    }
}
