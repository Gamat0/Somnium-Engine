// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { bodyGet, bodySet, materialCombinations } from '../engine/body-access'
import { combineSurface } from '../engine/contact-frame'
import { Kernel } from '../engine/kernel'
import { entity, part, vec } from '../engine/model'

function near(a: number, b: number, error = 1e-4) {
  assert.ok(Math.abs(a - b) < error, `${a} e ${b} diferem mais que ${error}`)
}

test('Materiais · cenas anteriores acompanham o atrito dinâmico até separar o estático', () => {
  const e = entity('Esfera', { collider: part('collider', { friction: 0.2 }) })
  assert.equal(+bodyGet(e, 'staticFriction', '3D'), 0.2)
  bodySet(e, 'friction', vec(0.4), '3D')
  assert.equal(+bodyGet(e, 'staticFriction', '3D'), 0.4)
  assert.equal(e.collider!.staticFriction, undefined)
  bodySet(e, 'staticFriction', vec(10), '3D')
  assert.equal(+bodyGet(e, 'staticFriction', '3D'), 4)
  bodySet(e, 'staticFriction', vec(-1), '3D')
  bodySet(e, 'friction', vec(1), '3D')
  assert.equal(+bodyGet(e, 'staticFriction', '3D'), 0)
  assert.equal(combineSurface(e.collider, undefined, 'staticFriction'), 0)
  assert.equal(combineSurface(e.collider, undefined, 'friction'), 1)
})

test('Materiais 2D · 25 pares de modos de atrito e de restituição com prioridade independente', (t) => {
  const kernel = new Kernel()
  t.after(() => kernel.dispose())
  // Ordem independente do valor dos enums. Valores de duas superfícies 0,25 e 0,64.
  const order = ['average', 'mean', 'multiply', 'minimum', 'maximum'] as const
  const x = 0.25, y = 0.64
  const coefficients = [(x + y) / 2, Math.sqrt(x * y), x * y, Math.min(x, y), Math.max(x, y)]
  for (const field of ['friction', 'bounce'] as const) {
    for (let a = 0; a < order.length; a++) for (let b = 0; b < order.length; b++) {
      const floor = entity('Chão', {
        position: vec(0, -0.5), collider: part('collider', {
          size: vec(40, 1, 1), [field]: x, frictionCombine: order[a], bounceCombine: order[a],
        }),
      })
      const disk = entity('Disco', {
        position: vec(0, 0.5), collider: part('collider', {
          mass: 1, type: 'dynamic', shape: 'sphere', velocity: vec(20, -6), rotationLocks: 4,
          [field]: y, frictionCombine: order[b], bounceCombine: order[b],
        }),
      })
      const expected = coefficients[Math.max(a, b)]
      near(combineSurface(floor.collider, disk.collider, field, 2), expected)
      kernel.step([disk, floor], 2, 1 / 60, 0, new Set(), new Set())
      const [vx, vy] = disk.collider!.velocity
      near(field === 'friction' ? (20 - vx) / 6 : vy / 6, expected)
    }
  }
})

// A esfera de 1 kg recebe uma força lateral sob carga normal de 10 N por 0,5 s.
test('Materiais 3D · limiar de arranque e 16 pares de regras sob carga', (t) => {
  const kernel = new Kernel()
  t.after(() => kernel.dispose())
  const dt = 1 / 60
  function run(push: number, initial: number, grip: number, friction = 0.2, a = 1, b = 1, pair = false) {
    const floor = entity('Plano', {
      position: vec(0, -0.5),
      collider: part('collider', {
        size: vec(40, 1, 40), friction, staticFriction: grip, frictionCombine: materialCombinations[a],
      }),
    })
    const ball = entity('Esfera', {
      position: vec(0, 0.5),
      collider: part('collider', {
        type: 'dynamic', shape: 'sphere', gravity: 1, rotationLocks: 7, mass: 1,
        friction: pair ? 0.6 : friction, staticFriction: pair ? 0.8 : grip, frictionCombine: materialCombinations[b],
      }),
    })
    const bodies = [floor, ball], step = () => kernel.step(bodies, 3, dt, -10, new Set(), new Set())
    for (let i = 0; i < 10; i++) step()
    ball.collider!.velocity[0] = initial
    for (let i = 0; i < 30; i++) {
      ball.collider!.velocity[0] += push * dt
      step()
    }
    return ball.collider!.velocity[0]
  }
  near(run(5, 0, 0.2), 1.5)
  near(run(5, 0, 0.8), 0)
  near(run(7.8, 0, 0.8), 0)
  // Acima de 8 N de atrito estático, passam a atuar 2 N de atrito dinâmico.
  near(run(8.2, 0, 0.8), (8.2 - 10 * 0.2) * 0.5)
  near(run(5, 10, 0.8), 11.5)
  near(run(0, 10, 0, 0), 10)
  for (let a = 1; a <= 4; a++) for (let b = 1; b <= 4; b++) {
    const rule = Math.max(a, b)
    const mu = [0, 0.4, 0.2, 0.12, 0.6][rule]
    const grip = [0, 0.6, 0.4, 0.32, 0.8][rule]
    near(run(0, 10, 0.4, 0.2, a, b, true), 10 - 5 * mu)
    for (const force of [3.6, 5, 7]) {
      near(run(force, 0, 0.4, 0.2, a, b, true), force < 10 * grip ? 0 : (force - 10 * mu) / 2)
    }
  }
})
