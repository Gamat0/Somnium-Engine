// SPDX-License-Identifier: MIT
using System.Diagnostics.CodeAnalysis;

namespace Somnium;

public enum FindObjectsInactive { Exclude, Include }
public enum FindObjectsSortMode { None, InstanceID }

public abstract class Object
{
    private static int sequence;
    private readonly int instanceId = ++sequence;
    private protected Object() { }
    public abstract string name { get; set; }
    public int GetInstanceID() => instanceId;
    internal bool Dead => this switch
    {
        GameObject obj => obj.Removed,
        Component c => c.OwnerRemoved || c is Behaviour { Instance.Disposed: true },
        _ => false
    };
    public static implicit operator bool([NotNullWhen(true)] Object? target) => target is { Dead: false };
    public static bool operator ==(Object? a, Object? b) =>
        ReferenceEquals(a, b) || (a is null && b!.Dead) || (b is null && a!.Dead);
    public static bool operator !=(Object? a, Object? b) => !(a == b);
    public override bool Equals(object? other) => ReferenceEquals(this, other) || (other is null && Dead);
    public override int GetHashCode() => instanceId;

    public static void Destroy(Object? obj, float t = 0)
    {
        if (obj == null) return;
        if (!float.IsFinite(t)) throw new ArgumentOutOfRangeException(nameof(t));
        if (obj is not GameObject and not SomniumBehaviour)
            throw new NotSupportedException("Destroy aceita o GameObject ou uma instância de script C#.");
        if (t > 0) Runtime.DestroyLater(obj, t);
        else if (obj is GameObject owner) owner.Destroy();
        else Runtime.Detach((SomniumBehaviour)obj);
    }

    public static GameObject? Instantiate(string prefab, Vector3 position) => Game.Spawn(prefab, position);
    public static T Instantiate<T>(T original) where T : Object => Runtime.Clone(original, null, null, null, true);
    public static T Instantiate<T>(T original, Transform? parent, bool instantiateInWorldSpace = false) where T : Object =>
        Runtime.Clone(original, null, null, parent, instantiateInWorldSpace);
    public static T Instantiate<T>(T original, Vector3 position, Quaternion rotation, Transform? parent = null)
        where T : Object => Runtime.Clone(original, position, rotation, parent, true);

    public static T[] FindObjectsByType<T>(FindObjectsSortMode sortMode = FindObjectsSortMode.None)
        where T : Object => FindObjectsByType<T>(FindObjectsInactive.Exclude, sortMode);
    public static T[] FindObjectsByType<T>(FindObjectsInactive findObjectsInactive, FindObjectsSortMode sortMode = FindObjectsSortMode.None)
        where T : Object => FindObjectsByType(typeof(T), findObjectsInactive, sortMode).Cast<T>().ToArray();
    public static Object[] FindObjectsByType(Type type, FindObjectsSortMode sortMode) =>
        FindObjectsByType(type, FindObjectsInactive.Exclude, sortMode);
    public static Object[] FindObjectsByType(Type type, FindObjectsInactive findObjectsInactive, FindObjectsSortMode sortMode)
    {
        ArgumentNullException.ThrowIfNull(type);
        var ids = Host.Send("unity:objects", x: (int)findObjectsInactive);
        List<Object> result = [];
        foreach (var id in ids.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var obj = Runtime.Reference(id)!;
            if (type.IsInstanceOfType(obj)) result.Add(obj);
            if (type != typeof(GameObject)) result.AddRange(obj.GetComponents(type));
        }
        if (sortMode == FindObjectsSortMode.InstanceID) result.Sort((a,b) => a.instanceId.CompareTo(b.instanceId));
        return result.ToArray();
    }
    public static T? FindFirstObjectByType<T>(FindObjectsInactive findObjectsInactive = FindObjectsInactive.Exclude)
        where T : Object => FindObjectsByType<T>(findObjectsInactive, FindObjectsSortMode.InstanceID).FirstOrDefault();
    public static T? FindAnyObjectByType<T>(FindObjectsInactive findObjectsInactive = FindObjectsInactive.Exclude)
        where T : Object => FindObjectsByType<T>(findObjectsInactive).FirstOrDefault();
    public static T[] FindObjectsOfType<T>(bool includeInactive = false) where T : Object =>
        FindObjectsByType<T>(includeInactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude,
            FindObjectsSortMode.InstanceID);
    public static T? FindObjectOfType<T>(bool includeInactive = false) where T : Object =>
        FindObjectsOfType<T>(includeInactive).FirstOrDefault();
}

