# Animator em C# na Somnium

Um objeto com [controlador de animação ativo](Controlador-de-Animacao-Windows.md) oferece `GetComponent<Animator>()` mesmo quando só tem os clipes do grafo. Cada instância de um prefab tem seu próprio estado, relógio, parâmetros e gatilhos. Ao recarregar a cena, a engine descarta esses valores locais.

## Controlar o modelo de um personagem

Um [modelo GLB ou FBX com clipes](FBX-Windows.md) também oferece `Animator`. Sem um controlador de estados ativo, use `Play("VOAR")` ou `CrossFadeInFixedTime("ACENAR", .32f)` para escolher os clipes do Lume. Em caso de nomes repetidos, use o índice `#0` ou `#1`. Os clipes incorporados se repetem. Na transição, os relógios de origem e destino continuam avançando. A consulta de estado descreve o destino. O controlador de estados, quando ativado, tem prioridade nos comandos por nome e é responsável pelos parâmetros e condições descritos a seguir.

## Disparar uma animação com a barra de espaço

1. Em **Controlador de animação**, use **Criar Parado e Movimento**. Mantenha **Parado** como estado inicial.
2. Na seta de **Parado** para **Movimento**, substitua a condição de velocidade por **Variável**. Preencha o nome `pulso`, escolha a comparação de igualdade e informe o valor `1`.
3. Na seta de volta, substitua a condição de velocidade por **Ciclos** maior ou igual a `1`. Deixe **Tempo mínimo** e **Mistura** em zero nas duas setas. Aplique o grafo.
4. Crie `Pulso.cs` com o código abaixo e adicione-o ao mesmo objeto. Jogue a cena. A ação **Jump**, associada por padrão à barra de espaço, dispara um ciclo. **R** interrompe a ação e suaviza a volta a **Parado**.

```csharp
using Somnium;

public class Pulso : SomniumBehaviour
{
    Animator controle;

    void Start()
    {
        controle = GetComponent<Animator>();
        controle?.ResetTrigger("pulso");
    }

    void Update()
    {
        if (controle == null) return;
        if (Input.GetButtonDown("Jump"))
            controle.SetTrigger("pulso");

        if (Input.GetKeyDown(KeyCode.R))
        {
            controle.ResetTrigger("pulso");
            controle.CrossFadeInFixedTime("Parado", .15f);
        }
    }
}
```

Na prévia isolada do controlador, use os parâmetros de teste da janela para experimentar as condições. O exemplo C# roda durante a partida. Os valores definidos em `Update` participam da avaliação das transições no mesmo passo. Consulte o resultado em `LateUpdate`.

## Parâmetros locais

Use a fonte **Variável** nas condições da seta. O nome diferencia maiúsculas e minúsculas. A API remove espaços nas extremidades e aceita de 1 a 256 caracteres. Cada nome guarda um único valor numérico.

| Métodos | Uso |
| --- | --- |
| `SetFloat` e `GetFloat` | Números fracionários, como a intensidade de um movimento. |
| `SetInteger` e `GetInteger` | Contagens ou códigos. Ler um valor fracionário como inteiro descarta a parte fracionária. |
| `SetBool` e `GetBool` | Uma condição persistente. Verdadeiro vale 1 e falso vale 0. A leitura considera qualquer valor diferente de zero verdadeiro. |
| `SetTrigger` | Define 1 até o controlador escolher uma seta cuja condição consulte esse nome. A passagem pela seta consome o disparo e deixa o valor local em 0. |
| `ResetTrigger` | Cancela um disparo pendente e mantém o valor local em 0. |
| `ClearParameter` | Remove o valor local. As condições voltam a consultar a variável da partida. |

Uma seta que falhou em outra condição ou perdeu na prioridade preserva seus disparos pendentes, salvo os usados também pela seta escolhida. Repetir `SetTrigger` antes do consumo mantém um único disparo. Um valor permanente gravado com `SetBool`, `SetFloat` ou `SetInteger` substitui o gatilho e permanece após a transição.

Os métodos `Get` leem apenas o parâmetro local e devolvem zero ou falso quando ele está ausente. Para as condições de **Variável**, a engine procura primeiro esse valor local, inclusive zero. Na ausência dele, usa `Game.GetVariable` como nos projetos anteriores. As chamadas do Animator deixam intactas as variáveis da partida e dos outros objetos.

## Escolher um estado e fazer uma transição

A camada disponível é a **0**. O valor padrão `-1` também seleciona essa camada. A busca tenta primeiro o ID textual e depois um nome único, com correspondência exata. Em caso de nomes repetidos, use o ID. Um destino ausente ou ambíguo preserva a pose e o estado em andamento.

| Chamada | Comportamento |
| --- | --- |
| `a.Play()` | Reinicia o controlador na entrada ou reinicia o clipe individual quando ele é o responsável pela animação. |
| `a.HasState("Pulo")` | Confirma se a busca resolve um estado do controlador ativo. |
| `a.Play("Pulo", 0, .5f)` | Entra em **Pulo** imediatamente, na metade de um ciclo do destino. |
| `a.CrossFade("Pulo", .2f, 0, .5f)` | Mistura por 20% do ciclo da origem e começa na metade do ciclo do destino. Se a origem dura 2 segundos, a mistura dura 0,4 segundo. |
| `a.CrossFadeInFixedTime("Pulo", .2f, 0, .5f)` | Mistura durante 0,2 segundo. O destino começa no instante de 0,5 segundo. |
| `a.IsInTransition(0)` | Indica se há mistura em andamento. |

Nas duas formas de `CrossFade`, o quinto argumento opcional `normalizedTransitionTime` permite começar com a mistura já adiantada. O padrão é 0 e o limite superior é 1. Os tempos e valores de parâmetros devem ser finitos. Duração ou deslocamento negativo entra como zero.

A mistura parte da pose exibida e avança o clipe de entrada. Só os canais gravados no destino participam. Rotações seguem o arco curto. Um comando manual pode interromper uma mistura e usar a pose intermediária como nova origem. As setas automáticas aguardam o fim da mistura. Um comando por nome ou ID tem prioridade sobre as setas no passo em que foi chamado.

## Consultar o progresso

`a.GetCurrentAnimatorStateInfo(0)` devolve um retrato do estado atual. Durante a mistura, o retrato descreve o destino. Faça nova consulta para acompanhar o avanço.

- `isValid`, `name`, `id` e `IsName("Pulo")` identificam o estado. `IsName` também aceita o ID.
- `length` informa os segundos do ciclo completo. Com `pingPong`, o ciclo inclui a ida e a volta.
- `normalizedTime` mede ciclos. Em uma animação com `loop`, 2,25 representa duas repetições e um quarto da próxima. Sem repetição, o valor para em 1.

Quando a direção de cena suspende o controlador ou só existe um clipe avulso, `Play()` continua disponível. As chamadas por nome ficam inativas e a consulta devolve `isValid == false`. Os parâmetros e comandos não alteram o arquivo do projeto.

## Verificação

A suíte em `tests/animator-api.ts` usa o compilador de scripts da Somnium, incluindo o exemplo deste guia. Com a VM compilada, o comando abaixo cria um pacote de teste separado. O ensaio executa WebAssembly e também o núcleo x64 quando já disponível no Windows.

```powershell
node --input-type=module --eval "import { runGameplayTests } from './tests/gameplay-runtime.mjs'; await runGameplayTests('animator-api')"
```
