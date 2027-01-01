// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { entity, part, project, validate, vec } from '../engine/model'
import type { Project } from '../engine/model'
import type { World } from '../engine/world'

export function testFilteredQueries2D(world: (p: Project) => World) {
  for (const unity of [false, true]) {
    const p = project('Filtros 2D', '2D')
    p.scenes[0].entities.push(
      entity('Sensor', { position: vec(1, 0, 2), collider: part('collider', { layer: 2, sensor: true }) }),
      entity('Bola', { position: vec(3, 0, 4), collider: part('collider', { layer: 4, shape: 'sphere' }) }),
      entity('Parede', { position: vec(6, 0, -1), collider: part('collider', { layer: 12 }) }),
      entity('Curva', {
        position: vec(8, 0.3, 1),
        collider: part('collider', { layer: 8, shape: 'sphere' }),
      }),
      ...[3, -1, 2].map((z) =>
        entity('Z' + z, { position: vec(2, 5, z), collider: part('collider', { layer: 16 }) }),
      ),
      entity('Sonda', { components: [{ id: 'probe', script: 'filters', enabled: true, values: {} }] }),
    )
    p.scripts = [
      {
        id: 'filters',
        name: 'Filtros.cs',
        code: `
using System.Collections.Generic;
using ${unity ? 'UnityEngine' : 'Somnium'};
public class Filtros : ${unity ? 'MonoBehaviour' : 'SomniumBehaviour'} {
    void Check(bool ok, string step) {
        if (ok) return;
        Game.Lose(step);
        throw new System.Exception(step);
    }
    bool Same(RaycastHit2D a, RaycastHit2D b) => a.collider == b.collider &&
        Mathf.Abs(a.distance-b.distance) < .0001f && Vector2.Distance(a.centroid,b.centroid) < .0001f;
    void Start() {
        var origin = Vector2.zero;
        var dir = Vector2.right;
        var one = new RaycastHit2D[1];
        var hits = new RaycastHit2D[5];
        var list = new List<RaycastHit2D>();
        var sensor = GameObject.Find("Sensor").GetComponent<Collider2D>();
        var wall = GameObject.Find("Parede");
        var f = ContactFilter2D.noFilter;
        Check(!f.isFiltering && f.useTriggers && f.layerMask.value == Physics2D.AllLayers &&
            f.minDepth == -Mathf.Infinity && f.maxDepth == Mathf.Infinity &&
            f.maxNormalAngle == ContactFilter2D.NormalAngleUpperLimit, "noFilter");
        Physics2D.queriesHitTriggers = false;
        Check(Physics2D.Raycast(origin, dir, f, hits) == 4 && hits[0].collider == sensor &&
            hits[3].gameObject.name == "Curva", "ordem e gatilho explícito");
        f.useTriggers = false;
        Check(f.isFiltering && f.IsFilteringTrigger(sensor) &&
            Physics2D.Linecast(origin, dir*4, f, hits) == 1 && hits[0].gameObject.name == "Bola" &&
            hits[3].gameObject.name == "Curva", "fim do segmento e cauda do array");
        Check(Physics2D.Raycast(origin, dir, default(ContactFilter2D), list, 7) == 2 && list.Count == 2 &&
            Physics2D.Linecast(origin, -dir, f, list) == 0 && list.Count == 0 &&
            Physics2D.Raycast(origin, dir, f, new RaycastHit2D[0]) == 0, "limpar lista e array vazio");

        f.SetLayerMask(4);
        Check(!f.IsFilteringLayerMask(wall) && f.IsFilteringLayerMask(sensor.gameObject) &&
            Physics2D.Raycast(origin, dir, f, list) == 2, "máscara física com mais de um bit");
        f.SetDepth(4,-2);
        Check(f.minDepth == -2 && f.maxDepth == 4 && !f.IsFilteringDepth(wall), "limites invertidos");
        f.SetDepth(-1,-1);
        Check(Physics2D.Raycast(origin, dir, f, one) == 1 && one[0].gameObject == wall,
            "filtrar dentro da faixa antes de truncar");
        f.useOutsideDepth = true;
        Check(f.IsFilteringDepth(wall) && Physics2D.Raycast(origin, dir, f, one) == 1 &&
            one[0].gameObject.name == "Bola", "excluir borda da faixa");
        f.ClearLayerMask();
        f.ClearDepth();
        Check(!f.useDepth && f.minDepth == -1 && f.layerMask.value == 4, "limpar conserva valores");

        f = ContactFilter2D.noFilter;
        f.SetNormalAngle(80,100);
        Check(!f.IsFilteringNormalAngle(Vector2.up) && f.IsFilteringNormalAngle(Vector2.left) &&
            Physics2D.Raycast(origin, dir, f, list) == 0, "ângulo também exclui gatilho do raio");
        f.SetNormalAngle(210,220);
        Check(Physics2D.Raycast(origin, dir, f, one) == 1 && one[0].gameObject.name == "Curva",
            "normal inclinada após rejeitar acertos mais próximos");
        f.useOutsideNormalAngle = true;
        Check(Physics2D.Raycast(origin, dir, f, list) == 3 && list[0].collider == sensor, "ângulo invertido");
        f.useOutsideNormalAngle = false;
        f.SetNormalAngle(330,30);
        Check(f.minNormalAngle == 30 && f.maxNormalAngle == 330 && f.IsFilteringNormalAngle(0) &&
            !f.IsFilteringNormalAngle(180), "limites angulares invertidos");
        f.SetNormalAngle(310,410);
        Check(f.minNormalAngle == -50 && f.maxNormalAngle == 50 && !f.IsFilteringNormalAngle(359) &&
            !f.IsFilteringNormalAngle(-10) && f.IsFilteringNormalAngle(75), "arco cruza zero");
        // No disco de raio 0,5, esta incidência gera uma normal de 359,9999°.
        f.SetNormalAngle(359.9998f,ContactFilter2D.NormalAngleUpperLimit);
        Check(Physics2D.Raycast(new Vector2(4,-.0000008f),Vector2.left,f,one,1)==1 &&
            one[0].normal.y<0 && one[0].normal.x>.99f, "normal ligeiramente abaixo de zero");
        f.SetNormalAngle(270,300);
        Check(Physics2D.Raycast(new Vector2(3,-2),Vector2.up,f,one,2)==1 &&
            one[0].normal == Vector2.down && !f.IsFilteringNormalAngle(one[0].normal) &&
            !f.IsFilteringNormalAngle(-90) && !f.IsFilteringNormalAngle(270) &&
            !f.IsFilteringNormalAngle(660) && f.IsFilteringNormalAngle(-90.01f),
            "normal do raio e ângulos equivalentes nas bordas inclusivas");
        f.SetNormalAngle(0,0);
        Check(!f.IsFilteringNormalAngle(Vector2.right) && !f.IsFilteringNormalAngle(360) &&
            !f.IsFilteringNormalAngle(-720) && f.IsFilteringNormalAngle(ContactFilter2D.NormalAngleUpperLimit),
            "uma volta inteira volta à direita sem confundir o limite superior");
        f.useOutsideNormalAngle = true;
        Check(f.IsFilteringNormalAngle(-360) && !f.IsFilteringNormalAngle(.01f) &&
            Physics2D.Raycast(new Vector2(4,0),Vector2.left,f,one,1)==0, "arco invertido na emenda");
        f.useOutsideNormalAngle = false;
        f.SetNormalAngle(.1f,ContactFilter2D.NormalAngleUpperLimit);
        Check(f.minNormalAngle==.1f && f.maxNormalAngle==ContactFilter2D.NormalAngleUpperLimit &&
            !f.IsFilteringNormalAngle(.1f) && !f.IsFilteringNormalAngle(f.maxNormalAngle) &&
            f.IsFilteringNormalAngle(0), "preservar as extremidades decimais");
        f.SetNormalAngle(-.00001f,.00001f);
        Check(!f.IsFilteringNormalAngle(-.00001f) && f.IsFilteringNormalAngle(-.000011f) &&
            f.IsFilteringNormalAngle(.000011f), "arco estreito sem arredondar os dois lados para zero");
        f.SetNormalAngle(-180,180);
        Check(f.minNormalAngle == 0 && f.maxNormalAngle == 360 && !f.IsFilteringNormalAngle(360), "volta inteira");
        f.ClearNormalAngle();
        Check(!f.isFiltering && !Physics2D.queriesHitTriggers, "filtro global preservado");

        f.SetLayerMask(4);
        var small = Vector2.one * .5f;
        var axis = CapsuleDirection2D.Vertical;
        var circle = Physics2D.CircleCastAll(origin,.25f,dir,7,4);
        Check(Physics2D.CircleCast(origin,.25f,dir,f,hits,7) == 2 && Same(hits[0],circle[0]) &&
            Mathf.Abs(hits[0].distance - ${unity ? '2.265f' : '2.25f'}) < .0001f &&
            Physics2D.CircleCast(origin,.25f,dir,f,list,4) == 1 && Same(list[0],circle[0]), "margem de círculo");
        var box = Physics2D.BoxCastAll(origin,small,0,dir,7,4);
        Check(Physics2D.BoxCast(origin,small,0,dir,f,one) == 1 && Same(one[0],box[0]) &&
            Physics2D.BoxCast(origin,small,0,dir,f,list,7) == 2 && Same(list[1],box[1]), "margem de caixa");
        var size = new Vector2(.5f,1);
        var cap = Physics2D.CapsuleCastAll(origin,size,axis,0,dir,7,4);
        Check(Physics2D.CapsuleCast(origin,size,axis,0,dir,f,one) == 1 && Same(one[0],cap[0]) &&
            Physics2D.CapsuleCast(origin,size,axis,0,dir,f,list,7) == 2 && Same(list[1],cap[1]), "margem de cápsula");

        var point = new Vector2(2,5);
        var full = new List<Collider2D>();
        var couple = new Collider2D[2];
        f.SetLayerMask(16);
        f.SetNormalAngle(80,100);
        Check(Physics2D.OverlapPoint(point,f,couple) == 2 && couple[0].name == "Z-1" && couple[1].name == "Z2" &&
            Physics2D.OverlapPoint(point,f,full) == 3 && full[2].name == "Z3", "sobreposição em ordem de Z");
        Check(Physics2D.OverlapCircle(point,1,f,couple) == 2 && couple[0] == full[0] &&
            Physics2D.OverlapCircle(point,1,f,full) == 3 && full.Count == 3, "círculo ignora normais");
        f.SetDepth(2,3);
        Check(Physics2D.OverlapBox(point,small,25,f,couple) == 2 && couple[0].name == "Z2" &&
            Physics2D.OverlapBox(point,small,25,f,full) == 2 && full[1].name == "Z3", "caixa com profundidade");
        f.useOutsideDepth = true;
        Check(Physics2D.OverlapArea(point+small,point-small,f,couple) == 1 && couple[0].name == "Z-1" &&
            couple[1].name == "Z3" && Physics2D.OverlapArea(point-small,point+small,f,full) == 1, "área externa");
        f.ClearDepth();
        Check(Physics2D.OverlapCapsule(point,size,axis,35,f,couple) == 2 && couple[0].name == "Z-1" &&
            Physics2D.OverlapCapsule(point,size,axis,35,f,full) == 3 && full[2].name == "Z3", "cápsula por Z");
        f.SetLayerMask(0);
        Check(Physics2D.OverlapCircle(point,1,f,full) == 0 && full.Count == 0, "máscara vazia limpa a lista");
        Game.Win("Filtros");
    }
}`,
      },
    ]
    const w = world(validate(p))
    try {
      w.step()
      assert.equal(w.status, 'won', (unity ? 'UnityEngine' : 'Somnium') + ' · ' + w.result)
    } finally {
      w.dispose()
    }
  }
}
