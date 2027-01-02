// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Kernel } from '../engine/kernel'
import { entity, part, project, validate, vec, type Vec } from '../engine/model'
import { world } from './managed'

function near(x: number, y: number) {
  assert.ok(Math.abs(x - y) <= 1e-5 + 1e-6 * Math.abs(y), `${x} ≠ ${y}`)
}

function check(v: Vec, x: number, y: number) {
  near(v[0], x)
  near(v[1], y)
}

function body(velocity: Vec, type: 'dynamic' | 'kinematic' = 'dynamic') {
  return entity('Corpo', {
    collider: part('collider', { type, velocity, gravity: 1, size: vec(0.2, 0.2, 1) }),
  })
}

test('Limite 2D · restringe a distância do passo inteiro depois dos eixos livres e do arrasto', (t) => {
  const k = new Kernel()
  t.after(() => k.dispose())
  const advance = (e: ReturnType<typeof body>, dt: number, d = 2, gy = 0) =>
    k.step([e], d, dt, gy, new Set(), new Set())
  k.maxTranslationSpeed2D = 2
  for (const type of ['dynamic', 'kinematic'] as const) {
    for (const continuous of [false, true]) {
      const e = body(vec(60, 80), type)
      e.collider!.continuous = continuous
      advance(e, 0.04)
      check(e.position, 1.2, 1.6)
      check(e.collider!.velocity, 30, 40)
    }
  }
  const split = body(vec(60, 80))
  advance(split, 0.02)
  advance(split, 0.02)
  check(split.position, 2.4, 3.2)
  const x = body(vec(60, 80))
  x.collider!.locks = 1
  advance(x, 0.04)
  check(x.collider!.velocity, 0, 50)
  const y = body(vec(40, 80))
  y.collider!.locks = 2
  advance(y, 0.04)
  check(y.collider!.velocity, 40, 0)
  const damped = body(vec(60, 80))
  damped.collider!.drag = 75
  advance(damped, 0.04)
  check(damped.collider!.velocity, 15, 20)
  const gravity = body(vec())
  k.gravityX = 1500
  advance(gravity, 0.04, 2, 2000)
  check(gravity.collider!.velocity, 30, 40)
  k.gravityX = 0
  const braking = body(vec(0, 100))
  advance(braking, 0.04)
  advance(braking, 0.04, 2, -500)
  check(braking.collider!.velocity, 0, 30)
  check(braking.position, 0, 3.2)
  const spatial = body(vec(60, 80))
  advance(spatial, 0.04, 3)
  check(spatial.collider!.velocity, 60, 80)
  const motionless = body(vec(60, 80))
  advance(motionless, 0)
  check(motionless.position, 0, 0)
  check(motionless.collider!.velocity, 60, 80)
})

test('Limite 2D · projeto salvo, cena anterior, troca em execução e isolamento', (t) => {
  const p = project('Limite', '2D')
  const scene = p.scenes[0]
  scene.gravity = 0
  assert.equal(scene.maxTranslationSpeed2D, 100)
  scene.entities.push(body(vec(90, 120)))
  scene.maxTranslationSpeed2D = 1
  const saved = validate(JSON.parse(JSON.stringify(p)))
  const a = world(saved)
  t.after(() => a.dispose())
  delete scene.maxTranslationSpeed2D
  const old = world(validate(p))
  t.after(() => old.dispose())
  assert.equal(old.managedCall('maxTranslationSpeed', '', '2', 0, 0, 0), '')
  a.step()
  old.step()
  check(a.find('Corpo')!.position, 0.6, 0.8)
  check(old.find('Corpo')!.position, 1.5, 2)
  a.managedCall('setMaxTranslationSpeed', '', '2', 0.5, 0, 0)
  a.step()
  check(a.find('Corpo')!.position, 0.9, 1.2)
  assert.equal(saved.scenes[0].maxTranslationSpeed2D, 1)
  a.restart()
  assert.equal(a.managedCall('maxTranslationSpeed', '', '2', 0, 0, 0), '1')
  const legacy = old.find('Corpo')!
  old.managedCall('movePosition', legacy.id, '', -9, 3, 0)
  check(legacy.position, -9, 3)
})

test('Limite 2D · o último destino prevalece, um teleporte cancela o pedido e o arrasto permanece', (t) => {
  const p = project('Destinos', '2D')
  const scene = p.scenes[0]
  scene.gravity = 0
  scene.maxTranslationSpeed2D = 1
  const initial = body(vec(), 'kinematic')
  initial.collider!.drag = 35
  scene.entities.push(initial)
  const w = world(validate(p))
  t.after(() => w.dispose())
  const e = w.find('Corpo')!
  const move = (x: number, y: number) => w.managedCall('movePosition', e.id, '', x, y, 0)
  move(9, 0)
  move(0, -3)
  check(e.position, 0, 0)
  w.step()
  check(e.position, 0, -1)
  check(e.collider!.velocity, 0, 0)
  assert.equal(e.collider!.drag, 35)
  move(6, 7)
  w.managedCall('setPosition', e.id, '', 2, 3, 0)
  w.step()
  check(e.position, 2, 3)
  move(8, 7)
  move(2.5, 3)
  w.step()
  check(e.position, 2.5, 3)
})

