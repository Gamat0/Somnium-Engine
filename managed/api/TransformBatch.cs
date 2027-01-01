// SPDX-License-Identifier: MIT
using System.Globalization;

namespace Somnium;

/// <summary>Uma posição e uma orientação, sem escala, no sistema de eixos da cena.</summary>
[Serializable]
public struct Pose(Vector3 position, Quaternion rotation) : IEquatable<Pose>, IFormattable
{
    public Vector3 position = position;
    public Quaternion rotation = rotation;
    public static Pose identity => new(Vector3.zero, Quaternion.identity);
    public readonly Vector3 forward => rotation * Vector3.forward;
    public readonly Vector3 right => rotation * Vector3.right;
    public readonly Vector3 up => rotation * Vector3.up;

    public readonly Pose GetTransformedBy(Pose lhs) =>
        new(lhs.position + lhs.rotation * position, lhs.rotation * rotation);
    public readonly Pose GetTransformedBy(Transform lhs)
    {
        ArgumentNullException.ThrowIfNull(lhs);
        return new(lhs.TransformPoint(position), lhs.worldRotation * rotation);
    }

    public readonly bool Equals(Pose other) => position.Equals(other.position) && rotation.Equals(other.rotation);
    public override readonly bool Equals(object? obj) => obj is Pose other && Equals(other);
    public override readonly int GetHashCode() => HashCode.Combine(position, rotation);
    public static bool operator ==(Pose a, Pose b) => a.Equals(b);
    public static bool operator !=(Pose a, Pose b) => !a.Equals(b);
    public override readonly string ToString() => ToString(null, CultureInfo.InvariantCulture);
    public readonly string ToString(string? format) => ToString(format, CultureInfo.InvariantCulture);
    public readonly string ToString(string? format, IFormatProvider? formatProvider)
    {
        var provider = formatProvider ?? CultureInfo.InvariantCulture;
        string Point(float value) => value.ToString(string.IsNullOrEmpty(format) ? "F2" : format, provider);
        string Turn(float value) => value.ToString(string.IsNullOrEmpty(format) ? "F5" : format, provider);
        return $"(({Point(position.x)}, {Point(position.y)}, {Point(position.z)}), " +
            $"({Turn(rotation.x)}, {Turn(rotation.y)}, {Turn(rotation.z)}, {Turn(rotation.w)}))";
    }
}

public sealed partial class Transform
{
    public void TransformPoints(Span<Vector3> positions) => TransformPoints(positions, positions);
    public void TransformPoints(ReadOnlySpan<Vector3> positions, Span<Vector3> transformedPositions) =>
        TransformBatch(positions, transformedPositions, BatchKind.Point, false);
    public void InverseTransformPoints(Span<Vector3> positions) => InverseTransformPoints(positions, positions);
    public void InverseTransformPoints(ReadOnlySpan<Vector3> positions, Span<Vector3> transformedPositions) =>
        TransformBatch(positions, transformedPositions, BatchKind.Point, true);

    public void TransformVectors(Span<Vector3> vectors) => TransformVectors(vectors, vectors);
    public void TransformVectors(ReadOnlySpan<Vector3> vectors, Span<Vector3> transformedVectors) =>
        TransformBatch(vectors, transformedVectors, BatchKind.Vector, false);
    public void InverseTransformVectors(Span<Vector3> vectors) => InverseTransformVectors(vectors, vectors);
    public void InverseTransformVectors(ReadOnlySpan<Vector3> vectors, Span<Vector3> transformedVectors) =>
        TransformBatch(vectors, transformedVectors, BatchKind.Vector, true);

    public void TransformDirections(Span<Vector3> directions) => TransformDirections(directions, directions);
    public void TransformDirections(ReadOnlySpan<Vector3> directions, Span<Vector3> transformedDirections) =>
        TransformBatch(directions, transformedDirections, BatchKind.Direction, false);
    public void InverseTransformDirections(Span<Vector3> directions) => InverseTransformDirections(directions, directions);
    public void InverseTransformDirections(ReadOnlySpan<Vector3> directions, Span<Vector3> transformedDirections) =>
        TransformBatch(directions, transformedDirections, BatchKind.Direction, true);

    private enum BatchKind { Point, Vector, Direction }

    private void TransformBatch(ReadOnlySpan<Vector3> source, Span<Vector3> destination, BatchKind kind, bool inverse)
    {
        if (source.Length != destination.Length)
            throw new ArgumentException("A origem e o destino precisam ter o mesmo número de elementos.");
        if (source.IsEmpty) return;

        // Resolve a hierarquia apenas uma vez e valida a inversa antes de alterar o destino.
        var matrix = BatchMatrix(kind, inverse);
        if (source.Overlaps(destination, out int offset) && offset != 0)
        {
            source.CopyTo(destination);
            source = destination;
        }
        if (kind == BatchKind.Point)
            for (int i = 0; i < source.Length; ++i) destination[i] = matrix.MultiplyPoint3x4(source[i]);
        else
            for (int i = 0; i < source.Length; ++i) destination[i] = matrix.MultiplyVector(source[i]);
    }

    private Matrix4x4 BatchMatrix(BatchKind kind, bool inverse)
    {
        if (kind == BatchKind.Direction)
            return Matrix4x4.Rotate(inverse ? Quaternion.Inverse(worldRotation) : worldRotation);
        if (kind == BatchKind.Point && !inverse) return localToWorldMatrix;

        var result = Matrix4x4.identity;
        int depth = 0;
        for (Transform? p = this; p != null; p = p.parent)
        {
            CheckDepth(depth++);
            var scale = p.localScale;
            if (!inverse)
            {
                result = Matrix4x4.TRS(Vector3.zero, p.localRotation, scale) * result;
                continue;
            }
            // Cada nível inverte T·R·S em ordem inversa. Uma escala nula em um ancestral
            // pode passar despercebida se testarmos só o determinante arredondado do produto.
            if (scale.x == 0 || scale.y == 0 || scale.z == 0)
                throw new InvalidOperationException($"Não é possível inverter a escala nula de {p.gameObject.id}.");
            var local = Matrix4x4.Scale(new(1 / scale.x, 1 / scale.y, 1 / scale.z)) *
                Matrix4x4.Rotate(Quaternion.Inverse(p.localRotation));
            if (kind == BatchKind.Point) local *= Matrix4x4.Translate(-p.localPosition);
            result *= local;
        }
        return result;
    }
}
