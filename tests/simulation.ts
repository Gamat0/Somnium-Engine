// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Clock, STEP } from '../engine/input'
import { Kernel, kernelBackend, Phase } from '../engine/kernel'
import { entity, part, project, scene, vec } from '../engine/model'
import { World } from '../engine/world'

test('C++ · backend solicitado', () => {
  if (process.env.SOMNIUM_TEST_CORE) assert.equal(kernelBackend, process.env.SOMNIUM_TEST_CORE)
})

test('C++ · fases, tempo, parada, troca de cena e recuperação após erro da ponte', () => {
  const k = new Kernel()
  const phases: Phase[] = []
  const trace = (phase: Phase, frame: number, time: number) => {
    assert.equal(frame, 60)
    assert.equal(time, 1)
    phases.push(phase)
  }
  k.simulate(false, true, 59, 2, 0, trace)
  assert.deepEqual(phases, [])
  assert.throws(
    () =>
      k.simulate(true, false, 59, 2, 0, () => {
        throw Error('Falha de teste')
      }),
    /Falha de teste/,
  )
  k.simulate(true, false, 59, 2, 0, trace)
  assert.deepEqual(phases, [
    Phase.Begin,
    Phase.Input,
    Phase.Controllers,
    Phase.Scripts,
    Phase.Update,
    Phase.Navigation,
    Phase.Pack,
    Phase.Contacts,
    Phase.Score,
    Phase.Late,
    Phase.Cleanup,
    Phase.Camera,
    Phase.Transition,
  ])
  phases.length = 0
  k.simulate(true, true, 60, 2, 0, trace)
  assert.deepEqual(phases, [Phase.Transition])
  k.dispose()
})

test('C++ · relógios independentes, pausa e intervalos inválidos', () => {
  const a = new Clock(),
    b = new Clock()
  let steps = 0
  const step = () => steps++
  a.advance(STEP / 2, step)
  b.advance(STEP / 2, step)
  for (const dt of [NaN, Infinity, -1, 0]) a.advance(dt, step)
  assert.equal(steps, 0)
  b.reset()
  a.advance(STEP / 2, step)
  b.advance(STEP / 2, step)
  assert.equal(steps, 1)
  assert.equal(a.advance(STEP * 12.25, step), 8)
  assert.equal(a.dropped, 4)
  assert.equal(b.dropped, 0)
  assert.ok(Math.abs(a.accumulator - STEP / 4) < 1e-12)
})

test('C++ · controle sem corpo, agente, câmera e transição pedida durante o passo', () => {
  const p = project('Ciclo', '2D')
  const next = scene('Destino', '3D')
  p.scenes.push(next)
  const player = entity('Jogador', { controller: part('controller', { speed: 6, face: true }) })
  const agent = entity('Agente', {
    position: vec(-4, 0, 0),
    agent: part('agent', { target: player.id, speed: 3, range: 10 }),
  })
  p.scenes[0].entities[0].camera = part('camera', { follow: player.id, smoothing: 0 })
  p.scenes[0].entities.push(
    player,
    agent,
    entity('Saída', {
      rules: [
        { when: 'key', action: 'scene', test: 'jump', target: next.id, value: '', once: true },
        { when: 'key', action: 'add', test: 'jump', target: '', value: '2', once: true },
      ],
    }),
  )
  const w = new World(p)
  w.input.press('KeyD')
  w.step()
  assert.equal(w.player!.position[0], 0.1)
  assert.equal(w.player!.rotation[2], -90)
  assert.equal(w.find(agent.id)!.position[0], -3.95)
  assert.deepEqual(w.camera!.position, [0.1, 0, 20])
  w.input.press('jump')
  w.step()
  assert.equal(w.scene.id, next.id)
  assert.equal(w.frame, 0)
  assert.equal(w.score, 2)
  assert.equal(w.input.has('jump', true), false)
  w.step()
  assert.equal(w.time, STEP)
  w.dispose()
})
