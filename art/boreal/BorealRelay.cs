// SPDX-License-Identifier: MIT
using Somnium;

// Os três painéis compartilham este código. Cada um tem um canal e uma referência próprios.
public sealed class BorealRelay : SomniumBehaviour
{
    [Header("Circuito")]
    [Range(1, 3)] public int channel = 1;
    [Tooltip("Objeto TX que contém BorealMission")]
    public GameObject transmitter;
    [Header("Sinalização")]
    public GameObject indicator;
    public Color online = new Color(0.25f, 1f, 0.88f);

    private bool connected;
    private BorealMission mission;

    void Awake()
    {
        mission = transmitter.GetComponent<BorealMission>();
    }

    void OnInteract()
    {
        if (connected)
        {
            Game.Show("@online", 1.2f);
            return;
        }

        if (!mission.Connect(channel)) return;
        connected = true;
        foreach (var lamp in indicator.GetComponentsInChildren<Renderer>())
        {
            Color tint = online;
            tint.a = lamp.opacity;
            lamp.color = tint;
        }
        GetComponent<AudioSource>()?.Play();
    }
}
