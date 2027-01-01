// SPDX-License-Identifier: MIT
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;

[assembly: InternalsVisibleTo("Somnium.VM")]
[assembly: InternalsVisibleTo("Somnium.ApiTests")]

namespace Somnium;

internal static partial class Runtime
{
    internal static Func<string, string, string, double, double, double, string> Call { get; set; } =
        (_, _, _, _, _, _) => throw new InvalidOperationException("A ponte com a cena ainda não foi conectada.");

    private static readonly Dictionary<string, GameObject> Objects = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, ScriptType> Classes = new(StringComparer.Ordinal);
    private static List<ScriptInstance> current = [];
    private static readonly List<ScriptInstance> createdDuringSync = [];
    internal static string CurrentId = "";
    internal static bool Syncing { get; private set; }
    internal static ulong Step { get; private set; }
    internal static bool FrameEnded { get; private set; } = true;
    // Cenas sem tarefas mantêm apenas as travessias do ciclo de vida original.
    internal static int CoroutineCount, TimerCount;

    internal static void Load(byte[] assembly)
    {
        var classes = Assembly.Load(assembly).GetTypes()
            .Where(type => type.IsAssignableTo(typeof(SomniumBehaviour)) && !type.IsAbstract && !type.ContainsGenericParameters)
            .Select(type => new ScriptType(type)).ToArray();
        Reset();
        Classes.Clear();
        foreach (var info in classes) Classes.Add(info.Type.FullName!, info);
        if (classes.Any(info => info.WantsStay)) Host.Send("listenStay");
        if (classes.Any(info => info.WantsSpeed)) Host.Send("listenSpeed");
        foreach (var group in classes.GroupBy(info => info.Type.Name))
            if (group.Count() == 1) Classes.TryAdd(group.Key, group.First());
    }

    internal static GameObject? Reference(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (!Objects.TryGetValue(id, out var obj)) Objects.Add(id, obj = new GameObject(id, false));
        return obj;
    }

    // BindBatch já indexou os scripts pelo par de IDs. Uma referência ausente
    // não deve criar um GameObject nem consultar a ponte a cada sincronização.
    internal static SomniumBehaviour? EventTarget(string id, string component) =>
        Objects.TryGetValue(id, out var obj) && !obj.PendingDestroy && !obj.Removed &&
        obj.Instances.TryGetValue(component, out var instance) && instance.Present && !instance.Disposed
            ? instance.Script : null;

    internal static void Reset()
    {
        // Os callbacks finais ainda podem consultar outros objetos da cena.
        var all = Objects.Values.SelectMany(o => o.Instances.Values).ToArray();
        foreach (var instance in all) instance.Deactivate();
        foreach (var instance in all) instance.Dispose();
        foreach (var obj in Objects.Values) obj.Removed = true;
        UniversalAdditionalCameraData.ResetStacks();
        Objects.Clear();
        current.Clear();
        createdDuringSync.Clear();
        DestroyQueue.Clear();
        CurrentId = "";
        Step = 0;
        FrameEnded = true;
        CoroutineCount = TimerCount = 0;
        Physics.queriesHitTriggers = Physics2D.queriesHitTriggers = true;
        Time.Set(0, 0, 0);
    }

    internal static void Remove(string id)
    {
        if (!Objects.TryGetValue(id, out var obj)) return;
        var removed = obj.Instances.Values.ToArray();
        foreach (var instance in removed) instance.Deactivate();
        foreach (var instance in removed)
        {
            instance.Dispose();
            DestroyQueue.Remove(instance.Script);
        }
        UniversalAdditionalCameraData.Forget(obj);
        obj.Removed = true;
        Objects.Remove(id);
        DestroyQueue.Remove(obj);
        current.RemoveAll(instance => instance.Script.gameObject == obj);
    }

    internal static void Sync(string json)
    {
        using var doc = JsonDocument.Parse(json);
        createdDuringSync.Clear();
        Syncing = true;
        try
        {
            foreach (var old in current)
            {
                old.Present = false;
                old.Script.gameObject.Scripts.Clear();
            }
            var next = BindBatch(doc.RootElement);
            foreach (var old in current)
                if (!old.Present) old.Deactivate();
            current = next;
            foreach (var instance in current) instance.Awake();
        }
        finally { Syncing = false; }
        foreach (var instance in current) instance.Refresh();
        // Um Awake pode criar objetos após a fotografia da cena. Habilite-os agora,
        // mantendo o primeiro Start e a simulação regular para o próximo passo.
        foreach (var instance in createdDuringSync) instance.Refresh();
        createdDuringSync.Clear();
        UniversalAdditionalCameraData.FlushStacks();
    }

