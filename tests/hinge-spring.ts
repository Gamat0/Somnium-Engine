// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Kernel } from '../engine/kernel'
import { entity, part, project, validate, vec, type Entity } from '../engine/model'
import { world } from './managed'

type Joint = NonNullable<NonNullable<Entity['collider']>['joint']>
const dt = 1 / 60
const rad = Math.PI / 180

function pivot(options: Partial<Joint> = {}): Joint {
  return {
    kind: 'hinge',
    anchor: vec(),
    target: '',
    connected: false,
    axis: vec(0, 0, 1),
    distance: 0,
    stiffness: 0,
    damper: 0,
    spring: true,
    springStrength: 24,
    springDamper: 4,
    springTarget: 30,
    ...options,
  }
}

function body(inertia: number, joint?: Joint, start = 0, speed = 0) {
  return entity('Mola', {
    rotation: vec(0, 0, start),
    collider: part('collider', {
      type: 'dynamic',
      gravity: 0,
      mass: 2,
      angularDamping: 0,
      angularVelocity: vec(0, 0, speed),
      inertiaTensor: vec(inertia, inertia, inertia),
      joint,
    }),
  })
}

function step(k: Kernel, bodies: Entity[], d = 3) {
  k.step(bodies, d, dt, 0, new Set(), new Set())
}

function near(actual: number, expected: number, tolerance: number, message: string) {
  assert.ok(
    Math.abs(actual - expected) <= tolerance,
    `${message} · ${actual} fora de ${expected} ± ${tolerance}`,
  )
}

// J, montagem, alvo, rigidez, amortecimento, giro inicial, aceleração,
// batentes, motor, mola, torque máximo. Os ângulos de entrada são em graus.
// prettier-ignore
const cases: [string, number[]][] = [
  ['bothLimit', [2, 30, 60, 24, 4, 0, 0, 1, 1, 1, 100]],
  ['dampedAccel2', [2, 30, 30, 24, 4, 0, 1, 0, 0, 1, 100]],
  ['dampedAccel4', [4, 30, 30, 24, 4, 0, 1, 0, 0, 1, 100]],
  ['dampedForce2', [2, 30, 30, 24, 4, 0, 0, 0, 0, 1, 100]],
  ['dampedForce4', [4, 30, 30, 24, 4, 0, 0, 0, 0, 1, 100]],
  ['frictionOnly', [2, 30, 0, 0, 4, 1, 0, 0, 0, 1, 100]],
  ['holdAccel', [5, 12, -52, 13, 3, 0.7, 1, 0, 0, 1, 100]],
  ['holdForce', [3, -37, 75, 41, 7, -0.3, 0, 0, 0, 1, 100]],
  ['holdLarge', [4, -75, 125, 17, 6, 0.2, 0, 0, 0, 1, 100]],
  ['holdSmall', [1, 53, 4, 35, 10, -0.1, 0, 0, 0, 1, 100]],
  ['limit', [2, 30, 60, 24, 4, 0, 0, 1, 0, 1, 100]],
  ['limitAccel', [2, 30, 60, 24, 4, 0, 1, 1, 0, 1, 100]],
  ['limitNegative', [2, -20, -60, 24, 4, 0, 1, 1, 0, 1, 100]],
  ['motorLast', [2, 30, 30, 24, 4, 0, 0, 0, 1, 1, 100]],
  ['motorLastAccel', [2, 30, 30, 24, 4, 0, 1, 0, 1, 1, 100]],
  ['motorOnly', [2, 30, 30, 24, 4, 0, 0, 0, 1, 0, 100]],
  ['negative', [2, -20, -30, 24, 4, 0, 0, 0, 0, 1, 100]],
  ['springLast', [2, 30, 30, 24, 4, 0, 0, 0, 1, 1, 100]],
  ['springLastAccel', [2, 30, 30, 24, 4, 0, 1, 0, 1, 1, 100]],
  ['undamped', [2, 30, 30, 24, 0, 0, 0, 0, 0, 1, 100]],
  ['weakBoth', [2, 30, 30, 24, 4, 0, 0, 0, 1, 1, 0.5]],
  ['weakMotor', [2, 30, 30, 24, 4, 0, 0, 0, 1, 0, 0.5]],
  ['zeroMotorBoth', [2, 30, 30, 24, 4, 0, 0, 0, 1, 1, 0]],
]

