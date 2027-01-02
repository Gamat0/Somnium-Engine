// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test, type TestContext } from 'node:test'
import { entity, part, project, validate, vec, type Mode } from '../engine/model'
import { world } from './managed'

function setup(t: TestContext, mode: Mode) {
  const p = project('Repouso', mode)
  const scene = p.scenes[0]
  scene.gravity = -12
  scene.gravityX = 0.1
  if (mode === '3D') scene.gravityZ = 2
  for (const [i, name] of ['Ativo', 'Sem gravidade'].entries()) {
    scene.entities.push(
      entity(name, {
        position: vec(8 * i, 0),
        collider: part('collider', { type: 'dynamic', gravity: 1 - i, drag: 0 }),
      }),
    )
  }
  const w = world(validate(p))
  t.after(() => w.dispose())
  const body = (name: string) => {
    const e = w.find(name)!
    const call = (op: string, field = '', x = 0, y = 0, z = 0) => w.managedCall(op, e.id, field, x, y, z)
    return {
      e,
      call,
      sleep: () => call('bodySleep'),
      asleep: () => call('bodySleeping') === '1',
      set: (field: string, x: number) => call('bodySet', field, x),
    }
  }
  const gravity = (x: number, y: number, z = 0, d = mode[0]) => w.managedCall('setGravity', '', d, x, y, z)
  const advance = (count: number) => {
    for (let i = 0; i < count; ++i) w.step()
    assert.equal(w.status, 'playing', w.result)
  }
  return { w, a: body('Ativo'), b: body('Sem gravidade'), gravity, advance }
}

