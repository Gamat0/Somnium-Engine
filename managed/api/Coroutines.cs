// SPDX-License-Identifier: MIT
using System.Collections;

namespace Somnium;

public abstract class YieldInstruction
{
    private protected YieldInstruction() { }
}

public sealed class WaitForSeconds : YieldInstruction
{
    internal readonly float Seconds;
    public WaitForSeconds(float seconds)
    {
        if (!float.IsFinite(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
        Seconds = MathF.Max(seconds, 0);
    }
}
public sealed class WaitForFixedUpdate : YieldInstruction;
public sealed class WaitForEndOfFrame : YieldInstruction;

public abstract class CustomYieldInstruction : IEnumerator
{
    public abstract bool keepWaiting { get; }
    public object? Current => null;
    public bool MoveNext() => keepWaiting;
    public virtual void Reset() { }
}

public sealed class WaitUntil(Func<bool> predicate) : CustomYieldInstruction
{
    private readonly Func<bool> condition = predicate ?? throw new ArgumentNullException(nameof(predicate));
    public override bool keepWaiting => !condition();
}

public sealed class WaitWhile(Func<bool> predicate) : CustomYieldInstruction
{
    private readonly Func<bool> condition = predicate ?? throw new ArgumentNullException(nameof(predicate));
    public override bool keepWaiting => condition();
}

public abstract partial class SomniumBehaviour
{
    public Coroutine StartCoroutine(IEnumerator routine)
    {
        ArgumentNullException.ThrowIfNull(routine);
        return (Instance ?? throw new InvalidOperationException("Inicie a corrotina a partir de Awake.")).Launch(routine);
    }
    public void StopCoroutine(Coroutine routine) => Instance?.Stop(routine);
    public void StopCoroutine(IEnumerator routine) => Instance?.Stop(routine);
    public void StopAllCoroutines() => Instance?.StopAll();
}

internal enum CoroutinePhase { Fixed, Update, End }

/// <summary>Controle de uma execução cooperativa ligada à instância do componente.</summary>
public sealed class Coroutine : YieldInstruction
{
    internal const int MaxDepth = 64;
    internal static int Depth;
    private readonly Stack<IEnumerator> stack = new();
    private object? waiting;
    private CoroutinePhase phase;
    private ulong step;
    private double deadline;
    private bool executing;
    public bool isDone { get; private set; }
    public bool isCancelled { get; private set; }

    internal Coroutine(IEnumerator routine) => stack.Push(routine);

    internal bool Contains(IEnumerator routine)
    {
        foreach (var item in stack)
            if (ReferenceEquals(item, routine)) return true;
        return false;
    }

    internal void Cancel(ScriptInstance owner)
    {
        if (isDone || isCancelled) return;
        isCancelled = true;
        // Se MoveNext ou um predicado se cancelou, o finally de Advance encerra a pilha
        // ao retornar do código do jogo. Nunca chamamos Dispose durante MoveNext.
        if (!executing) Advance(owner);
    }

    internal void Resume(ScriptInstance owner, CoroutinePhase current)
    {
        if (!isDone && !executing && current == phase && Runtime.Step >= step) Advance(owner);
    }

    internal void Advance(ScriptInstance owner)
    {
        string previous = Runtime.CurrentId;
        Runtime.CurrentId = owner.Script.gameObject.id;
        Depth++;
        executing = true;
        try
        {
            if (isCancelled || KeepWaiting()) return;
            waiting = null;
            // Um yield de outro iterador entra nele imediatamente. O iterador pai volta
            // a executar assim que o filho termina, sem adicionar um quadro entre eles.
            for (int count = 0; !isCancelled && stack.TryPeek(out var iterator); count++)
            {
                if (count >= 4096)
                    throw new InvalidOperationException("Excesso de iteradores sem pausa na corrotina.");
                if (!iterator.MoveNext())
                {
                    Pop();
                    continue;
                }
                if (isCancelled) return;
                var item = iterator.Current;
                if (item is IEnumerator nested and not CustomYieldInstruction)
                {
                    if (stack.Count >= MaxDepth || owner.Scheduled(nested))
                        throw new InvalidOperationException("Iterador repetido ou pilha de corrotinas profunda.");
                    stack.Push(nested);
                    continue;
                }
                Schedule(item);
                return;
            }
        }
        catch (Exception ex)
        {
            isCancelled = true;
            Report(owner, ex);
        }
        finally
        {
            if (isCancelled || stack.Count == 0)
            {
                isDone = true;
                waiting = null;
                while (stack.Count != 0)
                {
                    try { Pop(); }
                    catch (Exception ex) { Report(owner, ex); }
                }
            }
            executing = false;
            Depth--;
            Runtime.CurrentId = previous;
        }
    }

    private void Pop() => (stack.Pop() as IDisposable)?.Dispose();
    private static void Report(ScriptInstance owner, Exception error) =>
        Runtime.Report(owner.Script.gameObject.id, owner.Info.Type.Name + ".Coroutine", error);
    private bool KeepWaiting() => waiting switch
    {
        WaitForSeconds => Time.timeAsDouble < deadline,
        CustomYieldInstruction instruction => instruction.keepWaiting,
        Coroutine other => !other.isDone,
        _ => false
    };

    private void Schedule(object? item)
    {
        phase = item switch
        {
            WaitForEndOfFrame => CoroutinePhase.End,
            WaitForFixedUpdate => CoroutinePhase.Fixed,
            _ => CoroutinePhase.Update
        };
        step = Runtime.Step + (phase == CoroutinePhase.End && !Runtime.FrameEnded ? 0UL : 1UL);
        if (item is WaitForSeconds delay) deadline = Runtime.Deadline(delay.Seconds);
        if (item is Coroutine dependency)
        {
            for (var c = dependency; c != null; c = c.waiting as Coroutine)
                if (ReferenceEquals(c, this))
                    throw new InvalidOperationException("Espera circular entre corrotinas.");
        }
        waiting = item is YieldInstruction or CustomYieldInstruction ? item : null;
    }
}

internal sealed partial class ScriptInstance
{
    private List<Coroutine>? jobs;
    private int visiting;
    private bool stopping;

    internal bool Scheduled(IEnumerator routine)
    {
        if (jobs != null)
            foreach (var job in jobs)
                if (!job.isDone && job.Contains(routine)) return true;
        return false;
    }

    internal Coroutine Launch(IEnumerator routine)
    {
        ArgumentNullException.ThrowIfNull(routine);
        if (!Present || disposed || failed || Script.gameObject.Suppressed)
            throw new InvalidOperationException("O objeto da corrotina está inativo.");
        if (Coroutine.Depth >= Coroutine.MaxDepth || jobs?.Count >= 4096 || Scheduled(routine))
            throw new InvalidOperationException("Iterador repetido ou limite de corrotinas atingido.");
        var job = new Coroutine(routine);
        (jobs ??= []).Add(job);
        Runtime.CoroutineCount++;
        visiting++;
        try { job.Advance(this); }
        finally { FinishVisit(); }
        return job;
    }

    internal void Stop(Coroutine routine)
    {
        if (jobs == null || !jobs.Contains(routine)) return;
        visiting++;
        try { routine.Cancel(this); }
        finally { FinishVisit(); }
    }

    internal void Stop(IEnumerator routine)
    {
        if (jobs == null) return;
        foreach (var job in jobs)
            if (job.Contains(routine))
            {
                Stop(job);
                return;
            }
    }

    internal void StopAll()
    {
        if (jobs == null || stopping) return;
        stopping = true;
        visiting++;
        try
        {
            for (int i = 0, end = jobs.Count; i < end; i++) jobs[i].Cancel(this);
        }
        finally
        {
            stopping = false;
            FinishVisit();
        }
    }

    internal void Resume(CoroutinePhase phase)
    {
        if (jobs == null) return;
        visiting++;
        try
        {
            for (int i = 0, end = jobs.Count; i < end; i++) jobs[i].Resume(this, phase);
        }
        finally { FinishVisit(); }
    }

    private void FinishVisit()
    {
        // Permite que um iterador encerre o próximo ou inicie outro sem invalidar a travessia.
        if (--visiting != 0 || jobs == null) return;
        Runtime.CoroutineCount -= jobs.RemoveAll(static routine => routine.isDone);
        if (jobs.Count == 0) jobs = null;
    }
}
