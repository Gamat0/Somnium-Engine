// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { bodyGet, bodySet, effectiveMass, massProperties } from '../engine/body-access'
import { Kernel } from '../engine/kernel'
import { entity, part, project, validate, vec } from '../engine/model'
import type { Entity } from '../engine/model'
import { raycast } from '../engine/ray'
import { world } from './managed'

const dt = 1 / 60
function near(actual: number, expected: number, eps = 1e-5) {
  assert.ok(Math.abs(actual - expected) < eps, `${actual} ≠ ${expected}`)
}

function body(options: Partial<NonNullable<Entity['collider']>> = {}) {
  return entity('Corpo', {
    collider: part('collider', { type: 'dynamic', gravity: 0, angularDamping: 0, ...options }),
  })
}

test('Rigidbody2D · dados anteriores, persistência e isolamento do modo 3D', () => {
  const p = project('Simulação', '2D')
  const e = body({ mass: 8 })
  p.scenes[0].entities.push(e)
  const old = validate(p).scenes[0].entities.find((o) => o.id === e.id)!
  assert.equal(bodyGet(old, 'simulated', '2D'), '1')
  assert.equal(bodyGet(old, 'useAutoMass', '2D'), '0')
  assert.equal(bodyGet(old, 'density', '2D'), '1')
  assert.equal(old.collider!.simulated, undefined)
  Object.assign(e.collider!, { simulated: false, useAutoMass: true, density: 3 })
  const restored = validate(JSON.parse(JSON.stringify(p))).scenes[0].entities.find((o) => o.id === e.id)!
  assert.equal(restored.collider!.mass, 8)
  assert.equal(effectiveMass(restored, '2D'), 3)
  assert.equal(effectiveMass(restored, '3D'), 8)
  assert.equal(bodyGet(restored, 'simulated', '3D'), '1')
  assert.equal(bodyGet(restored, 'simulated', '2D'), '0')
  assert.ok(!raycast(vec(-3), vec(1), [restored], 10, 2))
  assert.equal(raycast(vec(-3), vec(1), [restored], 10, 3)?.entity, restored)
  for (const density of [-1, 1000001, NaN, Infinity]) {
    e.collider!.density = density
    assert.throws(() => validate(p))
  }
})

test('Massa automática · área e inércia de caixas, círculos e cápsulas em escala', () => {
  const e = body({ mass: 7, useAutoMass: true, size: vec(2, 3, 1), density: 2 })
  const c = e.collider!
  near(effectiveMass(e, '2D'), 12)
  near(massProperties(e, '2D').moments[2], 13)
  e.scale = vec(-2, 3, 1)
  near(effectiveMass(e, '2D'), 72)
  c.shape = 'sphere'
  near(effectiveMass(e, '2D'), 8 * Math.PI)
  near(massProperties(e, '2D').moments[2], 16 * Math.PI)
  e.scale = vec(1, 1, 1)
  c.shape = 'capsule'
  for (const axis of ['x', 'y'] as const) {
    c.capsuleAxis = axis
    c.size = axis === 'x' ? vec(5, 2, 1) : vec(2, 5, 1)
    near(effectiveMass(e, '2D'), 18.28319)
    near(massProperties(e, '2D').moments[2], 27.27876)
  }
  c.size = vec(2, 1, 1)
  near(effectiveMass(e, '2D'), 2 * Math.PI)
  c.sensor = true
  near(effectiveMass(e, '2D'), 1)
  near(massProperties(e, '2D').moments[2], 1)
  c.sensor = false
  bodySet(e, 'density', vec(0), '2D')
  near(effectiveMass(e, '2D'), 1)
  near(massProperties(e, '2D').moments[2], 1)
  c.shape = 'box'
  c.size = vec(2, 3, 1)
  c.density = 1e-5
  near(effectiveMass(e, '2D'), 0.0001, 1e-9)
  near(massProperties(e, '2D').moments[2], 0.000065, 1e-9)
  c.density = 1e6
  near(effectiveMass(e, '2D'), 1e6)
  near(massProperties(e, '2D').moments[2], 6.5e6)
})

