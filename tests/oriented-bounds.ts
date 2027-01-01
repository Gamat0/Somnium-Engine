// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { rotate } from '../engine/angular-math'
import { colliderOffset, colliderRotation } from '../engine/collider-pose'
import { entity, part, project, validate, vec } from '../engine/model'
import type { Entity, Mode } from '../engine/model'
import { world } from './managed'

test('Pose do colisor · ordem YXZ, rotação planar e deslocamento físico sem reescalar', () => {
  const offset = vec(1, 2, 3)
  const e = entity('Forma', {
    scale: vec(-2, 3, 4),
    rotation: vec(90, 90, 90),
    collider: part('collider', { offset }),
  })
  assert.deepEqual(rotate(colliderRotation(e, 3), offset).map(Math.round), [1, -3, 2])
  assert.deepEqual(colliderOffset(e, 3).map(Math.round), [1, -3, 2])
  assert.deepEqual(colliderOffset(e, 2).map(Math.round), [-2, 1, 0])
  assert.deepEqual(e.collider!.offset, [1, 2, 3])
  assert.deepEqual(colliderOffset({ rotation: e.rotation }, 3), [0, 0, 0])
})

function run(mode: Mode, objects: Entity[], code: string) {
  const p = project('Limites orientados', mode)
  p.scenes[0].gravity = 0
  p.scenes[0].entities.push(
    ...objects,
    entity('Sonda', {
      components: [{ id: 'probe', script: 'limits', enabled: true, values: {} }],
    }),
  )
  p.scripts = [
    {
      id: 'limits',
      name: 'Limites.cs',
      code: `
using UnityEngine;
public class Limites : MonoBehaviour {
    void Check(bool ok, string message) {
        if (ok) return;
        Game.Lose(message);
        throw new System.Exception(message);
    }
    void Near(Vector3 actual, Vector3 expected, string title) =>
        Check(Vector3.Distance(actual, expected) < .0001f, title + " " + actual);
    void Start() {
        ${code}
        Game.Win();
    }
}`,
    },
  ]
  const w = world(validate(p))
  try {
    w.step()
    assert.equal(w.status, 'won', w.result || 'O ensaio não terminou.')
  } finally {
    w.dispose()
  }
}

test('Unity C# · limites 3D projetam a forma girada e preservam volume e raio', () => {
  run(
    '3D',
    [
      entity('Caixa', {
        position: vec(3, 4, 5),
        rotation: vec(0, 0, 90),
        scale: vec(2, 1, 1),
        collider: part('collider', { type: 'dynamic', offset: vec(1), size: vec(2, 1, 2) }),
      }),
      entity('Capsula', {
        rotation: vec(0, 0, 45),
        collider: part('collider', { shape: 'capsule', capsuleAxis: 'x', size: vec(6, 2, 2) }),
      }),
      entity('Esfera', {
        rotation: vec(0, 90, 0),
        collider: part('collider', { shape: 'sphere', size: vec(2, 2, 2), offset: vec(1) }),
      }),
    ],
    `
    var box = GameObject.Find("Caixa").GetComponent<BoxCollider>();
    var rb = box.attachedRigidbody;
    Near(box.bounds.center, new Vector3(3, 5, 5), "centro girado");
    Near(box.bounds.size, new Vector3(1, 4, 2), "extensões");
    Near(box.ClosestPoint(new Vector3(9, 5, 5)), new Vector3(3.5f, 5, 5), "face");
    Physics.autoSyncTransforms = false;
    rb.rotation = Quaternion.Euler(0, 0, 45);
    Near(box.bounds.size, new Vector3(1, 4, 2), "limites antes da sincronização");
    Near(box.ClosestPoint(new Vector3(9, 5, 5)), new Vector3(3.5f, 5, 5), "face anterior");
    Physics.SyncTransforms();
    float span = 5 * Mathf.Sqrt(.5f);
    Near(box.bounds.size, new Vector3(span, span, 2), "projeção oblíqua");
    var corner = box.bounds.max;
    Near(box.ClosestPointOnBounds(corner), corner, "canto da envolvente");
    Check(Vector3.Distance(box.ClosestPoint(corner), corner) > .4f, "canto fora da forma");
    rb.SetDensity(2);
    Check(Mathf.Abs(rb.mass - 16) < .0001f, "volume local");
    var cap = GameObject.Find("Capsula").GetComponent<CapsuleCollider>();
    span = 2 + 2 * Mathf.Sqrt(2);
    Near(cap.bounds.size, new Vector3(span, span, 2), "segmento mais diâmetro");
    var axis = new Vector3(1, 1, 0).normalized;
    Near(cap.ClosestPoint(axis * 6), axis * 3, "extremidade");
    var ball = GameObject.Find("Esfera").GetComponent<SphereCollider>();
    Near(ball.bounds.center, new Vector3(0, 0, -1), "centro de esfera");
    Near(ball.bounds.size, Vector3.one * 2, "diâmetro");
    ball.gameObject.SetActive(false);
    Near(ball.bounds.size, Vector3.zero, "inativo");
    Near(ball.ClosestPoint(axis * 6), axis * 6, "consulta inativa");`,
  )
})

test('Unity C# · distância e ponto mais próximo em 2D respeitam a pose implícita e a explícita', () => {
  run(
    '2D',
    [
      entity('Caixa', {
        position: vec(0, 0, 7),
        rotation: vec(0, 0, 90),
        collider: part('collider', { offset: vec(1), size: vec(4, 1, 1) }),
      }),
      entity('Disco', {
        position: vec(2.5, 1, -9),
        collider: part('collider', { shape: 'sphere', size: vec(2, 2, 2) }),
      }),
    ],
    `
    var box = GameObject.Find("Caixa").GetComponent<BoxCollider2D>();
    var disk = GameObject.Find("Disco").GetComponent<CircleCollider2D>();
    Near(box.bounds.center, new Vector3(0, 1, 7), "plano com profundidade");
    Near(box.bounds.size, new Vector3(1, 4, 0), "extensões planas");
    var pair = box.Distance(disk);
    // A projeção leva a margem mundial da caixa em conta, sem alterar bounds.
    Check(pair.isValid && Mathf.Abs(pair.distance - .99f) < .0001f, "distância");
    Near(pair.pointA, new Vector2(.51f, 1), "face");
    Near(pair.pointB, new Vector2(1.5f, 1), "disco");
    Near(box.ClosestPoint(new Vector2(4, 1)), pair.pointA, "projeção");
    Check(box.OverlapPoint(new Vector2(0, 2)) && !box.OverlapPoint(new Vector2(2, 0)), "contenção");
    var alternative = box.Distance(Vector2.zero, 0, disk, Vector2.right * 5, 0);
    Check(Mathf.Abs(alternative.distance - .99f) < .0001f, "pose explícita sem giro");
    Near(box.bounds.center, new Vector3(0, 1, 7), "pose preservada");`,
  )
})
