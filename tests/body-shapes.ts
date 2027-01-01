// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { entity, part, project, validate, vec } from '../engine/model'
import type { Entity, Mode } from '../engine/model'
import { world } from './managed'

function check(mode: Mode, properties: Partial<Entity>, code: string) {
  const p = project('Geometria rígida', mode)
  p.scenes[0].gravity = 0
  p.scenes[0].entities.push(
    entity('Corpo', {
      ...properties,
      components: [{ id: 'body', script: 'shapes', enabled: true, values: {} }],
    }),
  )
  p.scripts = [
    {
      id: 'shapes',
      name: 'Formas.cs',
      code: `
using UnityEngine;
using System.Collections.Generic;
public class Formas : MonoBehaviour {
    void Check(bool ok, string message) {
        if (ok) return;
        Game.Lose(message);
        throw new System.Exception(message);
    }
    void Start() {
        var rb = GetComponent<Rigidbody${mode === '2D' ? '2D' : ''}>();
        ${code}
        Game.Win();
    }
}`,
    },
  ]
  const w = world(validate(p))
  try {
    w.step()
    assert.equal(w.status, 'won', w.result || 'O ensaio de formas não terminou.')
  } finally {
    w.dispose()
  }
}

for (const [shape, size, scale, volume] of [
  ['box', vec(1, 2, 3), vec(-2, 3, 4), 144],
  ['sphere', vec(2, 2, 2), vec(2, 3, 4), (32 * Math.PI) / 3],
  ['capsule', vec(4, 1, 1), vec(2, 2, 2), Math.PI * (6 + 4 / 3)],
  ['capsule', vec(1, 2, 2), vec(1, 1, 1), (4 * Math.PI) / 3],
] as const) {
  test('Unity C# · densidade e limites de ' + shape + ' com tamanho ' + size, () => {
    check(
      '3D',
      {
        position: vec(1, 2, 3),
        scale,
        collider: part('collider', { type: 'dynamic', shape, size, capsuleAxis: 'x', offset: vec(1, 0, 0) }),
      },
      `
        var bounds = GetComponent<Collider>().bounds;
        var corner = rb.ClosestPointOnBounds(position: Vector3.one * 100);
        Check(corner == bounds.max && rb.ClosestPointOnBounds(bounds.center) == bounds.center, "limites");
        rb.SetDensity(density: 2);
        Check(Mathf.Abs(rb.mass - ${2 * volume}f) < .0001f, "volume " + rb.mass);
        float saved = rb.mass;
        transform.localScale = Vector3.one * 5;
        Check(rb.mass == saved, "densidade pontual");
        bool rejected = false;
        try { rb.SetDensity(-1); } catch (System.ArgumentOutOfRangeException) { rejected = true; }
        Check(rejected && rb.mass == saved, "densidade inválida");`,
    )
  })
}

test('Unity C# · colisor 2D associado, sensor, coleção reutilizada e pose física', () => {
  check(
    '2D',
    {
      position: vec(3, 4, 7),
      rotation: vec(0, 0, 90),
      scale: vec(2, 5, 1),
      collider: part('collider', { type: 'dynamic' }),
    },
    `
        var box = GetComponent<BoxCollider2D>();
        var array = new Collider2D[] { null, box };
        var list = new List<Collider2D> { box, box };
        Check(rb.attachedColliderCount == 1 && rb.GetAttachedColliders(array) == 1, "contagem");
        Check(array[0] == box && array[1] == box, "cauda intacta");
        Check(rb.GetAttachedColliders(new Collider2D[0]) == 0, "vetor vazio");
        Check(rb.GetAttachedColliders(list, false) == 1 && list.Count == 1 && list[0] == box, "lista");
        box.isTrigger = true;
        rb.simulated = false;
        Check(rb.GetAttachedColliders(array, findTriggers: false) == 0 && array[0] == box, "sensor");
        Check(rb.GetAttachedColliders(list, false) == 0 && list.Count == 0, "limpar lista");
        Check(rb.GetAttachedColliders(results: list) == 1 && rb.attachedColliderCount == 1, "suspenso");
        rb.simulated = true;
        rb.fixedAngle = true;
        rb.velocityX = 2;
        rb.velocityY = -3;
        Check(rb.freezeRotation && rb.linearVelocity == new Vector2(2, -3), "aliases");
        var world = rb.localToWorldMatrix.MultiplyPoint3x4(Vector3.right);
        Check(Vector3.Distance(world, new Vector3(3, 5, 0)) < .0001f, "matriz 2D");`,
  )
})
