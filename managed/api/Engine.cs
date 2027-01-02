// SPDX-License-Identifier: MIT
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Somnium;

[AttributeUsage(AttributeTargets.Field)]
public sealed class SerializeField : Attribute;

[AttributeUsage(AttributeTargets.Field)]
public sealed class HideInInspector : Attribute;

[AttributeUsage(AttributeTargets.Field)]
public sealed class RangeAttribute(float min, float max) : Attribute
{
    public float min { get; } = min;
    public float max { get; } = max;
}

[AttributeUsage(AttributeTargets.Field)]
public sealed class HeaderAttribute(string header) : Attribute
{
    public string header { get; } = header;
}

[AttributeUsage(AttributeTargets.Field)]
public sealed class TooltipAttribute(string tooltip) : Attribute
{
    public string tooltip { get; } = tooltip;
}

// Único ponto de conversão entre a representação textual da VM e os tipos do jogo.
internal static class Host
{
    internal static string Send(string op, string id = "", string text = "", double x = 0, double y = 0, double z = 0)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z))
            throw new ArgumentException($"A operação {op} exige números finitos.");
        return Runtime.Call(op, id, text ?? "", x, y, z) ?? "";
    }

    internal static bool Flag(string value) => value is "1" or "true";
    internal static double Number(ReadOnlySpan<char> value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && double.IsFinite(n) ? n : 0;
    internal static Vector3 Vector(ReadOnlySpan<char> value)
    {
        Span<Range> parts = stackalloc Range[3];
        if (value.Split(parts, ',') != 3) return default;
        return new((float)Number(value[parts[0]]), (float)Number(value[parts[1]]), (float)Number(value[parts[2]]));
    }
}

public sealed partial class GameObject : Object
{
    internal GameObject(string id, bool register)
    {
        if (id.Length == 0) throw new InvalidOperationException("Não foi possível criar o objeto na cena.");
        this.id = id;
        transform = new Transform(this);
        if (register) Runtime.Register(this);
    }
    public GameObject(string name = "New Game Object") : this(Host.Send("unity:new", Runtime.CurrentId, name), true) { }

    internal readonly Dictionary<string, ScriptInstance> Instances = new(StringComparer.Ordinal);
    internal readonly List<ScriptInstance> Scripts = [];
    private readonly Dictionary<Type, Component> native = [];
    internal void RefreshLight() => native.Remove(typeof(Light));
    internal bool Removed, Suppressed, PendingDestroy;

    internal string Send(string op, string text = "", double x = 0, double y = 0, double z = 0)
    {
        if (Removed) throw new InvalidOperationException($"O objeto {id} já foi destruído ou saiu da cena.");
        return Host.Send(op, id, text, x, y, z);
    }

    public string id { get; }
    public Transform transform { get; }
    public override string name { get => Send("name"); set => Send("setName", value); }
    public Scene scene => new(Send("unity:scene"));
    public string tag { get => Send("tag"); set => Send("setTag", value); }
    public bool exists => !Removed && Host.Flag(Send("exists"));
    public bool activeSelf => !Removed && Host.Flag(Send("active"));
    public bool activeInHierarchy => !Removed && Host.Flag(Send("activeInHierarchy"));
    public bool CompareTag(string tag) => this.tag == tag;
    public override string ToString() => Removed ? $"(destruído {id})" : name;

    public static GameObject? Find(string nameOrId) =>
        string.IsNullOrEmpty(nameOrId) ? null : Runtime.Reference(Host.Send("find", text: nameOrId)) ??
        (nameOrId.Contains('/') ? FindActive(nameOrId) : null);

    public static GameObject? FindActive(string name) =>
        string.IsNullOrEmpty(name) ? null : Runtime.Reference(Host.Send("unity:find", text: name));

    public static GameObject? FindGameObjectWithTag(string tag) => FindWithTag(tag);

    public static GameObject? FindWithTag(string tag) =>
        Runtime.Reference(Host.Send("query", "tag", tag ?? throw new ArgumentNullException(nameof(tag))));

    public static GameObject[] FindGameObjectsWithTag(string tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        string ids = Host.Send("query", "tags", tag);
        return ids.Length == 0 ? [] : Array.ConvertAll(ids.Split(','), id => Runtime.Reference(id)!);
    }

