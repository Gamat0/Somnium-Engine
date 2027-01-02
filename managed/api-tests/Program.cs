// SPDX-License-Identifier: MIT
using System.Reflection;
using System.Text.Json;
using Somnium;

namespace Somnium.ApiTests;

internal static partial class Program
{
    private static readonly List<string> Messages = [];
    private static readonly List<(string op, string id, string text, double x, double y, double z)> Calls = [];
    private static readonly byte[] AssemblyBytes = File.ReadAllBytes(Assembly.GetExecutingAssembly().Location);
    private static int checks;

    private static void Equal<T>(T actual, T expected)
    {
        if (!Equals(actual, expected)) throw new Exception($"Esperado '{expected}', recebido '{actual}'.");
        checks++;
    }

    private static void Log(params string[] lines)
    {
        Equal(string.Join(" | ", Messages), string.Join(" | ", lines));
        Messages.Clear();
    }

    private static string Bridge(string op, string id, string text, double x, double y, double z)
    {
        Calls.Add((op, id, text, x, y, z));
        switch (op)
        {
            case "error": case "log": case "warn": Messages.Add(id + " " + text); break;
            case "find": return text switch { "A" or "B" => text, "$player" => "A", _ => "" };
            case "query": return id switch
            {
                "tag" => "A", "tags" => "A,B", "area2" or "area3" => "A@box2d,B@sphere",
                "ray3" => "B@sphere|1.5|0,0,-1.5|0,0,1", "ray2" => "A@box2d|2|2,0,0|-1,0,0", _ => ""
            };
            case "bodyKind": return id == "A" ? "box2d" : "sphere";
            case "name": return "obj" + id;
            case "tag": return "Player";
            case "has": return id == "A" || text == "collider" ? "1" : "0";
            case "exists": case "active": case "activeInHierarchy": case "trigger": case "grounded": return "1";
            case "parent": return id == "A" ? "B" : "";
            case "children": return id == "B" ? "A" : "";
            case "position": return "1,2,3";
            case "rotation": return "0,90,0";
            case "scale": return "1,1,1";
            case "getVelocity": return "-2.5,-3,1E-2";
            case "color": return "#ff0000";
            case "opacity": return "0.25";
            case "axis": return text == "x" ? "-0.5" : "1";
            case "key": case "pressed": return text is "Space" or "KeyW" or "use" or "Mouse0" or "Digit9" ? "1" : "0";
            case "released": return text is "KeyQ" or "fire" or "Esquiva" or "Mouse4" ? "1" : "0";
            case "mx": return "10";
            case "my": return "5";
            case "score": return (20 + x).ToString();
            case "health": return "3";
            case "damage": return (3 - x).ToString();
            case "save": case "aim": return "1";
            case "read": case "restore": return "42";
            case "spawn": return text == "caixa" ? "B" : "";
        }
        return "";
    }

    private static object Script(string name, object? values = null, bool enabled = true, string id = "same") =>
        new { id, className = name, enabled, values };
    private static object Entity(string id, params object[] components) => new { id, components };
    private static void Sync(params object[] entities) => Runtime.Sync(JsonSerializer.Serialize(entities));

    private static void Main()
    {
        Runtime.Call = Bridge;
        Runtime.Load(AssemblyBytes);
        Lifecycle();
        Isolation();
        Hierarchy();
        PublicApi();
        InputOperations();
        CursorOperations();
        MaterialProperties();
        MaterialArrays();
        VolumeProfiles();
        MathOperations();
        Queries();
        SpatialMath();
        SpatialHierarchy();
        GeometryQueries();
        GridBoundsQueries();
        ColorAndGrid();
        MatrixOperations();
        CurveOperations();
        CoroutineLifecycle();
        TimingLifecycle();
        MonitorLifecycle();
        MessageTests();
        EventTests();
        PersistentEventTests();
        PoolTests();
        TransformBatchTests();
        Console.WriteLine($"{checks} verificações da API C# passaram.");
    }

