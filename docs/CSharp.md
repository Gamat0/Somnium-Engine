# Scripts em C#

Na Somnium, um arquivo `.cs` pode dar origem a várias instâncias de um componente. Se você anexar `Spin.cs` a dois cubos, cada um terá velocidade e sentido próprios. As alterações no código valem para os dois. Os valores do Inspetor pertencem a cada instância.

O editor compila o código C# com Roslyn. O jogo executa o resultado em .NET 10 com a biblioteca `Somnium.dll`. Use `using Somnium;` nos scripts. Os componentes Lua de projetos anteriores continuam disponíveis para compatibilidade.

Para ver um jogo completo, abra [Estação Boreal](Boreal.md) no Hub. Os relés de energia compartilham um script e cada um controla as luzes de um painel diferente.

Para detectar obstáculos, verificar o chão e encontrar alvos, consulte [raios, áreas e etiquetas](Consultas.md). O guia cobre `Physics.Raycast`, `Physics2D.Raycast`, `OverlapSphere`, `OverlapCircle`, `GameObject.FindWithTag` e `GameObject.FindGameObjectsWithTag`.

## Faça dois cubos girarem

1. Em uma cena 3D, crie um cubo e selecione-o na **Hierarquia**.
2. Use **Componente → Novo script C#** ou **Ctrl + Shift + N**. Dê ao script o nome `Spin`. O arquivo aparece em **Projeto → Scripts**.
3. Abra `Spin.cs` com dois cliques e substitua o conteúdo pelo exemplo. Clique em **Compilar**.
4. No **Inspetor**, confira os campos do componente. Duplique o cubo, afaste a cópia e mude a velocidade dela para 180.
5. Pressione **F5**. O segundo cubo fará uma volta em dois segundos. Pressione **E** para inverter o sentido dos dois.

```csharp
using Somnium;

public class Spin : SomniumBehaviour
{
    [Header("Rotação")]
    [Range(0, 360)]
    [Tooltip("Graus por segundo")]
    public float speed = 90f;

    [SerializeField] private Vector3 axis = Vector3.up;
    private float direction = 1f;

    void Start()
    {
        Debug.Log($"{name} começou a girar.");
    }

    void Update()
    {
        if (Input.GetButtonDown("use"))
            direction = -direction;

        transform.Rotate(axis.normalized * speed * direction * Time.deltaTime);
    }
}
```

Para usar o mesmo código em outro objeto, arraste `Spin.cs` de **Projeto → Scripts** para o objeto na Hierarquia ou para o Inspetor. Também é possível selecionar o objeto e escolher **Componente → Script C# existente**. Em 2D, use o eixo `(0, 0, 1)` para girar no plano da tela.

`Time.deltaTime` mede a duração de um passo em segundos. A 60 passos por segundo, `90f * Time.deltaTime` vale 1,5 grau por passo. O sufixo `f` identifica um número do tipo `float`.

## Organize o componente

Use uma classe concreta que herde de `SomniumBehaviour`, com o mesmo nome do arquivo e sem a extensão. Mantenha uma classe de componente por arquivo. Classes auxiliares podem compartilhar o projeto. O editor compila os arquivos juntos, então erros em um arquivo podem impedir a execução dos outros.

Para importar código, use **Arquivo → Importar arquivos** ou arraste um `.cs` do Explorador de Arquivos. O projeto guarda uma cópia do texto. Consulte o **Console** após compilar. Comece pelo primeiro erro e confira o arquivo, a linha e a coluna informados.

Na aba **C#**, use **Ctrl + Espaço** para ver sugestões, **Ctrl + F** para buscar no arquivo e **Ctrl + Enter** para compilar. Se houver um erro, o Console oferece **Abrir na linha** para voltar ao ponto indicado. Para editar os scripts no Visual Studio ou VS Code com IntelliSense, siga o [guia de edição em uma IDE](IDE.md).