public sealed partial class GameObject
{
    public T AddComponent<T>() where T : Component => (T)AddComponent(typeof(T));
    public Component AddComponent(Type componentType) => Runtime.Attach(this, componentType);
    public bool TryGetComponent(Type type, [NotNullWhen(true)] out Component? component) =>
        (component = GetComponent(type)) != null;
    public Component? GetComponentInChildren(Type type, bool includeInactive = false) =>
        Hierarchy(false, includeInactive).Select(o => o.GetComponent(type)).FirstOrDefault(c => c != null);
    public Component? GetComponentInParent(Type type, bool includeInactive = false) =>
        Hierarchy(true, includeInactive).Select(o => o.GetComponent(type)).FirstOrDefault(c => c != null);
    public Component[] GetComponentsInChildren(Type type, bool includeInactive = false) =>
        Hierarchy(false, includeInactive).SelectMany(o => o.GetComponents(type)).ToArray();
    public Component[] GetComponentsInParent(Type type, bool includeInactive = false) =>
        Hierarchy(true, includeInactive).SelectMany(o => o.GetComponents(type)).ToArray();
    public void GetComponents<T>(List<T> results) where T : class => Fill(results, GetComponents<T>());
    public void GetComponentsInChildren<T>(List<T> results) where T : class => GetComponentsInChildren(false, results);
    public void GetComponentsInChildren<T>(bool includeInactive, List<T> results) where T : class =>
        Fill(results, GetComponentsInChildren<T>(includeInactive));
    public void GetComponentsInParent<T>(List<T> results) where T : class => GetComponentsInParent(false, results);
    public void GetComponentsInParent<T>(bool includeInactive, List<T> results) where T : class =>
        Fill(results, GetComponentsInParent<T>(includeInactive));
    private static void Fill<T>(List<T> results, T[] values)
    {
        ArgumentNullException.ThrowIfNull(results);
        results.Clear();
        results.AddRange(values);
    }
}

public abstract partial class Component
{
    internal bool OwnerRemoved => owner?.Removed == true;
    public Component? GetComponent(Type type) => gameObject.GetComponent(type);
    public Component[] GetComponents(Type type) => gameObject.GetComponents(type);
    public bool TryGetComponent(Type type, [NotNullWhen(true)] out Component? component) =>
        gameObject.TryGetComponent(type, out component);
    public Component? GetComponentInChildren(Type type, bool includeInactive = false) =>
        gameObject.GetComponentInChildren(type, includeInactive);
    public Component? GetComponentInParent(Type type, bool includeInactive = false) =>
        gameObject.GetComponentInParent(type, includeInactive);
    public Component[] GetComponentsInChildren(Type type, bool includeInactive = false) =>
        gameObject.GetComponentsInChildren(type, includeInactive);
    public Component[] GetComponentsInParent(Type type, bool includeInactive = false) =>
        gameObject.GetComponentsInParent(type, includeInactive);
    public void GetComponents<T>(List<T> results) where T : class => gameObject.GetComponents(results);
    public void GetComponentsInChildren<T>(List<T> results) where T : class => gameObject.GetComponentsInChildren(results);
    public void GetComponentsInChildren<T>(bool includeInactive, List<T> results) where T : class =>
        gameObject.GetComponentsInChildren(includeInactive, results);
    public void GetComponentsInParent<T>(List<T> results) where T : class => gameObject.GetComponentsInParent(results);
    public void GetComponentsInParent<T>(bool includeInactive, List<T> results) where T : class =>
        gameObject.GetComponentsInParent(includeInactive, results);
}
