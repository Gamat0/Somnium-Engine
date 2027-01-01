// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Euler, Quaternion, Vector3 } from 'three'
import { Kernel } from '../engine/kernel'
import { entity, part, vec } from '../engine/model'
import type { Entity, Vec } from '../engine/model'

const rad = Math.PI / 180
const dt = 1 / 60
function near(actual: number, expected: number, epsilon = 1e-9) {
  assert.ok(Math.abs(actual - expected) < epsilon, `${actual} ≠ ${expected}`)
}
function body(index: number, props: Partial<NonNullable<Entity['collider']>> = {}) {
  return entity('Rotor ' + index, {
    position: vec(index * 5, 0, 0),
    collider: part('collider', { type: 'dynamic', angularDamping: 0, ...props }),
  })
}
function step(kernel: Kernel, objects: Entity[], d = 3, delta = dt) {
  kernel.step(objects, d, delta, 0, new Set(), new Set())
}
function pose([x, y, z]: Vec) {
  return new Quaternion().setFromEuler(new Euler(x * rad, y * rad, z * rad, 'YXZ'))
}

test('C++ · a rotação usa o passo inteiro, inclusive com CCD e sem contatos', () => {
  const k = new Kernel()
  const free = body(0, {
    angularVelocity: vec(0, 0, 4),
    angularDamping: 6,
    velocity: vec(-1200),
    continuous: true,
  })
  const fast = body(1, { angularVelocity: vec(0, 0, 20), maxAngularVelocity: 7, angularDamping: 6 })
  const pushed = body(2, { maxAngularVelocity: 7, angularDamping: 6 })
  const capped = body(3, { angularVelocity: vec(60, 80, 0) })
  const slow = body(4, { angularVelocity: vec(0, 0, 1), angularDamping: undefined })
  const locked = body(5, { angularVelocity: vec(1, 2, 3), rotationLocks: 5 })
  const stopped = body(6, { angularVelocity: vec(0, 2, 0), maxAngularVelocity: 0 })
  k.addAngularDelta(pushed, vec(0, 0, 24))
  k.addAngularDelta(locked, vec(8, 1, 3))
  step(k, [free, fast, pushed, capped, slow, locked, stopped])
  near(free.collider!.angularVelocity![2], 3.6)
  near(free.rotation[2], 3.437747, 1e-6)
  for (const e of [fast, pushed]) {
    near(e.collider!.angularVelocity![2], 7)
    near(e.rotation[2], 6.684508, 1e-6)
  }
  assert.deepEqual(capped.collider!.angularVelocity, vec(30, 40, 0))
  near(slow.collider!.angularVelocity![2], 1 - dt * 0.05)
  assert.deepEqual(locked.collider!.angularVelocity, vec(0, 3, 0))
  near(locked.rotation[1], (3 * dt) / rad)
  assert.deepEqual(stopped.collider!.angularVelocity, vec())
  assert.deepEqual(stopped.rotation, vec())
  k.dispose()
})

test('C++ · a trava de giro segue os eixos principais durante a rotação', () => {
  const k = new Kernel()
  const initial: Vec = [31, 52, -18]
  const basis: Vec = [-15, 39, 29]
  const rotor = body(0, {
    rotationLocks: 5,
    inertiaTensor: [1, 2, 3],
    inertiaTensorRotation: basis,
    angularVelocity: [3, -2, 4],
  })
  rotor.rotation = [...initial]
  const axis = new Vector3(0, 1, 0).applyQuaternion(pose(initial).multiply(pose(basis)))
  const speed = axis.dot(new Vector3(3, -2, 4))
  const expected = axis.clone().multiplyScalar(speed)
  for (let i = 1; i <= 180; i++) {
    step(k, [rotor])
    near(new Vector3(...rotor.collider!.angularVelocity!).distanceTo(expected), 0)
    const turn = new Quaternion().setFromAxisAngle(axis, speed * dt * i).multiply(pose(initial))
    near(Math.abs(turn.dot(pose(rotor.rotation))), 1)
  }
  k.dispose()
})

