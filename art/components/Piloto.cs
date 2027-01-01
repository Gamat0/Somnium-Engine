// SPDX-License-Identifier: MIT
using Somnium;

public class Piloto : SomniumBehaviour
{
    [Header("Controles de voo")]
    [Range(15, 250)] public float giro = 105;
    [Range(.1f, 3)] public float subida = 1.2f;
    [Range(.05f, 1)] public float mistura = .32f;
    [Tooltip("Nome do clipe incorporado no FBX do robô")]
    public string saudacao = "ACENAR";
    Animator movimento;
    Vector3 inicio;

    void Start()
    {
        inicio = transform.position;
        movimento = GetComponent<Animator>();
        if (movimento == null || !movimento.HasState("VOAR") || !movimento.HasState(saudacao))
        {
            Debug.LogError("O modelo precisa dos clipes VOAR e " + saudacao);
            enabled = false;
            return;
        }
        movimento.Play("VOAR");
    }

    void Update()
    {
        float dt = Time.deltaTime;
        transform.Rotate(0, Input.GetAxisRaw("Horizontal") * giro * dt, 0);
        var p = transform.position;
        p.y = Mathf.Clamp(p.y + Input.GetAxisRaw("Vertical") * subida * dt, inicio.y - .38f, inicio.y + .52f);
        transform.position = p;
        var estado = movimento.GetCurrentAnimatorStateInfo(0);
        if (Input.GetKeyDown(KeyCode.Space))
        {
            movimento.CrossFadeInFixedTime(saudacao, mistura);
            Game.Show("Olá!   •   " + saudacao, 1.2f);
        }
        else if (estado.IsName(saudacao) && estado.normalizedTime >= .88f)
            movimento.CrossFadeInFixedTime("VOAR", mistura);

        if (Input.GetKeyDown(KeyCode.R))
        {
            transform.position = inicio;
            transform.eulerAngles = Vector3.zero;
            movimento.Play("VOAR");
            Game.Show("Voo reiniciado", 1);
        }
    }
}
