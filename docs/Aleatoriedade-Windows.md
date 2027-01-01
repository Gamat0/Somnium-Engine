# Aleatoriedade e cores em C# na Somnium

Use `Somnium.Random` para variar posições, rotações e cores ou para repetir a mesma sequência durante um teste. A sequência estática é compartilhada pelos scripts da mesma máquina virtual. Sem uma semente explícita, a primeira sequência parte do relógio.

## Variar uma pedra sem afetar os próximos sorteios

Crie um script chamado `Pedra.cs` e associe-o a um objeto com malha. O script sorteia um ponto no plano XZ e uma rotação no eixo Y. Ele aplica a cor HTML escolhida no Inspetor. Se o campo estiver vazio ou inválido, sorteia um tom de terra. Para obter variantes, dê a cada pedra uma semente diferente.

```csharp
using Somnium;
using Random = Somnium.Random;

public class Pedra : SomniumBehaviour
{
    public int semente = 37;
    public float raio = 3;
    public string cor = "#B98961";

    void Start()
    {
        Random.State anterior = Random.state;
        try
        {
            Random.InitState(semente);
            Vector2 ponto = Random.insideUnitCircle * raio;
            Vector3 destino = transform.worldPosition + new Vector3(ponto.x, 0, ponto.y);
            Quaternion giro = Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up);
            transform.SetPositionAndRotation(destino, giro);

            if (!ColorUtility.TryParseHtmlString(cor, out var tinta))
                tinta = Random.ColorHSV(.04f, .10f, .25f, .55f, .45f, .8f);
            if (TryGetComponent<Renderer>(out var material))
                material.color = tinta;
        }
        finally
        {
            Random.state = anterior;
        }
    }
}
```

O alias `using Random = Somnium.Random;` evita ambiguidade em arquivos que também importam `System`. Para uma sequência independente pelos métodos `Next` e `NextSingle`, use `new System.Random(37)`. Os construtores de `Somnium.Random` preservam o uso de `new Random(37)` nos espaços de nomes da engine. A semente de uma instância pertence apenas àquela instância.

## Escolher a distribuição

| Expressão | Resultado |
| --- | --- |
| `Random.value` | Número real entre 0 e 1, incluindo os extremos. |
| `Random.Range(0, 4)` | Inteiro de 0 a 3. O primeiro limite entra, o segundo fica de fora. `Range(4, 0)` sorteia de 1 a 4. |
| `Random.Range(-2f, 2f)` | Número real entre os dois limites finitos, incluindo ambos. |
| `Random.insideUnitCircle` e `Random.onUnitCircle` | Ponto uniforme na área do disco unitário ou no seu contorno. |
| `Random.insideUnitSphere` e `Random.onUnitSphere` | Ponto uniforme no volume da esfera unitária ou na sua superfície. |
| `Random.rotation` e `Random.rotationUniform` | Quatérnio unitário com orientação uniforme. As duas propriedades usam a mesma distribuição. |
| `Random.ColorHSV()` | Cor opaca. Aceita pares de limites para matiz, saturação, brilho e alfa, nessa ordem. Cada canal é limitado ao intervalo entre 0 e 1. |

Em `Range`, limites iguais devolvem o próprio limite sem avançar o gerador. Valores infinitos ou NaN em limites de ponto flutuante geram `ArgumentOutOfRangeException` antes do sorteio.

## Repetir e retomar uma sequência

Chame `Random.InitState(semente)` uma vez no início de uma partida para fazê-la começar com a mesma sequência. Repetir essa chamada em cada quadro reinicia a sequência em cada quadro. A posição atual pode ser guardada em `Random.State`. Para persistir uma posição, salve as duas partes inteiras sem sinal `Low` e `High` e restaure com `Random.state = new Random.State(low, high);`. O estado também pode ser serializado com `System.Text.Json`.

O gerador usa SplitMix64. Para reproduzir um resultado, mantenha a mesma versão da Somnium, a semente e a ordem dos sorteios. A sequência é própria da Somnium e pode diferir da Unity. Cada sorteio é indivisível, mas a ordem entre várias tarefas pode variar. Use a técnica de guardar e restaurar em um trecho síncrono, sem intercalar sorteios de outros sistemas.

## Converter cores HTML

`ColorUtility.TryParseHtmlString` recebe `#RGB`, `#RGBA`, `#RRGGBB`, `#RRGGBBAA` e nomes de cores da Web como `red`, `cornflowerblue`, `darkgrey` e `transparent`. Aceita maiúsculas e minúsculas. O alfa vem por último e, se omitido, vale 255. A conversão de `#F084` produz `FF008844`. Em caso de erro, a função devolve `false` e atribui `Color.clear` à saída.

`ColorUtility.ToHtmlStringRGB` e `ColorUtility.ToHtmlStringRGBA` devolvem respectivamente seis e oito dígitos hexadecimais em maiúsculas, sem o prefixo `#`. Os canais usam o mesmo arredondamento de `Color32`. Para usar o resultado como nova entrada, acrescente `"#" + ColorUtility.ToHtmlStringRGBA(tinta)`. Os métodos existentes `Color.FromHex` e `Color.ToHex` continuam disponíveis.

## Verificação local

Na raiz da Somnium, execute `node tests/api-random.mjs` com o SDK privado instalado. O teste compila a API e o exemplo acima em uma pasta isolada. Verifica a leitura e restauração do estado, intervalos extremos, distribuição geométrica e as 65.536 combinações de quatro dígitos hexadecimais.
