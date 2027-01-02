// SPDX-License-Identifier: MIT
namespace Somnium;

public static partial class Physics
{
    public static bool invokeCollisionCallbacks
    {
        get => Host.Flag(Host.Send("collisionCallbacks", text: "3", x: -1));
        set => Host.Send("collisionCallbacks", text: "3", x: value ? 1 : 0);
    }

    public static bool generateOnTriggerStayEvents
    {
        get => Host.Flag(Host.Send("triggerStay", text: "3", x: -1));
        set => Host.Send("triggerStay", text: "3", x: value ? 1 : 0);
    }

    public static Vector3 gravity
    {
        get => Host.Vector(Host.Send("gravity", text: "3"));
        set => Host.Send("setGravity", text: "3", x: value.x, y: value.y, z: value.z);
    }

    public static float bounceThreshold
    {
        get => (float)Host.Number(Host.Send("bounceThreshold", text: "3"));
        set => Host.Send("setBounceThreshold", text: "3", x: value);
    }
}

public static partial class Physics2D
{
    // Deslocamento máximo por passo. Cenas sem configuração preservam a
    // translação livre. Atribuir +infinito restaura esse comportamento.
    public static float maxTranslationSpeed
    {
        get
        {
            string value = Host.Send("maxTranslationSpeed", text: "2");
            return value.Length == 0 ? float.PositiveInfinity : (float)Host.Number(value);
        }
        set
        {
            if (float.IsPositiveInfinity(value)) Host.Send("clearMaxTranslationSpeed", text: "2");
            else Host.Send("setMaxTranslationSpeed", text: "2", x: value);
        }
    }

    public static bool queriesStartInColliders
    {
        get => Host.Flag(Host.Send("queriesStartInColliders", text: "2", x: -1));
        set => Host.Send("queriesStartInColliders", text: "2", x: value ? 1 : 0);
    }

    // Nomes encontrados em fontes anteriores à família queries*.
    public static bool raycastsHitTriggers
    {
        get => queriesHitTriggers;
        set => queriesHitTriggers = value;
    }

    public static bool raycastsStartInColliders
    {
        get => queriesStartInColliders;
        set => queriesStartInColliders = value;
    }

    public static Vector2 gravity
    {
        get => Host.Vector(Host.Send("gravity", text: "2"));
        set => Host.Send("setGravity", text: "2", x: value.x, y: value.y);
    }

    public static float bounceThreshold
    {
        get => (float)Host.Number(Host.Send("bounceThreshold", text: "2"));
        set => Host.Send("setBounceThreshold", text: "2", x: value);
    }

    public static float velocityThreshold
    {
        get => bounceThreshold;
        set => bounceThreshold = value;
    }
}

public partial class Rigidbody
{
    public bool detectCollisions
    {
        get => Host.Flag(gameObject.Send("detectCollisions", x: -1));
        set => gameObject.Send("detectCollisions", x: value ? 1 : 0);
    }

    public void Sleep() => gameObject.Send("bodySleep");
    public void WakeUp() => gameObject.Send("bodyWake");
    public bool IsSleeping() => Host.Flag(gameObject.Send("bodySleeping"));
}

public sealed partial class Rigidbody2D
{
    public bool IsAwake() => !IsSleeping() && simulated && bodyType != RigidbodyType2D.Static;
}
