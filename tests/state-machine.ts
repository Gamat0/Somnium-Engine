// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Kernel, kernelBackend } from '../engine/kernel'
import { clone, entity, instantiate, part, project, validate, vec } from '../engine/model'
import type { Entity } from '../engine/model'
import { AnimationMachine } from '../engine/state-machine'
import { World } from '../engine/world'

type Graph = NonNullable<Entity['stateMachine']>
type Transition = Graph['transitions'][number]
type Signal = Transition['conditions'][number]

const near = (x: number, y: number) => assert.ok(Math.abs(x - y) < 1e-5, x + ' ≠ ' + y)
const signal = (source: Signal['source'], value: number, op: Signal['op'] = 'gte'): Signal => ({
  source,
  variable: source === 'variable' ? 'porta' : '',
  op,
  value,
})
const clip = (value: number, rotation = 0) =>
  part('animator', {
    auto: false,
    duration: 1,
    loop: false,
    keys: [
      { track: 'sx', time: 0, value, ease: 'linear' },
      { track: 'ry', time: 0, value: rotation, ease: 'linear' },
    ],
  })
function graph(): Graph {
  return {
    version: 1,
    initial: 'idle',
    enabled: true,
    states: [
      { id: 'idle', name: 'Parado', x: 0, y: 0, clip: clip(1, 350) },
      { id: 'go', name: 'Avançar', x: 200, y: 0, clip: clip(3, 10) },
      { id: 'back', name: 'Voltar', x: 200, y: 100, clip: clip(2) },
    ],
    transitions: [
      { id: 'a', from: '*', to: 'back', exit: 0, blend: 0, conditions: [signal('score', 10)] },
      {
        id: 'b',
        from: 'idle',
        to: 'go',
        exit: 0.05,
        blend: 0.2,
        conditions: [signal('variable', 1), signal('speed', 4.9, 'gt'), signal('health', 0, 'gt')],
      },
      {
        id: 'c',
        from: 'go',
        to: 'idle',
        exit: 0,
        blend: 0,
        conditions: [signal('cycles', 1), signal('time', 0.5)],
      },
    ],
  }
}
function setup(g = graph()) {
  const p = project('Estados', '3D')
  const actor = entity('Objeto', {
    stateMachine: g,
    animator: { ...clip(9), auto: true },
    collider: part('collider', { type: 'kinematic', velocity: vec(3, 0, 4) }),
  })
  p.scenes[0].entities.push(actor)
  return { p, actor }
}
test(kernelBackend + ' · prioridade, mistura angular, retorno e reinício de cena', () => {
  const { p, actor } = setup()
  const canonical = validate(JSON.parse(JSON.stringify(p)))
  assert.deepEqual(canonical.scenes[0].entities.at(-1)?.stateMachine, actor.stateMachine)
  const w = new World(canonical)
  const obj = w.find(actor.id)!
  w.variables.set('porta', 1)
  for (let i = 0; i < 3; ++i) w.step()
  near(obj.scale[0], 1)
  for (let i = 0; i < 6; ++i) w.step()
  near(obj.scale[0], 2)
  near(obj.rotation[1], 360)
  w.score = 10
  for (let i = 0; i < 5; ++i) w.step()
  assert.ok(obj.scale[0] > 2.9)
  w.step()
  near(obj.scale[0], 2)
  near(obj.rotation[1], 0)
  assert.deepEqual(actor.animator, obj.animator)
  assert.deepEqual(actor.stateMachine, obj.stateMachine)
  w.restart()
  w.step()
  near(w.find(actor.id)!.scale[0], 1)
  for (let i = 0; i < 20; ++i) w.step()
  near(w.find(actor.id)!.scale[0], 1)
  w.variables.set('porta', 1)
  w.step()
  w.variables.set('porta', 0)
  for (let i = 0; i < 59; ++i) w.step()
  near(w.find(actor.id)!.scale[0], 3)
  w.step()
  near(w.find(actor.id)!.scale[0], 1)
  w.dispose()
})
test(kernelBackend + ' · originais, cópias independentes, controlador suspenso e clipe legado', () => {
  const { p, actor } = setup()
  const f = entity('Outro', {
    stateMachine: clone(actor.stateMachine),
    collider: part('collider', { type: 'kinematic', velocity: vec() }),
  })
  const off = entity('Suspenso', {
    stateMachine: { ...graph(), enabled: false, suspendedByDirector: true },
    animator: { ...clip(7), auto: true },
  })
  const legacy = entity('Legado', { animator: { ...clip(8), auto: true } })
  p.scenes[0].entities.push(f, off, legacy)
  const w = new World(validate(p))
  w.variables.set('porta', 1)
  for (let i = 0; i < 19; ++i) w.step()
  near(w.find(actor.id)!.scale[0], 3)
  near(w.find(f.id)!.scale[0], 1)
  near(w.find(off.id)!.scale[0], 7)
  near(w.find(legacy.id)!.scale[0], 8)
  w.dispose()
})
test(kernelBackend + ' · sinais físicos, ciclo de ida e volta e uma troca por passo', () => {
  const g = graph()
  g.states[0].clip.pingpong = true
  g.transitions[1].conditions = [
    signal('cycles', 1),
    signal('grounded', 1, 'eq'),
    signal('vx', 1, 'gt'),
    signal('vy', 1, 'lt'),
    signal('vz', 0, 'neq'),
    signal('score', 0, 'lte'),
  ]
  g.transitions[1].blend = 0
  g.transitions[2].conditions = []
  const { actor } = setup(g)
  const w = { time: 1.5, score: 0, health: 3, variables: new Map<string, number>() }
  const k = new Kernel()
  const machine = new AnimationMachine(g, 0)
  machine.step(actor, w, true, k.animations)
  assert.equal(machine.current, 'idle')
  w.time = 2
  machine.step(actor, w, false, k.animations)
  assert.equal(machine.current, 'idle')
  machine.step(actor, w, true, k.animations)
  assert.equal(machine.current, 'go')
  machine.step(actor, w, true, k.animations)
  assert.equal(machine.current, 'idle')
  k.dispose()
})
test(kernelBackend + ' · reiniciar por regra sem clipe comum e preservar a cópia em outro estado', () => {
  const g = graph()
  g.transitions[1].conditions = []
  g.transitions[1].blend = 0
  const { p, actor } = setup(g)
  delete actor.animator
  actor.rules = [{ when: 'click', test: '', action: 'animate', target: '', value: '', once: false }]
  const copy = instantiate([actor], false)[0]
  p.scenes[0].entities.push(copy)
  assert.notEqual(copy.id, actor.id)
  assert.notEqual(copy.stateMachine, actor.stateMachine)
  const w = new World(validate(p))
  for (let i = 0; i < 4; ++i) w.step()
  near(w.find(actor.id)!.scale[0], 3)
  near(w.find(copy.id)!.scale[0], 3)
  w.click(actor.id)
  w.step()
  near(w.find(actor.id)!.scale[0], 1)
  near(w.find(copy.id)!.scale[0], 3)
  w.step()
  w.step()
  near(w.find(actor.id)!.scale[0], 3)
  w.dispose()
})
test('Validação recusa vínculos inválidos e limites excedidos', () => {
  const reject = (alter: (g: Graph) => void) => {
    const g = graph()
    alter(g)
    assert.throws(() => validate(setup(g).p))
  }
  reject((g) => (g.initial = 'sumiu'))
  reject((g) => (g.states[1].id = g.states[0].id))
  reject((g) => (g.transitions[0].to = 'sumiu'))
  reject((g) => (g.transitions[1].to = g.transitions[1].from))
  reject((g) => (g.transitions[0].id = g.transitions[1].id))
  reject((g) => (g.transitions[1].conditions[0].variable = ''))
  reject((g) => (g.transitions[1].conditions = Array(9).fill(signal('speed', 0))))
  reject((g) => (g.suspendedByDirector = true))
  reject((g) => (g.transitions[1].exit = -1))
})
