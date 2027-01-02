// SPDX-License-Identifier: MIT
namespace Somnium;

public struct ColliderDistance2D
{
    internal ColliderDistance2D(Vector2 normal) => this.normal = normal;

    public Vector2 pointA { get; set; }
    public Vector2 pointB { get; set; }
    public Vector2 normal { get; }
    public float distance { get; set; }
    public bool isValid { get; set; }
    public readonly bool isOverlapped => distance < 0;
}

public static partial class Physics2D
{
    public static ColliderDistance2D Distance(Collider2D? colliderA, Collider2D? colliderB) =>
        ColliderGeometry.Distance(colliderA, null, 0, colliderB, null, 0);

    public static ColliderDistance2D Distance(Collider2D? colliderA, Vector2 positionA, float angleA,
        Collider2D? colliderB, Vector2 positionB, float angleB) =>
        ColliderGeometry.Distance(colliderA, positionA, angleA, colliderB, positionB, angleB);

    public static Vector2 ClosestPoint(Vector2 position, Collider2D? collider) =>
        ColliderGeometry.ClosestPoint(position, collider);

    public static Vector2 ClosestPoint(Vector2 position, Rigidbody2D? rigidbody) =>
        rigidbody ? ClosestPoint(position, rigidbody.GetComponent<Collider2D>()) : position;
}

public static partial class Physics
{
    public static Vector3 ClosestPoint(Vector3 point, Collider collider, Vector3 position, Quaternion rotation) =>
        ColliderGeometry.ClosestPoint(point, collider, position, rotation);

    public static bool ComputePenetration(Collider colliderA, Vector3 positionA, Quaternion rotationA,
        Collider colliderB, Vector3 positionB, Quaternion rotationB, out Vector3 direction, out float distance) =>
        ColliderGeometry.Penetration(colliderA, positionA, rotationA, colliderB, positionB, rotationB,
            out direction, out distance);
}

// Como em native/physics.cpp, cada primitiva é um núcleo (caixa, segmento ou ponto)
// dilatado pelo raio. Uma pose explícita gira o núcleo e o deslocamento, sem escrever
// no Transform. Os limites mundiais e a projeção usam a mesma forma orientada.
internal static class ColliderGeometry
{
    // Margem mundial por caixa para Distance e ClosestPoint em XY. Não dilata
    // bounds, OverlapPoint, a geometria de simulação ou as consultas em 3D.
    private const double BoxDistanceMargin2D = .01;

