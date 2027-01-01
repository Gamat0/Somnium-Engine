// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { entity, part, project, validate, vec } from '../engine/model'
import { world } from './managed'

for (const unity of [false, true]) {
  const api = unity ? 'UnityEngine' : 'Somnium'
  test(api + ' · LinecastAll e dez consultas 2D com buffers reutilizáveis', () => {
    const p = project('Consultas 2D', '2D')
    p.scenes[0].entities.push(
      entity('Sensor', { position: vec(2, 0, -1), collider: part('collider', { layer: 2, sensor: true }) }),
      entity('Parede', { position: vec(4, 0, 3), collider: part('collider', { layer: 4 }) }),
      entity('Final', { position: vec(6, 0, 6), collider: part('collider', { layer: 8 }) }),
      entity('Fundo', { position: vec(4, 4, 3), collider: part('collider', { layer: 16 }) }),
      entity('Frente', { position: vec(4, 4, -2), collider: part('collider', { layer: 32 }) }),
      entity('Sonda', { components: [{ id: 'probe', script: 'legacy', enabled: true, values: {} }] }),
    )
    p.scripts = [
      {
        id: 'legacy',
        name: 'LegacyProbe.cs',
        code: `
using ${api};
public class LegacyProbe : ${unity ? 'MonoBehaviour' : 'SomniumBehaviour'} {
    void Check(bool ok, string label) {
        if (ok) return;
        Game.Lose(label);
        throw new System.Exception(label);
    }
    void Compare(RaycastHit2D[] expected, RaycastHit2D[] actual, int count, string label) {
        Check(count == expected.Length && count == 2, label + " quantidade");
        for (int i = 0; i < count; ++i)
            Check(actual[i].collider == expected[i].collider &&
                Mathf.Abs(actual[i].distance - expected[i].distance) < .0001f &&
                Vector2.Distance(actual[i].point, expected[i].point) < .0001f &&
                Vector2.Distance(actual[i].normal, expected[i].normal) < .0001f &&
                Vector2.Distance(actual[i].centroid, expected[i].centroid) < .0001f, label);
    }
    void Start() {
        var o = Vector2.zero;
        var d = Vector2.right;
        var hits = new RaycastHit2D[3];
        var one = new RaycastHit2D[1];
        var all = Physics2D.LinecastAll(o,d*7);
        Check(all.Length == 3 && all[0].collider?.isTrigger == true && all[1].distance == 3.5f &&
            all[2].distance == 5.5f, "segmento e distâncias");
        Check(Physics2D.LinecastNonAlloc(o,d*7,hits) == 3 && hits[2].collider == all[2].collider &&
            Physics2D.LinecastNonAlloc(o,d*3.5f,hits) == 2 && hits[2].collider == all[2].collider,
            "extremidade inclusiva e cauda");
        Check(Physics2D.LinecastAll(o,d*3.49f).Length == 1 && Physics2D.LinecastAll(o,o).Length == 0 &&
            Physics2D.LinecastAll(o,d*7,14,6,3).Length == 2, "alcance e limites invertidos");
        Check(Physics2D.RaycastNonAlloc(o,d*7,one,7,14,6,6) == 1 && one[0].collider == all[2].collider &&
            Physics2D.RaycastNonAlloc(o,d,one,7,0) == 0 && one[0].collider == all[2].collider,
            "profundidade antes de limitar e máscara vazia");
        Physics2D.queriesHitTriggers = false;
        Check(Physics2D.RaycastNonAlloc(o,d,one) == 1 && one[0].collider == all[1].collider &&
            Physics2D.LinecastAll(o,d*7,2).Length == 0, "preferência de gatilhos");
        Compare(Physics2D.LinecastAll(o,d*7), hits, Physics2D.RaycastNonAlloc(o,d*7,hits,7), "raio");
        var size = new Vector2(.5f,1);
        var axis = CapsuleDirection2D.Vertical;
        Compare(Physics2D.CircleCastAll(o,.25f,d), hits,
            Physics2D.CircleCastNonAlloc(o,.25f,d,hits), "círculo");
        Compare(Physics2D.BoxCastAll(o,size,25,d), hits,
            Physics2D.BoxCastNonAlloc(o,size,25,d,hits), "caixa rotacionada");
        Compare(Physics2D.CapsuleCastAll(o,size,axis,15,d), hits,
            Physics2D.CapsuleCastNonAlloc(o,size,axis,15,d,hits), "cápsula rotacionada");
        Check(Physics2D.CircleCastNonAlloc(o,.25f,d,one,maxDepth:3) == 1 &&
            one[0].collider == all[1].collider && !Physics2D.queriesHitTriggers, "profundidade e gatilhos");

        var point = new Vector2(4,4);
        var group = new Collider2D[2];
        var first = new Collider2D[1];
        Check(Physics2D.OverlapPointNonAlloc(point,group) == 2 &&
            group[0].name == "Frente" && group[1].name == "Fundo", "ordem em Z");
        Check(Physics2D.OverlapCircleNonAlloc(point,.25f,first,48,3,3) == 1 &&
            first[0] == group[1], "círculo com faixa inclusiva");
        Check(Physics2D.OverlapBoxNonAlloc(point,size,30,first) == 1 && first[0] == group[0] &&
            Physics2D.OverlapAreaNonAlloc(point+size,point-size,first,16) == 1 && first[0] == group[1],
            "caixa, área invertida e máscara");
        Check(Physics2D.OverlapCapsuleNonAlloc(point,size,axis,90,group,32) == 1 &&
            group[0].name == "Frente" && group[1].name == "Fundo", "cápsula e cauda");
        Check(Physics2D.RaycastNonAlloc(o,d,null) == 0 &&
            Physics2D.LinecastNonAlloc(o,d,new RaycastHit2D[0]) == 0 &&
            Physics2D.OverlapPointNonAlloc(point,null) == 0 &&
            Physics2D.OverlapAreaNonAlloc(o,point,new Collider2D[0]) == 0, "buffers vazios e nulos");
        Check(Physics2D.OverlapCircleNonAlloc(d*2,.25f,group) == 0, "gatilho desligado");
        Physics2D.queriesHitTriggers = true;
        Check(Physics2D.OverlapCircleNonAlloc(d*2,.25f,group) == 1 && group[0].isTrigger,
            "gatilho reativado");
        Game.Win();
    }
}`,
      },
    ]
    const w = world(validate(p))
    const invoke = w.managedCall.bind(w)
    const calls = new Set<string>()
    w.managedCall = (...args) => {
      const value = invoke(...args)
      const [op, kind] = args
      if (op === 'query' && kind.includes(':')) {
        const count = value ? value.split(value.includes('|') ? ';' : ',').length : 0
        assert.ok(count <= Number(kind.split(':')[1]), kind)
        calls.add(kind)
      }
      return value
    }
    try {
      w.step()
      assert.equal(w.status, 'won', w.result || 'A sonda de consultas 2D não terminou.')
      for (const kind of [
        'castAll2:1',
        unity ? 'contactAll2:3' : 'castAll2:3',
        unity ? 'boxContactAll2:3' : 'boxCastAll2:3',
        unity ? 'capsuleContactAll2:3' : 'capsuleCastAll2:3',
        'areaFiltered2:2',
        'box2:1',
        'capsuleFiltered2:2',
      ])
        assert.ok(calls.has(kind), kind)
    } finally {
      w.dispose()
    }
  })
}