    private static List<ScriptInstance> BindBatch(JsonElement batch)
    {
        var bindings = new List<(ScriptInstance actor, JsonElement data)>();
        foreach (var entity in batch.EnumerateArray())
        {
            var obj = Reference(entity.GetProperty("id").GetString()!);
            if (obj == null) continue;
            obj.Suppressed = obj.PendingDestroy || entity.TryGetProperty("active", out var state) && !state.GetBoolean();
            // Uma instância criada por Instantiate/AddComponent já pode estar ligada
            // ao objeto, mas ainda não participa da lista do passo corrente.
            foreach (var bound in obj.Scripts) bound.Present = false;
            obj.Scripts.Clear();
            foreach (var component in entity.GetProperty("components").EnumerateArray())
            {
                var id = component.GetProperty("id").GetString()!;
                var name = component.GetProperty("className").GetString()!;
                if (!Classes.TryGetValue(name, out var type))
                {
                    Host.Send("error", obj.id, $"Componente C# ausente ou ambíguo — {name}");
                    continue;
                }
                if (type.Unique && obj.GetComponent(type.Type))
                {
                    Host.Send("error", obj.id, $"DisallowMultipleComponent — {name} já está presente.");
                    continue;
                }
                if (obj.Instances.TryGetValue(id, out var instance) && instance.Info != type)
                {
                    instance.Dispose();
                    obj.Instances.Remove(id);
                    instance = null;
                }
                if (instance == null)
                {
                    try
                    {
                        instance = new ScriptInstance(type, obj);
                        obj.Instances.Add(id, instance);
                    }
                    catch (Exception ex)
                    {
                        Report(obj.id, name + ".construtor", ex);
                        continue;
                    }
                }
                if (instance.Present)
                {
                    Host.Send("error", obj.id, $"ID de componente duplicado — {id}");
                    continue;
                }
                instance.Present = true;
                obj.Scripts.Add(instance);
                bindings.Add((instance, component));
            }
        }
        var actors = bindings.Select(b => b.actor).ToList();
        // Instale dependências após indexar os componentes explícitos. Uma referência
        // pode apontar para um componente criado por RequireComponent em outro objeto.
        for (int i = 0; i < actors.Count; i++)
        {
            var instance = actors[i];
            if (instance.CheckedRequirements) continue;
            instance.CheckedRequirements = true;
            var obj = instance.Script.gameObject;
            foreach (var required in instance.Info.Required)
            {
                if (obj.GetComponent(required)) continue;
                try
                {
                    if (required.IsSubclassOf(typeof(SomniumBehaviour))) actors.Add(Install(obj, required));
                    else Attach(obj, required);
                }
                catch (Exception ex) { Report(obj.id, instance.Info.Type.Name + ".RequireComponent", ex); }
            }
        }
        foreach (var (actor, data) in bindings) actor.Inspector.Apply(data);
        return actors.OrderBy(s => s.Info.Order).ToList();
    }

    internal static void Tick(double delta, double time, int frame)
    {
        Step++;
        FrameEnded = false;
        Time.Set(delta, time, frame);
        foreach (var instance in current) instance.Start();
        foreach (var instance in current)
            if (instance.Running) instance.Invoke(Hook.FixedUpdate);
        if (CoroutineCount > 0)
            foreach (var instance in current) instance.Resume(CoroutinePhase.Fixed);
        foreach (var instance in current)
            if (instance.Running) instance.Invoke(Hook.Update);
        if (TimerCount > 0)
            foreach (var instance in current) instance.DispatchTimers();
        if (CoroutineCount > 0)
            foreach (var instance in current) instance.Resume(CoroutinePhase.Update);
        DestroyDueObjects();
        UniversalAdditionalCameraData.FlushStacks();
    }

    internal static void Late()
    {
        foreach (var instance in current)
            if (instance.Running) instance.Invoke(Hook.LateUpdate);
        FrameEnded = true;
        if (CoroutineCount > 0)
            foreach (var instance in current) instance.Resume(CoroutinePhase.End);
        UniversalAdditionalCameraData.FlushStacks();
    }

    internal static void Event(string id, string kind, string otherId)
    {
        if (!Objects.TryGetValue(id, out var obj) || !Enum.TryParse<Hook>(kind, out var hook) ||
            hook is < Hook.OnClick or > Hook.OnTriggerExit2D) return;
        var other = Reference(otherId);
        foreach (var instance in obj.Scripts.ToArray())
        {
            if (!instance.Active) continue;
            instance.Start();
            if (instance.Running) instance.Invoke(hook, other);
        }
        UniversalAdditionalCameraData.FlushStacks();
    }

