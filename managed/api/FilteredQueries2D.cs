// SPDX-License-Identifier: MIT
namespace Somnium;

public static partial class Physics2D
{
    public static int Raycast(Vector2 origin, Vector2 direction, ContactFilter2D contactFilter,
        RaycastHit2D[] results, float distance = Mathf.Infinity) =>
        Queries.RoundHits2D("castAll2", origin, 0, direction, contactFilter, results, distance);

    public static int Raycast(Vector2 origin, Vector2 direction, ContactFilter2D contactFilter,
        List<RaycastHit2D> results, float distance = Mathf.Infinity) =>
        Queries.RoundHits2D("castAll2", origin, 0, direction, contactFilter, results, distance);

    public static int Linecast(Vector2 start, Vector2 end, ContactFilter2D contactFilter, RaycastHit2D[] results) =>
        Raycast(start, end - start, contactFilter, results, Vector2.Distance(start, end));

    public static int Linecast(Vector2 start, Vector2 end, ContactFilter2D contactFilter, List<RaycastHit2D> results) =>
        Raycast(start, end - start, contactFilter, results, Vector2.Distance(start, end));

    public static int CircleCast(Vector2 origin, float radius, Vector2 direction, ContactFilter2D contactFilter,
        RaycastHit2D[] results, float distance = Mathf.Infinity) =>
        Queries.RoundHits2D("castAll2", origin, radius, direction, contactFilter, results, distance);

    public static int CircleCast(Vector2 origin, float radius, Vector2 direction, ContactFilter2D contactFilter,
        List<RaycastHit2D> results, float distance = Mathf.Infinity) =>
        Queries.RoundHits2D("castAll2", origin, radius, direction, contactFilter, results, distance);

    public static int UnityCircleCast(Vector2 origin, float radius, Vector2 direction, ContactFilter2D contactFilter,
        RaycastHit2D[] results, float distance = Mathf.Infinity) =>
        Queries.RoundHits2D("contactAll2", origin, radius, direction, contactFilter, results, distance);

    public static int UnityCircleCast(Vector2 origin, float radius, Vector2 direction, ContactFilter2D contactFilter,
        List<RaycastHit2D> results, float distance = Mathf.Infinity) =>
        Queries.RoundHits2D("contactAll2", origin, radius, direction, contactFilter, results, distance);

    public static int BoxCast(Vector2 origin, Vector2 size, float angle, Vector2 direction,
        ContactFilter2D contactFilter, RaycastHit2D[] results, float distance = Mathf.Infinity) =>
        BoxHits2D("boxCastAll2", origin, size, angle, direction, contactFilter, results, distance);

    public static int BoxCast(Vector2 origin, Vector2 size, float angle, Vector2 direction,
        ContactFilter2D contactFilter, List<RaycastHit2D> results, float distance = Mathf.Infinity) =>
        BoxHits2D("boxCastAll2", origin, size, angle, direction, contactFilter, results, distance);

    public static int UnityBoxCast(Vector2 origin, Vector2 size, float angle, Vector2 direction,
        ContactFilter2D contactFilter, RaycastHit2D[] results, float distance = Mathf.Infinity) =>
        BoxHits2D("boxContactAll2", origin, size, angle, direction, contactFilter, results, distance);

    public static int UnityBoxCast(Vector2 origin, Vector2 size, float angle, Vector2 direction,
        ContactFilter2D contactFilter, List<RaycastHit2D> results, float distance = Mathf.Infinity) =>
        BoxHits2D("boxContactAll2", origin, size, angle, direction, contactFilter, results, distance);

    private static int BoxHits2D(string kind, Vector2 origin, Vector2 size, float angle, Vector2 direction,
        ContactFilter2D filter, IList<RaycastHit2D> results, float distance)
    {
        if (results is RaycastHit2D[] { Length: 0 }) return 0;
        kind = Queries.FilteredKind2D(kind, filter, results);
        string hits = Queries.BoxText(kind, origin, size * .5f, BoxRotation(angle), filter.QueryMask,
            filter.useTriggers, direction: direction, limit: distance);
        return Queries.FilterHits2D(hits, origin, direction, filter, results);
    }

    public static int CapsuleCast(Vector2 origin, Vector2 size, CapsuleDirection2D capsuleDirection, float angle,
        Vector2 direction, ContactFilter2D contactFilter, RaycastHit2D[] results, float distance = Mathf.Infinity) =>
        CapsuleHits2D("capsuleCastAll2", origin, size, capsuleDirection, angle, direction, contactFilter, results, distance);

