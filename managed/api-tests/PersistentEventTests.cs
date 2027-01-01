// SPDX-License-Identifier: MIT
using System.Text.Json;
using Somnium.Events;

namespace Somnium.ApiTests;

public sealed class PointsEvent : UnityEvent<int>;

public abstract class PulseBase : SomniumBehaviour
{
    [SerializeField, FormerlySerializedAs("oldPoints")] private PointsEvent? points = null;
    public PointsEvent Points => points!;
}

public sealed class PulseSource : PulseBase
{
    public readonly UnityEvent ping = new();
    public UnityEvent<int, string> pair = new();
    public UnityEvent<string, int, bool> triple = new();
    public UnityEvent<string, int, bool, GameObject> quad = new();
    public UnityEvent<Vector3> scale = new();
    public UnityEvent<string, bool> animation = new();
    [HideInInspector] public UnityEvent hidden = new();
    [NonSerialized] public UnityEvent ignored = new();
    public bool fire;
    private void Awake() { if (fire) Points.Invoke(1); }
    public void Loop() => ping.Invoke();
}

public abstract class PulseReceiverBase : SomniumBehaviour
{
    public int serial;
    public void Receive(int n) => Debug.Log($"#{serial} received {n}");
    public void Receive(string label) => Debug.Log($"label {label}");
}

public sealed class PulseReceiver : PulseReceiverBase
{
    public void Echo() => Debug.Log("echo");
    public bool Switch { set => Debug.Log($"switch {value}"); }
    public void Energy(float value) => Debug.Log($"energy {value}");
    public void Source(GameObject? origin) => Debug.Log("from " + (origin?.id ?? "null"));
    public void Show(int n, string text) => Debug.Log($"{n} {text}");
    public void Show(string text, int n, bool flag) => Debug.Log($"{text} {n} {flag}");
    public void Show(string text, int n, bool flag, GameObject obj) => Debug.Log($"{text} {n} {flag} {obj.id}");
    public void Fail() => throw new FormatException("broken");
    private void Secret() => Debug.Log("unexpected");
    public static void Global() => Debug.Log("unexpected");
    public int Return() { Debug.Log("unexpected"); return 1; }
    public void Generic<T>(T value) => Debug.Log("unexpected");
}

