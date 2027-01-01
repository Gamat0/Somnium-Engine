// SPDX-License-Identifier: MIT
namespace Somnium;

public partial class Rigidbody
{
    // Move* conserva a pose anterior para interpolação. Atribuir position
    // ou rotation diretamente reposiciona o corpo sem desenhar o percurso.
    public Quaternion rotation
    {
        get => transform.worldRotation;
        set => transform.worldRotation = value;
    }

    public void MoveRotation(Quaternion rot)
    {
        var euler = BodyEuler(rot);
        gameObject.Send("moveRotation", "", euler.x, euler.y, euler.z);
    }
    public void Move(Vector3 position, Quaternion rotation)
    {
        if (!float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z))
            throw new ArgumentException("A posição exige números finitos.", nameof(position));
        MoveRotation(rotation);
        MovePosition(position);
    }

    public void AddExplosionForce(float explosionForce, Vector3 explosionPosition, float explosionRadius) =>
        AddExplosionForce(explosionForce, explosionPosition, explosionRadius, 0, ForceMode.Force);

    public void AddExplosionForce(float explosionForce, Vector3 explosionPosition, float explosionRadius,
        float upwardsModifier) =>
        AddExplosionForce(explosionForce, explosionPosition, explosionRadius, upwardsModifier, ForceMode.Force);

    public void AddExplosionForce(float explosionForce, Vector3 explosionPosition, float explosionRadius,
        float upwardsModifier = 0, ForceMode mode = ForceMode.Force)
    {
        if (this is Rigidbody2D || gameObject.PendingDestroy || !gameObject.activeInHierarchy || ReadBody("type") != 0)
            return;
        if (!float.IsFinite(explosionForce)) throw new ArgumentOutOfRangeException(nameof(explosionForce));
        if (!float.IsFinite(explosionRadius)) throw new ArgumentOutOfRangeException(nameof(explosionRadius));
        if (!float.IsFinite(upwardsModifier)) throw new ArgumentOutOfRangeException(nameof(upwardsModifier));
        if (!float.IsFinite(explosionPosition.x) || !float.IsFinite(explosionPosition.y) ||
            !float.IsFinite(explosionPosition.z))
            throw new ArgumentException("Use uma origem finita para a explosão.", nameof(explosionPosition));
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        if (explosionForce == 0) return;

        // A distância de atenuação é medida antes de rebaixar a origem.
        // O caso de raio nulo ou negativo conserva a força inteira.
        var collider = GetComponent<Collider>();
        var bounds = collider?.bounds ?? new Bounds(position, Vector3.zero);
        var point = bounds.ClosestPoint(explosionPosition);
        double x = (double)point.x - explosionPosition.x, y = (double)point.y - explosionPosition.y;
        double z = (double)point.z - explosionPosition.z;
        double strength = explosionForce;
        if (explosionRadius > 0)
        {
            double distance = Math.Sqrt(x * x + y * y + z * z);
            if (distance >= explosionRadius) return;
            strength *= 1 - distance / explosionRadius;
        }
        // A origem aparente pode se aproximar de outra face. Só a
        // coordenada Y da projeção muda em uma caixa alinhada ao mundo.
        double sourceY = (double)explosionPosition.y - upwardsModifier;
        double surfaceY = Math.Clamp(sourceY, bounds.min.y, bounds.max.y);
        point.y = (float)surfaceY;
        y = surfaceY - sourceY;
        double length = Math.Sqrt(x * x + y * y + z * z);
        if (length > 0) strength /= length;
        else
        {
            // Dentro do volume, o cálculo preserva o comprimento do
            // vetor até o centro de massa. Em coincidência exata, usa +Y.
            point = worldCenterOfMass;
            x = (double)point.x - explosionPosition.x;
            y = point.y - sourceY;
            z = (double)point.z - explosionPosition.z;
            if (x == 0 && y == 0 && z == 0) y = 1;
        }
        var force = new Vector3((float)(x * strength), (float)(y * strength), (float)(z * strength));
        AddForceAtPosition(force, point, mode);
    }
}

public sealed partial class Rigidbody2D
{
    // O referencial rígido usa somente XY e a rotação Z. A escala visual e
    // o centro do colisor não mudam o comprimento dos vetores do corpo.
    private static Vector2 RotateXY(Vector2 vector, float angle)
    {
        var (sin, cos) = Math.SinCos((angle % 360) * (Math.PI / 180));
        return new((float)(cos * vector.x - sin * vector.y), (float)(sin * vector.x + cos * vector.y));
    }

    public Vector2 GetPoint(Vector2 point) => GetVector(point - position);
    public Vector2 GetRelativePoint(Vector2 relativePoint) => position + GetRelativeVector(relativePoint);
    public Vector2 GetVector(Vector2 vector) => RotateXY(vector, -rotation);
    public Vector2 GetRelativeVector(Vector2 relativeVector) => RotateXY(relativeVector, rotation);

    private static float AngleZ(Quaternion rotation)
    {
        CheckBodyRotation(rotation);
        // Projeta o quatérnio no eixo Z. A componente Euler depende da
        // ordem dos outros dois eixos e dá outra resposta com inclinação.
        double z = rotation.z, w = rotation.w;
        return (float)(Math.Atan2(2 * z * w, w * w - z * z) * (180 / Math.PI));
    }

    public void SetRotation(float angle) => rotation = angle;
    public void SetRotation(Quaternion rotation) => SetRotation(AngleZ(rotation));
    public new void MoveRotation(Quaternion rotation) => MoveRotation(AngleZ(rotation));
    public void MovePositionAndRotation(Vector2 position, float angle)
    {
        if (!float.IsFinite(angle)) throw new ArgumentOutOfRangeException(nameof(angle));
        MovePosition(position);
        MoveRotation(angle);
    }
    public void MovePositionAndRotation(Vector2 position, Quaternion rotation) =>
        MovePositionAndRotation(position, AngleZ(rotation));
}
