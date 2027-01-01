// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Euler, Quaternion, Vector3 } from 'three'
import { BodyInterpolation, sampleBody } from '../engine/body-interpolation'
import { STEP } from '../engine/input'
import { shiftedAxes } from '../engine/inertia'
import { World } from '../engine/world'
import type { Entity, Mode, Vec } from '../engine/model'
import { clone, entity, part, project, validate, vec } from '../engine/model'
import { world } from './managed'

const rad = Math.PI / 180
test('Inércia · eixos principais recompõem o tensor deslocado em qualquer direção', () => {
  for (let i = 1; i <= 128; ++i) {
    const offset: Vec = [Math.sin(i), Math.cos(i / 3), Math.sin(i / 4) * 2]
    const inertia: Vec = i % 2 === 0 ? [1, 1, 1] : [0.24, 1.2, 0.89]
    const m = 0.6 + i / 10
    const { moments, rotation } = shiftedAxes(inertia, m, offset)
    const basis = quat(rotation ?? [0, 0, 0])
    const d = new Vector3(...offset)
    for (let axis = 0; axis < 3; ++axis) {
      const v = new Vector3().setComponent(axis, 1)
      const expected = v
        .clone()
        .multiplyScalar(inertia[axis] + m * d.lengthSq())
        .addScaledVector(d, -m * d.getComponent(axis))
      const actual = v
        .applyQuaternion(basis.clone().invert())
        .multiply(new Vector3(...moments))
        .applyQuaternion(basis)
      near(expected.distanceTo(actual), 0, 1e-9)
    }
  }
})
function quat(r: Vec) {
  return new Quaternion().setFromEuler(new Euler(r[0] * rad, r[1] * rad, r[2] * rad, 'YXZ'))
}
function fixture(mode: Mode, props: Partial<NonNullable<Entity['collider']>> = {}, angles: Vec = vec()) {
  const p = project('Interpolação', mode)
  p.scenes[0].gravity = 0
  p.scenes[0].entities.push(
    entity('Rotor', {
      rotation: angles,
      collider: part('collider', {
        type: 'dynamic',
        angularDamping: 0,
        interpolation: 'interpolate',
        ...props,
      }),
    }),
  )
  return p
}
function near(a: number, b: number, epsilon = 1e-6) {
  assert.ok(Math.abs(a - b) < epsilon, a + ' ≠ ' + b)
}

test('Interpolação · quatérnio YXZ, último par físico, transporte e desenho sem alterar a cena', () => {
  const scene = fixture('3D', { angularVelocity: [-1, 4, 3], velocity: [3, 2, -1] }, [89, 164, -175])
  const w = new World(validate(scene)),
    e = w.find('Rotor')!
  for (let i = 0; i < 9; ++i) w.step()
  const previous = clone(e)
  w.step()
  const saved = clone(w.scene)
  const expected = quat(previous.rotation),
    final = quat(e.rotation)
  const render = new BodyInterpolation()
  render.receive(structuredClone(w.interpolation.packet()))
  const row = render.samples.get(e.id)!
  assert.ok(row)
  for (const fraction of [-3, 0, 0.1, 0.25, 0.5, 0.9, 1, 2]) {
    const t = Math.min(1, Math.max(0, fraction))
    const pose = sampleBody(row, fraction)
    const actual = new Quaternion().fromArray(pose.rotation)
    near(Math.abs(actual.dot(expected.clone().slerp(final, t))), 1, 1e-10)
    near(pose.position[0], previous.position[0] * (1 - t) + e.position[0] * t)
  }
  assert.deepEqual(w.scene, saved)
  assert.equal(w.frame, 10)
  render.receive()
  assert.equal(render.packet(), undefined)
  w.restart()
  assert.equal(w.interpolation.packet(), undefined)
  w.dispose()
})

