// SPDX-License-Identifier: MIT
namespace Somnium.Pool;

public interface IObjectPool<T> where T : class
{
    int CountInactive { get; }
    T Get();
    PooledObject<T> Get(out T v);
    void Release(T element);
    void Clear();
}

public readonly struct PooledObject<T>(T value, IObjectPool<T> pool) : IDisposable where T : class
{
    void IDisposable.Dispose() => pool.Release(value);
}

public class ObjectPool<T> : IObjectPool<T>, IDisposable where T : class
{
    private readonly Func<T> create;
    private readonly Action<T>? onGet, onRelease, onDestroy;
    private readonly bool check;
    private readonly int limit;
    private readonly List<T> stack;
    // A primeira devolução ocupa a vaga rápida. As seguintes entram na pilha.
    private T? first;

    public ObjectPool(Func<T> createFunc, Action<T>? actionOnGet = null, Action<T>? actionOnRelease = null,
        Action<T>? actionOnDestroy = null, bool collectionCheck = true, int defaultCapacity = 10, int maxSize = 10000)
    {
        ArgumentNullException.ThrowIfNull(createFunc);
        if (maxSize <= 0) throw new ArgumentException("O limite deve ser positivo.", nameof(maxSize));
        create = createFunc;
        onGet = actionOnGet;
        onRelease = actionOnRelease;
        onDestroy = actionOnDestroy;
        check = collectionCheck;
        limit = maxSize;
        stack = new(defaultCapacity);
    }

    public int CountAll { get; private set; }
    public int CountInactive => stack.Count + (first is null ? 0 : 1);
    public int CountActive => CountAll - CountInactive;

    public T Get()
    {
        T item;
        if (first is not null)
        {
            item = first;
            first = null;
        }
        else if (stack.Count > 0)
        {
            item = stack[^1];
            stack.RemoveAt(stack.Count - 1);
        }
        else
        {
            item = create();
            CountAll++;
        }
        onGet?.Invoke(item);
        return item;
    }

    public PooledObject<T> Get(out T v) => new(v = Get(), this);

    public void Release(T element)
    {
        if (check && CountInactive > 0)
        {
            if (ReferenceEquals(first, element)) throw Duplicate();
            foreach (var entry in stack)
                if (ReferenceEquals(entry, element)) throw Duplicate();
        }
        onRelease?.Invoke(element);
        if (first is null) first = element;
        else if (CountInactive < limit) stack.Add(element);
        else
        {
            CountAll--;
            onDestroy?.Invoke(element);
        }
    }

    internal static InvalidOperationException Duplicate() => new("Este objeto já foi devolvido ao pool.");

    public void Clear()
    {
        if (onDestroy != null)
        {
            foreach (var entry in stack) onDestroy(entry);
            if (first is not null) onDestroy(first);
        }
        stack.Clear();
        first = null;
        CountAll = 0;
    }

    public void Dispose() => Clear();
}

public class LinkedPool<T> : IObjectPool<T>, IDisposable where T : class
{
    private sealed class Node
    {
        internal T? Value;
        internal Node? Next;
    }

    private readonly Func<T> create;
    private readonly Action<T>? onGet, onRelease, onDestroy;
    private readonly bool check;
    private readonly int limit;
    private Node? head, spare;

    public LinkedPool(Func<T> createFunc, Action<T>? actionOnGet = null, Action<T>? actionOnRelease = null,
        Action<T>? actionOnDestroy = null, bool collectionCheck = true, int maxSize = 10000)
    {
        ArgumentNullException.ThrowIfNull(createFunc);
        if (maxSize <= 0) throw new ArgumentException("O limite deve ser positivo.", nameof(maxSize));
        create = createFunc;
        onGet = actionOnGet;
        onRelease = actionOnRelease;
        onDestroy = actionOnDestroy;
        check = collectionCheck;
        limit = maxSize;
    }

    public int CountInactive { get; private set; }

    public T Get()
    {
        T item;
        if (head is { } entry)
        {
            head = entry.Next;
            CountInactive--;
            item = entry.Value!;
            // Reutilize o nó sem manter o objeto ativo referenciado pelo pool.
            entry.Value = null;
            entry.Next = spare;
            spare = entry;
        }
        else item = create();
        onGet?.Invoke(item);
        return item;
    }

    public PooledObject<T> Get(out T v) => new(v = Get(), this);

    public void Release(T item)
    {
        if (check)
            for (var cursor = head; cursor != null; cursor = cursor.Next)
                if (ReferenceEquals(cursor.Value, item)) throw ObjectPool<T>.Duplicate();
        onRelease?.Invoke(item);
        if (CountInactive >= limit)
        {
            onDestroy?.Invoke(item);
            return;
        }
        var entry = spare ?? new Node();
        spare = entry.Next;
        entry.Value = item;
        entry.Next = head;
        head = entry;
        CountInactive++;
    }

    public void Clear()
    {
        if (onDestroy != null)
            for (var cursor = head; cursor != null; cursor = cursor.Next) onDestroy(cursor.Value!);
        head = spare = null;
        CountInactive = 0;
    }

    public void Dispose() => Clear();
}

public class GenericPool<T> where T : class, new()
{
    private static readonly ObjectPool<T> Pool = new(static () => new T());
    public static T Get() => Pool.Get();
    public static PooledObject<T> Get(out T value) => Pool.Get(out value);
    public static void Release(T toRelease) => Pool.Release(toRelease);
}

public static class UnsafeGenericPool<T> where T : class, new()
{
    private static readonly ObjectPool<T> Pool = new(static () => new T(), collectionCheck: false);
    public static T Get() => Pool.Get();
    public static PooledObject<T> Get(out T value) => Pool.Get(out value);
    public static void Release(T toRelease) => Pool.Release(toRelease);
}

public class CollectionPool<TCollection, TItem> where TCollection : class, ICollection<TItem>, new()
{
    private static readonly ObjectPool<TCollection> Pool =
        new(static () => new TCollection(), actionOnRelease: static collection => collection.Clear());
    public static TCollection Get() => Pool.Get();
    public static PooledObject<TCollection> Get(out TCollection value) => Pool.Get(out value);
    public static void Release(TCollection toRelease) => Pool.Release(toRelease);
}

public class ListPool<T> : CollectionPool<List<T>, T>;
public class HashSetPool<T> : CollectionPool<HashSet<T>, T>;
public class DictionaryPool<TKey, TValue> : CollectionPool<Dictionary<TKey, TValue>, KeyValuePair<TKey, TValue>>
    where TKey : notnull;
