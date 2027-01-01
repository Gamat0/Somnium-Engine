# Corpos, contatos e sprites em C#

Abra **Tutoriais → Observatório e Vagalumes** e selecione **Vagalumes** pelo menu **Cena**. Use F5, voe com Espaço e mude de direção com A ou D. As oito luzes são sensores. Cada coleta muda a cor do sprite. Ao reunir todas, o vagalume para no centro e brilha. Volte com Esc e abra `Vagalume.cs` para editar o impulso.

## Experimentar em uma cena nova

Crie uma cena 2D e um sprite. Em **Física e colisão**, escolha um corpo dinâmico. Anexe o script `Voo.cs`. Adicione outro objeto com um colisor estático e marque **Sensor**. Coloque-o no caminho do primeiro. O sprite ganha altura a cada toque em Espaço, fica dourado dentro do sensor e volta a branco ao sair.

```csharp
using Somnium;

public class Voo : SomniumBehaviour
{
    public float impulso = 6f;
    Rigidbody2D corpo;
    SpriteRenderer desenho;

    void Start()
    {
        corpo = GetComponent<Rigidbody2D>();
        desenho = GetComponent<SpriteRenderer>();
    }

    void Update()
    {
        float eixo = Input.GetAxisRaw("Horizontal");
        if (eixo != 0) desenho.flipX = eixo < 0;
        corpo.linearVelocityX = eixo * 4;
        if (!Input.GetKeyDown(KeyCode.Space)) return;
        corpo.linearVelocityY = 0;
        corpo.AddForce(Vector2.up * impulso, ForceMode2D.Impulse);
    }

    void OnTriggerEnter2D(Collider2D outro)
    {
        desenho.color = new Color(1, .66f, .12f);
    }

    void OnTriggerExit2D(Collider2D outro)
    {
        desenho.color = Color.white;
    }
}
```

Com impulso 6, massa 1 e velocidade vertical inicial zero, a variação instantânea de velocidade é 6. Mude a massa para 2 e repita o teste. Agora a variação é 3. A gravidade e o amortecimento interferem nos passos seguintes.

## Tipos de componente

| Em 2D | Em 3D | Para que serve |
| --- | --- | --- |
| `Rigidbody2D` | `Rigidbody` | Posição, giro, velocidade, massa, inércia, torque, amortecimento e travas |
| `BoxCollider2D` | `BoxCollider` | Tamanho da caixa em `size` e distância do centro em `offset` ou `center` |
| `CircleCollider2D` | `SphereCollider` | Raio em `radius`, ponto mais próximo em `ClosestPoint` e volume em `bounds` |
| `Collider2D` | `Collider` | Sensor com `isTrigger` e corpo associado com `attachedRigidbody` |
| `SpriteRenderer` | `MeshRenderer` | `color` ou `material.color` altera a cor daquela instância |

O componente de física reúne um corpo e uma forma no mesmo objeto. Mantenha os corpos na raiz da cena. O modo 2D calcula os contatos no plano XY e preserva Z ao mover o corpo por `Vector2`. Use `SpriteRenderer.flipX` e `flipY` para mudar a direção do desenho sem inverter o colisor, a escala ou os filhos. A inversão também está no Inspetor.

No corpo 2D, `bodyType` aceita `Dynamic`, `Kinematic` ou `Static`. Ajuste o efeito da gravidade com `gravityScale`. Em 3D, use `isKinematic` e `useGravity`. Nos dois modos, `linearDamping` controla o amortecimento. Combine as travas `FreezePositionX`, `FreezePositionY` e, em 3D, `FreezePositionZ` com o operador de união de bits. Para girar o corpo, use `AddTorque`, `angularVelocity` e `angularDamping`. As travas de rotação são independentes das de posição. O [guia de física avançada](Fisica-Avancada-Windows.md) explica os modos de força, o centro de massa, a inércia e a interpolação. A forma e seu centro local acompanham o giro do objeto.

## Suspender um corpo 2D e calcular sua massa

Em projetos antigos, o corpo começa com `simulated = true`, `useAutoMass = false` e `density = 1`. Para testar, use um corpo dinâmico com caixa de 2 por 3, escala unitária e sensor desligado. Coloque o trecho a seguir dentro de `Start()`.

