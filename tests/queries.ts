// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { entity, part, project, validate, vec } from '../engine/model'
import { forward, raycast } from '../engine/ray'
import type { Project } from '../engine/model'
import type { World } from '../engine/world'

test('C++ · mira 2D/3D, direção da câmera e independência dos acertos', () => {
  const a = entity('A', {
    position: vec(-5, 0, 9),
    scale: vec(4, -2, 0.01),
    collider: part('collider', { shape: 'sphere' }),
  })
  const b = entity('B', {
    position: vec(-5, 0, 2),
    collider: part('collider', { size: vec(2, 2, 2) }),
  })
  const direction = forward(vec(0, 90, 0))
  assert.ok(Math.abs(direction[0] + 1) < 1e-12 && Math.abs(direction[2]) < 1e-12)
  assert.equal(raycast(vec(), direction, [a, b]), undefined)
  const origin = vec(0, 0, 42)
  const first = raycast(origin, vec(-3, 0, 1), [a, b], 4, 2)
  assert.equal(first?.entity, b)
  assert.equal(first?.distance, 4)
  b.active = false
  assert.equal(raycast(origin, direction, [a, b], 4, 2)?.entity, a)
  assert.equal(raycast(origin, direction, [a, b], 3.99, 2), undefined)
  assert.equal(raycast(origin, vec(), [a], 5, 2), undefined)
  const next = raycast(vec(-5, 0, 10), forward(vec()), [a])
  assert.ok(next && Math.abs(next.distance - 0.995) < 1e-12)
  assert.deepEqual(first?.point, vec(-4, 0, 42))
})

