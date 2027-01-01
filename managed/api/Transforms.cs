// SPDX-License-Identifier: MIT
using System.Collections;

namespace Somnium;

public sealed partial class Transform : IEnumerable<Transform>
{
    public void SetParent(Transform? parent, bool worldPositionStays = true)
    {
        if (parent == this.parent) return;
        Vector3 local = default, size = default;
        Quaternion turn = default;
        if (worldPositionStays)
        {
            local = parent == null ? worldPosition : parent.InverseTransformPoint(worldPosition);
            turn = parent == null ? worldRotation : Quaternion.Inverse(parent.worldRotation) * worldRotation;
            var scale = parent == null ? Vector3.one : parent.lossyScale;
            var previous = lossyScale;
            size = new Vector3(previous.x / scale.x, previous.y / scale.y, previous.z / scale.z);
        }
        if (!Host.Flag(gameObject.Send("unity:parent", parent?.gameObject.id ?? "")))
            throw new InvalidOperationException("Pai inválido para a hierarquia, a cena ou o corpo físico.");
        if (worldPositionStays)
        {
            SetLocalPositionAndRotation(local, turn);
            localScale = size;
        }
        gameObject.ApplyActivity(gameObject.activeInHierarchy, false);
    }
    public void TranslateRelative(Vector3 translation, Space relativeTo = Space.Self) =>
        worldPosition += relativeTo == Space.Self ? worldRotation * translation : translation;
    public void TranslateRelative(float x, float y, float z, Space relativeTo = Space.Self) =>
        TranslateRelative(new Vector3(x, y, z), relativeTo);
    public void RotateRelative(Vector3 eulers, Space relativeTo = Space.Self) => Rotate(eulers, relativeTo);
    public void RotateRelative(float x, float y, float z, Space relativeTo = Space.Self) =>
        Rotate(new Vector3(x, y, z), relativeTo);
    public void RotateRelative(Vector3 axis, float angle, Space relativeTo = Space.Self) => Rotate(axis, angle, relativeTo);
    // position e rotation continuam lendo o espaço do pai e os ângulos salvos pela cena.
    public Vector3 localPosition { get => position; set => position = value; }
    public Vector3 localEulerAngles { get => rotation; set => rotation = value; }
    public Quaternion localRotation
    {
        get => Quaternion.Euler(rotation);
        set
        {
            if (!float.IsFinite(value.x) || !float.IsFinite(value.y) || !float.IsFinite(value.z) || !float.IsFinite(value.w))
                throw new ArgumentException("A orientação exige números finitos.", nameof(value));
            rotation = value.eulerAngles;
        }
    }

    public Vector3 worldPosition
    {
        get => parent is { } p ? p.TransformPoint(position) : position;
        set => position = parent is { } p ? p.InverseTransformPoint(value) : value;
    }
    public Quaternion worldRotation
    {
        get
        {
            var result = localRotation;
            int depth = 0;
            for (var p = parent; p != null; p = p.parent)
            {
                CheckDepth(++depth);
                result = p.localRotation * result;
            }
            return result.normalized;
        }
        set => localRotation = parent is { } p ? Quaternion.Inverse(p.worldRotation) * value : value;
    }
    public Vector3 worldEulerAngles { get => worldRotation.eulerAngles; set => worldRotation = Quaternion.Euler(value); }
    public Vector3 worldForward => TransformWorldDirection(Vector3.forward);
    public Vector3 worldRight => TransformWorldDirection(Vector3.right);
    public Vector3 worldUp => TransformWorldDirection(Vector3.up);

    public Matrix4x4 localToWorldMatrix
    {
        get
        {
            var result = Matrix4x4.identity;
            int depth = 0;
            for (Transform? p = this; p != null; p = p.parent)
            {
                CheckDepth(depth++);
                result = Matrix4x4.TRS(p.localPosition, p.localRotation, p.localScale) * result;
            }
            return result;
        }
    }
    public Matrix4x4 worldToLocalMatrix => localToWorldMatrix.TryInverse(out var matrix) ? matrix :
        throw new InvalidOperationException("Não é possível inverter a transformação com escala nula.");

    // Comprimentos não negativos dos três eixos transformados, mesmo sob cisalhamento.
    public Vector3 lossyScale
    {
        get
        {
            Vector3 a = Vector3.right, b = Vector3.up, c = Vector3.back;
            int depth = 0;
            for (Transform? p = this; p != null; p = p.parent)
            {
                CheckDepth(depth++);
                var scale = p.localScale;
                var q = p.localRotation;
                a = q * Vector3.Scale(a, scale);
                b = q * Vector3.Scale(b, scale);
                c = q * Vector3.Scale(c, scale);
            }
            return new(a.magnitude, b.magnitude, c.magnitude);
        }
    }
    public Transform root
    {
        get
        {
            var t = this;
            int depth = 0;
            while (t.parent is { } p)
            {
                CheckDepth(++depth);
                t = p;
            }
            return t;
        }
    }
    public bool IsChildOf(Transform? potentialParent)
    {
        int depth = 0;
        for (Transform? p = this; p != null; p = p.parent)
        {
            CheckDepth(depth++);
            if (p == potentialParent) return true;
        }
        return false;
    }
    public IEnumerator<Transform> GetEnumerator()
    {
        foreach (var id in gameObject.ChildIds()) yield return Runtime.Reference(id)!.transform;
    }
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public void GetPositionAndRotation(out Vector3 position, out Quaternion rotation) =>
        (position, rotation) = (worldPosition, worldRotation);
    public void SetPositionAndRotation(Vector3 position, Quaternion rotation)
    {
        var p = parent;
        if (p != null)
        {
            position = p.InverseTransformPoint(position);
            rotation = Quaternion.Inverse(p.worldRotation) * rotation;
        }
        SetLocalPositionAndRotation(position, rotation);
    }
    public void GetLocalPositionAndRotation(out Vector3 localPosition, out Quaternion localRotation) =>
        (localPosition, localRotation) = (this.localPosition, this.localRotation);
    public void SetLocalPositionAndRotation(Vector3 localPosition, Quaternion localRotation)
    {
        if (!float.IsFinite(localPosition.x) || !float.IsFinite(localPosition.y) || !float.IsFinite(localPosition.z))
            throw new ArgumentException("A posição exige números finitos.", nameof(localPosition));
        this.localRotation = localRotation;
        this.localPosition = localPosition;
    }

