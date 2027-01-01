// SPDX-License-Identifier: MIT
using System.Globalization;

namespace Somnium;

public readonly struct RaycastHit
{
    internal RaycastHit(Collider collider, Vector3 point, Vector3 normal, float distance,
        int triangle = -1, Vector3 barycentric = default)
    {
        (this.collider, this.point, this.normal, this.distance) = (collider, point, normal, distance);
        face = triangle + 1;
        barycentricCoordinate = barycentric;
    }

    public Collider? collider { get; }
    public GameObject? gameObject => collider?.gameObject;
    public Transform? transform => collider?.transform;
    public Rigidbody? rigidbody => collider?.attachedRigidbody;
    public Vector3 point { get; }
    public Vector3 normal { get; }
    public float distance { get; }
    private readonly int face;
    public int triangleIndex => face - 1;
    public Vector3 barycentricCoordinate { get; }
    public bool hasHit => collider != null;
    public static implicit operator bool(RaycastHit hit) => hit.hasHit;
}

public readonly struct RaycastHit2D
{
    private readonly RaycastHit hit;
    internal RaycastHit2D(RaycastHit hit, float radius = 0)
    {
        this.hit = hit;
        centroid = (Vector2)(hit.point + hit.normal * radius);
    }

    internal RaycastHit2D(RaycastHit hit, Vector2 origin, Vector2 direction)
    {
        this.hit = hit;
        centroid = hit.hasHit ? origin + direction.normalized * hit.distance : Vector2.zero;
    }

    public Collider2D? collider => hit.collider as Collider2D;
    public GameObject? gameObject => hit.gameObject;
    public Transform? transform => hit.transform;
    public Rigidbody2D? rigidbody => hit.rigidbody as Rigidbody2D;
    public Vector2 point => (Vector2)hit.point;
    public Vector2 centroid { get; }
    public Vector2 normal => (Vector2)hit.normal;
    public float distance => hit.distance;
    public bool hasHit => hit.hasHit;
    public static implicit operator bool(RaycastHit2D hit) => hit.hasHit;
}

public enum QueryTriggerInteraction { UseGlobal = 0, Ignore = 1, Collide = 2 }

public static partial class Physics
{
    public const int AllLayers = 0xffff;
    public static bool queriesHitBackfaces
    {
        get => Host.Flag(Host.Send("queriesHitBackfaces", text: "3", x: -1));
        set => Host.Send("queriesHitBackfaces", text: "3", x: value ? 1 : 0);
    }
    public static bool queriesHitTriggers { get; set; } = true;

    // Os overloads com bool explícito continuam disponíveis para scripts e
    // delegados existentes. O parâmetro nomeado também aceita omitir a máscara.
    internal static bool Triggers(QueryTriggerInteraction mode, bool? includeTriggers) =>
        includeTriggers ?? (mode switch
        {
            QueryTriggerInteraction.UseGlobal => queriesHitTriggers,
            QueryTriggerInteraction.Ignore => false,
            QueryTriggerInteraction.Collide => true,
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        });

