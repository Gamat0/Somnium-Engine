// SPDX-License-Identifier: MIT
using Somnium;

public class Portal : SomniumBehaviour
{
    [Range(1, 9)] public int cristais = 3;
    public string mensagem = "O portal despertou!";

    void OnTriggerEnter(Collider outro)
    {
        if (!outro.gameObject.CompareTag("player")) return;

        int faltam = cristais - (int)Game.score;
        if (faltam <= 0)
            Game.Win(mensagem);
        else
            Game.Show(faltam == 1 ? "Falta um cristal." : $"Faltam {faltam} cristais.");
    }
}
