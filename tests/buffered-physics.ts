// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { entity, part, project, validate, vec } from '../engine/model'
import type { Project } from '../engine/model'
import type { World } from '../engine/world'

export function testBufferedPhysics(world: (p: Project) => World) {
  for (const unity of [false, true]) {
    const p = project('Consultas com buffers', '3D')
    p.scenes[0].entities.push(
      // O mais distante vem primeiro na cena. A varredura precisa ordenar
      // antes de enviar a resposta curta. A sobreposição segue a ordem da cena.
      entity('Pilar', {
        position: vec(10, 0, 0),
        collider: part('collider', { layer: 8, shape: 'capsule', size: vec(2, 6, 2) }),
      }),
      entity('Inativo', { active: false, position: vec(1, 0, 0), collider: part('collider', { layer: 4 }) }),
      entity('Sensor', { position: vec(2, 0, 0), collider: part('collider', { layer: 2, sensor: true }) }),
      entity('Parede', {
        position: vec(4, 0, 0),
        collider: part('collider', { layer: 4, size: vec(2, 2, 2) }),
      }),
      entity('Bola', {
        position: vec(4, 0, 0),
        collider: part('collider', { layer: 16, shape: 'sphere', size: vec(2, 2, 2) }),
      }),
      entity('Radar', { components: [{ id: 'radar', script: 'teste', enabled: true, values: {} }] }),
    )
    p.scripts = [
      {
        id: 'teste',
        name: 'Radar.cs',
        code: `
using ${unity ? 'UnityEngine' : 'Somnium'};
public class Radar : ${unity ? 'MonoBehaviour' : 'SomniumBehaviour'} {
    void Check(bool ok, string step) {
        if (ok) return;
        Game.Lose(step);
        throw new System.Exception(step);
    }
    void Start() {
        var o = Vector3.zero;
        var d = Vector3.right * 3;
        var r = new Ray(o,d);
        var h = Vector3.one * .5f;
        var q = Quaternion.identity;
        var hits = new RaycastHit[4];
        var small = new RaycastHit[2];
        var group = new Collider[4];
        var few = new Collider[2];
        Check(Physics.RaycastNonAlloc(r,hits) == 4 && hits[0].collider.isTrigger && hits[0].distance == 1.5f &&
            hits[1].gameObject.name == "Parede" && hits[2].collider is SphereCollider &&
            hits[3].collider is CapsuleCollider && hits[3].distance == 9, "ordem e capacidade exata");
        var wall = hits[1].collider;
        var pillar = hits[3].collider;
        Check(Physics.RaycastNonAlloc(o,d,small) == 2 && small[0].collider.isTrigger && small[1].collider == wall,
            "truncamento após ordenar e desempatar");
        Physics.queriesHitTriggers = false;
        Check(Physics.RaycastNonAlloc(r,hits,3,4) == 1 && hits[0].collider == wall && hits[0].distance == 3 &&
            hits[1].collider == wall && hits[3].collider == pillar && hits[3].distance == 9, "cauda de acertos");
        Check(Physics.RaycastNonAlloc(o,d,hits,1,4) == 0 && hits[0].collider == wall &&
            Physics.RaycastNonAlloc(o,d,hits,layerMask:2) == 0 && hits[0].collider == wall,
            "consulta sem acertos preserva o prefixo");
        Check(Physics.SphereCastNonAlloc(r,.5f,hits,2.5f,4) == 1 && hits[0].collider == wall &&
            hits[0].point == new Vector3(3,0,0) && hits[0].distance == 2.5f &&
            Physics.SphereCastNonAlloc(o,.5f,d,small,10,2,QueryTriggerInteraction.Collide) == 1 &&
            small[0].collider.isTrigger && small[1].collider == wall, "duas formas de lançar esfera");
        var inside = new Ray(Vector3.right*4,d);
        Check(Physics.SphereCastNonAlloc(inside,.5f,hits,10,4) == ${unity ? 1 : 0} &&
            Physics.SphereCastAll(inside,.5f,10,4).Length == ${unity ? 1 : 0} &&
            ${unity ? 'hits[0].distance == 0 && hits[0].normal == Vector3.left && hits[0].point == o' : 'hits[0].distance == 2.5f'},
            "esfera já dentro da parede");
        var edge = Vector3.right * 2.5f;
        Check(Physics.SphereCast(edge,.5f,d,out var next,10,4|8) &&
            ${unity ? 'next.collider == pillar && next.distance == 6' : 'next.collider == wall && next.distance == 0'},
            "tangência inicial e próximo alvo na busca simples");
        var touching = Physics.SphereCastAll(edge,.5f,Vector3.left,10,4);
        Check(touching.Length == 1 && touching[0].distance == 0 &&
            Physics.SphereCastNonAlloc(edge,.5f,Vector3.left,hits,10,4) == 1 &&
            hits[0].point == touching[0].point && hits[0].normal == touching[0].normal &&
            ${unity ? 'hits[0].point == o && hits[0].normal == Vector3.right' : 'hits[0].point.x == 3 && hits[0].normal == Vector3.left'},
            "tangência ao se afastar da superfície");
        Check(Physics.SphereCastNonAlloc(r,0,hits,10,4) == 1 && hits[0].distance == 3 &&
            Physics.SphereCastNonAlloc(inside,0,hits,0,4) == 1 && hits[0].distance == 0 &&
            hits[0].point == ${unity ? 'o' : 'inside.origin'} &&
            Physics.SphereCastNonAlloc(o,.5f,o,hits) == 0, "raio zero, alcance zero e direção nula");
        Check(Physics.CapsuleCastNonAlloc(Vector3.down,Vector3.up,.5f,d,small,9,4|8|16) == 2 &&
            small[0].collider == wall && small[1].collider is SphereCollider, "cápsula com limite");
        Check(Physics.BoxCastNonAlloc(o,h,d,hits,q,3,4) == 1 && hits[0].collider == wall &&
            Mathf.Approximately(hits[0].distance,${unity ? '2.4975f' : '2.5f'}) && hits[0].normal == Vector3.left &&
            hits[0].point == new Vector3(3,0,0), "margem da caixa no contrato selecionado");
        Check(Physics.BoxCastNonAlloc(Vector3.right * 4,h,d,hits,layerMask:4) == 1 && hits[0].point == o &&
            hits[0].distance == 0 && hits[0].normal == Vector3.left, "sobreposição inicial da caixa");
        // Parede e bola tocam a sonda na origem. O pilar fica seis unidades adiante.
        var up = Vector3.up * .375f;
        var both = 4|16;
        Check(Physics.BoxCast(edge,h,d,out var box,q,10,both|8) &&
            Physics.CapsuleCast(edge-up,edge+up,.5f,d,out var cap,10,both|8) &&
            box.collider == ${unity ? 'pillar' : 'wall'} && cap.collider == box.collider &&
            box.distance == ${unity ? 6 : 0} && cap.distance == box.distance, "primeiro alvo na tangência");
        var initial = new RaycastHit[3];
        var boxes = Physics.BoxCastAll(edge,h,-d,q,10,both);
        var caps = Physics.CapsuleCastAll(edge-up,edge+up,.5f,-d,10,both);
        Check(boxes.Length == 2 && caps.Length == 2 &&
            Physics.BoxCastNonAlloc(edge,h,-d,initial,q,10,both) == 2 &&
            !initial[2].hasHit && initial[2].normal == o, "cauda da caixa na tangência");
        for (int i = 0; i < 2; ++i)
            Check(boxes[i].distance == 0 && boxes[i].normal == ${unity ? 'Vector3.right' : 'Vector3.left'} &&
                ${unity ? 'boxes[i].point == o' : 'boxes[i].point.x == 3'} &&
                initial[i].point == boxes[i].point && initial[i].normal == boxes[i].normal, "recuo da caixa");
        Check(Physics.CapsuleCastNonAlloc(edge-up,edge+up,.5f,-d,initial,10,both,false) == 2 &&
            !initial[2].hasHit && initial[2].normal == o, "cauda da cápsula na tangência");
        for (int i = 0; i < 2; ++i)
            Check(caps[i].distance == 0 && caps[i].normal == ${unity ? 'Vector3.right' : 'Vector3.left'} &&
                ${unity ? 'caps[i].point == o' : 'caps[i].point.x == 3'} &&
                initial[i].point == caps[i].point && initial[i].normal == caps[i].normal, "recuo da cápsula");
        var gap = 1f/4096;
        var close = edge - Vector3.right*gap;
        Check(Physics.CapsuleCast(close-up,close+up,.5f,d,out var near,10,4) && near.distance == gap &&
            Physics.BoxCast(close,h,d,q,10,4) == ${!unity} &&
            Physics.CapsuleCast(edge-up,edge+up,.5f,-d,10,4) == ${!unity}, "margem da caixa e folga da cápsula");
        Check(Physics.OverlapSphereNonAlloc(position:o,radius:12,results:few,
            queryTriggerInteraction:QueryTriggerInteraction.Collide) == 2 && few[0] == pillar &&
            few[1].isTrigger, "truncamento na ordem da cena");
        Check(Physics.OverlapCapsuleNonAlloc(o,Vector3.right*10,.25f,group) == 3 && group[0] == pillar &&
            group[1] == wall && group[2] is SphereCollider, "sobreposição de cápsula");
        Check(Physics.OverlapBoxNonAlloc(Vector3.right*7,new Vector3(.25f,3,.25f),group,
            Quaternion.Euler(0,0,90),mask:4) == 1 && group[0] == wall && group[1] == wall &&
            group[2] is SphereCollider && group[3] == null, "caixa orientada e cauda de colisores");
        Check(Physics.OverlapBoxNonAlloc(o,h,group) == 0 && group[0] == wall &&
            Physics.OverlapSphereNonAlloc(o,12,group,0) == 0 &&
            Physics.OverlapCapsuleNonAlloc(o,d,-1,group) == 0, "volumes sem acertos");
        Check(Physics.RaycastNonAlloc(o,d,null) == 0 && Physics.SphereCastNonAlloc(r,1,null) == 0 &&
            Physics.CapsuleCastNonAlloc(o,d,.5f,d,null) == 0 && Physics.BoxCastNonAlloc(o,h,d,null) == 0 &&
            Physics.OverlapSphereNonAlloc(o,5,null) == 0 && Physics.OverlapCapsuleNonAlloc(o,d,.5f,null) == 0 &&
            Physics.OverlapBoxNonAlloc(o,h,null) == 0, "arrays nulos");
        Check(Physics.RaycastNonAlloc(r,new RaycastHit[0]) == 0 &&
            Physics.OverlapSphereNonAlloc(o,20,new Collider[0]) == 0, "arrays vazios");
        Check(Physics.RaycastNonAlloc(r,small,2,2,true) == 1 && small[0].collider.isTrigger &&
            Physics.SphereCastNonAlloc(r,1,hits,layerMask:2,includeTriggers:true) == 1 &&
            Physics.OverlapSphereNonAlloc(o,20,few,2,true) == 1, "seleção explícita de gatilhos");
        // O segmento parte dentro da parede. A linha e o raio devem escolher
        // o mesmo alvo, inclusive com apenas uma vaga e uma pose pendente.
        var a = inside.origin;
        var b = Vector3.right * 10;
        var one = new RaycastHit[1];
        Check(Physics.Linecast(a,b,out var line,4|8) &&
            Physics.RaycastNonAlloc(a,b-a,one,6,4|8) == 1 && line.collider == one[0].collider &&
            line.distance == one[0].distance && line.collider == ${unity ? 'pillar' : 'wall'} &&
            line.distance == ${unity ? 5 : 0}, "origem interior na linha e no raio");
        Check(!Physics.Linecast(a,o,2) && Physics.Linecast(a,o,out line,2,QueryTriggerInteraction.Collide) &&
            line.collider.isTrigger && line.distance == 1.5f && Physics.Linecast(a,o,2,true) &&
            !Physics.Linecast(a,a,out line,2,true) && !line.hasHit, "gatilho e segmento vazio");
        Physics.autoSyncTransforms = false;
        pillar.transform.position += d;
        Check(Physics.Linecast(a,b,out line,layerMask:8) && line.distance == 5 &&
            Physics.RaycastNonAlloc(a,b-a,one,6,8) == 1 && line.collider == one[0].collider, "linha antes do sync");
        Physics.SyncTransforms();
        Check(!Physics.Linecast(a,b,out line,8,false) && !line.hasHit &&
            Physics.RaycastNonAlloc(a,b-a,one,6,8) == 0 && one[0].collider == pillar, "linha após o sync e cauda");
        Game.Win();
    }
}`,
      },
    ]
    const w = world(validate(p))
    const invoke = w.managedCall.bind(w)
    const responses = new Map<string, number>()
    w.managedCall = (...args) => {
      const result = invoke(...args)
      const [op, kind] = args
      if (op === 'query' && kind.includes(':')) {
        const capacity = Number(kind.split(':')[1])
        const count = result ? result.split(result.includes('|') ? ';' : ',').length : 0
        assert.ok(capacity > 0 && count <= capacity, `Resposta fora da capacidade de ${kind}`)
        responses.set(kind, Math.max(count, responses.get(kind) ?? 0))
      }
      return result
    }
    try {
      w.step()
      assert.equal(w.status, 'won', w.result || 'A sonda de buffers não terminou.')
      assert.equal(responses.get(unity ? 'unityRayAll3:2' : 'castAll3:2'), 2)
      assert.equal(responses.get('area3:2'), 2)
      assert.equal(responses.get(unity ? 'boxContactAll3:4' : 'boxCastAll3:4'), 1)
    } finally {
      w.dispose()
    }
  }
}