    private static void Queries()
    {
        var scene = GameObject.FindGameObjectsWithTag("Ponto");
        Equal(scene.Length, 2);
        Equal(GameObject.FindWithTag("Ponto"), scene[0]);
        Equal(Physics.Raycast(Vector3.zero, Vector3.forward, out var hit), true);
        Equal(Calls[^1].text, "65535,1,Infinity,0,0,-1");
        Equal(hit.gameObject, scene[1]);
        Equal(hit.point, new Vector3(0, 0, -1.5f));
        Equal(hit.normal, Vector3.back);
        Equal(hit.distance, 1.5f);
        Equal(Physics.OverlapSphere(Vector3.zero, 2)[1], hit.collider);
        Equal(hit.collider, scene[1].GetComponent<SphereCollider>());
        var flat = Physics2D.Raycast(Vector2.zero, Vector2.right, 3.5f, ~2, false);
        Equal(Calls[^1].text, "65533,0,3.5,1,0,0");
        Equal(flat.point, new Vector2(2, 0));
        Equal(flat.normal, Vector2.left);
        Equal(Physics2D.OverlapCircle(Vector2.one, 1)[0], flat.collider);
        Equal(flat.collider, scene[0].GetComponent<BoxCollider2D>());
        Equal(Physics2D.OverlapCircle(Vector2.one, -1).Length, 0);
        Equal(Physics.Raycast(Vector3.zero, Vector3.zero, out hit), false);
        Equal(hit.gameObject, null);
    }

    private static void Lifecycle()
    {
        var hero = Entity("A", Script("Samples.Motor", new
        {
            speed = 18, lives = 6, running = true, seconds = .125, plane = new[] { 1, 2 }, offset = new[] { -1, 1, 2 },
            tint = new[] { 1, 0, .5, .5 }, friend = "B", hidden = 17, transient = 9, constant = 9, secret = 9, prefix = "jogo"
        }));
        var peer = Entity("B", Script("Peer", new { points = 42 }, false), Script("Peer", id: "second"));
        Sync(hero, peer);
        Log("A awake 10 6 True 0.125 (1, 2) (-1, 1, 2) #ff008080 objB 17234 2 42",
            "B peer 42", "B peer 100", "A on", "B peer-on");
        var a = Game.player!;
        var script = a.GetComponent<SomniumBehaviour>()!;
        Equal(script.isActiveAndEnabled, true);
        Equal(GameObject.Find("B")!.GetComponents<SomniumBehaviour>().Length, 2);
        Runtime.Tick(.02, .02, 1);
        Runtime.Late();
        Log("A start", "B peer-start", "A fixed", "B peer-fixed", "A tick 1 10 1", "B peer-update", "A jogo-late", "B peer-late");
        Equal(Time.deltaTime, .02f);
        Equal(Time.timeAsDouble, .02);
        Equal(Time.fixedDeltaTime, .02f);
        Sync(hero);
        Log("B peer-off");
        Equal(GameObject.Find("B")!.GetComponent<SomniumBehaviour>(), null);
        Equal(a.GetComponent<SomniumBehaviour>(), script);
        Runtime.Tick(.02, .04, 2);
        Log("A fixed", "A tick 2 11 2");
        foreach (string kind in new[] { "OnCollisionEnter", "OnCollisionExit", "OnTriggerEnter", "OnTriggerExit", "OnInteract", "Update" })
            Runtime.Event("A", kind, "B");
        Log("A hit objB", "A leave Player", "A trigger True", "A exit", "A interact objB");
        Runtime.Event("A", "OnClick", "");
        Equal(script.enabled, false);
        Sync(hero);
        Runtime.Tick(.02, .06, 3);
        Runtime.Late();
        Runtime.Event("A", "OnInteract", "B");
        Log("A off");
        script.enabled = true;
        script.enabled = true;
        Log("A on");
        Sync(Entity("A", Script("Motor", new { speed = 4 }, false)));
        Log("A off");
        Sync(Entity("A", Script("Motor", new { speed = 4 })));
        Runtime.Tick(.02, .08, 4);
        Runtime.Late();
        Log("A on", "A fixed", "A tick 3 4 4", "A base-late");
        Sync();
        Sync();
        Log("A off");
        Sync(Entity("A", Script("Motor")));
        Runtime.Tick(.02, .10, 5);
        Log("A on", "A fixed", "A tick 4 2 5");
        Runtime.Remove("A");
        Runtime.Remove("A");
        Equal(a.exists, false);
        Equal(ReferenceEquals(Game.player, a), false);
        Runtime.Reset();
        Log("A off", "A destroy", "B peer-destroy", "B peer-destroy");
        Equal(Time.frameCount, 0);
    }

