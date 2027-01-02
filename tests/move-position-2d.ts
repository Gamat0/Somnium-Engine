// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test, type TestContext } from 'node:test'
import { entity, part, project, scene, validate, vec } from '../engine/model'
import { playerData } from '../engine/export'
import { STEP } from '../engine/input'
import { World } from '../engine/world'

function near(got: number, expected: number) {
  assert.ok(Math.abs(got - expected) <= 1e-5 + 1e-6 * Math.abs(expected), `${got} ≠ ${expected}`)
}

function xy(actual: number[], x: number, y: number) {
  near(actual[0], x)
  near(actual[1], y)
}

function sample(t: TestContext, type: 'dynamic' | 'kinematic' = 'dynamic') {
  const p = project('Movimento', '2D')
  const s = p.scenes[0]
  s.gravityX = 6
  s.gravity = -8
  const initial = entity('Disco', {
    position: vec(0, 0, 7),
    collider: part('collider', {
      type,
      mass: 2,
      shape: 'sphere',
      size: vec(0.4, 0.4, 1),
      gravity: 1,
      drag: 5,
      velocity: vec(-2, 3),
    }),
  })
  s.entities.push(initial)
  const w = new World(validate(p))
  t.after(() => w.dispose())
  const e = w.find('Disco')!
  const c = e.collider!
  const call = (op: string, x = 0, y = 0, key = '', z = 0) => w.managedCall(op, e.id, key, x, y, z)
  const move = (x: number, y: number) => call('movePosition', x, y, '', 7)
  const cap = (v: number) => call('setMaxTranslationSpeed', v, 0, '2')
  const gravity = (x: number, y: number) => call('setGravity', x, y, '2')
  return { w, e, c, call, move, cap, gravity }
}

test('Movimento 2D · alvo curto usa força e gravidade no passo e retoma a velocidade com arrasto no seguinte', (t) => {
  for (const order of ['antes', 'depois']) {
    const { w, e, c, call, move } = sample(t)
    const apply = () => {
      call('unityForce', 100, 50, '0')
      call('unityForce', 5, -7, '1')
    }
    if (order === 'antes') apply()
    move(0.3, 0.4)
    if (order === 'depois') apply()
    xy(e.position, 0, 0)
    xy(c.velocity, 0.5, -0.5)
    w.step()
    const x = 0.3 + 56 * STEP * STEP,
      y = 0.4 + 17 * STEP * STEP
    xy(e.position, x, y)
    xy(c.velocity, 0.5, -0.5)
    assert.equal(c.drag, 5)
    w.step()
    const vx = (0.5 + STEP * 6) / (1 + 5 * STEP),
      vy = (-0.5 - STEP * 8) / (1 + 5 * STEP)
    xy(c.velocity, vx, vy)
    xy(e.position, x + vx * STEP, y + vy * STEP)
    assert.equal(e.position[2], 7)
  }
})

test('Movimento 2D · o teto vigente ao simular vale mesmo após dois pedidos e uma mudança de velocidade', (t) => {
  for (const type of ['dynamic', 'kinematic'] as const) {
    const { w, e, c, call, move, cap, gravity } = sample(t, type)
    cap(0.25)
    move(30, 40)
    move(-0.4, 0.3)
    call('velocity', 5, -7)
    cap(10)
    gravity(-4, 12)
    call('bodySet', -2, 0, 'gravity')
    const delta = type === 'dynamic' ? STEP * STEP : 0
    w.step()
    const x = -0.4 + 8 * delta,
      y = 0.3 - 24 * delta
    xy(e.position, x, y)
    xy(c.velocity, 5, -7)
    gravity(0, 0)
    move(x + 3, y + 4)
    cap(0.5)
    w.step()
    xy(e.position, x + 0.3, y + 0.4)
    xy(c.velocity, 5, -7)
    move(x + 3, y + 4)
    w.step()
    xy(e.position, x + 0.6, y + 0.8)
    xy(c.velocity, 5, -7)
  }
})

test('Movimento 2D · o teto não zera a velocidade anterior e o passo seguinte volta ao arrasto', (t) => {
  const { w, e, c, call, move, cap, gravity } = sample(t)
  gravity(0, 0)
  call('bodySet', 0, 0, 'drag')
  call('velocity', 180, 240)
  cap(2.5)
  w.step()
  xy(e.position, 1.5, 2)
  xy(c.velocity, 90, 120)
  call('bodySet', 90, 0, 'drag')
  move(4.5, 6)
  w.step()
  xy(e.position, 3, 4)
  xy(c.velocity, 90, 120)
  w.step()
  xy(e.position, 3.6, 4.8)
  xy(c.velocity, 36, 48)
})

test('Movimento 2D · trava anterior à velocidade preserva a leitura e trava posterior ao pedido corta o eixo', (t) => {
  for (const late of [false, true]) {
    const { w, e, c, call, move, cap } = sample(t)
    cap(0.5)
    if (!late) call('bodySet', 1, 0, 'locks')
    call('velocity', 5, -7)
    move(20, -1)
    if (late) call('bodySet', 1, 0, 'locks')
    xy(c.velocity, late ? 0 : 5, -7)
    w.step()
    xy(e.position, 0, -0.5)
    xy(c.velocity, late ? 0 : 5, -7)
    w.step()
    near(c.velocity[0], 0)
  }
})

