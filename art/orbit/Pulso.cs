// SPDX-License-Identifier: MIT
using Somnium;

public class Pulso : SomniumBehaviour
{
    [Range(0.1f, 3f), Tooltip("Tempo de vida do disparo, em segundos.")]
    public float duracao = 1.1f;

    private float expiraEm;

    void Start()
    {
        expiraEm = Time.time + duracao;
    }

    void Update()
    {
        if (Time.time >= expiraEm)
            Destroy(gameObject);
    }
}
