# Colisões, materiais e consultas de física

Para observar o resultado de uma colisão, veja [Contatos e gravidade](Contatos-e-Gravidade.md). Para controlar o próximo passo, consulte [Forças acumuladas](Forcas-Acumuladas.md) e [Sincronização de poses](Sincronizacao-Fisica.md).

Na Somnium, um projétil a 1.200 unidades por segundo percorre 20 unidades no passo de 1/60 s. Mesmo dividido em 12 subpassos, o movimento pode saltar uma parede fina. A detecção contínua (CCD) calcula o instante de contato ao longo de cada trecho e usa o tempo restante para continuar o movimento após o impacto.

## Laboratório de impactos

Abra **Tutoriais → Laboratório de impactos** no Windows ou execute `Somnium.exe --impactos`. Pressione F5 e depois Espaço. A cápsula coral atravessa o sensor e a parede sem detectá-los e para no coletor. A azul acusa o sensor e para na parede. A verde volta até o batente. As três partiram de X igual a −5,8 com velocidade 1.200. A parede mede 0,08. Os contatos se distinguem pela cor da parede e do sensor e ficam registrados no Console.

R recarrega a cena. Volte à edição com Esc e altere a velocidade ou ative a detecção contínua na cápsula coral. Abra Impacto.cs para estudar os métodos `OnTriggerEnter` e `OnCollisionEnter` no mesmo componente.

### Prever a parada e ignorar uma parede

1. Pressione **R**. O traço claro na pista central marca onde o centro da cápsula azul deve parar. Com a barreira ativa, a previsão é X = −0,27.
2. Antes de disparar, pressione **I**. A parede da pista azul escurece e a previsão passa para X = 3,77, junto ao coletor. Um segundo toque reativa a parede.
3. Deixe a parede escura e pressione **Espaço**. O sensor fica verde, a cápsula atravessa a parede e para na marca. As outras pistas mantêm seu comportamento.
4. Confira a previsão e os contatos no Console. **R** restaura o experimento.

O script aplica `Physics.IgnoreCollision` apenas ao par cápsula e parede. `Rigidbody.SweepTest` usa a forma do corpo e respeita esse filtro. O argumento `QueryTriggerInteraction.Ignore` tira o sensor da previsão. O sensor continua recebendo o evento de passagem.

## Experimento de um passo

1. Crie uma cena 2D ou 3D com gravidade zero. Use objetos na raiz, com escala unitária e centros locais em zero.
2. Selecione **Colisor → Física e navegação → Corpo**. Crie os objetos da tabela. Em 3D, use Z igual a zero e profundidade igual à largura. Mantenha as camadas e máscaras iniciais.

| Objeto | Movimento | Centro X | Tamanho X × Y | Velocidade X | Opções |
| --- | --- | ---: | --- | ---: | --- |
| Projétil | Dinâmico | −5,1 | 0,02 × 0,02 | 1200 | Restituição zero |
| Portal | Estático | −2 | 0,02 × 1 | 0 | Gatilho |
| Parede | Estático | 0 | 0,02 × 1 | 0 | Restituição zero |
| Saída | Estático | 2 | 0,02 × 1 | 0 | Gatilho |

3. Com **Colisão contínua** desligada, avance um passo. O projétil chega a X ≈ 14,9 e atravessa a parede.
4. Pare a prévia, marque **Colisão contínua (CCD)** no projétil e avance um passo. O centro deve parar em X ≈ −0,02. O portal registra passagem e a parede registra contato. A saída fica fora da trajetória percorrida.
5. Pare a prévia e experimente restituição 1 na parede. O projétil rebate e aproveita o restante do passo. Clique em **Aplicar** para conservar as configurações no projeto.

O controle também fica no Inspetor do colisor e na edição de prefabs. O padrão é desligado, inclusive em projetos antigos. Basta ativar em um dos dois corpos. Para muitos projéteis contra poucos obstáculos, escolha os corpos que precisam da proteção. A varredura tem custo adicional.

### Antecipar contatos em 3D

Na janela **Física e navegação**, marque **Colisão contínua (CCD)** e **Antecipar contatos (especulativa)**. Na Web, escolha **Contínua especulativa**. Em C#, atribua `CollisionDetectionMode.ContinuousSpeculative` a `Rigidbody.collisionDetectionMode`. Use `Continuous` para voltar à varredura geométrica.

Entre volumes sólidos, o modo especulativo estima a aproximação pela velocidade do ponto mais próximo, incluindo o giro. Ele pode reagir antes do toque ou deixar passar um movimento curvo. A varredura geométrica tem prioridade quando o outro corpo a exige. Gatilhos e terreno continuam usando o teste da trajetória.

