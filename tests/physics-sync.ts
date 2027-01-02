// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { entity, part, project, validate, vec } from '../engine/model'
import type { Project } from '../engine/model'
import type { World } from '../engine/world'

// A pose usada nas consultas muda apenas na sincronização do respectivo mundo.
export function testPhysicsSync(world: (p: Project) => World) {
  // Mesmo arquivo em dois mundos simultâneos. O mapa usa corpos gerados por
  // linha e sua posição pode mudar sem substituir o vetor da entidade.
  const map = project('Mapas independentes', '2D')
  map.scenes[0].entities.push(
    entity('Mapa', {
      position: vec(2, 0, 0),
      tiles: part('tiles', { solid: true, data: { '0,0': '#ffffff' } }),
    }),
  )
  const a = world(map)
  const b = world(map)
  try {
    const distance = (w: World) =>
      w.managedCall('query', 'castAll2:1', '1,1,10,7,0,0,0', 0, 0, 0).split('|')[1]
    a.managedCall('autoSyncTransforms', '', '', 2, 0, 0)
    a.find('Mapa')!.position[0] = 4
    b.find('Mapa')!.position[0] = 6
    assert.equal(distance(a), '1.5')
    assert.equal(distance(b), '5.5')
    a.managedCall('syncTransforms', '', '', 2, 0, 0)
    assert.equal(distance(a), '3.5')
    assert.equal(distance(b), '5.5')
  } finally {
    a.dispose()
    b.dispose()
  }

  function run(mode: '2D' | '3D', code: string, withBody = false) {
    const p = project('Sincronização ' + mode, mode)
    if (withBody) p.scenes[0].entities.push(entity('Disco', {
      collider: part('collider', { type: 'dynamic', shape: 'sphere', gravity: 0, size: vec(0.25, 0.25, 1) }),
    }))
    p.scenes[0].entities.push(
      ...[2, 3, 5].map((v, i) =>
        entity(i === 2 ? 'Caixa' : 'Sensor' + i, {
          position: mode === '3D' ? vec(0, 0, v) : vec(v, 0, v),
          collider: part('collider', { layer: [2, 4, 1][i], sensor: i < 2 }),
        }),
      ),
      entity('Sonda', { components: [{ id: 'probe', script: 'sync', enabled: true, values: {} }] }),
    )
    p.scripts = [
      {
        id: 'sync',
        name: 'SyncProbe.cs',
        code: `
using UnityEngine;
public class SyncProbe : MonoBehaviour {
    void Check(bool ok, string label) {
        if (ok) return;
        Game.Lose(label);
        throw new System.Exception(label);
    }
    ${code}
}`,
      },
    ]
    const w = world(validate(p))
    try {
      w.step()
      assert.equal(w.status, 'won', w.result || 'Sonda interrompida em ' + mode)
      w.restart()
      assert.equal(w.managedCall('autoSyncTransforms', '', '', mode === '2D' ? 2 : 3, -1, 0), '1')
    } finally {
      w.dispose()
    }
  }

  run(
    '2D',
    `
    void Start() {
        var disc = GameObject.Find("Disco");
        var body = disc.GetComponent<Rigidbody2D>();
        var circle = disc.GetComponent<CircleCollider2D>();
        Physics2D.autoSyncTransforms = false;
        body.position = Vector2.right;
        Physics2D.SyncTransforms();
        Check(body.position.x == 1 && disc.transform.position.x == 0 && circle.bounds.center.x == 1 &&
            Physics2D.OverlapPoint(Vector2.right) == circle, "Corpo · pose física antes do passo");
        disc.transform.position = new Vector3(-3,0,0);
        body.position = Vector2.right * -2;
        body.rotation = 35;
        Check(body.position.x == -2 && disc.transform.position.x == -3 && circle.bounds.center.x == -2 &&
            body.rotation == 35 && disc.transform.eulerAngles.z == 0, "Corpo · canais independentes");
        Physics2D.SyncTransforms();
        Check(body.position.x == -3 && circle.bounds.center.x == -3 && body.rotation == 35,
            "Corpo · posição explícita do Transform");
        body.MovePosition(Vector2.right * -4);
        Check(body.position.x == -3 && disc.transform.position.x == -3, "Corpo · alvo diferido");
    }
    void LateUpdate() {
        var disc = GameObject.Find("Disco");
        Check(Mathf.Abs(disc.transform.position.x + 4) < 0.001f &&
            Mathf.Abs(disc.transform.eulerAngles.z - 35) < 0.001f, "Corpo · pose visual após simular");
        Game.Win();
    }`,
    true,
  )

  run(
    '3D',
    `
    Vector3 o = Vector3.zero, d = new Vector3(0,0,1);
    void Start() {
        Check(Physics.autoSyncTransforms && Physics2D.autoSyncTransforms, "Sincronização · padrão");
        var box = GameObject.Find("Caixa");
        var one = new RaycastHit[1];
        Physics.SyncTransforms();
        Check(!Physics.Raycast(o, o, 10, 1) && Physics.RaycastNonAlloc(o, o, one, 10, 1) == 0, "Raio 3D · zero");
        foreach (var dir in new [] { d, d * 7 }) {
            Check(Physics.Raycast(o, dir, out var hit, 10, 1) && hit.distance == 4.5f &&
                !Physics.Raycast(o, dir, 4.49f, 1), "Raio 3D · direção");
            Check(Physics.RaycastNonAlloc(o, dir, one, 10, 1) == 1 &&
                one[0].point == hit.point && one[0].distance == 4.5f, "Raio 3D · buffer");
        }
        var c = box.GetComponent<Collider>();
        Check(!Physics.Raycast(d*5,d,10,1) && Physics.RaycastNonAlloc(d*5,d,one,10,1) == 0,
            "Raio 3D · interior da caixa");
        var inside = new Ray(d * 2,d);
        Check(Physics.Raycast(inside,out var next,10,3) && next.collider == c &&
            Physics.RaycastAll(inside,10,3).Length == 1 && Physics.RaycastNonAlloc(inside,one,10,3) == 1 &&
            one[0].collider == c && one[0].distance == 2.5f, "Raio 3D · alvo posterior e buffer curto");
        c.isTrigger = true;
        Check(!Physics.Raycast(o,d,10,1,QueryTriggerInteraction.Ignore) &&
            Physics.Raycast(o,d,10,1,QueryTriggerInteraction.Collide), "Raio 3D · trigger");
        c.isTrigger = false;
        Physics.queriesHitTriggers = false;
        var hits = Physics.RaycastAll(o,d,10,7,QueryTriggerInteraction.Collide);
        var full = new RaycastHit[4];
        Check(hits.Length == 3 && Physics.RaycastNonAlloc(o,d,full,10,7,QueryTriggerInteraction.Collide) == 3,
            "Filtros · dois sensores e um sólido");
        for(int i = 0; i < hits.Length; i++)
            Check(full[i].collider == hits[i].collider && full[i].distance == hits[i].distance, "Filtros · buffer");
        Check(Physics.RaycastNonAlloc(o,d,full,10,7) == 1 && full[0].collider == c &&
            full[1].collider == hits[1].collider && !Physics.queriesHitTriggers, "Filtros · global e cauda");
        box.transform.position = d * 6;
        Check(Physics.Raycast(o,d,out var old,10,1) && old.distance == 5.5f, "Sincronização · imediato");
        Physics.autoSyncTransforms = false;
        box.transform.position = d * 8;
        box.transform.localScale = new Vector3(1,1,2);
        Physics.autoSyncTransforms = false;
        Physics2D.SyncTransforms();
        Check(!Physics.autoSyncTransforms && Physics2D.autoSyncTransforms &&
            Physics.RaycastNonAlloc(o,d,one,10,1) == 1 && one[0].distance == 5.5f &&
            c.Raycast(new Ray(o,d),out old,10) && old.distance == 5.5f &&
            Physics.CheckSphere(d*6,.1f,1) && box.transform.position == d*8, "Sincronização · pose pendente");
        Physics.SyncTransforms();
        Check(Physics.Raycast(o,d,out old,10,1) && old.distance == 7 &&
            !Physics.CheckSphere(d*6,.1f,1), "Sincronização · sincronização explícita");
        box.transform.position = d * 9;
    }
    void LateUpdate() {
        Check(Physics.Raycast(o,d,out var h,10,1) && h.distance == 8, "Sincronização · passo 3D");
        Game.Win();
    }`,
  )

  run(
    '2D',
    `
    Vector2 o = Vector2.zero, d = Vector2.right;
    void Start() {
        Check(Physics.autoSyncTransforms && Physics2D.autoSyncTransforms, "Sincronização · novo mundo");
        var box = GameObject.Find("Caixa");
        Physics2D.queriesHitTriggers = false;
        var f = ContactFilter2D.noFilter;
        f.SetDepth(9,2);
        f.SetNormalAngle(370,-15);
        f.SetLayerMask(7);
        var hits = new RaycastHit2D[3];
        Check(f.minDepth == 2 && f.maxDepth == 9 && f.minNormalAngle == 0 && f.maxNormalAngle == 360 &&
            Physics2D.Raycast(o,d,f,hits,10) == 3, "Filtros · arco, profundidade e sensores");
        f.SetLayerMask(4);
        Check(Physics2D.Raycast(o,d,f,hits,10) == 1 && hits[0].gameObject.name == "Sensor1" &&
            Physics2D.RaycastAll(o,d*7,10).Length == 1 && !Physics2D.queriesHitTriggers, "Filtros · global e máscara");
        f.SetLayerMask(1);
        Physics2D.autoSyncTransforms = false;
        box.transform.position = new Vector3(7,0,12);
        Physics.SyncTransforms();
        Check(Physics.autoSyncTransforms && !Physics2D.autoSyncTransforms &&
            Physics2D.Raycast(o,d,f,hits,10) == 1 && hits[0].distance == 4.5f &&
            Physics2D.OverlapPoint(d*5,1,5,5) != null && !f.IsFilteringDepth(box), "Sincronização · XY e Z anteriores");
        Physics2D.SyncTransforms();
        Check(Physics2D.Raycast(o,d,f,hits,10) == 0 && f.IsFilteringDepth(box) &&
            Physics2D.Raycast(o,d,10,1).distance == 6.5f, "Sincronização · novo Z");
        box.transform.position = new Vector3(8,0,4);
        Physics2D.autoSyncTransforms = true;
        Check(Physics2D.Raycast(o,d,f,hits,10) == 1 && hits[0].distance == 7.5f, "Sincronização · religar");
        Physics2D.autoSyncTransforms = false;
        box.transform.position = new Vector3(9,0,4);
    }
    void LateUpdate() {
        Check(Physics2D.Raycast(o,d,10,1).distance == 8.5f, "Sincronização · passo 2D");
        Game.Win();
    }`,
  )
}
