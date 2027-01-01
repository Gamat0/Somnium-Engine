// SPDX-License-Identifier: MIT
namespace Somnium;

// Alvos do conversor. O contrato original da Somnium continua aceitando
// acertos a distância zero quando a origem está no interior de um colisor.
public static partial class Physics
{
    // O segmento usa o mesmo filtro de origem do raio convertido, com alcance
    // limitado à distância entre as extremidades.
    public static bool UnityLinecast(Vector3 start, Vector3 end, out RaycastHit hit, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnityLinecast(start, end, out hit, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static bool UnityLinecast(Vector3 start, Vector3 end, out RaycastHit hit, int layerMask, bool includeTriggers) =>
        UnityRaycast(start, end - start, out hit, Vector3.Distance(start, end), layerMask, includeTriggers);

    public static bool UnityLinecast(Vector3 start, Vector3 end, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnityLinecast(start, end, out _, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static bool UnityLinecast(Vector3 start, Vector3 end, int layerMask, bool includeTriggers) =>
        UnityLinecast(start, end, out _, layerMask, includeTriggers);

    public static bool UnityRaycast(Ray ray, out RaycastHit hit, float maxDistance = Mathf.Infinity,
        int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnityRaycast(ray, out hit, maxDistance, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static bool UnityRaycast(Ray ray, out RaycastHit hit, float maxDistance,
        int layerMask, bool includeTriggers) =>
        UnityRaycast(ray.origin, ray.direction, out hit, maxDistance, layerMask, includeTriggers);

    public static bool UnityRaycast(Ray ray, float maxDistance = Mathf.Infinity,
        int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnityRaycast(ray, maxDistance, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static bool UnityRaycast(Ray ray, float maxDistance,
        int layerMask, bool includeTriggers) =>
        UnityRaycast(ray, out _, maxDistance, layerMask, includeTriggers);

    public static bool UnityRaycast(Vector3 origin, Vector3 direction, out RaycastHit hit,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnityRaycast(origin, direction, out hit, maxDistance, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static bool UnityRaycast(Vector3 origin, Vector3 direction, out RaycastHit hit,
        float maxDistance, int layerMask, bool includeTriggers)
    {
        hit = Queries.Cast("unityRay3", origin, direction, maxDistance, layerMask, includeTriggers);
        return hit.hasHit;
    }

    public static bool UnityRaycast(Vector3 origin, Vector3 direction,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnityRaycast(origin, direction, maxDistance, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static bool UnityRaycast(Vector3 origin, Vector3 direction,
        float maxDistance, int layerMask, bool includeTriggers) =>
        UnityRaycast(origin, direction, out _, maxDistance, layerMask, includeTriggers);

    public static RaycastHit[] UnityRaycastAll(Ray ray, float maxDistance = Mathf.Infinity,
        int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnityRaycastAll(ray, maxDistance, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static RaycastHit[] UnityRaycastAll(Ray ray, float maxDistance,
        int layerMask, bool includeTriggers) =>
        UnityRaycastAll(ray.origin, ray.direction, maxDistance, layerMask, includeTriggers);

    public static RaycastHit[] UnityRaycastAll(Vector3 origin, Vector3 direction,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnityRaycastAll(origin, direction, maxDistance, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static RaycastHit[] UnityRaycastAll(Vector3 origin, Vector3 direction,
        float maxDistance, int layerMask, bool includeTriggers) =>
        Queries.CastAll("unityRayAll3", origin, direction, maxDistance, layerMask, includeTriggers, 0);

    public static int UnityRaycastNonAlloc(Ray ray, RaycastHit[]? results, float maxDistance = Mathf.Infinity,
        int layerMask = AllLayers, QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal,
        bool? includeTriggers = null) =>
        UnityRaycastNonAlloc(ray.origin, ray.direction, results, maxDistance, layerMask, queryTriggerInteraction, includeTriggers);

    public static int UnityRaycastNonAlloc(Ray ray, RaycastHit[]? results, float maxDistance, int layerMask,
        bool includeTriggers) =>
        UnityRaycastNonAlloc(ray.origin, ray.direction, results, maxDistance, layerMask, includeTriggers);

    public static int UnityRaycastNonAlloc(Vector3 origin, Vector3 direction, RaycastHit[]? results,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        UnityRaycastNonAlloc(origin, direction, results, maxDistance, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static int UnityRaycastNonAlloc(Vector3 origin, Vector3 direction, RaycastHit[]? results,
        float maxDistance, int layerMask, bool includeTriggers) =>
        Queries.BufferedUnityRay(origin, direction, results, maxDistance, layerMask, includeTriggers);
}

internal static partial class Queries
{
    internal static int BufferedUnityRay(Vector3 origin, Vector3 direction, RaycastHit[]? results,
        float limit, int mask, bool triggers)
    {
        if (results is not { Length: > 0 }) return 0;
        string kind = Limited("unityRayAll3", results.Length);
        return WriteHits(CastText(kind, origin, direction, limit, mask, triggers, 0), results);
    }
}
