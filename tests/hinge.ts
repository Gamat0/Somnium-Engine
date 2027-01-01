// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { orientation, rotate } from '../engine/angular-math'
import { Kernel } from '../engine/kernel'
import { entity, part, vec, type Entity, type Vec } from '../engine/model'

type Body = NonNullable<Entity['collider']>
type Hinge = NonNullable<Body['joint']>
const rad = Math.PI / 180
const dt = 1 / 60
function near(value: number, expected: number, tolerance = 1e-5) {
  assert.ok(Math.abs(value - expected) <= tolerance, `${value} ≠ ${expected} (±${tolerance})`)
}
function hinge(fields: Partial<Hinge> = {}): Hinge {
  return {
    kind: 'hinge',
    target: '',
    pivot: vec(),
    anchor: vec(),
    axis: vec(0, 0, 1),
    distance: 0,
    stiffness: 0,
    damper: 0,
    connected: false,
    ...fields,
  }
}
function body(props: Partial<Body> = {}) {
  return entity('Rotor', {
    collider: part('collider', {
      type: 'dynamic',
      mass: 2,
      angularDamping: 0,
      inertiaTensor: vec(1, 1, 1),
      ...props,
    }),
  })
}
function omega(e: Entity) {
  return e.collider!.angularVelocity ?? vec()
}
function point(e: Entity, p: Vec) {
  const local = vec(p[0] * e.scale[0], p[1] * e.scale[1], p[2] * e.scale[2])
  const r = rotate(orientation(e.rotation), local)
  return vec(r[0] + e.position[0], r[1] + e.position[1], r[2] + e.position[2])
}
function gap(a: Vec, b: Vec) {
  return Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2])
}
function advance(k: Kernel, bodies: Entity[], d: number, n = 1, gravity = 0) {
  const pairs = new Set<string>()
  for (let i = 0; i < n; ++i) k.step(bodies, d, dt, gravity, new Set(), pairs)
  return pairs
}

