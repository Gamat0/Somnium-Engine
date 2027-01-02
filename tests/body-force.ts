// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { entity, part, project, validate, vec } from '../engine/model'
import { Kernel } from '../engine/kernel'
import { Forces } from '../engine/force'
import type { Project } from '../engine/model'
import type { World } from '../engine/world'

export function testBodyForce(world: (p: Project) => World) {
  test('Movimento 3D · forças e gravidade antecedem o arrasto e o limite vetorial', (t) => {
    const core = new Kernel()
    t.after(() => core.dispose())
    const forces = new Forces()
    const dt = 1 / 40
    core.gravityX = 10
    core.gravityZ = 5
    for (const tiny of [false, true]) {
      for (const limit of [0, -0, 3, 4, undefined]) {
        const e = entity('Teste', {
          collider: part('collider', {
            type: 'dynamic',
            velocity: vec(2.75, 3.5, -0.125),
            gravity: 1,
            drag: 10,
            maxLinearVelocity: limit,
            size: tiny ? vec(0.02, 0.02, 0.02) : vec(1, 1, 1),
          }),
        })
        forces.add(e, '3D', '2', vec(0, 1), false)
        forces.flush([e], '3D', dt)
        core.step([e], 3, dt, -20, new Set(), new Set())
        // (3, 4, 0) após o incremento. O arrasto reduz a norma de 5 para 3,75.
        const speed = Math.min(3.75, limit ?? Infinity)
        const expected = vec(0.6 * speed, 0.8 * speed, 0)
        for (let i = 0; i < 3; i++) {
          assert.ok(Math.abs(e.collider!.velocity[i] - expected[i]) < 1e-5)
          assert.ok(Math.abs(e.position[i] - expected[i] * dt) < 1e-6)
        }
      }
    }
  })

  test('Movimento 3D · o contato usa a velocidade amortecida e preserva o rebote', (t) => {
    const core = new Kernel()
    t.after(() => core.dispose())
    const floor = entity('Piso', {
      position: vec(0, -0.5),
      collider: part('collider', { type: 'static', size: vec(8, 1, 8) }),
    })
    for (const continuous of [false, true]) {
      for (const gap of [0.09, 0.11]) {
        const box = entity('Caixa', {
          position: vec(0, 0.5 + gap),
          collider: part('collider', {
            type: 'dynamic',
            velocity: vec(0, -3),
            gravity: 1,
            drag: 5,
            bounce: 1,
            continuous,
          }),
        })
        const pairs = new Set<string>()
        core.step([box, floor], 3, 0.04, -10, new Set(), pairs)
        // A queda livre alcança 0,1088 m neste passo.
        const touches = gap < 0.1088
        assert.equal(pairs.size, Number(touches))
        assert.ok(Math.abs(box.collider!.velocity[1] - (touches ? 2.72 : -2.72)) < 1e-5)
      }
    }
  })

  function run(mode: '2D' | '3D', code: string, unity = true) {
    const p = project('Forças ' + mode, mode)
    p.scenes[0].gravity = 0
    p.scenes[0].entities.push(
      entity('Corpo', {
        collider: part('collider', { type: 'dynamic', mass: 2 }),
        components: [{ id: 'body', script: 'force', enabled: true, values: {} }],
      }),
    )
    const type = mode === '2D' ? 'Rigidbody2D' : 'Rigidbody'
    p.scripts = [
      {
        id: 'force',
        name: 'Forcas.cs',
        code: `
using ${unity ? 'UnityEngine' : 'Somnium'};
public class Forcas : ${unity ? 'MonoBehaviour' : 'SomniumBehaviour'} {
    ${type} rb;
    void Awake() { rb = GetComponent<${type}>(); }
    void Check(bool ok, string message) {
        if (ok) return;
        Game.Lose(message);
        throw new System.Exception(message);
    }
    void Near(Vector3 actual, Vector3 expected, string label) {
        Check(Vector3.Distance(actual, expected) < .001f, label + " " + actual);
    }
    ${code}
}`,
      },
    ]
    const w = world(validate(p))
    try {
      for (let i = 0; i < 3 && w.status === 'playing'; ++i) w.step()
      assert.equal(w.status, 'won', w.result || 'O ensaio de forças não terminou.')
    } finally {
      w.dispose()
    }
  }

  test('Unity C# · força equivalente 3D, quatro modos, passo e massa variáveis', () => {
    run(
      '3D',
      `
    void Start() {
        rb.AddForce(Vector3.right * 10);
        rb.AddForce(0, 3, 0, ForceMode.Acceleration);
        rb.AddForce(new Vector3(0, 0, 4), ForceMode.Impulse);
        rb.AddForce(Vector3.right, ForceMode.VelocityChange);
        Near(rb.linearVelocity, Vector3.zero, "antes da simulação");
        Near(rb.GetAccumulatedForce(step: .02f), new Vector3(110, 6, 200), "20 ms");
        Near(rb.GetAccumulatedForce(.04f), new Vector3(60, 6, 100), "40 ms");
        rb.mass = 4;
        Near(rb.GetAccumulatedForce(.02f), new Vector3(220, 12, 400), "nova massa");
        Near(rb.GetAccumulatedForce(), new Vector3(260, 12, 480), "passo da Somnium");
    }
    void LateUpdate() {
        Near(rb.linearVelocity, new Vector3(1 + 5 * Time.fixedDeltaTime, 3 * Time.fixedDeltaTime, 2), "velocidade");
        Near(rb.GetAccumulatedForce(), Vector3.zero, "consumo");
        if (Time.frameCount == 2) Game.Win();
    }`,
    )
  })

  test('Unity C# · limite de velocidade 3D, força local e limpeza', () => {
    run(
      '3D',
      `
    void Start() {
        Check(rb.maxLinearVelocity == 1e16f, "limite inicial");
        rb.rotation = Quaternion.Euler(0, 0, 90);
        rb.AddRelativeForce(2, 0, 0);
        Near(rb.GetAccumulatedForce(), Vector3.up * 2, "eixo local");
        rb.ClearForce();
        Near(rb.GetAccumulatedForce(), Vector3.zero, "limpeza");
        rb.AddForce(force: Vector3.right);
        rb.isKinematic = true;
        rb.AddForce(Vector3.up);
        rb.isKinematic = false;
        Near(rb.GetAccumulatedForce(), Vector3.zero, "cinemático");
        bool rejected = false;
        try { rb.GetAccumulatedForce(0); } catch (System.ArgumentOutOfRangeException) { rejected = true; }
        Check(rejected, "passo inválido");
        rb.maxLinearVelocity = 5;
        rb.velocity = new Vector3(6, 8, 0);
        Near(rb.velocity, new Vector3(6, 8, 0), "antes");
    }
    void LateUpdate() {
        Near(rb.velocity, new Vector3(3, 4, 0), "limite vetorial");
        Game.Win();
    }`,
    )
  })

  test('Unity C# · totalForce, impulsos 2D, substituição e eixos locais', () => {
    run(
      '2D',
      `
    void Start() {
        rb.rotation = 90;
        rb.AddRelativeForceX(3);
        rb.AddRelativeForceY(2);
        rb.AddForceX(10);
        rb.AddForceY(3);
        rb.AddForce(new Vector2(2, -4), ForceMode2D.Impulse);
        Near(rb.totalForce, new Vector2(8, 6), "total");
        Near(rb.velocity, new Vector2(1, -2), "só impulso");
        rb.totalForce = Vector2.zero;
        rb.AddForce(Vector2.one);
        Near(rb.totalForce, Vector2.one, "novo total");
        rb.totalForce = new Vector2(4, 2);
        rb.mass = 4;
        Near(rb.totalForce, new Vector2(4, 2), "independente da massa");
        Near(rb.velocity, new Vector2(1, -2), "sem antecipar força");
    }
    void LateUpdate() {
        Near(rb.totalForce, Vector2.zero, "limpeza");
        Near(rb.velocity, new Vector2(1, -2) + new Vector2(1, .5f) * Time.fixedDeltaTime, "integração");
        if (Time.frameCount == 1) {
            rb.simulated = false;
            rb.AddForce(Vector2.right);
        } else {
            rb.simulated = true;
            Game.Win();
        }
    }`,
    )
  })

  test('Somnium C# · AddForce de um argumento mantém aceleração e leitura imediata', () => {
    run(
      '3D',
      `
    void Start() {
        rb.AddForce(Vector3.right * 60);
        Near(rb.GetAccumulatedForce(), Vector3.right * 120, "aceleração");
        Near(rb.velocity, Vector3.right, "prévia");
        rb.velocity = Vector3.zero;
        rb.AddForce(Vector3.up * 2, ForceMode.Impulse);
        Near(rb.velocity, Vector3.up, "impulso");
    }
    void LateUpdate() {
        Near(rb.velocity, Vector3.up, "uma aplicação");
        Game.Win();
    }`,
      false,
    )
  })

  test('Formato · limite linear 3D persiste e rejeita valores inválidos', () => {
    const p = project('Limite', '3D')
    const body = entity('Limite', { collider: part('collider', { maxLinearVelocity: 7 }) })
    p.scenes[0].entities.push(body)
    assert.equal(validate(p).scenes[0].entities.at(-1)?.collider?.maxLinearVelocity, 7)
    for (const value of [-1, NaN, Infinity, 1e17]) {
      body.collider!.maxLinearVelocity = value
      assert.throws(() => validate(p))
    }
  })
}
