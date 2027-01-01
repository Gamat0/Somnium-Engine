// SPDX-License-Identifier: MIT
using Somnium;

// O controlador de plataforma cuida do eixo X e do salto normal.
// As duas tolerâncias ajudam quem aperta Espaço um pouco cedo ou tarde.
public sealed class Travessia : SomniumBehaviour
{
    [Header("Salto")]
    [Range(0, 0.25f)] public float toleranciaNaBorda = 0.1f;
    [Range(0, 0.25f)] public float antecipacao = 0.12f;
    [Tooltip("Impulso para os saltos antecipados e de borda. Use o valor do controlador.")]
    public float impulso = 9.8f;
    [Header("Recuperação")]
    public float linhaDaAgua = -3.8f;
    public GameObject respingo;

    private Rigidbody corpo;
    private SpriteRenderer imagem;
    private Vector3 retorno;
    private GameObject ultimoSinal;
    private float pedidoAte = -1;
    private float apoioAte = -1;

    void Awake()
    {
        corpo = GetComponent<Rigidbody>();
        imagem = GetComponent<SpriteRenderer>();
        retorno = transform.position;
    }

    void Update()
    {
        float lado = Input.GetAxisRaw("Horizontal");
        if (lado != 0) imagem.flipX = lado < 0;

        bool apertou = Input.GetButtonDown("Jump");
        if (apertou) pedidoAte = Time.time + antecipacao;
        if (corpo.isGrounded) apoioAte = Time.time + toleranciaNaBorda;
        if (Time.time > apoioAte || Time.time > pedidoAte) return;

        if (!apertou || !corpo.isGrounded)
        {
            var v = corpo.velocity;
            v.y = impulso;
            corpo.velocity = v;
        }
        pedidoAte = apoioAte = -1;
        GetComponent<AudioSource>()?.Play();
    }

    void OnTriggerEnter2D(Collider2D sensor)
    {
        var sinal = sensor.gameObject;
        if (!sinal.CompareTag("retorno") || sinal == ultimoSinal) return;
        ultimoSinal = sinal;
        retorno = sinal.transform.position;
        retorno.z = transform.position.z;
        Game.SetVariable("retorno", retorno.x);
        Game.Show("@ancora", 1.15f);
    }

    void LateUpdate()
    {
        if (transform.position.y > linhaDaAgua) return;
        corpo.velocity = Vector3.zero;
        transform.position = retorno;
        pedidoAte = apoioAte = -1;
        respingo?.GetComponent<AudioSource>()?.Play();
        Game.Show("@volta", 1.1f);
    }
}
