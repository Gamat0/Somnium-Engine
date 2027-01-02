# Contatos, gravidade e repouso

Abra **Tutoriais → Laboratório de impactos** no editor Windows. Pressione **F5** e depois **Espaço**. O Console mostra a posição X do primeiro contato, o sentido da normal e o impulso total em N·s. Compare a cápsula que atravessa o sensor com a que atinge a parede. Pressione **R** para repetir. O script do exemplo está em `art/components/Impacto.cs`.

## Ler uma colisão

Anexe este script C# ao objeto com colisor 3D e configure um dos dois corpos como dinâmico. Ao atingir uma superfície, a normal aponta da superfície para o objeto que recebe o evento.

```csharp
using Somnium;

public class MedirImpacto : SomniumBehaviour
{
    void OnCollisionEnter(Collision choque)
    {
        for (int i = 0; i < choque.contactCount; i++)
        {
            var p = choque.GetContact(i);
            Debug.Log(p.otherCollider.name + "  Y " + p.point.y
                + "  normal Y " + p.normal.y + "  impulso " + p.impulse.magnitude);
        }
    }
}
```

`GetContact(i)` lê um ponto. `contacts` devolve uma cópia. `GetContacts` preenche um vetor até sua capacidade ou substitui os itens de uma lista. O valor retornado indica quantos elementos são válidos. A parte do vetor após esse índice conserva o conteúdo anterior. Um evento de saída tem zero pontos. Um contato guardado pelo script conserva os dados do passo original.

- Em 3D, `thisCollider` pertence ao receptor e `otherCollider` ao outro objeto. Em scripts Somnium, `Collision.impulse` soma os impulsos dos pontos no receptor, inclusive o atrito. Na conversão de scripts Unity, o par esfera e caixa expõe o impulso normal sobre a esfera aos dois receptores, tanto em `Collision.impulse` quanto em `ContactPoint.impulse`.
- Em 2D, `ContactPoint2D.otherCollider` pertence ao receptor e `collider` ao outro objeto. Leia `normalImpulse`, `tangentImpulse`, `relativeVelocity`, `friction` e `bounciness`.
- Para preservar scripts existentes, `Collision.relativeVelocity` e `Collision2D.relativeVelocity` em fontes Somnium usam a velocidade do receptor menos a do outro objeto no início da resolução. O conversor de fontes Unity usa a diferença na ordem inversa no instante do contato. O sentido de `normal` independe dessa escolha.

## Consultar o último passo 2D

```csharp
using Somnium;

public class Apoio : SomniumBehaviour
{
    readonly ContactPoint2D[] pontos = new ContactPoint2D[8];
    bool apoiado;

    void LateUpdate()
    {
        var filtro = ContactFilter2D.noFilter;
        filtro.useTriggers = false;
        filtro.SetNormalAngle(45, 135);
        var forma = GetComponent<Collider2D>();
        bool agora = forma.GetContacts(filtro, pontos) > 0;
        if (agora != apoiado) Debug.Log(agora ? "No chão" : "No ar");
        apoiado = agora;
    }
}
```

Use `Collider2D`, `Rigidbody2D` ou `Physics2D` para consultar os contatos. `IsTouching` testa um par ou um filtro. `IsTouchingLayers` usa a máscara dos 16 grupos físicos. Os gatilhos aparecem na consulta de colisores se o filtro permitir. Eles não produzem pontos nem impulsos. Consulte os contatos depois do passo físico, por exemplo em `LateUpdate`. Mover um Transform e publicar a nova pose altera as consultas geométricas imediatamente. Os contatos só mudam no passo seguinte.

## Escolher o que o corpo detecta

Em 3D, `rb.detectCollisions = false` mantém o movimento do corpo e retira o colisor das consultas e respostas físicas. Para manter a resposta e suspender os métodos C# de colisão, use [Physics.invokeCollisionCallbacks](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/physics/invokecollisioncallbacks). [Physics.generateOnTriggerStayEvents](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/physics/generateontriggerstayevents) controla o evento repetido do gatilho. A entrada e a saída continuam disponíveis.

