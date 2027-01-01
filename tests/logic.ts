// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { capturePrefab, insertPrefab } from '../editor/prefab-ops'
import { kernelBackend } from '../engine/kernel'
import { logicActions } from '../engine/logic-references'
import {
  entity,
  instantiate,
  part,
  problems,
  project,
  scene as createScene,
  validate,
  vec,
} from '../engine/model'
import type { Entity, Rule } from '../engine/model'
import type { LogicTrace } from '../engine/logic'
import { World } from '../engine/world'

type Graph = NonNullable<Entity['logic']>
type Block = Graph['nodes'][number]
type Change = Extract<Block, { kind: 'variable' }>
type Branch = Extract<Block, { kind: 'branch' }>
type Input = Branch['left']
function start(id: string, when: Rule['when'], next: string, test = '', once = false): Block {
  return { kind: 'event', id, x: 0, y: 0, when, next, test, once }
}
function action(id: string, op: Rule['action'], value: string, next = '', target = ''): Block {
  return { kind: 'action', id, x: 0, y: 0, action: op, value, next, target }
}
function constant(value: number): Input {
  return { source: 'constant', value, variable: '' }
}
function read(source: Input['source'], variable = ''): Input {
  return { source, variable, value: 0 }
}
function change(id: string, name: string, operation: Change['operation'], right: Input, next = ''): Change {
  return { kind: 'variable', id, name, x: 0, y: 0, operation, right, next }
}
function branch(
  id: string,
  left: Input,
  op: Branch['op'],
  right: Input,
  next: string,
  otherwise: string,
): Branch {
  return { id, kind: 'branch', x: 0, y: 0, left, op, right, next, otherwise }
}
function wait(id: string, seconds: number, next: string): Block {
  return { id, kind: 'wait', x: 0, y: 0, next, seconds }
}
function setup(nodes: Block[]) {
  const p = project('Programação visual', '2D')
  const scene = p.scenes[0]
  const actor = entity('Alvo', { logic: { version: 1, enabled: true, nodes }, mesh: part('mesh') })
  scene.entities.push(actor)
  return { p, scene, actor }
}
function run(p: ReturnType<typeof project>) {
  const logs: string[] = []
  const trace: LogicTrace[] = []
  const world = new World(p, p.start, {
    log: (s, error) => {
      if (error) logs.push(s)
    },
    traceLogic: (_, sample) => trace.push(sample),
    sound() {},
    stopSound() {},
  })
  return { world, logs, trace }
}
test(kernelBackend + ' · cliques, regras legadas, contagem, caminhos e espera', () => {
  const { p, actor } = setup([
    start('e', 'click', 'n'),
    change('n', 'chaves', 'add', constant(1), 'b'),
    branch('b', read('variable', 'chaves'), 'gte', constant(3), 'yes', 'no'),
    action('no', 'message', 'Chaves {chaves}'),
    action('yes', 'add', '10', 'delay'),
    wait('delay', 0.05, 'paint'),
    action('paint', 'color', '#11AA66'),
  ])
  actor.rules = [{ when: 'click', test: '', action: 'add', target: '', value: '1', once: false }]
  const reopened = validate(JSON.parse(JSON.stringify(p)))
  assert.deepEqual(problems(reopened), [])
  const { world: w, trace, logs } = run(reopened)
  w.click(actor.id)
  assert.equal(w.message, 'Chaves 1')
  assert.deepEqual(
    trace.map((t) => t.id),
    ['e', 'n', 'b', 'no'],
  )
  w.click(actor.id)
  w.click(actor.id)
  assert.equal(w.score, 13)
  assert.equal(w.variables.get('chaves'), 3)
  assert.deepEqual(
    trace.filter((t) => t.id === 'b').map((t) => t.branch),
    [false, false, true],
  )
  w.step()
  w.step()
  assert.notEqual(w.find(actor.id)?.mesh?.color, '#11AA66')
  w.step()
  assert.equal(w.find(actor.id)?.mesh?.color, '#11AA66')
  assert.equal(trace.at(-1)?.id, 'paint')
  assert.equal(logs.length, 0)
  w.restart()
  assert.equal(w.variables.size, 0)
  assert.equal(w.score, 0)
  w.dispose()
})
test(kernelBackend + ' · iniciar, tecla, interação, temporizador e placar', () => {
  const { p, scene } = setup([
    start('start', 'start', 'init'),
    action('init', 'set', 'total=2'),
    start('interact', 'interact', 'use'),
    change('use', 'total', 'multiply', constant(3)),
    start('key', 'key', 'jump', 'jump', true),
    action('jump', 'add', '2'),
    start('time', 'timer', 'tick', '0.1'),
    change('tick', 'total', 'add', constant(1)),
    start('score', 'score', 'pass', '2', true),
    action('pass', 'message', 'Sucesso'),
  ])
  scene.entities.push(
    entity('Jogador', { controller: part('controller'), collider: part('collider', { type: 'kinematic' }) }),
  )
  const { world: w } = run(validate(p))
  assert.equal(w.variables.get('total'), 2)
  w.input.press('jump')
  w.input.press('use')
  w.step()
  assert.equal(w.score, 2)
  assert.equal(w.message, 'Sucesso')
  assert.equal(w.variables.get('total'), 6)
  w.input.release('jump')
  w.input.press('jump')
  for (let i = 1; i < 12; ++i) w.step()
  assert.equal(w.variables.get('total'), 8)
  assert.equal(w.score, 2)
  w.dispose()
})
test(kernelBackend + ' · contato com filtro e saída da colisão', () => {
  const { p, scene, actor } = setup([
    start('enter', 'enter', 'first', 'hero'),
    action('first', 'add', '2'),
    start('wrong', 'enter', 'unused', 'fantasma'),
    action('unused', 'add', '100'),
    start('exit', 'exit', 'last', 'hero'),
    action('last', 'add', '5'),
  ])
  actor.collider = part('collider', { sensor: true })
  const hero = entity('Visitante', {
    tag: 'hero',
    collider: part('collider', { type: 'dynamic', gravity: 0 }),
  })
  scene.entities.push(hero)
  const { world: w } = run(validate(p))
  w.step()
  assert.equal(w.score, 2)
  w.find(hero.id)!.position = vec(20, 0, 0)
  w.step()
  assert.equal(w.score, 7)
  w.dispose()
})
test(kernelBackend + ' · operação numérica, leitura de física e interrupção segura', () => {
  const { p, actor } = setup([
    start('e', 'start', 'a'),
    change('a', 'v', 'set', read('speed'), 'b'),
    change('b', 'v', 'subtract', read('vx'), 'c'),
    change('c', 'v', 'multiply', read('health'), 'd'),
    change('d', 'v', 'max', constant(1), 'f'),
    change('f', 'v', 'min', constant(10), 'g'),
    change('g', 'v', 'divide', constant(2), 'h'),
    change('h', 'v', 'divide', read('variable', 'zero'), 'never'),
    action('never', 'destroy', ''),
  ])
  actor.collider = part('collider', { velocity: vec(3, 4, 0) })
  const { world: w, logs } = run(validate(p))
  assert.equal(w.variables.get('v'), 3)
  assert.match(logs[0], /divisão por zero/)
  w.step()
  assert.ok(w.find(actor.id))
  w.dispose()
})
test(kernelBackend + ' · limite de esperas e de processamento, reinício e desativação', () => {
  const { p, actor } = setup([
    start('e', 'click', 'later'),
    wait('later', 0.05, 'a'),
    action('a', 'add', '1'),
  ])
  const { world: w, logs } = run(validate(p))
  for (let i = 0; i < 300; ++i) w.click(actor.id)
  assert.equal(logs.filter((s) => s.includes('esperas')).length, 1)
  assert.equal(logs.filter((s) => s.includes('por passo')).length, 1)
  for (let i = 0; i < 3; ++i) w.step()
  assert.equal(w.score, 32)
  w.click(actor.id)
  w.restart()
  for (let i = 0; i < 4; ++i) w.step()
  assert.equal(w.score, 0)
  w.dispose()
  actor.logic!.enabled = false
  const off = new World(validate(p))
  off.click(actor.id)
  for (let i = 0; i < 4; ++i) off.step()
  assert.equal(off.score, 0)
  off.dispose()
})
test(kernelBackend + ' · ordem dos eventos, condições, animação e reinício pelo grafo', () => {
  const { p, actor } = setup([
    start('init', 'click', 'count'),
    change('count', 'porta', 'add', constant(1)),
    start('read', 'click', 'test'),
    branch('test', read('variable', 'porta'), 'eq', constant(2), 'clear', ''),
    change('clear', 'porta', 'set', constant(0), 'reset'),
    action('reset', 'animate', ''),
  ])
  const clip = (value: number) =>
    part('animator', {
      auto: false,
      duration: 1,
      loop: false,
      keys: [{ track: 'sx', time: 0, value, ease: 'linear' }],
    })
  actor.stateMachine = {
    version: 1,
    initial: 'off',
    enabled: true,
    states: [
      { id: 'off', name: 'Fechada', x: 0, y: 0, clip: clip(1) },
      { id: 'on', name: 'Aberta', x: 180, y: 0, clip: clip(2) },
    ],
    transitions: [
      {
        id: 't',
        from: 'off',
        to: 'on',
        exit: 0,
        blend: 0,
        conditions: [{ source: 'variable', variable: 'porta', op: 'gte', value: 1 }],
      },
    ],
  }
  const { world: w, trace } = run(validate(p))
  w.click(actor.id)
  w.step()
  assert.equal(w.find(actor.id)?.scale[0], 2)
  assert.deepEqual(
    trace.map((n) => n.id),
    ['init', 'count', 'read', 'test'],
  )
  w.click(actor.id)
  w.step()
  assert.equal(w.variables.get('porta'), 0)
  assert.equal(w.find(actor.id)?.scale[0], 1)
  w.dispose()
})
test(kernelBackend + ' · criar prefab, mudar de cena e descartar esperas antigas', () => {
  const { p, actor } = setup([
    start('setup', 'start', 'later'),
    wait('later', 0.2, 'old'),
    action('old', 'add', '99'),
    start('click', 'click', 'spawn'),
    action('spawn', 'spawn', '', '', 'box'),
    start('change', 'score', 'open', '1', true),
    action('open', 'scene', '', '', 'other'),
  ])
  assert.ok(problems(p).some((s) => s.includes('prefab')))
  assert.ok(problems(p).some((s) => s.includes('cena de destino')))
  const box = entity('Caixa', {
    logic: {
      version: 1,
      enabled: true,
      nodes: [
        start('launch', 'start', 'mark'),
        change('mark', 'caixa', 'set', constant(1), 'point'),
        action('point', 'add', '1'),
      ],
    },
  })
  p.prefabs.push({ id: 'box', name: 'Caixa', entities: [box] })
  p.scenes.push({ ...createScene('Próxima', '2D'), id: 'other' })
  const canonical = validate(p)
  assert.deepEqual(problems(canonical), [])
  const { world: w } = run(canonical)
  w.click(actor.id)
  assert.ok(w.find('Caixa'))
  for (let i = 0; i < 24; i++) w.step()
  assert.equal(w.scene.id, 'other')
  assert.equal(w.score, 1)
  assert.equal(w.variables.get('caixa'), 1)
  w.dispose()
})
test(kernelBackend + ' · limite geral de blocos e de espera entre objetos', () => {
  for (const waits of [true, false]) {
    const { p, actor, scene } = setup(
      waits
        ? [start('e', 'click', 'delay'), wait('delay', 0.05, 'point'), action('point', 'add', '1')]
        : [start('e', 'click', 'point'), action('point', 'add', '1')],
    )
    for (let i = 0; i < 32; i++) scene.entities.push(...instantiate([actor]))
    const { world: w, logs } = run(validate(p))
    for (const obj of scene.entities.filter((o) => o.logic))
      for (let i = 0; i < (waits ? 32 : 128); i++) w.click(obj.id)
    assert.equal(logs.length, 1)
    assert.match(logs[0], waits ? /esperas simultâneas/ : /blocos por passo/)
    for (let i = 0; i < 3; ++i) w.step()
    assert.equal(w.score, waits ? 1024 : 4096)
    w.click(actor.id)
    for (let i = 0; i < 3; ++i) w.step()
    assert.equal(w.score, waits ? 1025 : 4097)
    w.dispose()
  }
})
test('Ligação de ações em cópias e prefabs sem redirecionar destruição para si mesmo', () => {
  const { p, actor, scene } = setup([start('e', 'click', 'target')])
  const child = entity('Filho', { parent: actor.id })
  const outside = entity('Externo')
  actor.logic!.nodes.push(
    action('target', 'disable', '', 'external', child.id),
    action('external', 'destroy', '', '', outside.id),
  )
  scene.entities.push(child, outside)
  assert.deepEqual(problems(p), [])
  const [copy, copyChild] = instantiate([actor, child], false)
  assert.equal(logicActions(copy)[0].target, copyChild.id)
  assert.equal(logicActions(copy)[1].target, '')
  assert.equal(logicActions(copy)[1].detached, true)
  const plan = capturePrefab(p, scene, actor)
  const added = insertPrefab(p, plan.file)
  assert.equal(logicActions(added[0])[0].target, added[1].id)
  assert.equal(logicActions(added[0])[1].detached, true)
  scene.entities.push(...added)
  const w = new World(validate(p))
  w.click(added[0].id)
  w.step()
  assert.equal(w.find(added[1].id)?.active, false)
  assert.ok(w.find(added[0].id))
  w.dispose()
  logicActions(actor)[0].target = 'ausente'
  assert.ok(problems(p).some((s) => s.includes('ausente')))
})
test('Recusa ligação circular, alvo inexistente, operação inválida e limites', () => {
  const reject = (nodes: Block[]) => assert.throws(() => validate(setup(nodes).p))
  reject([start('e', 'start', 'f')])
  reject([start('e', 'click', 'e')])
  reject([start('e', 'timer', 'a', '0'), action('a', 'message', 'olá')])
  reject([start('e', 'click', 'a'), action('a', 'move', 'x y z')])
  reject([start('e', 'click', 'a'), action('a', 'spawn', '')])
  reject([start('e', 'click', 'a'), change('a', 'time', 'set', constant(1))])
  reject([start('e', 'click', 'a'), change('a', 'value', 'divide', constant(0))])
  reject([start('e', 'click', 'a'), change('a', 'v', 'add', constant(1), 'b'), wait('b', 1, 'a')])
  reject([start('e', 'click', 'a'), action('a', 'add', '1'), action('a', 'message', '2')])
  reject(Array.from({ length: 25 }, (_, i) => start('e' + i, 'click', '')))
  reject([start('e', 'click', ''), ...Array.from({ length: 128 }, (_, i) => action('a' + i, 'message', 'x'))])
})
