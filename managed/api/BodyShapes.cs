// SPDX-License-Identifier: MIT
namespace Somnium;

public partial class Rigidbody
{
    public Vector3 ClosestPointOnBounds(Vector3 position) =>
        GetComponent<Collider>()?.bounds.ClosestPoint(position) ?? this.position;

    public void SetDensity(float density)
    {
        if (!float.IsFinite(density) || density <= 0) throw new ArgumentOutOfRangeException(nameof(density));
        if (this is Rigidbody2D || GetComponent<Collider>() is not { } shape) return;

        // Dimensões físicas nos eixos locais, já escaladas. Girar a caixa
        // envolvente mundial não altera o volume nem a massa do corpo.
        var size = shape.ReadGeometry().half * 2;
        double volume;
        if (shape is BoxCollider) volume = (double)size.x * size.y * size.z;
        else if (shape is SphereCollider) volume = Math.PI / 6 * size.x * size.x * size.x;
        else if (shape is CapsuleCollider capsule)
        {
            int axis = capsule.direction;
            double radius = size[(axis + 1) % 3] * .5;
            double cylinder = Math.Max(0, size[axis] - 2 * radius);
            volume = Math.PI * radius * radius * (cylinder + 4 * radius / 3);
        }
        else return;
        mass = (float)Math.Clamp(density * volume, .001, 100000);
    }
}

public sealed partial class Rigidbody2D
{
    public bool fixedAngle { get => freezeRotation; set => freezeRotation = value; }
    public float velocityX { get => linearVelocityX; set => linearVelocityX = value; }
    public float velocityY { get => linearVelocityY; set => linearVelocityY = value; }

    // A pose física 2D não contém a escala visual nem a profundidade da camada.
    public Matrix4x4 localToWorldMatrix =>
        Matrix4x4.TRS(position, Quaternion.Euler(0, 0, rotation), Vector3.one);

    // O formato atual associa uma única forma ao corpo. Suspender a simulação
    // preserva esse vínculo, mesmo quando a forma deixa de participar de consultas.
    public int attachedColliderCount => GetComponent<Collider2D>() == null ? 0 : 1;

    private Collider2D? AttachedShape(bool findTriggers)
    {
        var shape = GetComponent<Collider2D>();
        return !findTriggers && shape is { isTrigger: true } ? null : shape;
    }

    public int GetAttachedColliders(Collider2D[] results, bool findTriggers = true)
    {
        ArgumentNullException.ThrowIfNull(results);
        if (results.Length == 0 || AttachedShape(findTriggers) is not { } shape) return 0;
        results[0] = shape;
        return 1;
    }

    public int GetAttachedColliders(List<Collider2D> results, bool findTriggers = true)
    {
        ArgumentNullException.ThrowIfNull(results);
        results.Clear();
        if (AttachedShape(findTriggers) is not { } shape) return 0;
        results.Add(shape);
        return 1;
    }
}