test('Movimento 2D · teleporte cancela o pedido e não altera a origem de um pedido posterior', (t) => {
  const { w, e, c, call, move, gravity } = sample(t)
  gravity(0, 0)
  move(5, -2)
  call('setPosition', -0.4, 0.3, '', 7)
  xy(e.position, -0.4, 0.3)
  w.step()
  const drag = 1 + 5 * STEP
  xy(e.position, -0.4 - (2 * STEP) / drag, 0.3 + (3 * STEP) / drag)
  const saved = [...c.velocity]
  call('setPosition', 0.2, -0.7, '', 7)
  move(1, 2)
  xy(e.position, 0.2, -0.7)
  w.step()
  xy(e.position, 1, 2)
  xy(c.velocity, saved[0], saved[1])
})

test('Movimento 2D · a ordem de teleporte, leitura da pose e pedido de alvo respeita a sincronização do corpo', (t) => {
  for (const manual of [false, true]) {
    for (const source of ['transform', 'body2D', 'reverse'] as const) {
      for (const read of ['none', 'position', 'bounds', 'sync']) {
        const { w, e, c, call, gravity, move } = sample(t)
        gravity(0, 0)
        c.drag = 0
        call('velocity', 2, 0)
        if (manual) call('autoSyncTransforms', 2)
        if (source === 'reverse') move(3, 0)
        call('setPosition', 1, 0, source === 'body2D' ? source : 'transform', 7)
        if (read === 'position' || read === 'bounds') {
          const pose = read === 'position' ? call('position', 0, 0, 'body2D') : call('bodyGet', 0, 0, 'shapePosition')
          assert.equal(Number(pose.split(',')[0]), manual && source !== 'body2D' ? 0 : 1)
        }
        if (read === 'sync') call('syncTransforms', 2)
        if (source !== 'reverse') move(3, 0)
        w.step()
        const sync = read === 'sync' || (!manual && read !== 'none')
        const reached = source === 'body2D' || (source === 'transform' && sync)
        const context = [source, manual, read].join('/')
        assert.equal(Math.fround(e.position[0]), Math.fround(reached ? 3 : 1 + 2 * STEP), context)
        assert.equal(c.velocity[0], 2, context)
      }
    }
  }
})

test('Movimento 2D · alvo desperta ao simular e rotação combinada restaura o giro', (t) => {
  for (const sleepFirst of [false, true]) {
    const { w, e, c, call, move } = sample(t)
    if (sleepFirst) call('bodySleep')
    move(0.3, 0.4)
    if (!sleepFirst) call('bodySleep')
    assert.equal(call('bodySleeping'), '1')
    w.step()
    xy(e.position, 0.3 + 6 * STEP * STEP, 0.4 - 8 * STEP * STEP)
    assert.equal(call('bodySleeping'), '0')
    xy(c.velocity, 0, 0)
    c.angularDamping = 1.25
    c.angularVelocity = vec(0, 0, Math.PI / 6)
    move(1, 1)
    call('moveRotation', 0, 0, '', 43)
    near(e.rotation[2], 0)
    w.step()
    near(e.rotation[2], 43)
    near(c.angularVelocity[2], Math.PI / 6)
    w.step()
    near(e.rotation[2], 43 + (30 * STEP) / (1 + 1.25 * STEP))
  }
})

test('Movimento 2D · perfil importado persiste no Player sem afetar a cena nativa antiga', (t) => {
  const p = project('Perfis', '2D')
  const native = p.scenes[0],
    imported = scene('Importada', '2D')
  p.scenes.push(imported)
  for (const s of p.scenes) {
    delete s.maxTranslationSpeed2D
    s.gravity = 0
    s.entities.push(entity('Disco', { collider: part('collider', { type: 'dynamic', velocity: vec(2, 3) }) }))
  }
  p.unityImports = [
    {
      fingerprint: 'a'.repeat(64),
      scenes: [imported.id],
      prefabs: [],
      assets: [],
      scripts: [],
      materials: [],
    },
  ]
  const packed = playerData(p).project
  assert.equal(packed.unityImports, undefined)
  assert.equal(packed.scenes[0].maxTranslationSpeed2D, undefined)
  assert.equal(packed.scenes[0].deferredMoves2D, undefined)
  assert.equal(packed.scenes[1].deferredMoves2D, true)
  assert.equal(packed.scenes[1].maxTranslationSpeed2D, undefined)
  assert.equal(imported.maxTranslationSpeed2D, undefined)
  for (const src of [p, packed]) {
    for (const s of [native, imported]) {
      const w = new World(validate(src), s.id)
      t.after(() => w.dispose())
      const e = w.find('Disco')!
      w.managedCall('movePosition', e.id, '', 0.3, 0.4, 0)
      if (s === native) xy(e.position, 0.3, 0.4)
      else xy(e.position, 0, 0)
      w.step()
      if (s === native) xy(e.position, 0.3 + 2 * STEP, 0.4 + 3 * STEP)
      else xy(e.position, 0.3, 0.4)
      xy(e.collider!.velocity, 2, 3)
      if (s === imported) {
        assert.equal(w.managedCall('maxTranslationSpeed', '', '2', 0, 0, 0), '')
        w.managedCall('movePosition', e.id, '', 120, 160, 0)
        w.step()
        xy(e.position, 120, 160)
      }
    }
  }
})
