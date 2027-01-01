// SPDX-License-Identifier: MIT
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Somnium;

public abstract partial class SomniumBehaviour
{
    public void Invoke(string methodName, float time) => Schedule(methodName, time, 0);
    public void InvokeRepeating(string methodName, float time, float repeatRate)
    {
        if (!float.IsFinite(repeatRate) || repeatRate <= 0)
            throw new ArgumentOutOfRangeException(nameof(repeatRate), "Use um intervalo positivo e finito.");
        Schedule(methodName, time, repeatRate);
    }
    private void Schedule(string methodName, float time, float period)
    {
        ArgumentException.ThrowIfNullOrEmpty(methodName);
        (Instance ?? throw new InvalidOperationException("Agende chamadas a partir de Awake."))
            .Schedule(methodName, time, period);
    }
    public bool IsInvoking() => Instance?.IsScheduled(null) == true;
    public bool IsInvoking(string methodName) =>
        Instance?.IsScheduled(methodName ?? throw new ArgumentNullException(nameof(methodName))) == true;
    public void CancelInvoke() => Instance?.CancelTimers(null);
    public void CancelInvoke(string methodName) =>
        Instance?.CancelTimers(methodName ?? throw new ArgumentNullException(nameof(methodName)));

}

internal static partial class Runtime
{
    private static readonly Dictionary<Object, double> DestroyQueue = [];

    // O intervalo veio de um float. Evita esperar outro passo por causa de 0.1f > 0.1d.
    internal static double Deadline(float seconds)
    {
        if (!float.IsFinite(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
        return Time.timeAsDouble + MathF.Max(seconds, 0) - Math.Clamp(seconds * 1e-7, 0, 1e-5);
    }

    internal static void DestroyLater(Object target, float delay)
    {
        double at = Deadline(delay);
        if (!DestroyQueue.TryGetValue(target, out double current) || at < current) DestroyQueue[target] = at;
    }

    private static void DestroyDueObjects()
    {
        if (DestroyQueue.Count == 0) return;
        List<Object>? ready = null;
        foreach (var (target, at) in DestroyQueue)
            if (at <= Time.timeAsDouble) (ready ??= []).Add(target);
        if (ready == null) return;
        // OnDisable pode agendar outro objeto durante Destroy.
        foreach (var target in ready)
        {
            DestroyQueue.Remove(target);
            try { Object.Destroy(target); }
            catch (Exception ex) { Report(target is GameObject obj ? obj.id : ((Component)target).gameObject.id, "Destroy", ex); }
        }
    }
}

internal sealed partial class ScriptType
{
    private Dictionary<string, MethodInfo>? timedMethods;

    internal Action BindTimedMethod(SomniumBehaviour receiver, string name)
    {
        if (timedMethods?.TryGetValue(name, out var cached) == true) return cached.CreateDelegate<Action>(receiver);
        for (var type = Type; type != null && type != typeof(SomniumBehaviour); type = type.BaseType)
            foreach (var method in type.GetMethods(Declared))
            {
                if (method.Name != name || method.IsGenericMethod || method.ReturnType != typeof(void) ||
                    method.GetParameters().Length != 0 || method.IsSpecialName || method.IsDefined(typeof(AsyncStateMachineAttribute)))
                    continue;
                (timedMethods ??= [])[name] = method;
                return method.CreateDelegate<Action>(receiver);
            }
        throw new MissingMethodException($"Declare void {name}() na classe {Type.Name} para usar Invoke.");
    }
}

internal sealed partial class ScriptInstance
{
    private sealed class ScheduledCall(string name, Action callback, double at, float period)
    {
        internal readonly string Name = name;
        internal readonly Action Callback = callback;
        internal readonly float Period = period;
        internal readonly ulong FirstStep = Runtime.Step + 1;
        internal readonly double Origin = Time.timeAsDouble;
        internal double At = at;
        internal bool Cancelled;
    }

    private List<ScheduledCall>? timers;
    private bool dispatching;

    internal void Schedule(string name, float time, float period)
    {
        if (!Present || disposed || failed || Script.gameObject.Suppressed)
            throw new InvalidOperationException("O objeto da chamada está inativo.");
        if (timers?.Count >= 4096) throw new InvalidOperationException("Limite de chamadas agendadas atingido.");
        if (!float.IsFinite(time)) throw new ArgumentOutOfRangeException(nameof(time));
        double at = Time.timeAsDouble + MathF.Max(0, time);
        var method = Info.BindTimedMethod(Script, name);
        (timers ??= []).Add(new ScheduledCall(name, method, at, period));
        Runtime.TimerCount++;
    }
    internal bool IsScheduled(string? name)
    {
        if (timers != null)
            foreach (var timer in timers)
                if (!timer.Cancelled && (name == null || timer.Name == name)) return true;
        return false;
    }
    internal void CancelTimers(string? name)
    {
        if (timers == null) return;
        foreach (var timer in timers)
            if (name == null || timer.Name == name) timer.Cancelled = true;
        if (!dispatching) RemoveCancelled();
    }
    private void RemoveCancelled()
    {
        Runtime.TimerCount -= timers!.RemoveAll(static timer => timer.Cancelled);
        if (timers.Count == 0) timers = null;
    }
    private void StopActivities()
    {
        CancelTimers(null);
        StopAll();
    }
    internal void DispatchTimers()
    {
        if (timers == null) return;
        dispatching = true;
        string previous = Runtime.CurrentId;
        Runtime.CurrentId = Script.gameObject.id;
        try
        {
            double now = Time.timeAsDouble;
            for (int i = 0, end = timers.Count; i < end; i++)
            {
                var timer = timers[i];
                // Compensa também os pequenos erros acumulados em intervalos como 0.1f.
                double nowWithTolerance = now + Math.Min(1e-5, (now - timer.Origin) * 1e-7);
                if (timer.Cancelled || Runtime.Step < timer.FirstStep || nowWithTolerance < timer.At) continue;
                if (timer.Period <= 0) timer.Cancelled = true;
                else
                {
                    // Mantém o ritmo original e pula atrasos sem uma rajada de chamadas no mesmo passo.
                    double missed = Math.Floor((nowWithTolerance - timer.At) / timer.Period);
                    timer.At += (missed + 1) * timer.Period;
                }
                try { timer.Callback(); }
                catch (Exception ex)
                {
                    timer.Cancelled = true;
                    Runtime.Report(Script.gameObject.id, Info.Type.Name + "." + timer.Name, ex);
                }
            }
        }
        finally
        {
            Runtime.CurrentId = previous;
            dispatching = false;
            RemoveCancelled();
        }
    }
}