    internal static void Report(string id, string location, Exception error)
    {
        var cause = error.GetBaseException();
        Host.Send("error", id, $"{location} · {cause.GetType().Name} — {cause.Message}");
    }
}

internal enum Hook
{
    Awake, OnEnable, Start, FixedUpdate, Update, LateUpdate, OnDisable, OnDestroy,
    OnClick, OnInteract,
    OnCollisionEnter, OnCollisionStay, OnCollisionExit, OnTriggerEnter, OnTriggerStay, OnTriggerExit,
    OnCollisionEnter2D, OnCollisionStay2D, OnCollisionExit2D, OnTriggerEnter2D, OnTriggerStay2D, OnTriggerExit2D
}

internal sealed partial class ScriptType
{
    internal readonly Type Type;
    internal readonly int Order;
    internal readonly Type[] Required;
    internal readonly bool Unique;
    internal readonly ScriptField[] Fields;
    internal readonly ScriptField[] EventFields;
    private readonly Dictionary<Hook, MethodInfo> methods = new();
    internal bool WantsStay => methods.Keys.Any(k => k is Hook.OnCollisionStay or Hook.OnCollisionStay2D
        or Hook.OnTriggerStay or Hook.OnTriggerStay2D);
    internal bool WantsSpeed => methods.Values.Any(m => m.GetParameters() is [var p] &&
        (p.ParameterType == typeof(Collision) || p.ParameterType == typeof(Collision2D)));
    private const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    internal ScriptType(Type type)
    {
        Type = type;
        Order = type.GetCustomAttribute<DefaultExecutionOrder>()?.order ?? 0;
        Required = type.GetCustomAttributes<RequireComponent>().SelectMany(a => a.Types).Distinct().ToArray();
        Unique = type.IsDefined(typeof(DisallowMultipleComponent));
        Dictionary<string, ScriptField> fields = new(StringComparer.Ordinal);
        Dictionary<string, ScriptField> eventFields = new(StringComparer.Ordinal);
        for (var t = type; t != typeof(SomniumBehaviour) && t != null; t = t.BaseType)
        {
            foreach (var field in t.GetFields(Declared))
            {
                if (ScriptField.IsEvent(field)) eventFields.TryAdd(field.Name, new ScriptField(field));
                else if (ScriptField.SerializableValue(field)) fields.TryAdd(field.Name, new ScriptField(field));
            }
            foreach (var method in t.GetMethods(Declared))
            {
                if (!Enum.TryParse<Hook>(method.Name, out var hook) || method.IsGenericMethod ||
                    method.IsDefined(typeof(AsyncStateMachineAttribute))) continue;
                if (method.ReturnType != typeof(void) &&
                    !(hook == Hook.Start && method.ReturnType == typeof(IEnumerator))) continue;
                var parameters = method.GetParameters();
                if (parameters.Length == 0 || parameters.Length == 1 && Accepts(hook, parameters[0].ParameterType))
                    methods.TryAdd(hook, method);
            }
        }
        Fields = fields.Values.ToArray();
        // Os eventos têm instância própria em cada cópia. BindBatch remapeia seus
        // vínculos antes de Awake e Clone copia apenas os valores de Fields.
        EventFields = eventFields.Values.ToArray();
    }

    private static bool Accepts(Hook hook, Type parameter) =>
        hook >= Hook.OnInteract && parameter == typeof(GameObject) ||
        hook is >= Hook.OnCollisionEnter and <= Hook.OnCollisionExit && parameter == typeof(Collision) ||
        hook is >= Hook.OnTriggerEnter and <= Hook.OnTriggerExit && parameter == typeof(Collider) ||
        hook is >= Hook.OnCollisionEnter2D and <= Hook.OnCollisionExit2D && parameter == typeof(Collision2D) ||
        hook is >= Hook.OnTriggerEnter2D and <= Hook.OnTriggerExit2D && parameter == typeof(Collider2D);

    internal Delegate?[] Bind(SomniumBehaviour script)
    {
        // A reflexão termina aqui. Os passos de simulação usam delegados já vinculados.
        var result = new Delegate?[(int)Hook.OnTriggerExit2D + 1];
        foreach (var (hook, method) in methods)
        {
            var parameters = method.GetParameters();
            result[(int)hook] = method.ReturnType == typeof(IEnumerator) ? method.CreateDelegate<Func<IEnumerator>>(script)
                : parameters.Length == 0 ? method.CreateDelegate<Action>(script)
                : parameters[0].ParameterType == typeof(GameObject) ? method.CreateDelegate<Action<GameObject>>(script)
                : parameters[0].ParameterType == typeof(Collision) ? method.CreateDelegate<Action<Collision>>(script)
                : parameters[0].ParameterType == typeof(Collision2D) ? method.CreateDelegate<Action<Collision2D>>(script)
                : parameters[0].ParameterType == typeof(Collider2D) ? method.CreateDelegate<Action<Collider2D>>(script)
                : method.CreateDelegate<Action<Collider>>(script);
        }
        return result;
    }
}

