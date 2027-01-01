// SPDX-License-Identifier: MIT
namespace Somnium;

public static partial class Physics
{
    public static bool CapsuleCast(Vector3 point1, Vector3 point2, float radius, Vector3 direction,
        out RaycastHit hitInfo, float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null)
    {
        hitInfo = Queries.CapsuleHit("capsuleCast3", point1, point2, radius, direction, maxDistance,
            layerMask, Triggers(queryTriggerInteraction, includeTriggers));
        return hitInfo.hasHit;
    }

    public static bool CapsuleCast(Vector3 point1, Vector3 point2, float radius, Vector3 direction,
        out RaycastHit hitInfo, float maxDistance, int layerMask, bool includeTriggers) =>
        CapsuleCast(point1, point2, radius, direction, out hitInfo, maxDistance, layerMask,
            QueryTriggerInteraction.UseGlobal, includeTriggers);

    public static bool CapsuleCast(Vector3 point1, Vector3 point2, float radius, Vector3 direction,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        CapsuleCast(point1, point2, radius, direction, out _, maxDistance, layerMask,
            queryTriggerInteraction, includeTriggers);

    public static bool CapsuleCast(Vector3 point1, Vector3 point2, float radius, Vector3 direction,
        float maxDistance, int layerMask, bool includeTriggers) =>
        CapsuleCast(point1, point2, radius, direction, out _, maxDistance, layerMask, includeTriggers);

    public static RaycastHit[] CapsuleCastAll(Vector3 point1, Vector3 point2, float radius, Vector3 direction,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        Queries.CapsuleHits("capsuleCastAll3", point1, point2, radius, direction, maxDistance,
            layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static RaycastHit[] CapsuleCastAll(Vector3 point1, Vector3 point2, float radius, Vector3 direction,
        float maxDistance, int layerMask, bool includeTriggers) =>
        CapsuleCastAll(point1, point2, radius, direction, maxDistance, layerMask,
            QueryTriggerInteraction.UseGlobal, includeTriggers);

    public static bool UnityCapsuleCast(Vector3 point1, Vector3 point2, float radius, Vector3 direction,
        out RaycastHit hitInfo, float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnityCapsuleCast(point1, point2, radius, direction, out hitInfo, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static bool UnityCapsuleCast(Vector3 point1, Vector3 point2, float radius, Vector3 direction,
        out RaycastHit hitInfo, float maxDistance, int layerMask, bool includeTriggers)
    {
        hitInfo = Queries.UnityCapsuleHit(point1, point2, radius, direction, maxDistance, layerMask, includeTriggers);
        return hitInfo.hasHit;
    }

    public static bool UnityCapsuleCast(Vector3 point1, Vector3 point2, float radius, Vector3 direction,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnityCapsuleCast(point1, point2, radius, direction, out _, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static bool UnityCapsuleCast(Vector3 point1, Vector3 point2, float radius, Vector3 direction,
        float maxDistance, int layerMask, bool includeTriggers) =>
        UnityCapsuleCast(point1, point2, radius, direction, out _, maxDistance, layerMask, includeTriggers);

    public static RaycastHit[] UnityCapsuleCastAll(Vector3 point1, Vector3 point2, float radius, Vector3 direction,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnityCapsuleCastAll(point1, point2, radius, direction, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static RaycastHit[] UnityCapsuleCastAll(Vector3 point1, Vector3 point2, float radius, Vector3 direction,
        float maxDistance, int layerMask, bool includeTriggers)
    {
        var hits = CapsuleCastAll(point1, point2, radius, direction, maxDistance, layerMask, includeTriggers);
        UnityCastStarts(hits, direction);
        return hits;
    }
}

public static partial class Physics2D
{
    public static RaycastHit2D CapsuleCast(Vector2 origin, Vector2 size, CapsuleDirection2D capsuleDirection,
        float angle, Vector2 direction, float distance = Mathf.Infinity, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity, bool? includeTriggers = null) =>
        CastCapsule("capsuleCast2", origin, size, capsuleDirection, angle, direction, distance, layerMask,
            minDepth, maxDepth, includeTriggers);

    public static RaycastHit2D[] CapsuleCastAll(Vector2 origin, Vector2 size, CapsuleDirection2D capsuleDirection,
        float angle, Vector2 direction, float distance = Mathf.Infinity, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity, bool? includeTriggers = null) =>
        CastCapsules("capsuleCastAll2", origin, size, capsuleDirection, angle, direction, distance, layerMask,
            minDepth, maxDepth, includeTriggers);

    // O conversor só redireciona membros da própria Physics2D.
    public static RaycastHit2D UnityCapsuleCast(Vector2 origin, Vector2 size, CapsuleDirection2D capsuleDirection,
        float angle, Vector2 direction, float distance = Mathf.Infinity, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity, bool? includeTriggers = null) =>
        CastCapsule("capsuleContact2", origin, size, capsuleDirection, angle, direction, distance, layerMask,
            minDepth, maxDepth, includeTriggers);

    public static RaycastHit2D[] UnityCapsuleCastAll(Vector2 origin, Vector2 size, CapsuleDirection2D capsuleDirection,
        float angle, Vector2 direction, float distance = Mathf.Infinity, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity, bool? includeTriggers = null) =>
        CastCapsules("capsuleContactAll2", origin, size, capsuleDirection, angle, direction, distance, layerMask,
            minDepth, maxDepth, includeTriggers);

    private static RaycastHit2D CastCapsule(string kind, Vector2 origin, Vector2 size, CapsuleDirection2D axis,
        float angle, Vector2 direction, float distance, int mask, float min, float max, bool? triggers)
    {
        var (delta, radius) = Capsule(size, axis, angle);
        var hit = Queries.CapsuleHit(kind, origin - delta, origin + delta, radius, direction, distance, mask,
            triggers ?? queriesHitTriggers, min, max);
        return new(hit, origin, direction);
    }

    private static RaycastHit2D[] CastCapsules(string kind, Vector2 origin, Vector2 size, CapsuleDirection2D axis,
        float angle, Vector2 direction, float distance, int mask, float min, float max, bool? triggers)
    {
        var (delta, radius) = Capsule(size, axis, angle);
        var hits = Queries.CapsuleHits(kind, origin - delta, origin + delta, radius, direction, distance, mask,
            triggers ?? queriesHitTriggers, min, max);
        return Array.ConvertAll(hits, hit => new RaycastHit2D(hit, origin, direction));
    }
}

internal static partial class Queries
{
    internal static RaycastHit UnityCapsuleHit(Vector3 start, Vector3 end, float radius, Vector3 direction,
        float limit, int mask, bool triggers)
    {
        var first = CapsuleHit("capsuleCast3", start, end, radius, direction, limit, mask, triggers);
        if (!first.hasHit || first.distance > 0) return first;
        return FirstPositiveHit(CastText("capsuleCastAll3", start, direction, limit, mask, triggers, radius, end));
    }

    internal static RaycastHit CapsuleHit(string kind, Vector3 start, Vector3 end, float radius,
        Vector3 direction, float limit, int mask, bool triggers,
        float min = float.NegativeInfinity, float max = float.PositiveInfinity) =>
        DecodeHit(CastText(kind, start, direction, limit, mask, triggers, radius, end, min, max));

    internal static RaycastHit[] CapsuleHits(string kind, Vector3 start, Vector3 end, float radius,
        Vector3 direction, float limit, int mask, bool triggers,
        float min = float.NegativeInfinity, float max = float.PositiveInfinity) =>
        DecodeHits(CastText(kind, start, direction, limit, mask, triggers, radius, end, min, max));
}
