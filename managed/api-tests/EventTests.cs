// SPDX-License-Identifier: MIT
using Somnium.Events;

namespace Somnium.ApiTests;

internal static partial class Program
{
    private sealed class ScoreEvent : UnityEvent<int>;

    private static void EventTests()
    {
        static void Reject<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { checks++; return; }
            throw new Exception($"Esperava {typeof(T).Name} ao testar eventos.");
        }

        var score = new ScoreEvent();
        UnityEventBase shared = score;
        var values = new List<int>();
        score.Invoke(0);
        score.AddListener(values.Add);
        score.AddListener(values.Add);
        score.AddListener(n => values.Add(10 * n));
        score.Invoke(2);
        score.RemoveListener(values.Add);
        score.Invoke(3);
        Equal(string.Join(',', values), "2,2,20,30");
        score.RemoveListener(values.Add);
        Equal(shared.GetPersistentEventCount(), 0);
        Reject<ArgumentOutOfRangeException>(() => shared.GetPersistentTarget(0));
        Reject<ArgumentOutOfRangeException>(() => shared.GetPersistentMethodName(-1));
        Reject<ArgumentOutOfRangeException>(() => shared.GetPersistentListenerState(0));
        Reject<ArgumentOutOfRangeException>(() => shared.SetPersistentListenerState(0, UnityEventCallState.Off));
        Reject<ArgumentNullException>(() => score.AddListener(null!));
        Reject<ArgumentNullException>(() => score.RemoveListener(null!));
        shared.RemoveAllListeners();
        score.Invoke(4);
        Equal(values.Count, 4);

        var signal = new UnityEvent();
        string order = "";
        UnityAction last = () => order += "B";
        void First()
        {
            order += "A";
            signal.RemoveListener(First);
            signal.RemoveListener(last);
            signal.AddListener(() => order += "C");
            signal.Invoke();
        }
        signal.AddListener(First);
        signal.AddListener(last);
        signal.Invoke();
        signal.Invoke();
        Equal(order, "ACBC");
        signal.RemoveAllListeners();
        signal.AddListener(signal.RemoveAllListeners);
        signal.AddListener(last);
        signal.Invoke();
        signal.Invoke();
        Equal(order, "ACBCB");
        static void Broken() => throw new FormatException();
        signal.AddListener(Broken);
        signal.AddListener(last);
        Reject<FormatException>(signal.Invoke);
        Equal(order, "ACBCB");
        signal.RemoveListener(Broken);
        signal.Invoke();
        Equal(order, "ACBCBB");

        signal.RemoveAllListeners();
        order = "";
        bool nested = false;
        signal.AddListener(() =>
        {
            order += "A";
            if (nested) return;
            nested = true;
            signal.AddListener(() => order += "C");
            signal.Invoke();
        });
        signal.AddListener(last);
        signal.Invoke();
        Equal(order, "AABCBC");
        signal.RemoveAllListeners();
        order = "";
        UnityAction initial = () => order += "A";
        signal.AddListener(initial + last);
        signal.AddListener(last);
        signal.Invoke();
        signal.RemoveListener(last);
        signal.Invoke();
        Equal(order, "ABB");

        var pair = new UnityEvent<string?, int>();
        var triple = new UnityEvent<string?, int, bool>();
        var quad = new UnityEvent<string?, int, bool, Vector3>();
        (string?, int, bool, Vector3) result = default;
        UnityAction<string?, int> forward = (s, n) => triple.Invoke(s, n, true);
        pair.AddListener(forward);
        triple.AddListener((s, n, b) => quad.Invoke(s, n, b, Vector3.forward));
        quad.AddListener((s, n, b, v) => result = (s, n, b, v));
        pair.Invoke(null, 15);
        pair.RemoveListener(forward);
        pair.Invoke("ignorado", 22);
        Equal(result, ((string?)null, 15, true, Vector3.forward));

        // Um alvo removido entre dois listeners do mesmo Invoke já não é válido.
        var target = Runtime.Reference("event-test")!;
        var active = new UnityEvent<bool>();
        int received = 0;
        bool remove = false;
        active.AddListener(_ => { if (remove) Runtime.Remove(target.id); });
        UnityAction<bool> group = target.SetActive;
        group += b => received += b ? 1 : -1;
        active.AddListener(group);
        int calls = Calls.Count;
        active.Invoke(true);
        Equal(Calls.Skip(calls).Any(c => c.op == "enable" && c.id == target.id), true);
        remove = true;
        active.Invoke(true);
        Equal(target == null, true);
        active.RemoveListener(group);
        active.Invoke(false);
        Equal(received, 2);

        Equal(UnityEventBase.GetValidMethodInfo(score, "Invoke", [typeof(int)])?.DeclaringType, typeof(UnityEvent<int>));
        Equal(UnityEventBase.GetValidMethodInfo(typeof(Program), nameof(Log), [typeof(string[])])?.IsStatic, true);
        Equal(UnityEventBase.GetValidMethodInfo(typeof(UnityEvent<float>), "Invoke", [typeof(int)])?.Name, "Invoke");
        Equal(UnityEventBase.GetValidMethodInfo(typeof(UnityEvent<int>), "Invoke", [typeof(float)]), null);
        Equal(UnityEventBase.GetValidMethodInfo(typeof(UnityEvent<object>), "Invoke", [typeof(string)]) != null, true);
        Equal(UnityEventBase.GetValidMethodInfo(typeof(UnityEvent<object>), "Invoke", [typeof(int)]), null);
        Equal(UnityEventBase.GetValidMethodInfo(score, "Ausente", Type.EmptyTypes), null);
    }
}
