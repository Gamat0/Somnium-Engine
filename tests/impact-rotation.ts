// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Kernel } from '../engine/kernel'
import { entity, part, vec } from '../engine/model'
import type { Entity, Vec } from '../engine/model'

type Body = NonNullable<Entity['collider']>
const dt = 1 / 120
const gravity = -9.81

function body(position: Vec, options: Partial<Body> = {}) {
  return entity('Corpo', {
    position,
    collider: part('collider', { type: 'dynamic', angularDamping: 0, ...options }),
  })
}

function floor(friction: number) {
  return body(vec(0, -0.5), { type: 'static', size: vec(30, 1, 30), friction })
}

function spin(e: Entity) {
  return e.collider!.angularVelocity ?? vec()
}

function near(actual: number, expected: number, tolerance = 1e-5) {
  assert.ok(Math.abs(actual - expected) <= tolerance, `${actual} ≠ ${expected} (±${tolerance})`)
}

for (const d of [2, 3]) {
  test(`Impacto ${d}D · queda livre, face plana e quinas espelhadas com e sem atrito`, (t) => {
    const k = new Kernel()
    t.after(() => k.dispose())
    function drop(angle: number, friction: number, rotationLocks = 0) {
      const box = body(vec(0, 1.5), { gravity: 1, friction, rotationLocks })
      box.rotation[2] = angle
      const scene = [floor(friction), box]
      if (angle < 0) scene.reverse()
      const v = box.collider!.velocity
      for (let i = 0; i < 120; i++) {
        const incoming = v[1] + dt * gravity
        const pairs = new Set<string>()
        k.step(scene, d, dt, gravity, new Set(), pairs)
        if (v[1] > incoming + 0.01) {
          assert.ok(i > 0 && pairs.size === 1, 'o chão precisa produzir o impulso')
          // Momento principal mL²/6 para a caixa quadrada ou cúbica unitária.
          const squared = Math.hypot(...v) ** 2 + Math.hypot(...spin(box)) ** 2 / 6
          assert.ok(squared <= incoming ** 2 * 1.01, 'o impacto passivo não deve criar energia')
          return spin(box)
        }
        near(Math.hypot(...spin(box)), 0)
        near(box.rotation[2], angle)
      }
      assert.fail('a caixa atravessou o chão')
    }
    for (const friction of [0, 0.6]) {
      near(Math.hypot(...drop(0, friction)), 0)
      // Uma inclinação de 0,02° ainda deixa uma quina acima do piso.
      // O contato precisa fechar essa folga mesmo com a ordem invertida.
      assert.ok(drop(0.02, friction)[2] < -0.001)
      assert.ok(drop(-0.02, friction)[2] > 0.001)
      const left = drop(25, friction)
      const right = drop(-25, friction)
      assert.ok(left[2] < -0.01 && right[2] > 0.01, 'a força deve girar o corpo para a face de apoio')
      near(left[2], -right[2], 0.001)
      near(Math.hypot(left[0], left[1], right[0], right[1]), 0, 0.001)
    }
    near(Math.hypot(...drop(25, 0.6, 4)), 0)
  })

  test(`Impacto ${d}D · massas diferentes, momento linear e angular, pivô e inércia`, (t) => {
    const k = new Kernel()
    t.after(() => k.dispose())
    // A esfera chega perpendicular à face e meio metro acima do centro.
    // Sem atrito, a linha de ação cruza a esfera e só o alvo recebe torque.
    function strike(side: number, options: Partial<Body> = {}) {
      const shot = body(vec(-1.6 * side, 0.5), {
        shape: 'sphere',
        size: vec(0.5, 0.5, 0.5),
        velocity: vec(3 * side),
        mass: 1.5,
        bounce: 0.25,
      })
      const target = body(vec(), { mass: 3, size: vec(2, 2, 2), bounce: 0.25, ...options })
      const scene = side > 0 ? [shot, target] : [target, shot]
      const a = shot.collider!
      const b = target.collider!
      const momentum = a.mass * a.velocity[0]
      const energy = (a.mass * a.velocity[0] ** 2) / 2
      for (let i = 0; i < 60 && !b.velocity[0]; ++i) k.step(scene, d, dt, 0, new Set(), new Set())
      const impulse = b.mass * b.velocity[0]
      assert.ok(side * impulse > 0, 'o alvo deve receber o impulso no sentido da colisão')
      near(a.mass * a.velocity[0] + impulse, momentum, 0.0001)
      near(Math.hypot(...spin(shot)), 0, 0.0001)
      const omega = spin(target)[2]
      if (!b.rotationLocks) {
        const inertia = b.inertiaTensor?.[2] ?? (b.mass * (2 ** 2 + 2 ** 2)) / 12
        const lever = 0.5 - (b.centerOfMass?.[1] ?? 0)
        // ΔL = r × J. A margem cobre correções de posição em contatos discretos.
        near(inertia * omega, -lever * impulse, 0.01)
        const after =
          (a.mass * Math.hypot(...a.velocity) ** 2 +
            b.mass * Math.hypot(...b.velocity) ** 2 +
            inertia * omega ** 2) /
          2
        assert.ok(after <= energy * 1.01, 'a transferência de momento não deve amplificar a energia')
      }
      return omega
    }
    const regular = strike(1)
    assert.ok(regular < 0)
    near(regular, -strike(-1), 0.001)
    const heavy = strike(1, { inertiaTensor: vec(8, 8, 8) })
    assert.ok(heavy < 0 && Math.abs(heavy) < Math.abs(regular))
    near(strike(1, { centerOfMass: vec(0, 0.5) }), 0, 0.001)
    assert.ok(strike(1, { centerOfMass: vec(0, 0.8), inertiaTensor: vec(2, 2, 2) }) > 0)
    near(strike(1, { rotationLocks: 4 }), 0)
    if (d === 3) {
      const basis = { inertiaTensor: vec(2, 3, 4), inertiaTensorRotation: vec(0, 90, 0) }
      near(strike(1, { ...basis, rotationLocks: 1 }), 0)
      assert.ok(strike(1, { ...basis, rotationLocks: 4 }) < 0, 'o eixo Z mundial permanece livre')
    }
  })

  test(`Impacto ${d}D · impulso excêntrico com limite angular zero equivale ao giro travado`, (t) => {
    const k = new Kernel()
    t.after(() => k.dispose())
    for (const continuous of [false, true]) {
      for (const offset of [-0.38, 0.38]) {
        const obstacle = body(vec(offset, -0.3), {
          type: 'static',
          shape: 'sphere',
          size: vec(0.6, 0.6, 0.6),
        })
        for (const stop of [{ maxAngularVelocity: 0 }, { rotationLocks: 7 }]) {
          const box = body(vec(0, 0.54), { velocity: vec(0, -5), bounce: 1, continuous, ...stop })
          const contacts = new Set<string>()
          let impulse = 0
          k.step([box, obstacle], d, 1 / 60, 0, new Set(), contacts, (_, __, data, i) => {
            impulse = data[i + 13]
          })
          assert.equal(contacts.size, 1)
          near(impulse, 10)
          near(box.collider!.velocity[1], 5)
          near(Math.hypot(...spin(box)), 0)
          near(box.position[1], continuous ? 0.5 + 5 / 60 - 0.04 : 0.5)
        }
      }
    }
  })

  test(`Impacto ${d}D · inclinação mínima não amplifica a separação nos eixos livres`, (t) => {
    const k = new Kernel()
    t.after(() => k.dispose())
    for (const shape of ['box', 'sphere', 'capsule'] as const) {
      for (const angle of [-0.005, 0.005]) {
        const base = floor(0)
        base.rotation[2] = angle
        const sample = body(vec(0, 0.49), { shape, locks: 2, rotationLocks: 7 })
        const pairs = new Set<string>()
        const scene = angle < 0 ? [sample, base] : [base, sample]
        k.step(scene, d, dt, 0, new Set(), pairs)
        assert.equal(pairs.size, 1)
        near(sample.position[0], 0)
        near(sample.position[1], 0.49)
        near(Math.hypot(...sample.collider!.velocity), 0)
        // Sem a trava, a correção volta a eliminar a penetração no mesmo passo.
        sample.collider!.locks = 0
        k.step(scene, d, dt, 0, new Set(), pairs)
        assert.ok(sample.position[1] >= 0.49999 && sample.position[1] <= 0.501)
      }
    }
    // Com dois corpos, repasse a separação inteira a quem pode ceder no eixo.
    const a = body(vec(0, 0.49), { locks: 2 })
    const b = body(vec(0, -0.49), { mass: 1000 })
    k.step([a, b], d, dt, 0, new Set(), new Set())
    near(a.position[1], 0.49)
    near(b.position[1], -0.51)
  })

  test(`Impacto ${d}D · plataforma cinemática não lança o corpo pelo eixo travado`, (t) => {
    const k = new Kernel()
    t.after(() => k.dispose())
    for (const shape of ['box', 'sphere', 'capsule'] as const) {
      for (const continuous of [false, true]) {
        for (const rotationLocks of [0, 7]) {
          const platform = body(vec(0, -0.5), {
            type: 'kinematic',
            velocity: vec(0, 1),
            size: vec(300, 1, 300),
          })
          platform.rotation[2] = (continuous ? 1 : -1) * (rotationLocks ? 0.005 : 0.1)
          const e = body(vec(0, 0.5), { shape, locks: 2, rotationLocks, continuous })
          const scene = continuous ? [platform, e] : [e, platform]
          for (let i = 0; i < 10; ++i) {
            const pairs = new Set<string>()
            k.step(scene, d, 1 / 60, 0, new Set(), pairs)
            assert.equal(pairs.size, 1)
            near(e.position[1], 0.5)
            near(e.collider!.velocity[1], 0)
            assert.ok(Math.abs(e.position[0]) < 0.01, 'a plataforma não pode ejetar o corpo lateralmente')
            assert.ok(Math.abs(e.collider!.velocity[0]) < 0.01)
          }
          near(platform.position[1], -0.5 + 10 / 60)
        }
      }
    }
    // Movimento imposto em um eixo livre continua transferindo velocidade.
    const floor = body(vec(0, -0.5), { type: 'kinematic', velocity: vec(0, 1), size: vec(4, 1, 4) })
    const e = body(vec(0, 0.5), { locks: 1, continuous: true })
    k.step([floor, e], d, dt, 0, new Set(), new Set())
    near(e.collider!.velocity[1], 1)
    near(e.position[1], 0.5 + dt)

    // A reação fora do centro continua exercendo torque, inclusive no pivô fixo.
    for (const locks of [2, 7]) {
      for (const direction of [1, -1]) {
        const blade = body(vec(0, 0.5), { size: vec(4, 1, 1), locks, continuous: true })
        const hammer = body(vec(1.3 * direction, -0.125), {
          type: 'kinematic',
          velocity: vec(0, 1),
          size: vec(0.25, 0.25, 0.25),
        })
        k.step([blade, hammer], d, dt, 0, new Set(), new Set())
        near(blade.position[0], 0, 0.001)
        near(blade.position[1], 0.5)
        assert.ok(spin(blade)[2] * direction > 0.7)
      }
    }
  })

  test(`Impacto ${d}D · o apoio considera o centro de massa no interior e além da borda`, (t) => {
    const k = new Kernel()
    t.after(() => k.dispose())
    for (const centerOfMass of [vec(0, 0.02), vec(0.1, 0.3), vec(0.51, 0)]) {
      const platform = body(vec(0, -0.5), {
        type: 'kinematic',
        velocity: vec(0, 1),
        size: vec(300, 1, 300),
      })
      platform.rotation[2] = 0.1
      const box = body(vec(0, 0.5), { locks: 2, centerOfMass, continuous: true })
      let peak = 0
      for (let i = 0; i < 10; ++i) {
        const pairs = new Set<string>()
        k.step([box, platform], d, 1 / 60, 0, new Set(), pairs)
        assert.equal(pairs.size, 1)
        near(box.collider!.velocity[1], 0)
        assert.ok(Math.abs(box.collider!.velocity[0]) < 0.01)
        peak = Math.max(peak, Math.abs(spin(box)[2]))
      }
      if (centerOfMass[0] > 0.5) assert.ok(peak > 0.01 && peak < 0.1)
      else assert.ok(peak < 0.001)
    }
  })

  test(`Impacto ${d}D · o atrito converte deslizamento em rolamento`, (t) => {
    const k = new Kernel()
    t.after(() => k.dispose())
    for (const axis of d === 2 ? [0] : [0, 2]) {
      for (const friction of [0, 0.6]) {
        const velocity = vec()
        velocity[axis] = 3
        const ball = body(vec(0, 0.5), { shape: 'sphere', velocity, gravity: 1, friction })
        const scene = [ball, floor(friction)]
        for (let i = 0; i < 90; i++) k.step(scene, d, dt, gravity, new Set(), new Set())
        const speed = ball.collider!.velocity[axis]
        const omega = axis === 0 ? -spin(ball)[2] : spin(ball)[0]
        if (!friction) {
          near(speed, 3)
          near(Math.hypot(...spin(ball)), 0)
          continue
        }
        const radius = 0.5
        const inertia = (d === 2 ? 1 / 2 : 2 / 5) * radius ** 2
        assert.ok(speed > 0 && speed < 3 && omega > 0, 'a esfera deve avançar rolando')
        near(speed - radius * omega, 0, 0.08)
        // A reação passa pelo apoio. O momento em torno dele é conservado.
        near(radius * speed + inertia * omega, radius * 3, 0.05)
        assert.ok(speed ** 2 + inertia * omega ** 2 < 3 ** 2, 'o deslizamento dissipa energia')
      }
    }
  })
}

test('Rotação 2D · giro amortecido mantém a precisão em radianos por sessenta passos', (t) => {
  const k = new Kernel()
  t.after(() => k.dispose())
  k.maxTranslationSpeed2D = 100
  const f = Math.fround
  const advance = (angle: number, speed: number, drag: number, hz: number) => {
    const rotor = body(vec(), {
      shape: 'sphere',
      angularVelocity: vec(0, 0, f(f(speed) * f(Math.PI / 180))),
      angularDamping: f(drag),
    })
    rotor.rotation[2] = angle
    for (let i = 0; i < 60; ++i) k.step([rotor], 2, f(1 / hz), 0, new Set(), new Set())
    return f(rotor.rotation[2])
  }
  assert.equal(advance(-43, 30.02, 0.43, 60), f(-18.670301))
  assert.equal(advance(0, -66.29, 8, 50), f(-8.285127))
})