internal sealed partial class ScriptInstance
{
    internal readonly ScriptType Info;
    internal readonly SomniumBehaviour Script;
    internal readonly Inspector Inspector;
    internal bool Present;
    internal bool CheckedRequirements;
    internal bool Active { get; private set; }
    internal bool Running => Active && started;
    private readonly Delegate?[] callbacks;
    private bool awakened, started, notifying, disposed, failed;
    internal bool Disposed => disposed;

    internal ScriptInstance(ScriptType info, GameObject owner)
    {
        Info = info;
        Script = (SomniumBehaviour)Activator.CreateInstance(info.Type, nonPublic: true)!;
        Script.Attach(owner);
        Script.Instance = this;
        callbacks = info.Bind(Script);
        foreach (var field in info.EventFields) field.InitializeEvent(Script);
        Inspector = new Inspector(Script, info.Fields, info.EventFields);
    }

    internal void Invoke(Hook hook, GameObject? other = null)
    {
        // Projetos anteriores usavam as mensagens sem sufixo nos dois modos.
        // Uma declaração 2D tem precedência sobre a equivalente genérica.
        if (hook >= Hook.OnCollisionEnter2D && callbacks[(int)hook] == null)
            hook = hook switch
            {
                Hook.OnCollisionEnter2D => Hook.OnCollisionEnter,
                Hook.OnCollisionStay2D => Hook.OnCollisionStay,
                Hook.OnCollisionExit2D => Hook.OnCollisionExit,
                Hook.OnTriggerEnter2D => Hook.OnTriggerEnter,
                Hook.OnTriggerStay2D => Hook.OnTriggerStay,
                _ => Hook.OnTriggerExit
            };
        var callback = callbacks[(int)hook];
        if (callback == null) return;
        var previous = Runtime.CurrentId;
        Runtime.CurrentId = Script.gameObject.id;
        try
        {
            switch (callback)
            {
                case Action action: action(); break;
                case Func<IEnumerator> start: Launch(start()); break;
                case Action<GameObject> action when other != null: action(other); break;
                case Action<Collision> action when other != null: action(new Collision(Script.gameObject, other, hook == Hook.OnCollisionExit)); break;
                case Action<Collision2D> action when other != null: action(new Collision2D(Script.gameObject, other, hook == Hook.OnCollisionExit2D)); break;
                case Action<Collider> action when other != null: action(other.QueryCollider()); break;
                case Action<Collider2D> action when other != null: action((Collider2D)other.QueryCollider()); break;
            }
        }
        catch (Exception ex)
        {
            failed = true;
            Runtime.Report(Script.gameObject.id, Info.Type.Name + "." + hook, ex);
            StopActivities();
            Script.enabled = false;
        }
        finally { Runtime.CurrentId = previous; }
    }

    internal void Awake()
    {
        if (awakened || disposed || Script.gameObject.Suppressed) return;
        awakened = true;
        Invoke(Hook.Awake);
    }

    internal void Start()
    {
        if (!Active || started) return;
        started = true;
        Invoke(Hook.Start);
    }

    internal void Refresh()
    {
        if (Script.gameObject.Suppressed) StopActivities();
        if (notifying || Runtime.Syncing) return;
        notifying = true;
        try
        {
            // OnEnable e OnDisable também podem alterar enabled. Evita recursão e alternância infinita.
            for (var changes = 0; ; changes++)
            {
                bool next = Present && awakened && !disposed && !failed && !Script.gameObject.Suppressed && Script.enabled;
                if (next == Active) break;
                if (changes >= 16)
                {
                    failed = true;
                    Active = false;
                    StopActivities();
                    Script.enabled = false;
                    Host.Send("error", Script.gameObject.id,
                        $"{Info.Type.Name} · Alternância sem fim entre OnEnable e OnDisable. Componente desativado.");
                    break;
                }
                Active = next;
                Invoke(next ? Hook.OnEnable : Hook.OnDisable);
            }
        }
        finally { notifying = false; }
    }

    internal void Deactivate()
    {
        Present = false;
        StopActivities();
        if (!Active) return;
        Active = false;
        Invoke(Hook.OnDisable);
    }

    internal void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Deactivate();
        if (awakened) Invoke(Hook.OnDestroy);
    }
}
