// SPDX-License-Identifier: MIT
namespace Somnium;

public static partial class Physics2D
{
    // Cada chamada conserva a preferência de gatilhos que encontrou. Sem
    // limite de Z, a ponte pode truncar a resposta na capacidade do array.
    private static ContactFilter2D LegacyFilter(int layerMask, float minDepth, float maxDepth)
    {
        var filter = ContactFilter2D.noFilter;
        filter.useTriggers = queriesHitTriggers;
        filter.SetLayerMask(float.IsNaN(minDepth) || float.IsNaN(maxDepth) ? 0 : layerMask);
        if (minDepth != float.NegativeInfinity || maxDepth != float.PositiveInfinity)
            filter.SetDepth(minDepth, maxDepth);
        return filter;
    }

    public static RaycastHit2D[] LinecastAll(Vector2 start, Vector2 end, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity)
    {
        var hits = new List<RaycastHit2D>();
        Linecast(start, end, LegacyFilter(layerMask, minDepth, maxDepth), hits);
        return hits.ToArray();
    }

    public static int RaycastNonAlloc(Vector2 origin, Vector2 direction,
        RaycastHit2D[]? results, float distance = Mathf.Infinity, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity) =>
        results is { Length: > 0 }
            ? Raycast(origin, direction,
                LegacyFilter(layerMask, minDepth, maxDepth), results, distance)
            : 0;

    public static int LinecastNonAlloc(Vector2 start, Vector2 end,
        RaycastHit2D[]? results, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity) =>
        results is { Length: > 0 }
            ? Linecast(start, end,
                LegacyFilter(layerMask, minDepth, maxDepth), results)
            : 0;

    public static int CircleCastNonAlloc(Vector2 origin, float radius, Vector2 direction,
        RaycastHit2D[]? results, float distance = Mathf.Infinity, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity) =>
        results is { Length: > 0 }
            ? CircleCast(origin, radius, direction,
                LegacyFilter(layerMask, minDepth, maxDepth), results, distance)
            : 0;

    public static int BoxCastNonAlloc(Vector2 origin, Vector2 size, float angle, Vector2 direction,
        RaycastHit2D[]? results, float distance = Mathf.Infinity, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity) =>
        results is { Length: > 0 }
            ? BoxCast(origin, size, angle, direction,
                LegacyFilter(layerMask, minDepth, maxDepth), results, distance)
            : 0;

    public static int CapsuleCastNonAlloc(Vector2 origin, Vector2 size, CapsuleDirection2D capsuleDirection,
        float angle, Vector2 direction,
        RaycastHit2D[]? results, float distance = Mathf.Infinity, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity) =>
        results is { Length: > 0 }
            ? CapsuleCast(origin, size, capsuleDirection, angle, direction,
                LegacyFilter(layerMask, minDepth, maxDepth), results, distance)
            : 0;

    public static int OverlapPointNonAlloc(Vector2 point,
        Collider2D[]? results, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity) =>
        results is { Length: > 0 }
            ? OverlapPoint(point,
                LegacyFilter(layerMask, minDepth, maxDepth), results)
            : 0;

    public static int OverlapCircleNonAlloc(Vector2 point, float radius,
        Collider2D[]? results, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity) =>
        results is { Length: > 0 }
            ? OverlapCircle(point, radius,
                LegacyFilter(layerMask, minDepth, maxDepth), results)
            : 0;

    public static int OverlapBoxNonAlloc(Vector2 point, Vector2 size, float angle,
        Collider2D[]? results, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity) =>
        results is { Length: > 0 }
            ? OverlapBox(point, size, angle,
                LegacyFilter(layerMask, minDepth, maxDepth), results)
            : 0;

    public static int OverlapAreaNonAlloc(Vector2 pointA, Vector2 pointB,
        Collider2D[]? results, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity) =>
        results is { Length: > 0 }
            ? OverlapArea(pointA, pointB,
                LegacyFilter(layerMask, minDepth, maxDepth), results)
            : 0;

    public static int OverlapCapsuleNonAlloc(Vector2 point, Vector2 size, CapsuleDirection2D direction,
        float angle,
        Collider2D[]? results, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity) =>
        results is { Length: > 0 }
            ? OverlapCapsule(point, size, direction, angle,
                LegacyFilter(layerMask, minDepth, maxDepth), results)
            : 0;

    // O conversor usa as mesmas margens de contato dos casts com filtro explícito.
    public static int UnityCircleCastNonAlloc(Vector2 origin, float radius, Vector2 direction,
        RaycastHit2D[]? results, float distance = Mathf.Infinity, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity) =>
        results is { Length: > 0 }
            ? UnityCircleCast(origin, radius, direction,
                LegacyFilter(layerMask, minDepth, maxDepth), results, distance)
            : 0;

    public static int UnityBoxCastNonAlloc(Vector2 origin, Vector2 size, float angle, Vector2 direction,
        RaycastHit2D[]? results, float distance = Mathf.Infinity, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity) =>
        results is { Length: > 0 }
            ? UnityBoxCast(origin, size, angle, direction,
                LegacyFilter(layerMask, minDepth, maxDepth), results, distance)
            : 0;

    public static int UnityCapsuleCastNonAlloc(Vector2 origin, Vector2 size, CapsuleDirection2D capsuleDirection,
        float angle, Vector2 direction,
        RaycastHit2D[]? results, float distance = Mathf.Infinity, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity) =>
        results is { Length: > 0 }
            ? UnityCapsuleCast(origin, size, capsuleDirection, angle, direction,
                LegacyFilter(layerMask, minDepth, maxDepth), results, distance)
            : 0;
}