// Balanço de momento para um único eixo fixo. O deslocamento da mola
// corresponde à corda no círculo unitário. A força elástica e o amortecimento
// resistem ao movimento durante o próprio intervalo de integração.
function springSpeed(
  inertia: number,
  strength: number,
  damping: number,
  error: number,
  speed: number,
) {
  const impulse = dt * strength * (2 * Math.sin(error / 2))
  const resistance = dt * (damping + dt * strength)
  return (inertia * speed + impulse) / (inertia + resistance)
}

test('Mola angular · momento e pose com motor, batentes e aceleração', (t) => {
  const k = new Kernel()
  t.after(() => k.dispose())
  for (const [id, params] of cases) {
    const [
      inertia,
      start,
      springTarget,
      springStrength,
      springDamper,
      speed,
      accel,
      limits,
      motor,
      spring,
      motorTorque,
    ] = params
    const j = pivot({
      spring: !!spring,
      springTarget,
      springStrength,
      springDamper,
      useAcceleration: !!accel,
      motor: !!motor,
      motorTorque,
      motorSpeed: -90,
      limits: !!limits,
      minAngle: -15,
      maxAngle: 25,
    })
    const owner = body(inertia, j, start, speed)
    const before = structuredClone(j)
    let angle = 0
    let rate = speed
    for (let i = 1; i <= 60; ++i) {
      // Os cenários de motor partem do repouso com alvo de −90°/s.
      // Atingido um batente, somente o trecho até ele contribui ao giro.
      rate = motor
        ? Math.max(-Math.PI / 2, rate - (motorTorque * dt) / inertia)
        : springSpeed(accel ? 1 : inertia, springStrength, springDamper, springTarget * rad - angle, rate)
      if (limits) rate = Math.max((-15 * rad - angle) / dt, Math.min((25 * rad - angle) / dt, rate))
      angle += rate * dt
      step(k, [owner])
      const label = `${id} no passo ${i}`
      near(owner.rotation[2] - start, angle / rad, 0.00015, label + ' · pose')
      near(k.hinges.read(owner, undefined, j, 3).angle, angle / rad, 0.00015, label + ' · junta')
      near(owner.collider!.angularVelocity![2], rate, limits ? 0.0001 : 0.00001, label + ' · giro')
    }
    assert.deepEqual(j, before, id + ' preserva o alvo mesmo pressionando o batente')
  }
})

test('Mola angular · pivô fora do centro e ação recíproca entre corpos', (t) => {
  const k = new Kernel()
  t.after(() => k.dispose())
  const elbow = body(2, pivot({ pivot: vec(1), anchor: vec(1) }))
  step(k, [elbow])
  // Teorema dos eixos paralelos. J no pivô = 2 + 2 × 1².
  near(elbow.collider!.angularVelocity![2], springSpeed(4, 24, 4, 30 * rad, 0), 0.00001, 'inércia transportada')
  near(elbow.position[1] + Math.sin(elbow.rotation[2] * rad), 0, 0.00001, 'âncora fixa')
  for (const useAcceleration of [false, true]) {
    const b = body(4)
    const joint = pivot({ target: b.id, useAcceleration })
    const a = body(2, joint)
    step(k, [b, a])
    const inertia = useAcceleration ? 1 : 1 / (1 / 2 + 1 / 4)
    const speed = (48 * dt * Math.sin(15 * rad)) / (inertia + 4 * dt + 24 * dt * dt)
    near(k.hinges.read(a, b, joint, 3).speed * rad, speed, 1e-6, 'velocidade relativa')
    for (let i = 0; i < 120; i++) {
      step(k, [a, b])
      near(
        2 * a.collider!.angularVelocity![2] + 4 * b.collider!.angularVelocity![2],
        0,
        1e-6,
        'momento angular',
      )
    }
  }
})