for (const d of [2, 3]) {
  const sign = d === 2 ? -1 : 1
  test(`Dobradiça ${d}D · orçamento de torque, dois corpos, reação e velocidade relativa`, (t) => {
    const k = new Kernel()
    t.after(() => k.dispose())
    for (const direction of [1, -1]) {
      const b = body({ inertiaTensor: vec(3, 3, 3) })
      const j = hinge({ target: b.id, motor: true, motorTorque: 3, motorSpeed: 90 * direction })
      const a = body({ joint: j })
      const order = direction === 1 ? [a, b] : [b, a]
      const initial = JSON.stringify(j)
      assert.equal(advance(k, order, d).size, 0, 'o vínculo exclui colisão entre os volumes conectados')
      // Um único impulso de 3 N·m × 1/60 s. O alvo recebe o oposto.
      near(omega(a)[2], sign * direction * 0.05, 1e-7)
      near(omega(b)[2], (-sign * direction * 0.05) / 3, 1e-7)
      // O impulso de cada passo aumenta a velocidade relativa em 1/15 rad/s.
      // Inverta o motor na segunda passagem para verificar a simetria.
      advance(k, order, d, 22)
      assert.ok(Math.abs(k.hinges.read(a, b, j, d).speed) < 89.99)
      advance(k, order, d)
      const target = 90 * rad
      near(omega(a)[2], sign * direction * target * 0.75)
      near(omega(b)[2], -sign * direction * target * 0.25)
      // Soma das 23 velocidades em progressão aritmética e do 24º passo limitado.
      const turn = (((23 * 24) / 2 / 15 + target) * dt) / rad
      near(k.hinges.read(a, b, j, d).angle, direction * turn, 0.0001)
      near(k.hinges.read(a, b, j, d).speed, 90 * direction)
      advance(k, order, d, 36)
      near(omega(a)[2] + 3 * omega(b)[2], 0)
      near(k.hinges.read(a, b, j, d).speed, 90 * direction)
      assert.equal(JSON.stringify(j), initial, 'a referência angular é temporária')
    }
  })

  test(`Dobradiça ${d}D · zero de montagem, inversão e extremos equivalentes a ±180°`, (t) => {
    const k = new Kernel()
    t.after(() => k.dispose())
    for (const [minAngle, maxAngle] of [
      [-18, 30],
      [-180, 180],
      [0, 0],
    ]) {
      const j = hinge({ limits: true, minAngle, maxAngle, motor: true, motorSpeed: 120, motorTorque: 300 })
      const a = body({ joint: j })
      a.rotation[2] = 173
      for (const end of [maxAngle, minAngle, maxAngle]) {
        j.motorSpeed = end === minAngle ? -120 : 120
        advance(k, [a], d, 195)
        near(a.rotation[2], 173 + sign * end, 0.0001)
        near(k.hinges.read(a, undefined, j, d).angle, end, 0.0001)
        near(omega(a)[2], 0)
      }
    }
  })

  test(`Dobradiça ${d}D · chegada ao batente, impulso passivo e giro em voltas completas`, (t) => {
    const k = new Kernel()
    t.after(() => k.dispose())
    const j = hinge({ limits: true, minAngle: -18, maxAngle: 30 })
    const a = body({ joint: j, angularVelocity: vec(0, 0, sign * 120 * rad) })
    advance(k, [a], d, 15)
    near(k.hinges.read(a, undefined, j, d).angle, 30)
    near(k.hinges.read(a, undefined, j, d).speed, 120, 0.001)
    advance(k, [a], d)
    near(omega(a)[2], 0)
    j.limits = false
    a.collider!.angularVelocity = vec(0, 0, sign * 720 * rad)
    advance(k, [a], d, 120)
    near(k.hinges.read(a, undefined, j, d).angle, 1470, 0.001)
    // 1782° equivale a -18°, já dentro do intervalo. Ativar os batentes
    // não pode transportar o braço à extremidade oposta (+30°).
    advance(k, [a], d, 26)
    a.collider!.angularVelocity = vec()
    j.limits = true
    advance(k, [a], d)
    near(k.hinges.read(a, undefined, j, d).angle, -18, 0.001)
  })

  test(`Dobradiça ${d}D · gravidade, pivô escalado, deslocamento do volume e centro de massa`, (t) => {
    const k = new Kernel()
    t.after(() => k.dispose())
    const j = hinge({ pivot: vec(-0.5) })
    const a = body({ joint: j, offset: vec(0.3), centerOfMass: vec(), gravity: 1 })
    a.scale[0] = 2
    a.position[0] = 1
    advance(k, [a], d, 1, -9.81)
    // I no pivô = Izz + m r² = 3. O torque é -2 × 9,81 N·m.
    near(omega(a)[2], (-2 * 9.81 * dt) / 3, 1e-5)
    for (let i = 0; i < 240; i++) {
      advance(k, [a], d, 1, -9.81)
      near(gap(point(a, j.pivot!), j.anchor), 0, 2e-5)
    }
  })

  test(`Dobradiça ${d}D · travas, motor sem torque, eixo congelado e alvo ausente`, (t) => {
    const k = new Kernel()
    t.after(() => k.dispose())
    for (const restriction of [{ rotationLocks: 4 }, { locks: 3 }, { maxAngularVelocity: 0 }, {}]) {
      const j = hinge({ motor: true, motorSpeed: 120, motorTorque: 50, pivot: vec(-1) })
      if (!Object.keys(restriction).length) j.motorTorque = 0
      const a = body({ joint: j, ...restriction })
      a.position[0] = 1
      advance(k, [a], d, 10)
      near(Math.hypot(...omega(a)), 0)
      near(gap(a.position, vec(1)), 0)
      near(a.rotation[2], 0)
    }
    const b = body({ type: 'kinematic', velocity: vec(0, 0.6) })
    const j = hinge({ target: b.id, anchor: vec(1), pivot: vec(-1) })
    const a = body({ joint: j, velocity: vec(1) })
    advance(k, [a], d, 3)
    near(a.position[0], 3 * dt)
    a.position[0] = 2
    advance(k, [b, a], d, 90)
    near(gap(point(a, j.pivot!), point(b, j.anchor)), 0, 2e-5)
  })

  test(`Dobradiça ${d}D · impulso tangencial no braço de um metro`, (t) => {
    const k = new Kernel()
    t.after(() => k.dispose())
    const j = hinge({ pivot: vec(-1), motor: true, motorSpeed: 90, motorTorque: d === 2 ? 3 : 12 })
    const a = body({ joint: j, inertiaTensor: d === 2 ? vec(1, 1, 1) : vec(2, 2, 2) })
    a.position = vec(3, 2)
    a.rotation[2] = 30
    j.anchor = point(a, j.pivot!)
    const steps = d === 2 ? 60 : 24
    advance(k, [a], d, steps)
    near(gap(point(a, j.pivot!), j.anchor), 0, 2e-6)
    // Braço unitário e massa 2. A parte orbital do momento é projetada
    // na nova tangente a cada passo. O desvio tangencial ao fechar o arco
    // é a diferença entre as projeções do deslocamento reto e da corda.
    const inertia = d === 2 ? 1 : 2
    const torque = d === 2 ? 3 : 12
    let rate = 0
    let angle = 0
    for (let n = 0; n < steps; n++) {
      const momentum = (inertia + 2 * Math.cos(rate * dt)) * rate
      rate = (momentum + torque * dt) / (inertia + 2)
      const arc = rate * dt
      angle += arc + (2 * (arc * Math.cos(arc) - Math.sin(arc))) / (inertia + 2)
    }
    near(a.rotation[2], 30 + (sign * angle) / rad, 0.0002)
    near(omega(a)[2], sign * rate, d === 2 ? 0.0002 * rad : 0.00001)
  })
}

