// SPDX-License-Identifier: MIT
namespace Somnium;

public enum ForceMode { Force = 0, Impulse = 1, VelocityChange = 2, Acceleration = 5 }
public enum ForceMode2D { Force, Impulse }
public enum RigidbodyType2D { Dynamic, Kinematic, Static }
public enum CollisionDetectionMode { Discrete, Continuous, ContinuousSpeculative = 3 }
public enum CollisionDetectionMode2D { Discrete, Continuous }
public enum RigidbodyInterpolation { None, Interpolate, Extrapolate }
public enum RigidbodyInterpolation2D { None, Interpolate, Extrapolate }
public enum CapsuleDirection2D { Vertical, Horizontal }
public enum PhysicsMaterialCombine { Default, Average, Minimum, Multiply, Maximum, Mean }

[Flags]
public enum RigidbodyConstraints
{
    None = 0, FreezePositionX = 2, FreezePositionY = 4, FreezePositionZ = 8,
    FreezeRotationX = 16, FreezeRotationY = 32, FreezeRotationZ = 64,
    FreezePosition = FreezePositionX | FreezePositionY | FreezePositionZ,
    FreezeRotation = FreezeRotationX | FreezeRotationY | FreezeRotationZ,
    FreezeAll = FreezePosition | FreezeRotation
}

[Flags]
public enum RigidbodyConstraints2D
{
    None = 0, FreezePositionX = 1, FreezePositionY = 2, FreezeRotation = 4,
    FreezePosition = FreezePositionX | FreezePositionY,
    FreezeAll = FreezePosition | FreezeRotation
}

public partial class Rigidbody
{
    private protected float ReadBody(string key) => (float)Host.Number(gameObject.Send("bodyGet", key));
    private protected void WriteBody(string key, float value) => gameObject.Send("bodySet", key, value);

    public float mass { get => ReadBody("mass"); set => WriteBody("mass", value); }
    public CollisionDetectionMode collisionDetectionMode
    {
        get => (CollisionDetectionMode)(int)ReadBody("continuous");
        set => WriteBody("continuous", value switch
        {
            CollisionDetectionMode.Discrete => 0,
            CollisionDetectionMode.Continuous => 1,
            CollisionDetectionMode.ContinuousSpeculative when this is not Rigidbody2D => 3,
            _ => throw new ArgumentOutOfRangeException(nameof(value))
        });
    }
    public bool useGravity { get => ReadBody("gravity") != 0; set => WriteBody("gravity", value ? 1 : 0); }
    public bool isKinematic { get => ReadBody("type") == 1; set => WriteBody("type", value ? 1 : 0); }
    public float linearDamping { get => ReadBody("drag"); set => WriteBody("drag", value); }
    public float drag { get => linearDamping; set => linearDamping = value; }
    public float maxLinearVelocity
    {
        get => ReadBody("maxLinearVelocity");
        set => WriteBody("maxLinearVelocity", value);
    }
    public RigidbodyConstraints constraints
    {
        get => (RigidbodyConstraints)(((int)ReadBody("locks") << 1) | ((int)ReadBody("rotationLocks") << 4));
        set
        {
            WriteBody("locks", (int)(value & RigidbodyConstraints.FreezePosition) >> 1);
            WriteBody("rotationLocks", (int)(value & RigidbodyConstraints.FreezeRotation) >> 4);
        }
    }
    public void UnityAddForce(Vector3 force) => UnityAddForce(force, ForceMode.Force);
    public void UnityAddForce(Vector3 force, ForceMode mode) => ApplyForce("unityForce", force, mode);
    public void UnityAddForce(float x, float y, float z, ForceMode mode = ForceMode.Force) =>
        UnityAddForce(new Vector3(x, y, z), mode);
    public void UnityAddRelativeForce(Vector3 force, ForceMode mode = ForceMode.Force) =>
        UnityAddForce(rotation * force, mode);
    public void UnityAddRelativeForce(float x, float y, float z, ForceMode mode = ForceMode.Force) =>
        UnityAddRelativeForce(new Vector3(x, y, z), mode);
    public void AddForce(Vector3 force, ForceMode mode = ForceMode.Force) => ApplyForce("force", force, mode);
    private void ApplyForce(string op, Vector3 force, ForceMode mode)
    {
        string code = mode switch
        {
            ForceMode.Force => "0",
            ForceMode.Impulse => "1",
            ForceMode.VelocityChange => "2",
            ForceMode.Acceleration => "5",
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };
        gameObject.Send(op, code, force.x, force.y, force.z);
    }
    public Vector3 GetAccumulatedForce() => GetAccumulatedForce(Time.fixedDeltaTime);
    public Vector3 GetAccumulatedForce(float step)
    {
        if (!float.IsFinite(step) || step <= 0) throw new ArgumentOutOfRangeException(nameof(step));
        return Host.Vector(gameObject.Send("accumulatedForce", x: step));
    }
    public void ClearForce() => gameObject.Send("clearForce");
    public void AddForce(float x, float y, float z, ForceMode mode = ForceMode.Force) =>
        AddForce(new Vector3(x, y, z), mode);
    public void AddRelativeForce(Vector3 force, ForceMode mode = ForceMode.Force) =>
        AddForce(rotation * force, mode);
    public void AddRelativeForce(float x, float y, float z, ForceMode mode = ForceMode.Force) =>
        AddRelativeForce(new Vector3(x, y, z), mode);
}