    public static int CapsuleCast(Vector2 origin, Vector2 size, CapsuleDirection2D capsuleDirection, float angle,
        Vector2 direction, ContactFilter2D contactFilter, List<RaycastHit2D> results, float distance = Mathf.Infinity) =>
        CapsuleHits2D("capsuleCastAll2", origin, size, capsuleDirection, angle, direction, contactFilter, results, distance);

    public static int UnityCapsuleCast(Vector2 origin, Vector2 size, CapsuleDirection2D capsuleDirection, float angle,
        Vector2 direction, ContactFilter2D contactFilter, RaycastHit2D[] results, float distance = Mathf.Infinity) =>
        CapsuleHits2D("capsuleContactAll2", origin, size, capsuleDirection, angle, direction, contactFilter, results, distance);

    public static int UnityCapsuleCast(Vector2 origin, Vector2 size, CapsuleDirection2D capsuleDirection, float angle,
        Vector2 direction, ContactFilter2D contactFilter, List<RaycastHit2D> results, float distance = Mathf.Infinity) =>
        CapsuleHits2D("capsuleContactAll2", origin, size, capsuleDirection, angle, direction, contactFilter, results, distance);

    private static int CapsuleHits2D(string kind, Vector2 origin, Vector2 size, CapsuleDirection2D axis,
        float angle, Vector2 direction, ContactFilter2D filter, IList<RaycastHit2D> results, float distance)
    {
        var (delta, radius) = Capsule(size, axis, angle);
        return Queries.RoundHits2D(kind, origin, radius, direction, filter, results, distance, delta);
    }

    public static int OverlapPoint(Vector2 point, ContactFilter2D contactFilter, Collider2D[] results) =>
        Queries.RoundArea2D(point, 0, contactFilter, results);

    public static int OverlapPoint(Vector2 point, ContactFilter2D contactFilter, List<Collider2D> results) =>
        Queries.RoundArea2D(point, 0, contactFilter, results);

    public static int OverlapCircle(Vector2 point, float radius, ContactFilter2D contactFilter, Collider2D[] results) =>
        Queries.RoundArea2D(point, radius, contactFilter, results);

    public static int OverlapCircle(Vector2 point, float radius, ContactFilter2D contactFilter, List<Collider2D> results) =>
        Queries.RoundArea2D(point, radius, contactFilter, results);

    public static int UnityOverlapCircle(Vector2 point, float radius, ContactFilter2D contactFilter, Collider2D[] results) =>
        OverlapCircle(point, radius, contactFilter, results);

    public static int UnityOverlapCircle(Vector2 point, float radius, ContactFilter2D contactFilter, List<Collider2D> results) =>
        OverlapCircle(point, radius, contactFilter, results);

    public static int OverlapBox(Vector2 point, Vector2 size, float angle, ContactFilter2D contactFilter,
        Collider2D[] results) => Queries.BoxArea2D(point, size * .5f, BoxRotation(angle), contactFilter, results);

    public static int OverlapBox(Vector2 point, Vector2 size, float angle, ContactFilter2D contactFilter,
        List<Collider2D> results) => Queries.BoxArea2D(point, size * .5f, BoxRotation(angle), contactFilter, results);

    public static int OverlapArea(Vector2 pointA, Vector2 pointB, ContactFilter2D contactFilter, Collider2D[] results) =>
        Queries.BoxArea2D(pointA * .5f + pointB * .5f, AreaHalf(pointA, pointB), Quaternion.identity, contactFilter, results);

    public static int OverlapArea(Vector2 pointA, Vector2 pointB, ContactFilter2D contactFilter, List<Collider2D> results) =>
        Queries.BoxArea2D(pointA * .5f + pointB * .5f, AreaHalf(pointA, pointB), Quaternion.identity, contactFilter, results);

    public static int OverlapCapsule(Vector2 point, Vector2 size, CapsuleDirection2D direction, float angle,
        ContactFilter2D contactFilter, Collider2D[] results) =>
        CapsuleArea2D(point, size, direction, angle, contactFilter, results);

    public static int OverlapCapsule(Vector2 point, Vector2 size, CapsuleDirection2D direction, float angle,
        ContactFilter2D contactFilter, List<Collider2D> results) =>
        CapsuleArea2D(point, size, direction, angle, contactFilter, results);

