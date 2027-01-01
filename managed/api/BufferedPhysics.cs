// SPDX-License-Identifier: MIT
using System.Globalization;

namespace Somnium;

public static partial class Physics
{
    public static int RaycastNonAlloc(Ray ray, RaycastHit[]? results, float maxDistance = Mathf.Infinity,
        int layerMask = AllLayers, QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal,
        bool? includeTriggers = null) =>
        RaycastNonAlloc(ray.origin, ray.direction, results, maxDistance, layerMask, queryTriggerInteraction, includeTriggers);

    public static int RaycastNonAlloc(Ray ray, RaycastHit[]? results, float maxDistance, int layerMask,
        bool includeTriggers) =>
        RaycastNonAlloc(ray.origin, ray.direction, results, maxDistance, layerMask, includeTriggers);

    public static int RaycastNonAlloc(Vector3 origin, Vector3 direction, RaycastHit[]? results,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        RaycastNonAlloc(origin, direction, results, maxDistance, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static int RaycastNonAlloc(Vector3 origin, Vector3 direction, RaycastHit[]? results,
        float maxDistance, int layerMask, bool includeTriggers) =>
        Queries.BufferedCast(origin, direction, results, maxDistance, layerMask, includeTriggers, 0);

    public static int SphereCastNonAlloc(Ray ray, float radius, RaycastHit[]? results, float maxDistance = Mathf.Infinity,
        int layerMask = AllLayers, QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal,
        bool? includeTriggers = null) =>
        SphereCastNonAlloc(ray.origin, radius, ray.direction, results, maxDistance, layerMask,
            queryTriggerInteraction, includeTriggers);

    public static int SphereCastNonAlloc(Ray ray, float radius, RaycastHit[]? results, float maxDistance,
        int layerMask, bool includeTriggers) =>
        SphereCastNonAlloc(ray.origin, radius, ray.direction, results, maxDistance, layerMask, includeTriggers);

    public static int SphereCastNonAlloc(Vector3 origin, float radius, Vector3 direction, RaycastHit[]? results,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        SphereCastNonAlloc(origin, radius, direction, results, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static int SphereCastNonAlloc(Vector3 origin, float radius, Vector3 direction, RaycastHit[]? results,
        float maxDistance, int layerMask, bool includeTriggers) =>
        Queries.BufferedCast(origin, direction, results, maxDistance, layerMask, includeTriggers, radius);

    public static bool UnitySphereCast(Vector3 origin, float radius, Vector3 direction, out RaycastHit hitInfo,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnitySphereCast(origin, radius, direction, out hitInfo, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static bool UnitySphereCast(Vector3 origin, float radius, Vector3 direction, out RaycastHit hitInfo,
        float maxDistance, int layerMask, bool includeTriggers)
    {
        hitInfo = Queries.UnitySphereHit(origin, radius, direction, maxDistance, layerMask, includeTriggers);
        return hitInfo.hasHit;
    }

    public static bool UnitySphereCast(Vector3 origin, float radius, Vector3 direction,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnitySphereCast(origin, radius, direction, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static bool UnitySphereCast(Vector3 origin, float radius, Vector3 direction,
        float maxDistance, int layerMask, bool includeTriggers) =>
        UnitySphereCast(origin, radius, direction, out _, maxDistance, layerMask, includeTriggers);

    public static bool UnitySphereCast(Ray ray, float radius, out RaycastHit hitInfo,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnitySphereCast(ray, radius, out hitInfo, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static bool UnitySphereCast(Ray ray, float radius, out RaycastHit hitInfo,
        float maxDistance, int layerMask, bool includeTriggers) =>
        UnitySphereCast(ray.origin, radius, ray.direction, out hitInfo, maxDistance, layerMask, includeTriggers);

    public static bool UnitySphereCast(Ray ray, float radius, float maxDistance = Mathf.Infinity,
        int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnitySphereCast(ray, radius, maxDistance, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static bool UnitySphereCast(Ray ray, float radius, float maxDistance,
        int layerMask, bool includeTriggers) =>
        UnitySphereCast(ray, radius, out _, maxDistance, layerMask, includeTriggers);

    // A esfera é o caso de uma cápsula com pontas coincidentes. Nas buscas
    // múltiplas da Unity, uma penetração inicial também produz um acerto.
    public static RaycastHit[] UnitySphereCastAll(Ray ray, float radius, float maxDistance = Mathf.Infinity,
        int layerMask = AllLayers, QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal,
        bool? includeTriggers = null) =>
        UnitySphereCastAll(ray.origin, radius, ray.direction, maxDistance, layerMask,
            queryTriggerInteraction, includeTriggers);

    public static RaycastHit[] UnitySphereCastAll(Ray ray, float radius, float maxDistance,
        int layerMask, bool includeTriggers) =>
        UnitySphereCastAll(ray.origin, radius, ray.direction, maxDistance, layerMask, includeTriggers);

    public static RaycastHit[] UnitySphereCastAll(Vector3 origin, float radius, Vector3 direction,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnitySphereCastAll(origin, radius, direction, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static RaycastHit[] UnitySphereCastAll(Vector3 origin, float radius, Vector3 direction,
        float maxDistance, int layerMask, bool includeTriggers)
    {
        var hits = radius == 0
            ? RaycastAll(origin, direction, maxDistance, layerMask, includeTriggers)
            : CapsuleCastAll(origin, origin, radius, direction, maxDistance, layerMask, includeTriggers);
        UnityCastStarts(hits, direction);
        return hits;
    }

    public static int UnitySphereCastNonAlloc(Ray ray, float radius, RaycastHit[]? results,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnitySphereCastNonAlloc(ray.origin, radius, ray.direction, results, maxDistance, layerMask,
            queryTriggerInteraction, includeTriggers);

    public static int UnitySphereCastNonAlloc(Ray ray, float radius, RaycastHit[]? results, float maxDistance,
        int layerMask, bool includeTriggers) =>
        UnitySphereCastNonAlloc(ray.origin, radius, ray.direction, results, maxDistance, layerMask, includeTriggers);

    public static int UnitySphereCastNonAlloc(Vector3 origin, float radius, Vector3 direction, RaycastHit[]? results,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnitySphereCastNonAlloc(origin, radius, direction, results, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static int UnitySphereCastNonAlloc(Vector3 origin, float radius, Vector3 direction, RaycastHit[]? results,
        float maxDistance, int layerMask, bool includeTriggers)
    {
        int count = radius == 0
            ? RaycastNonAlloc(origin, direction, results, maxDistance, layerMask, includeTriggers)
            : CapsuleCastNonAlloc(origin, origin, radius, direction, results, maxDistance, layerMask, includeTriggers);
        UnityCastStarts(results.AsSpan(0, count), direction);
        return count;
    }

    // Uma tangência inicial em varreduras adaptadas é tratada como uma
    // penetração, mesmo se a sonda estiver se afastando. Só alteramos o
    // prefixo já escrito, ordenado por distância na ponte da Somnium.
    private static void UnityCastStarts(Span<RaycastHit> hits, Vector3 direction)
    {
        if (hits.IsEmpty || hits[0].distance != 0) return;
        double x = direction.x, y = direction.y, z = direction.z;
        double length = Math.Sqrt(x * x + y * y + z * z);
        var normal = new Vector3((float)(-x / length), (float)(-y / length), (float)(-z / length));
        for (int i = 0; i < hits.Length && hits[i].distance == 0; ++i)
            hits[i] = new RaycastHit(hits[i].collider!, Vector3.zero, normal, 0);
    }

    public static int CapsuleCastNonAlloc(Vector3 point1, Vector3 point2, float radius, Vector3 direction,
        RaycastHit[]? results, float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        CapsuleCastNonAlloc(point1, point2, radius, direction, results, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static int CapsuleCastNonAlloc(Vector3 point1, Vector3 point2, float radius, Vector3 direction,
        RaycastHit[]? results, float maxDistance, int layerMask, bool includeTriggers) =>
        Queries.BufferedCast(point1, direction, results, maxDistance, layerMask, includeTriggers, radius, point2);

    public static int UnityCapsuleCastNonAlloc(Vector3 point1, Vector3 point2, float radius, Vector3 direction,
        RaycastHit[]? results, float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnityCapsuleCastNonAlloc(point1, point2, radius, direction, results, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static int UnityCapsuleCastNonAlloc(Vector3 point1, Vector3 point2, float radius, Vector3 direction,
        RaycastHit[]? results, float maxDistance, int layerMask, bool includeTriggers)
    {
        int count = CapsuleCastNonAlloc(point1, point2, radius, direction, results, maxDistance, layerMask, includeTriggers);
        UnityCastStarts(results.AsSpan(0, count), direction);
        return count;
    }

    public static int BoxCastNonAlloc(Vector3 center, Vector3 halfExtents, Vector3 direction, RaycastHit[]? results,
        Quaternion orientation = default, float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        BoxCastNonAlloc(center, halfExtents, direction, results, orientation, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static int BoxCastNonAlloc(Vector3 center, Vector3 halfExtents, Vector3 direction, RaycastHit[]? results,
        Quaternion orientation, float maxDistance, int layerMask, bool includeTriggers) =>
        Queries.BufferedBoxCast("boxCastAll3", center, halfExtents, direction, results, orientation,
            maxDistance, layerMask, includeTriggers);

    // O conversor preserva a mesma margem de contato da versão BoxCastAll.
    public static int UnityBoxCastNonAlloc(Vector3 center, Vector3 halfExtents, Vector3 direction, RaycastHit[]? results,
        Quaternion orientation = default, float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnityBoxCastNonAlloc(center, halfExtents, direction, results, orientation, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static int UnityBoxCastNonAlloc(Vector3 center, Vector3 halfExtents, Vector3 direction, RaycastHit[]? results,
        Quaternion orientation, float maxDistance, int layerMask, bool includeTriggers)
    {
        int count = Queries.BufferedBoxCast("boxContactAll3", center, halfExtents, direction, results, orientation,
            maxDistance, layerMask, includeTriggers);
        UnityCastStarts(results.AsSpan(0, count), direction);
        return count;
    }

    public static int OverlapSphereNonAlloc(Vector3 position, float radius, Collider[]? results,
        int layerMask = AllLayers, QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal,
        bool? includeTriggers = null) =>
        OverlapSphereNonAlloc(position, radius, results, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static int OverlapSphereNonAlloc(Vector3 position, float radius, Collider[]? results, int layerMask,
        bool includeTriggers) =>
        Queries.BufferedArea(position, radius, results, layerMask, includeTriggers);

    public static int OverlapCapsuleNonAlloc(Vector3 point0, Vector3 point1, float radius, Collider[]? results,
        int layerMask = AllLayers, QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal,
        bool? includeTriggers = null) =>
        OverlapCapsuleNonAlloc(point0, point1, radius, results, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static int OverlapCapsuleNonAlloc(Vector3 point0, Vector3 point1, float radius, Collider[]? results,
        int layerMask, bool includeTriggers) =>
        Queries.BufferedArea(point0, radius, results, layerMask, includeTriggers, point1);

    public static int OverlapBoxNonAlloc(Vector3 center, Vector3 halfExtents, Collider[]? results,
        Quaternion orientation = default, int mask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        OverlapBoxNonAlloc(center, halfExtents, results, orientation, mask, Triggers(queryTriggerInteraction, includeTriggers));

    public static int OverlapBoxNonAlloc(Vector3 center, Vector3 halfExtents, Collider[]? results,
        Quaternion orientation, int mask, bool includeTriggers) =>
        Queries.BufferedBoxArea(center, halfExtents, results, orientation, mask, includeTriggers);
}

internal static partial class Queries
{
    // A consulta simples convertida pula todos os contatos em t = 0.
    // Só precisamos repetir a busca se a primeira superfície já tocar a sonda.
    internal static RaycastHit UnitySphereHit(Vector3 origin, float radius, Vector3 direction, float limit,
        int mask, bool triggers)
    {
        var first = Cast("sweep3", origin, direction, limit, mask, triggers, radius);
        if (!first.hasHit || first.distance > 0) return first;
        return FirstPositiveHit(CastText("castAll3", origin, direction, limit, mask, triggers, radius));
    }

    internal static RaycastHit FirstPositiveHit(ReadOnlySpan<char> text)
    {
        foreach (var range in text.Split(';'))
        {
            var hit = DecodeHit(text[range]);
            if (hit.distance > 0) return hit;
        }
        return default;
    }

    // O limite viaja com o tipo da consulta. A ponte continua textual, mas
    // só transfere os acertos que cabem no array fornecido pelo script.
    private static string Limited(string kind, int capacity) =>
        string.Create(CultureInfo.InvariantCulture, $"{kind}:{capacity}");

    internal static int BufferedCast(Vector3 origin, Vector3 direction, RaycastHit[]? results, float limit,
        int mask, bool triggers, float radius, Vector3? end = null)
    {
        if (results is not { Length: > 0 }) return 0;
        string kind = Limited(end.HasValue ? "capsuleCastAll3" : "castAll3", results.Length);
        return WriteHits(CastText(kind, origin, direction, limit, mask, triggers, radius, end), results);
    }

    internal static int BufferedBoxCast(string kind, Vector3 center, Vector3 half, Vector3 direction,
        RaycastHit[]? results, Quaternion orientation, float limit, int mask, bool triggers)
    {
        if (results is not { Length: > 0 }) return 0;
        string text = BoxText(Limited(kind, results.Length), center, half, orientation, mask, triggers,
            direction: direction, limit: limit);
        return WriteHits(text, results);
    }

    internal static int BufferedArea(Vector3 center, float radius, Collider[]? results, int mask, bool triggers,
        Vector3? end = null)
    {
        if (results is not { Length: > 0 }) return 0;
        string kind = Limited(end.HasValue ? "capsule3" : "area3", results.Length);
        return WriteColliders(Areas(kind, center, radius, mask, triggers, end), results);
    }

    internal static int BufferedBoxArea(Vector3 center, Vector3 half, Collider[]? results, Quaternion orientation,
        int mask, bool triggers)
    {
        if (results is not { Length: > 0 }) return 0;
        string text = BoxText(Limited("box3", results.Length), center, half, orientation, mask, triggers);
        return WriteColliders(text, results);
    }

    // Split no span percorre intervalos do texto, sem criar string[] ou
    // resultados intermediários. O trecho após a contagem continua intacto.
    private static int WriteHits(ReadOnlySpan<char> text, RaycastHit[] results)
    {
        if (text.IsEmpty) return 0;
        int count = 0;
        foreach (var range in text.Split(';'))
        {
            if (count == results.Length) break;
            results[count++] = DecodeHit(text[range]);
        }
        return count;
    }

    private static int WriteColliders(ReadOnlySpan<char> text, Collider[] results)
    {
        if (text.IsEmpty) return 0;
        int count = 0;
        foreach (var range in text.Split(','))
        {
            if (count == results.Length) break;
            results[count++] = Decode(text[range]);
        }
        return count;
    }
}

// A partir da segunda consulta, o identificador e o nome do tipo do
// colisor podem ser lidos diretamente na resposta, sem duplicar as strings.
internal static partial class Runtime
{
    internal static GameObject? QueryOwner(ReadOnlySpan<char> id) =>
        Objects.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(id, out var obj) ? obj : Reference(id.ToString());
}

public sealed partial class GameObject
{
    internal Collider QueryCollider(ReadOnlySpan<char> kind) =>
        native.TryGetValue(typeof(Collider), out var part) ? (Collider)part : QueryCollider(kind.ToString());
}