Em 2D, `Physics2D.queriesStartInColliders = false` ignora o acerto de distância zero e permite encontrar o objeto seguinte. A opção vale para raios e varreduras. Para fontes antigas há `LinecastAll` e as variantes `NonAlloc` de Raycast, Linecast, CircleCast, BoxCast, CapsuleCast e das sobreposições de ponto, círculo, caixa, área e cápsula. Elas reutilizam o vetor do chamador. O transporte de dados entre C# e o núcleo ainda pode alocar memória.

Use `Rigidbody.SetDensity` para atualizar a massa a partir do volume físico atual da caixa, esfera ou cápsula. O cálculo acontece uma vez e respeita a faixa de massa da Somnium. `ClosestPointOnBounds` consulta os limites alinhados aos eixos. Em 2D, `attachedColliderCount` e `GetAttachedColliders` refletem o único colisor local do objeto. `localToWorldMatrix` representa a pose física XY e a rotação Z, sem a escala e a profundidade visuais.

## Ajustar o mundo durante a partida

- `Physics.gravity = new Vector3(2, -4, 6)` altera a aceleração em 3D. Para 2D, use por exemplo `Physics2D.gravity = new Vector2(1, -4)`. A configuração inicial usa o vetor gravado na cena. Se faltarem X ou Z, cada eixo ausente vale zero. A física 2D usa apenas X e Y. Cada corpo mantém seu fator de gravidade e suas travas. Alterações em `FixedUpdate` valem no próprio passo.
- `Physics.bounceThreshold` e `Physics2D.bounceThreshold` suprimem a restituição quando a velocidade normal de aproximação fica abaixo do limiar em m/s. `Physics2D.velocityThreshold` é um nome alternativo. Zero mantém o comportamento anterior. O impacto no valor exato do limiar preserva o quique.
- `Sleep()` zera os movimentos e as forças pendentes de um corpo dinâmico e suspende a gravidade. A massa continua participando das colisões. Movimento, impulso, força ou `WakeUp()` podem despertá-lo. `IsSleeping()` informa o estado e `Rigidbody2D.IsAwake()` consulta a atividade em 2D. Em 2D, `AddForce(Vector2.zero)` desperta o corpo. Em 3D, `AddForce(Vector3.zero)` mantém o repouso. A 60 Hz, um corpo dinâmico isolado, sem movimento nem aceleração, pode indicar repouso automático depois de 25 passos em 3D ou 30 em 2D. Isso não suspende o cálculo de forças. O reconhecimento automático ainda não cobre pilhas ou corpos que deslizam devagar.
- Cada partida mantém suas próprias configurações. Recarregar a cena por substituição restaura os padrões. Para limitar a velocidade de um corpo ou conferir a força que ainda será aplicada, veja [Forças acumuladas](Forcas-Acumuladas.md).

## Mudar a direção da queda

No Windows, abra **Física e navegação**. Na Web, retire a seleção de objetos e abra **Física da cena** no Inspetor. As cenas em branco começam com Y igual a −9,81 m/s². Os exemplos e projetos antigos preservam os próprios valores. Para conferir os eixos, use um corpo dinâmico sem arrasto, com fator de gravidade 1, longe de outras superfícies. Comece em repouso e ajuste X para 2. Após um segundo a velocidade horizontal será de aproximadamente 2 m/s.

Em uma caixa 3D com a rotação travada, uma face paralela sobre outra caixa imóvel pode distribuir a força de atrito estático pelo apoio. A caixa começa a deslizar quando a carga tangencial excede a aderência disponível. A aproximação com folga, o movimento tangencial inicial e a rotação livre podem produzir resultados diferentes.

## Conferir um script importado

A referência pública da Unity em C# descreve os contratos de [Rigidbody](https://github.com/Unity-Technologies/UnityCsReference/blob/master/Modules/Physics/ScriptBindings/Rigidbody.bindings.cs), [Collision](https://github.com/Unity-Technologies/UnityCsReference/blob/master/Modules/Physics/Managed/Collision.cs) e [Physics2D](https://github.com/Unity-Technologies/UnityCsReference/blob/master/Modules/Physics2D/ScriptBindings/Physics2D.bindings.cs). A Somnium executa seu próprio solucionador em C++, com uma ponte TypeScript e C#.

