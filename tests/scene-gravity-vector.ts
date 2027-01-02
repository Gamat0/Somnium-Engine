// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { project, entity, part, validate, vec, type Vec } from '../engine/model'
import { world } from './managed'

function near(actual: Vec, expected: Vec) {
  for (const [i, value] of expected.entries())
    assert.ok(Math.abs(actual[i] - value) <= 1e-5, String(actual) + ' ≠ ' + String(expected))
}

for (const mode of ['2D', '3D'] as const) {
  test('Gravidade vetorial ' + mode + ' · persistência, passo, sobreposição e reinício', (t) => {
    const p = project('Mundos', mode)
    const s = p.scenes[0]
    const planar = mode === '2D'
    const dim = planar ? '2' : '3'
    const g: Vec = planar ? [-3.5, 13.25, 0] : [1.5, -4.25, 2]
    s.gravityX = g[0]
    s.gravity = g[1]
    s.gravityZ = planar ? -500 : g[2]
    s.entities.push(entity('Móvel', { collider: part('collider', { type: 'dynamic', gravity: 1, drag: 0 }) }))
    const saved = validate(JSON.parse(JSON.stringify(p)))
    const w = world(saved)
    t.after(() => w.dispose())
    function read(d: string): Vec {
      return w.managedCall('gravity', '', d, 0, 0, 0).split(',').map(Number) as Vec
    }
    near(read(dim), g)
    near(read(planar ? '3' : '2'), [0, g[1], 0])
    w.step()
    const b = w.find('Móvel')!
    near(b.collider!.velocity, vec(g[0] / 60, g[1] / 60, g[2] / 60))
    near(b.position, vec(g[0] / 3600, g[1] / 3600, g[2] / 3600))
    w.managedCall('setGravity', '', dim, 0, 0, 0)
    w.step()
    near(b.collider!.velocity, vec(g[0] / 60, g[1] / 60, g[2] / 60))
    near(read(dim), vec())
    near(read(planar ? '3' : '2'), [0, g[1], 0])
    w.restart()
    near(read(dim), g)
    assert.equal(saved.scenes[0].gravityX, g[0])
  })
}

test('Gravidade vetorial · projetos anteriores e limites de validação', (t) => {
  const p = project('Anterior', '3D')
  const scene = p.scenes[0]
  scene.gravity = -22
  const before = validate(p)
  assert.equal(Object.hasOwn(before.scenes[0], 'gravityX'), false)
  const w = world(before)
  t.after(() => w.dispose())
  assert.equal(w.managedCall('gravity', '', '3', 0, 0, 0), '0,-22,0')
  scene.gravityX = -1e6
  scene.gravityZ = 1e6
  assert.doesNotThrow(() => validate(p))
  scene.gravityX = 1e6 + 1
  assert.throws(() => validate(p))
  scene.gravityX = 0
  scene.gravityZ = Number.NaN
  assert.throws(() => validate(p))
})
