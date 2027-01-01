// SPDX-License-Identifier: MIT
using Somnium;

public sealed class BorealMission : SomniumBehaviour
{
    [Header("Observatório")]
    [Tooltip("Barreira que desce ao ligar os dois relés de entrada")]
    public GameObject gate;
    [Range(1, 6)] public float gateSpeed = 2.2f;
    [Range(1, 5)] public float transmissionSeconds = 2f;

    [Header("Visor")]
    public GameObject objective;
    public GameObject prompt;
    public GameObject progress;

    private BorealAntenna antenna;
    private UIElement label;
    private Vector3 openPosition;
    private bool opening;
    private bool aiming;
    private bool transmitting;
    private float elapsed;
    private int lastPercent;
    private readonly bool[] channels = new bool[3];

    void Awake()
    {
        antenna = GetComponent<BorealAntenna>();
        label = objective.GetComponent<UIElement>();
        openPosition = gate.transform.position + Vector3.down * 2f;
    }

    public bool Connect(int channel)
    {
        if (channel < 1 || channel > 3 || channels[channel - 1]) return false;
        if (channel == 3 && !(channels[0] && channels[1]))
        {
            Game.Show("@restore");
            return false;
        }

        channels[channel - 1] = true;
        Game.AddScore();
        int stage = channels[2] ? 3 : channels[0] && channels[1] ? 2 : 1;
        antenna.PowerUp(stage);

        if (stage == 1)
        {
            label.text = channels[0] ? "@second" : "@first";
            Game.Show("@power");
        }
        else if (stage == 2)
        {
            opening = true;
            label.text = "@third";
            gate.GetComponent<AudioSource>()?.Play();
            Game.Show("@access");
        }
        else
        {
            label.text = "@send";
            Game.Show("@ready");
        }
        return true;
    }

    void OnInteract()
    {
        if (transmitting) return;
        if (!channels[2])
        {
            Game.Show(channels[0] && channels[1] ? "@third" : "@restore");
            return;
        }

        transmitting = true;
        antenna.PowerUp(4);
        Game.Show("", 0);
        prompt.SetActive(false);
        progress.SetActive(true);
        label.text = "@sending";
        GetComponent<AudioSource>()?.Play();
    }

    void Update()
    {
        if (opening)
        {
            Vector3 next = Vector3.MoveTowards(gate.transform.position, openPosition, gateSpeed * Time.deltaTime);
            gate.transform.position = next;
            opening = next != openPosition;
        }

        if (transmitting)
        {
            elapsed += Time.deltaTime;
            int percent = Mathf.FloorToInt(100 * Mathf.Clamp01(elapsed / transmissionSeconds));
            if (percent != lastPercent)
            {
                Game.SetVariable("signal", percent);
                lastPercent = percent;
            }
            if (percent == 100)
                Game.Win(Game.GetVariable("records") >= 2 ? "@recovered" : "@rescued");
        }
        else if (Time.frameCount % 5 == 0)
        {
            bool near = Game.IsAimingAt("boreal-panel", 3);
            if (near == aiming) return;
            aiming = near;
            prompt.SetActive(near);
        }
    }
}