```csharp
var corpo = GetComponent<Rigidbody2D>();
var caixa = GetComponent<BoxCollider2D>();
corpo.useAutoMass = true;
caixa.density = 2f;
Debug.Log(corpo.mass);     // 12
Debug.Log(corpo.inertia);  // 13
corpo.simulated = false;
```

Enquanto a simulação estiver suspensa, o sprite continua visível e o script pode executar `corpo.simulated = true` a qualquer momento. O corpo conserva posição, ângulo e velocidades. Ele deixa de participar da gravidade, dos contatos, das juntas, da interpolação e das consultas de mundo de `Physics2D`. Uma chamada direta a `caixa.OverlapPoint(ponto)` ainda testa a geometria. Ao reativar, as consultas voltam imediatamente e o próximo passo retoma o movimento. Uma sobreposição que persistir após um passo suspenso gera outra entrada.

Um impulso linear ou angular muda a velocidade guardada mesmo durante a suspensão. Uma força ou um torque contínuo aplicado nessa condição só atua se o corpo voltar antes do próximo passo. Para acordar o corpo já em movimento, use `corpo.AddForce(Vector2.right * 12, ForceMode2D.Impulse)` antes de reativá-lo. Com massa 12, a velocidade horizontal aumenta em uma unidade por segundo.

Com `useAutoMass` ligado em um corpo dinâmico, a massa acompanha a área do colisor em escala multiplicada por `density`. A caixa usa largura vezes altura. O círculo usa a área do disco e a cápsula soma o retângulo central às duas pontas semicirculares. A Somnium trabalha com uma forma por corpo. Um sensor ou uma forma de densidade zero usa massa e inércia automáticas iguais a 1. A inércia manual e as travas de giro continuam disponíveis.

Ative a massa automática antes de definir a densidade por script. Enquanto ela estiver ativa, escrever em `mass` não substitui o cálculo. Ao executar `corpo.useAutoMass = false`, a massa atual fica fixa e aceita nova atribuição manual. O arquivo importado conserva a massa de autoria. O importador lê `m_Simulated`, `m_UseAutoMass` e `m_Density` em 2D, inclusive a densidade de formas sem corpo.

## Forças e impulsos

- `ForceMode.Force` e `ForceMode2D.Force` aplicam força multiplicada pelo passo e dividida pela massa.
- `Impulse` divide o impulso pela massa. `Acceleration` e `VelocityChange`, disponíveis em 3D, ignoram a massa.
- `AddRelativeForce` usa os eixos do objeto. Para uma força contínua, use `FixedUpdate`.
- Em código anterior da Somnium, `AddForce(Vector3)` representa aceleração e `AddImpulse(Vector3)` representa variação direta de velocidade. Para calcular pela massa em 3D, indique o modo explicitamente. `AddForce(Vector2)` de um `Rigidbody2D` já usa `ForceMode2D.Force` por padrão.

## Contatos e consultas

A engine envia `Enter` ao iniciar o contato, `Stay` nos passos seguintes e `Exit` ao separar os objetos. `OnCollisionEnter2D(Collision2D hit)` recebe o contato sólido. `hit.collider` identifica o outro colisor, `hit.otherCollider` identifica o próprio e `hit.relativeVelocity` informa a velocidade relativa anterior à resolução do contato. Para sensores use `OnTriggerEnter2D(Collider2D outro)`. Troque `Enter` por `Stay` ou `Exit` conforme a fase.

Em 3D, remova o sufixo `2D` dos nomes de métodos e tipos. Em 2D a versão específica tem prioridade. Um componente que definiu apenas o evento geral ainda o recebe. Se mudar `isTrigger` durante um contato, no passo seguinte o par sai do tipo anterior e entra no novo tipo. Para liberar recursos após destruição use `OnDisable` ou `OnDestroy`.

Consulte `Physics2D.OverlapCircleAll` para obter os colisores de uma região e `Physics2D.Raycast` para identificar o primeiro na direção indicada. Veja [Consultas físicas](Consultas.md), [Física e navegação](Fisica-e-Navegacao-Windows.md) e os testes executáveis em `tests/contact-api.ts`.