public sealed partial class Rigidbody2D : Rigidbody
{
    internal Rigidbody2D(GameObject owner) : base(owner) { }
    public new CollisionDetectionMode2D collisionDetectionMode
    {
        get => (CollisionDetectionMode2D)base.collisionDetectionMode;
        set => base.collisionDetectionMode = (CollisionDetectionMode)value;
    }
    public new Vector2 velocity
    {
        get => (Vector2)base.velocity;
        set => base.velocity = new Vector3(value.x, value.y, base.velocity.z);
    }
    public new Vector2 linearVelocity { get => velocity; set => velocity = value; }
    public float linearVelocityX { get => velocity.x; set => velocity = new(value, velocity.y); }
    public float linearVelocityY { get => velocity.y; set => velocity = new(velocity.x, value); }
    public new Vector2 position
    {
        get => (Vector2)Host.Vector(gameObject.Send("position", "body2D"));
        set => gameObject.Send("setPosition", "body2D", value.x, value.y, transform.position.z);
    }
    public new float rotation
    {
        get => Host.Vector(gameObject.Send("rotation", "body2D")).z;
        set
        {
            var r = transform.eulerAngles;
            gameObject.Send("setRotation", "body2D", r.x, r.y, value);
        }
    }
    public float gravityScale { get => ReadBody("gravity"); set => WriteBody("gravity", value); }
    public bool simulated { get => ReadBody("simulated") != 0; set => WriteBody("simulated", value ? 1 : 0); }
    public bool useAutoMass { get => ReadBody("useAutoMass") != 0; set => WriteBody("useAutoMass", value ? 1 : 0); }
    public RigidbodyType2D bodyType
    {
        get => (RigidbodyType2D)(int)ReadBody("type");
        set => WriteBody("type", (int)value);
    }
    public new RigidbodyConstraints2D constraints
    {
        get => (RigidbodyConstraints2D)(((int)ReadBody("locks") & 3) | ((int)ReadBody("rotationLocks") & 4));
        set
        {
            WriteBody("locks", (int)(value & RigidbodyConstraints2D.FreezePosition));
            WriteBody("rotationLocks", (int)(value & RigidbodyConstraints2D.FreezeRotation));
        }
    }
    public void MovePosition(Vector2 target) => base.MovePosition(new(target.x, target.y, base.position.z));
    public void MoveRotation(float angle)
    {
        var r = transform.eulerAngles;
        gameObject.Send("moveRotation", "", r.x, r.y, angle);
    }
    public Vector2 totalForce
    {
        get => (Vector2)GetAccumulatedForce();
        set => gameObject.Send("setTotalForce2D", "", value.x, value.y);
    }
    public void AddForce(Vector2 force, ForceMode2D mode = ForceMode2D.Force) =>
        base.AddForce(force, TorqueMode(mode));
    public void UnityAddForce(Vector2 force, ForceMode2D mode = ForceMode2D.Force) =>
        base.UnityAddForce(force, TorqueMode(mode));
    public void UnityAddRelativeForce(Vector2 force, ForceMode2D mode = ForceMode2D.Force) =>
        UnityAddForce(GetRelativeVector(force), mode);
    public void AddForceX(float force, ForceMode2D mode = ForceMode2D.Force) =>
        UnityAddForce(new Vector2(force, 0), mode);
    public void AddForceY(float force, ForceMode2D mode = ForceMode2D.Force) =>
        UnityAddForce(new Vector2(0, force), mode);
    public void AddRelativeForce(Vector2 force, ForceMode2D mode = ForceMode2D.Force) =>
        AddForce(GetRelativeVector(force), mode);
    public void AddRelativeForceX(float force, ForceMode2D mode = ForceMode2D.Force) =>
        UnityAddForce(GetRelativeVector(new Vector2(force, 0)), mode);
    public void AddRelativeForceY(float force, ForceMode2D mode = ForceMode2D.Force) =>
        UnityAddForce(GetRelativeVector(new Vector2(0, force)), mode);