    public Vector3 TransformPoint(Vector3 position) => ToWorld(position, true);
    public Vector3 TransformPoint(float x, float y, float z) => TransformPoint(new(x, y, z));
    public Vector3 TransformVector(Vector3 vector) => ToWorld(vector, false);
    public Vector3 TransformVector(float x, float y, float z) => TransformVector(new(x, y, z));
    public Vector3 InverseTransformPoint(Vector3 position) => FromWorld(position, true, 0);
    public Vector3 InverseTransformPoint(float x, float y, float z) => InverseTransformPoint(new(x, y, z));
    public Vector3 InverseTransformVector(Vector3 vector) => FromWorld(vector, false, 0);
    public Vector3 InverseTransformVector(float x, float y, float z) => InverseTransformVector(new(x, y, z));
    private Vector3 ToWorld(Vector3 value, bool point)
    {
        int depth = 0;
        for (Transform? p = this; p != null; p = p.parent)
        {
            CheckDepth(depth++);
            value = p.localRotation * Vector3.Scale(value, p.localScale);
            if (point) value += p.position;
        }
        return value;
    }
    private Vector3 FromWorld(Vector3 value, bool point, int depth)
    {
        CheckDepth(depth);
        if (parent is { } p) value = p.FromWorld(value, point, depth + 1);
        var scale = localScale;
        if (scale.x == 0 || scale.y == 0 || scale.z == 0)
            throw new InvalidOperationException($"Não é possível inverter a escala nula de {gameObject.id}.");
        if (point) value -= position;
        value = Quaternion.Inverse(localRotation) * value;
        return new(value.x / scale.x, value.y / scale.y, value.z / scale.z);
    }
    private static void CheckDepth(int depth)
    {
        // Mesmo limite que a validação de cenas e prefabs do projeto.
        if (depth > 64) throw new InvalidOperationException("Hierarquia circular ou profunda.");
    }

    // TransformDirection original considera a rotação local. As variantes World incluem ancestrais.
    public Vector3 TransformDirection(float x, float y, float z) => TransformDirection(new(x, y, z));
    public Vector3 InverseTransformDirection(Vector3 direction) => Quaternion.Inverse(localRotation) * direction;
    public Vector3 InverseTransformDirection(float x, float y, float z) => InverseTransformDirection(new(x, y, z));
    public Vector3 TransformWorldDirection(Vector3 direction) => worldRotation * direction;
    public Vector3 TransformWorldDirection(float x, float y, float z) => TransformWorldDirection(new(x,y,z));
    public Vector3 InverseTransformWorldDirection(Vector3 direction) => Quaternion.Inverse(worldRotation) * direction;
    public Vector3 InverseTransformWorldDirection(float x, float y, float z) => InverseTransformWorldDirection(new(x,y,z));
    public void TranslateWorld(Vector3 translation) => worldPosition += translation;

    public void Rotate(Vector3 eulers, Space relativeTo) => RotateBy(Quaternion.Euler(eulers), relativeTo);
    public void Rotate(float x, float y, float z, Space relativeTo) => Rotate(new(x, y, z), relativeTo);
    public void Rotate(Vector3 axis, float angle, Space relativeTo = Space.Self) =>
        RotateBy(Quaternion.AngleAxis(angle, axis), relativeTo);
    private void RotateBy(Quaternion turn, Space relativeTo)
    {
        if (relativeTo == Space.Self) localRotation *= turn;
        else worldRotation = turn * worldRotation;
    }
    public void RotateAround(Vector3 point, Vector3 axis, float angle)
    {
        var turn = Quaternion.AngleAxis(angle, axis);
        SetPositionAndRotation(point + turn * (worldPosition - point), turn * worldRotation);
    }
    public void LookAt(Transform target) => LookAt(target, Vector3.up);
    public void LookAt(Transform target, Vector3 worldUp)
    {
        ArgumentNullException.ThrowIfNull(target);
        LookAt(target.worldPosition, worldUp);
    }
    public void LookAt(Vector3 worldPosition) => LookAt(worldPosition, Vector3.up);
    public void LookAt(Vector3 worldPosition, Vector3 worldUp)
    {
        var direction = worldPosition - this.worldPosition;
        if (direction.sqrMagnitude > 1e-14f) worldRotation = Quaternion.LookRotation(direction, worldUp);
    }
}
