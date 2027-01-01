# Dobradiças em 2D e 3D

Uma dobradiça une dois pontos e deixa os corpos girarem em torno de um eixo comum. O dono precisa ser dinâmico. O alvo pode ser outro corpo ou o mundo. A junta ocupa o campo `collider.joint` do dono.

## Exemplo de uma porta em 3D

Com a porta de dois metros de largura centrada em (1, 1, 0), sem rotação e com escala unitária, use a borda esquerda como eixo vertical. A configuração abaixo abre a porta até 90° e mantém o pivô no mundo.

```json
{
  "kind": "hinge",
  "target": "",
  "pivot": [-1, 0, 0],
  "anchor": [0, 1, 0],
  "axis": [0, 1, 0],
  "limits": true,
  "minAngle": 0,
  "maxAngle": 90,
  "motor": true,
  "motorSpeed": 45,
  "motorTorque": 12,
  "freeSpin": false,
  "connected": false,
  "distance": 0,
  "stiffness": 0,
  "damper": 0
}
```

Para fechar, use velocidade negativa. Para deixar a porta responder somente às forças e aos contatos, desligue o motor e a mola angular. Um motor ligado com velocidade zero pode frear o giro.

## Retorno por mola em 3D

Para que a porta volte ao repouso ao ser solta, abra **Física e navegação → Juntas → Dobradiça**. Desligue o motor e ative **Mola angular**. Comece com alvo 0°, rigidez 24 e amortecimento 4. Uma porta pesada ou larga responde mais devagar. Aumente o amortecimento se ela oscilar demais. Para testar um retorno além de 0°, ajuste também os limites.

| Campo da junta | Efeito |
| --- | --- |
| `spring` | Ativa o retorno angular. Com o motor ativo, a mola fica em espera mesmo que o torque máximo do motor seja zero. |
| `springTarget` | Ângulo desejado em graus, de −180 a +180, relativo à montagem. Os batentes restringem o movimento e preservam o alvo salvo. |
| `springStrength` | Rigidez angular. Com valor zero, só o amortecimento atua. |
| `springDamper` | Resistência ao giro relativo. Com valor zero, a porta pode oscilar em torno do alvo. |
| `useAcceleration` | Compensa a inércia efetiva no cálculo da resposta da mola. As reações entre os corpos ainda respeitam suas inércias. |

Os parâmetros numéricos da mola começam em zero. Rigidez e amortecimento aceitam valores de 0 a 1 bilhão. Sem a compensação, as unidades são N·m/rad e N·m·s/rad. Com a compensação, são s⁻² e s⁻¹. Sem batentes, o retorno usa o menor arco. Com batentes, o retorno segue o arco permitido. A ativação da mola após voltas livres preserva a referência da montagem.

Veja [controle de dobradiças em C#](Dobradicas-CSharp.md) para modificar o alvo durante o jogo.

## Montagem

- `pivot` é o ponto no espaço local do dono. `anchor` é o ponto mundial quando `target` está vazio. Ao indicar o identificador de outro corpo, informe `anchor` no espaço local dele. Os pontos locais acompanham escala e rotação. Um alvo indicado e ausente suspende a junta.
- A orientação inicial do dono em relação ao alvo define o zero. Posicione os dois pontos juntos na montagem para evitar uma correção inicial de posição.
- Em 3D, `axis` é local ao dono na montagem. O valor padrão é Z positivo. O ângulo cresce com o giro do dono em relação ao alvo nesse eixo. Em 2D, o ângulo mede o giro do alvo menos o giro do dono. Com apoio fixo, velocidade positiva gira o dono no sentido horário em XY.
- `limits` ativa os batentes em graus, entre −180° e +180°. O mínimo deve ser menor ou igual ao máximo. Valores iguais fixam o ângulo. Sem batentes, o giro pode completar várias voltas.
- `motorSpeed` define a meta relativa em graus por segundo. `motorTorque` limita o torque em N·m. O motor aplica no máximo torque × duração do subpasso de impulso angular. A resposta considera inércia, distância ao centro de massa e reação no alvo. Em 3D, `freeSpin` permite exceder a meta no sentido pedido sem o motor frear.
- `connected` habilita colisão entre os corpos unidos. Os campos comuns `distance`, `stiffness` e `damper` não atuam na dobradiça.

## Validação e limites

Use a porta do exemplo para verificar os batentes. Deixe o motor ligado até a abertura chegar a 90°. Depois desligue o motor e ative a mola com alvo 0°. Se a porta não voltar, confira se as travas do corpo permitem o giro e se o pivô coincide com a âncora.

Os testes em `tests/hinge.ts` verificam motores, batentes e reação entre corpos em 2D e 3D. Em `tests/hinge-spring.ts`, os casos de mola incluem inércias diferentes, amortecimento, limites estreitos, combinação com o motor, pivô fora do centro e eixo oblíquo.

Cada dono aceita uma junta. A dobradiça não se rompe por torque. A projeção numérica pode dissipar energia e travas incompatíveis podem impedir o alinhamento dos pontos.
