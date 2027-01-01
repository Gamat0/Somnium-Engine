// SPDX-License-Identifier: MIT
using Somnium;

public sealed class Farol : SomniumBehaviour
{
    [Tooltip("Quantidade de pérolas necessárias para acender o farol.")]
    [Range(1, 99)] public int meta = 5;
    public GameObject facho;
    public GameObject objetivo;

    private bool aceso;

    void Awake()
    {
        Game.SetVariable("meta", meta);
    }

    void LateUpdate()
    {
        if (aceso || Game.score < meta) return;
        aceso = true;
        facho.SetActive(true);
        objetivo.GetComponent<UIElement>().text = "@chegada";
    }

    void OnTriggerEnter2D(Collider2D outro)
    {
        if (!outro.gameObject.CompareTag("player")) return;
        if (Game.score < meta)
        {
            Game.SetVariable("faltam", meta - Game.score);
            Game.Show(meta - Game.score == 1 ? "@ultima" : "@faltam");
            return;
        }
        GetComponent<AudioSource>()?.Play();
        Game.Win("@vitoria");
    }
}
