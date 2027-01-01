// SPDX-License-Identifier: MIT
using Somnium.Pool;

namespace Somnium.ApiTests;

internal static partial class Program
{
    // Valores iguais com identidades diferentes precisam ocupar vagas distintas.
    private sealed class PoolItem
    {
        public int Id;
        public override bool Equals(object? other) => other is PoolItem;
        public override int GetHashCode() => 0;
    }

    private static void PoolTests()
    {
        static void Throws<TException>(Action run) where TException : Exception
        {
            try { run(); }
            catch (TException) { checks++; return; }
            throw new Exception($"Faltou a exceção {typeof(TException).Name}.");
        }

        Throws<ArgumentNullException>(() => new ObjectPool<PoolItem>(null!));
        Throws<ArgumentNullException>(() => new LinkedPool<PoolItem>(null!));
        Throws<ArgumentException>(() => new ObjectPool<PoolItem>(() => new(), maxSize: 0));
        Throws<ArgumentException>(() => new LinkedPool<PoolItem>(() => new(), maxSize: -1));
        Throws<ArgumentOutOfRangeException>(() => new ObjectPool<PoolItem>(() => new(), defaultCapacity: -1));

        foreach (bool linked in new[] { false, true })
        {
            List<string> calls = [];
            int created = 0;
            PoolItem Create() => new() { Id = ++created };
            void Take(PoolItem item) => calls.Add("+" + item.Id);
            void Return(PoolItem item) => calls.Add("-" + item.Id);
            void Discard(PoolItem item) => calls.Add("x" + item.Id);

            IObjectPool<PoolItem> pool = linked
                ? new LinkedPool<PoolItem>(Create, Take, Return, Discard, maxSize: 3)
                : new ObjectPool<PoolItem>(Create, Take, Return, Discard, defaultCapacity: 1, maxSize: 3);
            Equal(created, 0);
            var a = pool.Get();
            var b = pool.Get();
            var c = pool.Get();
            var d = pool.Get();
            Equal(created, 4);
            pool.Release(a);
            pool.Release(b);
            pool.Release(c);
            Throws<InvalidOperationException>(() => pool.Release(a));
            Throws<InvalidOperationException>(() => pool.Release(b));
            pool.Release(d);
            Equal(pool.CountInactive, 3);
            Equal(string.Join(",", calls), "+1,+2,+3,+4,-1,-2,-3,-4,x4");
            calls.Clear();
            if (pool is ObjectPool<PoolItem> stack)
            {
                Equal(stack.CountAll, 3);
                Equal(stack.CountActive, 0);
            }
            using (pool.Get(out var first))
            using (pool.Get(out var second))
            {
                Equal(ReferenceEquals(first, linked ? c : a), true);
                Equal(ReferenceEquals(second, linked ? b : c), true);
                Equal(pool.CountInactive, 1);
                if (pool is ObjectPool<PoolItem> active) Equal(active.CountActive, 2);
            }
            Equal(pool.CountInactive, 3);
            pool.Clear();
            Equal(string.Join(",", calls), linked ? "+3,+2,-2,-3,x3,x2,x1" : "+1,+3,-3,-1,x2,x1,x3");
            Equal(pool.CountInactive, 0);
            if (pool is ObjectPool<PoolItem> empty) Equal(empty.CountAll, 0);
            calls.Clear();
            Throws<FormatException>(() =>
            {
                using var handle = pool.Get(out var value);
                Equal(value.Id, 5);
                throw new FormatException();
            });
            Equal(pool.CountInactive, 1);
            var last = pool.Get();
            using (new PooledObject<PoolItem>(last, pool)) Equal(pool.CountInactive, 0);
            ((IDisposable)pool).Dispose();
            ((IDisposable)pool).Dispose();
            Equal(string.Join(",", calls), "+5,-5,+5,-5,x5");
            Equal(pool.CountInactive, 0);
            Equal(created, 5);
        }

        var list = ListPool<int>.Get();
        list.Add(7);
        ListPool<int>.Release(list);
        Equal(list.Count, 0);
        Throws<InvalidOperationException>(() => ListPool<int>.Release(list));
        using (CollectionPool<List<int>, int>.Get(out var same)) Equal(ReferenceEquals(list, same), true);
        using (HashSetPool<string>.Get(out var set)) set.Add("A");
        using (HashSetPool<string>.Get(out var clearedSet)) Equal(clearedSet.Count, 0);
        using (DictionaryPool<string, int>.Get(out var map)) map["A"] = 3;
        using (DictionaryPool<string, int>.Get(out var clearedMap)) Equal(clearedMap.Count, 0);

        var instance = GenericPool<PoolItem>.Get();
        instance.Id = 42;
        GenericPool<PoolItem>.Release(instance);
        Throws<InvalidOperationException>(() => GenericPool<PoolItem>.Release(instance));
        using (GenericPool<PoolItem>.Get(out var retained)) Equal(retained.Id, 42);
        var uncheckedItem = UnsafeGenericPool<PoolItem>.Get();
        Equal(ReferenceEquals(instance, uncheckedItem), false);
        UnsafeGenericPool<PoolItem>.Release(uncheckedItem);
        UnsafeGenericPool<PoolItem>.Release(uncheckedItem);
        Equal(ReferenceEquals(UnsafeGenericPool<PoolItem>.Get(), UnsafeGenericPool<PoolItem>.Get()), true);
    }
}