test('Limite 2D · um destino distante ainda encontra uma parede por CCD', (t) => {
  const p = project('Parede', '2D')
  const scene = p.scenes[0]
  scene.gravity = 0
  scene.maxTranslationSpeed2D = 8
  const initial = body(vec())
  initial.collider!.continuous = true
  scene.entities.push(
    initial,
    entity('Parede', {
      position: vec(2, 0),
      collider: part('collider', { type: 'static', size: vec(0.1, 4, 1) }),
    }),
  )
  const w = world(validate(p))
  t.after(() => w.dispose())
  const e = w.find('Corpo')!
  w.managedCall('movePosition', e.id, '', 20, 0, 0)
  w.step()
  assert.ok(e.position[0] > 1.8 && e.position[0] < 1.9, String(e.position))
  check(e.collider!.velocity, 0, 0)
})

test('Limite 2D · a ponte C# ajusta o teto e consome um destino com velocidade sobrescrita', (t) => {
  const p = project('Teto', '2D')
  const e = body(vec())
  e.components = [{ id: 'c', script: 's', enabled: true, values: {} }]
  p.scenes[0].gravity = 0
  p.scenes[0].entities.push(e)
  p.scripts = [
    {
      id: 's',
      name: 'Teto.cs',
      code: `
using UnityEngine;
public class Teto : MonoBehaviour {
    Rigidbody2D rb;
    int phase;
    void Check(bool ok, string reason) {
        if (ok) return;
        Game.Lose(reason);
        throw new System.Exception(reason);
    }
    void Start() {
        rb = GetComponent<Rigidbody2D>();
        Check(Physics2D.maxTranslationSpeed == 100, "valor inicial");
        Physics2D.maxTranslationSpeed = -2;
        Check(Physics2D.maxTranslationSpeed == .0001f, "mínimo");
        Physics2D.maxTranslationSpeed = 0;
        Check(Physics2D.maxTranslationSpeed == .0001f, "zero");
        Physics2D.maxTranslationSpeed = float.PositiveInfinity;
        Check(float.IsPositiveInfinity(Physics2D.maxTranslationSpeed), "sem teto");
        rb.linearVelocity = new Vector2(180, 240);
    }
    void FixedUpdate() {
        if (phase == 0) Physics2D.maxTranslationSpeed = 2.5f;
    }
    void LateUpdate() {
        if (phase++ == 0) {
            Check(Vector2.Distance(rb.position, new Vector2(1.5f, 2)) < .0001f, "posição");
            Check(Vector2.Distance(rb.linearVelocity, new Vector2(90,120)) < .001f, "velocidade");
            rb.linearDamping = 90;
            rb.MovePosition(new Vector2(4.5f, 6));
            return;
        }
        Check(Vector2.Distance(rb.position, new Vector2(3,4)) < .0001f, "destino");
        Check(rb.linearVelocity == Vector2.zero, "velocidade temporária");
        if (phase == 3) Game.Win();
    }
}`,
    },
  ]
  const w = world(validate(p))
  t.after(() => w.dispose())
  w.step()
  assert.equal(w.status, 'playing', w.result)
  // A velocidade após o pedido prevalece. Sem esta atribuição o corpo
  // retoma (90, 120), coberto separadamente no ensaio de movimento.
  const live = w.find('Corpo')!
  check(live.collider!.velocity, 90, 120)
  w.managedCall('velocity', live.id, '', 0, 0, 0)
  for (let i = 1; i < 3 && w.status === 'playing'; ++i) w.step()
  assert.equal(w.status, 'won', w.result)
})

test('Limite 2D · o teto acompanha a precisão do passo e as travas antes da projeção', (t) => {
  const k = new Kernel()
  t.after(() => k.dispose())
  k.maxTranslationSpeed2D = 1
  const advance = (dt: number, locks = 0) => {
    const e = body(vec(30, 40))
    e.collider!.locks = locks
    k.step([e], 2, dt, 0, new Set(), new Set())
    return e.collider!.velocity.slice(0, 2)
  }
  assert.deepEqual(advance(0.04), [15, 20])
  const dt = Math.fround(0.04)
  assert.deepEqual(advance(dt), [Math.fround(15.000002), Math.fround(20.000002)])
  assert.deepEqual(advance(dt, 1), [0, Math.fround(25.000002)])
  assert.deepEqual(advance(dt, 2), [Math.fround(25.000002), 0])
  assert.deepEqual(advance(dt, 3), [0, 0])
})
