// SPDX-License-Identifier: MIT
using System.Reflection;

namespace Somnium.Events;

public delegate void UnityAction();
public delegate void UnityAction<T0>(T0 arg0);
public delegate void UnityAction<T0, T1>(T0 arg0, T1 arg1);
public delegate void UnityAction<T0, T1, T2>(T0 arg0, T1 arg1, T2 arg2);
public delegate void UnityAction<T0, T1, T2, T3>(T0 arg0, T1 arg1, T2 arg2, T3 arg3);

public enum UnityEventCallState { Off, EditorAndRuntime, RuntimeOnly }

[Serializable]
public abstract partial class UnityEventBase
{
    [NonSerialized] private List<Delegate>? listeners;
    [NonSerialized] private List<Listener>? active;
    [NonSerialized] private int prepared;
    [ThreadStatic] private static int persistentDepth;
    private protected readonly record struct Listener(Delegate Callback, Object? Target);

    private protected void Register(Delegate call)
    {
        ArgumentNullException.ThrowIfNull(call);
        // Inscrições repetidas são chamadas em ordem e removidas em conjunto.
        (listeners ??= []).Add(call);
    }

    private protected void Unregister(Delegate call)
    {
        ArgumentNullException.ThrowIfNull(call);
        listeners?.RemoveAll(entry => entry.Target == call.Target && entry.Method == call.Method);
        Invalidate();
    }

    public void RemoveAllListeners()
    {
        listeners = null;
        Invalidate();
    }

    // Uma remoção preserva a lista que um Invoke externo ainda está percorrendo.
    // Adições entram na lista no próximo Invoke, inclusive se ele for aninhado.
    private void Invalidate()
    {
        active = null;
        prepared = 0;
    }

    private protected ListenerEnumerator<T> Listeners<T>() where T : Delegate
    {
        if (listeners is not { Count: > 0 } && persistent.Length == 0) return default;
        if (active == null)
        {
            active = new(persistent.Length + (listeners?.Count ?? 0));
            foreach (var item in persistent)
                if (item.State != UnityEventCallState.Off && item.Callback != null)
                    active.Add(new(item.Callback, item.Target));
        }
        if (listeners != null)
            while (prepared < listeners.Count)
                foreach (var callback in Delegate.EnumerateInvocationList(listeners[prepared++]))
                    active.Add(new(callback, null));
        return new(active);
    }

    // A enumeração por índice permite Invoke recursivo sem copiar listas em cada
    // quadro. Verifique cada alvo no instante da chamada, mesmo em multicast.
    private protected struct ListenerEnumerator<T>(List<Listener> callbacks) : IDisposable where T : Delegate
    {
        private int next;
        private string? previous;
        public readonly ListenerEnumerator<T> GetEnumerator() => this;
        public readonly T Current => (T)callbacks[next - 1].Callback;
        public bool MoveNext()
        {
            RestoreCaller();
            while (callbacks != null && next < callbacks.Count)
            {
                var (callback, target) = callbacks[next++];
                if (target is null)
                {
                    if (callback.Target is not Object { Dead: true }) return true;
                    continue;
                }
                if (target.Dead || target is SomniumBehaviour { Instance.CanReceive: false }) continue;
                var owner = target as GameObject ?? ((Component)target).gameObject;
                if (owner.PendingDestroy) continue;
                if (persistentDepth >= 32)
                    throw new InvalidOperationException("Limite de eventos persistentes aninhados atingido.");
                ++persistentDepth;
                previous = Runtime.CurrentId;
                Runtime.CurrentId = owner.id;
                return true;
            }
            return false;
        }

        private void RestoreCaller()
        {
            if (previous == null) return;
            Runtime.CurrentId = previous;
            previous = null;
            --persistentDepth;
        }

        public void Dispose() => RestoreCaller();
    }

