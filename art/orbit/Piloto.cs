// SPDX-License-Identifier: MIT
using Somnium;

public class Piloto : SomniumBehaviour
{
    [Header("Movimento")]
    [Range(1f, 8f), Tooltip("Distância máxima do centro até cada lado da tela.")]
    public float limite = 7.7f;

    [Header("Canhão")]
    [Range(0.08f, 1f), Tooltip("Tempo mínimo entre disparos, em segundos.")]
    public float recarga = 0.22f;

    private AudioSource som;
    private float proximoDisparo;

    void Awake()
    {
        som = GetComponent<AudioSource>();
    }

    void Update()
    {
        if (Time.time < proximoDisparo)
            return;

        // A ação de pulo também dispara com Espaço ou com o botão do controle.
        bool disparar = Input.GetButton("fire") || Input.GetButtonDown("fire")
                     || Input.GetButton("jump") || Input.GetButtonDown("jump");
        if (!disparar)
            return;

        Instantiate("Pulso", transform.position + Vector3.up * 0.6f);
        som?.Play();
        proximoDisparo = Time.time + recarga;
    }

    void LateUpdate()
    {
        // O controle de plataforma move a nave em X antes da física.
        var posicao = transform.position;
        if (Mathf.Abs(posicao.x) > limite)
        {
            posicao.x = Mathf.Clamp(posicao.x, -limite, limite);
            transform.position = posicao;
        }
    }
}
