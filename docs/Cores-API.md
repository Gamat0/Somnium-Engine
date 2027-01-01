# Cores nos scripts C#

A Somnium oferece 157 propriedades de cor em `Color`, contando os nomes equivalentes e `clear`. A paleta inclui `orange`, `cornflowerBlue`, `softRed`, `rebeccaPurple`, `gray1` a `gray9` e os tons básicos. O arquivo `managed/api/Colors.cs` lista os nomes adicionais.

## Escolher uma cor para um material

```csharp
using UnityEngine;

public class Tinta : MonoBehaviour
{
    public Color inicio = Color.yellow;
    public Color fim = Color.cornflowerBlue;

    void Start()
    {
        Color tinta = Color.Lerp(inicio, fim, 0.25f);
        GetComponent<Renderer>().material.color = tinta;
        Debug.Log("#" + ColorUtility.ToHtmlStringRGBA(tinta));
    }
}
```

Adicione o componente a um objeto com malha e material. O Inspetor usa os mesmos tons da API para inicializar os campos. O analisador reconhece referências como `Color.orange`, aliases da classe, nomes importados por `using static` e argumentos numéricos constantes em construtores de `Color`, `Color32` e `Vector4` atribuídos a um campo `Color`. O valor inicial de uma propriedade definida pelo jogo fica a cargo do script. Isso evita executar código do projeto durante a leitura do Inspetor.

## Distinguir nomes C# e HTML

Na Somnium, `Color.yellow` corresponde a `#FFEB04`. A mesma palavra como entrada de `ColorUtility.TryParseHtmlString` designa o amarelo da Web. Ao trocar uma constante pela leitura de um arquivo de texto, guarde o hexadecimal se precisar reproduzir o tom.

| Expressão C# | RGB | Nome HTML | RGB |
| --- | --- | --- | --- |
| `Color.yellow` | `#FFEB04` | `yellow` | `#FFFF00` |
| `Color.green` | `#00FF00` | `green` | `#008000` |
| `Color.purple` | `#A020F0` | `purple` | `#800080` |
| `Color.maroon` | `#B03060` | `maroon` | `#800000` |

A entrada hexadecimal admite `#RGB`, `#RGBA`, `#RRGGBB` e `#RRGGBBAA`. A ausência de alfa indica opacidade total. Se a entrada for inválida, o método devolve `false` e define a saída como `Color.clear`. Para gravar o resultado, acrescente `#` ao retorno de `ToHtmlStringRGB` ou `ToHtmlStringRGBA`. Na API da Somnium, `cor.ToHex(true)` inclui o prefixo e o alfa.

## Converter, interpolar e imprimir

- **Color e Vector4** usam canais de ponto flutuante na ordem RGBA ou XYZW. A conversão implícita preserva o alfa. `grayscale` e `maxColorComponent` consideram só RGB. O operador `==` usa tolerância numérica e `Equals` faz a comparação exata.
- **Color32** guarda quatro bytes, acessíveis nos índices de 0 a 3. A conversão a partir de `Color` limita cada canal ao intervalo de 0 a 1 e arredonda para o byte mais próximo.
- **Lerp e LerpUnclamped** interpolam também o alfa. A primeira limita o fator ao intervalo de 0 a 1. A segunda permite extrapolar. A interpolação direta em `Color32` descarta a parte fracionária. Entre 0 e 255, o ponto médio dá 127. Interpolar primeiro em `Color` e converter ao final dá 128.
- **RGBToHSV e HSVToRGB** usam matiz e saturação na escala de 0 a 1. A chamada `Color.HSVToRGB(.25f, .5f, 2f)` conserva o brilho HDR e produz RGB `(1.5, 2, 1)`. Use `hdr: false` para limitar os canais depois da conversão. A saída é opaca.
- **linear e gamma** mantêm o alfa. Em intensidades maiores que 1, as conversões usam expoentes de 2,2 e seu inverso. Para mudar um único canal, use `Mathf.GammaToLinearSpace` e `Mathf.LinearToGammaSpace`.
- **ToString** sem argumentos conserva o formato hexadecimal `#rrggbbaa` das versões anteriores da Somnium. Para mostrar os quatro canais no formato `RGBA(...)`, use `cor.ToString("F2")` ou `bytes.ToString("X2")`.

## Verificação

Com o runtime recompilado, execute `npm.cmd test`. Os testes em `tests/colors-api.ts` verificam a leitura de cores pelo Inspetor e as conversões durante a partida. Alguns inicializadores válidos em C# podem ficar fora das formas reconhecidas pelo Inspetor.
