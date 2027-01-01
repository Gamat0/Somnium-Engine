// SPDX-License-Identifier: MIT
using UnityEngine;

// No exemplo, a câmera lê o teclado. As instâncias nos botões só recebem cliques.
public class CursorEmJogo : MonoBehaviour
{
    public int acao = 0;
    private int acertos;
    private string ultimoEstado = "";

    void Start()
    {
        if (acao == 0) Escolher(1);
    }

    void Update()
    {
        if (acao != 0) return;
        if (Input.GetKeyDown(KeyCode.Alpha1)) Escolher(1);
        if (Input.GetKeyDown(KeyCode.Alpha2)) Escolher(2);
        if (Input.GetKeyDown(KeyCode.Alpha3)) Escolher(3);
        if (Input.GetKeyDown(KeyCode.Alpha4)) Escolher(4);
        if (Input.GetKeyDown(KeyCode.Alpha5)) Escolher(5);
        if (Input.GetKeyDown(KeyCode.Alpha0)) Escolher(6);
        if (Input.GetKeyDown(KeyCode.V)) Escolher(7);

        CursorLockMode modo = Cursor.lockState;
        string estado = modo == CursorLockMode.Locked ? "Travado" :
            modo == CursorLockMode.Confined ? "Confinado" : "Livre";
        estado += Cursor.visible && modo != CursorLockMode.Locked ? "   /   visível" : "   /   oculto";
        if (estado != ultimoEstado)
        {
            Game.SetText("Estado", estado);
            ultimoEstado = estado;
        }
    }

    void OnClick()
    {
        if (acao == 8)
        {
            acertos++;
            Game.SetText("Alvo", "Acertos   " + acertos);
        }
        else Escolher(acao);
    }

    private void Escolher(int tecla)
    {
        switch (tecla)
        {
            case 1:
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                break;
            case 2:
                Cursor.lockState = CursorLockMode.Confined;
                Cursor.visible = true;
                break;
            case 3:
                Cursor.lockState = CursorLockMode.Locked;
                break;
            case 4:
            case 5:
                Cursor.SetCursor(CriarMira(), new Vector2(12, 12),
                    tecla == 4 ? CursorMode.Auto : CursorMode.ForceSoftware);
                Cursor.visible = true;
                break;
            case 6:
                Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
                Cursor.visible = true;
                break;
            case 7:
                Cursor.visible = !Cursor.visible;
                break;
        }
    }

    private Texture2D CriarMira()
    {
        var imagem = new Texture2D(25, 25, TextureFormat.RGBA32, false);
        var verde = new Color(0.29f, 1f, 0.78f, 1f);
        var borda = new Color(0.03f, 0.08f, 0.12f, 1f);
        for (int y = 0; y < 25; y++)
        for (int x = 0; x < 25; x++)
        {
            int dx = x - 12;
            int dy = y - 12;
            int raio = dx * dx + dy * dy;
            if ((raio >= 52 && raio <= 83) || raio <= 2 ||
                (raio >= 28 && (dx == 0 || dy == 0)))
                imagem.SetPixel(x, y, verde);
            else if ((raio >= 37 && raio <= 105) || raio <= 6 ||
                     (raio >= 24 && (dx * dx <= 1 || dy * dy <= 1)))
                imagem.SetPixel(x, y, borda);
        }
        imagem.Apply();
        return imagem;
    }
}
