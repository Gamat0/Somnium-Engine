// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { entity, part, project, validate, vec } from '../engine/model'
import type { Project } from '../engine/model'
import type { World } from '../engine/world'

export function testColliderGeometry(world: (p: Project) => World) {
  function run(mode: '2D' | '3D', code: string) {
    const p = project('Distâncias ' + mode, mode)
    const flat = mode === '2D'
    p.scenes[0].entities.push(
      entity('A', {
        position: vec(-0.5, 0, flat ? 7 : 0),
        scale: vec(-2, 3, flat ? 0.01 : 4),
        collider: part('collider', { shape: 'sphere', offset: vec(0.5, 0, 0) }),
      }),
      entity('B', {
        position: vec(3, 0, flat ? -9 : 0),
        collider: part('collider', { shape: 'sphere', size: vec(2, 2, 2), sensor: true }),
      }),
      entity('X', {
        position: vec(8),
        collider: part('collider', { shape: 'capsule', capsuleAxis: 'x', size: vec(6, 2, 2) }),
      }),
      entity('Y', {
        position: vec(8, 2),
        collider: part('collider', { shape: 'capsule', size: vec(2, 6, 2) }),
      }),
      entity('C', { position: vec(6, 4), collider: part('collider', { size: vec(2, 2, 2) }) }),
      entity('D', {
        position: vec(12),
        collider: part('collider', { size: flat ? vec(2, 2, 2) : vec(4, 1, 2) }),
      }),
      entity('Mapa', {
        position: vec(20),
        tiles: part('tiles', { solid: true, cell: 1, data: { '0,0': '#ffffff' } }),
      }),
      entity('Sonda', { components: [{ id: 'probe', script: 'check', enabled: true, values: {} }] }),
    )
    p.scripts = [
      {
        id: 'check',
        name: 'Medir.cs',
        code: `
using ${flat ? 'UnityEngine' : 'Somnium'};
public class Medir : ${flat ? 'MonoBehaviour' : 'SomniumBehaviour'} {
    void Check(bool ok, string step) {
        if (ok) return;
        Game.Lose(step);
        throw new System.Exception(step);
    }
    bool Near(float a, float b) => Mathf.Abs(a-b) < .0001f;
    ${code}
}`,
      },
    ]
    const w = world(validate(p))
    try {
      w.step()
      assert.equal(w.status, 'won', w.result || 'A medição não foi concluída em ' + mode)
    } finally {
      w.dispose()
    }
  }

  run(
    '2D',
    `
    Collider2D Get(string id) => GameObject.Find(id).GetComponent<Collider2D>();
    void Start() {
        var a = Get("A"); var b = Get("B"); var c = Get("C"); var d = Get("D");
        var x = Get("X"); var y = Get("Y"); var rb = a.attachedRigidbody;
        var right = Vector2.right; var zero = Vector2.zero;
        Physics2D.queriesHitTriggers = false;
        // Dois círculos de raio 1 com centros separados por 3 em XY.
        ColliderDistance2D pair = Physics2D.Distance(a, b);
        Check(pair.isValid && !pair.isOverlapped && pair.distance == 1 && pair.normal == -right &&
            pair.pointA == right && pair.pointB == 2 * right, "distância, escala, centro e Z");
        Check(rb.Distance(b).distance == 1 && rb.OverlapPoint(right) &&
            Physics2D.ClosestPoint(2 * right, rb) == right && rb.ClosestPoint(zero) == zero, "atalhos no corpo");
        b.transform.position = 1.5f * right;
        pair = a.Distance(b);
        Check(pair.isOverlapped && pair.distance == -.5f && pair.normal == right &&
            pair.pointA == right && pair.pointB == .5f * right, "normal entre superfícies sobrepostas");
        var opposite = b.Distance(a);
        Check(opposite.normal == -right && opposite.pointB == pair.pointA &&
            opposite.pointA == pair.pointB, "troca da ordem");
        b.transform.position = 2 * right;
        pair = Physics2D.Distance(a, b);
        Check(pair.distance == 0 && !pair.isOverlapped && pair.normal == right &&
            pair.pointA == pair.pointB, "toque sem penetração");
        b.transform.position = zero;
        pair = a.Distance(b);
        Check(pair.distance == -2 && pair.normal == right && pair.pointA == right &&
            pair.pointB == -right, "centros coincidentes");
        Check(x.OverlapPoint(new Vector2(10.7f,.7f)) && !x.OverlapPoint(new Vector2(10.8f,.8f)) &&
            Physics2D.ClosestPoint(12 * right, x) == 11 * right, "curva da cápsula");
        Check(x.Distance(y).distance == -2 && x.Distance(y).isOverlapped, "segmentos cruzados");
        b.transform.position = new Vector3(3, 1);
        pair = c.Distance(b);
        // Distance soma 0,01 em espaço mundial por caixa 2D.
        Check(Near(pair.distance, Mathf.Sqrt(8)-1.01f) &&
            Vector2.Distance(pair.pointA, new Vector2(5,3) - Vector2.one.normalized*.01f) < .0001f &&
            Vector2.Distance(pair.pointB, new Vector2(3,1) + Vector2.one.normalized) < .0001f,
            "vértice de caixa contra círculo");
        pair = c.Distance(zero, 0, d, 3 * right, 45);
        Check(Near(pair.distance, 1.98f - Mathf.Sqrt(2)) && Vector2.Distance(pair.pointA,1.01f*right) < .0001f &&
            Near(pair.pointB.x, 2.99f-Mathf.Sqrt(2)), "caixas orientadas");
        pair = Physics2D.Distance(x, zero, 90, b, new Vector2(2.25f, 1.7f), 0);
        Check(Near(pair.distance, .25f) && Near(pair.pointA.y, 1.7f) &&
            Vector2.Distance(pair.normal,-right) < .0001f, "pose alternativa do segmento");
        Check(Near(rb.Distance(zero, 90, b, Vector2.up * 3, 0).distance, .5f) &&
            x.transform.position.x == 8 && b.transform.position.x == 3, "deslocamento girado sem mover");
        pair = Physics2D.Distance(x, zero, 27, d, new Vector2(1,2), -16);
        var moved = Physics2D.Distance(x, pair.pointB - pair.pointA, 27, d, new Vector2(1,2), -16);
        Check(pair.isOverlapped && Near(moved.distance, 0) &&
            Vector2.Distance(pair.pointB-pair.pointA, pair.normal*pair.distance)<.0001f,
            "deslocamento mínimo entre formas oblíquas");
        var map = Get("Mapa");
        Check(map.OverlapPoint(20 * right) && !map.OverlapPoint(19 * right) &&
            !map.Distance(a).isValid, "mapa não é uma primitiva única");
        b.gameObject.SetActive(false);
        Check(!Physics2D.Distance(a,b).isValid && !Physics2D.Distance(a,null).isValid &&
            !b.OverlapPoint(new Vector2(3,1)) && b.ClosestPoint(zero) == zero, "inativos");
        Game.Win("Distâncias 2D");
    }`,
  )

  run(
    '3D',
    `
    Collider Get(string id) => GameObject.Find(id).GetComponent<Collider>();
    void Resolve(Collider a, Vector3 pa, Quaternion qa, Collider b, Vector3 pb, Quaternion qb,
        Vector3 normal, float depth, string step) {
        Check(Physics.ComputePenetration(a, pa, qa, b, pb, qb, out var n, out var d) &&
            Near(d, depth) && Vector3.Distance(n,normal)<.0001f, step);
        Check(Physics.ComputePenetration(b, pb, qb, a, pa, qa, out var inv, out var reverse) &&
            Near(reverse, d) && Vector3.Distance(inv,-n)<.0001f, "inversão " + step);
        Check(!Physics.ComputePenetration(a, pa + n * (d+.0001f), qa, b, pb, qb, out _, out _) &&
            Physics.ComputePenetration(a, pa + n * (d-.0001f), qa, b, pb, qb, out _, out _),
            "translação mínima " + step);
    }
    void Start() {
        var a = Get("A"); var b = Get("B"); var c = Get("C"); var d = Get("D");
        var x = Get("X"); var y = Get("Y");
        var q = Quaternion.identity; var turn = Quaternion.Euler(0,0,90);
        var right = Vector3.right; var zero = Vector3.zero;
        Resolve(a,-right*.5f,q,b,1.5f*right,q,-right,.5f,"esferas");
        Check(!Physics.ComputePenetration(a,-right*.5f,q,b,2*right,q,out var n,out var dep) &&
            n == zero && dep == 0, "tangência sem deslocamento");
        Resolve(c,1.25f*right,q,d,zero,turn,right,.25f,"caixa girada");
        // As seis normais das faces indicam sobreposição. Só o produto
        // vetorial das duas arestas detecta a folga entre as caixas.
        var skew = Quaternion.Euler(45,45,0);
        Check(!Physics.ComputePenetration(c,new Vector3(1,-1,-3),q,d,zero,skew,out _,out _),
            "eixo separador entre arestas");
        Resolve(c,new Vector3(1,-1,-2.8f),q,d,zero,skew,new Vector3(0,-1,-Mathf.Sqrt(2)).normalized,
            .093255f,"interseção entre arestas");
        Resolve(x,Vector3.back*.75f,q,y,zero,q,Vector3.back,1.25f,"cápsulas cruzadas");
        var tilt = Quaternion.Euler(23,35,47);
        var axis = tilt * right;
        Resolve(b,3.5f*axis,q,x,zero,tilt,axis,.5f,"extremidade inclinada");
        var edge = new Vector3(1,1).normalized;
        Resolve(x,new Vector3(1.5f,1.5f),Quaternion.Euler(0,0,-45),c,zero,q,
            edge,1-Mathf.Sqrt(.5f),"aresta contra meio da cápsula");
        var vertex = Vector3.one.normalized;
        Resolve(b,Vector3.one*1.5f,q,c,zero,q,vertex,1-Mathf.Sqrt(.75f),"canto arredondado");
        Resolve(b,Vector3.up*.25f,q,c,zero,q,Vector3.up,1.75f,"esfera contida na caixa");
        Check(Vector3.Distance(Physics.ClosestPoint(2*right,d,zero,turn), .5f*right) < .0001f &&
            Physics.ClosestPoint(right*.125f,d,zero,turn) == right*.125f, "projeção e ponto interno");
        Check(Vector3.Distance(Physics.ClosestPoint(axis*7,x,zero,tilt),axis*3)<.0001f &&
            Vector3.Distance(Physics.ClosestPoint(Vector3.up*4,a,zero,turn), Vector3.up*1.5f)<.0001f,
            "rotação do eixo e do centro");
        Check(a.transform.position == -.5f*right && d.transform.position == 12*right &&
            x.transform.position == 8*right, "consultas sem teletransporte");
        Game.Win("Separação 3D");
    }`,
  )
}
