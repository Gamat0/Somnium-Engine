// SPDX-License-Identifier: MIT
using Somnium;

public class Giro : SomniumBehaviour
{
    [Tooltip("Velocidade em graus por segundo")]
    [Range(-180, 180)] public float velocidade = 70f;
    public Vector3 eixo = Vector3.up;

    void Update()
    {
        transform.Rotate(eixo * velocidade * Time.deltaTime);
    }
}
