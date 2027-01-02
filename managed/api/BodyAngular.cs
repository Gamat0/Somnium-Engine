// SPDX-License-Identifier: MIT
namespace Somnium;

public partial class Rigidbody
{
    private protected static void CheckBodyRotation(Quaternion rotation)
    {
        if (!float.IsFinite(rotation.x) || !float.IsFinite(rotation.y) ||
            !float.IsFinite(rotation.z) || !float.IsFinite(rotation.w))
            throw new ArgumentException("A orientação exige números finitos.", nameof(rotation));
    }

    private static Vector3 BodyEuler(Quaternion rotation)
    {
        CheckBodyRotation(rotation);
        return rotation.eulerAngles;
    }

    private Vector3 ReadBodyVector(string key) => Host.Vector(gameObject.Send("bodyGet", key));
    private void WriteBodyVector(string key, Vector3 v) => gameObject.Send("bodySet", key, v.x, v.y, v.z);

    public Vector3 angularVelocity
    {
        get => ReadBodyVector("angularVelocity");
        set => WriteBodyVector("angularVelocity", value);
    }

    public float angularDamping
    {
        get => ReadBody("angularDamping");
        set => WriteBody("angularDamping", value);
    }
    public float angularDrag { get => angularDamping; set => angularDamping = value; }

    public float maxAngularVelocity
    {
        get => ReadBody("maxAngularVelocity");
        set => WriteBody("maxAngularVelocity", value);
    }

    public bool freezeRotation
    {
        get => this is Rigidbody2D ? ((int)ReadBody("rotationLocks") & 4) != 0 : ReadBody("rotationLocks") == 7;
        set => WriteBody("rotationLocks", value ? (this is Rigidbody2D ? 4 : 7) : 0);
    }

    public RigidbodyInterpolation interpolation
    {
        get => (RigidbodyInterpolation)(int)ReadBody("interpolation");
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            WriteBody("interpolation", (int)value);
        }
    }

    public bool automaticInertiaTensor
    {
        get => ReadBody("automaticInertiaTensor") != 0;
        set => WriteBody("automaticInertiaTensor", value ? 1 : 0);
    }

    public Vector3 inertiaTensor
    {
        get => ReadBodyVector("inertiaTensor");
        set
        {
            if (value.x < 0 || value.y < 0 || value.z < 0) throw new ArgumentOutOfRangeException(nameof(value));
            WriteBodyVector("inertiaTensor", value);
        }
    }

    public Quaternion inertiaTensorRotation
    {
        get => Quaternion.Euler(ReadBodyVector("inertiaTensorRotation"));
        set => WriteBodyVector("inertiaTensorRotation", BodyEuler(value));
    }
    public void ResetInertiaTensor() => WriteBody("resetInertiaTensor", 1);

    public bool automaticCenterOfMass
    {
        get => ReadBody("automaticCenterOfMass") != 0;
        set => WriteBody("automaticCenterOfMass", value ? 1 : 0);
    }

    // Deslocamento no referencial do corpo, já em unidades físicas.
    public Vector3 centerOfMass
    {
        get => ReadBodyVector("centerOfMass");
        set => WriteBodyVector("centerOfMass", value);
    }
    public void ResetCenterOfMass() => WriteBody("resetCenterOfMass", 1);
    public Vector3 worldCenterOfMass => ReadBodyVector("worldCenterOfMass");

    // A velocidade de um ponto é a translação do centro mais a componente
    // tangencial. O produto vetorial usa radianos por segundo nos dois modos.
    public Vector3 GetPointVelocity(Vector3 worldPoint) =>
        linearVelocity + Vector3.Cross(angularVelocity, worldPoint - worldCenterOfMass);
    public Vector3 GetRelativePointVelocity(Vector3 relativePoint) =>
        GetPointVelocity(position + rotation * relativePoint);

    private bool CanApplyTorque =>
        !gameObject.PendingDestroy && gameObject.activeInHierarchy && ReadBody("type") == 0;

    private void AccumulateTorque(Vector3 torque, ForceMode mode)
    {
        string code = mode switch
        {
            ForceMode.Force => "0",
            ForceMode.Impulse => "1",
            ForceMode.VelocityChange => "2",
            ForceMode.Acceleration => "5",
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };
        gameObject.Send("torque", code, torque.x, torque.y, torque.z);
    }

    public void AddTorque(Vector3 torque, ForceMode mode = ForceMode.Force)
    {
        if (CanApplyTorque) AccumulateTorque(torque, mode);
    }
    public void AddTorque(float x, float y, float z, ForceMode mode = ForceMode.Force) =>
        AddTorque(new Vector3(x, y, z), mode);
    public void AddRelativeTorque(Vector3 torque, ForceMode mode = ForceMode.Force) =>
        AddTorque(rotation * torque, mode);
    public void AddRelativeTorque(float x, float y, float z, ForceMode mode = ForceMode.Force) =>
        AddRelativeTorque(new Vector3(x, y, z), mode);

    public void AddForceAtPosition(Vector3 force, Vector3 position, ForceMode mode = ForceMode.Force)
    {
        if (!CanApplyTorque) return;
        var lever = position - worldCenterOfMass;
        if (this is Rigidbody2D) lever.z = force.z = 0;
        AccumulateTorque(Vector3.Cross(lever, force), mode);
        AddForce(force, mode);
    }

    public Vector3 GetAccumulatedTorque() => GetAccumulatedTorque(Time.fixedDeltaTime);
    public Vector3 GetAccumulatedTorque(float step)
    {
        if (!float.IsFinite(step) || step <= 0) throw new ArgumentOutOfRangeException(nameof(step));
        return Host.Vector(gameObject.Send("accumulatedTorque", x: step));
    }
}