    private static int CapsuleArea2D(Vector2 point, Vector2 size, CapsuleDirection2D direction, float angle,
        ContactFilter2D filter, IList<Collider2D> results)
    {
        var (delta, radius) = Capsule(size, direction, angle);
        return Queries.RoundArea2D(point - delta, radius, filter, results, point + delta);
    }
}

internal static partial class Queries
{
    // Pedir apenas a capacidade disponível só é correto quando a ponte já
    // aplicou todos os filtros. Um contato descartado não ocupa espaço.
    internal static string FilteredKind2D<T>(string kind, ContactFilter2D filter, IList<T> results) =>
        results is T[] buffer && !filter.useDepth && (typeof(T) == typeof(Collider2D) || !filter.useNormalAngle)
            ? Limited(kind, buffer.Length) : kind;

    // A ponte já filtra camadas e gatilhos e ordena os resultados. Consumir
    // diretamente o texto evita materializar um array com todos os acertos
    // quando o script só precisa dos primeiros que passam pelos demais filtros.
    private struct Results<T>
    {
        private readonly T[]? buffer;
        private readonly IList<T> results;
        internal int Count { get; private set; }

        internal Results(IList<T> results)
        {
            ArgumentNullException.ThrowIfNull(results);
            this.results = results;
            buffer = results as T[];
            if (buffer == null) results.Clear();
        }

        internal readonly bool Full => buffer != null && Count >= buffer.Length;

        internal void Add(T value)
        {
            if (buffer != null) buffer[Count] = value;
            else results.Add(value);
            ++Count;
        }
    }

    internal static int RoundHits2D(string kind, Vector2 origin, float radius, Vector2 direction,
        ContactFilter2D filter, IList<RaycastHit2D> results, float distance, Vector2? delta = null)
    {
        if (results is RaycastHit2D[] { Length: 0 }) return 0;
        Vector3? end = delta.HasValue ? (Vector3)(origin + delta.Value) : null;
        string hits = CastText(FilteredKind2D(kind, filter, results), origin - delta.GetValueOrDefault(), direction, distance,
            filter.QueryMask, filter.useTriggers, radius, end);
        return FilterHits2D(hits, origin, direction, filter, results, kind == "castAll2" ? radius : null);
    }

    internal static int FilterHits2D(ReadOnlySpan<char> hits, Vector2 origin, Vector2 direction,
        ContactFilter2D filter, IList<RaycastHit2D> results, float? radius = null)
    {
        var output = new Results<RaycastHit2D>(results);
        foreach (var range in hits.Split(';'))
        {
            if (output.Full || hits[range].IsEmpty) break;
            var hit = DecodeHit(hits[range]);
            if (hit.collider is not Collider2D collider || filter.IsFilteringNormalAngle(hit.normal) ||
                filter.IsFilteringDepth(collider.gameObject)) continue;
            output.Add(radius.HasValue ? new RaycastHit2D(hit, radius.Value) : new RaycastHit2D(hit, origin, direction));
        }
        return output.Count;
    }

    internal static int RoundArea2D(Vector2 point, float radius, ContactFilter2D filter,
        IList<Collider2D> results, Vector2? end = null)
    {
        if (results is Collider2D[] { Length: 0 }) return 0;
        string kind = FilteredKind2D(end.HasValue ? "capsuleFiltered2" : "areaFiltered2", filter, results);
        string ids = Areas(kind, point, radius, filter.QueryMask, filter.useTriggers, end);
        return FilterArea2D(ids, filter, results);
    }

    internal static int BoxArea2D(Vector2 point, Vector2 half, Quaternion rotation,
        ContactFilter2D filter, IList<Collider2D> results)
    {
        if (results is Collider2D[] { Length: 0 }) return 0;
        string ids = BoxText(FilteredKind2D("box2", filter, results), point, half, rotation, filter.QueryMask, filter.useTriggers);
        return FilterArea2D(ids, filter, results);
    }

    private static int FilterArea2D(ReadOnlySpan<char> ids, ContactFilter2D filter, IList<Collider2D> results)
    {
        var output = new Results<Collider2D>(results);
        // Sobreposições não têm direção de impacto. A faixa angular é ignorada.
        foreach (var range in ids.Split(','))
        {
            if (output.Full || ids[range].IsEmpty) break;
            if (Decode(ids[range]) is Collider2D collider && !filter.IsFilteringDepth(collider.gameObject))
                output.Add(collider);
        }
        return output.Count;
    }
}
