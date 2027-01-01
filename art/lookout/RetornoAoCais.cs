// SPDX-License-Identifier: MIT
using Somnium;

// A posição inicial é a âncora. Reposicionar apenas o corpo preserva as engrenagens.
public sealed class RetornoAoCais : SomniumBehaviour
{
    [Tooltip("Altura de retorno em relação à posição inicial do jogador")]
    public float limite = -2.5f;
    private Vector3 origem;
    private Rigidbody corpo;

    void Awake()
    {
        origem = transform.position;
        corpo = GetComponent<Rigidbody>();
    }

    void Update()
    {
        if (transform.position.y >= origem.y + limite) return;
        corpo.velocity = Vector3.zero;
        transform.position = origem;
        Game.Show("@volta");
    }
}
