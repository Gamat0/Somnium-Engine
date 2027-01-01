// SPDX-License-Identifier: MIT
using Somnium;

// O transmissor reúne dois componentes. Este controla as partes móveis e a luz do farol.
public sealed class BorealAntenna : SomniumBehaviour
{
    [Header("Antena orbital")]
    public GameObject rotor;
    public GameObject indicator;
    [Range(5, 90)] public float degreesPerSecond = 16f;
    [Tooltip("Cor do transmissor com os três relés ligados")]
    public Color ready = new Color(0.25f, 1f, 0.88f);

    private Light lamp;
    private int phase;

    void Awake()
    {
        lamp = rotor.GetComponent<Light>();
    }

    public void PowerUp(int stage)
    {
        phase = stage;
        if (phase == 3)
        {
            foreach (var strip in indicator.GetComponentsInChildren<Renderer>())
            {
                Color tint = ready;
                tint.a = strip.opacity;
                strip.color = tint;
            }
        }
    }

    void LateUpdate()
    {
        float rate = degreesPerSecond * (1 + phase * 0.4f);
        rotor.transform.Rotate(0, 0, rate * Time.deltaTime);
        lamp.intensity = 5f + phase * 4f + 2f * Mathf.Sin(Time.time * (1f + phase));
    }
}