    public Vector2 ClosestPoint(Vector2 position) => Physics2D.ClosestPoint(position, this);
    public bool OverlapPoint(Vector2 point) => GetComponent<Collider2D>()?.OverlapPoint(point) == true;
    public ColliderDistance2D Distance(Collider2D collider) =>
        Physics2D.Distance(GetComponent<Collider2D>(), collider);
    public ColliderDistance2D Distance(Vector2 thisPosition, float thisAngle, Collider2D collider,
        Vector2 position, float angle) =>
        Physics2D.Distance(GetComponent<Collider2D>(), thisPosition, thisAngle, collider, position, angle);
}

public partial class Collider
{
    private float Coefficient(string key) => (float)Host.Number(gameObject.Send("bodyGet", key));
    private void Combine(string key, PhysicsMaterialCombine value)
    {
        if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
        gameObject.Send("bodySet", key, (int)value);
    }
    public float friction { get => Coefficient("friction"); set => gameObject.Send("bodySet", "friction", value); }
    public float dynamicFriction { get => friction; set => friction = value; }
    public float staticFriction { get => Coefficient("staticFriction"); set => gameObject.Send("bodySet", "staticFriction", value); }
    public float bounciness { get => Coefficient("bounce"); set => gameObject.Send("bodySet", "bounce", value); }
    public PhysicsMaterialCombine frictionCombine
    {
        get => (PhysicsMaterialCombine)(int)Coefficient("frictionCombine");
        set => Combine("frictionCombine", value);
    }
    public PhysicsMaterialCombine bounceCombine
    {
        get => (PhysicsMaterialCombine)(int)Coefficient("bounceCombine");
        set => Combine("bounceCombine", value);
    }
    private protected Vector3 Read(string key) => Host.Vector(gameObject.Send("bodyGet", key));
    private protected void Write(string key, Vector3 v) => gameObject.Send("bodySet", key, v.x, v.y, v.z);
    private protected int CapsuleAxis
    {
        get => (int)Coefficient("capsuleAxis");
        set => gameObject.Send("bodySet", "capsuleAxis", value);
    }
    // A ponte pode manter uma pose anterior enquanto a sincronização está suspensa.
    internal Vector3 ShapePosition
    {
        get
        {
            var value = gameObject.Send("bodyGet", "shapePosition");
            return value.Length != 0 ? Host.Vector(value) : transform.position;
        }
    }
    internal Quaternion ShapeRotation
    {
        get
        {
            var value = gameObject.Send("bodyGet", "shapeRotation");
            var angles = value.Length != 0 ? Host.Vector(value) : transform.eulerAngles;
            return this is Collider2D ? Quaternion.Euler(0, 0, angles.z % 360) :
                Quaternion.Euler(angles.x % 360, angles.y % 360, angles.z % 360);
        }
    }
    public Bounds bounds => ColliderGeometry.WorldBounds(this);
    public Vector3 ClosestPointOnBounds(Vector3 position) => bounds.ClosestPoint(position);
    internal (Vector3 half, Vector3 offset, int axis) ReadGeometry() =>
        (Read("bounds") * .5f, Read("offset"), this is CapsuleCollider or CapsuleCollider2D ? CapsuleAxis : -1);
    public Vector3 ClosestPoint(Vector3 position) => ColliderGeometry.ClosestPoint(position, this);
}

// As faces estáticas são preparadas no editor e pertencem ao projeto.
public sealed class MeshCollider : Collider
{
    internal MeshCollider(GameObject owner) : base(owner) { }
    public bool convex => false;
}

public sealed class TerrainCollider : Collider
{
    internal TerrainCollider(GameObject owner) : base(owner) { }
}

public sealed class BoxCollider : Collider
{
    internal BoxCollider(GameObject owner) : base(owner) { }
    public Vector3 size { get => Read("size"); set => Write("size", value); }
    public Vector3 center { get => Read("offset"); set => Write("offset", value); }
}

public sealed class SphereCollider : Collider
{
    internal SphereCollider(GameObject owner) : base(owner) { }
    public float radius
    {
        get => Read("size").x / 2;
        set => Write("size", Vector3.one * (2 * value));
    }
    public Vector3 center { get => Read("offset"); set => Write("offset", value); }
}

