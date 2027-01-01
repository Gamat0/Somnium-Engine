// SPDX-License-Identifier: MIT
using System.Globalization;

namespace Somnium;

public static partial class Physics
{
    public static bool CheckBox(Vector3 center, Vector3 halfExtents, Quaternion orientation = default,
        int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        CheckBox(center, halfExtents, orientation, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static bool CheckBox(Vector3 center, Vector3 halfExtents, Quaternion orientation,
        int layerMask, bool includeTriggers) =>
        Queries.BoxText("boxCheck3", center, halfExtents, orientation, layerMask, includeTriggers).Length != 0;

    public static Collider[] OverlapBox(Vector3 center, Vector3 halfExtents, Quaternion orientation = default,
        int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        OverlapBox(center, halfExtents, orientation, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static Collider[] OverlapBox(Vector3 center, Vector3 halfExtents, Quaternion orientation,
        int layerMask, bool includeTriggers) =>
        Queries.BoxList("box3", center, halfExtents, orientation, layerMask, includeTriggers);

    public static bool BoxCast(Vector3 center, Vector3 halfExtents, Vector3 direction, out RaycastHit hitInfo,
        Quaternion orientation = default, float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        BoxCast(center, halfExtents, direction, out hitInfo, orientation, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static bool BoxCast(Vector3 center, Vector3 halfExtents, Vector3 direction, out RaycastHit hitInfo,
        Quaternion orientation, float maxDistance, int layerMask, bool includeTriggers)
    {
        hitInfo = Queries.BoxHit("boxCast3", center, halfExtents, orientation, direction, maxDistance,
            layerMask, includeTriggers);
        return hitInfo.hasHit;
    }

    public static bool BoxCast(Vector3 center, Vector3 halfExtents, Vector3 direction,
        Quaternion orientation = default, float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        BoxCast(center, halfExtents, direction, out _, orientation, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static bool BoxCast(Vector3 center, Vector3 halfExtents, Vector3 direction, Quaternion orientation,
        float maxDistance, int layerMask, bool includeTriggers) =>
        BoxCast(center, halfExtents, direction, out _, orientation, maxDistance, layerMask, includeTriggers);

    public static RaycastHit[] BoxCastAll(Vector3 center, Vector3 halfExtents, Vector3 direction,
        Quaternion orientation = default, float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        BoxCastAll(center, halfExtents, direction, orientation, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static RaycastHit[] BoxCastAll(Vector3 center, Vector3 halfExtents, Vector3 direction,
        Quaternion orientation, float maxDistance, int layerMask, bool includeTriggers) =>
        Queries.BoxHits("boxCastAll3", center, halfExtents, orientation, direction, maxDistance, layerMask, includeTriggers);

    // Conversão semântica de UnityEngine. A margem é aplicada pelo núcleo antes de escolher o primeiro alvo.
    public static bool UnityBoxCast(Vector3 center, Vector3 halfExtents, Vector3 direction, out RaycastHit hitInfo,
        Quaternion orientation = default, float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnityBoxCast(center, halfExtents, direction, out hitInfo, orientation, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static bool UnityBoxCast(Vector3 center, Vector3 halfExtents, Vector3 direction, out RaycastHit hitInfo,
        Quaternion orientation, float maxDistance, int layerMask, bool includeTriggers)
    {
        hitInfo = Queries.BoxHit("boxContact3", center, halfExtents, orientation, direction, maxDistance,
            layerMask, includeTriggers);
        if (hitInfo.hasHit && hitInfo.distance == 0)
            hitInfo = Queries.FirstPositiveHit(Queries.BoxText("boxContactAll3", center, halfExtents, orientation,
                layerMask, includeTriggers, direction: direction, limit: maxDistance));
        return hitInfo.hasHit;
    }

    public static bool UnityBoxCast(Vector3 center, Vector3 halfExtents, Vector3 direction,
        Quaternion orientation = default, float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnityBoxCast(center, halfExtents, direction, out _, orientation, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static bool UnityBoxCast(Vector3 center, Vector3 halfExtents, Vector3 direction, Quaternion orientation,
        float maxDistance, int layerMask, bool includeTriggers) =>
        UnityBoxCast(center, halfExtents, direction, out _, orientation, maxDistance, layerMask, includeTriggers);

    public static RaycastHit[] UnityBoxCastAll(Vector3 center, Vector3 halfExtents, Vector3 direction,
        Quaternion orientation = default, float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnityBoxCastAll(center, halfExtents, direction, orientation, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static RaycastHit[] UnityBoxCastAll(Vector3 center, Vector3 halfExtents, Vector3 direction,
        Quaternion orientation, float maxDistance, int layerMask, bool includeTriggers)
    {
        var hits = Queries.BoxHits("boxContactAll3", center, halfExtents, orientation, direction,
            maxDistance, layerMask, includeTriggers);
        UnityCastStarts(hits, direction);
        return hits;
    }
}

public static partial class Physics2D
{
    private static Quaternion BoxRotation(float angle)
    {
        if (!float.IsFinite(angle)) throw new ArgumentException("Use um ângulo finito.", nameof(angle));
        return Quaternion.Euler(0, 0, angle % 360);
    }

    public static Collider2D? OverlapBox(Vector2 point, Vector2 size, float angle, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity, bool? includeTriggers = null) =>
        Queries.BoxFirst(point, size * .5f, BoxRotation(angle), layerMask, includeTriggers ?? queriesHitTriggers,
            minDepth, maxDepth);

    public static Collider2D[] OverlapBoxAll(Vector2 point, Vector2 size, float angle, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity, bool? includeTriggers = null) =>
        Queries.BoxList("box2", point, size * .5f, BoxRotation(angle), layerMask, includeTriggers ?? queriesHitTriggers,
            minDepth, maxDepth).OfType<Collider2D>().ToArray();

    // Dividimos as coordenadas antes de somá-las para aceitar extremos finitos
    // mesmo quando a largura total não cabe em um float.
    private static Vector2 AreaHalf(Vector2 a, Vector2 b) =>
        new(MathF.Abs(a.x * .5f - b.x * .5f), MathF.Abs(a.y * .5f - b.y * .5f));

    public static Collider2D? OverlapArea(Vector2 pointA, Vector2 pointB, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity, bool? includeTriggers = null) =>
        Queries.BoxFirst(pointA * .5f + pointB * .5f, AreaHalf(pointA, pointB), Quaternion.identity,
            layerMask, includeTriggers ?? queriesHitTriggers, minDepth, maxDepth);

    public static Collider2D[] OverlapAreaAll(Vector2 pointA, Vector2 pointB, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity, bool? includeTriggers = null) =>
        Queries.BoxList("box2", pointA * .5f + pointB * .5f, AreaHalf(pointA, pointB), Quaternion.identity,
            layerMask, includeTriggers ?? queriesHitTriggers, minDepth, maxDepth).OfType<Collider2D>().ToArray();

    public static RaycastHit2D BoxCast(Vector2 origin, Vector2 size, float angle, Vector2 direction,
        float distance = Mathf.Infinity, int layerMask = AllLayers, float minDepth = float.NegativeInfinity,
        float maxDepth = float.PositiveInfinity, bool? includeTriggers = null) =>
        new(Queries.BoxHit("boxCast2", origin, size * .5f, BoxRotation(angle), direction, distance, layerMask,
            includeTriggers ?? queriesHitTriggers, minDepth, maxDepth), origin, direction);

    public static RaycastHit2D[] BoxCastAll(Vector2 origin, Vector2 size, float angle, Vector2 direction,
        float distance = Mathf.Infinity, int layerMask = AllLayers, float minDepth = float.NegativeInfinity,
        float maxDepth = float.PositiveInfinity, bool? includeTriggers = null) =>
        Array.ConvertAll(Queries.BoxHits("boxCastAll2", origin, size * .5f, BoxRotation(angle), direction,
            distance, layerMask, includeTriggers ?? queriesHitTriggers, minDepth, maxDepth),
            hit => new RaycastHit2D(hit, origin, direction));

    public static bool BoxCast(Vector2 origin, Vector2 size, float angle, Vector2 direction, out RaycastHit2D hit,
        float distance = Mathf.Infinity, int layerMask = AllLayers, float minDepth = float.NegativeInfinity,
        float maxDepth = float.PositiveInfinity, bool? includeTriggers = null)
    {
        hit = BoxCast(origin, size, angle, direction, distance, layerMask, minDepth, maxDepth, includeTriggers);
        return hit.hasHit;
    }

    // A adaptação de using UnityEngine inclui a margem de contato do BoxCast 2D.
    public static RaycastHit2D UnityBoxCast(Vector2 origin, Vector2 size, float angle, Vector2 direction,
        float distance = Mathf.Infinity, int layerMask = AllLayers, float minDepth = float.NegativeInfinity,
        float maxDepth = float.PositiveInfinity, bool? includeTriggers = null) =>
        new(Queries.BoxHit("boxContact2", origin, size * .5f, BoxRotation(angle), direction, distance, layerMask,
            includeTriggers ?? queriesHitTriggers, minDepth, maxDepth), origin, direction);

    public static RaycastHit2D[] UnityBoxCastAll(Vector2 origin, Vector2 size, float angle, Vector2 direction,
        float distance = Mathf.Infinity, int layerMask = AllLayers, float minDepth = float.NegativeInfinity,
        float maxDepth = float.PositiveInfinity, bool? includeTriggers = null) =>
        Array.ConvertAll(Queries.BoxHits("boxContactAll2", origin, size * .5f, BoxRotation(angle), direction,
            distance, layerMask, includeTriggers ?? queriesHitTriggers, minDepth, maxDepth),
            hit => new RaycastHit2D(hit, origin, direction));

    public static bool UnityBoxCast(Vector2 origin, Vector2 size, float angle, Vector2 direction, out RaycastHit2D hit,
        float distance = Mathf.Infinity, int layerMask = AllLayers, float minDepth = float.NegativeInfinity,
        float maxDepth = float.PositiveInfinity, bool? includeTriggers = null)
    {
        hit = UnityBoxCast(origin, size, angle, direction, distance, layerMask, minDepth, maxDepth, includeTriggers);
        return hit.hasHit;
    }
}

internal static partial class Queries
{
    internal static string BoxText(string kind, Vector3 center, Vector3 half, Quaternion q, int mask, bool triggers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity,
        Vector3? direction = null, float limit = 0)
    {
        if (!float.IsFinite(half.x) || !float.IsFinite(half.y) || !float.IsFinite(half.z) ||
            !float.IsFinite(q.x) || !float.IsFinite(q.y) || !float.IsFinite(q.z) || !float.IsFinite(q.w))
            throw new ArgumentException("Use dimensões e orientação finitas para a caixa.");
        mask &= Physics.AllLayers;
        if (half.x < 0 || half.y < 0 || half.z < 0 || mask == 0 || !(minDepth <= maxDepth)) return "";
        var args = string.Create(CultureInfo.InvariantCulture,
            $"{mask},{(triggers ? 1 : 0)},{(double)half.x:R},{(double)half.y:R},{(double)half.z:R}," +
            $"{(double)q.x:R},{(double)q.y:R},{(double)q.z:R},{(double)q.w:R},{(double)minDepth:R},{(double)maxDepth:R}");
        if (direction is Vector3 d)
        {
            if (!float.IsFinite(d.x) || !float.IsFinite(d.y) || !float.IsFinite(d.z) || float.IsNaN(limit))
                throw new ArgumentException("Use uma direção finita e um alcance válido.");
            if (d == Vector3.zero || limit < 0) return "";
            args += string.Create(CultureInfo.InvariantCulture,
                $",{(double)limit:R},{(double)d.x:R},{(double)d.y:R},{(double)d.z:R}");
        }
        return Host.Send("query", kind, args, center.x, center.y, center.z);
    }

    internal static Collider2D? BoxFirst(Vector2 center, Vector2 half, Quaternion q, int mask, bool triggers,
        float minDepth, float maxDepth)
    {
        string id = BoxText("boxFirst2", center, half, q, mask, triggers, minDepth, maxDepth);
        return id.Length == 0 ? null : Decode(id) as Collider2D;
    }

    internal static Collider[] BoxList(string kind, Vector3 center, Vector3 half, Quaternion q, int mask, bool triggers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity)
    {
        string ids = BoxText(kind, center, half, q, mask, triggers, minDepth, maxDepth);
        return ids.Length == 0 ? [] : Array.ConvertAll(ids.Split(','), id => Decode(id));
    }

    internal static RaycastHit BoxHit(string kind, Vector3 origin, Vector3 half, Quaternion q, Vector3 direction,
        float limit, int mask, bool triggers, float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity) =>
        DecodeHit(BoxText(kind, origin, half, q, mask, triggers, minDepth, maxDepth, direction, limit));

    internal static RaycastHit[] BoxHits(string kind, Vector3 origin, Vector3 half, Quaternion q, Vector3 direction,
        float limit, int mask, bool triggers, float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity) =>
        DecodeHits(BoxText(kind, origin, half, q, mask, triggers, minDepth, maxDepth, direction, limit));
}
