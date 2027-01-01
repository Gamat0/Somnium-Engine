// SPDX-License-Identifier: MIT
using UnityEngine;
using UnityEngine.SceneManagement;

public class Rotores : MonoBehaviour
{
    [Range(.1f, 12)] public float impulso = 3.6f;
    readonly Rigidbody[] corpos = new Rigidbody[3];
    readonly UIElement[] leituras = new UIElement[3];
    UIElement modo;
    bool controla;

    void Start()
    {
        controla = gameObject.name == "Controle";
        for (int i = 0; i < corpos.Length; i++)
        {
            corpos[i] = GameObject.Find("Rotor " + i).GetComponent<Rigidbody>();
            leituras[i] = GameObject.Find("Leitura " + i).GetComponent<UIElement>();
        }
        modo = GameObject.Find("Modo").GetComponent<UIElement>();
        if (controla)
        {
            Debug.Log("Rotores prontos. Inércias proporcionais às massas 1, 2 e 4 kg.");
            Acao("Impulso");
        }
    }

    void Acao(string nome)
    {
        if (nome == "Reiniciar")
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            return;
        }
        var proximo = (RigidbodyInterpolation)(((int)corpos[0].interpolation + 1) % 3);
        foreach (var rb in corpos)
        {
            if (nome == "Impulso") rb.AddTorque(0, 0, impulso, ForceMode.Impulse);
            if (nome == "Inverter") rb.AddRelativeTorque(0, 0, -impulso, ForceMode.Impulse);
            if (nome == "Frear") rb.angularVelocity = Vector3.zero;
            if (nome == "Modo") rb.interpolation = proximo;
        }
        if (nome == "Modo")
        {
            var texto = proximo == RigidbodyInterpolation.Interpolate ? "Interpolar" :
                        proximo == RigidbodyInterpolation.Extrapolate ? "Extrapolar" : "Sem suavização";
            modo.text = "I    " + texto;
            Debug.Log("Desenho do movimento · " + texto);
        }
        else Debug.Log("Comando · " + nome);
    }

    void OnClick() => Acao(gameObject.name);

    void Update()
    {
        if (!controla) return;
        if (Input.GetKeyDown(KeyCode.Space)) Acao("Impulso");
        if (Input.GetKeyDown(KeyCode.V)) Acao("Inverter");
        if (Input.GetKeyDown(KeyCode.I)) Acao("Modo");
        if (Input.GetKeyDown(KeyCode.B)) Acao("Frear");
        if (Input.GetKeyDown(KeyCode.R)) Acao("Reiniciar");
    }

    void LateUpdate()
    {
        if (!controla) return;
        for (int i = 0; i < corpos.Length; ++i)
        {
            int graus = Mathf.RoundToInt(corpos[i].angularVelocity.z * Mathf.Rad2Deg);
            leituras[i].text = graus + " °/s";
        }
    }
}