public sealed class CapsuleCollider : Collider
{
    internal CapsuleCollider(GameObject owner) : base(owner) { }
    public Vector3 center { get => Read("offset"); set => Write("offset", value); }
    public int direction
    {
        get => CapsuleAxis;
        set
        {
            if ((uint)value > 2) throw new ArgumentOutOfRangeException(nameof(value));
            int old = CapsuleAxis;
            if (old == value) return;
            var size = Read("size");
            (size[old], size[value]) = (size[value], size[old]);
            Write("size", size);
            CapsuleAxis = value;
        }
    }
    public float radius
    {
        get
        {
            int axis = CapsuleAxis;
            var size = Read("size");
            return .5f * MathF.Min(MathF.Abs(size[(axis + 1) % 3]), MathF.Abs(size[(axis + 2) % 3]));
        }
        set
        {
            int axis = CapsuleAxis;
            var size = Read("size");
            size[(axis + 1) % 3] = size[(axis + 2) % 3] = 2 * value;
            Write("size", size);
        }
    }
    public float height
    {
        get => MathF.Abs(Read("size")[CapsuleAxis]);
        set
        {
            var size = Read("size");
            size[CapsuleAxis] = value;
            Write("size", size);
        }
    }
}

public partial class Collider2D : Collider
{
    internal Collider2D(GameObject owner) : base(owner) { }
    public float density
    {
        get => (float)Host.Number(gameObject.Send("bodyGet", "density"));
        set => gameObject.Send("bodySet", "density", value);
    }
    public new Rigidbody2D? attachedRigidbody => GetComponent<Rigidbody2D>();
    public Vector2 offset
    {
        get => (Vector2)Read("offset");
        set => Write("offset", new Vector3(value.x, value.y, Read("offset").z));
    }
    public Vector2 ClosestPoint(Vector2 point) => Physics2D.ClosestPoint(point, this);
    public bool OverlapPoint(Vector2 point) => ColliderGeometry.OverlapPoint(this, point);
    public ColliderDistance2D Distance(Collider2D collider) => Physics2D.Distance(this, collider);
    public ColliderDistance2D Distance(Vector2 thisPosition, float thisAngle, Collider2D collider,
        Vector2 position, float angle) =>
        Physics2D.Distance(this, thisPosition, thisAngle, collider, position, angle);
}

public sealed class BoxCollider2D : Collider2D
{
    internal BoxCollider2D(GameObject owner) : base(owner) { }
    public Vector2 size
    {
        get => (Vector2)Read("size");
        set => Write("size", new Vector3(value.x, value.y, Read("size").z));
    }
}

public sealed class CircleCollider2D : Collider2D
{
    internal CircleCollider2D(GameObject owner) : base(owner) { }
    public float radius
    {
        get => Read("size").x / 2;
        set => Write("size", new Vector3(2 * value, 2 * value, Read("size").z));
    }
}

public sealed class CapsuleCollider2D : Collider2D
{
    internal CapsuleCollider2D(GameObject owner) : base(owner) { }
    public Vector2 size
    {
        get => (Vector2)Read("size");
        set => Write("size", new Vector3(value.x, value.y, Read("size").z));
    }
    public CapsuleDirection2D direction
    {
        get => CapsuleAxis == 0 ? CapsuleDirection2D.Horizontal : CapsuleDirection2D.Vertical;
        set => CapsuleAxis = value switch
        {
            CapsuleDirection2D.Vertical => 1,
            CapsuleDirection2D.Horizontal => 0,
            _ => throw new ArgumentOutOfRangeException(nameof(value))
        };
    }
}

public sealed partial class Collision2D
{
    internal Collision2D(GameObject self, GameObject other, bool ended = false)
    {
        gameObject = other;
        otherCollider = (Collider2D)self.QueryCollider();
        points = ended ? [] : ContactReader.Points2D(self, other);
        relativeVelocity = (Vector2)Host.Vector(self.Send("relativeVelocity", other.id));
    }
    public GameObject gameObject { get; }
    public Transform transform => gameObject.transform;
    public Collider2D collider => (Collider2D)gameObject.QueryCollider();
    public Collider2D otherCollider { get; }
    public Rigidbody2D? rigidbody => collider.attachedRigidbody;
    public Rigidbody2D? otherRigidbody => otherCollider.attachedRigidbody;
    public Vector2 relativeVelocity { get; }
}