    public void SetActive(bool active)
    {
        if (PendingDestroy) return;
        Send(active ? "enable" : "disable");
        ApplyActivity(active, false);
    }

    public void Destroy()
    {
        if (Removed || PendingDestroy) return;
        Send("destroy");
        ApplyActivity(false, true);
    }

    internal void ApplyActivity(bool active, bool destroying)
    {
        // Um pai desativado por um script também interrompe os filhos neste mesmo passo.
        var branch = Hierarchy(false, true).ToArray();
        foreach (var obj in branch)
        {
            obj.PendingDestroy |= destroying;
            obj.Suppressed = !active || obj.PendingDestroy || !obj.activeInHierarchy;
        }
        foreach (var obj in branch)
            foreach (var instance in obj.Scripts.ToArray())
            {
                if (!obj.Suppressed) instance.Awake();
                instance.Refresh();
            }
    }

    public T? GetComponent<T>() where T : class => GetComponent(typeof(T)) as T;
    public Component? GetComponent(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (Removed) return null;
        if (type.IsInstanceOfType(transform)) return transform;
        if (type.IsInterface || typeof(SomniumBehaviour).IsAssignableFrom(type) || type == typeof(Behaviour))
        {
            foreach (var instance in Scripts)
                if (type.IsInstanceOfType(instance.Script)) return instance.Script;
            return null;
        }
        var nativePart = Native(type);
        return type.IsInstanceOfType(nativePart) ? nativePart : null;
    }

    public bool TryGetComponent<T>([NotNullWhen(true)] out T? component) where T : class
    {
        component = GetComponent<T>();
        return component != null;
    }

    public T[] GetComponents<T>() where T : class => GetComponents(typeof(T)).Cast<T>().ToArray();
    public Component[] GetComponents(Type requested)
    {
        ArgumentNullException.ThrowIfNull(requested);
        if (Removed) return [];
        List<Component> result = [];
        if (requested.IsInstanceOfType(transform)) result.Add(transform);
        foreach (var type in BuiltIns.Keys)
            if ((requested.IsAssignableFrom(type) || type.IsAssignableFrom(requested)) &&
                Native(type) is { } part && requested.IsInstanceOfType(part)) result.Add(part);
        foreach (var instance in Scripts)
            if (requested.IsInstanceOfType(instance.Script)) result.Add(instance.Script);
        return result.ToArray();
    }

    public T? GetComponentInParent<T>(bool includeInactive = false) where T : class =>
        Hierarchy(true, includeInactive).Select(o => o.GetComponent<T>()).FirstOrDefault(c => c != null);
    public T? GetComponentInChildren<T>(bool includeInactive = false) where T : class =>
        Hierarchy(false, includeInactive).Select(o => o.GetComponent<T>()).FirstOrDefault(c => c != null);
    public T[] GetComponentsInParent<T>(bool includeInactive = false) where T : class =>
        Hierarchy(true, includeInactive).SelectMany(o => o.GetComponents<T>()).ToArray();
    public T[] GetComponentsInChildren<T>(bool includeInactive = false) where T : class =>
        Hierarchy(false, includeInactive).SelectMany(o => o.GetComponents<T>()).ToArray();

    internal string[] ChildIds() => Send("children").Split(',', StringSplitOptions.RemoveEmptyEntries);

    private IEnumerable<GameObject> Hierarchy(bool ancestors, bool includeInactive)
    {
        if (Removed) yield break;
        var seen = new HashSet<GameObject>();
        var pending = new Stack<GameObject>();
        pending.Push(this);
        while (pending.TryPop(out var obj))
        {
            if (!seen.Add(obj)) continue;
            if (ancestors)
            {
                if (obj == this || includeInactive || obj.activeInHierarchy) yield return obj;
                if (obj.transform.parent is { } parent) pending.Push(parent.gameObject);
            }
            else
            {
                // A raiz consultada define o início da busca, mesmo quando está inativa.
                // Um filho desativado exclui seu ramo inteiro da consulta padrão.
                if (obj != this && !includeInactive && !obj.activeSelf) continue;
                yield return obj;
                var children = obj.ChildIds();
                for (int i = children.Length - 1; i >= 0; i--) pending.Push(Runtime.Reference(children[i])!);
            }
        }
    }