// As verificações rodam em C# no próprio jogo, através da VM e da ponte do World.
export function testQueries(world: (p: Project) => World) {
  function run(p: Project, methods: string, unity = false) {
    p.scripts = [
      {
        id: 'probe',
        name: 'Probe.cs',
        code: `
using ${unity ? 'UnityEngine' : 'Somnium'};
public class Probe : ${unity ? 'MonoBehaviour' : 'SomniumBehaviour'} {
    void Check(bool ok, string step) {
        if (ok) return;
        Game.Lose(step);
        throw new System.Exception(step);
    }
    ${methods}
}`,
      },
    ]
    p.scenes[0].entities.push(
      entity('Sonda', { components: [{ id: 'sensor', script: 'probe', enabled: true, values: {} }] }),
    )
    const w = world(validate(p))
    try {
      w.step()
      assert.equal(w.status, 'won', w.result || 'A sonda C# não terminou suas consultas.')
    } finally {
      w.dispose()
    }
  }

  function volumes(mode: '2D' | '3D') {
    const p = project('Varredura ' + mode, mode)
    p.scenes[0].entities.push(
      entity('Origem', { collider: part('collider', { shape: 'capsule' }) }),
      entity('Oculto', { active: false, position: vec(3, 0, 0), collider: part('collider', { layer: 4 }) }),
      entity('Porta', {
        position: vec(2, 0, 0),
        collider: part('collider', { sensor: true, layer: 2, size: vec(0.2, 2, 2) }),
      }),
      entity('Parede', {
        position: vec(5, 0, mode === '2D' ? 37 : 0),
        collider: part('collider', { layer: 4, size: vec(2, 2, 2) }),
      }),
      entity('Pilar', {
        position: vec(8, 0, 0),
        collider: part('collider', { shape: 'capsule', layer: 8, size: vec(2, 6, 2) }),
      }),
      entity('Bola', {
        position: vec(11, 0, 0),
        collider: part('collider', { shape: 'sphere', layer: 16, size: vec(2, 2, 2) }),
      }),
    )
    return p
  }
  run(
    volumes('3D'),
    `
    void Start() {
        var origin = Vector3.zero;
        var dir = Vector3.right * 7;
        var ray = new Ray(origin, dir);
        Check(Physics.SphereCast(ray,.5f,out var h) && h.gameObject.name == "Porta" &&
            Mathf.Approximately(h.distance,1.4f), "ignorar sobreposição inicial");
        Check(Physics.SphereCast(origin,.5f,dir,out h,3.5f,includeTriggers:false) &&
            h.normal == Vector3.left && h.point == new Vector3(4,0,0) && h.distance == 3.5f, "ponto da superfície");
        Check(!Physics.SphereCast(ray,.5f,3.49f,4) && !Physics.SphereCast(origin,.5f,dir,layerMask:0), "alcance e máscara");
        Check(Physics.SphereCast(origin,0,dir,out h,4,4) && h.distance == 4, "raio zero");
        Check(!Physics.SphereCast(origin,.5f,Vector3.zero) && !Physics.SphereCast(origin,-1,dir), "entrada inválida");
        var high = new Vector3(0,1.6f,0);
        Check(Physics.SphereCast(high,1,dir,out h,5,4) && Mathf.Approximately(h.distance,3.2f) &&
            Vector3.Distance(h.point,new Vector3(4,1,0)) < .0001f &&
            Vector3.Distance(h.normal,new Vector3(-.8f,.6f,0)) < .0001f, "aresta arredondada");
        Check(!Physics.SphereCast(new Vector3(0,1.8f,1.8f),1,dir,5,4), "canto externo");
        Check(Physics.SphereCast(origin,.5f,dir,out h,10,8) && h.collider is CapsuleCollider &&
            h.distance == 6.5f && h.point.x == 7, "parede da cápsula");
        Check(Physics.SphereCast(origin,.5f,dir,out h,10,16) && h.collider is SphereCollider &&
            h.distance == 9.5f && h.point.x == 10, "esfera");
        var start = new Vector3(2,-3,1.5f);
        var end = new Vector3(8,3,1.5f);
        Check(Physics.CheckCapsule(start,end,.5f,4) && !Physics.CheckCapsule(end,start,.49f,4), "segmento diagonal");
        var same = new Vector3(3.5f,0,0);
        Check(Physics.CheckCapsule(same,same,.5f,4) && !Physics.CheckCapsule(same,same,.49f,4), "segmento degenerado");
        var all = Physics.OverlapCapsule(origin,Vector3.right*11,.1f,~1,false);
        Check(all.Length == 3 && all[0] is BoxCollider && all[1] is CapsuleCollider && all[2] is SphereCollider, "todos os sólidos");
        Check(!Physics.CheckCapsule(origin,dir,0,2,false) && Physics.CheckCapsule(origin,dir,0,2), "gatilhos");
        var reverse = new Ray(new Vector3(13,0,0),Vector3.left);
        var list = Physics.SphereCastAll(reverse,.5f,13,~1);
        Check(list.Length == 4 && list[0].collider is SphereCollider && list[0].distance == .5f &&
            list[1].collider is CapsuleCollider && list[2].distance == 6.5f && list[3].gameObject.name == "Porta",
            "ordem por distância e gatilho");
        Check(Physics.SphereCastAll(origin,.5f,dir,3.49f,4).Length == 0, "nenhum impacto no alcance");
        var rays = Physics.RaycastAll(ray,10,~1,false);
        Check(rays.Length == 3 && rays[0].distance == 4 && rays[2].distance == 10, "raios até o limite");
        Check(Physics.queriesHitTriggers && Physics2D.queriesHitTriggers, "padrão inicial");
        Check(!Physics.Raycast(ray,10,2,QueryTriggerInteraction.Ignore) &&
            Physics.Raycast(origin,dir,out h,10,2,QueryTriggerInteraction.Collide), "enum explícito");
        Physics.queriesHitTriggers = false;
        Check(Physics2D.queriesHitTriggers && !Physics.Raycast(ray,10,2) &&
            !Physics.Linecast(origin,dir,out h,2,QueryTriggerInteraction.UseGlobal), "global 3D independente");
        Check(Physics.SphereCast(ray,.25f,out h,layerMask:2,queryTriggerInteraction:QueryTriggerInteraction.Collide)
            && h.gameObject.name == "Porta", "enum nomeado");
        Check(Physics.SphereCastAll(origin,.1f,dir,10,2).Length == 0 &&
            Physics.RaycastAll(origin,dir,10,2,QueryTriggerInteraction.Collide).Length == 1, "vários acertos 3D");
        var pos = new Vector3(2,0,0);
        Check(!Physics.CheckSphere(pos,.2f,2) && Physics.OverlapSphere(pos,.2f,2,QueryTriggerInteraction.Collide).Length == 1 &&
            !Physics.CheckCapsule(origin,dir,.1f,2) && Physics.OverlapCapsule(origin,dir,.1f,2,true).Length == 1, "volumes 3D");
        Check(Physics.Raycast(ray,10,2,true) && Physics.SphereCast(ray,.1f,layerMask:2,includeTriggers:true),
            "compatibilidade de bool explícito");
        Game.Win();
    }`,
    true,
  )
  run(
    volumes('2D'),
    `
    void Start() {
        var origin = Vector2.zero;
        var dir = Vector2.right * 3;
        var h = Physics2D.CircleCast(origin,.5f,dir);
        Check(h && h.gameObject.name == "Porta" && Mathf.Approximately(h.distance,1.4f), "gatilho próximo");
        Check(Physics2D.CircleCast(origin,.5f,dir,out h,3.5f,includeTriggers:false) && h.distance == 3.5f &&
            h.point == new Vector2(4,0) && h.centroid == new Vector2(3.5f,0), "ponto e centro");
        Check(!Physics2D.CircleCast(origin,.5f,dir,3.49f,4) && !Physics2D.CircleCast(origin,.5f,dir,layerMask:0), "alcance");
        var side = Physics2D.CircleCast(new Vector2(0,2.9f),.5f,dir,10,8);
        Check(side && side.collider is CapsuleCollider2D && Mathf.Approximately(side.distance,6.8f) &&
            Vector2.Distance(side.normal,new Vector2(-.8f,.6f)) < .0001f, "ponta da cápsula");
        var p = new Vector2(5,0);
        var horizontal = CapsuleDirection2D.Horizontal;
        var vertical = CapsuleDirection2D.Vertical;
        Check(Physics2D.OverlapCapsule(p,new Vector2(8,1),horizontal,0).name == "Porta", "primeiro gatilho");
        Check(Physics2D.OverlapCapsule(p,new Vector2(8,1),horizontal,0,includeTriggers:false).name == "Parede", "primeiro sólido");
        var group = Physics2D.OverlapCapsuleAll(p,new Vector2(1,8),vertical,90);
        Check(group.Length == 3 && group[2] is CapsuleCollider2D, "quarto de volta");
        Check(Physics2D.OverlapCapsuleAll(p,new Vector2(8,1),horizontal,45).Length == 2, "oblíqua");
        Check(Physics2D.OverlapCapsule(p,new Vector2(1,8),vertical,0,8) == null, "máscara sem acerto");
        var list = Physics2D.CircleCastAll(new Vector2(13,0),.5f,Vector2.left,13,~1,false);
        Check(list.Length == 3 && list[0].distance == .5f && list[0].centroid.x == 12.5f &&
            list[1].collider is CapsuleCollider2D && list[2].gameObject.name == "Parede", "vários discos");
        Check(Physics2D.RaycastAll(origin,dir,10,~1).Length == 4, "raios XY");
        Check(Physics.queriesHitTriggers && Physics2D.queriesHitTriggers, "novo mundo restaura o filtro 3D");
        Physics2D.queriesHitTriggers = false;
        Check(Physics.queriesHitTriggers && !Physics2D.Raycast(origin,dir,10,2) &&
            !Physics2D.CircleCast(origin,.1f,dir,10,2), "global 2D independente");
        Check(Physics2D.OverlapCircle(new Vector2(2,0),.1f,2).Length == 0 &&
            Physics2D.OverlapCircle(new Vector2(2,0),.1f,2,true).Length == 1 &&
            Physics2D.Linecast(origin,dir,layerMask:2,includeTriggers:true), "bool explícito 2D");
        Game.Win();
    }`,
  )
  run(
    volumes('3D'),
    `
    void Start() {
        var a = new Vector3(0,-3,-1);
        var b = new Vector3(0,3,1);
        var d = Vector3.right * 8;
        Check(Physics.CapsuleCast(a,b,.5f,d,out var h,3.5f,4) && h.distance == 3.5f &&
            h.point.x == 4 && h.normal == Vector3.left, "lateral de cápsula oblíqua");
        Check(!Physics.CapsuleCast(b,a,.5f,d,3.49f,4) && Physics.CapsuleCast(b,a,.5f,d,3.5f,4,false),
            "alcance inclusivo e inversão das pontas");
        Check(!Physics.CapsuleCast(a,b,0,d) && !Physics.CapsuleCast(a,b,-1,d) &&
            !Physics.CapsuleCast(a,b,1,Vector3.zero) && !Physics.CapsuleCast(a,b,1,d,layerMask:0), "entrada vazia");
        var list = Physics.CapsuleCastAll(a,b,.5f,d,10,~0,QueryTriggerInteraction.Ignore);
        Check(list.Length == 4 && list[0].distance == 0 && list[0].point == Vector3.zero &&
            list[0].normal == Vector3.left && list[1].distance == 3.5f && list[2].distance == 6.5f &&
            list[3].distance == 9.5f, "início sobreposto, ordem e sensores");
        Check(Physics.CapsuleCast(a,b,.5f,d,out h) && h.collider.isTrigger && Mathf.Approximately(h.distance,1.4f),
            "primeiro alvo fora da sonda");
        var p = new Vector3(0,1.6f,0);
        Check(Physics.CapsuleCast(p,p,1,d,out h,5,4) && Mathf.Approximately(h.distance,3.2f) &&
            Vector3.Distance(h.point, new Vector3(4,1,0)) < .0001f, "segmento degenerado");
        var wall = GameObject.Find("Parede").GetComponent<Collider>();
        var ray = new Ray(Vector3.zero,d);
        Check(wall.Raycast(ray,out h,4) && h.collider == wall && h.distance == 4 &&
            !wall.Raycast(ray,out _,3.99f), "raio no colisor escolhido");
        wall.gameObject.SetActive(false);
        Check(!wall.Raycast(ray,out h,10), "alvo desativado");
        Game.Win();
    }`,
    true,
  )
  for (const shape of ['box', 'sphere', 'capsule'] as const) {
    const bodies = volumes('3D')
    const source = bodies.scenes[0].entities.find((e) => e.name === 'Origem')!
    source.scale = vec(-2, 2, 2)
    source.collider = part('collider', {
      shape,
      type: 'dynamic',
      offset: vec(0.25, 0, 0),
      size: vec(1, 2, 1),
      mask: 1 | 2 | 4 | 8,
    })
    run(
      bodies,
      `
    void Start() {
        var source = GameObject.Find("Origem");
        var body = source.GetComponent<Rigidbody>();
        var d = Vector3.right * 6;
        var pos = body.position;
        Check(body.SweepTest(d,out var hit) && hit.collider.isTrigger &&
              Mathf.Approximately(hit.distance,${shape === 'box' ? '.6495f' : '.65f'}), "sensor e offset " + source.name);
        var list = body.SweepTestAll(d,10,QueryTriggerInteraction.Ignore);
          Check(list.Length == 2 && Mathf.Approximately(list[0].distance,${shape === 'box' ? '2.745f' : '2.75f'}) &&
              list[1].distance == 5.75f,
            "máscara, escala e alvos");
        Physics.IgnoreCollision(source.GetComponent<Collider>(), list[0].collider);
        Physics.queriesHitTriggers = false;
        Check(body.SweepTest(d,out hit) && hit.collider == list[1].collider, "ignorar par");
        Physics.IgnoreLayerCollision(0,3);
        Check(!body.SweepTest(d,out hit) && body.SweepTestAll(Vector3.zero).Length == 0 &&
            body.position == pos, "ignorar camada sem mover");
        Game.Win();
    }`,
      true,
    )
  }
  for (const unity of [false, true]) {
    run(
      volumes('2D'),
      `
    void Start() {
        var o = Vector2.zero;
        var d = Vector2.right * 3;
        var vertical = CapsuleDirection2D.Vertical;
        var size = new Vector2(1,3);
        var hit = Physics2D.CapsuleCast(o,size,vertical,0,d,5,4,37,37);
        Check(hit && hit.collider is BoxCollider2D && hit.normal == Vector2.left &&
            Mathf.Approximately(hit.distance, ${unity ? '3.505f' : '3.5f'}) &&
            Mathf.Approximately(hit.point.x, ${unity ? '3.9975f' : '4f'}) &&
            hit.centroid == new Vector2(hit.distance,0), "distância, ponto e centro 2D");
        Check(!Physics2D.CapsuleCast(o,size,vertical,0,d,5,4,maxDepth:36) &&
            !Physics2D.CapsuleCast(o,new Vector2(-1,1),vertical,0,d), "profundidade e volume inválido");
        Physics2D.queriesHitTriggers = false;
        var hits = Physics2D.CapsuleCastAll(o,size,vertical,90,d,12,~1);
        Check(hits.Length == 3 && Mathf.Approximately(hits[0].distance,${unity ? '2.505f' : '2.5f'}) &&
            hits[1].collider is CapsuleCollider2D && hits[2].collider is CircleCollider2D,
            "ângulo e ordem dos acertos");
        Check(Physics2D.CapsuleCastAll(o,size,vertical,0,d,10,2,includeTriggers:true).Length == 1,
            "sensor explícito");
        Game.Win();
    }`,
      unity,
    )
  }
  const points = volumes('2D')
  points.scenes[0].entities.push(
    entity('Fundo', { position: vec(2, 0, 7), collider: part('collider', { shape: 'sphere', layer: 32 }) }),
    entity('Frente', {
      position: vec(2, 0, -5),
      collider: part('collider', { shape: 'capsule', layer: 64, size: vec(1, 4, 1) }),
    }),
  )
  run(
    points,
    `
    void Start() {
        Check(Physics2D.queriesHitTriggers, "novo mundo restaura o filtro 2D");
        var p = new Vector2(2,0);
        var hits = Physics2D.OverlapPointAll(p);
        Check(hits.Length == 3 && hits[0].name == "Frente" && hits[1].isTrigger && hits[2].name == "Fundo",
            "ordem de profundidade");
        Check(Physics2D.OverlapPoint(p) == hits[0] && Physics2D.OverlapPoint(p,~0,-1,1) == hits[1] &&
            Physics2D.OverlapPoint(p,32,minDepth:7,maxDepth:7) == hits[2], "limites inclusivos");
        Check(Physics2D.OverlapPointAll(new Vector2(2.49f,.49f),32).Length == 0 &&
            Physics2D.OverlapPointAll(p,0).Length == 0, "canto externo e máscara");
        Physics2D.queriesHitTriggers = false;
        Check(Physics2D.OverlapPoint(p,2) == null && Physics2D.OverlapPointAll(p).Length == 2 &&
            Physics2D.OverlapPoint(p,2,includeTriggers:true) == hits[1], "filtro de ponto");
        Check(Physics2D.OverlapCircle(p,.1f,2) == null &&
            !Physics2D.CircleCast(Vector2.zero,.1f,Vector2.right,4,2), "conversor de scripts Unity");
        Physics2D.queriesHitTriggers = true;
        Check(Physics2D.OverlapCircle(p,.1f,2) == hits[1] &&
            Physics2D.CircleCastAll(Vector2.zero,.1f,Vector2.right,4,2).Length == 1, "reativar gatilhos");
        Game.Win();
    }`,
    true,
  )
  run(
    project('Cápsula espacial', '3D'),
    `
    void Start() {
        var alvo = new GameObject("Pilar");
        var c = alvo.AddComponent<CapsuleCollider>();
        c.radius = 1;
        c.height = 6;
        c.direction = 2;
        c.center = new Vector3(5,0,0);
        Check(c.direction == 2 && c.radius == 1 && c.height == 6 && c.bounds.size == new Vector3(2,2,6), "eixo Z");
        Check(alvo.GetComponent<Collider>() == c && alvo.GetComponent<BoxCollider>() == null, "identidade");
        Check(Physics.Raycast(new Vector3(0,0,2.6f), Vector3.right, out var hit, 5)
          && hit.collider == c && Mathf.Approximately(hit.distance,4.2f)
          && Vector3.Distance(hit.normal, new Vector3(-.8f,0,.6f)) < .0001f, "calota");
        Check(c.ClosestPoint(new Vector3(1,0,1)) == new Vector3(4,0,1), "lateral");
        Check(c.ClosestPoint(new Vector3(5,0,8)) == new Vector3(5,0,3), "ponta");
        Check(!Physics.CheckSphere(new Vector3(4,0,3),.4f) && Physics.CheckSphere(new Vector3(4,0,3),.42f), "área");
        c.direction = 0;
        Check(c.height == 6 && c.radius == 1 && Physics.Raycast(Vector3.zero,Vector3.right,out hit) &&
            hit.distance == 2, "mudar eixo");
        Game.Win();
    }`,
  )
  run(
    project('Cápsula plana', '2D'),
    `
    void Start() {
        var alvo = new GameObject("Túnel");
        var c = alvo.AddComponent<CapsuleCollider2D>();
        c.direction = CapsuleDirection2D.Horizontal;
        c.size = new Vector2(6,2);
        c.offset = new Vector2(0,5);
        Check(c.direction == CapsuleDirection2D.Horizontal && c.bounds.size == new Vector3(6,2,0), "eixo X");
        Check(Physics2D.Raycast(Vector2.zero, Vector2.up, out var hit) && hit.distance == 4 &&
            hit.collider == c && hit.normal == Vector2.down, "lateral XY");
        Check(c.ClosestPoint(new Vector2(10,5)) == new Vector2(3,5), "ponta XY");
        Check(Physics2D.OverlapCircleAll(new Vector2(3,6),.4f).Length == 0, "canto externo");
        c.direction = CapsuleDirection2D.Vertical;
        c.size = new Vector2(2,6);
        Check(Physics2D.Raycast(Vector2.zero,Vector2.up).distance == 2, "mudar eixo");
        Game.Win();
    }`,
  )
  const space = project('Radar', '3D')
  const group = entity('Grupo'),
    hidden = entity('Oculto', { active: false })
  const tag = 'Farol,Água|Luz'
  space.scenes[0].entities.push(
    hidden,
    entity('Filho inativo', { tag, parent: hidden.id }),
    entity('Desativado', { active: false, collider: part('collider') }),
    entity('Sensor', { position: vec(0, 0, -1.5), collider: part('collider', { sensor: true }) }),
    entity('Pórtico', {
      tag,
      position: vec(0.25, 0, -6),
      scale: vec(-2, 1, 4),
      collider: part('collider', { layer: 2, mask: 0, size: vec(2, 2, 1), offset: vec(-0.25, 0, 1) }),
    }),
    entity('Esfera', {
      position: vec(0, 0, -10),
      scale: vec(4, 2, 6),
      collider: part('collider', { shape: 'sphere', layer: 4 }),
    }),
    entity('Empate', {
      position: vec(0, 0, -4),
      scale: vec(2, 2, 2),
      collider: part('collider', { layer: 8 }),
    }),
    entity('Longe', {
      position: vec(1024, 0, -100000),
      scale: vec(0.002, 0.002, 0.002),
      collider: part('collider', { shape: 'sphere', layer: 16 }),
    }),
    group,
    entity('Filho', { parent: group.id, tag }),
  )
  run(
    space,
    `
    void Start() {
        var o = Vector3.zero;
        var d = Vector3.forward;
        var portal = GameObject.Find("Pórtico");
        const string tagName = "Farol,Água|Luz";
        var lights = GameObject.FindGameObjectsWithTag(tagName);
        Check(lights.Length == 2 && lights[0] == portal && lights[1].name == "Filho", "hierarquia");
        Check(GameObject.FindWithTag(tagName) == portal && GameObject.FindWithTag("farol,Água|Luz") == null, "etiqueta exata");
        Check(Physics.Raycast(o, d * 8, out var h) && h.distance == 1 && h.collider.isTrigger, "sensor");
        Check(Physics.Raycast(o, d, out h, 3, 2 | 8, false) && h.gameObject == portal, "empate");
        Check(h.point == new Vector3(0,0,-3) && h.normal == Vector3.back && h.distance == 3, "face");
        Check(h.collider == portal.GetComponent<Collider>() && h.transform == portal.transform &&
              h.rigidbody == portal.GetComponent<Rigidbody>(), "componentes");
        Check(!Physics.Raycast(o, d, out h, 2.99f, includeTriggers:false) && h.collider == null, "alcance");
        Check(!Physics.Raycast(o, d, layerMask:0) && !Physics.Raycast(o, Vector3.zero), "máscara e direção");
        Check(Physics.Raycast(new Vector3(0,0,-5), Vector3.right, out h, 0, 2)
              && h.distance == 0 && h.normal == Vector3.left && h.point == new Vector3(0,0,-5), "origem na caixa");
        Check(Physics.Raycast(new Vector3(2,0,-5), Vector3.right, out h, 0, 2) && h.normal == Vector3.right, "superfície");
        Check(Physics.Raycast(new Vector3(1,0,0), d, out h, 10, 4) && h.distance == 10 && h.normal == Vector3.right, "tangência");
        Check(Physics.Raycast(new Vector3(.6f,0,0), d, out h, 10, 4) && Mathf.Approximately(h.distance,9.2f)
              && Vector3.Distance(h.normal,new Vector3(.6f,0,.8f)) < .0001f, "normal da esfera");
        Check(Physics.Raycast(new Vector3(0,0,-10), Vector3.up, out h, 0, 4)
              && h.distance == 0 && h.normal == Vector3.down, "origem na esfera");
        Check(!Physics.Raycast(new Vector3(1024.0013f,0,0), d, layerMask:16), "esfera pequena e distante");
        var area = Physics.OverlapSphere(o,3,1|2|4);
        Check(area.Length == 2 && area[0].isTrigger && area[1].gameObject == portal, "esfera de busca");
        Check(Physics.OverlapSphere(new Vector3(2.75f,1.75f,-5),1,2).Length == 0, "canto da caixa");
        Check(Physics.OverlapSphere(new Vector3(0,0,-8),1,4).Length == 1, "esferas tangentes");
        portal.transform.localEulerAngles = new Vector3(0,45,0);
        Physics.SyncTransforms();
        Check(Physics.Raycast(o,d,out h,4,2|8) && h.gameObject.name=="Empate", "giro desfaz empate");
        Check(Physics.Raycast(o,d,out h,4,2) && h.gameObject==portal && h.distance>3.06f && h.distance<3.08f
              && h.normal.x<-.70f && h.normal.z>.70f, "face e centro local girados");
        portal.SetActive(false);
        Check(!Physics.Raycast(o,d,layerMask:2) && GameObject.FindWithTag(tagName) == lights[1], "desativação");
        GameObject.Find("Grupo").Destroy();
        Check(GameObject.FindGameObjectsWithTag(tagName).Length == 0, "destruição pendente do pai");
        Game.Win("Radar");
    }`,
  )

  const plane = project('Sonda plana', '2D')
  plane.scenes[0].entities.push(
    entity('Disco', {
      position: vec(4, 0.25, 100),
      scale: vec(4, -2, 0.002),
      collider: part('collider', { layer: 8, shape: 'sphere', offset: vec(0, -0.25, 0) }),
    }),
    entity('Sensor', { position: vec(1, 0, -20), collider: part('collider', { sensor: true, layer: 4 }) }),
    entity('Mapa', {
      position: vec(10, 0, -2),
      scale: vec(2, 1, 1),
      tiles: part('tiles', {
        cell: 1,
        solid: true,
        data: { '0,0': '#ffffff', '1,0': '#ffffff', '0,1': '#ffffff', '1,1': '#ffffff' },
      }),
    }),
  )
  run(
    plane,
    `
    void Start() {
        var o = Vector2.zero;
        var d = Vector2.right;
        RaycastHit2D h = Physics2D.Raycast(o,d*2);
        Check(h && h.collider.isTrigger && h.distance == .5f, "sensor plano");
        Check(Physics2D.Raycast(o,d,out h,3,includeTriggers:false)
              && h.point == new Vector2(3,0) && h.normal == Vector2.left, "disco XY");
        Check(Physics2D.OverlapCircle(o,3,includeTriggers:false).Length == 1, "círculo sem sensores");
        var map = GameObject.Find("Mapa");
        var collider = map.GetComponent<Collider>();
        Check(collider != null && collider.attachedRigidbody == null, "mapa sólido");
        Check(Physics2D.Raycast(o,d,out h,9,1) && h.collider == collider && h.distance == 9, "linha de blocos");
        Check(Physics2D.OverlapCircle(new Vector2(10,.5f),.1f,1).Length == 1, "duas linhas do mesmo mapa");
        Check(Physics2D.OverlapCapsuleAll(new Vector2(10,.5f),new Vector2(.2f,3),CapsuleDirection2D.Vertical,0,1)
            .Length == 1, "mapa sem duplicação");
        Check(Physics2D.CircleCast(o,.5f,d,9,1).distance == 8.5f, "varredura da linha sólida");
        var rows = Physics2D.CircleCastAll(new Vector2(10,-3),.25f,Vector2.up,10,1);
        Check(rows.Length == 1 && rows[0].distance == 2.25f && rows[0].collider == collider, "linhas sem repetição");
        var swept = Physics2D.CapsuleCastAll(o,new Vector2(1,4),CapsuleDirection2D.Vertical,0,d,10,1);
        Check(swept.Length == 1 && swept[0].distance == 8.5f && swept[0].collider == collider,
            "cápsula intercepta duas linhas, um só resultado");
        map.transform.position = new Vector3(20,0,-2);
        map.transform.localScale = new Vector3(-2,2,1);
        Check(Physics2D.Raycast(o,d,layerMask:1).distance == 17, "mapa movido antes da física");
    }
    void LateUpdate() {
        Check(Physics2D.Raycast(Vector2.zero,Vector2.right,layerMask:1).distance == 17, "mapa após a física");
        Game.Win("Sonda plana");
    }`,
  )
}
