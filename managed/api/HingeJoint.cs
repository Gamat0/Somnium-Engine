// SPDX-License-Identifier: MIT
namespace Somnium;

public struct JointMotor
{
    public float targetVelocity;
    public float force;
    public bool freeSpin;
}

public struct JointLimits
{
    public float min;
    public float max;
}

public struct JointSpring
{
    public float spring;
    public float damper;
    public float targetPosition;
}

public struct JointMotor2D
{
    public float motorSpeed;
    public float maxMotorTorque;
}

public struct JointAngleLimits2D
{
    public float min;
    public float max;
}

public enum JointLimitState2D { Inactive, LowerLimit, UpperLimit, EqualLimits }

// Uma operação por estrutura. A VM valida todo o par de batentes antes de
// alterar a junta, inclusive quando o intervalo novo não cruza o anterior.
internal readonly struct JointPort(GameObject owner)
{
    internal Vector3 Vector(string key) => Host.Vector(owner.Send("hinge", key));
    internal bool Flag(string key) => Host.Flag(owner.Send("hinge", key));
    internal float Number(string key) => (float)Host.Number(owner.Send("hinge", key));
    internal T? Target<T>() where T : Component =>
        Runtime.Reference(owner.Send("hinge", "target"))?.GetComponent<T>();

    internal void SetTarget(Rigidbody? body)
    {
        if (body == owner.GetComponent<Rigidbody>())
            throw new ArgumentException("Escolha outro corpo ou uma âncora no mundo.", nameof(body));
        Write("target:" + (body == null ? "" : body.gameObject.id));
    }

    internal void SetVector(string key, Vector3 value) => Write(key, value.x, value.y, value.z);
    internal void SetFlag(string key, bool value) => Write(key, value ? 1 : 0);
    internal void Write(string key, float x = 0, float y = 0, float z = 0)
    {
        if (!Host.Flag(owner.Send("hingeSet", key, x, y, z)))
            throw new ArgumentException($"A configuração de dobradiça '{key}' é inválida para {owner.name}.");
    }
}

public abstract class Joint : Component
{
    private protected Joint(GameObject owner) : base(owner) { }
    private protected JointPort Port => new(gameObject);
    public Rigidbody? connectedBody
    {
        get => Port.Target<Rigidbody>();
        set => Port.SetTarget(value);
    }
    public Vector3 anchor
    {
        get => Port.Vector("pivot");
        set => Port.SetVector("pivot", value);
    }
    public Vector3 connectedAnchor
    {
        get => Port.Vector("anchor");
        set => Port.SetVector("anchor", value);
    }
    public bool autoConfigureConnectedAnchor
    {
        get => Port.Flag("autoAnchor");
        set => Port.SetFlag("autoAnchor", value);
    }
    public Vector3 axis
    {
        get => Port.Vector("axis");
        set => Port.SetVector("axis", value);
    }
    public bool enableCollision
    {
        get => Port.Flag("connected");
        set => Port.SetFlag("connected", value);
    }
}

public sealed class HingeJoint : Joint
{
    internal HingeJoint(GameObject owner) : base(owner) { }
    public float angle => Port.Number("angle");
    public float velocity => Port.Number("speed");
    public bool useSpring
    {
        get => Port.Flag("spring");
        set => Port.SetFlag("spring", value);
    }
    public bool useAcceleration
    {
        get => Port.Flag("useAcceleration");
        set => Port.SetFlag("useAcceleration", value);
    }
    public JointSpring spring
    {
        get
        {
            var v = Port.Vector("springValues");
            return new JointSpring { spring = v.x, damper = v.y, targetPosition = v.z };
        }
        set => Port.Write("springValues", value.spring, value.damper, value.targetPosition);
    }
    public bool useMotor
    {
        get => Port.Flag("motor");
        set => Port.SetFlag("motor", value);
    }
    public bool useLimits
    {
        get => Port.Flag("limits");
        set => Port.SetFlag("limits", value);
    }
    public JointMotor motor
    {
        get
        {
            var v = Port.Vector("motorValues");
            return new JointMotor { targetVelocity = v.x, force = v.y, freeSpin = v.z != 0 };
        }
        set => Port.Write("motorValues", value.targetVelocity, value.force, value.freeSpin ? 1 : 0);
    }
    public JointLimits limits
    {
        get
        {
            var v = Port.Vector("range");
            return new JointLimits { min = v.x, max = v.y };
        }
        set => Port.Write("range", value.min, value.max);
    }
}

public abstract class Joint2D : Component
{
    private protected Joint2D(GameObject owner) : base(owner) { }
    private protected JointPort Port => new(gameObject);
    public Rigidbody2D? attachedRigidbody => GetComponent<Rigidbody2D>();
    public Rigidbody2D? connectedBody
    {
        get => Port.Target<Rigidbody2D>();
        set => Port.SetTarget(value);
    }
    public bool enableCollision
    {
        get => Port.Flag("connected");
        set => Port.SetFlag("connected", value);
    }
}

public abstract class AnchoredJoint2D : Joint2D
{
    private protected AnchoredJoint2D(GameObject owner) : base(owner) { }
    public bool autoConfigureConnectedAnchor
    {
        get => Port.Flag("autoAnchor");
        set => Port.SetFlag("autoAnchor", value);
    }
    public Vector2 anchor
    {
        get => Port.Vector("pivot");
        set => Port.SetVector("pivot", value);
    }
    public Vector2 connectedAnchor
    {
        get => Port.Vector("anchor");
        set => Port.SetVector("anchor", value);
    }
}

public sealed class HingeJoint2D : AnchoredJoint2D
{
    internal HingeJoint2D(GameObject owner) : base(owner) { }
    public float jointAngle => Port.Number("angle");
    public float jointSpeed => Port.Number("speed");
    public float referenceAngle => Port.Number("referenceAngle");
    public JointLimitState2D limitState => (JointLimitState2D)(int)Port.Number("limitState");
    public bool useConnectedAnchor
    {
        get => Port.Flag("useConnectedAnchor");
        set => Port.SetFlag("useConnectedAnchor", value);
    }
    public bool useMotor
    {
        get => Port.Flag("motor");
        set => Port.SetFlag("motor", value);
    }
    public bool useLimits
    {
        get => Port.Flag("limits");
        set => Port.SetFlag("limits", value);
    }
    public JointMotor2D motor
    {
        get
        {
            var v = Port.Vector("motorValues");
            return new JointMotor2D { motorSpeed = v.x, maxMotorTorque = v.y };
        }
        set => Port.Write("motorValues", value.motorSpeed, value.maxMotorTorque);
    }
    public JointAngleLimits2D limits
    {
        get
        {
            var v = Port.Vector("range");
            return new JointAngleLimits2D { min = v.x, max = v.y };
        }
        set => Port.Write("range", value.min, value.max);
    }
    public float GetMotorTorque(float timeStep)
    {
        if (!(timeStep > 0) || !float.IsFinite(timeStep)) throw new ArgumentOutOfRangeException(nameof(timeStep));
        return Port.Number("motorImpulse") / timeStep;
    }
}
