// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { entity, part, project, validate, vec } from '../engine/model'
import type { Entity, Project } from '../engine/model'
import type { World } from '../engine/world'

export function testBodyMotion(world: (p: Project) => World) {
  function run(mode: '2D' | '3D', body: Entity, code: string, unity = true) {
    const p = project('Movimento ' + mode, mode)
    // O ensaio de coordenadas locais usa o posicionamento imediato das cenas nativas antigas.
    if (mode === '2D') delete p.scenes[0].maxTranslationSpeed2D
    body.components = [{ id: 'body', script: 'probe', enabled: true, values: {} }]
    p.scenes[0].gravity = 0
    p.scenes[0].entities.push(body)
    p.scripts = [
      {
        id: 'probe',
        name: 'MotionProbe.cs',
        code: `
using ${unity ? 'UnityEngine' : 'Somnium'};
public class MotionProbe : ${unity ? 'MonoBehaviour' : 'SomniumBehaviour'} {
    void Check(bool ok, string reason) {
        if (ok) return;
        Game.Lose(reason);
        throw new System.Exception(reason);
    }
    void Near(Vector3 actual, Vector3 expected, string context) {
        Check(Vector3.Distance(actual, expected) < .0001f, context + " " + actual);
    }
    ${code}
}`,
      },
    ]
    const w = world(validate(p))
    try {
      w.step()
      assert.equal(w.status, 'won', w.result || 'O script de movimento não terminou.')
    } finally {
      w.dispose()
    }
  }

  test('Unity C# · explosão com quatro modos, origem interna e elevação', () => {
    const body = entity('Caixa', {
      position: vec(4.5, 0, 0),
      collider: part('collider', { type: 'dynamic', mass: 2 }),
    })
    run(
      '3D',
      body,
      `
    Rigidbody rb;
    void Blast(float x, float up, float radius, Vector3 expected, string label) {
        rb.linearVelocity = Vector3.zero;
        rb.AddExplosionForce(explosionForce: 10, explosionPosition: Vector3.right * x,
            explosionRadius: radius, upwardsModifier: up, mode: ForceMode.Impulse);
        Near(rb.linearVelocity, expected, label);
    }
    void Start() {
        rb = GetComponent<Rigidbody>();
        rb.AddExplosionForce(10, Vector3.zero, 10);
        Near(rb.linearVelocity, Vector3.right * (3 * Time.fixedDeltaTime), "força");
        rb.AddExplosionForce(10, Vector3.zero, 10, 0, ForceMode.Acceleration);
        Near(rb.linearVelocity, Vector3.right * (9 * Time.fixedDeltaTime), "aceleração");
        rb.AddExplosionForce(-10, Vector3.zero, 10, 0, ForceMode.VelocityChange);
        Near(rb.linearVelocity, Vector3.right * (9 * Time.fixedDeltaTime - 6), "atração");
        Blast(0, 0, 0, Vector3.right * 5, "raio zero");
        Blast(0, 0, -1, Vector3.right * 5, "raio negativo");
        Blast(0, 0, 4, Vector3.zero, "limite");
        Blast(0, 0, 3, Vector3.zero, "fora do alcance");
        Blast(4.25f, 0, 10, Vector3.right * 1.25f, "origem interna");
        Blast(4.25f, .25f, .1f, new Vector3(1.25f, 1.25f, 0), "origem interna elevada");
        Blast(4.5f, 0, 10, Vector3.up * 5, "centro");
        Blast(0, 3, 4.2f, new Vector3(.2019042f, .1261901f, 0), "alcance da origem real");
        Blast(0, -3, 10, new Vector3(2.543995f, -1.589997f, 0), "elevação negativa");
        rb.isKinematic = true;
        Blast(0, 3, 10, Vector3.zero, "cinemático");
        rb.isKinematic = false;
        gameObject.SetActive(false);
        rb.AddExplosionForce(10, Vector3.zero, 10, 0);
        gameObject.SetActive(true);
        Near(rb.linearVelocity, Vector3.zero, "inativo");
        Blast(0, 3, 10, new Vector3(2.543995f, 1.589997f, 0), "impulso");
    }
    void LateUpdate() {
        Near(rb.position, new Vector3(4.5f, 0, 0) + rb.linearVelocity * Time.fixedDeltaTime, "passo");
        Game.Win();
    }`,
    )
  })

  // A explosão avalia a caixa envolvente inclusive nas pontas curvas.
  for (const shape of ['sphere', 'capsule'] as const) {
    test('Somnium C# · explosão com escala, deslocamento e caixa envolvente de ' + shape, () => {
      const ball = shape === 'sphere'
      const body = entity('Volume', {
        position: vec(1, 3, 0),
        scale: vec(2, 2, 2),
        collider: part('collider', {
          type: 'dynamic',
          mass: 2,
          shape,
          size: ball ? vec(2, 2, 2) : vec(1, 3, 1),
          offset: vec(2, 1, 0),
          locks: 1,
        }),
      })
      run(
        '3D',
        body,
        `
    Rigidbody rb;
    Vector3 initialCenter;
    Vector3 Expected(float lift) {
        // O ponto da caixa mais próximo da origem é (1,2) ou (2,1).
        // A elevação altera a direção e preserva a distância de atenuação.
        var delta = new Vector3(${ball ? '1, 2' : '2, 1'}, 0);
        return (delta + Vector3.up * lift).normalized * (10f / 2 * (1 - delta.magnitude / 10));
    }
    void Start() {
        rb = GetComponent<Rigidbody>();
        initialCenter = rb.worldCenterOfMass;
        rb.AddExplosionForce(10, Vector3.zero, 10, mode: ForceMode.Impulse);
        Near(rb.linearVelocity, Expected(0), "caixa");
        rb.linearVelocity = Vector3.zero;
        rb.AddExplosionForce(10, Vector3.zero, 10, 2, ForceMode.Impulse);
        Near(rb.linearVelocity, Expected(2), "elevação");
    }
    void LateUpdate() {
        Check(rb.linearVelocity.x == 0 && rb.linearVelocity.y > 0, "trava no eixo X");
        Near(rb.worldCenterOfMass, initialCenter + rb.linearVelocity * Time.fixedDeltaTime, "avanço do centro de massa");
        Check(Mathf.Abs(rb.angularVelocity.z) > .0001f && Mathf.Abs(rb.position.x - 1) > .0001f, "giro em torno do centro");
        Game.Win();
    }`,
        false,
      )
    })
  }

  test('Unity C# · rotação mundial, posição combinada e velocidade linear preservada', () => {
    const body = entity('Caixa', { collider: part('collider', { type: 'dynamic' }) })
    run(
      '3D',
      body,
      `
    Rigidbody rb;
    Quaternion expected;
    void Start() {
        rb = GetComponent<Rigidbody>();
        rb.rotation = Quaternion.Euler(0, 0, 90);
        Near(rb.rotation * Vector3.right, Vector3.up, "rotação");
        rb.MoveRotation(rot: Quaternion.Euler(0, 90, 0));
        Near(transform.rotation * Vector3.right, new Vector3(0, 0, -1), "eixo Y");
        rb.linearVelocity = new Vector3(3, 6, -12);
        expected = Quaternion.Euler(40, -55, 30);
        rb.Move(position: new Vector3(2, 3, 4), rotation: expected);
    }
    void LateUpdate() {
        Near(rb.position, new Vector3(2.05f, 3.1f, 3.8f), "integração");
        Near(rb.linearVelocity, new Vector3(3, 6, -12), "velocidade");
        Near(transform.rotation * Vector3.up, expected * Vector3.up, "pose final");
        Near(rb.rotation * Vector3.right, expected * Vector3.right, "pose do corpo");
        Game.Win();
    }`,
    )
  })

  test('Unity C# · pontos e vetores 2D, escala não uniforme e preservação de Z', () => {
    const body = entity('Placa', {
      position: vec(10, 20, -7),
      scale: vec(2, 3, 1),
      collider: part('collider', { type: 'dynamic', offset: vec(1, -2, 0), mass: 2 }),
    })
    run(
      '2D',
      body,
      `
    Rigidbody2D rb;
    void Start() {
        rb = GetComponent<Rigidbody2D>();
        rb.SetRotation(angle: 90);
        var p = new Vector2(2, 1);
        Near(rb.GetPoint(point: p), new Vector2(-19, 8), "ponto no corpo");
        Near(rb.GetRelativePoint(relativePoint: p), new Vector2(9, 22), "ponto no mundo");
        Near(rb.GetVector(vector: p), new Vector2(1, -2), "vetor no corpo");
        Near(rb.GetRelativeVector(relativeVector: p), new Vector2(-1, 2), "vetor no mundo");
        rb.SetRotation(rotation: Quaternion.Euler(0, 0, -75));
        Near(rb.GetPoint(rb.GetRelativePoint(p)), p, "ida e volta do ponto");
        Near(rb.GetRelativeVector(rb.GetVector(p)), p, "ida e volta do vetor");
        rb.SetRotation(Quaternion.Euler(25, 40, 60));
        Check(Mathf.Abs(rb.rotation - 50.77357f) < .0001f, "projeção do quatérnio em Z");
        rb.MoveRotation(rotation: Quaternion.Euler(0, 0, 180));
        Near(rb.GetRelativeVector(Vector2.up), Vector2.down, "meia volta");
        rb.MovePositionAndRotation(position: new Vector2(-3, 2), angle: 30);
        Near(rb.GetRelativePoint(Vector2.right), new Vector2(-2.1339746f, 2.5f), "ângulo");
        rb.MovePositionAndRotation(position: new Vector2(4, 5), rotation: Quaternion.Euler(0, 0, 90));
        rb.AddRelativeForce(Vector2.right * 6, ForceMode2D.Impulse);
    }
    void LateUpdate() {
        Near(rb.linearVelocity, new Vector2(0, 3), "força relativa");
        Near(transform.position, new Vector3(4, 5.05f, -7), "profundidade");
        Check(Mathf.Abs(rb.rotation - 90) < .0001f, "ângulo final");
        Game.Win();
    }`,
    )
  })
}