| Declaração | O que aparece no Inspetor |
| --- | --- |
| `public int points = 1;` | Número inteiro |
| `public float speed = 4.5f;` ou `public double delay = 0.5;` | Número decimal |
| `public bool repeat = true;` | Opção ligada ou desligada |
| `public string message = "Olá";` | Texto |
| `public Vector2 size = new Vector2(2, 3);` | Coordenadas X e Y |
| `public Vector3 offset = Vector3.up;` | Coordenadas X, Y e Z |
| `public Color tint = Color.cyan;` | Cor. Em código, os canais RGBA vão de 0 a 1 |
| `public GameObject target;` | Referência a um objeto da cena |

`[SerializeField]` inclui um campo privado. `[HideInInspector]` oculta um campo público. `[Range(0, 10)]` limita valores numéricos definidos no Inspetor. `[Header("Movimento")]` agrupa visualmente os campos e `[Tooltip("Em metros")]` acrescenta uma dica. Propriedades, constantes e campos `static` ou `readonly` ficam fora do Inspetor.

Use inicializadores simples para os padrões exibidos no editor. Faça buscas por objetos e componentes em `Awake` ou `Start`. Durante a construção da classe, `gameObject` ainda não está associado à cena.

## Quando cada método roda

Declare somente os métodos necessários. São métodos de instância públicos ou privados que retornam `void`. `Start` também pode retornar `IEnumerator` para [executar uma corrotina](CSharp-Runtime.md). A grafia importa. Use `Update` com U maiúsculo, sem `override`, `static` ou `async`.

| Método | Momento |
| --- | --- |
| `Awake()` | Uma vez, quando o objeto participa da cena pela primeira vez. Os campos e as referências já foram associados, mesmo se a caixa do script estiver desligada |
| `OnEnable()` | Ao ativar o componente em um objeto ativo |
| `Start()` | Uma vez, antes do primeiro passo ou evento ativo da instância |
| `FixedUpdate()` | Antes de `Update`. Um bom lugar para ajustar a velocidade física |
| `Update()` | A cada passo. Use para entrada e lógica do jogo |
| `LateUpdate()` | No fim do passo, após a simulação física |
| `OnDisable()` | Quando o componente deixa de estar ativo |
| `OnDestroy()` | Ao remover o objeto ou sair da cena, depois de desativá-lo |

Na Somnium, a simulação avança em passos fixos de 1/60 s. Cada passo chama os métodos de todos os componentes ativos por fase. Uma imagem pode reunir vários passos. `Time.frameCount` conta passos e `Time.time` mede os segundos simulados desde o início da cena. `Time.timeAsDouble` oferece precisão adicional.

`enabled = false` desliga apenas o componente. `gameObject.SetActive(false)` desativa o objeto e seus filhos. Ao reativar, os valores continuam onde estavam e `Start` não se repete. `Destroy(gameObject)` agenda a remoção do objeto e de seus filhos. Uma referência antiga pode permanecer em um campo. Verifique `target != null && target.exists` antes de usá-la.

## Contatos, clique e interação

| Método | Quando usar |
| --- | --- |
| `OnCollisionEnter(Collision hit)` e `OnCollisionExit(Collision hit)` | Início e fim do contato sólido. O outro objeto é `hit.gameObject` |
| `OnTriggerEnter(Collider other)` e `OnTriggerExit(Collider other)` | Entrada e saída quando um dos colisores é sensor. Verifique `other.CompareTag("Player")` ou `other.gameObject == Game.player` |
| `OnTriggerStay(Collider other)` e `OnCollisionStay(Collision hit)` | Permanência no contato nos passos seguintes à entrada |
| `OnTriggerEnter2D(Collider2D other)` e `OnCollisionEnter2D(Collision2D hit)` | Eventos específicos para cenas 2D. Também há as fases `Stay` e `Exit` |
| `OnClick()` | O jogador clicou na malha ou no botão |
| `OnInteract(GameObject player)` | A ação de interação escolheu este objeto |

Todos esses métodos podem ser escritos sem argumentos. Os contatos e a interação também aceitam um único parâmetro `GameObject`. Escolha uma assinatura por evento. A separação física gera um evento de saída enquanto os dois objetos existem. Faça a limpeza essencial em `OnDisable` ou `OnDestroy`.

## Exemplo de coleta