    private static readonly Dictionary<Type, (string key, Func<GameObject, Component> create)> BuiltIns = new()
    {
        [typeof(Rigidbody)] = ("rigidbody", o => Host.Flag(o.Send("has", "body2d")) ? new Rigidbody2D(o) : new Rigidbody(o)),
        [typeof(HingeJoint)] = ("hinge3d", o => new HingeJoint(o)),
        [typeof(HingeJoint2D)] = ("hinge2d", o => new HingeJoint2D(o)),
        [typeof(Collider)] = ("collider", o => o.CreateCollider()),
        [typeof(Renderer)] = ("mesh", o => Host.Flag(o.Send("has", "sprite")) ? new SpriteRenderer(o) : new MeshRenderer(o)),
        [typeof(AudioSource)] = ("sound", o => new AudioSource(o)),
        [typeof(Animator)] = ("animator", o => new Animator(o)),
        [typeof(UIElement)] = ("ui", o => new UIElement(o)),
        [typeof(Light)] = ("light", o => o.Send("unity:light", "type") is "4" or "5" ? new Light2D(o) : new Light(o)),
        [typeof(Camera)] = ("camera", o => new Camera(o)),
        [typeof(Volume)] = ("volume", o => new Volume(o)),
        [typeof(UniversalAdditionalCameraData)] = ("urp", o => new UniversalAdditionalCameraData(o)),
        [typeof(HDAdditionalCameraData)] = ("hdrp", o => new HDAdditionalCameraData(o))
    };

    private Component? Native(Type type)
    {
        // O tipo concreto e a classe base remetem ao mesmo componente da cena.
        if (type.IsSubclassOf(typeof(Collider))) type = typeof(Collider);
        else if (type.IsSubclassOf(typeof(Rigidbody))) type = typeof(Rigidbody);
        else if (type == typeof(Joint)) type = typeof(HingeJoint);
        else if (type == typeof(Joint2D) || type == typeof(AnchoredJoint2D)) type = typeof(HingeJoint2D);
        else if (type.IsSubclassOf(typeof(Renderer))) type = typeof(Renderer);
        else if (type == typeof(Light2D)) type = typeof(Light);
        if (native.TryGetValue(type, out var value)) return value;
        if (!BuiltIns.TryGetValue(type, out var info)) return null;
        bool present = info.key switch
        {
            "urp" or "hdrp" => Send("unity:pipeline") == info.key,
            "volume" => Host.Flag(Send("unity:volume", "present")),
            "hinge3d" => Host.Flag(Send("hinge", "is3D")),
            "hinge2d" => Host.Flag(Send("hinge", "is2D")),
            _ => Host.Flag(Send("has", info.key))
        };
        if (!present) return null;
        return native[type] = info.create(this);
    }

    private Collider CreateCollider(string? kind = null) => (kind ?? Send("bodyKind")) switch
    {
        "circle" => new CircleCollider2D(this),
        "capsule2d" => new CapsuleCollider2D(this),
        "capsule" => new CapsuleCollider(this),
        "box2d" => new BoxCollider2D(this),
        "tiles2d" => new Collider2D(this),
        "sphere" => new SphereCollider(this),
        "mesh" => new MeshCollider(this),
        "terrain" => new TerrainCollider(this),
        "box" => new BoxCollider(this),
        _ => new Collider(this)
    };

    // Uma consulta física já confirmou a presença deste colisor.
    internal Collider QueryCollider(string? kind = null)
    {
        if (!native.TryGetValue(typeof(Collider), out var part))
            native[typeof(Collider)] = part = CreateCollider(kind);
        return (Collider)part;
    }
}