test('CapsuleCollider2D · massa e inércia em dois eixos, três raios e oito comprimentos', () => {
  const check = (actual: number, expected: number) => near(actual, expected, Math.max(1, expected) * 1e-6)
  for (const r of [0.5, 1, 2]) {
    for (const h of [0.5, 1, 2, 3, 4, 5, 8, 12]) {
      const caps = Math.PI * r ** 2
      const strip = 2 * r * h
      const mass = caps + strip
      // Convenção da cápsula 2D para densidade unitária. Os extremos
      // circulares ficam a h/2 do centro e a faixa usa (r² + h²)/12.
      const inertia = caps * (r ** 2 / 2 + (h / 2) ** 2) + (strip * (r ** 2 + h ** 2)) / 12
      for (const axis of ['x', 'y'] as const) {
        const size = axis === 'x' ? vec(2 * r + h, 2 * r, 1) : vec(2 * r, 2 * r + h, 1)
        const e = body({ useAutoMass: true, shape: 'capsule', capsuleAxis: axis, size })
        check(effectiveMass(e, '2D'), mass)
        check(massProperties(e, '2D').moments[2], inertia)
        bodySet(e, 'density', vec(2), '2D')
        check(effectiveMass(e, '2D'), 2 * mass)
        check(massProperties(e, '2D').moments[2], 2 * inertia)
        bodySet(e, 'useAutoMass', vec(), '2D')
        bodySet(e, 'mass', vec(1), '2D')
        check(massProperties(e, '2D').moments[2], inertia / mass)
      }
    }
  }
})

test('C++ · o contato reparte a correção pela massa calculada e ignora corpos suspensos', () => {
  const k = new Kernel()
  const light = body({ useAutoMass: true, density: 1, mass: 50 })
  const heavy = body({ useAutoMass: true, density: 3, mass: 50 })
  const off = body({ simulated: false, velocity: vec(10), angularVelocity: vec(0, 0, 2) })
  heavy.position[0] = 0.75
  const contacts = new Set<string>()
  const objects = [light, off, heavy]
  k.step(objects, 2, dt, 0, new Set(), contacts)
  assert.equal(contacts.size, 1)
  assert.ok(light.position[0] < 0)
  near(-light.position[0], 3 * (heavy.position[0] - 0.75))
  assert.deepEqual(off.position, vec())
  assert.deepEqual(off.rotation, vec())
  assert.equal(objects.length, 3)
  k.step([off], 3, dt, 0, new Set(), new Set())
  near(off.position[0], 10 * dt)
})

test('Junta 2D · alvo suspenso não vira âncora no mundo e volta com a mesma referência', () => {
  const k = new Kernel()
  const target = body({ simulated: false, type: 'kinematic' })
  const attached = body({
    joint: {
      kind: 'distance',
      target: target.id,
      distance: 2,
      anchor: vec(),
      stiffness: 0,
      damper: 0,
      connected: false,
    },
  })
  target.position[0] = 8
  attached.position[0] = 1
  const step = () => k.step([attached, target], 2, dt, 0, new Set(), new Set())
  step()
  near(attached.position[0], 1)
  target.collider!.simulated = true
  step()
  assert.ok(attached.position[0] > 1)
  assert.equal(attached.collider!.joint?.target, target.id)
})

function scenario(code: string, sensor = false) {
  const p = project('Suspensão', '2D')
  const e = body({ size: vec(2, 3, 1), interpolation: 'extrapolate' })
  e.components = [{ id: 'probe', script: 'probe', enabled: true, values: {} }]
  p.scenes[0].entities.push(e)
  if (sensor) p.scenes[0].entities.push(entity('Sensor', { collider: part('collider', { sensor: true }) }))
  p.scripts = [
    {
      id: 'probe',
      name: 'Ensaio.cs',
      code: `
using UnityEngine;
public class Ensaio : MonoBehaviour {
    Rigidbody2D rb;
    BoxCollider2D box;
    void Awake() {
        rb = GetComponent<Rigidbody2D>();
        box = GetComponent<BoxCollider2D>();
    }
    void Check(bool ok, string reason) {
        if (ok) return;
        Game.Lose(reason);
        throw new System.Exception(reason);
    }
    void Near(float a, float b, string reason) {
        Check(Mathf.Abs(a-b) < .001f, reason + " " + a + " esperado " + b);
    }
    ${code}
}`,
    },
  ]
  const w = world(validate(p))
  const samples: boolean[] = []
  try {
    for (let i = 0; i < 6 && w.status === 'playing'; ++i) {
      w.step()
      samples.push(w.interpolation.samples.has(e.id))
    }
    assert.equal(w.status, 'won', w.result || 'Ensaio C# incompleto')
    return samples
  } finally {
    w.dispose()
  }
}