test('Dobradiça 3D · eixo oblíquo, orientação inicial e tensor principal girado', (t) => {
  const k = new Kernel()
  t.after(() => k.dispose())
  const axis = vec(1, 2, 1)
  const j = hinge({ motor: true, motorSpeed: 90, motorTorque: 150, pivot: vec(-1, 0.4, 0.2), axis })
  const a = body({ joint: j, inertiaTensor: vec(1, 3, 4), inertiaTensorRotation: vec(-15, 12, 65) })
  a.rotation = vec(28, 81, -154)
  j.anchor = point(a, j.pivot!)
  const before = rotate(orientation(a.rotation), axis)
  for (let i = 0; i < 240; ++i) {
    advance(k, [a], 3)
    near(gap(point(a, j.pivot!), j.anchor), 0, 2e-5)
    near(gap(rotate(orientation(a.rotation), axis), before), 0, 2e-5)
  }
  near(k.hinges.read(a, undefined, j, 3).speed, 90, 0.001)
})

test('Dobradiça 3D · giro livre acelera no sentido pedido e evita frear por excesso de velocidade', (t) => {
  const k = new Kernel()
  t.after(() => k.dispose())
  for (const direction of [-1, 1]) {
    const j = hinge({ motor: true, motorSpeed: direction * 90, motorTorque: 12, freeSpin: true })
    const a = body({ joint: j, angularVelocity: vec(0, 0, direction * Math.PI), inertiaTensor: vec(2, 2, 2) })
    advance(k, [a], 3, 6)
    near(omega(a)[2], direction * Math.PI)
    j.freeSpin = false
    advance(k, [a], 3)
    near(omega(a)[2], direction * (Math.PI - 0.1))
    j.freeSpin = true
    j.motorSpeed = -90 * direction
    advance(k, [a], 3)
    near(omega(a)[2], direction * (Math.PI - 0.2))
  }
})