public abstract partial class Component : Object
{
    private GameObject? owner;
    private protected Component(GameObject? owner = null) => this.owner = owner;
    internal void Attach(GameObject target) => owner = target;
    public GameObject gameObject => owner ?? throw new InvalidOperationException(
        "Acesse o objeto a partir de Awake. O construtor ainda não tem um objeto associado.");
    public Transform transform => gameObject.transform;
    public override string name { get => gameObject.name; set => gameObject.name = value; }
    public string tag { get => gameObject.tag; set => gameObject.tag = value; }
    public bool CompareTag(string tag) => gameObject.CompareTag(tag);
    public T? GetComponent<T>() where T : class => gameObject.GetComponent<T>();
    public T[] GetComponents<T>() where T : class => gameObject.GetComponents<T>();
    public T? GetComponentInParent<T>(bool includeInactive = false) where T : class =>
        gameObject.GetComponentInParent<T>(includeInactive);
    public T? GetComponentInChildren<T>(bool includeInactive = false) where T : class =>
        gameObject.GetComponentInChildren<T>(includeInactive);
    public T[] GetComponentsInParent<T>(bool includeInactive = false) where T : class =>
        gameObject.GetComponentsInParent<T>(includeInactive);
    public T[] GetComponentsInChildren<T>(bool includeInactive = false) where T : class =>
        gameObject.GetComponentsInChildren<T>(includeInactive);
    public bool TryGetComponent<T>([NotNullWhen(true)] out T? component) where T : class =>
        gameObject.TryGetComponent(out component);
}

public abstract class Behaviour : Component
{
    internal ScriptInstance? Instance;
    private bool isEnabled = true;
    public bool enabled
    {
        get => isEnabled;
        set
        {
            if (value == isEnabled) return;
            isEnabled = value;
            Instance?.Refresh();
        }
    }
    public bool isActiveAndEnabled => Instance?.Active == true;
}

public abstract partial class SomniumBehaviour : Behaviour
{
    public static void print(object? message) => Debug.Log(message);
}

public enum Space { World, Self }

public sealed partial class Transform : Component
{
    internal Transform(GameObject owner) : base(owner) { }
    public Transform? parent
    {
        get => Runtime.Reference(gameObject.Send("parent"))?.transform;
        set => SetParent(value);
    }
    public int childCount => gameObject.ChildIds().Length;
    public Transform GetChild(int index)
    {
        var children = gameObject.ChildIds();
        if ((uint)index >= children.Length) throw new ArgumentOutOfRangeException(nameof(index), "Índice de filho inválido.");
        return Runtime.Reference(children[index])!.transform;
    }
    public Transform? Find(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        var node = this;
        foreach (string part in path.Split('/'))
        {
            node = node.gameObject.ChildIds().Select(id => Runtime.Reference(id)!.transform)
                .FirstOrDefault(child => child.name == part);
            if (node == null) return null;
        }
        return node;
    }
    public Vector3 position { get => Read("position"); set => Write("setPosition", value, "transform"); }
    public Vector3 rotation { get => Read("rotation"); set => Write("setRotation", value, "transform"); }
    public Vector3 eulerAngles { get => rotation; set => rotation = value; }
    public Vector3 localScale { get => Read("scale"); set => Write("setScale", value); }
    public Vector3 forward => TransformDirection(Vector3.forward);
    public Vector3 right => TransformDirection(Vector3.right);
    public Vector3 up => TransformDirection(Vector3.up);
    public void Translate(Vector3 delta, Space relativeTo = Space.World) =>
        Write("move", relativeTo == Space.Self ? TransformDirection(delta) : delta, "transform");
    public void Translate(float x, float y, float z = 0, Space relativeTo = Space.World) =>
        Translate(new(x, y, z), relativeTo);
    public void Rotate(Vector3 degrees) => Write("rotate", degrees, "transform");
    public void Rotate(float x, float y, float z) => Rotate(new(x, y, z));

    public Vector3 TransformDirection(Vector3 direction)
    {
        // Mesmo produto YXZ usado pelo renderizador. A transformação em Z atua primeiro.
        var r = rotation * Mathf.Deg2Rad;
        var (sz, cz) = MathF.SinCos(r.z);
        var (sx, cx) = MathF.SinCos(r.x);
        var (sy, cy) = MathF.SinCos(r.y);
        float x = cz * direction.x - sz * direction.y;
        float y = sz * direction.x + cz * direction.y;
        float z = sx * y + cx * direction.z;
        return new(cy * x + sy * z, cx * y - sx * direction.z, -sy * x + cy * z);
    }

    private Vector3 Read(string key) => Host.Vector(gameObject.Send(key));
    private void Write(string key, Vector3 v, string source = "") => gameObject.Send(key, source, v.x, v.y, v.z);
}