    private static void Isolation()
    {
        Sync(Entity("A", Script("Loop"), Script("Fault", id: "second")),
            Entity("B", Script("Peer", new { points = "erro" })));
        Log("B Peer.points · Valor de inspetor inválido. O valor anterior foi mantido.", "B peer 100",
            "A Loop · Alternância sem fim entre OnEnable e OnDisable. Componente desativado.", "B peer-on");
        Runtime.Tick(.1, .1, 1);
        Runtime.Late();
        Log("B peer-start", "B peer-fixed", "A Fault.Update · InvalidOperationException — falha de exemplo",
            "A isolado", "B peer-update", "B peer-late");
        Runtime.Tick(.1, .2, 2);
        Log("B peer-fixed", "B peer-update");
        Sync(Entity("B", Script("RemoveOnStart")));
        Log("B peer-off", "B peer-destroy");
        Runtime.Tick(.1, .3, 3);
        Runtime.Late();
        Log("B suspenso");
        Runtime.Remove("B");
        Log("B destruído");
        Sync(Entity("A", Script("Inexistente")));
        Log("A Componente C# ausente ou ambíguo — Inexistente");
        Runtime.Load(AssemblyBytes);
        Sync(Entity("B", Script("Peer")));
        Runtime.Reset();
        Log("B peer 100", "B peer-on", "B peer-off", "B peer-destroy");
    }

    private static void PublicApi()
    {
        var a = Game.player!;
        Equal(a.transform, a.GetComponent<Transform>());
        Equal(a.transform.parent?.gameObject, GameObject.Find("B"));
        Equal(a.transform.position, new Vector3(1, 2, 3));
        Equal(a.transform.localScale, Vector3.one);
        Equal(Vector3.Distance(a.transform.forward, Vector3.left) < 1e-6f, true);
        a.transform.Translate(Vector3.forward, Space.Self);
        Equal(Calls[^1].op, "move");
        Equal(Calls[^1].x, -1d);
        Equal(Calls[^1].text, "transform");
        a.transform.Rotate(10, 20, 30);
        Equal(Calls[^1], ("rotate", "A", "transform", 10d, 20d, 30d));
        a.transform.position += Vector3.up;
        Equal(Calls[^1], ("setPosition", "A", "transform", 1d, 3d, 3d));
        a.transform.eulerAngles = new Vector3(12, 34, 56);
        Equal(Calls[^1], ("setRotation", "A", "transform", 12d, 34d, 56d));

        // A pose física 2D usa o mesmo canal de comandos, com origem explícita.
        var planar = a.GetComponent<Rigidbody2D>()!;
        Equal(planar.position, new Vector2(1, 2));
        Equal(Calls[^1], ("position", "A", "body2D", 0d, 0d, 0d));
        planar.position = new Vector2(7, 8);
        Equal(Calls[^1], ("setPosition", "A", "body2D", 7d, 8d, 3d));
        Equal(planar.rotation, 0f);
        Equal(Calls[^1], ("rotation", "A", "body2D", 0d, 0d, 0d));
        planar.rotation = 45f;
        Equal(Calls[^1], ("setRotation", "A", "body2D", 0d, 90d, 45d));
        _ = a.transform.position;
        Equal(Calls[^1], ("position", "A", "", 0d, 0d, 0d));
        Equal(a.TryGetComponent<Rigidbody>(out var body), true);
        Equal(body!.isGrounded, true);
        Equal(body.velocity, new Vector3(-2.5f, -3, .01f));
        body.AddImpulse(Vector3.up * 8);
        Equal(Calls[^1], ("impulse", "A", "", 0d, 8d, 0d));
        var renderer = a.GetComponent<Renderer>()!;
        Equal(renderer.color, new Color(1, 0, 0, .25f));
        renderer.color = Color.cyan;
        Equal(Calls[^2].text, "#00ffff");
        Equal(Calls[^1].op, "setOpacity");
        Equal(GameObject.Find("B")!.GetComponent<Renderer>(), null);
        Equal(GameObject.Find("missing"), null);
        Equal(Input.GetAxis("Horizontal"), -.5f);
        Equal(Input.GetAxis("Vertical"), 1f);
        Equal(Input.GetKeyDown(KeyCode.Space) && Input.GetKey("w") && Input.GetKey(KeyCode.Alpha9), true);
        Equal(Input.GetButtonDown("Interact") && !Input.GetButtonDown("Jump"), true);
        Equal(Input.GetMouseButtonDown(0), true);
        Equal(Input.GetKeyUp(KeyCode.Q), true);
        Equal(Input.GetKeyUp("q"), true);
        Equal(Input.GetKeyUp("w"), false);
        Equal(Input.GetButtonUp("Fire1"), true);
        Equal(Input.GetButtonUp("Esquiva"), true);
        Equal(Input.GetButtonUp("Jump"), false);
        Equal(Input.GetMouseButtonUp(4), true);
        Equal(Input.GetMouseButtonUp(1), false);
        Equal(Input.mousePosition, new Vector2(10, 5));
        Equal(Game.Damage(1), 2f);
        Equal(Game.score, 20f);
        Equal(Game.AddScore(3), 23f);
        Equal(Game.Save("pontos", 42), true);
        Equal(Game.Restore("pontos"), 42d);
        Equal(Game.GetVariable("count"), 42d);
        Equal(Game.Spawn("caixa", Vector3.zero), GameObject.Find("B"));
        Equal(Game.Spawn("missing", Vector3.zero), null);
        Game.SetText("A", "Boa sorte!");
        Equal(Calls[^1], ("setUIText", "A", "Boa sorte!", 0d, 0d, 0d));
        Game.PlaySound("A");
        Equal(Calls[^1].op, "sound");
        Game.PlayAnimation("A");
        Equal(Calls[^1].op, "animate");
        bool blocked = false;
        try { a.transform.Translate(float.NaN, 2); } catch (ArgumentException) { blocked = true; }
        Equal(blocked, true);
        Runtime.Reset();
    }

