# Escreva uma extensão

A interface Behavior é um ponto de extensão para comportamentos reutilizáveis. Você programa uma vez em TypeScript. O registro fornece as opções e os campos do Inspetor. O mesmo código roda na prévia e nos jogos exportados.

## Veja uma extensão em ação

Crie uma Cena 2D. Adicione um Retângulo. No Inspetor, clique em **Adicionar componente → Extensão**. Escolha Patrulha. Defina Alcance X como 2 e Período como 4. Inicie o jogo. Em um segundo, o retângulo deve estar duas unidades à direita da origem. Depois de mais um segundo, ele volta ao centro.

A fórmula multiplica a amplitude pelo seno de uma volta completa em quatro segundos. Cada objeto tem sua posição inicial e o instante em que ficou ativo. Um prefab criado depois começa no início de seu próprio ciclo.

## Faça uma luz pulsar

Abra `extensions/index.ts`. Encontre a declaração `export const behaviors`. Logo acima dela, acrescente o trecho abaixo.

```ts
const pulse: Behavior = {
  api: 1,
  name: 'Luz pulsante',
  description: 'Oscila a energia de uma luz ao longo do tempo.',
  fields: {
    base: { label: 'Intensidade', initial: 20 },
    depth: { label: 'Variação', initial: 16 },
    period: { label: 'Período (s)', initial: 2 },
  },
  tick(entity, values, frame) {
    if (!entity.light) return
    const period = Math.max(0.05, values.period)
    const angle = (2 * Math.PI * frame.time) / period
    entity.light.power = Math.max(0, values.base + values.depth * Math.sin(angle))
  },
}
```

Na lista do mapa behaviors, logo depois da linha que registra orbit, acrescente a entrada abaixo.

```ts
['pulse', pulse],
```

Mantenha a chave pulse em todas as versões futuras. Ela será gravada nos arquivos dos projetos. O texto Luz pulsante pode mudar sem quebrar a ligação.

No terminal, dentro da pasta Somnium, execute os comandos abaixo.

```powershell
npm.cmd run typecheck
npm.cmd test
npm.cmd run build
```

Depois de salvar o que estiver editando, reabra o novo Hub. Crie uma Cena 3D. Adicione um Chão e uma Luz em (0, 2, 0). No objeto Luz, adicione a extensão Luz pulsante. Diminua a intensidade ambiente da cena para 0,3. Ao jogar, observe a luz crescer e diminuir sobre o chão.

Se você apenas mudar código TypeScript, basta gerar o novo HTML. Os executáveis de Windows podem permanecer na pasta. Para distribuir o comportamento, exporte o jogo de novo. Uma cópia já exportada contém o código da época da exportação.

## Teste essa mudança sem janela

Acrescente o teste no final de `tests/unit.ts`. Ele utiliza os mesmos imports do arquivo.

```ts
test('Luz pulsante atinge o máximo após meio segundo', () => {
  const p = project('Pulso', '3D')
  const lamp = entity('Lâmpada', {
    light: part('light'),
    behavior: { id: 'pulse', values: {} },
  })
  p.scenes[0].entities.push(lamp)
  const w = world(p)
  steps(w, 30)
  const value = w.find('Lâmpada')!.light!.power
  assert.ok(Math.abs(value - 36) < 0.0001)
  assert.equal(lamp.light!.power, 20)
  w.dispose()
})
```

Execute `npm.cmd test`. O primeiro valor prova que a extensão rodou. O segundo verifica se o valor da cena editável foi preservado. Altere o máximo esperado para 35 e veja o teste falhar. Depois, recoloque 36.

## Contrato da versão 1

| Item | O que significa |
| --- | --- |
| api | Número de compatibilidade. A versão atual é 1 |
| name e description | Texto mostrado no Inspetor |
| fields | Parâmetros numéricos. Cada entrada tem rótulo e valor inicial |
| tick | Função executada uma vez por passo ativo, depois do Update de C# e antes do script Lua de compatibilidade |
| entity | Objeto da partida. Altere suas propriedades aqui |
| values | Parâmetros resolvidos com os padrões registrados |
| frame.dt | Segundos do passo atual |
| frame.time | Segundos da cena desde a primeira ativação da instância |
| frame.start | Posição inicial em unidades do mundo para objetos na raiz |
| frame.player | Primeiro objeto ativo com controle de jogador, quando disponível |

Registre descrições em português e use IDs estáveis e únicos. Evite guardar estado mutável em variáveis globais do módulo. Uma exceção em tick desativa o comportamento da instância e registra o erro no Console. O verificador recusa uma cena que exige uma extensão ausente ou incompatível.

## Quando criar um componente novo

Uma extensão serve para transformar propriedades existentes com campos numéricos. Se você precisa de imagens, listas, destinos, novos dados de renderização ou uma interface específica, crie um componente.

1. Em `engine/model.ts`, acrescente o esquema em componentSchemas e uma fábrica em defaults. Defina valores para a leitura de projetos anteriores.
2. Em `editor/catalog.ts`, registre título e ícone em componentNames. Em inspector.tsx, forneça rótulos, limites e campos específicos.
3. Em `engine/world.ts`, defina o momento de inicialização e atualização. Para um sistema de desenho, use Stage. Para encerramento, remova ouvintes e recursos alocados.
4. Se o componente referencia recursos, inclua os IDs em problems, no bloqueio de exclusão de arquivos e em pack. Atualize instantiate quando houver referências internas à hierarquia.
5. Acrescente um teste de ida e volta do projeto e outro de execução isolada. Gere um projeto em branco e teste o resultado exportado.

Extensões compiladas têm o mesmo nível de acesso que o código da própria engine. Revise o código antes de adicioná-lo. Os projetos guardam identificadores e valores. Eles não instalam extensões por conta própria.