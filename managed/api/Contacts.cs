// SPDX-License-Identifier: MIT
namespace Somnium;

public readonly struct ContactPoint
{
    public Vector3 point { get; }
    public Vector3 normal { get; }
    public Vector3 impulse { get; }
    public Vector3 unityImpulse { get; }
    public float separation { get; }
    public Collider thisCollider { get; }
    public Collider otherCollider { get; }
    internal Vector3 Velocity { get; }

    internal ContactPoint(Collider self, ContactSample sample)
    {
        thisCollider = self;
        otherCollider = sample.Peer;
        point = sample.Point;
        normal = sample.Normal;
        impulse = sample.Impulse;
        // O contato esfera/caixa expõe o impulso normal do par aos dois
        // receptores. Preserve o impulso completo do receptor na API Somnium.
        unityImpulse = self is SphereCollider && sample.Peer is BoxCollider
            ? sample.Normal * sample.NormalImpulse
            : self is BoxCollider && sample.Peer is SphereCollider
                ? -sample.Normal * sample.NormalImpulse : sample.Impulse;
        Velocity = sample.Velocity;
        separation = sample.Separation;
    }
}

public readonly struct ContactPoint2D
{
    public Vector2 point { get; }
    public Vector2 normal { get; }
    public Vector2 relativeVelocity { get; }
    public float separation { get; }
    public float normalImpulse { get; }
    public float tangentImpulse { get; }
    public float friction { get; }
    public float bounciness { get; }
    public bool enabled => collider != null;
    public Collider2D collider { get; }
    public Collider2D otherCollider { get; }
    public Rigidbody2D? rigidbody => collider?.attachedRigidbody;
    public Rigidbody2D? otherRigidbody => otherCollider?.attachedRigidbody;

    internal ContactPoint2D(Collider2D self, ContactSample sample)
    {
        collider = (Collider2D)sample.Peer;
        otherCollider = self;
        point = sample.Point;
        normal = sample.Normal;
        relativeVelocity = sample.Velocity;
        separation = sample.Separation;
        normalImpulse = sample.NormalImpulse;
        tangentImpulse = sample.TangentImpulse;
        friction = sample.Friction;
        bounciness = sample.Bounce;
    }
}

public sealed partial class Collision
{
    private readonly ContactPoint[] points;
    public Vector3 impulse { get; }
    public Vector3 unityImpulse { get; }
    public GameObject thisGameObject { get; }
    public Vector3 thisLinearVelocity { get; }
    public Vector3 linearVelocity { get; }
    public Vector3 thisAngularVelocity { get; }
    public Vector3 angularVelocity { get; }
    public Transform thisTransform => thisGameObject.transform;
    public Collider thisCollider => thisGameObject.QueryCollider();
    public Rigidbody? thisRigidbody => thisGameObject.GetComponent<Rigidbody>();
    public Component? thisBody => thisRigidbody;
    public Component? body => rigidbody;
    // O portador de scripts escolhe esta convenção só para fontes UnityEngine.
    public Vector3 unityRelativeVelocity => points.Length == 0 ? -relativeVelocity : points[0].Velocity;
    public int contactCount => points.Length;
    public ContactPoint[] contacts => (ContactPoint[])points.Clone();
    public ContactPoint GetContact(int index) => ContactReader.At(points, index);
    public int GetContacts(ContactPoint[] contacts) => ContactReader.Copy(points, contacts);
    public int GetContacts(List<ContactPoint> contacts) => ContactReader.Copy(points, contacts);
}

public sealed partial class Collision2D
{
    private readonly ContactPoint2D[] points;
    public bool enabled => true;
    public Vector2 unityRelativeVelocity => points.Length == 0 ? -relativeVelocity : points[0].relativeVelocity;
    public int contactCount => points.Length;
    public ContactPoint2D[] contacts => (ContactPoint2D[])points.Clone();
    public ContactPoint2D GetContact(int index) => ContactReader.At(points, index);
    public int GetContacts(ContactPoint2D[] contacts) => ContactReader.Copy(points, contacts);
    public int GetContacts(List<ContactPoint2D> contacts) => ContactReader.Copy(points, contacts);
}

internal readonly record struct ContactSample(Collider Peer, Vector3 Point, Vector3 Normal, Vector3 Velocity,
    Vector3 Impulse, float Separation, float NormalImpulse, float TangentImpulse, float Friction, float Bounce,
    bool Sensor = false);

