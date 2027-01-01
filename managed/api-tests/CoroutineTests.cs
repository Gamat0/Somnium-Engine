// SPDX-License-Identifier: MIT
using System.Collections;

namespace Somnium.ApiTests;

public sealed class Timeline : SomniumBehaviour
{
    private IEnumerator Start()
    {
        Debug.Log("begin");
        yield return null;
        Debug.Log("next");
        yield return new WaitForSeconds(.2f);
        yield return Nested();
        Debug.Log("return");
        yield return new WaitUntil(() => Time.frameCount >= 6);
        Debug.Log("until");
        yield return new WaitWhile(() => Time.frameCount < 8);
        Debug.Log("while");
        yield return new WaitForEndOfFrame();
        Debug.Log("end");
        yield return new WaitForEndOfFrame();
        Debug.Log("end2");
    }

    private IEnumerator Nested()
    {
        Debug.Log("child");
        yield return new WaitForFixedUpdate();
        Debug.Log("child-fixed");
        yield return new WaitForEndOfFrame();
        Debug.Log("child-end");
    }

    void FixedUpdate() => Debug.Log("fixed");
    void Update() => Debug.Log("update");
    void LateUpdate() => Debug.Log("late");
}

public sealed class Owner : SomniumBehaviour;

internal static partial class Program
{
    private sealed class TwoChecks : CustomYieldInstruction
    {
        private int checks;
        public override bool keepWaiting => ++checks < 2;
    }

    private static void CoroutineLifecycle()
    {
        static void Step(int frame)
        {
            Runtime.Tick(.1, frame / 10d, frame);
            Runtime.Late();
            Equal(Runtime.CurrentId, "");
        }
        Runtime.Reset();
        Sync(Entity("A", Script("Timeline")));
        Step(1);
        Log("A begin", "A fixed", "A update", "A late");
        Step(2);
        Log("A fixed", "A update", "A next", "A late");
        Step(3);
        Log("A fixed", "A update", "A late");
        Step(4);
        Log("A fixed", "A update", "A child", "A late");
        Step(5);
        Log("A fixed", "A child-fixed", "A update", "A late", "A child-end", "A return");
        Step(6);
        Log("A fixed", "A update", "A until", "A late");
        Step(7);
        Log("A fixed", "A update", "A late");
        Step(8);
        Log("A fixed", "A update", "A while", "A late", "A end");
        Step(9);
        Log("A fixed", "A update", "A late", "A end2");
        Runtime.Reset();

        var first = Entity("A", Script("Owner"));
        var second = Entity("B", Script("Owner"));
        Sync(first, second);
        var a = GameObject.Find("A")!.GetComponent<SomniumBehaviour>()!;
        var b = GameObject.Find("B")!.GetComponent<SomniumBehaviour>()!;

        static IEnumerator Long(string label)
        {
            try
            {
                Debug.Log(label);
                yield return new WaitForSeconds(100);
                Debug.Log("unexpected");
            }
            finally { Debug.Log("close-" + label); }
        }
        static IEnumerator Outer()
        {
            try { yield return Long("inner"); }
            finally { Debug.Log("close-outer"); }
        }
        var outer = a.StartCoroutine(Outer());
        var iterator = Long("other");
        var other = a.StartCoroutine(iterator);
        b.StopCoroutine(outer);
        b.StopCoroutine(iterator);
        Equal(outer.isDone || other.isDone, false);
        Equal(Runtime.CoroutineCount, 2);
        a.StopCoroutine(outer);
        a.StopCoroutine(outer);
        a.StopCoroutine(iterator);
        Equal(outer.isDone && outer.isCancelled && other.isDone && other.isCancelled, true);
        Equal(Runtime.CoroutineCount, 0);
        Log("A inner", "A other", "A close-inner", "A close-outer", "A close-other");

        static IEnumerator Quick()
        {
            Debug.Log("run");
            yield return new WaitForSeconds(0);
            Debug.Log("complete");
        }
        static IEnumerator Await(Coroutine child)
        {
            yield return child;
            Debug.Log("back");
            yield return new TwoChecks();
            Debug.Log("after-checks");
        }
        var quick = a.StartCoroutine(Quick());
        var waiter = b.StartCoroutine(Await(quick));
        a.enabled = false;
        Step(1);
        Log("A run", "A complete", "B back");
        Equal(quick.isDone && !quick.isCancelled, true);
        Step(2);
        Log();
        Step(3);
        Log("B after-checks");
        Equal(waiter.isDone && !waiter.isCancelled, true);
        a.enabled = true;

        Coroutine? self = null;
        IEnumerator SelfStop()
        {
            try
            {
                yield return null;
                a.StopCoroutine(self!);
                Debug.Log("inside");
                yield return null;
                Debug.Log("unexpected");
            }
            finally { Debug.Log("outside"); }
        }
        self = a.StartCoroutine(SelfStop());
        Step(4);
        Log("A inside", "A outside");
        Equal(self.isDone && self.isCancelled, true);

        static IEnumerator Bad()
        {
            try { yield return new WaitUntil(() => throw new InvalidOperationException("predicate")); }
            finally { Debug.Log("closed"); }
        }
        var bad = a.StartCoroutine(Bad());
        a.StartCoroutine(Quick());
        Step(5);
        Log("A run", "A Owner.Coroutine · InvalidOperationException — predicate", "A closed", "A complete");
        Equal(bad.isDone && bad.isCancelled && a.isActiveAndEnabled, true);
        IEnumerator? cycle = null;
        IEnumerator Recursive() { yield return cycle; }
        cycle = Recursive();
        Equal(a.StartCoroutine(cycle).isCancelled, true);
        Log("A Owner.Coroutine · InvalidOperationException — Iterador repetido ou pilha de corrotinas profunda.");

        IEnumerator SpawnAndStop()
        {
            yield return null;
            a.StopAllCoroutines();
            a.StartCoroutine(Quick());
        }
        var stopper = a.StartCoroutine(SpawnAndStop());
        var next = a.StartCoroutine(Long("pending"));
        Step(6);
        Log("A pending", "A close-pending", "A run");
        Equal(stopper.isCancelled && next.isCancelled, true);
        Step(7);
        Log("A complete");

        var child = a.StartCoroutine(Long("child"));
        var parent = b.StartCoroutine(Long("parent"));
        b.gameObject.SetActive(false);
        Equal(child.isCancelled && parent.isCancelled, true);
        Log("A child", "B parent", "B close-parent", "A close-child");
        b.gameObject.SetActive(true);
        var missing = a.StartCoroutine(Long("missing"));
        var removed = b.StartCoroutine(Long("removed"));
        Sync(second);
        Equal(missing.isCancelled && !removed.isCancelled, true);
        Runtime.Remove("B");
        Equal(removed.isCancelled, true);
        Log("A missing", "B removed", "A close-missing", "B close-removed");
        Sync(first);
        var destroyed = a.StartCoroutine(Long("destroyed"));
        a.gameObject.Destroy();
        Equal(destroyed.isCancelled, true);
        Log("A destroyed", "A close-destroyed");
        Runtime.Reset();
        Sync(first);
        var reset = GameObject.Find("A")!.GetComponent<SomniumBehaviour>()!.StartCoroutine(Long("reset"));
        Runtime.Reset();
        Equal(reset.isDone && reset.isCancelled, true);
        Log("A reset", "A close-reset");
        Equal(Time.frameCount, 0);
    }
}
