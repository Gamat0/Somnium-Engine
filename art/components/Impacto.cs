// SPDX-License-Identifier: MIT
using UnityEngine;
using UnityEngine.SceneManagement;

// As três cápsulas recebem a mesma velocidade. Compare os modos no Inspetor.
[RequireComponent(typeof(Rigidbody))]
public class Impacto : MonoBehaviour
{
    [Range(10, 1500)] public float velocidade = 1200f;
    Rigidbody corpo;
    Collider barreira;
    Transform previsao;
    Color corInicial;
    bool lancado;
    bool sensor;
    bool parede;

    void Start()
    {
        corpo = GetComponent<Rigidbody>();
        corpo.useGravity = false;
        if (name != "Cápsula azul") return;
        var alvo = GameObject.Find("Parede 2");
        var marca = GameObject.Find("Parada prevista");
        if (!alvo || !marca) return;
        barreira = alvo.GetComponent<Collider>();
        if (!barreira) return;
        previsao = marca.transform;
        corInicial = barreira.GetComponent<Renderer>().material.color;
        PreverParada();
    }

    // O sensor continua ativo. Só procuramos um obstáculo sólido para a previsão.
    void PreverParada()
    {
        if (!corpo.SweepTest(Vector3.right, out var hit, 20f, QueryTriggerInteraction.Ignore))
        {
            previsao.gameObject.SetActive(false);
            return;
        }
        previsao.gameObject.SetActive(true);
        var ponto = previsao.position;
        ponto.x = corpo.position.x + hit.distance;
        previsao.position = ponto;
        Debug.Log("Cápsula azul    •    parada prevista em " + hit.collider.name + "    •    X = " + ponto.x);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.R) && name == "Cápsula azul")
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        if (!lancado && barreira && Input.GetKeyDown(KeyCode.I))
        {
            var colisor = GetComponent<Collider>();
            bool ignorar = !Physics.GetIgnoreCollision(colisor, barreira);
            Physics.IgnoreCollision(colisor, barreira, ignorar);
            barreira.GetComponent<Renderer>().material.color = ignorar ? new Color(.16f, .27f, .38f) : corInicial;
            PreverParada();
        }
        if (lancado || !Input.GetKeyDown(KeyCode.Space)) return;
        lancado = true;
        corpo.linearVelocity = Vector3.right * velocidade;
    }

    void OnTriggerEnter(Collider outro)
    {
        if (sensor || !outro.name.StartsWith("Sensor")) return;
        sensor = true;
        outro.GetComponent<Renderer>().material.color = new Color(.16f, 1f, .52f);
        Debug.Log(name + " passou pelo sensor");
    }

    void OnCollisionEnter(Collision toque)
    {
        if (toque.collider.name.StartsWith("Parede"))
        {
            parede = true;
            toque.collider.GetComponent<Renderer>().material.color = new Color(1f, .58f, .04f);
        }
        Debug.Log(name + " em " + toque.collider.name + "    •    sensor " + sensor + "    •    parede " + parede);
        if (toque.contactCount == 0) return;
        var ponto = toque.GetContact(0);
        Debug.Log(name + "    •    contato X " + ponto.point.x + "    •    normal X " + ponto.normal.x
            + "    •    impulso " + toque.impulse.magnitude + " N·s");
    }
}
