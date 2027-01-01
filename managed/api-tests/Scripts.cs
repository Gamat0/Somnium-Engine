// SPDX-License-Identifier: MIT
using Somnium;

namespace Samples;

// Carregados de novo por Assembly.Load, como uma DLL compilada no editor.
public abstract class Base : SomniumBehaviour
{
    [SerializeField] private string prefix = "base";
    private void LateUpdate() => Debug.Log(prefix + "-late");
}

public sealed class Motor : Base
{
    [Header("Movimento"), Range(0, 10), Tooltip("Metros por segundo")]
    public float speed = 2;
    public int lives = 2;
    public bool running = false;
    public double seconds = 0;
    public Vector2 plane = Vector2.zero;
    public Vector3 offset = Vector3.zero;
    public Color tint = Color.white;
    public GameObject? friend;
    [HideInInspector] public int hidden = 5;
    [NonSerialized] public int transient = 2;
    public readonly int constant = 3;
    private int secret = 4;
    private int updates;

    void Awake()
    {
        var peers = friend?.GetComponents<Peer>() ?? [];
        Debug.Log($"awake {speed} {lives} {running} {seconds} {plane} {offset} {tint} {friend?.name} " +
            $"{hidden}{transient}{constant}{secret} {peers.Length} {friend?.GetComponent<Peer>()?.points}");
    }
    void OnEnable() => Debug.Log("on");
    void Start() => Debug.Log("start");
    void FixedUpdate() => Debug.Log("fixed");
    public void Update() => Debug.Log($"tick {++updates} {speed++} {Time.frameCount}");
    void OnClick() => enabled = false;
    void OnDisable() => Debug.Log("off");
    void OnDestroy() => Debug.Log("destroy");
    void OnInteract(GameObject who) => Debug.Log("interact " + who.name);
    void OnCollisionEnter(Collision hit) => Debug.Log("hit " + hit.collider.name);
    void OnCollisionExit(GameObject who) => Debug.Log("leave " + who.tag);
    void OnTriggerEnter(Collider trigger) => Debug.Log("trigger " + trigger.isTrigger);
    void OnTriggerExit() => Debug.Log("exit");
}

internal sealed class Peer : SomniumBehaviour
{
    public int points = 100;
    void Awake() => Debug.Log($"peer {points}");
    void OnEnable() => Debug.Log("peer-on");
    void Start() => Debug.Log("peer-start");
    void FixedUpdate() => Debug.Log("peer-fixed");
    void Update() => Debug.Log("peer-update");
    void LateUpdate() => Debug.Log("peer-late");
    void OnDisable() => Debug.Log("peer-off");
    void OnDestroy() => Debug.Log("peer-destroy");
}

public sealed class Fault : SomniumBehaviour
{
    void Update() => throw new InvalidOperationException("falha de exemplo");
    void LateUpdate() => Debug.Log("indevido");
    void OnDisable() => Debug.Log("isolado");
}

public sealed class Loop : SomniumBehaviour
{
    void OnEnable() => enabled = false;
    void OnDisable() => enabled = true;
}

public sealed class RemoveOnStart : SomniumBehaviour
{
    void Start() => Destroy(gameObject);
    void Update() => Debug.Log("indevido");
    void OnDisable() => Debug.Log("suspenso");
    void OnDestroy() => Debug.Log("destruído");
}