Crie um objeto com **Controle do jogador** e **Física e colisão**. Em outro objeto visível, adicione **Física e colisão**, marque **Sensor** e anexe `Coin.cs`. Faça três cópias no total e distribua as moedas pelo caminho. Para ouvir um som, adicione **Áudio** a um objeto separado chamado **Coleta**. Assim o áudio pode terminar depois que a moeda desaparecer.

```csharp
using Somnium;

public class Coin : SomniumBehaviour
{
    [Range(1, 10)] public int points = 1;
    public Color tint = new Color(1f, 0.75f, 0.1f);
    private bool collected;

    void Awake()
    {
        if (TryGetComponent<Renderer>(out var visual))
            visual.color = tint;
    }

    void OnTriggerEnter(Collider other)
    {
        if (collected || other.gameObject != Game.player) return;
        collected = true;

        float total = Game.AddScore(points);
        Game.PlaySound("Coleta");
        Game.Show($"Pontos {total}", 1.5f);
        Destroy(gameObject);

        if (total >= 3)
            Game.Win("Coleção completa!");
    }
}
```

O campo `collected` pertence a uma moeda. Ele impede a pontuação duplicada no intervalo entre o primeiro toque e a remoção do objeto.

## Exemplo de comunicação entre componentes

Crie um objeto **Porta** com `Door.cs`. O método público `Open` define o destino. O método `Update` move a porta até lá, independentemente da posição inicial.

```csharp
using Somnium;

public class Door : SomniumBehaviour
{
    public Vector3 displacement = new Vector3(0, 3, 0);
    public float speed = 3f;
    private Vector3 closed;
    private bool opening;

    void Awake()
    {
        closed = transform.position;
    }

    public void Open()
    {
        opening = true;
    }

    void Update()
    {
        if (!opening) return;
        transform.position = Vector3.MoveTowards(
            transform.position, closed + displacement, speed * Time.deltaTime);
    }
}
```

Em um objeto de interface do tipo **Botão**, anexe `Switch.cs` e selecione a porta no campo `target`. Compile os dois arquivos. Agora o clique chama um método da instância escolhida.

```csharp
using Somnium;

public class Switch : SomniumBehaviour
{
    public GameObject target;

    void OnClick()
    {
        if (target != null && target.exists && target.TryGetComponent<Door>(out var door))
            door.Open();
        else
            Debug.LogWarning("Escolha um objeto com Door no campo target.");
    }
}
```

Para usar o botão como alavanca no cenário, troque `OnClick()` por `OnInteract()` e anexe o script a um objeto visível ao alcance do jogador.

## Busque objetos e componentes

- `GameObject.Find("Porta")` procura por nome ou ID. Se o nome se repetir, a primeira ocorrência será escolhida. Prefira uma referência de Inspetor quando houver vários alvos parecidos.
- `gameObject` é o objeto atual. `name` e `tag` permitem consultar e alterar o nome e a etiqueta. `activeSelf` informa o estado local e `activeInHierarchy` também considera os pais.
- `GetComponent<Door>()` devolve a primeira instância no objeto ou `null`. `GetComponents<Door>()` devolve todas. `TryGetComponent<Door>(out var door)` combina a busca com o teste de existência.
- `GetComponentInParent<Door>()` e `GetComponentInChildren<Renderer>()` começam pelo próprio objeto. As variantes `GetComponentsInParent` e `GetComponentsInChildren` devolvem um conjunto. O argumento opcional `true` inclui objetos inativos na busca dos componentes nativos. Scripts de objetos fora da cena ativa não são expostos.
- `transform.parent` acessa o pai. `transform.childCount` conta filhos diretos. `transform.GetChild(0)` acessa o primeiro e `transform.Find("Corpo/Mão")` procura um caminho relativo.

Guarde referências usadas com frequência em campos privados. Use `Awake` para localizar componentes que já fazem parte da cena. Use `Start` quando precisar que todos tenham passado pelo primeiro `Awake`.

## Movimento, física e aparência