test('C++ · giro 2D mantém voltas inteiras e aceita a velocidade prescrita de um cinemático', () => {
  const k = new Kernel()
  const disk = body(0, { angularVelocity: vec(1, 2, Math.PI), angularDamping: 6 })
  disk.rotation = vec(12, -8, -5)
  const fast = body(1, { angularVelocity: vec(0, 0, 5000) })
  const frozen = body(2, { angularVelocity: vec(0, 0, Math.PI), rotationLocks: 4 })
  const wheel = body(3, { type: 'kinematic', angularVelocity: vec(0, 0, Math.PI / 2), angularDamping: 30 })
  const driven = body(4, { angularDamping: 6 })
  k.addAngularDelta(frozen, vec(0, 0, 3))
  k.addAngularDelta(wheel, vec(0, 0, 1))
  k.addAngularDelta(driven, vec(0, 0, 3))
  step(k, [disk, fast, frozen, wheel, driven], 2)
  assert.deepEqual(disk.rotation.slice(0, 2), [12, -8])
  assert.deepEqual(disk.collider!.angularVelocity!.slice(0, 2), [0, 0])
  near(disk.collider!.angularVelocity![2], Math.PI / 1.1)
  near(disk.rotation[2], -5 + 3 / 1.1)
  near(fast.collider!.angularVelocity![2], (2 * Math.PI) / dt)
  near(fast.rotation[2], 360)
  near(wheel.rotation[2], 1.5)
  near(driven.rotation[2], ((3 / 1.1) * dt) / rad)
  assert.deepEqual(frozen.collider!.angularVelocity, vec())
  assert.deepEqual(frozen.rotation, vec())
  step(k, [fast], 2)
  near(fast.rotation[2], 720)
  step(k, [fast], 2, 0.05)
  near(fast.rotation[2], 1080)
  near(fast.collider!.angularVelocity![2], (2 * Math.PI) / 0.05)
  k.dispose()
})

test('C++ · a velocidade angular atua no mundo e atravessa os polos YXZ sem salto', () => {
  const k = new Kernel()
  const v = new Vector3(2, -3, 4)
  const rotor = body(0, { angularVelocity: vec(v.x, v.y, v.z) })
  rotor.rotation = vec(42, -30, 81)
  const reference = pose(rotor.rotation)
  const axis = v.clone().normalize()
  for (let i = 0; i < 360; ++i) {
    const delta = i % 2 ? 1 / 90 : 1 / 30
    reference.premultiply(new Quaternion().setFromAxisAngle(axis, v.length() * delta)).normalize()
    step(k, [rotor], 3, delta)
    near(Math.abs(reference.dot(pose(rotor.rotation))), 1, 1e-11)
  }
  for (const sign of [-1, 1]) {
    const pole = body(0, { angularVelocity: vec((sign * Math.PI) / 3, 0, 0) })
    pole.rotation = vec(sign * 89, 0, 42)
    for (const degrees of [90, 91]) {
      step(k, [pole])
      near(pole.rotation[0], sign * degrees)
      near(pole.rotation[1], 0)
      near(pole.rotation[2], 42)
    }
  }
  k.dispose()
})

test('C++ · torques acumulados duram um passo e não migram entre objetos, mundos ou modos', () => {
  const k = new Kernel()
  const other = new Kernel()
  const mover = body(0)
  const clone = structuredClone(mover)
  const fixed = body(1, { type: 'static', angularVelocity: vec(0, 0, 2) })
  const kin = body(2, { type: 'kinematic', angularVelocity: vec(0, 0, 2) })
  const inactive = body(3, { angularVelocity: vec(0, 0, 2) })
  inactive.active = false
  const rest = body(4)
  rest.rotation = vec(280, -720, 359)
  const delta = vec(0, 0, 2)
  k.addAngularDelta(mover, delta)
  delta[2] = 100
  k.addAngularDelta(mover, vec(0, 0, 1))
  step(other, [mover])
  assert.equal(mover.collider!.angularVelocity, undefined)
  step(k, [mover, fixed, kin, inactive, rest])
  step(k, [mover])
  near(mover.collider!.angularVelocity![2], 3)
  near(mover.rotation[2], (6 * dt) / rad)
  for (const e of [fixed, kin, inactive]) assert.deepEqual(e.rotation, vec())
  assert.deepEqual(rest.rotation, vec(280, -720, 359))
  assert.equal(rest.collider!.angularVelocity, undefined)
  k.addAngularDelta(mover, vec(3, 0, 0))
  step(k, [clone])
  assert.equal(clone.collider!.angularVelocity, undefined)
  k.addAngularDelta(clone, vec(0, 0, 2))
  step(k, [clone], 3, 0)
  step(k, [clone])
  assert.equal(clone.collider!.angularVelocity, undefined)
  k.dispose()
  other.dispose()
})

test('C++ · a integração preserva índices e a cauda em 401 corpos, sem avançar no unpack', () => {
  const k = new Kernel()
  const rotors = Array.from({ length: 401 }, (_, i) =>
    body(i, i % 4 === 0 ? {} : { angularVelocity: vec(0, 0, (i + 1) / 100) }),
  )
  k.pack(rotors, 3)
  k.unpack(rotors, 3, 0, new Set(), new Set())
  for (const e of rotors) near(e.rotation[2], 0)
  k.step(rotors, 3, dt, 0, new Set(), new Set())
  for (const [i, e] of rotors.entries()) near(e.rotation[2], i % 4 === 0 ? 0 : ((i + 1) * dt) / (100 * rad))
  k.dispose()
})