// Os pares pertencem ao último passo de cada mundo. Não recalcular interseções
// após a correção da posição ou ao mover os corpos dentro de um callback.
internal ref struct ContactReader
{
    private ReadOnlySpan<char> remaining;

    internal ContactReader(GameObject self, GameObject? other, bool sensors = false) =>
        remaining = self.Send("contactData", other?.id ?? "", sensors ? 1 : 0);

    internal bool Next(out ContactSample sample)
    {
        Span<Range> fields = stackalloc Range[18];
        while (!remaining.IsEmpty)
        {
            int end = remaining.IndexOf(';');
            var row = end < 0 ? remaining : remaining[..end];
            remaining = end < 0 ? default : remaining[(end + 1)..];
            int count = row.Split(fields, ',');
            if (count is not (1 or 18) || Runtime.QueryOwner(row[fields[0]]) is not { } owner) continue;
            Collider peer = owner.QueryCollider();
            if (count == 1)
                sample = new(peer, default, default, default, default, 0, 0, 0, 0, 0, true);
            else
                sample = new(peer, V(row, fields, 1), V(row, fields, 4), V(row, fields, 7), V(row, fields, 10),
                    F(row[fields[13]]), F(row[fields[14]]), F(row[fields[15]]), F(row[fields[16]]), F(row[fields[17]]));
            return true;
        }
        sample = default;
        return false;
    }

    private static float F(ReadOnlySpan<char> value) => (float)Host.Number(value);
    private static Vector3 V(ReadOnlySpan<char> row, ReadOnlySpan<Range> fields, int i) =>
        new(F(row[fields[i]]), F(row[fields[i + 1]]), F(row[fields[i + 2]]));

    internal static ContactPoint[] Points(GameObject self, GameObject other)
    {
        var reader = new ContactReader(self, other);
        if (!reader.Next(out var first)) return [];
        var collider = self.QueryCollider();
        if (reader.remaining.IsEmpty) return [new(collider, first)];
        List<ContactPoint> points = [new(collider, first)];
        while (reader.Next(out var sample)) points.Add(new(collider, sample));
        return points.ToArray();
    }

    internal static ContactPoint2D[] Points2D(GameObject self, GameObject other)
    {
        var reader = new ContactReader(self, other);
        if (!reader.Next(out var first)) return [];
        var collider = (Collider2D)self.QueryCollider();
        if (reader.remaining.IsEmpty) return [new(collider, first)];
        List<ContactPoint2D> points = [new(collider, first)];
        while (reader.Next(out var sample)) points.Add(new(collider, sample));
        return points.ToArray();
    }

    internal static T At<T>(T[] points, int index) =>
        (uint)index < (uint)points.Length ? points[index] : throw new ArgumentOutOfRangeException(nameof(index));

    internal static int Copy<T>(T[] points, T[] contacts)
    {
        ArgumentNullException.ThrowIfNull(contacts);
        int count = Math.Min(points.Length, contacts.Length);
        Array.Copy(points, contacts, count);
        return count;
    }

    internal static int Copy<T>(T[] points, List<T> contacts)
    {
        ArgumentNullException.ThrowIfNull(contacts);
        contacts.Clear();
        contacts.AddRange(points);
        return contacts.Count;
    }
}

public static partial class Physics2D
{
    // A Somnium associa uma forma física a cada objeto. Um tilemap pode
    // fornecer vários pontos, mas a lista de colisores não deve repeti-lo.
    private static int Collect(Component source, Collider2D? pair, ContactFilter2D filter,
        IList<ContactPoint2D>? points = null, IList<Collider2D>? colliders = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (points is List<ContactPoint2D> pl) pl.Clear();
        if (colliders is List<Collider2D> cl) cl.Clear();
        int capacity = points is ContactPoint2D[] pa ? pa.Length : colliders is Collider2D[] ca ? ca.Length : int.MaxValue;
        if (capacity == 0 || source.gameObject.GetComponent<Collider2D>() is not { } self) return 0;
        int count = 0;
        var reader = new ContactReader(source.gameObject, pair?.gameObject, points == null && filter.useTriggers);
        while (count < capacity && reader.Next(out var sample))
        {
            if (sample.Peer is not Collider2D peer ||
                filter.IsFilteringLayerMask(peer.gameObject) || filter.IsFilteringDepth(peer.gameObject) ||
                (!sample.Sensor && filter.IsFilteringNormalAngle(sample.Normal))) continue;
            if (points != null)
            {
                var point = new ContactPoint2D(self, sample);
                if (points is ContactPoint2D[] buffer) buffer[count] = point;
                else points.Add(point);
            }
            else if (colliders != null)
            {
                bool duplicate = false;
                for (int i = 0; i < count; ++i)
                    if (colliders[i] == peer) { duplicate = true; break; }
                if (duplicate) continue;
                if (colliders is Collider2D[] buffer) buffer[count] = peer;
                else colliders.Add(peer);
            }
            else return 1;
            ++count;
        }
        return count;
    }

