# Controle de dobradiças em C#

Use `GetComponent<HingeJoint>()` em uma cena 3D ou `GetComponent<HingeJoint2D>()` em 2D. O Editor permite configurar a junta no painel **Física e navegação**. O script pode controlar a junta salva ou criar uma durante a partida.

## Porta em 3D

Anexe este script à raiz de uma porta com dois metros de largura local. A borda esquerda fica presa ao mundo, na posição inicial da porta.

```csharp
using Somnium;

public class Porta : SomniumBehaviour
{
    void Start()
    {
        var h = GetComponent<HingeJoint>() ?? gameObject.AddComponent<HingeJoint>();
        h.connectedBody = null;
        h.autoConfigureConnectedAnchor = true;
        h.anchor = new Vector3(-1, 0, 0);
        h.axis = Vector3.up;
        h.limits = new JointLimits { min = 0, max = 90 };
        h.motor = new JointMotor { targetVelocity = 45, force = 12, freeSpin = false };
        h.useLimits = true;
        h.useMotor = true;
    }
}
```

Em 3D, atribuir o motor ou os limites preserva o estado dos respectivos interruptores. Leia `angle` em graus e `velocity` em graus por segundo. A direção do eixo é local ao dono. Na Somnium, `Vector3.forward` aponta para −Z. Para girar em torno de +Z, use `new Vector3(0, 0, 1)`.

## Mola angular em 3D

O exemplo leva uma dobradiça 3D já montada até 30° relativos à pose inicial. Para uma porta que precisa se fechar sozinha, use alvo zero.

```csharp
using Somnium;

public class Retorno : SomniumBehaviour
{
    void Start()
    {
        var h = GetComponent<HingeJoint>();
        if (h == null) return;
        h.useMotor = false;
        h.spring = new JointSpring { spring = 24, damper = 4, targetPosition = 30 };
        h.useAcceleration = false;
        h.useSpring = true;
    }
}
```

Atribuir `h.spring` conserva o estado de `useSpring`. O motor ativo tem prioridade sobre a mola, mesmo com força zero. Desligue `useMotor` para retomar o retorno com os parâmetros salvos. Se o alvo estiver além de um batente, a porta para nele e `h.spring.targetPosition` conserva o valor configurado.

`useAcceleration` compensa a inércia efetiva na resposta da mola. O torque máximo e a velocidade do motor continuam independentes dessa opção. Como `JointSpring` é uma estrutura, ajuste uma cópia e reatribua a estrutura completa. Valores negativos de rigidez ou amortecimento e alvos fora de −180° a +180° são recusados sem modificar os campos já salvos.

## Rotor em 2D

Na raiz de um corpo 2D, o exemplo controla a rotação e mantém livre a translação. A leitura de torque usa a duração do passo físico.

```csharp
using Somnium;

public class Rotor : SomniumBehaviour
{
    HingeJoint2D h;
    bool registrado;

    void Start()
    {
        h = GetComponent<HingeJoint2D>() ?? gameObject.AddComponent<HingeJoint2D>();
        h.useConnectedAnchor = false;
        h.limits = new JointAngleLimits2D { min = -18, max = 30 };
        h.motor = new JointMotor2D { motorSpeed = 120, maxMotorTorque = 300 };
    }

    void LateUpdate()
    {
        if (registrado || h.limitState != JointLimitState2D.UpperLimit) return;
        Debug.Log(h.GetMotorTorque(Time.fixedDeltaTime));
        registrado = true;
    }
}
```

Em 2D, atribuir `motor` liga `useMotor`. Atribuir `limits` liga `useLimits`. Para desativar um deles, ajuste o interruptor depois da atribuição. Com o alvo fixo e uma meta positiva, o corpo gira no sentido horário. A junta mede a rotação do alvo em relação ao dono. A referência inicial é `referenceAngle`, o deslocamento é `jointAngle` e a velocidade relativa é `jointSpeed`.

`GetMotorTorque(dt)` divide o impulso angular do motor no último passo pelo intervalo positivo informado. A unidade é N·m. Um motor ligado pode continuar exercendo torque quando o batente mantém a velocidade zero. `limitState` indica retenção no batente inferior ou superior, limites iguais ou inatividade. A leitura deriva do ângulo e da velocidade da junta. O passo que chega ao batente ainda pode ter velocidade.

## Âncoras e uso seguro

- `anchor` usa coordenadas locais do dono. `connectedAnchor` usa coordenadas locais de `connectedBody` ou coordenadas mundiais quando o alvo é nulo. Rotação e escala entram na conversão.
- Em uma junta criada pelo script, `autoConfigureConnectedAnchor` começa ligado. Ao mudar o pivô ou o alvo, o motor recalcula o ponto coincidente. Escrever em `connectedAnchor` ativa a configuração manual. Juntas salvas sem a opção automática mantêm o valor da cena.
- `enableCollision` permite contatos entre os dois corpos ligados, sujeitos aos filtros de colisão.
- Atribua a estrutura completa ou edite uma cópia e reatribua. O intervalo deve permanecer entre −180° e +180°, com mínimo menor ou igual ao máximo. O eixo 3D precisa ter direção válida e o torque máximo deve ser não negativo. Escritas inválidas lançam uma exceção e preservam os valores anteriores.

## Limites do perfil

Há uma junta por dono. A criação durante a partida exige uma raiz sem outra junta, sem mapa ou terreno sólido e sem malha estática de colisão. Se o objeto estiver sem corpo, a Somnium cria um corpo dinâmico com caixa. Um colisor estático primitivo passa a dinâmico com gravidade. Converta um corpo cinemático para dinâmico antes de criar a junta.

A montagem estabelece a referência angular no primeiro passo ou na primeira leitura. Antes do primeiro passo o deslocamento é zero. As mudanças na partida ficam isoladas da cena salva. Esta API cobre motor, limites rígidos, âncoras e mola angular em 3D. Ruptura, ajuste de restituição dos batentes e remoção individual da junta por `Destroy` ficam fora deste perfil.

Veja também [Dobradiças em 2D e 3D](Dobradicas.md).