| Expressão | Efeito |
| --- | --- |
| `transform.position = new Vector3(1, 2, 0);` | Define a posição |
| `transform.Translate(Vector3.right * Time.deltaTime);` | Soma um deslocamento nos eixos da cena ou do pai |
| `transform.Translate(Vector3.forward, Space.Self);` | Move uma unidade na direção do objeto |
| `transform.Rotate(0, 90, 0);` | Soma 90 graus ao eixo Y |
| `transform.rotation` ou `transform.eulerAngles` | Vetor de ângulos de Euler em graus, ordem YXZ |
| `transform.localRotation` ou `transform.worldRotation` | Orientação por `Quaternion` no referencial do pai ou do mundo |
| `transform.worldPosition` | Posição no mundo, incluindo o efeito da escala e da rotação dos ancestrais |
| `transform.LookAt(target.transform)` | Aponta a frente do objeto para o alvo |
| `transform.localScale = Vector3.one * 2;` | Dobra o tamanho em relação à escala unitária |
| `Vector3.Distance(a, b)` | Distância entre posições |
| `Mathf.Lerp(a, b, t)` | Interpolação com `t` limitado ao intervalo de 0 a 1 |
| `Mathf.Sin(Time.time)` | Oscilação. As funções trigonométricas usam radianos |

X cresce para a direita e Y para cima. A frente da câmera sem rotação é `Vector3.forward`, ou `(0, 0, -1)`. No plano 2D use XY. Com um pai, posição, rotação e escala são locais. Mantenha corpos físicos na raiz da cena.

Veja [rotações, hierarquias e corrotinas](CSharp-Runtime.md) para mirar em um alvo e programar uma sequência que pode ser interrompida.

`Vector2`, `Vector3` e `Color` são estruturas. Para editar um canal ou eixo de uma propriedade, copie o valor, altere a cópia e atribua-a de volta. Por exemplo, use `var p = transform.position;`, `p.y = 4;` e `transform.position = p;`.

| Componente em C# | Propriedades e ações |
| --- | --- |
| `Rigidbody` e `Rigidbody2D` | `linearVelocity`, `position`, `mass`, `linearDamping`, `constraints`, `MovePosition` e `AddForce` |
| `BoxCollider`, `BoxCollider2D`, `SphereCollider` e `CircleCollider2D` | `bounds`, `ClosestPoint`, tamanho ou raio |
| `Collider` | `isTrigger` e `attachedRigidbody`. Física e colisão oferece os dois componentes |
| `Renderer` | `color` e `opacity` alteram a aparência. Exemplo de cor em hexadecimal, `Color.FromHex("#42baf5")` |
| `SpriteRenderer` e `MeshRenderer` | `material.color` atua na instância. Sprites também têm `flipX` e `flipY` |
| `Light` | `intensity` controla a potência |
| `AudioSource` | `Play()` e `Stop()` |
| `Animator` | `Play()`, `SetTrigger`, `CrossFade`, `GetCurrentAnimatorStateInfo` e [parâmetros locais](Animator-CSharp-Windows.md) |
| `UIElement` | `text` lê ou substitui o texto |
| `Camera` | `IsAimingAt(target, 3)` consulta a mira da câmera principal |

Para manter os projetos anteriores, `Rigidbody.AddImpulse(Vector3)` soma uma variação direta de velocidade e `Rigidbody.AddForce(Vector3)` soma a aceleração multiplicada por `Time.fixedDeltaTime`. Use `ForceMode.Force` ou `ForceMode.Impulse` para aplicar a massa. O corpo 2D já usa a massa em `AddForce(Vector2)`. Veja [corpos, contatos e sprites](Corpos-CSharp-Windows.md).

Experimente também [preferências locais com PlayerPrefs](PlayerPrefs-Windows.md), [números aleatórios e cores](Aleatoriedade-Windows.md) e [clipes de modelos no Hangar do Lume](FBX-Windows.md).

## Entrada e mira

