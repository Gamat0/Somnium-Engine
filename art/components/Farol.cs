// SPDX-License-Identifier: MIT
using Somnium;

// Um mundo para a equipe. Somente o anfitrião atualiza placar e posições.
public class Farol : SomniumBehaviour
{
    [Header("Voo em equipe")]
    [Range(1, 9)] public float velocidade = 4f;
    [Range(.35f, 2f)] public float alcance = .78f;
    [Range(.3f, 4f)] public float segundos = 1.2f;

    GameObject[] pilotos = new GameObject[4];
    GameObject[] nomes = new GameObject[4];
    GameObject[] gemas = new GameObject[4];
    GameObject[] bases = new GameObject[2];
    GameObject[] feixes = new GameObject[2];
    Animator[] gestos = new Animator[4];
    Vector3[] inicio = new Vector3[4];
    bool[] ativos = new bool[4];
    bool[] coletadas = new bool[4];
    bool[] acesos = new bool[2];
    int total;
    float carga;
    string aviso = "";

    void Start()
    {
        for (int i = 0; i < 4; i++)
        {
            pilotos[i] = GameObject.Find("Piloto " + (i + 1));
            nomes[i] = GameObject.Find("Nome " + (i + 1));
            gestos[i] = pilotos[i].GetComponent<Animator>();
            inicio[i] = pilotos[i].transform.position;
            ativos[i] = pilotos[i].activeSelf;
            gemas[i] = GameObject.Find("Núcleo " + (i + 1));
        }
        for (int i = 0; i < 2; i++)
        {
            bases[i] = GameObject.Find("Farol " + (i + 1));
            feixes[i] = GameObject.Find("Feixe " + (i + 1));
            feixes[i].SetActive(false);
        }
    }

    bool Perto(Vector3 a, Vector3 b)
    {
        float x = a.x - b.x, z = a.z - b.z;
        return x * x + z * z < alcance * alcance;
    }

    void Update()
    {
        bool solo = Multiplayer.mode == MultiplayerMode.Offline;
        bool esquerda = false, direita = false;
        for (int j = 0; j < 4; j++)
        {
            var p = Multiplayer.GetPlayer(j);
            bool presente = solo ? j < 2 : p.connected;
            if (ativos[j] != presente || !solo && (p.joinedThisFrame || Time.frameCount <= 1))
            {
                pilotos[j].SetActive(presente);
                nomes[j].SetActive(presente);
                if (presente && !solo)
                {
                    string nome = p.name.Length > 16 ? p.name.Substring(0, 15) + "…" : p.name;
                    string dica = Multiplayer.mode == MultiplayerMode.Local
                        ? (j == 0 ? "WASD" : j == 1 ? "Setas" : "Controle " + (j + 1))
                        : nome;
                    Game.SetText("Nome " + (j + 1), "J" + (j + 1) + "    " + dica);
                }
                ativos[j] = presente;
            }
            if (!presente) continue;
            if (p.joinedThisFrame) pilotos[j].transform.position = inicio[j];
            float x = p.GetAxis("Horizontal"), z = -p.GetAxis("Vertical");
            bool aceno = p.GetButtonDown("Jump");
            if (solo)
            {
                x = (Input.GetKey(j == 0 ? KeyCode.D : KeyCode.RightArrow) ? 1 : 0)
                    - (Input.GetKey(j == 0 ? KeyCode.A : KeyCode.LeftArrow) ? 1 : 0);
                z = (Input.GetKey(j == 0 ? KeyCode.S : KeyCode.DownArrow) ? 1 : 0)
                    - (Input.GetKey(j == 0 ? KeyCode.W : KeyCode.UpArrow) ? 1 : 0);
                aceno = Input.GetKeyDown(j == 0 ? KeyCode.Space : KeyCode.Return);
            }
            var voo = pilotos[j].transform;
            var pos = voo.position;
            float passo = velocidade * Time.deltaTime / Mathf.Max(1f, Mathf.Sqrt(x*x + z*z));
            pos.x = Mathf.Clamp(pos.x + x*passo, -5.6f, 5.6f);
            pos.z = Mathf.Clamp(pos.z + z*passo, -3.35f, 3.2f);
            voo.position = pos;
            voo.eulerAngles = new Vector3(z * 6, x * 30, -x * 9);
            var anim = gestos[j];
            if (aceno) anim.CrossFadeInFixedTime("ACENAR", .2f);
            else if (anim.GetCurrentAnimatorStateInfo(0).IsName("ACENAR") &&
                anim.GetCurrentAnimatorStateInfo(0).normalizedTime > .85f) anim.CrossFadeInFixedTime("VOAR", .2f);

            for (int k = 0; k < 4; k++)
            {
                if (coletadas[k] || !Perto(pos, gemas[k].transform.position)) continue;
                coletadas[k] = true;
                gemas[k].SetActive(false);
                total++;
                Game.AddScore();
                Game.PlaySound("Sinal");
            }
            esquerda |= Perto(pos, bases[0].transform.position);
            direita |= Perto(pos, bases[1].transform.position);
        }
        for (int k = 0; k < 4; k++)
            if (!coletadas[k]) gemas[k].transform.Rotate(0, 82 * Time.deltaTime, 0);
        for (int k = 0; k < 2; k++)
        {
            bool ligado = total == 4 && (k == 0 ? esquerda : direita);
            if (ligado == acesos[k]) continue;
            acesos[k] = ligado;
            feixes[k].SetActive(ligado);
        }
        carga = acesos[0] && acesos[1] ? carga + Time.deltaTime : 0;
        if (carga >= segundos) { Game.Show("Conexão     100%", 1); Game.Win("Os dois faróis estão acesos!"); return; }
        string texto = total < 4 ? "Reúnam os núcleos     " + total + " / 4"
            : !solo && Multiplayer.playerCount < 2 ? "Convide um segundo piloto com F6"
            : carga == 0 ? "Pousem nos dois círculos ao mesmo tempo"
            : "Conexão     " + (int)(100 * carga / segundos) + "%";
        if (texto != aviso) { aviso = texto; Game.Show(texto, 3600); }
    }
}
