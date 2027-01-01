# C# no jogo · Rotações, hierarquias e corrotinas

Leia primeiro [Scripts C#](CSharp.md) se ainda não associou um componente a um objeto. Cada bloco de código a seguir é um arquivo completo. Use o nome da classe para nomear o arquivo.

## Buscar componentes em um ramo

`GetComponentInChildren<T>()` e `GetComponentsInChildren<T>()` começam no objeto consultado, mesmo que ele esteja inativo. A busca visita os filhos em ordem de hierarquia e pula o ramo de cada filho desativado. Use `GetComponentsInChildren<T>(true)` para incluir todos os ramos.

Por exemplo, se **Porta** está inativa e seu filho **Puxador** tem ativação local ligada, procurar desde **Porta** encontra **Puxador**. Procurar desde a sala que contém **Porta** pula esse ramo. Um componente de malha com `enabled` desligado ainda pode ser encontrado.

## Girar até encarar um alvo

Adicione `AimAt.cs` a uma torre. Em **Target**, escolha o objeto a acompanhar. A torre gira no plano horizontal até apontar para o alvo. **Speed** limita os graus percorridos por segundo, mesmo que o pai da torre tenha sua própria orientação.

```csharp
#nullable enable
using Somnium;

public class AimAt : SomniumBehaviour
{
    public GameObject? target;
    [Range(0, 720)] public float speed = 90;

    void Update()
    {
        if (target == null || !target.exists) return;
        var delta = target.transform.worldPosition - transform.worldPosition;
        var flat = Vector3.ProjectOnPlane(delta, Vector3.up);
        if (flat.sqrMagnitude < 0.000001f) return;

        var desired = Quaternion.LookRotation(flat);
        transform.worldRotation = Quaternion.RotateTowards(
            transform.worldRotation, desired, speed * Time.deltaTime);
    }
}
```

A frente de um objeto sem rotação aponta para **−Z**. `Quaternion.Euler(x, y, z)` usa graus, com a mesma ordem YXZ do renderizador. Na composição `a * b`, o giro `b` atua primeiro. Use `q * vetor` para girar uma direção. `Quaternion.Angle(a, b)` mede o menor ângulo entre duas orientações. Os componentes de `q` e `−q` diferem, mas o giro é o mesmo.

`Quaternion.AngleAxis` monta um giro em torno de um eixo. `FromToRotation` alinha uma direção a outra. `Slerp` percorre o menor arco. `RotateTowards` limita o giro por chamada. Para aplicar uma rotação imediata, use `transform.LookAt(alvo.transform)`. Para girar em torno de um ponto no mundo, use `transform.RotateAround(ponto, Vector3.up, graus)`.

### Escolher o espaço certo

| Objetivo | API |
| --- | --- |
| Ler ou definir a posição nos eixos do pai | `position` ou `localPosition` |
| Ler ou definir ângulos locais em graus | `rotation`, `eulerAngles` ou `localEulerAngles` |
| Girar em relação ao pai por quatérnio | `localRotation` |
| Usar o espaço do mundo | `worldPosition`, `worldRotation`, `worldEulerAngles` |
| Aplicar posição e giro juntos | `SetPositionAndRotation` no mundo ou `SetLocalPositionAndRotation` no pai |
| Converter um ponto local para o mundo e de volta | `TransformPoint` e `InverseTransformPoint` |
| Converter um deslocamento incluindo a escala | `TransformVector` e `InverseTransformVector` |
| Converter uma direção apenas pela orientação local | `TransformDirection` e `InverseTransformDirection` |
| Converter uma direção pelas rotações de toda a hierarquia | `TransformWorldDirection` e `InverseTransformWorldDirection` |
| Ler os eixos no espaço do mundo | `worldForward`, `worldUp`, `worldRight` |
| Acessar a raiz, testar parentesco e percorrer filhos diretos | `root`, `IsChildOf` e `foreach (var child in transform)` |

`TransformPoint` aplica escala, giro e deslocamento em cada nível. Uma escala nula impede a transformação inversa. A API lança `InvalidOperationException` nesse caso. `lossyScale` mede o comprimento dos três eixos transformados e retorna valores positivos ou zero. Escala não uniforme combinada com giro pode inclinar os eixos entre si.

A cena armazena ângulos locais. Ao escrever um quatérnio, a Somnium converte o valor para uma representação Euler equivalente. Para expor uma orientação no Inspetor, declare um campo `Vector3` com os ângulos desejados e passe o valor a `Quaternion.Euler` no jogo.

Para trajetórias suaves, `Vector2.SmoothDamp` e `Vector3.SmoothDamp` recebem a velocidade atual por `ref`. Guarde essa velocidade em um campo durante os passos. `Vector3.RotateTowards` recebe o limite angular em **radianos**, enquanto `Quaternion.RotateTowards` usa **graus**.

## Fazer um objeto pulsar e interromper a sequência

Associe `Pulse.cs` a um objeto visível. Após meio segundo, o objeto aumenta brevemente de tamanho e volta à escala original. Cada clique interrompe o pulso anterior e inicia outro. O bloco `finally` permite restaurar a escala também quando um pulso é cancelado.

```csharp
#nullable enable
using System.Collections;
using Somnium;

public class Pulse : SomniumBehaviour
{
    private Coroutine? pulse;

    IEnumerator Start()
    {
        yield return new WaitForSeconds(0.5f);
        OnClick();
    }

    void OnClick()
    {
        if (pulse != null) StopCoroutine(pulse);
        pulse = StartCoroutine(Flash());
    }

    IEnumerator Flash()
    {
        var original = transform.localScale;
        try
        {
            transform.localScale = original * 1.25f;
            yield return new WaitForSeconds(0.2f);
            yield return new WaitForEndOfFrame();
        }
        finally
        {
            transform.localScale = original;
        }
    }

    void OnDisable() => StopAllCoroutines();
}
```

Uma corrotina avança no próprio passo de simulação. `StartCoroutine` executa o iterador imediatamente até a primeira pausa. Guarde o `Coroutine` devolvido ou o próprio iterador se precisar interrompê-lo. `IEnumerator Start()` inicia automaticamente uma única vez. Use `using System.Collections;`.

| Pausa | Quando continua |
| --- | --- |
| `yield return null` | Após os `Update` do passo seguinte |
| `yield return new WaitForSeconds(0.5f)` | Após pelo menos meio segundo simulado, na fase posterior a `Update` |
| `yield return new WaitUntil(() => pronto)` | Quando a condição for verdadeira, a partir do próximo passo |
| `yield return new WaitWhile(() => ocupado)` | Quando a condição for falsa, a partir do próximo passo |
| `yield return new WaitForFixedUpdate()` | Depois dos `FixedUpdate` do próximo passo |
| `yield return new WaitForEndOfFrame()` | Depois dos `LateUpdate` do passo, antes da limpeza da cena |
| `yield return OutroIterador()` | Quando esse iterador terminar. Ambos compartilham o cancelamento |
| `yield return outraCorrotina` | Na verificação posterior ao término ou cancelamento da outra execução |

Uma imagem pode abranger vários passos. As esperas usam o relógio simulado e ficam paradas quando a simulação pausa. `WaitForEndOfFrame` acompanha o fim do passo lógico, sem sincronização com a apresentação do monitor. Crie uma condição personalizada derivando de `CustomYieldInstruction` e implementando `keepWaiting`.

`StopCoroutine` afeta uma execução do componente que a iniciou. `StopAllCoroutines` encerra todas as suas corrotinas. `isDone` indica que a execução terminou. `isCancelled` também indica interrupções e falhas. Desligar apenas `enabled` preserva as corrotinas já iniciadas. Use `OnDisable` como no exemplo se quiser encerrá-las. Desativar o objeto ou um de seus pais, destruir o objeto e trocar de cena encerram as execuções automaticamente.

Uma exceção em um iterador interrompe a cadeia afetada e envia a mensagem ao Console com o objeto responsável. Evite laços sem `yield`. Os iteradores compartilham a execução do jogo e cada `MoveNext` precisa devolver o controle.

## Consultar um sensor a cada décimo de segundo

Associe `Beacon.cs` a uma malha e posicione um colisor à frente dela, a até oito unidades. O sensor muda de vermelho para verde à medida que o alvo se afasta. Quando o raio perde o alvo, a malha fica cinza. Clique para suspender ou retomar a leitura. Deixe a malha do sensor sem colisor para o raio não atingir o próprio objeto.

```csharp
using Somnium;

public class Beacon : SomniumBehaviour
{
    void OnEnable() => InvokeRepeating(nameof(Scan), 0.1f, 0.1f);
    void OnDisable() => CancelInvoke();

    void OnClick()
    {
        if (IsInvoking(nameof(Scan))) CancelInvoke(nameof(Scan));
        else InvokeRepeating(nameof(Scan), 0, 0.1f);
    }

    void Scan()
    {
        var surface = GetComponent<Renderer>();
        if (surface == null) return;
        var beam = new Ray(transform.worldPosition, transform.worldForward);
        surface.color = Physics.Raycast(beam, out var hit, 8f)
            ? Color.HSVToRGB(hit.distance / 24f, 1, 1)
            : Color.gray;
    }
}
```

`Invoke(nameof(Acao), 1f)` chama `void Acao()` uma vez. `InvokeRepeating` recebe o atraso e o intervalo positivo em segundos simulados. O método deve ser de instância, sem parâmetros e síncrono. Use `nameof` para o compilador acompanhar uma renomeação.

As chamadas vencidas rodam após `Update`, a partir do passo seguinte ao agendamento. Cada repetição roda no máximo uma vez por passo. `CancelInvoke()` limpa as chamadas do componente, independentemente das corrotinas. Um método com erro perde seu agendamento e envia a exceção ao Console.

Para remover um objeto após um intervalo, use `Destroy(objeto, 2f)`. A contagem é da cena e continua se o componente que solicitou a remoção for desligado. Entre pedidos para o mesmo objeto, vale o prazo mais próximo. A troca de cena encerra a fila.

### Outras ferramentas de cálculo

| Tarefa | API |
| --- | --- |
| Consultar colisores entre dois pontos | `Physics.Linecast` ou `Physics2D.Linecast` |
| Detectar qualquer colisor em uma região esférica | `Physics.CheckSphere` |
| Projetar uma posição ao longo de um raio | `Ray.GetPoint` ou `Ray2D.GetPoint` com a distância em unidades de cena |
| Calcular uma interseção local, sem consultar a cena | `Plane.Raycast` para planos e `Bounds.IntersectRay` para caixas alinhadas aos eixos |
| Converter coordenadas entre um retângulo e o intervalo de zero a um | `Rect.PointToNormalized` e `Rect.NormalizedToPoint` |
| Converter coordenadas contínuas em células de uma grade | `Vector2Int.FloorToInt` e `Vector3Int.FloorToInt` |
| Trabalhar com quatro componentes | `Vector4` e conversão para `Color` |
| Converter cores | `Color.RGBToHSV`, `Color.HSVToRGB`, `Color.linear`, `Color.gamma` e `Color32` |

`Rect.Contains` inclui o mínimo e exclui o máximo em cada eixo. `Bounds.Contains` inclui ambas as faces. `Ray` e `Ray2D` normalizam a direção. Um raio com origem dentro de uma caixa a atinge à distância zero.

Os tipos de cálculo novos vivem no código do jogo. A serialização do Inspetor continua aceitando os tipos listados no [manual de scripts](CSharp.md).

## Animar posição e cor pelo mesmo controle

Associe `Lift.cs` a uma malha com escala unitária. Em um segundo ela sobe duas unidades no eixo Y que tinha ao iniciar. No segundo seguinte faz o caminho inverso. A mesma curva controla o deslocamento e a amostra de cor. A matriz inicial fixa os extremos do percurso no mundo mesmo se um pai se mover depois.

```csharp
using Somnium;

public class Lift : SomniumBehaviour
{
    public float distance = 2;
    private Matrix4x4 origin;
    private readonly AnimationCurve ease = AnimationCurve.EaseInOut(0, 0, 1, 1);
    private readonly Gradient palette = new Gradient();

    void Awake()
    {
        origin = transform.localToWorldMatrix;
        palette.SetKeys(
            new[] { new GradientColorKey(Color.blue, 0), new GradientColorKey(Color.red, 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
    }

    void Update()
    {
        float t = ease.Evaluate(Mathf.PingPong(Time.time, 1));
        transform.worldPosition = origin.MultiplyPoint3x4(Vector3.up * (distance * t));
        var surface = GetComponent<Renderer>();
        if (surface != null) surface.color = palette.Evaluate(t);
    }
}
```

`AnimationCurve` organiza as chaves por tempo. As tangentes indicam a variação do valor por unidade de tempo. Para criar um degrau, use `float.PositiveInfinity` (+∞) ou `float.NegativeInfinity` (−∞) na tangente de saída da chave esquerda ou na de entrada da direita. Com +∞, a curva conserva o valor da esquerda até a chave seguinte. Com −∞, assume o valor da direita já no início do trecho. Se os dois sinais aparecerem no mesmo trecho, +∞ prevalece.

`WeightedMode` permite ponderar as tangentes de entrada e saída com pesos entre zero e um. `preWrapMode` e `postWrapMode` começam em `ClampForever`, que mantém os valores das pontas. Use `PingPong` para alternar o sentido ou `Loop` para repetir. Com `postWrapMode = WrapMode.Loop`, o instante final já corresponde ao início da próxima volta.

`AddKey` e `MoveKey` devolvem o novo índice. Se outra chave já ocupa o instante de destino, a operação devolve `-1` e a curva fica intacta. Em particular, `MoveKey` mantém a chave original em seu lugar. Para alterar apenas o valor ou as tangentes, passe o mesmo instante e conserve o índice. A propriedade `keys` entrega uma cópia. Use `MoveKey` ou atribua a lista de volta para aplicar as edições.

`Gradient` usa chaves independentes de cor e opacidade. `GradientMode.Fixed` mantém cada valor até a próxima chave.

`Matrix4x4.TRS(posicao, giro, escala)` cria uma matriz que aplica escala, depois giro e por fim deslocamento. A API usa vetores de coluna e índices `[linha, coluna]`. `MultiplyPoint3x4` converte pontos em transformações afins. `MultiplyVector` ignora o deslocamento. `MultiplyPoint` inclui a divisão de perspectiva. `TryInverse` sinaliza uma matriz singular e `inverse` devolve a matriz zero nesse caso.

`Matrix4x4.LookAt` monta a matriz de visão. `Perspective` recebe o campo de visão vertical em graus. As projeções `Perspective` e `Ortho` olham para −Z e mapeiam a profundidade de zero a um, na convenção do renderizador Direct3D 12.