test('Interpolação · uma volta completa e pivô deslocado em 2D, inclusive com giro negativo', () => {
  for (const sign of [1, -1]) {
    const w = new World(
      fixture('2D', { offset: [2, 0, 0], angularVelocity: [0, 0, (sign * Math.PI * 2) / STEP] }),
    )
    const e = w.find('Rotor')!
    w.step()
    const sample = sampleBody(w.interpolation.samples.get(e.id)!, 0.25)
    const point = new Vector3(1, 0, 0).applyQuaternion(new Quaternion().fromArray(sample.rotation))
    near(point.x, 0)
    near(point.y, sign)
    near(sample.position[0], 2)
    near(sample.position[1], -2 * sign)
    near(e.position[0], 0)
    near(e.rotation[2], 360 * sign)
    w.dispose()
  }
})

test('Extrapolação · prevê pelo eixo mundial e velocidade sem ultrapassar um passo', () => {
  const w = new World(
    fixture(
      '3D',
      { interpolation: 'extrapolate', velocity: [3, 0, 0], angularVelocity: [0, 6, 0] },
      [30, 80, 70],
    ),
  )
  const e = w.find('Rotor')!
  w.step()
  const row = w.interpolation.samples.get(e.id)!
  for (const t of [0, 0.25, 0.75, 1, 1.5]) {
    const pose = sampleBody(row, t)
    const seconds = Math.min(t, 1) * STEP
    near(pose.position[0], e.position[0] + seconds * 3)
    const expected = new Quaternion()
      .setFromAxisAngle(new Vector3(0, 1, 0), seconds * 6)
      .multiply(quat(e.rotation))
    near(Math.abs(new Quaternion().fromArray(pose.rotation).dot(expected)), 1, 1e-11)
  }
  w.dispose()
})

test('Interpolação · um Move cruza 359° → 1° pelo arco curto e um teleporte não gera rastro', () => {
  const p = fixture('3D', { type: 'kinematic', interpolation: 'none' }, [0, 0, 359])
  const e = p.scenes[0].entities.find((o) => o.name === 'Rotor')!
  e.components = [{ id: 'rotation', enabled: true, script: 'move', values: {} }]
  p.scripts = [
    {
      id: 'move',
      name: 'Mover.cs',
      code: `using UnityEngine;
public class Mover : MonoBehaviour {
    int ticks;
    void FixedUpdate() {
        var rb = GetComponent<Rigidbody>();
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        if (ticks++ == 0) rb.Move(new Vector3(2,0,0), Quaternion.Euler(0,0,1));
        else { rb.position = new Vector3(8,0,0); rb.rotation = Quaternion.Euler(0,0,150); }
    }
}`,
    },
  ]
  const w = world(validate(p))
  try {
    w.step()
    const row = w.interpolation.samples.get(e.id)!
    assert.ok(row)
    const pose = sampleBody(row, 0.5)
    near(pose.position[0], 1)
    near(Math.abs(pose.rotation[3]), 1)
    near(row.spin[2], 2 * rad)
    w.step()
    assert.equal(w.interpolation.packet(), undefined)
    near(w.find('Rotor')!.position[0], 8)
  } finally {
    w.dispose()
  }
})

test('Interpolação · ignora estáticos e inativos e preserva projetos sem propriedades angulares', () => {
  for (const props of [
    { type: 'static' as const },
    { interpolation: 'none' as const },
    { angularVelocity: vec(0, 0, 1) },
  ]) {
    const p = fixture('3D', props)
    const original = p.scenes[0].entities.find((e) => e.name === 'Rotor')!
    if ('angularVelocity' in props) original.active = false
    else if ('interpolation' in props) {
      delete original.collider!.interpolation
      delete original.collider!.angularDamping
    }
    const w = new World(validate(p))
    w.step()
    assert.equal(w.interpolation.packet(), undefined)
    assert.deepEqual(w.find('Rotor')!.collider, original.collider)
    w.dispose()
  }
})

test('Formato · não aceita amortecimento negativo, trava inválida ou tensor não finito', () => {
  for (const change of [
    { angularDamping: -1 },
    { rotationLocks: 8 },
    { inertiaTensor: [1, 2, Infinity] },
    { angularVelocity: [NaN, 2, 1] },
    { maxAngularVelocity: -1 },
    { interpolation: 'smooth' },
  ]) {
    const p = fixture('2D')
    Object.assign(p.scenes[0].entities.find((e) => e.name === 'Rotor')!.collider!, change)
    assert.throws(() => validate(p))
  }
})
