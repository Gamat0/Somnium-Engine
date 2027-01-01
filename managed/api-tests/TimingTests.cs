// SPDX-License-Identifier: MIT
namespace Somnium.ApiTests;

public abstract class TimedBase : SomniumBehaviour
{
    private void Inherited() => Debug.Log("inherited");
}

public sealed class Timed : TimedBase
{
    private int count;
    private void Once() => Debug.Log("once " + IsInvoking(nameof(Once)));
    private void Mark() => Debug.Log(Time.frameCount);
    private void Broken() => throw new InvalidOperationException("timer");
    private void Unexpected() => Debug.Log("unexpected");
    private void Repeat()
    {
        Debug.Log("pulse " + ++count);
        if (count == 2)
        {
            CancelInvoke(nameof(Repeat));
            Invoke(nameof(Once), 0);
        }
    }
    private void StopNow()
    {
        Debug.Log("stop");
        CancelInvoke();
    }
    private void BadSignature(int x) => Debug.Log(x);
}

internal static partial class Program
{
    private static void TimingLifecycle()
    {
        static void Step(int frame)
        {
            Runtime.Tick(.1, frame / 10d, frame);
            Runtime.Late();
            Equal(Runtime.CurrentId, "");
        }

        Runtime.Reset();
        Calls.Clear();
        Sync(Entity("A", Script("Timed")), Entity("B", Script("Timed")));
        var a = GameObject.Find("A")!.GetComponent<SomniumBehaviour>()!;
        var b = GameObject.Find("B")!.GetComponent<SomniumBehaviour>()!;
        a.Invoke("Once", .1f);
        a.InvokeRepeating("Repeat", .1f, .2f);
        a.Invoke("Unexpected", 0);
        a.CancelInvoke("Unexpected");
        b.Invoke("Inherited", .2f);
        b.InvokeRepeating("Broken", .1f, 1);
        b.Invoke("Once", .2f);
        b.StopAllCoroutines();
        Equal(a.IsInvoking() && b.IsInvoking("Inherited") && !a.IsInvoking("Unexpected"), true);
        Equal(Runtime.TimerCount, 5);
        Step(1);
        Log("A once False", "A pulse 1", "B Timed.Broken · InvalidOperationException — timer");
        Equal(b.IsInvoking("Broken"), false);
        Step(2);
        Log("B inherited", "B once False");
        Step(3);
        Log("A pulse 2");
        Equal(!a.IsInvoking("Repeat") && a.IsInvoking("Once"), true);
        Step(4);
        Log("A once False");
        Equal(a.IsInvoking(), false);
        b.Invoke("StopNow", 0);
        b.Invoke("Unexpected", 0);
        Step(5);
        Log("B stop");
        Equal(b.IsInvoking(), false);
        Equal(Runtime.TimerCount, 0);
        bool invalid = false;
        try { a.Invoke("BadSignature", .1f); } catch (MissingMethodException) { invalid = true; }
        Equal(invalid, true);
        invalid = false;
        try { a.InvokeRepeating("Once", 0, 0); } catch (ArgumentOutOfRangeException) { invalid = true; }
        Equal(invalid, true);
        a.Invoke("Unexpected", 1);
        a.gameObject.SetActive(false);
        a.gameObject.SetActive(true);
        Equal(a.IsInvoking(), false);
        SomniumBehaviour.Destroy(a.gameObject, .5f);
        SomniumBehaviour.Destroy(a.gameObject, .2f);
        SomniumBehaviour.Destroy(a.gameObject, .7f);
        Step(6);
        Equal(a.isActiveAndEnabled, true);
        Step(7);
        Equal(a.isActiveAndEnabled, false);
        Equal(Calls.Count(c => c.op == "destroy" && c.id == "A"), 1);
        SomniumBehaviour.Destroy(b.gameObject, .1f);
        Runtime.Remove("B");
        Step(8);
        Log();
        Runtime.Reset();
        Sync(Entity("A", Script("Timed")));
        var reset = GameObject.Find("A")!.GetComponent<SomniumBehaviour>()!;
        SomniumBehaviour.Destroy(reset.gameObject, .1f);
        reset.Invoke("Unexpected", 0);
        Runtime.Reset();
        Sync(Entity("A", Script("Timed")));
        Step(1);
        Log();
        Equal(GameObject.Find("A")!.GetComponent<SomniumBehaviour>()!.isActiveAndEnabled, true);
        Runtime.Reset();
        Sync(Entity("B", Script("Timed")));
        var clock = GameObject.Find("B")!.GetComponent<SomniumBehaviour>()!;
        clock.InvokeRepeating("Mark", .1f, .1f);
        for (int i = 1; i <= 120; i++) Runtime.Tick(1d / 60, i / 60d, i);
        Log(Enumerable.Range(1, 20).Select(i => "B " + (6 * i)).ToArray());
        Runtime.Reset();
    }
}