| Chamada | Resultado |
| --- | --- |
| `Input.GetAxis("Horizontal")` e `Input.GetAxis("Vertical")` | Nos eixos padrão, vão de −1 a 1, com direita e cima positivas e transição gradual para teclas. Também aceitam `"x"` e `"y"` |
| `Input.GetAxisRaw("Horizontal")` | Responde imediatamente ao pressionar ou soltar a tecla. O analógico mantém os valores intermediários |
| `Input.GetButton("jump")` | Verdadeiro enquanto a ação estiver pressionada |
| `Input.GetButtonDown("use")` | Verdadeiro no passo em que a ação começou |
| `Input.GetButtonUp("Esquiva")` | Verdadeiro ao soltar a última alternativa da ação adicional |
| `Input.GetKey(KeyCode.W)` ou `Input.GetKey("KeyW")` | Consulta uma tecla física |
| `Input.GetKeyDown(KeyCode.Space)` | Detecta o toque na barra de espaço |
| `Input.GetKeyUp(KeyCode.Q)` | Detecta quando Q é solto |
| `Input.GetMouseButtonDown(0)` | Detecta o clique principal |
| `Input.GetMouseButtonUp(2)` | Detecta quando o botão direito é solto |
| `Input.mousePosition` | Posição normalizada do ponteiro, com centro em `(0, 0)` |
| `Game.IsAimingAt("Porta", 3)` | Testa o primeiro colisor na mira da câmera 3D pelo nome, ID ou tag, até o alcance informado |

Configure as ações `left`, `right`, `up`, `down`, `jump`, `use` e `fire` no projeto. Em **Configurar projeto → Entradas**, crie [ações adicionais](Acoes-de-entrada.md) com nomes próprios. Mais de um componente pode observar a mesma ação no mesmo passo.

## Partida, interface e cenas

Para carregar partes do mapa sem interromper a partida, use [SceneManager e cenas aditivas](Cenas-aditivas-Windows.md). O exemplo Bosque das Lanternas inclui o componente `Lanternas.cs`.

| Chamada | Efeito |
| --- | --- |
| `Game.player` | Primeiro objeto ativo com controle do jogador |
| `Game.score` e `Game.AddScore(5)` | Lê ou soma pontos. A soma devolve o novo total |
| `Game.health` e `Game.Damage(1)` | Lê ou reduz a vida da partida |
| `Game.Show("Olá", 2)` | Exibe uma mensagem por dois segundos |
| `Game.SetText("Painel", "Pontos {score}")` | Atualiza o texto da interface |
| `Game.PlaySound("Sino")` e `Game.StopSound("Sino")` | Toca ou para o áudio do objeto |
| `Game.PlayAnimation("Porta")` | Inicia a animação do objeto |
| `Game.Spawn("Caixa", transform.position)` | Instancia um prefab e devolve a raiz ou `null` se a criação falhar |
| `Game.SetVariable("chave", 1)` e `Game.GetVariable("chave")` | Grava ou consulta um número da partida |
| `Game.Save("recorde", Game.score)` e `Game.Restore("recorde")` | Tenta guardar um número no perfil local ou recuperá-lo |
| `Game.LoadScene("Fase 2")` | Agenda a troca pela cena com esse nome ou ID |
| `Game.Restart()` | Reinicia a partida e limpa as variáveis da sessão |
| `Game.Win("Vitória!")` e `Game.Lose("Tente novamente")` | Encerram a partida |
| `Debug.Log(name)`, `Debug.LogWarning("Aviso")`, `Debug.LogError("Erro")` | Enviam mensagens ao Console |

Variáveis da partida atravessam as cenas. `Game.Save` devolve um booleano indicando se foi possível gravar. O perfil do editor é separado do jogo exportado. `Game.Restore` devolve zero na ausência da chave. Use esse armazenamento para preferências e progresso local.

## Se o script não rodar

1. Abra **Console** e compile novamente. Confira o primeiro erro, inclusive em arquivos que não estão anexados ao objeto selecionado.
2. Verifique se a classe herda de `SomniumBehaviour` e se o componente está anexado e habilitado. Confirme também o estado dos objetos pais.
3. Acrescente `Debug.Log(name);` dentro de `Start`. Se a mensagem aparecer e o contato não acontecer, confira colisores, camadas, máscaras e a opção **Sensor**.
4. Uma exceção de execução desativa a instância que falhou. O Console identifica a classe e o método. Corrija a causa e inicie outra partida.
5. Se vários componentes controlarem a mesma posição ou velocidade, teste um por vez. Uma animação ou o controle do jogador pode escrever outro valor no mesmo passo.