public sealed partial class Rigidbody2D
{
    // A API 2D expõe ângulos e velocidades em graus. O torque continua
    // em N·m e o momento angular de um impulso em N·m·s.
    public new float angularVelocity
    {
        // Arredonde a conversão uma vez. Dividir por MathF.PI perde um bit no fator.
        get => base.angularVelocity.z * (float)(180.0 / Math.PI);
        set => base.angularVelocity = new(0, 0, value * Mathf.Deg2Rad);
    }
    public new float maxAngularVelocity
    {
        get => base.maxAngularVelocity * Mathf.Rad2Deg;
        set => base.maxAngularVelocity = value * Mathf.Deg2Rad;
    }
    public float inertia
    {
        get => inertiaTensor.z;
        set => inertiaTensor = new(0, 0, value);
    }
    public new RigidbodyInterpolation2D interpolation
    {
        get => (RigidbodyInterpolation2D)base.interpolation;
        set => base.interpolation = (RigidbodyInterpolation)value;
    }
    public new Vector2 centerOfMass
    {
        get => (Vector2)base.centerOfMass;
        set => base.centerOfMass = new Vector3(value.x, value.y, 0);
    }
    public new Vector2 worldCenterOfMass => (Vector2)base.worldCenterOfMass;
    public Vector2 GetPointVelocity(Vector2 point) => (Vector2)base.GetPointVelocity(point);
    public Vector2 GetRelativePointVelocity(Vector2 relativePoint) => GetPointVelocity(GetRelativePoint(relativePoint));

    private static ForceMode TorqueMode(ForceMode2D mode) => mode switch
    {
        ForceMode2D.Force => ForceMode.Force,
        ForceMode2D.Impulse => ForceMode.Impulse,
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };
    public void AddTorque(float torque, ForceMode2D mode = ForceMode2D.Force) =>
        base.AddTorque(new Vector3(0, 0, torque), TorqueMode(mode));
    public void AddForceAtPosition(Vector2 force, Vector2 position, ForceMode2D mode = ForceMode2D.Force) =>
        base.AddForceAtPosition(force, position, TorqueMode(mode));
    public float totalTorque
    {
        get => GetAccumulatedTorque().z;
        set => AddTorque(value - totalTorque);
    }
}