for (const mode of ['2D', '3D'] as const) {
  const delay = mode === '2D' ? 30 : 25

  test('Repouso automático ' + mode + ' · janela completa, despertar e reinício', (t) => {
    const { a, b, w, gravity, advance } = setup(t, mode)
    gravity(0, 0)
    a.e.rotation[2] = 17
    a.e.collider!.offset = vec(0.125, -0.3)
    advance(delay - 1)
    assert.ok(!a.asleep() && !b.asleep())
    advance(1)
    assert.ok(a.asleep() && b.asleep())
    a.call('bodyWake')
    advance(delay - 1)
    assert.ok(!a.asleep() && b.asleep())
    advance(1)
    assert.ok(a.asleep())
    gravity(6, 0)
    advance(1) // Sem consultar o estado para liberar a gravidade.
    assert.ok(!a.asleep())
    assert.ok(Math.abs(a.e.collider!.velocity[0] - 0.1) < 1e-6)
    assert.equal(b.asleep(), mode === '2D')
    advance(delay)
    assert.ok(b.asleep())
    b.set('gravity', 1)
    assert.ok(!b.asleep())
    advance(1)
    assert.ok(Math.abs(b.e.collider!.velocity[0] - 0.1) < 1e-6)
    w.restart()
    assert.ok(!a.asleep() && !b.asleep())
  })

  test('Repouso automático ' + mode + ' · forças, torque e velocidade nula', (t) => {
    const { a, b, gravity, advance } = setup(t, mode)
    gravity(0, 0)
    advance(delay)
    a.call('unityForce', '0')
    b.call('velocity')
    assert.equal(a.asleep(), mode === '3D')
    assert.equal(b.asleep(), mode === '2D')
    for (let i = 0; i <= delay; ++i) {
      for (const sign of [1, -1]) {
        a.call('unityForce', '0', sign)
        b.call('torque', '0', 0, 0, sign)
      }
      advance(1)
    }
    assert.ok(!a.asleep() && !b.asleep())
    advance(delay)
    assert.ok(a.asleep() && b.asleep())
    a.call('unityForce', '1', 2)
    b.call('torque', '1', 0, 0, 1)
    assert.ok(!a.asleep() && !b.asleep())
    advance(1)
    assert.equal(a.e.collider!.velocity[0], 2)
    assert.ok(b.e.collider!.angularVelocity![2] > 0)
  })

  test('Repouso automático ' + mode + ' · interrupção por suspensão e teleporte', (t) => {
    const { a, b, gravity, advance } = setup(t, mode)
    gravity(0, 0)
    advance(delay - 1)
    a.call('disable')
    if (mode === '2D') b.set('simulated', 0)
    else b.e.rotation[1] = 45
    advance(1)
    a.call('enable')
    if (mode === '2D') b.set('simulated', 1)
    advance(1)
    assert.ok(!a.asleep() && !b.asleep())
    advance(delay)
    assert.ok(a.asleep() && b.asleep())
    a.call('setPosition', '', ...a.e.position)
    b.call('setRotation', '', 0, 0, 12)
    assert.ok(!a.asleep() && !b.asleep())
  })

  test('Repouso automático ' + mode + ' · movimento lento, eixos travados e CCD', (t) => {
    const { a, b, gravity, advance } = setup(t, mode)
    gravity(0, 0)
    const linear = a.e.collider!,
      angular = b.e.collider!
    linear.velocity = vec(0.005, 0)
    angular.angularVelocity = vec(0, 0, 0.0001)
    angular.angularDamping = 0
    advance(180)
    assert.ok(!a.asleep() && !b.asleep())
    assert.ok(Math.abs(a.e.position[0] - 0.015) < 1e-6)
    assert.ok(Math.abs(b.e.rotation[2] - (0.0003 * 180) / Math.PI) < 1e-6)
    linear.velocity = vec()
    angular.angularVelocity = vec()
    linear.locks = 1
    angular.rotationLocks = 4
    advance(delay)
    assert.ok(!a.asleep() && !b.asleep())
    linear.locks = angular.rotationLocks = 0
    linear.continuous = true
    advance(delay)
    assert.ok(!a.asleep() && b.asleep())
  })

  test('Repouso automático ' + mode + ' · os dois lados da junta, sensor e impacto', (t) => {
    const { a, b, gravity, advance } = setup(t, mode)
    gravity(0, 0)
    const c = b.e.collider!
    c.joint = {
      kind: 'fixed',
      target: a.e.id,
      anchor: vec(8, 0),
      distance: 0,
      stiffness: 0,
      damper: 0,
      connected: false,
    }
    advance(delay)
    assert.ok(!a.asleep() && !b.asleep())
    assert.deepEqual(a.e.position, vec())
    delete c.joint
    advance(delay)
    assert.ok(a.asleep() && b.asleep())
    c.sensor = true
    b.e.position = vec(0.25, 0)
    advance(delay + 1)
    assert.ok(!a.asleep() && !b.asleep())
    c.sensor = false
    b.e.position = vec(-1.01, 0)
    advance(delay)
    assert.ok(a.asleep() && b.asleep())
    b.call('velocity', '', 4)
    advance(1)
    assert.ok(!a.asleep() && !b.asleep())
    assert.ok(a.e.collider!.velocity[0] > 0)
  })

  test('Repouso ' + mode + ' · gravidade vetorial respeita a dimensão, a escala e a partida', (t) => {
    const { a, b, gravity, w } = setup(t, mode)
    const other = setup(t, mode)
    const planar = mode === '2D'
    a.sleep()
    b.sleep()
    other.a.sleep()
    gravity(3, 4, 5, planar ? '3' : '2')
    assert.ok(a.asleep() && b.asleep())
    gravity(Math.fround(0.1), -12, 2)
    assert.equal(a.asleep(), !planar)
    assert.ok(b.asleep())
    a.sleep()
    gravity(0, 0)
    assert.equal(a.asleep(), planar)
    assert.equal(b.asleep(), planar)
    a.sleep()
    b.sleep()
    gravity(0, 0)
    assert.ok(a.asleep() && b.asleep())
    gravity(6, 0)
    w.step() // O núcleo deve observar a mudança mesmo sem consultar IsSleeping antes.
    assert.ok(!a.asleep())
    assert.equal(b.asleep(), planar)
    assert.ok(Math.abs(a.e.collider!.velocity[0] - 0.1) < 1e-6)
    assert.deepEqual(b.e.collider!.velocity, vec())
    assert.ok(other.a.asleep())
    a.sleep()
    gravity(0, 5)
    a.set('gravity', 0)
    assert.ok(!a.asleep(), 'desligar a gravidade não desfaz um despertar pendente')
    a.sleep()
    gravity(0, 0)
    a.sleep()
    a.set('gravity', 1)
    assert.ok(!a.asleep(), 'ativar a escala desperta mesmo sem aceleração')
    a.sleep()
    a.set('gravity', 1)
    assert.ok(a.asleep())
    if (planar) {
      a.set('gravity', -2)
      assert.ok(!a.asleep())
    } else {
      gravity(0, 0, 1)
      assert.ok(!a.asleep())
    }
  })

  test('Repouso ' + mode + ' · velocidade zero, teleporte e troca de tipo', (t) => {
    const { a, w } = setup(t, mode)
    const planar = mode === '2D'
    a.sleep()
    a.call('velocity')
    assert.equal(a.asleep(), planar)
    a.sleep()
    a.set('angularVelocity', 0)
    assert.equal(a.asleep(), planar)
    a.sleep()
    a.call('setPosition', '', ...a.e.position)
    assert.ok(!a.asleep())
    a.sleep()
    a.set('type', 1)
    assert.equal(a.asleep(), !planar)
    a.call('bodyWake')
    w.step()
    assert.equal(a.asleep(), !planar)
    a.set('type', 0)
    assert.ok(!a.asleep())
    w.step()
    assert.ok(Math.abs(a.e.collider!.velocity[1] + 0.2) < 1e-6)
  })
}
