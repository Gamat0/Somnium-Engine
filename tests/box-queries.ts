// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { entity, part, project, validate, vec } from '../engine/model'
import type { Project } from '../engine/model'
import type { World } from '../engine/world'

export function testBoxQueries(world: (p: Project) => World) {
  function run(p: Project, code: string, unity: boolean) {
    p.scripts = [
      {
        id: 'sonda',
        name: 'Sonda.cs',
        code: `
using ${unity ? 'UnityEngine' : 'Somnium'};
public class Sonda : ${unity ? 'MonoBehaviour' : 'SomniumBehaviour'} {
    void Check(bool ok, string step) {
        if (ok) return;
        Game.Lose(step);
        throw new System.Exception(step);
    }
    void Start() {
        ${code}
        Game.Win();
    }
}`,
      },
    ]
    p.scenes[0].entities.push(
      entity('Sonda', { components: [{ id: 'teste', script: 'sonda', enabled: true, values: {} }] }),
    )
    const w = world(validate(p))
    try {
      w.step()
      assert.equal(w.status, 'won', w.result || 'A sonda de caixa não concluiu as consultas.')
    } finally {
      w.dispose()
    }
  }

  const volume = project('Caixa orientada', '3D')
  volume.scenes[0].entities.push(
    entity('Origem', { collider: part('collider', { size: vec(2, 2, 2) }) }),
    entity('Inativo', { active: false, position: vec(1.5, 0, 0), collider: part('collider', { layer: 4 }) }),
    entity('Sensor', {
      position: vec(2, 0, 0),
      collider: part('collider', { layer: 2, sensor: true, size: vec(0.2, 2, 2) }),
    }),
    entity('Parede', {
      position: vec(3.5, 0, 0),
      scale: vec(2, -2, 2),
      collider: part('collider', { layer: 4, offset: vec(0.5, 0, 0) }),
    }),
    entity('Pilar', {
      position: vec(8, 0, 0),
      collider: part('collider', { layer: 8, shape: 'capsule', size: vec(2, 6, 2) }),
    }),
    entity('Bola', {
      position: vec(12, 0, 0),
      collider: part('collider', { layer: 16, shape: 'sphere', size: vec(2, 2, 2) }),
    }),
    entity('Aresta', {
      position: vec(0.25, 0, 1.75),
      collider: part('collider', { layer: 32, size: vec(2, 2, 2) }),
    }),
  )
  run(
    volume,
    `
        var o = Vector3.zero;
        var h = Vector3.one * .5f;
        var d = Vector3.right * 7;
        var q = Quaternion.identity;
        Check(Physics.BoxCast(o,h,d,out var hit,layerMask:31) && hit.collider.isTrigger &&
            Mathf.Approximately(hit.distance,1.4f), "sair da origem e encontrar o sensor");
        Check(Physics.BoxCast(o,h,d,out hit,q,2.5f,31,QueryTriggerInteraction.Ignore) &&
            hit.point == new Vector3(3,0,0) && hit.normal == Vector3.left && hit.distance == 2.5f,
            "caixa deslocada com escala negativa");
        Check(!Physics.BoxCast(o,h,d,q,2.49f,4) && !Physics.BoxCast(o,h,o) &&
            !Physics.BoxCast(o,h,d,layerMask:0) && !Physics.BoxCast(o,h,d,maxDistance:-1) &&
            !Physics.CheckBox(o,-h), "limites e entradas inválidas");
        var all = Physics.BoxCastAll(o,h,d,q,11,31);
        Check(all.Length == 5 && all[0].distance == 0 && all[0].normal == Vector3.left && all[0].point == o &&
            all[1].collider.isTrigger && all[2].distance == 2.5f && all[3].collider is CapsuleCollider &&
            all[3].distance == 6.5f && all[4].collider is SphereCollider && all[4].distance == 10.5f,
            "todos os acertos, incluindo penetração inicial");
        Check(Physics.BoxCast(new Vector3(0,3.1f,0),h,d,out hit,layerMask:8) &&
            Mathf.Approximately(hit.distance,6.7f) && Vector3.Distance(hit.point,new Vector3(7.2f,2.6f,0)) < .0001f &&
            Vector3.Distance(hit.normal,new Vector3(-.8f,.6f,0)) < .0001f, "ponta de cápsula");
        var turn = Quaternion.Euler(0,0,45);
        Check(Physics.BoxCast(new Vector3(0,2,0),new Vector3(1,.5f,.5f),d,out hit,turn,5,4) &&
            Mathf.Approximately(hit.distance,3.292893f) && Vector3.Distance(hit.point,new Vector3(3,1,0)) < .0001f &&
            Vector3.Distance(hit.normal,new Vector3(-.707107f,.707107f,0)) < .0001f, "face inclinada");
        var edge = new Vector3(.25f,0,1.75f);
        var tilted = new Quaternion(.25f,.25f,.25f,.75f);
        var beam = new Vector3(1.5f,.2f,.2f);
        Check(!Physics.CheckBox(o,beam,tilted,32) && Physics.BoxCast(o,beam,edge,out hit,tilted,.1f,32) &&
            Mathf.Approximately(hit.distance,.07071068f) &&
            Vector3.Distance(hit.point,new Vector3(-.75f,-.76f,.75f)) < .0001f, "separação entre arestas no espaço");
        var slight = new Quaternion(.001f,.001f,.001f,1);
        Check(Physics.BoxCast(o,new Vector3(1,2,1),d,out hit,slight,3,4) &&
            Vector3.Distance(hit.point,new Vector3(3,-1,.995996f)) < .0001f, "arestas quase paralelas");
        var p = new Vector3(2,0,0);
        Physics.queriesHitTriggers = false;
        Check(!Physics.CheckBox(p,h,layerMask:2) && Physics.CheckBox(p,h,q,2,QueryTriggerInteraction.Collide) &&
            !Physics.BoxCast(o,h,d,layerMask:2) && Physics.BoxCast(o,h,d,q,4,2,true), "gatilhos");
        var group = Physics.OverlapBox(new Vector3(7,0,0),new Vector3(.25f,5,.25f),Quaternion.Euler(0,0,90),30);
        Check(group.Length == 3 && group[0] is BoxCollider && group[1] is CapsuleCollider &&
            group[2] is SphereCollider, "sobreposição orientada e ordem da cena");
        Check(!Physics.CheckBox(new Vector3(13.25f,1.25f,0),h,layerMask:16) &&
            Physics.CheckBox(new Vector3(13.5f,0,0),h,layerMask:16), "canto arredondado e tangência");
    `,
    false,
  )

  function plane() {
    const p = project('Retângulo orientado', '2D')
    p.scenes[0].entities.push(
      entity('Disco', {
        position: vec(4, 0, 7),
        collider: part('collider', { layer: 4, shape: 'sphere', size: vec(2, 2, 1) }),
      }),
      entity('Caixa', {
        position: vec(4, 5, -5),
        collider: part('collider', { layer: 8, size: vec(2, 2, 1) }),
      }),
      entity('Sensor', {
        position: vec(2, 0, 0),
        collider: part('collider', { layer: 2, sensor: true, size: vec(0.2, 2, 1) }),
      }),
      entity('Cápsula', {
        position: vec(8, 0, -2),
        collider: part('collider', { layer: 16, shape: 'capsule', size: vec(2, 6, 1) }),
      }),
      entity('Mapa', {
        position: vec(12, 0, -3),
        scale: vec(2, 1, 1),
        tiles: part('tiles', { solid: true, cell: 1, data: { '0,0': '#ffffff', '0,1': '#ffffff' } }),
      }),
    )
    return p
  }
  run(
    plane(),
    `
        var o = Vector2.zero;
        var size = new Vector2(1,3);
        var d = Vector2.right*3;
        var h = Physics2D.BoxCast(o,size,0,d);
        Check(h && h.collider.isTrigger && Mathf.Approximately(h.distance,1.4f), "primeiro sensor 2D");
        Physics2D.queriesHitTriggers = false;
        Check(Physics2D.BoxCast(o,size,0,d,out h,2.5f) && h.collider is CircleCollider2D && h.distance == 2.5f &&
            h.centroid == new Vector2(2.5f,0) && h.point == new Vector2(3,0) && h.normal == Vector2.left,
            "medida geométrica e centro da caixa");
        Check(Physics2D.BoxCast(o,size,90,d,2,4,7,7).distance == 1.5f &&
            !Physics2D.BoxCast(o,size,0,d,10,4,maxDepth:6) && !Physics2D.BoxCast(o,size,0,o) &&
            !Physics2D.BoxCast(o,-size,0,d), "rotação, profundidade e entradas inválidas");
        var a = new Vector2(9,6);
        var b = new Vector2(2,-1);
        var group = Physics2D.OverlapAreaAll(a,b,includeTriggers:true);
        Check(group.Length == 4 && group[0] is BoxCollider2D && group[1] is CapsuleCollider2D &&
            group[2].isTrigger && group[3] is CircleCollider2D && Physics2D.OverlapArea(b,a) == group[0] &&
            Physics2D.OverlapArea(a,b,minDepth:-2,maxDepth:-2) == group[1], "cantos invertidos e ordem por Z");
        Check(Physics2D.OverlapBox(new Vector2(4,2.5f),new Vector2(6,1),90) == group[0] &&
            Physics2D.OverlapBoxAll(new Vector2(4,2.5f),new Vector2(5,1),0).Length == 0 &&
            Physics2D.OverlapBox(o,size,0,minDepth:5,maxDepth:4) == null, "orientação no plano");
        var all = Physics2D.BoxCastAll(o,size,0,d,14);
        Check(all.Length == 3 && all[0].distance == 2.5f && all[1].distance == 6.5f &&
            all[2].distance == 10.5f && all[2].gameObject.name == "Mapa", "varredura sem repetir linhas");
        var maps = Physics2D.OverlapBoxAll(new Vector2(12,.5f),size,0,1);
        Check(maps.Length == 1 && maps[0] == all[2].collider, "mapa único");
        maps[0].transform.position = new Vector3(20,0,-3);
        Check(Physics2D.BoxCast(o,size,0,d,20,1).distance == 18.5f, "mapa movido no callback");
    `,
    false,
  )
  run(
    plane(),
    `
        var o = Vector2.zero;
        var size = new Vector2(1,3);
        var d = Vector2.right;
        var disk = Physics2D.BoxCast(o,size,0,d,10,4);
        var wall = Physics2D.BoxCast(Vector2.up*5,size,0,d,10,8);
        Check(disk && Mathf.Approximately(disk.distance,2.505f) && Mathf.Approximately(disk.point.x,3.0075f) &&
            disk.normal == Vector2.left && Mathf.Approximately(disk.centroid.x,2.505f), "margem do círculo");
        Check(wall && Mathf.Approximately(wall.distance,2.495f) && Mathf.Approximately(wall.point.x,2.9975f) &&
            wall.point.y == 5, "margem da caixa");
        var initial = Physics2D.BoxCastAll(new Vector2(4,0),size,0,d,10,4|16);
        Check(initial.Length == 2 && initial[0].distance == 0 && initial[0].normal == Vector2.left &&
            Mathf.Approximately(initial[0].point.x,3.755f) && initial[1].collider is CapsuleCollider2D,
            "penetração inicial e sequência convertida");
        Check(Physics2D.OverlapBox(new Vector2(4,2.5f),new Vector2(1,6),0).name == "Caixa" &&
            Physics2D.OverlapAreaAll(o,new Vector2(9,6),~0,-2,0).Length == 2, "áreas no código convertido");
    `,
    true,
  )
}
