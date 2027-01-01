# Consultas físicas e busca por etiqueta

Um raio identifica o primeiro colisor no caminho. Uma consulta de área devolve todos os colisores tocados pelo círculo ou pela esfera. Uma busca por etiqueta encontra objetos mesmo sem colisor. As três consultas usam a cena em execução e respeitam os pais inativos e as remoções pendentes.

## Distância entre caixas 2D

Nas consultas C# de distância e ponto mais próximo, cada caixa 2D inclui uma margem de 0,01 unidade mundial por face. Por exemplo, duas caixas paralelas com folga de 0,5 retornam 0,48. Escalar a caixa altera as dimensões e mantém a margem. O tamanho de `bounds` e o teste `OverlapPoint` continuam usando a forma sem essa margem.

Quando duas faces paralelas têm vários pontos à mesma distância, a posição escolhida ao longo da face pode variar entre motores. Use a distância, a normal e o intervalo comum das faces ao verificar uma separação. Veja o [exemplo em C# e os empates entre faces](Distancia-2D.md).

## Examine um objeto em 3D

Crie um cubo em `(0, 0, -5)` com **Física e colisão** e escolha o valor `2` para a camada. Crie um objeto vazio na origem com rotação zero, anexe `Scanner.cs` e inicie o jogo. Pressione **E** e veja o Console. Com o cubo e o colisor de tamanho unitário, a face dianteira fica a 4,5 unidades.

```csharp
using Somnium;

public class Scanner : SomniumBehaviour
{
    [Range(1, 30)] public float reach = 8f;
    public int layerMask = 2;

    void Update()
    {
        if (!Input.GetButtonDown("use")) return;
        if (Physics.Raycast(transform.position, transform.forward,
            out RaycastHit hit, reach, layerMask, includeTriggers: false))
        {
            Debug.Log($"{hit.gameObject.name} a {hit.distance} unidades");
            Debug.Log($"Ponto {hit.point} e normal {hit.normal}");
        }
    }
}
```

A câmera e `Vector3.forward` apontam para −Z quando a rotação é zero. Os métodos normalizam a direção e medem a distância em unidades da cena. O alcance inclui a extremidade e vale `Mathf.Infinity` por padrão. Em distâncias iguais, vence o primeiro objeto da cena.

- `Physics.Raycast(origem, direção, out RaycastHit hit, alcance, máscara, sensores)` devolve um booleano. Se só precisar saber se o caminho está bloqueado, omita `out hit`.
- `Physics2D.Raycast(origem, direção, out RaycastHit2D hit, alcance, máscara, sensores)` usa `Vector2`. Sem `out`, devolve o próprio `RaycastHit2D`, que também funciona em um `if`.
- Ambos os acertos têm `gameObject`, `collider`, `transform`, `rigidbody`, `point`, `normal`, `distance` e `hasHit`. Quando o raio não atinge nada, `hasHit` vale `false` e os objetos são nulos. Um mapa sólido pode ter `collider` sem `rigidbody`.

**Se a origem estiver dentro do colisor**, a distância é zero, o ponto é a origem e a normal é a direção normalizada invertida. Na superfície, a normal aponta para fora. Para evitar detectar o próprio jogador, reserve uma camada para ele e exclua essa camada da máscara.

## Verifique o chão em 2D

Anexe `GroundProbe.cs` ao jogador. Crie um piso com colisor na camada `2` e mantenha o jogador na camada `1`. O exemplo procura o chão a partir do centro de um personagem de uma unidade de altura.

```csharp
using Somnium;

public class GroundProbe : SomniumBehaviour
{
    public float reach = 0.6f;

    void Update()
    {
        Vector2 center = (Vector2)transform.position;
        var hit = Physics2D.Raycast(center, Vector2.down, reach, 2, false);
        bool supported = hit && hit.normal.y > 0.6f;
        Game.SetVariable("noChao", supported ? 1 : 0);
    }
}
```

## Encontre objetos próximos e objetos com a mesma etiqueta

`Physics.OverlapSphere(centro, raio, máscara, sensores)` e `Physics2D.OverlapCircle(centro, raio, máscara, sensores)` devolvem um `Collider[]` em ordem de cena. O contato na borda conta e o raio zero serve como teste de ponto. O exemplo mostra os alvos que uma explosão de alcance 4 atingiria. Defina a etiqueta `Alvo` em um objeto com colisor e mova-o para perto do objeto com `Radar.cs`.

```csharp
using Somnium;

public class Radar : SomniumBehaviour
{
    void Start()
    {
        GameObject[] targets = GameObject.FindGameObjectsWithTag("Alvo");
        Debug.Log($"Alvos na cena: {targets.Length}");
        foreach (Collider near in Physics.OverlapSphere(transform.position, 4f))
            if (near.CompareTag("Alvo")) Debug.Log(near.name);
    }
}
```

`GameObject.FindWithTag("Alvo")` devolve o primeiro objeto ativo com essa etiqueta ou `null`. A comparação distingue maiúsculas e minúsculas. As buscas que devolvem listas usam arrays vazios quando não há resultados.

## Filtros e limites

- `layerMask` usa os 16 bits de camada da Somnium. Para incluir as camadas de valor `2` e `4`, use `2 | 4`. Para excluir a camada de valor `1`, use `~1`. O padrão `Physics.AllLayers` vale `65535`. Uma máscara zero ignora tudo. A máscara de colisão do corpo controla contatos entre corpos e não restringe estas consultas.
- `includeTriggers` inclui sensores por padrão. Passe `false` para considerar apenas colisores sólidos. A direção zero, uma distância negativa ou um raio negativo não produzem acertos.
- Use `Physics` para XYZ e `Physics2D` para XY. A segunda variante ignora Z. Caixas e cápsulas acompanham a orientação do objeto. O centro soma à posição o deslocamento local girado, em unidades físicas. Cada semieixo é metade do tamanho multiplicado pela escala em valor absoluto, com mínimo de `0,001`. A esfera ou o disco usa o menor desses semieixos.
- As linhas de blocos de um mapa sólido contam como caixas na camada `1`. A área relata o mapa uma única vez. Mover ou redimensionar o mapa afeta a consulta seguinte.
- As consultas usam os colisores da cena, sem testar triângulos de modelos, transparência de imagens ou o relevo visual. Elas percorrem os objetos ativos. Evite repetir uma mesma busca em cada objeto a cada quadro.
