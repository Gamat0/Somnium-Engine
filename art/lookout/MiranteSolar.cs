// SPDX-License-Identifier: MIT
using Somnium;

public sealed class MiranteSolar : SomniumBehaviour
{
    [Header("Engrenagens")]
    public GameObject ponteiroOeste;
    public GameObject ponteiroLeste;
    public GameObject ponte;
    [Range(1, 9)] public float velocidadePonte = 4f;
    [Header("Astrolábio")]
    public GameObject meridiano;
    public GameObject aurora;
    [Range(1, 5)] public float duracao = 2.4f;
    [Header("Guia")]
    public GameObject objetivo;
    public GameObject painelOeste;
    public GameObject painelLeste;
    public GameObject aviso;
    public GameObject carga;

    // Uma volta tem quatro posições. As agulhas começam às seis horas.
    private int oeste, leste;
    private float anguloOeste, anguloLeste, tempo;
    private bool alinhado, aberta, acendendo, ajuda;
    private Vector3 topo;
    private UIElement guia;
    private Light luz;
    private bool perto;

    void Awake()
    {
        guia = objetivo.GetComponent<UIElement>();
        luz = meridiano.GetComponent<Light>();
        topo = ponte.transform.position;
        topo.y = 0f;
    }

    public bool Girar(bool esquerda)
    {
        if (alinhado)
        {
            Game.Show(aberta ? "@atravesse" : "@subindo");
            return false;
        }

        oeste += esquerda ? 1 : 2;
        leste += esquerda ? 2 : 1;
        painelOeste.GetComponent<UIElement>().text = "@oeste" + (oeste % 4);
        painelLeste.GetComponent<UIElement>().text = "@leste" + (leste % 4);

        // Aplicar a mesma relação de engrenagens duas vezes equivale à identidade módulo quatro.
        int faltaOeste = (3 - oeste % 4 - 2 * (leste % 4) + 8) % 4;
        int faltaLeste = (1 - leste % 4 - 2 * (oeste % 4) + 8) % 4;
        Game.SetVariable("oeste", faltaOeste);
        Game.SetVariable("leste", faltaLeste);
        if (oeste % 4 == 1 && leste % 4 == 3)
        {
            alinhado = true;
            Game.AddScore(2);
            guia.text = "@subindo";
            Game.Show("@encaixe");
            ponte.GetComponent<AudioSource>()?.Play();
            aviso.SetActive(false);
            perto = false;
        }
        else if (oeste + leste == 3) Game.Show("@engrenagens", 3f);
        return true;
    }

    void OnInteract()
    {
        if (!aberta || acendendo) return;
        acendendo = true;
        Game.AddScore();
        guia.text = "@acendendo";
        Game.Show("", 0);
        aviso.SetActive(false);
        carga.SetActive(true);
        aurora.SetActive(true);
        GetComponent<AudioSource>()?.Play();
    }

    private static void Mover(GameObject agulha, ref float angulo, int passos)
    {
        if (angulo == passos * 90f) return;
        angulo = Mathf.MoveTowards(angulo, passos * 90f, 540f * Time.deltaTime);
        agulha.transform.rotation = new Vector3(0, 0, -angulo);
    }

    void Update()
    {
        Mover(ponteiroOeste, ref anguloOeste, oeste);
        Mover(ponteiroLeste, ref anguloLeste, leste);
        float giro = acendendo ? 110f : aberta ? 26f : 7f;
        meridiano.transform.Rotate(0, giro * Time.deltaTime, 0);
        if (acendendo)
        {
            tempo += Time.deltaTime;
            float f = Mathf.Clamp01(tempo / duracao);
            luz.intensity = 6f + 30f * f;
            Game.SetVariable("luz", Mathf.FloorToInt(f * 100));
            if (f >= 1f) Game.Win("@fim");
            return;
        }

        if (alinhado && !aberta)
        {
            Vector3 atual = Vector3.MoveTowards(ponte.transform.position, topo, velocidadePonte * Time.deltaTime);
            ponte.transform.position = atual;
            if (atual != topo) return;
            aberta = true;
            guia.text = "@atravesse";
            aviso.GetComponent<UIElement>().text = "@ativar";
            luz.intensity = 6f;
        }

        if (!alinhado && Input.GetKeyDown(KeyCode.H))
        {
            ajuda = !ajuda;
            if (oeste + leste == 0)
            {
                Game.SetVariable("oeste", 3);
                Game.SetVariable("leste", 1);
            }
            guia.text = ajuda ? "@dica" : "@alinhe";
        }
        if (Time.frameCount % 4 != 0) return;
        bool mira = Game.IsAimingAt(aberta ? "astrolabio" : "relogio", 3);
        if (mira == perto) return;
        aviso.SetActive(mira);
        perto = mira;
    }
}
