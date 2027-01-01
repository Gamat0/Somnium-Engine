// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Nodes;
using Somnium;

namespace Somnium.ApiTests;

public sealed class ObservedMotor : SomniumBehaviour
{
    public enum Phase { Ready, Running }
    [SerializeField, Range(1, 8), Tooltip("Velocidade por passo")] private float speed = 2;
    private float distance;
    [HideInInspector] public int hidden = 5;
    [HideInInspector, SerializeField, FormerlySerializedAs("oldPoints")] private int points = 3;
    [HideInInspector, NonSerialized] public int temporary = 4;
    public int Points => points;
    public readonly long seed = 9007199254740993L;
    public Vector3 direction = new(0, 2, 0);
    public Color tint = Color.blue;
    public GameObject? friend;
    public bool running = true;
    public string text = new('a', 5120);
    public string? maybe;
    public Phase phase = Phase.Running;
    public double badNumber = double.NaN;
    public Quaternion facing = Quaternion.identity;
    public int trap => throw new Exception("O monitor chamou um getter.");
    public int property { get; set; }
    public static int staticCounter;

    void Update()
    {
        if (running) distance += speed;
    }
}

internal static partial class Program
{
    private static void MonitorLifecycle()
    {
        static JsonObject Request(object args) =>
            JsonNode.Parse(Runtime.MonitorScripts(JsonSerializer.Serialize(args)))!.AsObject();
        static JsonObject Probe(string name, string component = "same") => Request(new
        {
            command = "probe", owner = "A", component, key = typeof(ObservedMotor).FullName + "." + name
        })["field"]!.AsObject();
        static JsonNode? Write(string name, object value) => Request(new
        {
            command = "write", owner = "A", component = "same", key = typeof(ObservedMotor).FullName + "." + name, value
        })["field"]!["value"];
        static void Reject(Action action)
        {
            try { action(); }
            catch (Exception error) when (error is InvalidOperationException or ArgumentException or FormatException)
            { checks++; return; }
            throw new Exception("O monitor aceitou uma operação inválida.");
        }
        Runtime.Reset();
        var hero = Entity("A", Script(nameof(ObservedMotor), new { speed = 3, hidden = 17, oldPoints = 23, temporary = 71 }),
            Script(nameof(ObservedMotor), enabled: false, id: "other"));
        Sync(hero);
        var list = Request(new { command = "list", offset = 1 });
        Equal(list["total"]!.GetValue<int>(), 2);
        Equal(list["rows"]!.AsArray().Count, 1);
        Equal(list["rows"]![0]!["enabled"]!.GetValue<bool>(), false);
        var state = Request(new { command = "read", owner = "A", component = "same" });
        Equal(state["total"]!.GetValue<int>(), 15);
        Equal(Probe("hidden")["value"]!.GetValue<int>(), 17);
        Equal(Probe("hidden", "other")["value"]!.GetValue<int>(), 5);
        Equal(Probe("points")["value"]!.GetValue<int>(), 23);
        Equal(Probe("temporary")["value"]!.GetValue<int>(), 4);
        Equal(Probe("hidden")["writable"]!.GetValue<bool>(), false);
        Equal(Probe("points")["writable"]!.GetValue<bool>(), false);
        Reject(() => Write("points", 12));
        Reject(() => Write("temporary", 9));
        Sync(Entity("A", Script(nameof(ObservedMotor), new { points = 8, oldPoints = 99 })));
        Equal(Probe("points")["value"]!.GetValue<int>(), 8);
        Equal(Probe("hidden")["value"]!.GetValue<int>(), 5);
        Sync(hero);
        Equal(Probe("points")["value"]!.GetValue<int>(), 23);
        Equal(Probe("speed")["tooltip"]!.ToString(), "Velocidade por passo");
        Equal(Probe("speed")["writable"]!.GetValue<bool>(), true);
        Equal(Probe("speed")["value"]!.GetValue<int>(), 3);
        Equal(Probe("speed", "other")["value"]!.GetValue<int>(), 2);
        Equal(Probe("seed")["value"]!.GetValue<string>(), "9007199254740993");
        Equal(Probe("text")["complete"]!.GetValue<bool>(), false);
        Equal(Probe("maybe")["isNull"]!.GetValue<bool>(), true);
        Equal(Write("maybe", "")!.GetValue<string>(), "");
        Equal(Probe("maybe")["isNull"]!.GetValue<bool>(), false);
        Equal(Probe("phase")["value"]!.GetValue<string>(), "Running");
        Reject(() => Write("phase", "Ready"));
        Equal(Probe("badNumber")["complete"]!.GetValue<bool>(), false);
        Equal(Probe("distance")["writable"]!.GetValue<bool>(), false);
        Equal(Probe("facing")["value"]!.ToJsonString(), "[0,0,0,1]");
        Equal(Write("speed", 55)!.GetValue<int>(), 8);
        Equal(Write("direction", new[] { 1, 2, 3 })!.ToJsonString(), "[1,2,3]");
        Equal(Write("tint", "#ff0000")!.ToJsonString(), "[1,0,0,1]");
        Equal(Write("friend", "B")!.ToString(), "B");
        Equal(Write("friend", "")!.ToString(), "");
        Reject(() => Write("friend", "missing"));
        Reject(() => Write("seed", 2));
        Reject(() => Write("distance", 5));
        Reject(() => Write("hidden", 9));
        Reject(() => Write("text", new string('x', 4097)));
        Reject(() => Probe("trap"));
        Reject(() => Probe("property"));
        Reject(() => Probe("staticCounter"));
        Reject(() => Request(new { command = "script" }));
        Sync(hero);
        Runtime.Tick(.01, .01, 1);
        Runtime.Late();
        Equal(Probe("distance")["value"]!.GetValue<int>(), 8);
        Equal(Probe("distance", "other")["value"]!.GetValue<int>(), 0);
        Equal(Write("running", false)!.GetValue<bool>(), false);
        Runtime.Tick(.01, .02, 2);
        Runtime.Late();
        Equal(Probe("distance")["value"]!.GetValue<int>(), 8);
        Sync();
        Equal(Probe("speed")["writable"]!.GetValue<bool>(), false);
        Reject(() => Write("speed", 1));
        Runtime.Remove("A");
        Reject(() => Probe("speed"));
        Equal(Request(new { command = "list" })["total"]!.GetValue<int>(), 0);
        Runtime.Reset();
    }
}
