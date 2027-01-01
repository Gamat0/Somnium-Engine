# Campos ocultos de scripts C#

Use `[HideInInspector]` quando o valor pertence à cena e o Inspetor deve omitir o controle. A Somnium lê o valor antes de `Awake`. O Monitor de scripts continua permitindo consultar o campo durante o jogo, em modo de leitura.

```csharp
using Somnium;

public class Placar : SomniumBehaviour
{
    [HideInInspector] public int recorde = 5;
    [SerializeField, HideInInspector, FormerlySerializedAs("placar")]
    private int pontos = 2;
    [System.NonSerialized] public int sequencia = 0;

    void Awake() => Debug.Log($"{recorde} / {pontos} / {sequencia}");
}
```

Se a cena traz `recorde = 17`, `placar = 22` e `sequencia = 9`, a saída é `17 / 22 / 0`. Se estiverem presentes `pontos` e `placar`, vale o nome atual. O atributo `[SerializeField]` permite carregar um campo privado. O atributo `[System.NonSerialized]` exclui o campo dos dados carregados.

O importador da Unity para Windows usa os nomes anteriores nos componentes de script em cenas e Prefabs de texto. A conversão exige um script compilável e um tipo de campo já suportado. Arrays, classes arbitrárias e dados descartados por uma importação anterior continuam fora desse fluxo. Para recuperar um valor perdido na conversão anterior, importe uma cópia da fonte em um projeto de teste e confira o resultado antes de alterar sua cena.

## Números e texto vindos da Unity

Na importação para Windows, os campos numéricos simples seguem o tipo C# declarado. Um `int` conserva os valores de −2.147.483.648 a 2.147.483.647. Um `float` usa precisão simples e um `double` usa precisão dupla. O importador lê os decimais com ponto, aceita notação científica e reconhece padrões hexadecimais IEEE de ponto flutuante.

Por exemplo, `int placar = 16777217` mantém o último dígito. O valor `0.1234567890123` de um campo `double` chega ao projeto sem passar por `float`. As restrições de vetores, transformações e argumentos de eventos continuam as mesmas.

Um campo `string` admite até 65.536 unidades UTF-16 depois da leitura. Um caractere como 🚀 ocupa duas unidades. O leitor entende texto simples, aspas simples duplicadas, aspas duplas com escapes e frases continuadas em linhas recuadas.

Confira os avisos na prévia antes de confirmar. Quando o valor excede o limite, o número é inválido ou o texto usa uma forma incompatível, o aviso identifica o script e o campo omitido. O script usará o inicializador desse campo. Para manter o valor, cancele a conversão e ajuste uma cópia da origem.

## Texto em várias linhas

Em cenas e Prefabs de texto, a Somnium reconhece dois [estilos de bloco YAML](https://yaml.org/spec/1.2.2/#81-block-scalar-styles) nos campos de script. Use `|` para diálogos com quebras de linha fixas e `>` para parágrafos que o arquivo divide em várias linhas.

```yaml
MonoBehaviour:
  dialogo: |-
    Quem está aí?
      Sou eu.
  objetivo: >-
    Encontre as chaves
    no jardim.
  pontos: 17
```

O diálogo fica em duas linhas, com dois espaços antes de “Sou eu.”. O objetivo vira “Encontre as chaves no jardim.”. O valor de `pontos` continua sendo 17. Em ambos os estilos, aspas, barras e sequências como `\n` no conteúdo permanecem literais. O estilo `>` conserva a separação dos parágrafos e as quebras junto às linhas mais recuadas.

- Com `|` ou `>`, a quebra final do último trecho de texto é preservada, se houver.
- Com `|-` ou `>-`, a quebra final e as linhas vazias seguintes são removidas.
- Com `|+` ou `>+`, todas as quebras finais são preservadas.

O primeiro conteúdo define o recuo comum. Quando a primeira linha já precisa de espaços à esquerda, use um número de 1 a 9 para informar o recuo em relação ao campo. Por exemplo, em `|2-` são retirados dois espaços além do recuo do campo. As quebras de linha são normalizadas para LF e contam no limite do texto. Um recuo incompatível ou um indicador inválido gera um aviso na prévia.

Consulte também [Scripts no Windows](Scripts-Windows.md) e [Eventos persistentes](Eventos-no-Inspetor-Windows.md).
