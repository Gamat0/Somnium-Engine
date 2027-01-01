// SPDX-License-Identifier: MIT
using Somnium;

// O mesmo comportamento é usado em um jogo 2D e em outro 3D.
public class LimiteDeQueda : SomniumBehaviour
{
    [Tooltip("Altura mínima antes de voltar ao início da fase.")]
    public float altura = -6f;

    void Update()
    {
        if (transform.position.y < altura)
            Game.Restart();
    }
}