public partial class Collider : Component
{
    internal Collider(GameObject owner) : base(owner) { }
    public bool isTrigger
    {
        get => Host.Flag(gameObject.Send("trigger"));
        set => gameObject.Send("bodySet", "sensor", value ? 1 : 0);
    }
    public Rigidbody? attachedRigidbody => GetComponent<Rigidbody>();
}

public sealed partial class Collision
{
    internal Collision(GameObject self, GameObject other, bool ended = false)
    {
        gameObject = other;
        thisGameObject = self;
        points = ended ? [] : ContactReader.Points(self, other);
        foreach (var pt in points)
        {
            impulse += pt.impulse;
            unityImpulse += pt.unityImpulse;
        }
        relativeVelocity = Host.Vector(self.Send("relativeVelocity", other.id));
        ReadOnlySpan<char> speeds = self.Send("impactSpeeds", other.id);
        Span<Range> ranges = stackalloc Range[4];
        if (speeds.Split(ranges, '|') == 4)
        {
            thisLinearVelocity = Host.Vector(speeds[ranges[0]]);
            linearVelocity = Host.Vector(speeds[ranges[1]]);
            thisAngularVelocity = Host.Vector(speeds[ranges[2]]);
            angularVelocity = Host.Vector(speeds[ranges[3]]);
        }
    }
    public GameObject gameObject { get; }
    public Transform transform => gameObject.transform;
    public Vector3 relativeVelocity { get; }
    public Collider collider => gameObject.QueryCollider();
    public Rigidbody? rigidbody => gameObject.GetComponent<Rigidbody>();
}

public partial class Rigidbody : Component
{
    internal Rigidbody(GameObject owner) : base(owner) { }
    public Vector3 velocity
    {
        get => Host.Vector(gameObject.Send("getVelocity"));
        set => gameObject.Send("velocity", "", value.x, value.y, value.z);
    }
    public Vector3 linearVelocity { get => velocity; set => velocity = value; }
    public Vector3 position { get => transform.position; set => transform.position = value; }
    public bool isGrounded => Host.Flag(gameObject.Send("grounded"));
    public void AddImpulse(Vector3 impulse) => gameObject.Send("impulse", "", impulse.x, impulse.y, impulse.z);
    // Os projetos Somnium usam esta sobrecarga como aceleração desde a primeira versão.
    public void AddForce(Vector3 acceleration) => AddForce(acceleration, ForceMode.Acceleration);
    public void MovePosition(Vector3 target) => gameObject.Send("movePosition", "", target.x, target.y, target.z);
}

public partial class Renderer : Component
{
    internal Renderer(GameObject owner) : base(owner) { }
    public float opacity
    {
        get => (float)Host.Number(gameObject.Send("opacity"));
        set => gameObject.Send("setOpacity", x: Mathf.Clamp01(value));
    }
    public Color color
    {
        get
        {
            var value = Color.FromHex(gameObject.Send("color"));
            value.a = opacity;
            return value;
        }
        set
        {
            gameObject.Send("setColor", value.ToHex());
            opacity = value.a;
        }
    }
}

public partial class Light : Component
{
    internal Light(GameObject owner) : base(owner) { }
    public float intensity
    {
        get => (float)Host.Number(gameObject.Send("intensity"));
        set => gameObject.Send("setIntensity", x: Mathf.Clamp(value, 0, 1e5f));
    }
}

public sealed partial class Camera : Component
{
    internal Camera(GameObject owner) : base(owner) { }
    public static Camera? main => Runtime.Reference(Host.Send("unity:camera"))?.GetComponent<Camera>();
    public bool IsAimingAt(GameObject target, float range = 100) => Game.IsAimingAt(target.id, range);
}

public sealed class UIElement : Component
{
    internal UIElement(GameObject owner) : base(owner) { }
    public string text { get => gameObject.Send("uiText"); set => gameObject.Send("setUIText", value); }
}

public sealed class AudioSource : Component
{
    internal AudioSource(GameObject owner) : base(owner) { }
    public void Play() => gameObject.Send("sound");
    public void Stop() => gameObject.Send("stopSound");
}

public sealed partial class Animator : Component
{
    internal Animator(GameObject owner) : base(owner) { }
    public void Play() => gameObject.Send("animate");
}
