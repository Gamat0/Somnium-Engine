// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { entity, part, project, validate, vec } from '../engine/model'
import { World } from '../engine/world'

function scene2D(sign = 1, vertical = false, profile: 'default' | 'legacy' | 'imported' = 'default') {
  const p = project('Face 2D', '2D')
  const s = p.scenes[0]
  s.gravity = 0
  if (profile !== 'default') delete s.maxTranslationSpeed2D
  if (profile === 'imported') s.deferredMoves2D = true
  const axis = vertical ? 1 : 0
  const position = (x: number, y = 0) => (vertical ? vec(y, sign * x) : vec(sign * x, y))
  const disk = entity('Disco', {
    collider: part('collider', {
      shape: 'sphere',
      type: 'dynamic',
      size: vec(0.4, 0.4, 1),
      mass: 2,
      gravity: 0,
    }),
  })
  const wall = entity('Parede', {
    position: position(0.8),
    collider: part('collider', { type: 'static', size: vertical ? vec(4, 0.2, 1) : vec(0.2, 4, 1) }),
  })
  s.entities.push(...(sign < 0 ? [wall, disk] : [disk, wall]))
  const run = (action: (w: World, step: () => number, move: (x: number) => void) => void) => {
    const w = new World(validate(p))
    try {
      const e = w.find('Disco')!
      const move = (x: number) =>
        w.managedCall('movePosition', e.id, '', ...position(x, e.position[1 - axis]))
      const step = () => {
        w.step()
        assert.equal(w.status, 'playing', w.result)
        return sign * e.position[axis]
      }
      action(w, step, move)
    } finally {
      w.dispose()
    }
  }
  return { s, disk, wall, position, run }
}

test('Face 2D · correção por passo e entrada discreta distinguem pose escrita e MovePosition', () => {
  for (const profile of ['default', 'imported'] as const) {
    for (const direct of [false, true]) {
      const { disk, run } = scene2D(1, false, profile)
      if (direct) disk.position[0] = 0.75
      run((w, step, move) => {
        if (!direct) {
          move(0.75)
          assert.ok(Math.abs(step() - 0.75) < 1e-6)
          assert.equal(w.contactCount, 0)
        }
        assert.equal(step(), Math.fround(0.625560045))
        assert.equal(w.contactCount, 1)
        assert.equal(step(), Math.fround(0.561846733))
        assert.deepEqual(w.find('Disco')!.collider!.velocity, vec())
      })
    }
  }
})

test('Face 2D · centro, travessia e mudança de alvo em contato preservam o lado de entrada', () => {
  for (const sign of [-1, 1])
    for (const vertical of [false, true]) {
      for (const target of [0.8 - 1e-7, 0.8, 0.8 + 1e-7, 1.25, 5, 90]) {
        const { run } = scene2D(sign, vertical)
        run((w, step, move) => {
          move(target)
          assert.ok(step() <= 0.50001)
          assert.equal(w.contactCount, 1)
          assert.ok(!w.find('Disco')!.collider!.continuous)
          assert.equal(
            w.managedCall('grounded', w.find('Disco')!.id, '', 0, 0, 0),
            vertical && sign < 0 ? '1' : '0',
          )
        })
      }
      scene2D(sign, vertical).run((w, step, move) => {
        move(0.75)
        assert.ok(Math.abs(step() - 0.75) < 1e-6)
        move(1.25)
        assert.ok(step() <= 0.50001)
        assert.equal(w.contactCount, 1)
      })
    }
})

test('Face 2D · avanço oblíquo protege o lado de entrada sem prender quem passa ao lado', () => {
  for (const sign of [-1, 1])
    for (const vertical of [false, true])
      for (const [start, end, hit] of [
        [0, 0.001, true],
        [0, -0.001, true],
        [0, 35, true],
        [-2.3, 57, true],
        [2.3, -57, true],
        [3, -7, false],
        [-3, 7, false],
      ] as const) {
        const { disk, position, run } = scene2D(sign, vertical)
        disk.position = position(0, start)
        run((w, step) => {
          const e = w.find('Disco')!
          w.managedCall('movePosition', e.id, '', ...position(75, end))
          const x = step()
          const detail = JSON.stringify({ sign, vertical, start, end, hit, x })
          assert.equal(w.contactCount, hit ? 1 : 0, detail)
          assert.ok(hit ? x > 0.48 && x < 0.501 : Math.abs(x - 75) < 0.0001, detail)
          assert.ok(!e.collider!.continuous)
          assert.deepEqual(e.collider!.velocity, vec())
        })
      }
})

test('Face 2D · duas paredes, sensor, filtro, quina, eixo travado e CCD', () => {
  for (const kind of ['duas', 'sensor', 'mascara', 'quina', 'trava', 'ccd']) {
    const { disk, wall, s, run } = scene2D()
    if (kind === 'duas')
      s.entities.push(
        entity('Segunda', {
          position: vec(1.5, 0),
          collider: part('collider', { type: 'static', size: vec(0.1, 4, 1) }),
        }),
      )
    if (kind === 'sensor') wall.collider!.sensor = true
    if (kind === 'mascara') wall.collider!.mask = 0
    if (kind === 'quina') disk.position[1] = 1.96
    if (kind === 'trava') disk.collider!.locks = 1
    if (kind === 'ccd') disk.collider!.continuous = true
    run((w, step, move) => {
      const through = kind === 'sensor' || kind === 'mascara'
      move(kind === 'duas' ? 90 : 0.75)
      const x = step()
      if (through) assert.ok(Math.abs(x - 0.75) < 1e-6)
      else if (kind === 'trava') assert.equal(x, 0)
      else assert.ok(x > 0.48 && x < 0.501, kind + ' ' + x)
      assert.equal(w.contactCount, through || kind === 'trava' ? 0 : 1)
    })
  }
})

test('Face 2D · cenas anteriores preservam o posicionamento imediato e a separação integral', () => {
  scene2D(1, false, 'legacy').run((w, step, move) => {
    move(0.75)
    assert.equal(w.find('Disco')!.position[0], 0.75)
    assert.ok(Math.abs(step() - 0.5) < 1e-6)
    assert.equal(w.contactCount, 1)
  })
})