    public static MethodInfo? GetValidMethodInfo(object obj, string functionName, Type[] argumentTypes)
    {
        ArgumentNullException.ThrowIfNull(obj);
        return GetValidMethodInfo(obj.GetType(), functionName, argumentTypes);
    }

    public static MethodInfo? GetValidMethodInfo(Type objectType, string functionName, Type[] argumentTypes)
    {
        ArgumentNullException.ThrowIfNull(objectType);
        ArgumentNullException.ThrowIfNull(functionName);
        ArgumentNullException.ThrowIfNull(argumentTypes);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        for (var type = objectType; type != null && type != typeof(object); type = type.BaseType)
        {
            var method = type.GetMethod(functionName, 0, flags, null, argumentTypes, null);
            if (method == null) continue;
            // Aceitar a promoção numérica do binder, sem converter primitivos em object.
            var parameters = method.GetParameters();
            int i = 0;
            while (i < parameters.Length && parameters[i].ParameterType.IsPrimitive == argumentTypes[i].IsPrimitive)
                ++i;
            if (i == parameters.Length) return method;
        }
        return null;
    }
}

[Serializable]
public class UnityEvent : UnityEventBase
{
    public void AddListener(UnityAction call) => Register(call);
    public void RemoveListener(UnityAction call) => Unregister(call);
    public void Invoke()
    {
        foreach (var call in Listeners<UnityAction>()) call();
    }
}

[Serializable]
public class UnityEvent<T0> : UnityEventBase
{
    internal override Type CallbackType => typeof(UnityAction<T0>);
    internal override Delegate IgnoreArguments(UnityAction callback) => (UnityAction<T0>)(_ => callback());
    public void AddListener(UnityAction<T0> call) => Register(call);
    public void RemoveListener(UnityAction<T0> call) => Unregister(call);
    public void Invoke(T0 arg0)
    {
        foreach (var call in Listeners<UnityAction<T0>>()) call(arg0);
    }
}

[Serializable]
public class UnityEvent<T0, T1> : UnityEventBase
{
    internal override Type CallbackType => typeof(UnityAction<T0, T1>);
    internal override Delegate IgnoreArguments(UnityAction callback) => (UnityAction<T0, T1>)((_, _) => callback());
    public void AddListener(UnityAction<T0, T1> call) => Register(call);
    public void RemoveListener(UnityAction<T0, T1> call) => Unregister(call);
    public void Invoke(T0 arg0, T1 arg1)
    {
        foreach (var call in Listeners<UnityAction<T0, T1>>()) call(arg0, arg1);
    }
}

[Serializable]
public class UnityEvent<T0, T1, T2> : UnityEventBase
{
    internal override Type CallbackType => typeof(UnityAction<T0, T1, T2>);
    internal override Delegate IgnoreArguments(UnityAction callback) => (UnityAction<T0, T1, T2>)((_, _, _) => callback());
    public void AddListener(UnityAction<T0, T1, T2> call) => Register(call);
    public void RemoveListener(UnityAction<T0, T1, T2> call) => Unregister(call);
    public void Invoke(T0 arg0, T1 arg1, T2 arg2)
    {
        foreach (var call in Listeners<UnityAction<T0, T1, T2>>()) call(arg0, arg1, arg2);
    }
}

[Serializable]
public class UnityEvent<T0, T1, T2, T3> : UnityEventBase
{
    internal override Type CallbackType => typeof(UnityAction<T0, T1, T2, T3>);
    internal override Delegate IgnoreArguments(UnityAction callback) => (UnityAction<T0, T1, T2, T3>)((_, _, _, _) => callback());
    public void AddListener(UnityAction<T0, T1, T2, T3> call) => Register(call);
    public void RemoveListener(UnityAction<T0, T1, T2, T3> call) => Unregister(call);
    public void Invoke(T0 arg0, T1 arg1, T2 arg2, T3 arg3)
    {
        foreach (var call in Listeners<UnityAction<T0, T1, T2, T3>>()) call(arg0, arg1, arg2, arg3);
    }
}