internal static partial class Program
{
    private static void PersistentEventTests()
    {
        Runtime.Reset();
        Calls.Clear();
        static object Link(string method, string mode = "dynamic", object? argument = null,
            string target = "B", string component = "chosen", string state = "RuntimeOnly") =>
            new { method, mode, argument, target, component, state };
        static object Emitter(object? events, bool fire = false) =>
            new { id = "source", className = "PulseSource", values = new { fire }, events };
        static object Receiver(int serial = 7, string id = "chosen") =>
            Script("PulseReceiver", new { serial }, enabled: false, id: id);
        static object Destination(bool include = true) => new
        {
            id = "B", active = false, components = include
                ? new[] { Receiver(5, "first"), Receiver() } : new[] { Receiver(5, "first") }
        };
        static SomniumBehaviour Source(string id = "A") => Runtime.Reference(id)!.Instances["source"].Script;
        static T Event<T>(string field, string id = "A") where T : UnityEventBase =>
            (T)Source(id).GetType().GetField(field)!.GetValue(Source(id))!;

        // A origem aparece primeiro. Antes de Awake, os campos, os dois scripts
        // iguais e os vínculos para um destino inativo já devem estar resolvidos.
        object[] rows = [
            Link("Receive"), Link("Receive", "int", 8), Link("Echo", "void", state: "Off"),
            Link("Receive", "string", "ok", state: "EditorAndRuntime"), Link("set_Switch", "bool", true),
            Link("Energy", "float", 1.5f), Link("Source", "GameObject", "A"), Link("Source", "GameObject"),
            Link("Receive", component: "absent"), Link("Echo", "void", component: "first"), Link("Receive")
        ];
        var sourceRow = Entity("A", Emitter(new { oldPoints = rows }, true));
        Sync(sourceRow, Destination());
        Log("B #7 received 1", "B #7 received 8", "B label ok", "B switch True", "B energy 1.5",
            "B from A", "B from null", "B echo", "B #7 received 1");
        var points = (UnityEvent<int>)Source().GetType().GetProperty("Points")!.GetValue(Source())!;
        Equal(points.GetPersistentEventCount(), rows.Length);
        Equal(points.GetPersistentTarget(0), Runtime.Reference("B")!.Instances["chosen"].Script);
        Equal(points.GetPersistentListenerState(2), UnityEventCallState.Off);
        Equal(points.GetPersistentListenerState(3), UnityEventCallState.EditorAndRuntime);
        Equal(points.GetPersistentTarget(8), null);
        Equal(points.GetPersistentMethodName(8), "Receive");
        points.SetPersistentListenerState(2, UnityEventCallState.RuntimeOnly);
        points.SetPersistentListenerState(0, UnityEventCallState.Off);
        points.AddListener(n => Debug.Log("end " + n));
        Sync(sourceRow, Destination());
        Runtime.CurrentId = "caller";
        points.Invoke(2);
        Log("B #7 received 8", "B echo", "B label ok", "B switch True", "B energy 1.5",
            "B from A", "B from null", "B echo", "B #7 received 2", "caller end 2");
        points.RemoveAllListeners();
        Equal(points.GetPersistentEventCount(), rows.Length);
        Sync(sourceRow, Destination(false));
        points.Invoke(3);
        Log("B echo");
        Equal(points.GetPersistentTarget(10), null);
        Sync(sourceRow, Destination());
        Equal(points.GetPersistentListenerState(0), UnityEventCallState.Off);
        Equal(points.GetPersistentTarget(10) != null, true);

        object[] show = [Link("Show")];
        object[] both = [Link("Echo", "void"), Link("Receive", "int", 10)];
        Sync(Entity("A", Emitter(new
        {
            ping = both, pair = show, triple = show, quad = show, hidden = both, ignored = both,
            points = new[] { Link("Receive") }, oldPoints = both
        })), Destination());
        Equal(Event<UnityEvent>("hidden").GetPersistentEventCount(), both.Length);
        Event<UnityEvent>("hidden").Invoke();
        Log("B echo", "B #7 received 10");
        Equal(Event<UnityEvent>("ignored").GetPersistentEventCount(), 0);
        Equal(points.GetPersistentEventCount(), 1);
        Equal(points.GetPersistentListenerState(0), UnityEventCallState.Off);
        points.SetPersistentListenerState(0, UnityEventCallState.EditorAndRuntime);
        var ping = Event<UnityEvent>("ping");
        ping.Invoke();
        points.Invoke(77);
        Event<UnityEvent<int, string>>("pair").Invoke(4, "pair");
        Event<UnityEvent<string, int, bool>>("triple").Invoke("triple", 5, true);
        Event<UnityEvent<string, int, bool, GameObject>>("quad").Invoke("quad", 6, false, Runtime.Reference("A")!);
        Log("B echo", "B #7 received 10", "B #7 received 77", "B 4 pair", "B triple 5 True", "B quad 6 False A");
        Runtime.Remove("B");
        ping.Invoke();
        Equal(ping.GetPersistentTarget(0), null);
        Log();

        // Dados de cena não podem selecionar métodos fora do catálogo do editor.
        object?[] bad = [
            Link("Secret"), Link("Global"), Link("Return"), Link("Generic", "int", 9),
            Link("Energy", "int", 3), Link("Receive", "int", "7"), Link("Echo", "unknown"),
            Link("Invoke", "string", "Echo"), Link("Destroy", component: "$GameObject"),
            Link("SendMessage", "string", "Echo", component: "$GameObject"), null, Link("Echo", state: "bad")
        ];
        Sync(Entity("A", Emitter(new { ping = bad })), Destination());
        Equal(ping.GetPersistentEventCount(), bad.Length);
        Equal(ping.GetPersistentMethodName(10), "");
        ping.Invoke();
        Log();
        Equal(Calls.Any(c => c.op == "destroy"), false);

        Sync(Entity("A", Emitter(new { ping = new[] { Link("Fail") } })), Destination());
        Runtime.CurrentId = "caller";
        bool failed = false;
        try { ping.Invoke(); } catch (FormatException) { failed = true; }
        Equal(failed, true);
        Equal(Runtime.CurrentId, "caller");
        Sync(Entity("A", Emitter(new { ping = new[] { Link("Loop", target: "A", component: "source") } })));
        failed = false;
        try { ping.Invoke(); } catch (InvalidOperationException) { failed = true; }
        Equal(failed, true);
        Equal(Runtime.CurrentId, "caller");

        object[] engine = [
            Link("set_text", "string", "oi", "A", "$UIElement"), Link("Play", "void", null, "A", "$AudioSource"),
            Link("set_intensity", "float", 2, "A", "$Light"), Link("set_opacity", "float", 0.5f, "A", "$Renderer"),
            Link("SetTrigger", "string", "jump", "A", "$Animator"), Link("SetActive", "bool", true, "A", "$GameObject")
        ];
        Sync(Entity("A", Emitter(new { ping = engine })));
        Calls.Clear();
        ping.Invoke();
        Equal(string.Join(',', Calls.Take(6).Select(c => c.op)), "setUIText,sound,setIntensity,setOpacity,animTrigger,enable");
        Equal(Calls[2].x, 2d);
        Equal(Calls[3].x, 0.5d);
        Equal(ping.GetPersistentTarget(5), Runtime.Reference("A"));
        Log();
        Runtime.Call = (op, id, text, x, y, z) => (op, id, text) switch
        {
            ("exists", "missing", _) => "0",
            ("unity:volume", "A", "present") => "1",
            _ => Bridge(op, id, text, x, y, z)
        };
        try
        {
            object[] extra = [
                Link("set_fieldOfView", "float", 60, "A", "$Camera"),
                Link("set_weight", "float", .75f, "A", "$Volume"),
                Link("Source", "GameObject", "missing"),
                Link("Source", "GameObject", "temporary"),
                Link("set_name", "string", "wrong", "missing", "$GameObject")
            ];
            Sync(Entity("A", Emitter(new
            {
                ping = extra,
                scale = new[] { Link("set_localScale", target: "A", component: "$Transform") },
                animation = new[] { Link("SetBool", target: "A", component: "$Animator") }
            })), Destination());
            Equal(ping.GetPersistentTarget(4), null);
            Calls.Clear();
            Event<UnityEvent<Vector3>>("scale").Invoke(new Vector3(1, 2, 3));
            Event<UnityEvent<string, bool>>("animation").Invoke("running", true);
            ping.Invoke();
            Log("B from null", "B from temporary");
            Equal(string.Join(',', Calls.Take(4).Select(c => c.op)), "setScale,animSet,unity:setLens,unity:setVolume");
            Equal((Calls[0].x, Calls[0].y, Calls[0].z), (1d, 2d, 3d));
            Equal((Calls[1].text, Calls[1].x), ("running", 1d));
            Equal((Calls[2].text, Calls[2].x), ("fov", 60d));
            Equal((Calls[3].text, Calls[3].x), ("weight", 0.75d));
            Equal(Calls.Any(c => c.op == "setName"), false);
            Runtime.Remove("temporary");
            ping.Invoke();
            Log("B from null", "B from null");
        }
        finally { Runtime.Call = Bridge; }
        Sync(Entity("A", Emitter(null)));
        Equal(ping.GetPersistentEventCount(), 0);
        Equal(points.GetPersistentEventCount(), 0);

        // O host remapeia os IDs no lote da cópia. O novo evento não compartilha
        // referência nem ouvintes registrados por código com o original.
        static object[] Local(string id) => [Emitter(new { ping = new[] { Link("Source", "GameObject", id, id) } }), Receiver()];
        Sync(Entity("A", Local("A")));
        ping.AddListener(() => Debug.Log("local"));
        var cloneJson = JsonSerializer.Serialize(new[] { new { id = "copy", original = "A", components = Local("copy") } });
        Runtime.Call = (op, id, text, x, y, z) => op == "unity:clone" ? cloneJson : Bridge(op, id, text, x, y, z);
        try
        {
            var clone = Object.Instantiate(Runtime.Reference("A")!);
            var cloned = Event<UnityEvent>("ping", clone.id);
            Equal(ReferenceEquals(ping, cloned), false);
            Equal(cloned.GetPersistentTarget(0), clone.Instances["chosen"].Script);
            cloned.Invoke();
            ping.Invoke();
            Log("copy from copy", "A from A", "caller local");
        }
        finally { Runtime.Call = Bridge; }
        Runtime.Reset();
        Calls.Clear();
    }
}