    // Precisão dupla para projetar arestas quase paralelas e tratar tangências.
    private readonly struct V(double x, double y, double z = 0)
    {
        internal readonly double X = x, Y = y, Z = z;
        internal V(Vector3 p) : this(p.x, p.y, p.z) { }
        internal Vector2 XY => new((float)X, (float)Y);
        internal Vector3 XYZ => new((float)X, (float)Y, (float)Z);
        internal double Dot(V b) => X * b.X + Y * b.Y + Z * b.Z;
        internal double Square => Dot(this);
        internal V Cross(V b) => new(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);
        internal V Perpendicular => new(-Y, X);
        public static V operator +(V a, V b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V operator -(V a, V b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static V operator *(V a, double k) => new(a.X * k, a.Y * k, a.Z * k);
    }

    private readonly struct Shape
    {
        internal readonly V Center;
        internal readonly double Radius;
        private readonly bool centeredAxis2D;
        private readonly V x, y, z;

        internal Shape(Collider collider, Vector3 position, Quaternion rotation, bool distanceQuery = false)
        {
            var (half, offset, axis) = collider.ReadGeometry();
            if (collider is Collider2D) position.z = offset.z = 0;

            var q = new V(rotation.x, rotation.y, rotation.z);
            double w = rotation.w, norm = q.Square + w * w;
            centeredAxis2D = distanceQuery && q.Square == 0 && offset.x == 0 && offset.y == 0;
            if (!double.IsFinite(norm) || !float.IsFinite(position.x) || !float.IsFinite(position.y) ||
                !float.IsFinite(position.z))
                throw new ArgumentException("Use posição e rotação finitas para o colisor.");
            V Rotate(V v) => norm > 0 ? v + q.Cross(v * w + q.Cross(v)) * (2 / norm) : v;
            Center = new V(position) + Rotate(new V(offset));
            if (collider is BoxCollider2D && distanceQuery)
                Radius = BoxDistanceMargin2D;
            else if (collider is not (BoxCollider or BoxCollider2D))
            {
                Radius = axis == 0 ? half.y : half.x;
                // Uma esfera, ou uma cápsula curta, não tem segmento interno.
                float extent = axis < 0 ? 0 : MathF.Max(0, half[axis] - (float)Radius);
                half = default;
                if (axis >= 0) half[axis] = extent;
            }
            x = Rotate(new V(half.x, 0));
            y = Rotate(new V(0, half.y));
            z = Rotate(new V(0, 0, half.z));
        }

        // A distância externa usa o plano mundial e o alcance em float.
        // Na penetração, meça a projeção das testemunhas já publicadas.
        // Restrito à margem padrão e a uma face única, sem giro ou offset.
        internal double DiskGap(Shape disk, V outward, V boxPoint, V diskPoint, double gap)
        {
            if (!centeredAxis2D || !disk.centeredAxis2D || Radius != .01 ||
                (Math.Abs(outward.X) != 1 && Math.Abs(outward.Y) != 1) ||
                (disk.Center - Center).Dot(outward) <= 0) return gap;
            float face = (float)(Center.Dot(outward) + Math.Abs(x.Dot(outward)) + Math.Abs(y.Dot(outward)));
            float witness = (float)boxPoint.Dot(outward);
            if (face + (float)Radius != witness) return gap;
            float reach = (float)disk.Radius + (float)Radius;
            float local = (float)disk.Center.Dot(outward) - face;
            float rounded = gap > 0 ? local - reach : (float)diskPoint.Dot(outward) - witness;
            if (!float.IsFinite(rounded) || Math.Sign(rounded) != Math.Sign(gap)) return gap;
            // Limite o erro à precisão local das duas projeções. Coordenadas
            // mundiais grandes podem eliminar a separação na subtração.
            float scale = MathF.Max(MathF.Abs(local), reach);
            return Math.Abs(rounded - gap) <= 2 * (MathF.BitIncrement(scale) - scale) ? rounded : gap;
        }

        internal int HalfEdges(Span<V> edges)
        {
            int count = 0;
            if (x.Square > 0) edges[count++] = x;
            if (y.Square > 0) edges[count++] = y;
            if (z.Square > 0) edges[count++] = z;
            return count;
        }

        // Projeta as semiarestas sobre cada eixo mundial. Nas cápsulas, só
        // o segmento gira. A esfera das pontas contribui com o mesmo raio.
        internal Bounds WorldBounds(float? depth)
        {
            static double Span(double a, double b, double c) => Math.Abs(a) + Math.Abs(b) + Math.Abs(c);
            var center = Center.XYZ;
            if (depth is float zPosition) center.z = zPosition;
            return new Bounds
            {
                center = center,
                extents = new Vector3(
                    (float)(Span(x.X, y.X, z.X) + Radius),
                    (float)(Span(x.Y, y.Y, z.Y) + Radius),
                    depth.HasValue ? 0 : (float)(Span(x.Z, y.Z, z.Z) + Radius))
            };
        }

        internal V Closest(V point, out bool inside)
        {
            if (!double.IsFinite(point.Square)) throw new ArgumentException("Use um ponto finito.", nameof(point));
            V delta = point - Center;
            V Projection(V e) => e.Square > 0 ? e * Math.Clamp(delta.Dot(e) / e.Square, -1, 1) : default;
            V nearest = Center + Projection(x) + Projection(y) + Projection(z);
            V gap = point - nearest;
            double length = Math.Sqrt(gap.Square);
            inside = length <= Radius + 1e-12;
            return inside ? point : nearest + gap * (Radius / length);
        }
    }

    // Diferença de Minkowski dos núcleos. As semiarestas de ambos geram um único
    // polígono (2D) ou poliedro (3D). O maior intervalo de separação projetado
    // fornece tanto a distância externa quanto a menor translação para sair.
    private ref struct Separation(V delta, ReadOnlySpan<V> halfEdges)
    {
        private readonly ReadOnlySpan<V> edges = halfEdges;
        internal V Normal;
        internal double Gap = double.NegativeInfinity;

        private void Project(V axis)
        {
            double square = axis.Square;
            if (!(square > 0)) return;
            V unit = axis * (1 / Math.Sqrt(square));
            double gap = delta.Dot(unit);
            if (gap < 0)
            {
                gap = -gap;
                unit *= -1;
            }
            foreach (var edge in edges) gap -= Math.Abs(edge.Dot(unit));
            if (gap <= Gap) return;
            Gap = gap;
            Normal = unit;
        }

        internal void Find(bool flat, double radius)
        {
            // Eixos de desempate para centros coincidentes e formas degeneradas.
            Project(new V(flat ? -1 : 1, 0));
            Project(new V(0, flat ? -1 : 1));
            if (!flat) Project(new V(0, 0, 1));
            for (int i = 0; i < edges.Length; ++i)
            {
                V e = edges[i];
                if (flat) Project(e.Perpendicular);
                else
                {
                    // Normais das faces e produtos vetoriais das arestas.
                    for (int j = 0; j < i; ++j) Project(e.Cross(edges[j]));
                    if (edges.Length <= 2)
                    {
                        Project(e.Perpendicular);
                        Project(new V(0, -e.Z, e.Y));
                    }
                }
            }

            // Para dois paralelepípedos basta o teste dos eixos separadores.
            // Nos demais casos, o ponto mais próximo pode cair num vértice ou
            // numa aresta. Há no máximo quatro semiarestas e 16 combinações.
            if (flat || radius > 0)
            {
                for (int mask = 0; mask < 1 << edges.Length; ++mask)
                {
                    V vertex = delta;
                    for (int i = 0; i < edges.Length; ++i)
                        vertex += edges[i] * ((mask & (1 << i)) == 0 ? -1 : 1);
                    Project(vertex);
                    if (flat) continue;
                    for (int i = 0; i < edges.Length; ++i)
                    {
                        if ((mask & (1 << i)) != 0) continue;
                        V e = edges[i];
                        Project(vertex - e * (vertex.Dot(e) / e.Square));
                    }
                }
            }
            Gap -= radius;
            if (Math.Abs(Gap) < 1e-12) Gap = 0;
        }
    }

    // Na face de apoio em 2D, uma aresta perpendicular à normal pode deslizar
    // ao longo da tangente. As demais contribuem com uma extremidade fixa.
    private static (V center, double half) Support(Shape shape, ReadOnlySpan<V> edges, V toward)
    {
        V center = shape.Center + toward * shape.Radius;
        double half = 0;
        foreach (var edge in edges)
        {
            double projected = edge.Dot(toward);
            if (projected * projected <= 1e-24 * edge.Square) half += Math.Sqrt(edge.Square);
            else center += edge * Math.Sign(projected);
        }
        return (center, half);
    }

    private static bool Valid2D(Collider2D? c) =>
        c is (BoxCollider2D or CircleCollider2D or CapsuleCollider2D) && c.gameObject.activeInHierarchy;

    private static bool Valid3D(Collider? c) => c is (BoxCollider or SphereCollider or CapsuleCollider) && !c.Dead;

    private static Shape At(Collider2D c, Vector2? position, float angle) =>
        position.HasValue
            ? new(c, position.Value, angle == 0 ? Quaternion.identity : Quaternion.Euler(0, 0, angle % 360), distanceQuery: true)
            : new(c, c.ShapePosition, c.ShapeRotation, distanceQuery: true);

    internal static Bounds WorldBounds(Collider collider)
    {
        if (!collider.gameObject.activeInHierarchy) return default;
        if (collider is MeshCollider or TerrainCollider)
            return new Bounds(Host.Vector(collider.gameObject.Send("bodyGet", "surfaceCenter")),
                Host.Vector(collider.gameObject.Send("bodyGet", "surfaceSize")));
        var position = collider.ShapePosition;
        var shape = new Shape(collider, position, collider.ShapeRotation);
        return shape.WorldBounds(collider is Collider2D ? position.z : null);
    }

    internal static Vector3 ClosestPoint(Vector3 point, Collider collider)
    {
        if (!collider.gameObject.activeInHierarchy) return point;
        if (collider is MeshCollider or TerrainCollider)
            return Host.Vector(collider.gameObject.Send("bodyGet", "surfaceClosest", point.x, point.y, point.z));
        var position = collider.ShapePosition;
        var shape = new Shape(collider, position, collider.ShapeRotation, distanceQuery: true);
        if (collider is Collider2D) point.z = 0;
        var result = shape.Closest(new V(point), out _).XYZ;
        if (collider is Collider2D) result.z = position.z;
        return result;
    }

    internal static ColliderDistance2D Distance(Collider2D? colliderA, Vector2? positionA, float angleA,
        Collider2D? colliderB, Vector2? positionB, float angleB)
    {
        if (!Valid2D(colliderA) || !Valid2D(colliderB)) return default;
        if (colliderA == colliderB) throw new ArgumentException("A distância requer dois colisores distintos.");
        var a = At(colliderA!, positionA, angleA);
        var b = At(colliderB!, positionB, angleB);
        Span<V> edges = stackalloc V[4];
        int split = a.HalfEdges(edges);
        int count = split + b.HalfEdges(edges[split..]);
        var pair = new Separation(a.Center - b.Center, edges[..count]);
        pair.Find(true, a.Radius + b.Radius);
        V n = pair.Normal, tangent = n.Perpendicular;
        var (pa, ha) = Support(a, edges[..split], n * -1);
        var (pb, hb) = Support(b, edges[split..count], n);
        double ta = pa.Dot(tangent), tb = pb.Dot(tangent);
        double low = Math.Max(ta - ha, tb - hb), high = Math.Min(ta + ha, tb + hb);
        double middle = (low + high) * .5;
        if (colliderA is BoxCollider2D || colliderB is BoxCollider2D)
        {
            // A pose chega em float. Se a projeção dos centros coincide nessa
            // precisão com a soma dos alcances, não gere penetração por arredondamento.
            double span = (a.Center - b.Center).Dot(n);
            if ((float)span == (float)(span - pair.Gap)) pair.Gap = 0;
            // Só a região interior da face. Nas quinas mantenha a projeção completa.
            if (pair.Gap != 0 && Math.Abs(ta - tb) + a.Radius + b.Radius < ha + hb)
            {
                if (colliderA is CircleCollider2D && colliderB is BoxCollider2D)
                    pair.Gap = b.DiskGap(a, n, pb, pa, pair.Gap);
                else if (colliderB is CircleCollider2D && colliderA is BoxCollider2D)
                    pair.Gap = a.DiskGap(b, n * -1, pa, pb, pair.Gap);
            }
            if (low < high && colliderA is BoxCollider2D && colliderB is BoxCollider2D)
            {
                // Faces paralelas admitem vários pares mínimos. Na separação,
                // interpole as extremidades opostas. No contato, recorte a face
                // incidente pela face de referência com as duas margens.
                double reach = ha + a.Radius + b.Radius;
                middle = pair.Gap > 0
                    ? ta + (tb - ta) * (ha / (ha + hb))
                    : (Math.Max(ta - reach, tb - hb) + Math.Min(ta + reach, tb + hb)) * .5;
                middle = Math.Clamp(middle, low, high);
            }
        }
        // A normal publicada aponta de pointB para pointA. Os pontos trocam
        // de lado na penetração. No toque usamos o limite do lado interno.
        return new ColliderDistance2D(pair.Gap > 0 ? n.XY : -n.XY)
        {
            pointA = (pa + tangent * (middle - ta)).XY,
            pointB = (pb + tangent * (middle - tb)).XY,
            distance = (float)pair.Gap,
            isValid = true
        };
    }

    internal static bool Penetration(Collider colliderA, Vector3 positionA, Quaternion rotationA,
        Collider colliderB, Vector3 positionB, Quaternion rotationB, out Vector3 direction, out float distance)
    {
        direction = default;
        distance = 0;
        if (!Valid3D(colliderA) || !Valid3D(colliderB)) return false;
        var a = new Shape(colliderA, positionA, rotationA);
        var b = new Shape(colliderB, positionB, rotationB);
        Span<V> edges = stackalloc V[6];
        int count = a.HalfEdges(edges);
        count += b.HalfEdges(edges[count..]);
        var pair = new Separation(a.Center - b.Center, edges[..count]);
        pair.Find(false, a.Radius + b.Radius);
        if (!(pair.Gap < 0)) return false;
        direction = pair.Normal.XYZ;
        distance = (float)-pair.Gap;
        return true;
    }

    internal static bool OverlapPoint(Collider2D collider, Vector2 point)
    {
        if (!Valid2D(collider))
            return collider.GetType() == typeof(Collider2D) && collider.gameObject.activeInHierarchy &&
                Physics2D.OverlapPointAll(point, includeTriggers: true).Contains(collider);
        new Shape(collider, collider.ShapePosition, collider.ShapeRotation).Closest(new V(point), out bool inside);
        return inside;
    }

    internal static Vector2 ClosestPoint(Vector2 point, Collider2D? collider) =>
        Valid2D(collider) ? At(collider!, null, 0).Closest(new V(point), out _).XY : point;

    internal static Vector3 ClosestPoint(Vector3 point, Collider collider, Vector3 position, Quaternion rotation) =>
        Valid3D(collider) ? new Shape(collider, position, rotation).Closest(new V(point), out _).XYZ : point;
}