    public static bool IsTouching(Collider2D collider1, Collider2D collider2) =>
        IsTouching(collider1, collider2, ContactFilter2D.noFilter);
    public static bool IsTouching(Collider2D collider1, Collider2D collider2, ContactFilter2D contactFilter) =>
        Collect(collider1, collider2 ?? throw new ArgumentNullException(nameof(collider2)), contactFilter) != 0;
    public static bool IsTouching(Collider2D collider, ContactFilter2D contactFilter) =>
        Collect(collider, null, contactFilter) != 0;
    public static bool IsTouchingLayers(Collider2D collider, int layerMask = AllLayers)
    {
        var filter = ContactFilter2D.noFilter;
        filter.SetLayerMask(layerMask);
        return IsTouching(collider, filter);
    }

    public static int GetContacts(Collider2D collider1, Collider2D collider2, ContactFilter2D contactFilter, ContactPoint2D[] contacts) =>
        Collect(collider1, collider2 ?? throw new ArgumentNullException(nameof(collider2)), contactFilter,
            points: contacts ?? throw new ArgumentNullException(nameof(contacts)));

    public static int GetContacts(Collider2D collider1, Collider2D collider2, ContactFilter2D contactFilter, List<ContactPoint2D> contacts) =>
        Collect(collider1, collider2 ?? throw new ArgumentNullException(nameof(collider2)), contactFilter,
            points: contacts ?? throw new ArgumentNullException(nameof(contacts)));

    public static int GetContacts(Collider2D collider, ContactPoint2D[] contacts) =>
        GetContacts(collider, ContactFilter2D.noFilter, contacts);
    public static int GetContacts(Collider2D collider, ContactFilter2D contactFilter, ContactPoint2D[] contacts) =>
        Collect(collider, null, contactFilter, points: contacts ?? throw new ArgumentNullException(nameof(contacts)));

    public static int GetContacts(Collider2D collider, List<ContactPoint2D> contacts) =>
        GetContacts(collider, ContactFilter2D.noFilter, contacts);
    public static int GetContacts(Collider2D collider, ContactFilter2D contactFilter, List<ContactPoint2D> contacts) =>
        Collect(collider, null, contactFilter, points: contacts ?? throw new ArgumentNullException(nameof(contacts)));

    public static int GetContacts(Collider2D collider, Collider2D[] colliders) =>
        GetContacts(collider, ContactFilter2D.noFilter, colliders);
    public static int GetContacts(Collider2D collider, ContactFilter2D contactFilter, Collider2D[] colliders) =>
        Collect(collider, null, contactFilter, colliders: colliders ?? throw new ArgumentNullException(nameof(colliders)));

    public static int GetContacts(Collider2D collider, List<Collider2D> colliders) =>
        GetContacts(collider, ContactFilter2D.noFilter, colliders);
    public static int GetContacts(Collider2D collider, ContactFilter2D contactFilter, List<Collider2D> colliders) =>
        Collect(collider, null, contactFilter, colliders: colliders ?? throw new ArgumentNullException(nameof(colliders)));

    public static int GetContacts(Rigidbody2D rigidbody, ContactPoint2D[] contacts) =>
        GetContacts(rigidbody, ContactFilter2D.noFilter, contacts);
    public static int GetContacts(Rigidbody2D rigidbody, ContactFilter2D contactFilter, ContactPoint2D[] contacts) =>
        Collect(rigidbody, null, contactFilter, points: contacts ?? throw new ArgumentNullException(nameof(contacts)));

    public static int GetContacts(Rigidbody2D rigidbody, List<ContactPoint2D> contacts) =>
        GetContacts(rigidbody, ContactFilter2D.noFilter, contacts);
    public static int GetContacts(Rigidbody2D rigidbody, ContactFilter2D contactFilter, List<ContactPoint2D> contacts) =>
        Collect(rigidbody, null, contactFilter, points: contacts ?? throw new ArgumentNullException(nameof(contacts)));