test('Mola angular · ciclos, travas, eixo oblíquo, parâmetros extremos e isolamento 2D', (t) => {
  const k = new Kernel()
  t.after(() => k.dispose())
  for (const sign of [-1, 1]) {
    const j = pivot({ springTarget: 180 * sign, springStrength: 1e9, springDamper: 0 })
    const e = body(2, j)
    e.collider!.maxAngularVelocity = 3
    step(k, [e])
    near(e.collider!.angularVelocity![2], sign * 3, 1e-6, 'sentido e saturação')
    e.collider!.rotationLocks = 4
    step(k, [e])
    near(e.collider!.angularVelocity![2], 0, 1e-8, 'trava Z')
    const j2 = pivot({ spring: false, motor: true, motorSpeed: sign * 360, motorTorque: 10000 })
    const rotor = body(2, j2)
    for (let i = 0; i < 180; ++i) step(k, [rotor])
    j2.motor = false
    j2.spring = true
    rotor.collider!.angularVelocity = vec()
    step(k, [rotor])
    near(rotor.collider!.angularVelocity![2], springSpeed(2, 24, 4, 30 * rad, 0), 1e-5, 'ativar após voltas livres')
  }
  const skew = body(2, pivot({ axis: vec(1, 2, 2) }))
  step(k, [skew])
  const w = skew.collider!.angularVelocity!
  near(w[0], springSpeed(2, 24, 4, 30 * rad, 0) / 3, 1e-6, 'eixo local X')
  near(w[1], 2 * w[0], 1e-6, 'eixo local Y')
  near(w[2], 2 * w[0], 1e-6, 'eixo local Z')
  const flat = body(2, pivot())
  step(k, [flat], 2)
  near(flat.rotation[2], 0, 1e-8, 'sem mola em 2D')
})

test('C# · JointSpring pela ponte real, validação atômica, persistência e isolamento da partida', () => {
  const p = project('Retorno', '3D')
  p.scenes[0].gravity = 0
  const e = body(2, pivot({ spring: false }), 30)
  e.components = [{ id: 'controle', script: 'mola', enabled: true, values: {} }]
  p.scenes[0].entities.push(e)
  p.scripts = [
    {
      id: 'mola',
      name: 'Retorno.cs',
      code: `using UnityEngine;
public class Retorno : MonoBehaviour {
    HingeJoint h;
    int n;
    void Start() {
        h = GetComponent<HingeJoint>();
        if (h.useSpring || h.useAcceleration || h.spring.spring != 24) { Game.Lose("leitura"); return; }
        h.spring = new JointSpring {spring=24, damper=4, targetPosition=60};
        if (h.useSpring) { Game.Lose("alternância"); return; }
        try {
            h.spring = new JointSpring {spring=8, damper=-1, targetPosition=-5};
            Game.Lose("amortecimento negativo");
            return;
        } catch (System.ArgumentException) {}
        if (h.spring.spring != 24 || h.spring.damper != 4 || h.spring.targetPosition != 60) {
            Game.Lose("escrita parcial"); return;
        }
        h.limits = new JointLimits {min=-15, max=25};
        h.useLimits = true;
        h.useAcceleration = true;
        h.useSpring = true;
    }
    void LateUpdate() {
        if (++n != 60) return;
        if (h.useAcceleration && h.useSpring && Mathf.Abs(h.angle - 25) < 0.001f &&
            Mathf.Abs(h.velocity) < 0.001f && h.spring.targetPosition == 60) Game.Win();
        else Game.Lose("batente e alvo");
    }
}`,
    },
  ]
  const restored = validate(JSON.parse(JSON.stringify(p)))
  const before = structuredClone(restored.scenes[0].entities.at(-1)!.collider!.joint)
  const w = world(restored, p.start, {
    sound() {},
    stopSound() {},
    log(line, error) {
      assert.ok(!error, line)
    },
  })
  try {
    for (let i = 0; i < 65 && w.status === 'playing'; ++i) w.step()
    assert.equal(w.status, 'won', w.result)
  } finally {
    w.dispose()
  }
  assert.deepEqual(restored.scenes[0].entities.at(-1)!.collider!.joint, before)
})