| O que conferir | Comportamento na Somnium |
| --- | --- |
| Raio 3D | A direção é normalizada. Em scripts adaptados de `UnityEngine`, a consulta ignora o colisor que contém a origem e continua procurando outros alvos. |
| Filtros | Confira as camadas, os gatilhos e, em 2D, a profundidade e o ângulo. Em chamadas `NonAlloc`, confira também a capacidade do vetor de resultados. |
| Pose | [SyncTransforms](Sincronizacao-Fisica.md) publica as mudanças de pose. Projetos Somnium começam com a sincronização automática ativa. |
| Relógio | O editor Windows separa a apresentação dos passos de física. Para inspecionar o movimento, pause a partida e avance um passo por vez. |

Confira as assinaturas e unidades ao migrar cada script. A API não oferece corpos articulados do tipo `ArticulationBody`, modificação de contatos pelo script, controle das iterações do solucionador por C# ou simulação manual pelo script. O avanço manual está disponível no editor Windows.

## Entender a separação inicial

Em uma colisão discreta de esfera ou círculo contra caixa, sem quique e sem gatilho, o núcleo mede a separação no início do subpasso. Assim, pode haver um ponto de contato mesmo com uma pequena folga entre os objetos.

- Em 3D, cada superfície contribui com 0,01 unidade de margem. O ponto fica na face da caixa. A aproximação pode consumir até 80% da folga positiva no subpasso.
- Em 2D, a margem do retângulo é de 0,01 unidade. O cálculo subtrai essa margem da folga e coloca o ponto entre as superfícies de contato.

Sensores, materiais com quique e detecção contínua seguem regras próprias.

## Giro gerado por impactos

O núcleo resolve os impulsos de apoio e atrito nos pontos de contato e informa um ponto representativo e o impulso combinado por par de formas. Caixas e cápsulas giram com o objeto, inclusive nas consultas de cena. Em 2D, vale a rotação Z. Entre formas primitivas, o CCD varre a translação e o giro. A grade de navegação usa os limites projetados. O terreno recebe a resposta de giro, com [limites na varredura](Fisica-Avancada-Windows.md#alcance-e-limites).

Para observar o giro, lance uma esfera contra uma caixa dinâmica com a rotação livre. Mire primeiro no centro de massa e depois acima e abaixo dele. Mantenha a velocidade de lançamento e zere o atrito. Ao inverter o lado do impacto, confira a mudança de sinal da velocidade angular.

### Apoio de caixas em 3D

Em uma queda discreta, o **Apoio sequencial da caixa** aplica os impulsos nas quinas em sequência. Uma caixa que chega ao chão com a face plana pode girar por um instante. A opção se aplica ao contato com uma caixa parada, sem atrito, quique, juntas ou travas de posição.

Ao importar uma caixa dinâmica 3D da Unity, a Somnium preenche `solverIterations` e `solverVelocityIterations` com valores entre 1 e 32. Se o arquivo de origem omitir esses campos, o importador usa seis iterações de posição e uma de velocidade. Em projetos já salvos na Somnium, `solverIterations` ausente ou igual a zero mantém o apoio simétrico.

### Detecção durante o giro

Uma pá que gira depressa pode atravessar uma esfera entre duas poses discretas. O modo **Contínua** procura a primeira tangência durante o giro. A opção especulativa antecipa o contato e pode produzir um ângulo final diferente. Veja [como selecionar os modos e seus limites](Fisica-Avancada-Windows.md#antecipar-contatos-em-3d).

## Verificação local

Com os núcleos e a API compilados, execute `npm.cmd test` e `npm.cmd run test:x64` na raiz do código-fonte. Os testes em `tests/contact-api.ts` exercitam os contatos em C#. Em `tests/impact-rotation.ts`, compare impactos em quinas opostas, corpos de massas diferentes e a passagem do deslizamento para o rolamento.
