# Distância entre colisores 2D

Use `Physics2D.Distance(a, b)` ou `a.Distance(b)` para medir a separação de dois
colisores ativos e distintos. Na Somnium, a consulta admite qualquer combinação
de `BoxCollider2D`, `CircleCollider2D` e `CapsuleCollider2D`. Os pontos e a
normal estão no plano XY mundial. A profundidade Z não muda a distância.
Para testar, adicione o script a um objeto com colisor e crie outro objeto
chamado `Parede` com um segundo colisor.

```csharp
using Somnium;

public class MedirDistancia : SomniumBehaviour
{
    void Start()
    {
        var a = GetComponent<Collider2D>();
        var b = GameObject.Find("Parede")?.GetComponent<Collider2D>();
        var d = Physics2D.Distance(a, b);
        if (!d.isValid) return;

        Debug.Log($"Distância {d.distance}, de {d.pointA} até {d.pointB}");
        if (d.isOverlapped)
        {
            Vector2 deslocamento = d.normal * d.distance;
            Debug.Log($"Para retirar A de B, desloque A em {deslocamento}");
        }
    }
}
```

`distance` é positiva quando existe espaço, zero na tangência e negativa na
penetração. `isOverlapped` corresponde a `distance < 0`. A normal aponta de
`pointB` para `pointA` quando são distintos. No toque, usa o sentido que teria
no início da penetração. Dois círculos concêntricos usam +X para desempatar.

Uma referência nula, um objeto inativo ou um mapa de blocos retornam uma
medida inválida. Consultar o mesmo colisor duas vezes lança
`ArgumentException`. A chamada `corpo.Distance(outroColisor)` também está
disponível em `Rigidbody2D`.

## Mudanças de pose

Com `Physics2D.autoSyncTransforms` desligado, chame `Physics2D.SyncTransforms()`
depois de mover, girar ou redimensionar objetos para consultar a pose atualizada.
Até essa chamada, a consulta usa a pose física anterior. A sincronização do mundo
3D é independente. Para testar outra pose sem mover os objetos, use
`Physics2D.Distance(a, posicaoA, anguloA, b, posicaoB, anguloB)`. As posições são
mundiais e os ângulos são em graus em torno de Z.

## Faces, cantos e margem

Nas consultas de distância e ponto mais próximo, cada caixa acrescenta uma
margem de 0,01 unidade mundial, inclusive com escala diferente em X e Y.
O canto recebe a margem na direção do ponto consultado. A margem não aumenta
`bounds` nem a região de `OverlapPoint`.

| Folga entre faces de duas caixas | `distance` | `isOverlapped` |
| ---: | ---: | :--- |
| 0,75 | 0,73 | falso |
| 0,02 | 0 | falso |
| 0 | −0,02 | verdadeiro |
| −0,125 | −0,145 | verdadeiro |

Para uma caixa de tamanho 2 × 2 na origem, sem rotação, o ponto (1,005, 0)
volta intacto em `ClosestPoint`, mas fica fora em `OverlapPoint`. Para testar
se um ponto pertence ao colisor, use `OverlapPoint` diretamente.

## Empates entre faces paralelas

Duas faces paralelas podem ter um segmento inteiro de pontos à mesma
distância. Nesses casos, a Somnium pode devolver um par no interior do
segmento, enquanto outro sistema escolhe uma das pontas. Ao migrar um
script, use `distance`, `isOverlapped` e a normal para decidir se os
objetos se tocam. Evite depender da posição exata do ponto ao longo da face.

Por exemplo, alinhe duas caixas de 2 × 2, uma na origem e outra em (0, 2,5).
A folga geométrica vale 0,5. Com as duas margens, `distance` vale 0,48.
Há pontos igualmente próximos em toda a largura comum das caixas.

A margem é fixa e as caixas usam raio de borda zero. A API não oferece
`edgeRadius` nem `defaultContactOffset` configuráveis. Estas regras se aplicam
às consultas de distância e ponto mais próximo. A simulação de contatos,
as varreduras, os raios e as consultas 3D têm regras próprias.

Os [testes de distância 2D](../tests/distance2d.ts) cobrem as duas ordens do
par, centros coincidentes, tangência, cantos, faces paralelas, rotação, escala,
sincronização e poses explícitas.