    public static bool Raycast(Ray ray, out RaycastHit hit, float maxDistance = Mathf.Infinity,
        int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        Raycast(ray, out hit, maxDistance, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static bool Raycast(Ray ray, out RaycastHit hit, float maxDistance,
        int layerMask, bool includeTriggers) =>
        Raycast(ray.origin, ray.direction, out hit, maxDistance, layerMask, includeTriggers);

    public static bool Raycast(Ray ray, float maxDistance = Mathf.Infinity,
        int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        Raycast(ray, maxDistance, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static bool Raycast(Ray ray, float maxDistance,
        int layerMask, bool includeTriggers) =>
        Raycast(ray, out _, maxDistance, layerMask, includeTriggers);

    public static bool Linecast(Vector3 start, Vector3 end, out RaycastHit hit,
        int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        Linecast(start, end, out hit, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static bool Linecast(Vector3 start, Vector3 end, out RaycastHit hit,
        int layerMask, bool includeTriggers) =>
        Raycast(start, end - start, out hit, Vector3.Distance(start, end), layerMask, includeTriggers);

    public static bool Linecast(Vector3 start, Vector3 end, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        Linecast(start, end, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static bool Linecast(Vector3 start, Vector3 end, int layerMask, bool includeTriggers) =>
        Linecast(start, end, out _, layerMask, includeTriggers);

    public static bool Raycast(Vector3 origin, Vector3 direction, out RaycastHit hit,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        Raycast(origin, direction, out hit, maxDistance, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static bool Raycast(Vector3 origin, Vector3 direction, out RaycastHit hit,
        float maxDistance, int layerMask, bool includeTriggers)
    {
        hit = Queries.Cast("ray3", origin, direction, maxDistance, layerMask, includeTriggers);
        return hit.hasHit;
    }

    public static bool Raycast(Vector3 origin, Vector3 direction,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        Raycast(origin, direction, maxDistance, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static bool Raycast(Vector3 origin, Vector3 direction,
        float maxDistance, int layerMask, bool includeTriggers) =>
        Raycast(origin, direction, out _, maxDistance, layerMask, includeTriggers);

    public static RaycastHit[] RaycastAll(Ray ray, float maxDistance = Mathf.Infinity,
        int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        RaycastAll(ray, maxDistance, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static RaycastHit[] RaycastAll(Ray ray, float maxDistance,
        int layerMask, bool includeTriggers) =>
        RaycastAll(ray.origin, ray.direction, maxDistance, layerMask, includeTriggers);

    public static RaycastHit[] RaycastAll(Vector3 origin, Vector3 direction,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        RaycastAll(origin, direction, maxDistance, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static RaycastHit[] RaycastAll(Vector3 origin, Vector3 direction,
        float maxDistance, int layerMask, bool includeTriggers) =>
        Queries.CastAll("castAll3", origin, direction, maxDistance, layerMask, includeTriggers, 0);

    public static Collider[] OverlapSphere(Vector3 center, float radius,
        int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        OverlapSphere(center, radius, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static Collider[] OverlapSphere(Vector3 center, float radius,
        int layerMask, bool includeTriggers) =>
        Queries.Overlap("area3", center, radius, layerMask, includeTriggers);

    public static bool SphereCast(Vector3 origin, float radius, Vector3 direction, out RaycastHit hitInfo,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        SphereCast(origin, radius, direction, out hitInfo, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static bool SphereCast(Vector3 origin, float radius, Vector3 direction, out RaycastHit hitInfo,
        float maxDistance, int layerMask, bool includeTriggers)
    {
        hitInfo = Queries.Cast("sweep3", origin, direction, maxDistance, layerMask, includeTriggers, radius);
        return hitInfo.hasHit;
    }

    public static bool SphereCast(Vector3 origin, float radius, Vector3 direction,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        SphereCast(origin, radius, direction, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static bool SphereCast(Vector3 origin, float radius, Vector3 direction,
        float maxDistance, int layerMask, bool includeTriggers) =>
        SphereCast(origin, radius, direction, out _, maxDistance, layerMask, includeTriggers);

    public static bool SphereCast(Ray ray, float radius, out RaycastHit hitInfo,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        SphereCast(ray, radius, out hitInfo, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static bool SphereCast(Ray ray, float radius, out RaycastHit hitInfo,
        float maxDistance, int layerMask, bool includeTriggers) =>
        SphereCast(ray.origin, radius, ray.direction, out hitInfo, maxDistance, layerMask, includeTriggers);

    public static bool SphereCast(Ray ray, float radius, float maxDistance = Mathf.Infinity,
        int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        SphereCast(ray, radius, maxDistance, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static bool SphereCast(Ray ray, float radius, float maxDistance,
        int layerMask, bool includeTriggers) =>
        SphereCast(ray, radius, out _, maxDistance, layerMask, includeTriggers);

    public static RaycastHit[] SphereCastAll(Vector3 origin, float radius, Vector3 direction,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        SphereCastAll(origin, radius, direction, maxDistance, layerMask,
            Triggers(queryTriggerInteraction, includeTriggers));

    public static RaycastHit[] SphereCastAll(Vector3 origin, float radius, Vector3 direction,
        float maxDistance, int layerMask, bool includeTriggers) =>
        Queries.CastAll("castAll3", origin, direction, maxDistance, layerMask, includeTriggers, radius);

    public static RaycastHit[] SphereCastAll(Ray ray, float radius, float maxDistance = Mathf.Infinity,
        int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        SphereCastAll(ray, radius, maxDistance, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static RaycastHit[] SphereCastAll(Ray ray, float radius, float maxDistance,
        int layerMask, bool includeTriggers) =>
        SphereCastAll(ray.origin, radius, ray.direction, maxDistance, layerMask, includeTriggers);

    public static Collider[] OverlapCapsule(Vector3 point0, Vector3 point1, float radius,
        int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        OverlapCapsule(point0, point1, radius, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static Collider[] OverlapCapsule(Vector3 point0, Vector3 point1, float radius,
        int layerMask, bool includeTriggers) =>
        Queries.Overlap("capsule3", point0, radius, layerMask, includeTriggers, point1);

    public static bool CheckCapsule(Vector3 start, Vector3 end, float radius,
        int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        CheckCapsule(start, end, radius, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static bool CheckCapsule(Vector3 start, Vector3 end, float radius,
        int layerMask, bool includeTriggers) =>
        Queries.CapsuleFirst("firstCapsule3", start, end, radius, layerMask, includeTriggers) != null;

    public static bool CheckSphere(Vector3 center, float radius,
        int layerMask = AllLayers,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal, bool? includeTriggers = null) =>
        CheckSphere(center, radius, layerMask, Triggers(queryTriggerInteraction, includeTriggers));

    public static bool CheckSphere(Vector3 center, float radius,
        int layerMask, bool includeTriggers) =>
        Queries.Overlap("area3", center, radius, layerMask, includeTriggers).Length > 0;
}

public static partial class Physics2D
{
    public const int AllLayers = Physics.AllLayers;
    public static bool queriesHitTriggers { get; set; } = true;

    // O teste geométrico usa XY. A profundidade seleciona e ordena as
    // superfícies coincidentes, como no seletor de objetos do jogo.
    public static Collider2D? OverlapPoint(Vector2 point, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity, bool? includeTriggers = null) =>
        OverlapPointAll(point, layerMask, minDepth, maxDepth, includeTriggers).FirstOrDefault();

    public static Collider2D[] OverlapPointAll(Vector2 point, int layerMask = AllLayers,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity, bool? includeTriggers = null)
    {
        if (!(minDepth <= maxDepth)) return [];
        return Queries.Overlap("area2", point, 0, layerMask, includeTriggers ?? queriesHitTriggers)
            .OfType<Collider2D>()
            .Select(c => (collider: c, depth: Queries.Depth2D(c.gameObject)))
            .Where(p => p.depth >= minDepth && p.depth <= maxDepth)
            .OrderBy(p => p.depth)
            .Select(p => p.collider)
            .ToArray();
    }

    public static RaycastHit2D Raycast(Ray2D ray, float maxDistance = Mathf.Infinity,
        int layerMask = AllLayers, bool? includeTriggers = null) =>
        Raycast(ray, maxDistance, layerMask, includeTriggers ?? queriesHitTriggers);

    public static RaycastHit2D Raycast(Ray2D ray, float maxDistance,
        int layerMask, bool includeTriggers) =>
        Raycast(ray.origin, ray.direction, maxDistance, layerMask, includeTriggers);

    public static bool Raycast(Ray2D ray, out RaycastHit2D hit, float maxDistance = Mathf.Infinity,
        int layerMask = AllLayers, bool? includeTriggers = null) =>
        Raycast(ray, out hit, maxDistance, layerMask, includeTriggers ?? queriesHitTriggers);

    public static bool Raycast(Ray2D ray, out RaycastHit2D hit, float maxDistance,
        int layerMask, bool includeTriggers) =>
        Raycast(ray.origin, ray.direction, out hit, maxDistance, layerMask, includeTriggers);

    public static RaycastHit2D Linecast(Vector2 start, Vector2 end,
        int layerMask = AllLayers, bool? includeTriggers = null) =>
        Linecast(start, end, layerMask, includeTriggers ?? queriesHitTriggers);

    public static RaycastHit2D Linecast(Vector2 start, Vector2 end,
        int layerMask, bool includeTriggers) =>
        Raycast(start, end - start, Vector2.Distance(start, end), layerMask, includeTriggers);

    public static bool Linecast(Vector2 start, Vector2 end, out RaycastHit2D hit,
        int layerMask = AllLayers, bool? includeTriggers = null) =>
        Linecast(start, end, out hit, layerMask, includeTriggers ?? queriesHitTriggers);

    public static bool Linecast(Vector2 start, Vector2 end, out RaycastHit2D hit,
        int layerMask, bool includeTriggers) =>
        Raycast(start, end - start, out hit, Vector2.Distance(start, end), layerMask, includeTriggers);

    public static bool Raycast(Vector2 origin, Vector2 direction, out RaycastHit2D hit,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers, bool? includeTriggers = null) =>
        Raycast(origin, direction, out hit, maxDistance, layerMask, includeTriggers ?? queriesHitTriggers);

    public static bool Raycast(Vector2 origin, Vector2 direction, out RaycastHit2D hit,
        float maxDistance, int layerMask, bool includeTriggers)
    {
        hit = Raycast(origin, direction, maxDistance, layerMask, includeTriggers);
        return hit.hasHit;
    }

    public static RaycastHit2D Raycast(Vector2 origin, Vector2 direction,
        float maxDistance = Mathf.Infinity, int layerMask = AllLayers, bool? includeTriggers = null) =>
        Raycast(origin, direction, maxDistance, layerMask, includeTriggers ?? queriesHitTriggers);

    public static RaycastHit2D Raycast(Vector2 origin, Vector2 direction,
        float maxDistance, int layerMask, bool includeTriggers) =>
        new(Queries.Cast("ray2", origin, direction, maxDistance, layerMask, includeTriggers));

    public static RaycastHit2D[] RaycastAll(Vector2 origin, Vector2 direction,
        float distance = Mathf.Infinity, int layerMask = AllLayers, bool? includeTriggers = null) =>
        RaycastAll(origin, direction, distance, layerMask, includeTriggers ?? queriesHitTriggers);

    public static RaycastHit2D[] RaycastAll(Vector2 origin, Vector2 direction,
        float distance, int layerMask, bool includeTriggers) =>
        CircleCastAll(origin, 0, direction, distance, layerMask, includeTriggers);

    public static Collider[] OverlapCircle(Vector2 center, float radius,
        int layerMask = AllLayers, bool? includeTriggers = null) =>
        OverlapCircle(center, radius, layerMask, includeTriggers ?? queriesHitTriggers);

    public static Collider[] OverlapCircle(Vector2 center, float radius,
        int layerMask, bool includeTriggers) =>
        Queries.Overlap("area2", center, radius, layerMask, includeTriggers);

    public static Collider2D[] OverlapCircleAll(Vector2 center, float radius,
        int layerMask = AllLayers, bool? includeTriggers = null) =>
        OverlapCircleAll(center, radius, layerMask, includeTriggers ?? queriesHitTriggers);

    public static Collider2D[] OverlapCircleAll(Vector2 center, float radius,
        int layerMask, bool includeTriggers) =>
        OverlapCircle(center, radius, layerMask, includeTriggers).OfType<Collider2D>().ToArray();

    // Destinos do conversor de scripts Unity. O código Somnium conserva
    // o contrato de coleção e o primeiro contato geométrico, sem margem.
    public static Collider2D? UnityOverlapCircle(Vector2 point, float radius,
        int layerMask = AllLayers, bool? includeTriggers = null) =>
        UnityOverlapCircle(point, radius, layerMask, includeTriggers ?? queriesHitTriggers);

    public static Collider2D? UnityOverlapCircle(Vector2 point, float radius,
        int layerMask, bool includeTriggers) =>
        Queries.Overlap("area2", point, radius, layerMask, includeTriggers)
            .OfType<Collider2D>().MinBy(c => Queries.Depth2D(c.gameObject));

    public static RaycastHit2D UnityCircleCast(Vector2 origin, float radius, Vector2 direction,
        float distance = Mathf.Infinity, int layerMask = AllLayers, bool? includeTriggers = null) =>
        UnityCircleCast(origin, radius, direction, distance, layerMask, includeTriggers ?? queriesHitTriggers);

    public static RaycastHit2D UnityCircleCast(Vector2 origin, float radius, Vector2 direction,
        float distance, int layerMask, bool includeTriggers) =>
        new(Queries.Cast("contact2", origin, direction, distance, layerMask, includeTriggers, radius), origin, direction);

    public static RaycastHit2D[] UnityCircleCastAll(Vector2 origin, float radius, Vector2 direction,
        float distance = Mathf.Infinity, int layerMask = AllLayers, bool? includeTriggers = null) =>
        UnityCircleCastAll(origin, radius, direction, distance, layerMask, includeTriggers ?? queriesHitTriggers);

    public static RaycastHit2D[] UnityCircleCastAll(Vector2 origin, float radius, Vector2 direction,
        float distance, int layerMask, bool includeTriggers) =>
        Array.ConvertAll(Queries.CastAll("contactAll2", origin, direction, distance, layerMask, includeTriggers, radius),
            hit => new RaycastHit2D(hit, origin, direction));

    public static bool UnityCircleCast(Vector2 origin, float radius, Vector2 direction, out RaycastHit2D hit,
        float distance = Mathf.Infinity, int layerMask = AllLayers, bool? includeTriggers = null) =>
        UnityCircleCast(origin, radius, direction, out hit, distance, layerMask, includeTriggers ?? queriesHitTriggers);

    public static bool UnityCircleCast(Vector2 origin, float radius, Vector2 direction, out RaycastHit2D hit,
        float distance, int layerMask, bool includeTriggers)
    {
        hit = UnityCircleCast(origin, radius, direction, distance, layerMask, includeTriggers);
        return hit.hasHit;
    }

    public static RaycastHit2D CircleCast(Vector2 origin, float radius, Vector2 direction,
        float distance = Mathf.Infinity, int layerMask = AllLayers, bool? includeTriggers = null) =>
        CircleCast(origin, radius, direction, distance, layerMask, includeTriggers ?? queriesHitTriggers);

    public static RaycastHit2D CircleCast(Vector2 origin, float radius, Vector2 direction,
        float distance, int layerMask, bool includeTriggers) =>
        new(Queries.Cast("sweep2", origin, direction, distance, layerMask, includeTriggers, radius), radius);

    public static RaycastHit2D[] CircleCastAll(Vector2 origin, float radius, Vector2 direction,
        float distance = Mathf.Infinity, int layerMask = AllLayers, bool? includeTriggers = null) =>
        CircleCastAll(origin, radius, direction, distance, layerMask, includeTriggers ?? queriesHitTriggers);

    public static RaycastHit2D[] CircleCastAll(Vector2 origin, float radius, Vector2 direction,
        float distance, int layerMask, bool includeTriggers) =>
        Array.ConvertAll(Queries.CastAll("castAll2", origin, direction, distance, layerMask, includeTriggers, radius),
            hit => new RaycastHit2D(hit, radius));

    public static bool CircleCast(Vector2 origin, float radius, Vector2 direction, out RaycastHit2D hit,
        float distance = Mathf.Infinity, int layerMask = AllLayers, bool? includeTriggers = null) =>
        CircleCast(origin, radius, direction, out hit, distance, layerMask, includeTriggers ?? queriesHitTriggers);

    public static bool CircleCast(Vector2 origin, float radius, Vector2 direction, out RaycastHit2D hit,
        float distance, int layerMask, bool includeTriggers)
    {
        hit = CircleCast(origin, radius, direction, distance, layerMask, includeTriggers);
        return hit.hasHit;
    }

    public static Collider2D? OverlapCapsule(Vector2 point, Vector2 size, CapsuleDirection2D direction,
        float angle, int layerMask = AllLayers, bool? includeTriggers = null) =>
        OverlapCapsule(point, size, direction, angle, layerMask, includeTriggers ?? queriesHitTriggers);

    public static Collider2D? OverlapCapsule(Vector2 point, Vector2 size, CapsuleDirection2D direction,
        float angle, int layerMask, bool includeTriggers)
    {
        var (delta, radius) = Capsule(size, direction, angle);
        return Queries.CapsuleFirst("firstCapsule2", point - delta, point + delta, radius, layerMask, includeTriggers)
            as Collider2D;
    }

    public static Collider2D[] OverlapCapsuleAll(Vector2 point, Vector2 size, CapsuleDirection2D direction,
        float angle, int layerMask = AllLayers, bool? includeTriggers = null) =>
        OverlapCapsuleAll(point, size, direction, angle, layerMask, includeTriggers ?? queriesHitTriggers);

    public static Collider2D[] OverlapCapsuleAll(Vector2 point, Vector2 size, CapsuleDirection2D direction,
        float angle, int layerMask, bool includeTriggers)
    {
        var (delta, radius) = Capsule(size, direction, angle);
        return Queries.Overlap("capsule2", point - delta, radius, layerMask, includeTriggers, point + delta)
            .OfType<Collider2D>().ToArray();
    }

    private static (Vector2 delta, float radius) Capsule(Vector2 size, CapsuleDirection2D direction, float angle)
    {
        if (!float.IsFinite(angle) || !float.IsFinite(size.x) || !float.IsFinite(size.y))
            throw new ArgumentException("Use dimensões e ângulo finitos.");
        int axis = direction switch
        {
            CapsuleDirection2D.Horizontal => 0,
            CapsuleDirection2D.Vertical => 1,
            _ => throw new ArgumentOutOfRangeException(nameof(direction))
        };
        if (size.x < 0 || size.y < 0) return (Vector2.zero, -1);
        float radius = size[1 - axis] * .5f;
        float extent = MathF.Max(0, size[axis] * .5f - radius);
        double radians = (angle % 360) * (Math.PI / 180);
        var (sine, cosine) = Math.SinCos(radians);
        // Evite deslocamento residual nas rotações de um quarto de volta.
        float c = Math.Abs(cosine) < 1e-15 ? 0 : (float)cosine;
        float s = Math.Abs(sine) < 1e-15 ? 0 : (float)sine;
        return ((axis == 0 ? new Vector2(c, s) : new Vector2(-s, c)) * extent, radius);
    }
}

internal static partial class Queries
{
    // O tipo vem no mesmo retorno da consulta, inclusive nas buscas por área.
    private static Collider Decode(ReadOnlySpan<char> value)
    {
        int split = value.IndexOf('@');
        if (split <= 0 || Runtime.QueryOwner(value[..split]) is not { } obj)
            throw new InvalidOperationException("Identificação de colisor inválida.");
        return obj.QueryCollider(value[(split + 1)..]);
    }

    internal static RaycastHit Cast(string kind, Vector3 origin, Vector3 direction,
        float limit, int mask, bool triggers, float? radius = null) =>
        DecodeHit(CastText(kind, origin, direction, limit, mask, triggers, radius));

    internal static RaycastHit[] CastAll(string kind, Vector3 origin, Vector3 direction,
        float limit, int mask, bool triggers, float radius)
    {
        string result = CastText(kind, origin, direction, limit, mask, triggers, radius);
        return DecodeHits(result);
    }

    internal static RaycastHit[] DecodeHits(string result)
    {
        if (result.Length == 0) return [];
        var hits = new RaycastHit[result.AsSpan().Count(';') + 1];
        WriteHits(result, hits);
        return hits;
    }

    private static string CastText(string kind, Vector3 origin, Vector3 direction,
        float limit, int mask, bool triggers, float? radius, Vector3? end = null,
        float minDepth = float.NegativeInfinity, float maxDepth = float.PositiveInfinity)
    {
        if (float.IsNaN(limit) || !float.IsFinite(direction.x) || !float.IsFinite(direction.y) || !float.IsFinite(direction.z))
            throw new ArgumentException("O raio exige uma direção finita e uma distância válida.");
        mask &= Physics.AllLayers;
        if (radius.HasValue && !float.IsFinite(radius.Value))
            throw new ArgumentException("Use um raio de varredura finito.", nameof(radius));
        if (direction == Vector3.zero || limit < 0 || radius < 0 || mask == 0 || !(minDepth <= maxDepth)) return "";

        // Use double também no texto para que o limite chegue com a mesma precisão da origem.
        string args = string.Create(CultureInfo.InvariantCulture,
            $"{mask},{(triggers ? 1 : 0)},{(double)limit:R},{(double)direction.x:R},{(double)direction.y:R},{(double)direction.z:R}");
        if (radius is float r) args += "," + ((double)r).ToString("R", CultureInfo.InvariantCulture);
        if (end is Vector3 p)
        {
            if (!float.IsFinite(p.x) || !float.IsFinite(p.y) || !float.IsFinite(p.z))
                throw new ArgumentException("Use uma extremidade finita.", nameof(end));
            args += string.Create(CultureInfo.InvariantCulture,
                $",{(double)p.x:R},{(double)p.y:R},{(double)p.z:R},{(double)minDepth:R},{(double)maxDepth:R}");
        }
        return Host.Send("query", kind, args, origin.x, origin.y, origin.z);
    }

    internal static RaycastHit DecodeHit(ReadOnlySpan<char> result)
    {
        if (result.IsEmpty) return default;
        Span<Range> fields = stackalloc Range[7];
        int count = result.Split(fields, '|');
        if (count is not (4 or 6))
            throw new InvalidOperationException("A consulta física retornou um acerto inválido.");
        return new(Decode(result[fields[0]]), Host.Vector(result[fields[2]]), Host.Vector(result[fields[3]]),
            (float)Host.Number(result[fields[1]]), count == 6 ? int.Parse(result[fields[4]], CultureInfo.InvariantCulture) : -1,
            count == 6 ? Host.Vector(result[fields[5]]) : default);
    }

    private static string Areas(string kind, Vector3 center, float radius, int mask, bool triggers, Vector3? end)
    {
        if (!float.IsFinite(radius)) throw new ArgumentException("Use um raio de busca finito.", nameof(radius));
        mask &= Physics.AllLayers;
        if (radius < 0 || mask == 0) return "";
        string args = string.Create(CultureInfo.InvariantCulture, $"{mask},{(triggers ? 1 : 0)},{(double)radius:R}");
        if (end is Vector3 p)
        {
            if (!float.IsFinite(p.x) || !float.IsFinite(p.y) || !float.IsFinite(p.z))
                throw new ArgumentException("Use uma extremidade finita.", nameof(end));
            args += string.Create(CultureInfo.InvariantCulture, $",{(double)p.x:R},{(double)p.y:R},{(double)p.z:R}");
        }
        return Host.Send("query", kind, args, center.x, center.y, center.z);
    }

    internal static Collider? CapsuleFirst(string kind, Vector3 start, Vector3 end, float radius, int mask, bool triggers)
    {
        string result = Areas(kind, start, radius, mask, triggers, end);
        return result.Length == 0 ? null : Decode(result);
    }

    internal static Collider[] Overlap(string kind, Vector3 center, float radius, int mask, bool triggers,
        Vector3? end = null)
    {
        string ids = Areas(kind, center, radius, mask, triggers, end);
        if (ids.Length == 0) return [];
        var colliders = new Collider[ids.AsSpan().Count(',') + 1];
        WriteColliders(ids, colliders);
        return colliders;
    }
}
