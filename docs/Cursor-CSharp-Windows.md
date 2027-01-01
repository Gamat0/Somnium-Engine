# Cursor por C# no Windows e na Web

Use o cursor travado para olhar ao redor e o cursor livre para abrir um menu. Este código funciona na prévia do editor e nos jogos exportados. Crie um script chamado **MouseDoJogo.cs**, cole o exemplo, anexe-o a um objeto ativo e pressione **F5**.

```csharp
using UnityEngine;

public class MouseDoJogo : MonoBehaviour
{
    void Start()
    {
        EntrarNoJogo();
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.M))
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        if (Input.GetKeyDown(KeyCode.J))
            EntrarNoJogo();
    }

    private void EntrarNoJogo()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}
```

**M** libera o cursor e **J** volta ao jogo. A câmera só gira se houver um controlador ou um script que consuma o movimento. O [modo FPS do projeto](Vista-Jogo-Windows.md) continua disponível para quem prefere configurar a captura sem código.

## Movimento e visibilidade

| Comando | Efeito |
| --- | --- |
| `Cursor.lockState = CursorLockMode.None` | Permite mover o mouse livremente, inclusive para fora do jogo. |
| `Cursor.lockState = CursorLockMode.Confined` | Limita o ponteiro à imagem do jogo, com acesso aos botões. |
| `Cursor.lockState = CursorLockMode.Locked` | Mantém o ponteiro no centro e fornece movimento relativo. A seta fica oculta. |
| `Cursor.visible = false` | Oculta a seta dentro do jogo sem mudar a captura. |
| `Cursor.visible = true` | Volta a mostrar a seta nos modos livre e confinado. |

A primeira escrita em `lockState` assume a escolha do modo, inclusive se o projeto tiver **Mouse FPS** ativado. Mudar apenas a imagem ou a visibilidade preserva a escolha atual. A política vale para a partida e é local em rede. Os painéis da Somnium conservam seus próprios ponteiros.

**Esc** solta a captura para você usar o editor. Clique na imagem para voltar. Em modo travado, esse primeiro clique não dispara. Pausar, perder o foco e parar também liberam o ponteiro. Na Web, o navegador pode exigir um clique no fundo do jogo ou negar a captura. O jogo continua acessível quando o pedido falha.

O componente lê a escolha feita no próprio passo. Depois que a janela processa o pedido, `Cursor.lockState` reflete a captura informada pela plataforma na próxima entrada. `Cursor.visible` guarda a visibilidade solicitada, mesmo enquanto o modo travado oculta a seta. Prefira trocar o modo em resposta à abertura de um menu ou a outra ação. Repetir a mesma atribuição em todos os quadros não deve anular a saída por Esc.

## Desenhar uma mira

Crie a textura uma vez. A primeira linha escrita com `SetPixel` é a inferior. O ponto de clique de `SetCursor` usa a origem no canto **superior esquerdo**. No exemplo, o ponto de clique coincide com o centro da cruz.

```csharp
using UnityEngine;

public class Mira : MonoBehaviour
{
    void Start()
    {
        var imagem = new Texture2D(17, 17, TextureFormat.RGBA32, false);
        for (int i = 0; i < 17; i++)
        {
            imagem.SetPixel(8, i, Color.white);
            imagem.SetPixel(i, 8, Color.white);
        }
        imagem.Apply();
        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = true;
        Cursor.SetCursor(imagem, new Vector2(8, 8), CursorMode.Auto);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.R))
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
    }
}
```

- **Auto** usa o ponteiro nativo quando disponível. Na Web, uma captura confinada usa a seta desenhada pelo jogo.
- **ForceSoftware** desenha a textura sobre a interface. O clique mantém o deslocamento configurado.
- Para restaurar a imagem do sistema, passe `null`. Essa operação conserva a visibilidade e o modo de movimento.

A implementação de `Texture2D` para cursores aceita RGBA32 de 1 × 1 até 64 × 64 pixels, sem mipmaps. Preencha com `SetPixel` ou `SetPixels32`, chame `Apply()` e escolha um ponto de clique inteiro dentro da imagem. A API atual cobre texturas criadas por código. Campos de textura importada pelo Inspetor e a API completa de texturas da Unity ficam fora desta versão.

## Exemplo Cursor em jogo

Abra **Projetos/Cursor em jogo.somnium** no pacote de exemplos ou use **Estudos/Cursor em jogo.html** offline. Pressione **1**, **2** ou **3** para mudar o movimento. Use **4** e **5** para comparar a mira automática com o desenho por software. Clique no alvo para conferir a precisão. **V** alterna a visibilidade e **0** restaura a seta. **1** sempre devolve o mouse livre e visível.

Referências de comportamento na Unity 6 — [lockState](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/cursor/lockstate), [visible](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/cursor/visible) e [SetCursor](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/cursor/setcursor).
