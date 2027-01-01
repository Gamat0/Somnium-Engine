// SPDX-License-Identifier: MIT
namespace Somnium.ApiTests;

public abstract class MessageBase : SomniumBehaviour
{
    private void FromBase() => Debug.Log("base");
}

public sealed class MessageSink : MessageBase
{
    private void Ping() => Debug.Log(enabled ? "on" : "off");
    private int Score(int points) { Debug.Log("score " + points); return points; }
    private void Energy(float value) => Debug.Log("energy " + value);
    private void Source(GameObject obj) => Debug.Log(obj.name);
    private void Carry(object obj) => Debug.Log(obj.GetType().Name);
    private void Nested()
    {
        Debug.Log("before");
        transform.parent!.SendMessage("Ping");
        Debug.Log("after");
    }
    private void Loop() => SendMessage("Loop");
    private void Stop() => gameObject.SetActive(false);
    private void Fail() => throw new InvalidOperationException("fault");
    private static void StaticCall() => Debug.Log("unexpected");
    private void GenericCall<T>() => Debug.Log("unexpected");
    private void Pair(int a, int b) => Debug.Log("unexpected");
}

public sealed class OtherSink : SomniumBehaviour
{
    private void Ping() => Debug.Log("other");
    private void Fail() => Debug.Log("survived");
    private void Stop() => Debug.Log("unexpected");
}

internal static partial class Program
{
    private static void MessageTests()
    {
        Runtime.Reset();
        var child = Entity("A", Script("MessageSink", enabled: false));
        var root = Entity("B", Script("MessageSink"), Script("OtherSink", id: "other"));
        Sync(child, root);
        var a = GameObject.Find("A")!;
        var b = GameObject.Find("B")!;
        var script = a.GetComponent<SomniumBehaviour>()!;
        Equal(script.enabled, false);
        Runtime.CurrentId = "caller";

        a.SendMessage("Ping");
        script.SendMessageUpwards("Ping", 42);
        b.transform.BroadcastMessage("Ping", parameter: 3f, options: SendMessageOptions.RequireReceiver);
        Log("A off", "A off", "B on", "B other", "B on", "B other", "A off");
        b.SendMessage("FromBase");
        b.SendMessage("Source", a);
        b.SendMessage("Score", -4.9f);
        b.transform.SendMessage("Score", 5.8);
        script.SendMessage("Energy", 2.5);
        script.SendMessage("Energy", 1);
        script.SendMessage("Carry", 22);
        Log("B base", "B objA", "B score -4", "B score 5", "A energy 2.5", "A energy 1", "A Int32");

        script.SendMessage("Nested");
        Log("A before", "B on", "B other", "A after");
        b.SendMessage("Fail");
        Log("B MessageSink.Fail · InvalidOperationException — fault", "B survived");
        Equal(Runtime.CurrentId, "caller");
        a.SendMessage("Loop");
        Equal(Messages.Count, 1);
        Equal(Messages.Single().Contains("Limite de mensagens aninhadas"), true);
        Messages.Clear();
        Equal(Runtime.CurrentId, "caller");

        foreach (string name in new[] { "ping", "StaticCall", "Pair", "GenericCall", "ToString", "get_enabled" })
        {
            script.BroadcastMessage(name, SendMessageOptions.DontRequireReceiver);
            b.SendMessageUpwards(name, 1, SendMessageOptions.DontRequireReceiver);
            b.SendMessage(name);
            Log($"B SendMessage · Nenhum componente recebeu {name}.");
        }
        b.SendMessage("Score");
        Equal(Messages.Single().Contains("TargetParameterCountException"), true);
        Messages.Clear();
        b.SendMessage("Energy", "2.0", SendMessageOptions.DontRequireReceiver);
        Equal(Messages.Single().Contains("ArgumentException"), true);
        Messages.Clear();

        a.SetActive(false);
        b.BroadcastMessage("Ping");
        a.SendMessageUpwards("Ping");
        a.transform.SendMessage("Ping", SendMessageOptions.DontRequireReceiver);
        Log("B on", "B other", "B on", "B other");
        a.SetActive(true);
        b.BroadcastMessage("Stop");
        b.BroadcastMessage("Ping", SendMessageOptions.DontRequireReceiver);
        Log();
        b.SetActive(true);
        a.Destroy();
        b.BroadcastMessage("Ping");
        Log("B on", "B other");
        Equal(Runtime.CurrentId, "caller");
        Runtime.Reset();
        Calls.Clear();
    }
}