    private static void Hierarchy()
    {
        var parent = GameObject.Find("B")!;
        var child = Game.player!;
        Equal(parent.transform.childCount, 1);
        Equal(parent.transform.GetChild(0), child.transform);
        Equal(parent.transform.Find("objA"), child.transform);
        Equal(parent.transform.Find("objA/ausente"), null);
        Equal(parent.GetComponentInChildren<Renderer>(), child.GetComponent<Renderer>());
        Equal(parent.GetComponentsInChildren<Collider>().Length, 2);
        Equal(child.transform.GetComponentsInParent<Transform>().Length, 2);
        Sync(Entity("B", Script("Peer")), Entity("A", Script("Peer")));
        Equal(parent.GetComponentsInChildren<SomniumBehaviour>().Length, 2);
        parent.SetActive(false);
        Runtime.Tick(.1, .1, 1);
        Log("B peer 100", "A peer 100", "B peer-on", "A peer-on", "B peer-off", "A peer-off");
        parent.SetActive(true);
        Log("B peer-on", "A peer-on");
        Runtime.Reset();
        Log("B peer-off", "A peer-off", "B peer-destroy", "A peer-destroy");
    }

    private static void MathOperations()
    {
        Equal(Vector3.zero.normalized, Vector3.zero);
        Equal(Vector3.Cross(Vector3.right, Vector3.up), Vector3.back);
        Equal(Vector3.Lerp(Vector3.zero, Vector3.one, 2), Vector3.one);
        Equal(Vector3.MoveTowards(Vector3.left, Vector3.right, 1), Vector3.zero);
        Equal(Vector2.Distance(new(3, 4), Vector2.zero), 5f);
        Equal(Color.FromHex("#0000ff80").ToHex(true), "#0000ff80");
        Equal(Color.FromHex("#ff0000"), Color.red);
        Equal(Mathf.DeltaAngle(350, 10), 20f);
        Equal(Mathf.PingPong(3, 2), 1f);
    }
}
