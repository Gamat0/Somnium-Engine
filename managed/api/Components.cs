// SPDX-License-Identifier: MIT
using System.Text.Json;

namespace Somnium;

[AttributeUsage(AttributeTargets.Class)]
public sealed class DefaultExecutionOrder(int order) : Attribute
{
    public int order { get; } = order;
}

[AttributeUsage(AttributeTargets.Class)]
public sealed class DisallowMultipleComponent : Attribute;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class RequireComponent(Type requiredComponent, Type? requiredComponent2 = null, Type? requiredComponent3 = null)
    : Attribute
{
    internal IEnumerable<Type> Types => new[] { requiredComponent, requiredComponent2, requiredComponent3 }.OfType<Type>();
}

[AttributeUsage(AttributeTargets.Field)]
public sealed class MinAttribute(float min) : Attribute
{
    public float min { get; } = min;
}

[AttributeUsage(AttributeTargets.Field, AllowMultiple = true)]
public sealed class FormerlySerializedAsAttribute(string oldName) : Attribute
{
    public string oldName { get; } = oldName;
}

internal static partial class Runtime
{
    internal static void Register(GameObject obj) => Objects.Add(obj.id, obj);
    private static int creationDepth;

    internal static Component Attach(GameObject obj, Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (obj.PendingDestroy || obj.Removed || creationDepth >= 32 || !type.IsSubclassOf(typeof(Component)) ||
            type.IsAbstract || type.ContainsGenericParameters)
            throw new InvalidOperationException($"Não foi possível anexar {type.Name}.");
        if (!type.IsSubclassOf(typeof(SomniumBehaviour)))
        {
            if (!Host.Flag(obj.Send("unity:native", type.Name)) || obj.GetComponent(type) is not { } part)
                throw new NotSupportedException($"Não é possível adicionar {type.Name} a {obj.name} nesta cena.");
            return part;
        }
        if (!Classes.TryGetValue(type.FullName!, out var info) || info.Type != type)
            throw new InvalidOperationException("Script ausente na compilação do jogo.");
        if (info.Unique && obj.GetComponent(type))
            throw new InvalidOperationException($"Já existe um componente {type.Name}.");
        ++creationDepth;
        try
        {
            foreach (var required in info.Required)
                if (!obj.GetComponent(required)) Attach(obj, required);
            var instance = Install(obj, type);
            instance.CheckedRequirements = true;
            if (Syncing) createdDuringSync.Add(instance);
            instance.Awake();
            instance.Refresh();
            return instance.Script;
        }
        finally { --creationDepth; }
    }

    private static ScriptInstance Install(GameObject obj, Type type)
    {
        if (type.FullName == null || !Classes.TryGetValue(type.FullName, out var info) || info.Type != type)
            throw new InvalidOperationException("Script ausente na compilação do jogo.");
        var instance = new ScriptInstance(info, obj);
        string key = obj.Send("unity:attach", type.FullName);
        if (key.Length == 0) throw new InvalidOperationException("Não foi possível anexar o componente.");
        obj.Instances.Add(key, instance);
        obj.Scripts.Add(instance);
        obj.Suppressed = !obj.activeInHierarchy;
        instance.Present = true;
        instance.Inspector.InitiallyEnabled();
        return instance;
    }

    internal static void Detach(SomniumBehaviour script)
    {
        var obj = script.gameObject;
        var instance = script.Instance;
        if (instance == null || instance.Disposed || obj.PendingDestroy) return;
        var key = obj.Instances.FirstOrDefault(pair => pair.Value == instance).Key;
        if (key == null || !Host.Flag(obj.Send("unity:detach", key))) return;
        obj.Instances.Remove(key);
        obj.Scripts.Remove(instance);
        DestroyQueue.Remove(script);
        instance.Dispose();
    }

    internal static T Clone<T>(T original, Vector3? position, Quaternion? rotation, Transform? parent, bool world)
        where T : Object
    {
        if (original == null || creationDepth >= 32) throw new InvalidOperationException("Origem ausente ou clonagem recursiva.");
        var source = original as GameObject ?? ((Component)(Object)original).gameObject;
        var from = source.transform;
        var pos = position ?? (world ? from.worldPosition : from.localPosition);
        var rot = rotation ?? (world ? from.worldRotation : from.localRotation);
        var scale = world && from.parent != null ? from.lossyScale : from.localScale;
        UniversalAdditionalCameraData.FlushStacks();
        string json = source.Send("unity:clone");
        if (json.Length == 0) throw new InvalidOperationException("Não foi possível instanciar o objeto na cena.");
        using var data = JsonDocument.Parse(json);
        var root = Reference(data.RootElement[0].GetProperty("id").GetString()!)!;
        ++creationDepth;
        try
        {
            var target = root.transform;
            target.SetLocalPositionAndRotation(pos, rot);
            target.localScale = scale;
            if (parent != null) target.SetParent(parent, world);
            var copies = new Dictionary<Object, Object>();
            var actors = BindBatch(data.RootElement);
            foreach (var row in data.RootElement.EnumerateArray())
            {
                var before = Reference(row.GetProperty("original").GetString()!)!;
                var after = Reference(row.GetProperty("id").GetString()!)!;
                after.Suppressed = !after.activeInHierarchy;
                copies[before] = after;
                for (int i = 0; i < Math.Min(before.Scripts.Count, after.Scripts.Count); ++i)
                    if (before.Scripts[i].Info == after.Scripts[i].Info)
                        copies[before.Scripts[i].Script] = after.Scripts[i].Script;
            }
            Object? Remap(Object value)
            {
                if (copies.TryGetValue(value, out var copy)) return copy;
                if (value is Component c && copies.TryGetValue(c.gameObject, out var other))
                    return ((GameObject)other).GetComponent(value.GetType());
                return value;
            }
            // O estado serializável atual pode ter mudado desde o preenchimento do Inspetor.
            foreach (var (before, after) in copies)
            {
                if (before is not SomniumBehaviour { Instance: { } old } a || after is not SomniumBehaviour b) continue;
                b.enabled = a.enabled;
                foreach (var field in old.Info.Fields)
                {
                    var value = field.Read(a);
                    field.Write(b, value is Object reference ? Remap(reference) : value);
                }
            }
            var result = Remap(original) as T ?? throw new InvalidOperationException("Componente ausente na cópia.");
            if (Syncing) createdDuringSync.AddRange(actors);
            foreach (var actor in actors) actor.Awake();
            foreach (var actor in actors) actor.Refresh();
            return result;
        }
        catch
        {
            root.Destroy();
            throw;
        }
        finally { --creationDepth; }
    }
}
