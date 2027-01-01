// SPDX-License-Identifier: MIT
namespace Somnium;

public static partial class Physics
{
    public static void IgnoreCollision(Collider collider1, Collider collider2, bool ignore = true) =>
        CollisionFilters.Pair(3, collider1, collider2, ignore);

    public static bool GetIgnoreCollision(Collider collider1, Collider collider2) =>
        CollisionFilters.Pair(3, collider1, collider2);

    public static void IgnoreLayerCollision(int layer1, int layer2, bool ignore = true) =>
        CollisionFilters.Layers(3, layer1, layer2, ignore);

    public static bool GetIgnoreLayerCollision(int layer1, int layer2) =>
        CollisionFilters.Layers(3, layer1, layer2);
}

public static partial class Physics2D
{
    public static void IgnoreCollision(Collider2D collider1, Collider2D collider2, bool ignore = true) =>
        CollisionFilters.Pair(2, collider1, collider2, ignore);

    public static bool GetIgnoreCollision(Collider2D collider1, Collider2D collider2) =>
        CollisionFilters.Pair(2, collider1, collider2);

    public static void IgnoreLayerCollision(int layer1, int layer2, bool ignore = true) =>
        CollisionFilters.Layers(2, layer1, layer2, ignore);

    public static bool GetIgnoreLayerCollision(int layer1, int layer2) =>
        CollisionFilters.Layers(2, layer1, layer2);

    public static int GetLayerCollisionMask(int layer) => CollisionFilters.Mask(2, layer);

    public static void SetLayerCollisionMask(int layer, int layerMask) =>
        CollisionFilters.Mask(2, layer, layerMask);
}

internal static class CollisionFilters
{
    internal static bool Pair(int dimensions, Collider collider1, Collider collider2, bool? ignore = null)
    {
        ArgumentNullException.ThrowIfNull(collider1);
        ArgumentNullException.ThrowIfNull(collider2);
        var a = collider1.gameObject;
        var b = collider2.gameObject;
        if (a == b || a.Removed || b.Removed || a.PendingDestroy || b.PendingDestroy) return false;
        string result = a.Send("ignoreCollision", b.id, dimensions, ignore switch { true => 1, false => 0, null => -1 });
        if (result == "-1") throw new InvalidOperationException("Limite de 32.768 pares de colisão ignorados excedido.");
        return Host.Flag(result);
    }

    internal static int Mask(int dimensions, int layer, int? layerMask = null)
    {
        if ((uint)layer >= 16) throw new ArgumentOutOfRangeException(nameof(layer));
        return (int)Host.Number(Host.Send("collisionMask", x: dimensions, y: layer,
            z: layerMask.HasValue ? layerMask.Value & Physics.AllLayers : -1));
    }

    internal static bool Layers(int dimensions, int layer1, int layer2, bool? ignore = null)
    {
        if ((uint)layer1 >= 16) throw new ArgumentOutOfRangeException(nameof(layer1));
        if ((uint)layer2 >= 16) throw new ArgumentOutOfRangeException(nameof(layer2));
        int bit = 1 << layer2;
        int mask = Mask(dimensions, layer1);
        if (ignore.HasValue)
            mask = Mask(dimensions, layer1, ignore.Value ? mask & ~bit : mask | bit);
        return (mask & bit) == 0;
    }
}
