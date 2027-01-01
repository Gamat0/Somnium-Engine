# Passes de tela e Órbita de âmbar

Um passe de tela usa um material com grafo para transformar a imagem da câmera. Você pode, por exemplo, mostrar uma lembrança em preto e branco enquanto os indicadores do jogo continuam coloridos.

## Experimente no Laboratório de luz

No Windows, abra **Tutoriais → Laboratório de luz**, pressione **F5** e depois **4**. No pacote de exemplos para a Web, abra **Laboratório de luz** e use a mesma tecla. A quarta cena se chama **Órbita de âmbar**.

| Tecla | O que observar |
| --- | --- |
| **X** | A segunda câmera deixa de desenhar os anéis. As sondas da terceira câmera continuam visíveis. |
| **Z** | Com os anéis ativos, a parte de trás do disco passa a cobrir o planeta. Pressione de novo para recuperar a profundidade da primeira câmera. |
| **G** | O primeiro passe reduz as cores a tons de cinza. Os nomes das sondas continuam em turquesa. |
| **N** | O segundo passe inverte as cores. Experimente combiná-lo com **G**. |
| **I** | Alterna a força entre 40% e 100%. Quando os dois efeitos estão desligados, ativa o primeiro. |
| **Espaço** | Avança para a próxima cena. Depois de Órbita, retorna a Materiais. |

Pare a execução e abra a cena pelo menu **Cena**. Selecione **Base • Planeta** na Hierarquia para ver a ordem das [câmeras](Pilha-de-cameras.md) e dos passes. Os anéis são uma textura com transparência sobre um plano inclinado em 3D. A profundidade da esfera oculta a parte distante desse plano.

## Crie um efeito

1. Selecione uma câmera **Base** e ative o pós-processamento.
2. Em **Passes de tela**, escolha **Criar passe em tons de cinza**. O editor cria um material e o associa à câmera. Para reutilizar um grafo, use **Adicionar passe de tela…**. Na edição isolada de prefabs, escolha um material já existente.
3. Ajuste a **Força** entre 0 e 1 e observe a aba **Jogo**. O valor 0 equivale a desligar o efeito. Em 1, o passe entrega a saída integral do grafo.
4. Mova o passe com as setas. Cada grafo recebe a saída do anterior. Remover uma entrada da câmera preserva o material na biblioteca.
5. No Windows, edite o grafo pela biblioteca de materiais. Para trazer um efeito da URP, siga o [guia de importação](Subgrafos-Unity.md). Se faltar um material ou o grafo, selecione outra entrada no Inspetor.

## Controle por C#

O script abaixo é uma extensão da Somnium. Anexe-o a uma câmera Base com pelo menos um passe. A tecla **G** alterna o primeiro efeito e **I** alterna a intensidade. A lista começa no índice zero.

```csharp
using Somnium;

public class Filtro : SomniumBehaviour
{
    ScreenPass efeito;

    void Start()
    {
        var lente = GetComponent<Camera>();
        if (lente && lente.screenPassCount > 0)
            efeito = lente.GetScreenPass(0);
    }

    void Update()
    {
        if (efeito == null) return;
        if (Input.GetKeyDown(KeyCode.G)) efeito.enabled = !efeito.enabled;
        if (Input.GetKeyDown(KeyCode.I))
            efeito.intensity = efeito.intensity > .5f ? .4f : 1f;
    }
}
```

`lente.MoveScreenPass(1, 0)` move a segunda entrada para a primeira posição e devolve `false` se um índice for inválido. Uma referência de `GetScreenPass(0)` continua consultando a primeira posição. Use `materialName` ou `materialId` para verificar qual material ocupa esse lugar. A leitura com índice inválido lança `ArgumentOutOfRangeException`. O jogo limita a força ao intervalo de 0 a 1 e recusa valores não finitos.

## Ordem e limites

## Importar um grafo Fullscreen

O importador aceita operações **Minimum**, **Maximum**, **Absolute**, **Negate**, **Step**, **Smoothstep**, **Clamp** e **Divide** em um passe Fullscreen compatível. Por exemplo, a entrada de **Smoothstep** pode variar a cada pixel e os dois limites precisam ser escalares conhecidos na conversão. **Clamp** também requer limites constantes. **Divide** aceita um divisor escalar constante. Para manter a precisão no shader, a largura da transição e o módulo do divisor precisam alcançar 0,0001. Expressões fora desses limites geram um aviso na importação.

## Criar máscaras por pixel

Use **Degrau** para separar áreas claras das escuras. Conecte um número de 0 a 1 à entrada **Limiar** e **Tons de cinza** à entrada **Valor**. O passe produz branco onde o valor atinge ou supera o limiar e preto abaixo dele. Se ligar a cor diretamente, a comparação ocorre separadamente em cada canal RGB.

Para criar uma borda gradual entre dois limites, subtraia o limite inferior do valor, divida pela diferença positiva entre os limites e ligue o resultado a **Transição suave**. O nó produz 0 abaixo do intervalo, 1 acima dele e uma interpolação cúbica no meio. Para combinar duas máscaras, use **Mínimo** para a interseção e **Máximo** para a união. **Valor absoluto** converte uma diferença com sinal em distância.

Cada câmera Base aceita até quatro passes, com até 64 nós por grafo. A Somnium desenha a Base e suas sobreposições, aplica os volumes e o FXAA da Base, executa os grafos em ordem e desenha a interface por último. Os passes das câmeras Overlay ficam inativos. A vista livre da aba Cena conserva a própria câmera.

- **Cor base** lê o RGB linear já composto. O resultado de uma inversão misturado com a entrada em partes iguais aparece em torno de `#bcbcbc` na saída sRGB.
- **UV** vai de (0, 0) no alto à esquerda a (1, 1) embaixo à direita. **Posição** usa o intervalo de −1 a 1 nos dois eixos, com Z igual a zero. A normal do plano é (0, 0, 1). **Tempo** usa os segundos da cena.
- No Windows, os grafos geram HLSL no passe de composição do Direct3D 12. Alterar apenas a força atualiza o buffer de constantes. A exportação para navegador gera GLSL para a mesma sequência.
- Cada grafo processa a cor de um pixel. Leitura de pixels vizinhos, normais da cena, profundidade como textura, múltiplos destinos e classes C# personalizadas de `ScriptableRenderPass` ainda exigem adaptação. O projeto não compila HLSL externo durante a importação.

A verificação local cobre composição com e sem FXAA, intensidade intermediária, recarga do shader, mudança de cena e uma entrada inválida entre passes válidos. Os resultados de cor usam capturas da Somnium. Para adaptar scripts que controlam os efeitos, consulte o [guia de compatibilidade das APIs C#](API-Unity-Windows.md) e os [controles de volume](Volumes-CSharp.md).