test('Unity C# · massa automática responde à densidade, tamanho, impulso e torque no mesmo callback', () => {
  scenario(`
    void Start() {
        Check(rb.simulated && !rb.useAutoMass, "padrões");
        rb.mass = 7;
        box.density = 8;
        Near(box.density, 1, "modo manual");
        rb.useAutoMass = true;
        Near(rb.mass, 6, "área");
        box.density = 2;
        rb.mass = 19;
        Near(rb.mass, 12, "densidade");
        Near(rb.inertia, 13, "inércia");
        rb.AddForce(Vector2.right * 12, ForceMode2D.Impulse);
        rb.AddTorque(13, ForceMode2D.Impulse);
        Near(rb.linearVelocityX, 1, "impulso linear");
        Near(rb.angularVelocity, 57.29578f, "impulso angular");
        box.size = new Vector2(2, 4);
        Near(rb.mass, 16, "nova área");
        rb.useAutoMass = false;
        box.size = Vector2.one;
        Near(rb.mass, 16, "fixar massa atual");
        rb.mass = 5;
        Near(rb.mass, 5, "volta ao modo manual");
        Game.Win();
    }`)
})

test('Unity C# · suspender mantém scripts e forma, tira de consultas e não extrapola movimento', () => {
  const samples = scenario(`
    int i;
    void Start() {
        rb.useAutoMass = true;
        box.density = 2;
        rb.linearVelocity = Vector2.right;
        rb.angularVelocity = 30;
        rb.simulated = false;
        Check(!rb.simulated && GameObject.Find("Corpo") != null, "continua na cena");
        Check(box.OverlapPoint(Vector2.zero) && rb.OverlapPoint(Vector2.zero), "geometria local");
        Check(Physics2D.OverlapPoint(Vector2.zero) == null, "ponto no mundo");
        Check(Physics2D.OverlapCircleAll(Vector2.zero, 3).Length == 0, "área");
        Check(Physics2D.Raycast(new Vector2(-4,0), Vector2.right, 8).collider == null, "raio");
        Check(Physics2D.CircleCast(new Vector2(-4,0), .5f, Vector2.right, 8).collider == null, "varredura");
        rb.AddForce(Vector2.right * 12, ForceMode2D.Impulse);
        rb.AddTorque(13, ForceMode2D.Impulse);
        rb.AddForce(Vector2.right * 720);
        rb.AddTorque(780);
        Near(rb.linearVelocityX, 2, "guarda impulso");
        Near(rb.totalTorque, 780, "torque antes do passo");
    }
    void FixedUpdate() {
        if (i != 1) return;
        rb.simulated = true;
        Check(Physics2D.OverlapPoint(Vector2.zero) == box, "consulta imediata");
        Check(Physics2D.Raycast(new Vector2(-4,0), Vector2.right, 8).collider == box, "raio reativado");
    }
    void LateUpdate() {
        Near(rb.totalTorque, 0, "passo consome torque");
        Near(rb.linearVelocityX, 2, "sem força residual");
        Near(rb.angularVelocity, 87.29578f, "sem torque residual");
        if (i++ == 0) {
            Near(rb.position.x, 0, "posição suspensa");
            Near(rb.rotation, 0, "rotação suspensa");
        } else {
            Near(rb.position.x, 2f / 60, "avanço");
            Near(rb.rotation, 87.29578f / 60, "giro");
            Game.Win();
        }
    }`)
  assert.deepEqual(samples, [false, true])
})

test('Unity C# · reativar antes de simular aplica forças e torques pendentes uma vez', () => {
  scenario(`
    int i;
    void Start() {
        rb.useAutoMass = true;
        rb.simulated = false;
        rb.AddForce(Vector2.right * 120);
        rb.AddForce(Vector2.right * 240);
        rb.AddTorque(390);
        rb.simulated = true;
    }
    void LateUpdate() {
        Near(rb.linearVelocityX, 1, "força");
        Near(rb.angularVelocity, 57.29578f, "torque");
        if (++i == 2) Game.Win();
    }`)
})

test('Unity C# · desligar e religar em contato encerra o par e cria nova entrada', () => {
  scenario(
    `
    int steps, enter, exit;
    void OnTriggerEnter2D(Collider2D other) { enter++; }
    void OnTriggerExit2D(Collider2D other) { exit++; }
    void OnTriggerStay2D(Collider2D other) { Game.Lose("contato antigo"); }
    void FixedUpdate() {
        if (steps == 1) rb.simulated = false;
        if (steps == 3) rb.simulated = true;
    }
    void LateUpdate() {
        steps++;
        Check(enter == (steps < 4 ? 1 : 2), "entradas " + enter);
        Check(exit == (steps < 2 ? 0 : 1), "saídas " + exit);
        if (steps == 4) Game.Win();
    }`,
    true,
  )
})
