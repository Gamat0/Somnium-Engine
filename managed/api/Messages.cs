// SPDX-License-Identifier: MIT
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Somnium;

public enum SendMessageOptions { RequireReceiver, DontRequireReceiver }

public abstract partial class Component
{
    public void SendMessage(string methodName) =>
        gameObject.SendMessage(methodName, null, SendMessageOptions.RequireReceiver);
    public void SendMessage(string methodName, SendMessageOptions options) =>
        gameObject.SendMessage(methodName, null, options);
    public void SendMessage(string methodName, object? value) =>
        gameObject.SendMessage(methodName, value, SendMessageOptions.RequireReceiver);
    public void SendMessage(string methodName, object? value, SendMessageOptions options) =>
        gameObject.SendMessage(methodName, value, options);

    public void SendMessageUpwards(string methodName) =>
        gameObject.SendMessageUpwards(methodName, null, SendMessageOptions.RequireReceiver);
    public void SendMessageUpwards(string methodName, SendMessageOptions options) =>
        gameObject.SendMessageUpwards(methodName, null, options);
    public void SendMessageUpwards(string methodName, object? value) =>
        gameObject.SendMessageUpwards(methodName, value, SendMessageOptions.RequireReceiver);
    public void SendMessageUpwards(string methodName, object? value, SendMessageOptions options) =>
        gameObject.SendMessageUpwards(methodName, value, options);

    public void BroadcastMessage(string methodName) =>
        gameObject.BroadcastMessage(methodName, null, SendMessageOptions.RequireReceiver);
    public void BroadcastMessage(string methodName, SendMessageOptions options) =>
        gameObject.BroadcastMessage(methodName, null, options);
    public void BroadcastMessage(string methodName, object? parameter) =>
        gameObject.BroadcastMessage(methodName, parameter, SendMessageOptions.RequireReceiver);
    public void BroadcastMessage(string methodName, object? parameter, SendMessageOptions options) =>
        gameObject.BroadcastMessage(methodName, parameter, options);
}

public sealed partial class GameObject
{
    public void SendMessage(string methodName) =>
        SendMessage(methodName, null, SendMessageOptions.RequireReceiver);
    public void SendMessage(string methodName, SendMessageOptions options) =>
        SendMessage(methodName, null, options);
    public void SendMessage(string methodName, object? value) =>
        SendMessage(methodName, value, SendMessageOptions.RequireReceiver);
    public void SendMessage(string methodName, object? value, SendMessageOptions options) =>
        Dispatch(nameof(SendMessage), methodName, value, options);

    public void SendMessageUpwards(string methodName) =>
        SendMessageUpwards(methodName, null, SendMessageOptions.RequireReceiver);
    public void SendMessageUpwards(string methodName, SendMessageOptions options) =>
        SendMessageUpwards(methodName, null, options);
    public void SendMessageUpwards(string methodName, object? value) =>
        SendMessageUpwards(methodName, value, SendMessageOptions.RequireReceiver);
    public void SendMessageUpwards(string methodName, object? value, SendMessageOptions options) =>
        Dispatch(nameof(SendMessageUpwards), methodName, value, options);

    public void BroadcastMessage(string methodName) =>
        BroadcastMessage(methodName, null, SendMessageOptions.RequireReceiver);
    public void BroadcastMessage(string methodName, SendMessageOptions options) =>
        BroadcastMessage(methodName, null, options);
    public void BroadcastMessage(string methodName, object? parameter) =>
        BroadcastMessage(methodName, parameter, SendMessageOptions.RequireReceiver);
    public void BroadcastMessage(string methodName, object? parameter, SendMessageOptions options) =>
        Dispatch(nameof(BroadcastMessage), methodName, parameter, options);

    [ThreadStatic] private static int messageDepth;

    private void Dispatch(string operation, string methodName, object? value, SendMessageOptions options)
    {
        ArgumentException.ThrowIfNullOrEmpty(methodName);
        if (messageDepth >= 32)
            throw new InvalidOperationException($"Limite de mensagens aninhadas atingido em {methodName}.");

        // Fixe os destinatários antes de executar código que possa mover, adicionar ou remover scripts.
        var receivers = operation == nameof(SendMessage)
            ? Scripts.ToArray()
            : Hierarchy(operation == nameof(SendMessageUpwards), true).SelectMany(o => o.Scripts).ToArray();
        var previous = Runtime.CurrentId;
        ++messageDepth;
        try
        {
            bool found = false;
            foreach (var receiver in receivers)
            {
                var target = receiver.Script.gameObject;
                if (!receiver.CanReceive || target.Removed || target.Suppressed || target.PendingDestroy ||
                    !receiver.Info.TryMessage(methodName, out var method) || !target.activeInHierarchy) continue;

                found = true;
                Runtime.CurrentId = target.id;
                try { method.Invoke(receiver.Script, value); }
                catch (Exception ex) { Runtime.Report(target.id, receiver.Info.Type.Name + "." + methodName, ex); }
            }
            if (!found && options == SendMessageOptions.RequireReceiver)
                Host.Send("error", id, $"{operation} · Nenhum componente recebeu {methodName}.");
        }
        finally
        {
            --messageDepth;
            Runtime.CurrentId = previous;
        }
    }
}

internal sealed partial class ScriptInstance
{
    // enabled controla o ciclo de atualização. Mensagens explícitas também chegam a scripts desabilitados.
    internal bool CanReceive => Present && !disposed && !failed;
}

internal sealed partial class ScriptType
{
    private Dictionary<string, MessageMethod>? messageMethods;

    internal bool TryMessage(string name, out MessageMethod method)
    {
        if (messageMethods == null)
        {
            messageMethods = new(StringComparer.Ordinal);
            // O índice pertence à classe carregada. Mensagens sem receptor não aumentam o cache.
            for (var type = Type; type != null && type != typeof(SomniumBehaviour); type = type.BaseType)
                foreach (var candidate in type.GetMethods(Declared))
                {
                    if (candidate.IsSpecialName || candidate.IsGenericMethod || candidate.IsAbstract ||
                        candidate.IsDefined(typeof(AsyncStateMachineAttribute))) continue;
                    var args = candidate.GetParameters();
                    if (args.Length > 1) continue;
                    var parameter = args.Length == 0 ? null : args[0].ParameterType;
                    if (parameter != null && (parameter.IsByRef || parameter.IsByRefLike || parameter.IsPointer)) continue;
                    messageMethods.TryAdd(candidate.Name, new(candidate, parameter));
                }
        }
        return messageMethods.TryGetValue(name, out method);
    }

    internal readonly record struct MessageMethod(MethodInfo Method, Type? Parameter)
    {
        internal void Invoke(SomniumBehaviour script, object? value)
        {
            if (Parameter == null)
            {
                Method.Invoke(script, null);
                return;
            }
            if (value == null) throw new TargetParameterCountException("O método exige um argumento.");
            if (!Parameter.IsInstanceOfType(value))
            {
                // A Unity aceita, por exemplo, um literal double para um parâmetro float.
                // Não transforme texto, bool ou enumeração em números.
                value = (value, Parameter) switch
                {
                    (double d, var t) when t == typeof(float) => (float)d,
                    (double d, var t) when t == typeof(int) => (int)d,
                    (float f, var t) when t == typeof(int) => (int)f,
                    _ => value
                };
            }
            Method.Invoke(script, [value]);
        }
    }
}