Com o CCD desligado, uma caixa dinâmica 3D tem a opção **Apoio sequencial da caixa**. Ela aplica impulsos por ponto e separa a correção de penetração da velocidade para o passo seguinte. O caso coberto é o contato com uma caixa parada, sem atrito, quique, juntas nem travas de posição. Os demais contatos mantêm o método da Somnium. [Consulte o guia de impactos](Contatos-e-Gravidade.md#giro-gerado-por-impactos).

## API C#

Um exemplo para um objeto 3D com corpo dinâmico e colisor.

```csharp
using Somnium;

public class Disparo : SomniumBehaviour
{
    void Start()
    {
        var corpo = GetComponent<Rigidbody>();
        corpo.useGravity = false;
        corpo.collisionDetectionMode = CollisionDetectionMode.Continuous;
        corpo.linearVelocity = Vector3.right * 1200;

        var superficie = GetComponent<Collider>();
        superficie.bounciness = 0.6f;
        superficie.bounceCombine = PhysicsMaterialCombine.Maximum;
        superficie.friction = 0.15f;
        superficie.frictionCombine = PhysicsMaterialCombine.Average;
    }
}
```

Em uma cena 2D, use este trecho dentro de `Start()`. Os campos de material também estão disponíveis em `Collider2D`.

```csharp
var corpo = GetComponent<Rigidbody2D>();
corpo.gravityScale = 0;
corpo.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
corpo.linearVelocity = Vector2.right * 1200;
```

Para voltar à detecção por amostragem, use `Discrete` no enum da dimensão correspondente. Cada par produz um único contato por passo de simulação. Nas cenas nativas, se o projétil atravessar o sensor inteiro em um passo com detecção contínua, o script recebe `OnTriggerEnter` nesse passo e `OnTriggerExit` no próximo passo em que o par estiver ausente. Em 2D, os nomes terminam em `2D`.

Nas cenas 3D importadas, os sensores entre primitivas usam as posições do começo do passo. Quando a sobreposição começa, o script recebe `OnTriggerEnter` e, se habilitado, `OnTriggerStay` no mesmo passo. Um corpo pode atravessar uma área fina entre duas amostras. Para detectar essa passagem em alta velocidade, use uma varredura ou aumente a espessura da área. O Player exportado conserva essa regra.

## Criar um personagem com cápsula

Selecione uma raiz na hierarquia. Em **Adicionar componente**, procure `CapsuleCollider` ou `CapsuleCollider2D`. Depois acrescente o `Rigidbody` da mesma dimensão, se quiser que a gravidade mova o objeto. Para aproveitar um colisor existente, mude **Forma** para **Cápsula**. Cada raiz admite um único volume físico.

Em **Física e navegação → Corpo**, selecione Y e defina dimensões de 1 × 2 × 1 para um personagem de pé. Em 2D bastam X e Y. A alça do eixo Y altera a altura e a alça transversal ajusta o diâmetro. Para deitar o personagem, escolha X e use 2 × 1 × 1. A cena 3D também oferece o eixo Z.

- A dimensão no eixo inclui as duas pontas. O diâmetro vem do menor tamanho transversal após aplicar a escala. Quando a altura for menor que o diâmetro, a cápsula física se reduz a uma esfera ou círculo.
- O arquivo guarda `shape: "capsule"` e o campo opcional `capsuleAxis`, com valores `x`, `y` ou `z`. O padrão é Y. Ao abrir em 2D, o eixo Z usa Y.
- A cápsula aceita detecção contínua e gatilhos. A mira, `Raycast`, `Linecast`, `ClosestPoint` e as consultas de sobreposição de círculo ou esfera consideram as extremidades curvas. A propriedade `bounds` devolve a caixa envolvente.
- A importação de cenas e prefabs Unity em texto lê ambas as formas e a opção de detecção contínua. Uma cápsula inclinada em relação aos eixos principais recebe um volume envolvente no eixo mais próximo, com aviso de conversão. Revise o resultado no painel de física.

Dentro de `Start()`, estes exemplos criam volumes em objetos separados.

```csharp
var ator = new GameObject("Guarda");
var corpo = ator.AddComponent<CapsuleCollider>();
corpo.direction = 1; // X = 0, Y = 1, Z = 2
corpo.radius = 0.4f;
corpo.height = 1.8f;
corpo.center = Vector3.up * 0.9f;
ator.AddComponent<Rigidbody>().collisionDetectionMode = CollisionDetectionMode.Continuous;
```

Para uma cena 2D, este sensor horizontal mede quatro unidades de largura.

```csharp
var zona = new GameObject("Chegada");
var gatilho = zona.AddComponent<CapsuleCollider2D>();
gatilho.direction = CapsuleDirection2D.Horizontal;
gatilho.size = new Vector2(4, 1);
gatilho.isTrigger = true;
```

## Antecipar um contato por script

Use uma varredura para conferir quanto espaço existe antes de comandar o movimento. A consulta testa os colisores ativos nas posições atuais, sem mover os corpos, gerar eventos ou prever a velocidade dos obstáculos. Funciona com a opção de colisão contínua ligada ou desligada.

Em 3D, este exemplo procura uma passagem de raio 0,4 ao longo de cinco unidades no eixo X. A máscara 4 limita a busca aos objetos com o terceiro bit de camada ativo. O último argumento exclui gatilhos.

```csharp
var origem = transform.position;
if (Physics.SphereCast(origem, 0.4f, Vector3.right, out var contato, 5f, 4, false))
{
    float livre = Mathf.Max(0, contato.distance - 0.02f);
    transform.position = origem + Vector3.right * livre;
}
```

Em 2D, use `Physics2D.CircleCast`. A distância é o deslocamento do centro até o primeiro contato. O campo `point` fica sobre a superfície atingida e `normal` aponta para fora dela. Em `RaycastHit2D`, o campo `centroid` informa onde o centro do disco chega. Por exemplo, ao lançar um disco de raio 0,5 a partir de X = 0 contra uma parede cuja face está em X = 4, a distância é 3,5, o centro chega a X = 3,5 e o contato está em X = 4.

```csharp
var inicio = (Vector2)transform.position;
var contato = Physics2D.CircleCast(inicio, 0.5f, Vector2.right, 5f, 4, false);
if (contato)
    GetComponent<Rigidbody2D>().MovePosition(contato.centroid);
```

Para receber todos os impactos, use `Physics.SphereCastAll`, `Physics2D.CircleCastAll`, `Physics.RaycastAll` ou `Physics2D.RaycastAll`. As listas vêm em distância crescente. Empates seguem a ordem da cena. Se a trajetória cruzar várias linhas do mesmo mapa sólido, a lista inclui apenas o acerto mais próximo daquele mapa.

### Conferir espaço para uma cápsula

Em 3D, os dois pontos indicam os centros das pontas. O segmento pode ser inclinado. Pontos iguais fazem uma busca esférica. `CheckCapsule` encerra a procura no primeiro contato e `OverlapCapsule` retorna todos os colisores que tocam o volume.

```csharp
var baseDoCorpo = transform.position + Vector3.up * 0.4f;
var topo = baseDoCorpo + Vector3.up;
bool ocupado = Physics.CheckCapsule(baseDoCorpo, topo, 0.4f, 4, false);
var proximos = Physics.OverlapCapsule(baseDoCorpo, topo, 0.6f, 4, false);
```

Em 2D, passe o centro, as dimensões totais, a direção e o ângulo em graus no plano XY. O exemplo inspeciona uma faixa de 4 × 1 inclinada a 30°. `OverlapCapsule` devolve o primeiro colisor aceito na ordem da cena ou `null`. `OverlapCapsuleAll` devolve o conjunto.

```csharp
var centro = (Vector2)transform.position;
var tamanho = new Vector2(4, 1);
var alvos = Physics2D.OverlapCapsuleAll(centro, tamanho, CapsuleDirection2D.Horizontal, 30f);
```

### Convenções das buscas nativas com `using Somnium`

- A direção da varredura é normalizada. Direção nula, alcance negativo, raio negativo ou máscara vazia produzem uma busca sem acertos. Uma sonda de raio zero usa a mesma regra do `Raycast`.
- Com raio positivo, uma sonda que já penetra um colisor no início da trajetória ignora esse colisor e continua procurando. Um contato exatamente na superfície pode ter distância zero. Para detectar penetração inicial, use as consultas de sobreposição.
- As buscas por sobreposição incluem tangências e o próprio corpo, caso esteja nas camadas consultadas. Escolha a máscara com cuidado ao verificar o espaço para um personagem.
- A rotação da consulta de cápsula é independente da forma armazenada no objeto. O eixo da cápsula é local ao objeto.

### Consultas nos scripts convertidos de Unity

Uma fonte com `using UnityEngine` passa pela adaptação semântica do compilador. `Physics2D.OverlapCircle` retorna um colisor de menor Z ou `null`. Para obter a coleção, use `OverlapCircleAll`.

Em `CircleCast` e `CircleCastAll`, os scripts adaptados de `UnityEngine` usam uma margem de contato. O núcleo avança o centro do disco até se aproximar da superfície, em até 20 iterações. A soma dos raios inclui 0,01 para a pele de caixas. A separação procurada é a soma menos 0,015, com mínimo de 0,005 e tolerância de 0,00125. O ponto fica entre as superfícies e o centro segue a trajetória. Uma sobreposição inicial pode produzir um acerto a distância zero. Um raio de sonda igual a zero devolve uma lista vazia. Para uma linha sem espessura, use `Raycast`.

Por exemplo, de X = 0 até um círculo de raio 0,5 centrado em X = 3, uma sonda de raio 0,25 percorre 2,265 no script convertido e 2,25 no script nativo. Confira os dois contratos ao migrar código de movimento. Veja o [guia de compatibilidade](API-Unity-Windows.md) para conhecer os limites da adaptação.

## Verificar o caminho de um objeto

| Tarefa | 3D | 2D |
| --- | --- | --- |
| Conferir espaço com uma caixa orientada | `Physics.CheckBox`, `OverlapBox` | `Physics2D.OverlapBox`, `OverlapBoxAll` |
| Selecionar entre dois cantos opostos | `OverlapBox` com centro e semieixos | `OverlapArea`, `OverlapAreaAll` |
| Prever o uso de uma passagem | `BoxCast`, `CapsuleCast` | `BoxCast`, `CapsuleCast` |
| Obter todos os impactos na ordem do percurso | `BoxCastAll`, `CapsuleCastAll` | `BoxCastAll`, `CapsuleCastAll` |
| Testar um corpo ou colisor específico | `Rigidbody.SweepTest`, `SweepTestAll`, `Collider.Raycast` | `Collider2D.OverlapPoint`, `Rigidbody2D.OverlapPoint` |

Em 3D, a caixa recebe **metade** da largura, altura e profundidade. A orientação é um `Quaternion`. Na cápsula, indique o centro de cada extremidade e um raio positivo. A varredura considera todo o segmento entre as pontas, mesmo quando ele está inclinado. Estes trechos podem ficar dentro de `Start()` com `using Somnium;` ou `using UnityEngine;`.

```csharp
var origem = transform.position;
var frente = transform.forward;
var meiaCaixa = new Vector3(.4f, .9f, .3f);
if (Physics.BoxCast(origem, meiaCaixa, frente, out var acerto,
    transform.rotation, 5f, 4, QueryTriggerInteraction.Ignore))
    Debug.Log(acerto.collider.name + " a " + acerto.distance);

var baseDaCapsula = origem + Vector3.up * .4f;
var topoDaCapsula = baseDaCapsula + Vector3.up;
bool passagemLivre = !Physics.CheckCapsule(baseDaCapsula, topoDaCapsula, .4f, 4)
    && !Physics.CapsuleCast(baseDaCapsula, topoDaCapsula, .4f, frente, 5f, 4);
```

Escolha uma máscara que exclua o próprio personagem. O teste inicial com `CheckCapsule` detecta um obstáculo que já ocupa a origem. `BoxCast` e `CapsuleCast` em 3D ignoram penetração inicial. Suas versões `All` registram a penetração com distância zero, ponto zero e normal oposta ao movimento. Para consultar só um objeto, use `colisor.Raycast(raio, out var acerto, alcance)`. Outros objetos no caminho não participam.

Em scripts convertidos, `Physics.Linecast` em 3D ignora o colisor que contém o início do segmento. Nas varreduras 3D de caixa e cápsula, a consulta simples procura o primeiro impacto adiante. As variantes `All` e `NonAlloc` conservam contatos iniciais com distância e ponto iguais a zero e normal oposta à direção. Em `NonAlloc`, leia apenas o número de entradas devolvido pela chamada. Os demais elementos do array podem conter valores de uma consulta anterior.

Em 2D, passe o **tamanho completo** e o ângulo em graus. `centroid` indica a posição do centro da sonda no contato. Os limites `minDepth` e `maxDepth` filtram Z e incluem as bordas. As sobreposições de caixa e área selecionam o menor Z. As variantes `All` de área ordenam por Z, as de varredura por distância. Empates conservam a ordem da cena. Um mapa sólido aparece uma vez mesmo se várias linhas forem atingidas.

```csharp
var centro = (Vector2)transform.position;
var tamanho = new Vector2(.8f, 1.8f);
var solo = Physics2D.CapsuleCast(centro, tamanho, CapsuleDirection2D.Vertical,
    0, Vector2.down, .25f, 4, minDepth: -1, maxDepth: 1);
if (solo) Debug.Log("Centro no pouso " + solo.centroid);
var area = Physics2D.OverlapAreaAll(centro - Vector2.one, centro + Vector2.one, 4);
```

As varreduras usam a posição atual dos alvos. A consulta pode girar livremente. Os volumes de destino usam a orientação sincronizada. A consulta não modifica a posição, não aplica impulsos e não simula as velocidades futuras dos obstáculos.

### Medir distância e corrigir interpenetração

`Physics2D.Distance(a, b)` e `a.Distance(b)` devolvem um `ColliderDistance2D`. Use `isValid` antes de ler os pontos. A distância é positiva quando há espaço, zero no toque e negativa quando os corpos se sobrepõem. Para dois círculos de raio 1 em X = 0 e X = 1,5, o resultado é −0,5. A normal aponta de `pointB` para `pointA`. Para separar A no caso de sobreposição, some `normal * distance` à posição de A.

```csharp
var a = GetComponent<Collider2D>();
var b = GameObject.Find("Parede").GetComponent<Collider2D>();
var medida = Physics2D.Distance(a, b);
if (medida.isValid && medida.isOverlapped)
    transform.position += (Vector3)(medida.normal * medida.distance);
```

Em 3D, `Physics.ComputePenetration` devolve a direção e a distância positiva para afastar o primeiro colisor. Para experimentar outra pose sem mover os objetos, passe posições e rotações candidatas. Use `Quaternion.identity` se quiser consultar as formas alinhadas usadas pelo solver.

```csharp
var a = GetComponent<Collider>();
var b = GameObject.Find("Parede").GetComponent<Collider>();
if (Physics.ComputePenetration(a, transform.position, Quaternion.identity,
    b, b.transform.position, Quaternion.identity, out var direcao, out float distancia))
    transform.position += direcao * distancia;
```

`Physics.ClosestPoint` aceita uma pose 3D explícita. `Physics2D.ClosestPoint` aceita um colisor ou um corpo 2D. As consultas de distância e separação cobrem caixas, esferas, círculos e cápsulas. Um mapa sólido admite seleção por ponto, mas a medição de distância entre mapas e primitivas devolve `isValid = false`. Para compatibilidade com a Unity, use dois objetos com `Rigidbody2D` na sobrecarga de `Distance` com posições e ângulos explícitos.

## Filtrar colisões durante o jogo

Em ambas as dimensões, `IgnoreCollision(a, b)` ignora somente um par ativo. Passe `false` no terceiro argumento para restaurá-lo. `GetIgnoreCollision(a, b)` consulta a regra explícita do par. Desativar ou destruir um participante remove a regra. A matriz de camadas é independente por dimensão e reinicia junto com o mundo.

```csharp
var jogador = GetComponent<Collider>();
var porta = GameObject.Find("Porta").GetComponent<Collider>();
Physics.IgnoreCollision(jogador, porta);
bool liberado = Physics.GetIgnoreCollision(porta, jogador);
Physics.IgnoreCollision(jogador, porta, false);
```

`IgnoreLayerCollision` e `GetIgnoreLayerCollision` usam **índices de 0 a 15**. Por exemplo, `Physics.IgnoreLayerCollision(0, 2)` bloqueia os bits de valor 1 e 4 entre si. Em 2D, `GetLayerCollisionMask` e `SetLayerCollisionMask` leem e escrevem a máscara de permissões de uma camada. Alterar um lado também atualiza o outro. Se o colisor usar várias camadas, basta uma combinação aceita pelas duas máscaras locais e pela matriz.

Os filtros atuam nos contatos discretos, na colisão contínua e nos gatilhos. Uma varredura do corpo usa essas permissões, exclui o próprio objeto e leva em conta as juntas. Consultas globais como `Physics.Raycast` e `Physics.OverlapBox` usam a máscara e o filtro de gatilhos informados na chamada. O mundo aceita 32.768 pares ignorados além dos registros de contato.

### Precisão das consultas convertidas

Em scripts `using Somnium`, as consultas usam as superfícies geométricas. Nos scripts adaptados de `UnityEngine`, a Somnium aplica margens de contato. Uma caixa 3D com semieixos de 0,5 contra uma parede com semieixos de 1 pode informar 2,4975 de percurso até uma face que a geometria alcança em 2,5. A margem entre caixas é de 0,5% do menor semieixo, medida na normal da face. O ponto de contato permanece sobre a parede. Em 2D, a varredura aplica a margem da forma e a pele dos retângulos. Colisões oblíquas, tangências e contatos iniciais podem divergir da Unity.

## Como combinar superfícies

Em **Corpo → Material de contato**, defina a restituição (0 a 1) e o atrito (0 a 4). As duas regras são independentes. O impulso normal controla o rebote. O atrito de Coulomb reduz a velocidade tangencial relativa sem inverter seu sentido.

| Menu | C# | Resultado para 0,2 e 0,8 |
| --- | --- | ---: |
| Padrão | `Default` | 0,8 se ambos usarem o padrão |
| Média | `Average` | 0,5 |
| Média geométrica | `Mean` | 0,4 |
| Mínimo | `Minimum` | 0,2 |
| Produto | `Multiply` | 0,16 |
| Máximo | `Maximum` | 0,8 |

Em 3D, se as superfícies escolherem regras diferentes, prevalece a mais abaixo na tabela. Em 2D, **Mínimo** tem prioridade sobre **Produto**. O padrão em ambas mantém o máximo usado em projetos antigos. Os sensores detectam passagem sem aplicar impulsos.

Em 3D, separe o **Atrito estático** para ajustar a resistência ao início do deslizamento. O **Atrito dinâmico** atua durante o deslizamento. Sem um coeficiente separado, ambos usam o mesmo valor. Use o mesmo modo de combinação nos dois corpos para comparar materiais sem mudar a regra.

Em um piso plano, uma caixa com rotação travada pode frear mais depressa que uma esfera com os mesmos coeficientes. Uma face larga ou uma aresta longa pode distribuir o atrito em dois apoios. Uma base muito pequena ou uma esfera usa um só. Para comparar, desative o quique e varie a largura da peça, mantendo massa e velocidade inicial.

Para isolar o efeito do arrasto, apoie uma caixa de 1 m de lado em um piso estático horizontal, com gravidade de −10 m/s² em Y. Trave a rotação, ajuste o atrito estático para 0,6 e o dinâmico para 0,2 em ambos e use velocidade inicial de 3 m/s em X. Com arrasto 2, sem quique nem corte de velocidade, o primeiro passo de 1/60 s termina perto de 2,836 m/s e desloca a caixa cerca de 4,73 cm. O núcleo considera a velocidade anterior ao arrasto para distinguir apoio e impacto. Colisões simultâneas, quinas e peças livres para girar podem produzir outra resposta.

## Reutilizar os resultados de uma consulta 3D

Os métodos `RaycastNonAlloc`, `SphereCastNonAlloc`, `BoxCastNonAlloc`, `CapsuleCastNonAlloc`, `OverlapSphereNonAlloc`, `OverlapBoxNonAlloc` e `OverlapCapsuleNonAlloc` escrevem no array fornecido e devolvem quantas posições preencheram. Guarde o array em um campo para usá-lo nos próximos passos.

```csharp
using UnityEngine;

public class Radar : MonoBehaviour
{
    readonly RaycastHit[] acertos = new RaycastHit[8];

    void FixedUpdate()
    {
        int n = Physics.SphereCastNonAlloc(transform.position, .25f,
            transform.forward, acertos, 10f, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; ++i)
            Debug.Log(acertos[i].collider.name);
    }
}
```

- Leia apenas os índices de zero até `n - 1`. A cauda conserva os valores da chamada anterior. Um array nulo ou vazio em uma dessas consultas 3D retorna zero.
- Se a contagem for igual ao comprimento do array, pode haver mais acertos. A Somnium preserva as varreduras mais próximas, ordenadas por distância. As sobreposições seguem a ordem dos objetos na cena. Ao compartilhar o script com a Unity, trate a ordem de um buffer cheio como indefinida.
- A ponte limita o número de resultados enviados à VM e os decodifica diretamente no array. O nome `NonAlloc` se refere à reutilização do destino. A serialização da chamada ainda pode alocar memória.

## Filtrar contatos em 2D

Use `ContactFilter2D` com um array ou uma `List<T>` reutilizável. Há sobrecargas de `Raycast`, `Linecast`, `CircleCast`, `BoxCast`, `CapsuleCast`, `OverlapPoint`, `OverlapCircle`, `OverlapBox`, `OverlapArea` e `OverlapCapsule`. A lista recebe os resultados da consulta atual e pode crescer. O array tem capacidade fixa.

```csharp
var filtro = ContactFilter2D.noFilter;
filtro.useTriggers = false;
filtro.SetLayerMask(1 << 2);
filtro.SetDepth(-1f, 1f);
filtro.SetNormalAngle(70f, 110f);
var piso = new RaycastHit2D[4];
int n = Physics2D.Raycast(transform.position, Vector2.down, filtro, piso, 2f);
```

O exemplo procura superfícies com a normal apontando para cima, com desvio de até 20 graus. A máscara usa o terceiro dos 16 grupos físicos. `useOutsideDepth` e `useOutsideNormalAngle` invertem suas respectivas faixas. `ClearDepth`, `ClearNormalAngle` e `ClearLayerMask` desligam cada restrição. Os métodos `IsFiltering...` devolvem verdadeiro quando o candidato seria descartado.

Sobreposições não produzem normal de impacto e ignoram o filtro angular. Seus resultados são ordenados por Z crescente. O filtro explícito de gatilhos tem prioridade sobre a opção global.

## Aplicar um impulso radial e converter pontos

```csharp
var atingidos = new Collider[32];
int total = Physics.OverlapSphereNonAlloc(transform.position, 6f, atingidos,
    Physics.AllLayers, QueryTriggerInteraction.Ignore);
for (int i = 0; i < total; ++i)
{
    var corpo = atingidos[i].attachedRigidbody;
    if (corpo && !corpo.isKinematic)
        corpo.AddExplosionForce(12f, transform.position, 6f, 1f, ForceMode.Impulse);
}
```

`AddExplosionForce` aplica a força a um corpo de cada vez. O alcance é medido até a caixa que envolve o colisor. Em um raio positivo, a intensidade cai linearmente até zero. Raio zero preserva a intensidade. O quarto argumento desloca a origem aparente para baixo ao calcular a direção. No centro exato do volume, sem deslocamento, a direção é para cima. O modo de força determina como a massa e o passo de tempo entram no cálculo.

`Rigidbody.Move` combina posição e rotação. `Rigidbody2D` oferece `SetRotation`, `MoveRotation` e `MovePositionAndRotation` com ângulo em graus ou quaternion. Em cenas 2D importadas ou com [limite de translação](Forcas-Acumuladas.md#limitar-a-distância-por-passo), `MovePosition` e `MovePositionAndRotation` reservam um destino para o próximo passo. Até a simulação, a leitura da posição continua mostrando a pose anterior. A última solicitação de posição prevalece. Ao final do passo, o corpo recupera a velocidade que tinha antes de tentar o movimento. Para teletransportar, atribua `position` diretamente. Cenas 2D nativas antigas sem limite mantêm o movimento imediato.

Em avanço perpendicular a uma face plana imóvel, o círculo pode parar no contato antes do destino. A correção específica para a face pressupõe um par isolado, sem giro ou contato de quina. Use a detecção contínua para objetos rápidos em geometrias mais complexas. A interpolação suaviza o desenho entre passos físicos.

Em 2D, `GetPoint` e `GetVector` convertem do mundo para o referencial do corpo. `GetRelativePoint` e `GetRelativeVector` fazem o caminho inverso. Só os pontos incluem a translação. A escala visual não altera o comprimento dos vetores.

## Girar com torque

Abra **Tutoriais → Bancada de torque** ou execute `Somnium.exe --torque`. O estudo tem três volantes com a mesma forma e massas de 1, 2 e 4 kg. Pressione Espaço para acrescentar um impulso, V para aplicar o oposto e B para frear. Com I, compare as três formas de desenhar o movimento. R reinicia a experiência.

Na seção **Corpo rígido**, escolha um corpo **Dinâmico**. Ajuste **Giro inicial** em graus por segundo, **Arrasto angular** e as travas de rotação. Para testar um volante, trave a posição em todos os eixos e deixe o eixo Z livre. Em 2D só existe giro em Z. Com 180°/s e arrasto zero, a prévia gira 45° em 15 passos a 60 Hz.

Em C#, a unidade de `Rigidbody.angularVelocity` é rad/s. Em `Rigidbody2D.angularVelocity` é °/s. O formato `.somnium` guarda `angularVelocity` como três componentes em rad/s nos dois modos. Os painéis fazem a conversão. Os arquivos antigos conservam a rotação inicial e não ganham movimento por abrir o projeto.

```csharp
using UnityEngine;

public class Volante : MonoBehaviour
{
    void Start()
    {
        var rb = GetComponent<Rigidbody>();
        rb.constraints = RigidbodyConstraints.FreezePosition |
            RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.angularDamping = .12f;
        rb.maxAngularVelocity = 14f;
        rb.AddTorque(0, 0, 3.6f, ForceMode.Impulse);
    }
}
```

Um impulso de 3,6 N·m·s sobre uma esfera sólida de 1 kg e raio 1,5 m gera uma variação inicial de 4 rad/s, antes do arrasto. Com 2 kg e a mesma geometria, a variação cai para 2 rad/s. Use **Inércia automática** para acompanhar a massa e as dimensões. Em 3D, a edição manual usa os momentos principais em kg·m² e a orientação local dos eixos.

| Chamada em 3D | Variação de velocidade angular antes do arrasto e das travas |
| --- | --- |
| `AddTorque(v, ForceMode.Force)` | Aplica a inversa do tensor de inércia a `v` e multiplica pela duração do passo. É o padrão. |
| `AddTorque(v, ForceMode.Impulse)` | Aplica a inversa do tensor a `v` uma vez. |
| `AddTorque(v, ForceMode.Acceleration)` | Multiplica `v` pela duração do passo, sem depender da inércia. |
| `AddTorque(v, ForceMode.VelocityChange)` | Soma `v` à velocidade angular uma vez. |

Para um motor contínuo, chame `AddTorque` em `FixedUpdate`. O modo `Force` já inclui o tempo do passo. `AddRelativeTorque` recebe os eixos locais do corpo. A frente da Somnium é −Z. Para pedir exatamente +Z tanto na Unity como na Somnium, use `new Vector3(0, 0, 1)`.

Em 3D, as chamadas somam efeitos para o próximo passo. `GetAccumulatedTorque()` devolve o torque equivalente em N·m antes da integração. A sobrecarga com uma duração explícita converte apenas a parte impulsiva de acordo com essa duração. Em 2D, `AddTorque(float, ForceMode2D.Impulse)` muda a velocidade imediatamente. `totalTorque` registra as contribuições contínuas do passo.

```csharp
var disco = GetComponent<Rigidbody2D>();
disco.angularDamping = 0;
disco.interpolation = RigidbodyInterpolation2D.Interpolate;
disco.AddTorque(disco.inertia * Mathf.PI, ForceMode2D.Impulse);
```

Partindo do repouso, esse disco recebe 180°/s. Um valor positivo gira de +X para +Y. `freezeRotation` e `constraints` permitem travar o giro sem impedir a translação. Os corpos estáticos e cinemáticos ignoram forças e torques. Um cinemático 2D pode receber velocidade angular diretamente. Para guiar um cinemático 3D use `MoveRotation`.

## Aplicar força fora do centro

```csharp
var rb = GetComponent<Rigidbody>();
var apoio = rb.worldCenterOfMass + Vector3.right;
rb.AddForceAtPosition(Vector3.up * 2f, apoio, ForceMode.Impulse);
var velocidade = rb.GetPointVelocity(apoio);
```

O braço vai do centro de massa ao ponto de aplicação. O produto vetorial do braço pela força gera o torque. A força no próprio centro não cria giro. Uma explosão fora do centro também pode produzir rotação. Consulte a velocidade após o passo para observar o efeito angular em 3D. `GetPointVelocity` recebe uma coordenada mundial e `GetRelativePointVelocity` recebe uma coordenada local. Ambos devolvem a velocidade mundial do ponto, incluindo a parte tangencial.

O centro automático acompanha o deslocamento da forma multiplicado pela escala. Ao definir `centerOfMass`, informe o deslocamento no referencial do corpo, já nas unidades desejadas. Um valor manual não é multiplicado pela escala novamente. Ao girar um objeto com centro deslocado, sua origem descreve um arco em torno do centro. Em 3D, a inércia automática leva em conta o novo pivô pelo teorema dos eixos paralelos. Em 2D, a inércia pode ser ajustada separadamente com `inertia`.

Use `ResetCenterOfMass()` e `ResetInertiaTensor()` para retomar os cálculos automáticos em 3D. Também é possível alternar `automaticCenterOfMass` e `automaticInertiaTensor` de forma independente. Um momento principal igual a zero em 3D elimina a resposta ao torque físico naquele eixo. Use uma trava de rotação se também quiser impedir uma velocidade comandada.

## Suavizar o movimento entre passos

| Interpolação | Pose que aparece na tela |
| --- | --- |
| Nenhuma | Última pose calculada pela física. É o padrão. |
| Interpolar | Combina os dois últimos passos. Suaviza mudanças de direção com atraso de um passo. |
| Extrapolar | Prevê até um passo a partir das velocidades atuais. Pode passar do ponto de contato antes de uma correção. |

A interpolação afeta a posição e a orientação. O caminho entre duas rotações usa o arco curto de quatérnios. Um giro integrado de alta velocidade conserva o sentido e as voltas conhecidas. O desenho gira em torno do mesmo centro de massa usado na simulação. O estado que os scripts e as consultas de colisão leem continua no passo fixo. Pausar ou avançar um passo mostra a pose física. Ao teletransportar com `position` ou `rotation`, a prévia descarta o trajeto anterior. Use `MovePosition`, `MoveRotation` ou `Move` para indicar movimento contínuo.

No formato de projeto, `interpolation` aceita `none`, `interpolate` e `extrapolate`. Os demais campos opcionais são `angularVelocity`, `angularDamping`, `maxAngularVelocity`, `rotationLocks`, `centerOfMass`, `inertiaTensor` e `inertiaTensorRotation`. Em `rotationLocks`, X vale 1, Y vale 2 e Z vale 4. O limite 3D padrão é 50 rad/s. O arrasto angular padrão é 0,05.

Durante o contato, o núcleo combina a velocidade do centro de massa com a velocidade devida ao giro em cada ponto de apoio. Tanto o impulso normal quanto o de atrito podem mudar o giro. O efeito depende do braço até o ponto de contato e da inércia. Uma face apoiada em vários pontos distribui o impulso entre eles. A gravidade uniforme, por si só, não gira um corpo em queda livre.

As travas de giro 3D seguem os eixos principais de inércia do corpo. Em uma caixa girada 90° em Z com tensor alinhado à caixa, travar o X local impede a resposta a um torque em Y mundial. A velocidade angular continua expressa em eixos mundiais. Nas [dobradiças 2D e 3D](Dobradicas.md), configure o motor, aplique limites angulares e [consulte o torque por C#](Dobradicas-CSharp.md). A dobradiça 3D também admite uma mola angular.

Em 2D, [suspender a simulação e calcular a massa](Corpos-CSharp-Windows.md#suspender-um-corpo-2d-e-calcular-sua-massa) afeta também o giro. Uma cápsula de largura 2, altura 5 e densidade 2 tem massa aproximada de 18,28319 e inércia de 27,27876. A mesma relação vale na horizontal ao trocar largura e altura. Quando a parte reta desaparece, a Somnium usa um disco exato. Ao importar uma cápsula quase circular, confira a inércia e as dimensões do colisor. Para uma roda, prefira o colisor circular.

## Restaurar o painel de juntas

Na prévia de **Física e navegação**, use **Juntas → Mola** com um corpo dinâmico. Em 2D, selecione **Frente**. Use **F** para enquadrar a âncora e arraste o ponto azul. Ao minimizar, o painel descarta as posições das alças na tela e mantém a edição. Ao restaurar a janela, o primeiro quadro ou o primeiro clique recalcula a projeção. A prévia continua isolada do documento original até **Aplicar**.

## Alcance e limites

- Caixas, círculos, esferas e cápsulas usam a velocidade relativa nos pontos de contato. Em 2D participam a translação em X e Y e o giro em Z. O núcleo considera tamanho, centro, escala, máscaras, eixos travados e o filtro entre corpos ligados por uma junta.
- Corpos cinemáticos seguem a velocidade comandada. Para obter resposta física em um par sólido, ao menos um corpo precisa ser dinâmico e permitir translação ou giro na direção do impacto.
- Entre essas formas, o CCD acompanha o deslocamento e o giro por velocidade. O núcleo aproxima o instante de contato com até 128 avanços conservadores por par candidato. Teleportes, correções de junta e mudanças apenas visuais da malha não geram trajetórias de colisão.
- Em terreno de altura na raiz e sem rotação, o CCD varre caixas, cápsulas e esferas dinâmicas 3D contra a superfície superior. O teste considera o arco em torno do centro de massa, furos, arestas, escala espelhada e gatilhos. Voltas completas são recuperadas quando a velocidade angular explica a pose final.
- A trajetória entre poses usa deslocamento linear do centro de massa e giro uniforme. Um impacto anterior com outro corpo ou uma junta pode mudar a trajetória dentro do passo. O teste usa até 256 avanços por triângulo e para no primeiro impacto novo com o terreno. Quando o passo já começa apoiado, o núcleo testa novamente o movimento após a reação de apoio.
- O solver permite 16 impactos por corpo dinâmico em cada subpasso. Ao atingir esse limite, segura o corpo na última posição calculada até o subpasso seguinte e conserva a velocidade resultante. O limite protege contra ricochetes extremos. Como posições e velocidades são armazenadas em precisão simples, use dimensões compatíveis com a escala da cena.
- O núcleo continua limitado a 8.192 corpos e 32.768 registros de contato por passo. Os campos de detecção e materiais `continuous`, `frictionCombine` e `bounceCombine` também são opcionais.

## Verificação

Os testes em `tests/body-angular.ts` cobrem modos de torque, forças fora do centro, inércia e travas. Em `tests/body-interpolation.ts`, verifique a passagem de 359° para 1°, uma volta completa, um pivô deslocado e um teleporte.

Após alterar o C++ ou a disposição dos campos, atualize os dois núcleos na mesma revisão. A tabela compartilhada contém 32 valores por corpo. Os dados angulares seguem em lotes independentes de até 128 corpos.

```powershell
npm.cmd run core
npm.cmd run core:x64
node tests/windows-kernel.mjs
```

A suíte compara os resultados do C++ x64 e do WebAssembly. Os testes em `tests/contact-api.ts` e `tests/queries.ts` cobrem gatilhos e consultas via C#. Depois de atualizar o build nativo, execute `node tests/windows-authoring.mjs --physics-only` para testar o painel de física, as alças, a prévia e o histórico de edição. A importação tem casos em `node tests/unity-package.mjs`.

Após alterações em C#, execute `npm.cmd run managed`. Use `npm.cmd test` para verificar a execução em WebAssembly e `npm.cmd run test:x64` para repetir os testes no núcleo x64.

## Filtrar gatilhos e selecionar por ponto

`Physics.queriesHitTriggers` controla a inclusão de gatilhos nas consultas 3D. `Physics2D.queriesHitTriggers` controla as consultas 2D de forma independente. Ambos começam em `true` a cada nova sessão de scripts e são compartilhados pelos scripts da mesma sessão. Esses filtros afetam apenas as consultas. Os eventos de entrada e saída dos gatilhos continuam ativos.

Nas consultas 3D, use `QueryTriggerInteraction.UseGlobal` para seguir o padrão, `Ignore` para excluir gatilhos ou `Collide` para incluí-los. A chamada abaixo procura obstáculos sólidos até dez unidades à frente, em qualquer camada.

```csharp
bool bloqueado = Physics.Raycast(transform.position, transform.forward,
    out var impacto, 10f, Physics.AllLayers, QueryTriggerInteraction.Ignore);
```

As chamadas Somnium que passam `includeTriggers: true` ou `includeTriggers: false` continuam válidas. O argumento explícito tem prioridade sobre a opção global. Prefira uma exceção por chamada quando apenas uma ferramenta precisar de um filtro diferente.

Em 2D, `OverlapPoint` seleciona o colisor de menor Z que contém o ponto em coordenadas do mundo. `OverlapPointAll` devolve todos os acertos em ordem crescente de Z. Os limites de profundidade são inclusivos e usam a posição mundial do objeto. Em caso de empate, vale a ordem da cena.

```csharp
var ponto = new Vector2(2, 0);
var primeiro = Physics2D.OverlapPoint(ponto, Physics2D.AllLayers, -1f, 1f);
var solidos = Physics2D.OverlapPointAll(ponto, includeTriggers: false);
```