    public static int GetContacts(Rigidbody2D rigidbody, Collider2D[] colliders) =>
        GetContacts(rigidbody, ContactFilter2D.noFilter, colliders);
    public static int GetContacts(Rigidbody2D rigidbody, ContactFilter2D contactFilter, Collider2D[] colliders) =>
        Collect(rigidbody, null, contactFilter, colliders: colliders ?? throw new ArgumentNullException(nameof(colliders)));

    public static int GetContacts(Rigidbody2D rigidbody, List<Collider2D> colliders) =>
        GetContacts(rigidbody, ContactFilter2D.noFilter, colliders);
    public static int GetContacts(Rigidbody2D rigidbody, ContactFilter2D contactFilter, List<Collider2D> colliders) =>
        Collect(rigidbody, null, contactFilter, colliders: colliders ?? throw new ArgumentNullException(nameof(colliders)));
}

public partial class Collider2D
{
    public bool IsTouching(Collider2D collider) => IsTouching(collider, ContactFilter2D.noFilter);
    public bool IsTouching(Collider2D collider, ContactFilter2D contactFilter) =>
        Physics2D.IsTouching(this, collider, contactFilter);
    public bool IsTouching(ContactFilter2D contactFilter) => Physics2D.IsTouching(this, contactFilter);
    public bool IsTouchingLayers(int layerMask = Physics2D.AllLayers) =>
        Physics2D.IsTouchingLayers(this, layerMask);
    public int GetContacts(ContactPoint2D[] contacts) => Physics2D.GetContacts(this, contacts);
    public int GetContacts(ContactFilter2D contactFilter, ContactPoint2D[] contacts) =>
        Physics2D.GetContacts(this, contactFilter, contacts);
    public int GetContacts(List<ContactPoint2D> contacts) => Physics2D.GetContacts(this, contacts);
    public int GetContacts(ContactFilter2D contactFilter, List<ContactPoint2D> contacts) =>
        Physics2D.GetContacts(this, contactFilter, contacts);
    public int GetContacts(Collider2D[] colliders) => Physics2D.GetContacts(this, colliders);
    public int GetContacts(ContactFilter2D contactFilter, Collider2D[] colliders) =>
        Physics2D.GetContacts(this, contactFilter, colliders);
    public int GetContacts(List<Collider2D> colliders) => Physics2D.GetContacts(this, colliders);
    public int GetContacts(ContactFilter2D contactFilter, List<Collider2D> colliders) =>
        Physics2D.GetContacts(this, contactFilter, colliders);
}

public sealed partial class Rigidbody2D
{
    private Collider2D? ContactShape => gameObject.GetComponent<Collider2D>();
    public bool IsTouching(Collider2D collider) => IsTouching(collider, ContactFilter2D.noFilter);
    public bool IsTouching(Collider2D collider, ContactFilter2D contactFilter) =>
        ContactShape?.IsTouching(collider, contactFilter) ?? false;
    public bool IsTouching(ContactFilter2D contactFilter) => ContactShape?.IsTouching(contactFilter) ?? false;
    public bool IsTouchingLayers(int layerMask = Physics2D.AllLayers) =>
        ContactShape?.IsTouchingLayers(layerMask) ?? false;
    public int GetContacts(ContactPoint2D[] contacts) => Physics2D.GetContacts(this, contacts);
    public int GetContacts(ContactFilter2D contactFilter, ContactPoint2D[] contacts) =>
        Physics2D.GetContacts(this, contactFilter, contacts);
    public int GetContacts(List<ContactPoint2D> contacts) => Physics2D.GetContacts(this, contacts);
    public int GetContacts(ContactFilter2D contactFilter, List<ContactPoint2D> contacts) =>
        Physics2D.GetContacts(this, contactFilter, contacts);
    public int GetContacts(Collider2D[] colliders) => Physics2D.GetContacts(this, colliders);
    public int GetContacts(ContactFilter2D contactFilter, Collider2D[] colliders) =>
        Physics2D.GetContacts(this, contactFilter, colliders);
    public int GetContacts(List<Collider2D> colliders) => Physics2D.GetContacts(this, colliders);
    public int GetContacts(ContactFilter2D contactFilter, List<Collider2D> colliders) =>
        Physics2D.GetContacts(this, contactFilter, colliders);
}
