// SPDX-License-Identifier: MIT
using Somnium;

public class Entrada : SomniumBehaviour
{
    [Tooltip("Nome ou identificador da cena de jogo.")]
    public string destino = "Setor 7";

    void Awake()
    {
        // Os dois rótulos já precisam dos valores no primeiro quadro.
        Game.SetVariable("best", Game.Restore("best"));
        Game.SetVariable("meta", Ondas.Meta);
    }

    void OnClick()
    {
        Game.LoadScene(destino);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Return))
            OnClick();
    }
}
