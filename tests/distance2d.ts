// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { entity, part, project, validate, vec } from '../engine/model'
import { world } from './managed'

// Geometria analítica em XY, independente das consultas da cena.
function expectedDistances() {
  type Point = [number, number]
  const expected: Record<string, number[]> = {}
  const cos = Math.sqrt(3) / 2
  // A caixa tem centro local (0,25, −0,5) e gira 30°. A cápsula gira −30°.
  const box = (x: number, y: number): Point => [
    4 + (x + 0.25) * cos - (y - 0.5) / 2,
    -2 + (x + 0.25) / 2 + (y - 0.5) * cos,
  ]
  const cap = (x: number, y: number): Point => [-5 + x * cos + y / 2, 3 - x / 2 + y * cos]
  function pair(name: string, gap: number, axis: Point, a: Point, b: Point) {
    const sign = gap > 0 ? -1 : 1
    const nx = sign * axis[0], ny = sign * axis[1]
    expected[name + '.ab'] = [gap, nx, ny, ...a, ...b, Number(gap < 0)]
    expected[name + '.ba'] = [gap, -nx, -ny, ...b, ...a, Number(gap < 0)]
  }
  function closest(name: string, point: Point, surface?: Point) {
    expected['closest.' + name] = [...point, ...(surface ?? point), Number(!surface)]
  }

  // Círculos de raios 1 e 0,5. Centros coincidentes usam +X nas duas ordens.
  const epsilon = 1 / 4096
  for (const [name, gap] of Object.entries({ gap: 1.5, near: epsilon, tangent: 0, shallow: -epsilon, overlap: -0.25 }))
    pair('circle.' + name, gap, [1, 0], [1, 0], [1 + gap, 0])
  expected['circle.concentric.ab'] = [-1.5, 1, 0, 1, 0, -0.5, 0, 1]
  expected['circle.concentric.ba'] = [-1.5, 1, 0, 0.5, 0, -1, 0, 1]
  closest('circle.inner', [0.25, -0.5])
  closest('circle.outer', [3, 4], [3 / 5, 4 / 5])
  closest('circle.boundary', [1, 0])

  // O vértice avança pela diagonal e cada caixa acrescenta 1 cm à superfície.
  const u = Math.SQRT1_2
  const corner = box(2 + 0.01 * u, 1 + 0.01 * u)
  pair('box.corner', Math.SQRT2 - 0.51, [(cos - 0.5) * u, (cos + 0.5) * u], corner, box(3 - u / 2, 2 - u / 2))
  const up: Point = [-0.5, cos]
  pair('box.overlap', -0.26, up, box(0.75, 1.01), box(0.75, 0.75))
  pair('parallel.gap', 0.48, up, box(1 / 3, 1.01), box(1 / 3, 1.49))
  pair('parallel.overlap', -0.27, up, box(0.5, 1.01), box(0.5, 0.74))
  closest('box.inner', box(0.75, -0.25))
  closest('box.corner', box(3, 2), corner)
  closest('box.face', box(1, 2), box(1, 1.01))

  // Do centro da ponta em (0,1) ao outro centro há um vetor (3,2)/4.
  const length = Math.sqrt(13)
  const dx = 3 / length, dy = 2 / length
  const tip = cap(dx / 2, 1 + dy / 2)
  pair('capsule.tip', length / 4 - 1, [dx * cos + dy / 2, dy * cos - dx / 2], tip, cap(0.75 - dx / 2, 1.5 - dy / 2))
  closest('capsule.inner', cap(0.125, 0.25))
  closest('capsule.tip', cap(0.75, 1.5), tip)
  closest('capsule.side', cap(2, -0.25), cap(0.5, -0.25))
  return expected
}

function scene() {
  const p = project('Distâncias em XY', '2D')
  p.scenes[0].entities.push(
    entity('A', { collider: part('collider', { shape: 'sphere', size: vec(2, 2, 1) }) }),
    entity('B', { position: vec(3, 0, 9), collider: part('collider', { shape: 'sphere' }) }),
    entity('Caixa', {
      position: vec(4, -2),
      rotation: vec(0, 0, 30),
      collider: part('collider', { size: vec(4, 2, 1), offset: vec(0.25, -0.5) }),
    }),
    entity('Outra', {
      rotation: vec(0, 0, 30),
      collider: part('collider', { size: vec(2, 2, 1) }),
    }),
    entity('Cápsula', {
      position: vec(-5, 3),
      rotation: vec(0, 0, -30),
      collider: part('collider', { shape: 'capsule', capsuleAxis: 'y', size: vec(1, 3, 1) }),
    }),
    entity('Sonda', { components: [{ id: 'comparar', script: 'testar', enabled: true, values: {} }] }),
  )
  return p
}

function run(code: string) {
  const p = scene()
  const observed: Record<string, number[]> = {}
  p.scripts = [
    {
      id: 'testar',
      name: 'Testar.cs',
      code: `using UnityEngine;
public class Testar : MonoBehaviour {
    Collider2D Shape(string name) => GameObject.Find(name).GetComponent<Collider2D>();
    void Check(bool ok, string label) {
        if (!ok) { Game.Lose(label); throw new System.Exception(label); }
    }
    ${code}
}`,
    },
  ]
  const errors: string[] = []
  const w = world(validate(p), p.start, {
    sound() {},
    stopSound() {},
    log(text, error) {
      if (error) errors.push(text)
      else if (text.includes(' · ')) {
        const [key, ...values] = text.split(' · ').at(-1)!.split('|')
        observed[key] = values.map(Number)
      }
    },
  })
  try {
    w.step()
    assert.equal(w.status, 'won', errors.join('\n') || w.result || 'Consulta interrompida')
    return observed
  } finally {
    w.dispose()
  }
}

test('Distância 2D · sinais, pontos, rotações e centros coincidentes pela API C#', () => {
  const actual = run(`
    string XY(Vector2 v) => v.x + "|" + v.y;
    void Record(string key, ColliderDistance2D d) {
        Check(d.isValid, key);
        Debug.Log(key + "|" + d.distance + "|" + XY(d.normal) + "|" + XY(d.pointA) + "|" +
            XY(d.pointB) + "|" + (d.isOverlapped ? 1 : 0));
    }
    void Pair(string key, Collider2D a, Collider2D b) {
        Physics2D.SyncTransforms();
        Record(key + ".ab", Physics2D.Distance(a, b));
        Record(key + ".ba", b.Distance(a));
    }
    Vector2 At(Collider2D c, float x, float y) =>
        c.transform.TransformPoint(c.offset + new Vector2(x,y));
    void Closest(string key, Collider2D c, float x, float y) {
        var p = At(c,x,y);
        var q = c.ClosestPoint(p);
        Check(Physics2D.ClosestPoint(p,c) == q, key);
        Debug.Log("closest." + key + "|" + XY(p) + "|" + XY(q) + "|" + (c.OverlapPoint(p) ? 1 : 0));
    }
    void Start() {
        var a = Shape("A"); var b = Shape("B");
        Pair("circle.gap", a, b);
        Closest("circle.inner",a,.25f,-.5f);
        Closest("circle.outer",a,3,4);
        Closest("circle.boundary",a,1,0);
        b.transform.position = new Vector3(1.5f+1f/4096,0);
        Pair("circle.near",a,b);
        b.transform.position = new Vector3(1.5f,0);
        Pair("circle.tangent",a,b);
        b.transform.position = new Vector3(1.5f-1f/4096,0);
        Pair("circle.shallow",a,b);
        b.transform.position = new Vector3(1.25f,0);
        Pair("circle.overlap",a,b);
        b.transform.position = Vector3.zero;
        Pair("circle.concentric",a,b);
        var box = Shape("Caixa");
        b.transform.position = At(box,3,2);
        Pair("box.corner",box,b);
        Closest("box.inner",box,.75f,-.25f);
        Closest("box.corner",box,3,2);
        Closest("box.face",box,1,2);
        b.transform.position = At(box,.75f,1.25f);
        Pair("box.overlap",box,b);
        var other = Shape("Outra");
        other.transform.position = At(box,.5f,2.5f);
        Pair("parallel.gap",box,other);
        other.transform.position = At(box,.5f,1.75f);
        Pair("parallel.overlap",box,other);
        var cap = Shape("Cápsula");
        b.transform.position = At(cap,.75f,1.5f);
        Pair("capsule.tip",cap,b);
        Closest("capsule.inner",cap,.125f,.25f);
        Closest("capsule.tip",cap,.75f,1.5f);
        Closest("capsule.side",cap,2,-.25f);
        Game.Win();
    }`)
  const expected = expectedDistances()
  assert.deepEqual(Object.keys(actual).sort(), Object.keys(expected).sort())
  for (const [key, values] of Object.entries(expected)) {
    assert.equal(actual[key].length, values.length, key)
    values.forEach((value, index) => {
      const result = actual[key][index]
      assert.ok(Math.abs(result - value) <= 0.00001, `${key}[${index}] ${result} ≠ ${value}`)
    })
  }
})

test('Distância 2D · margem mundial por caixa, limites, ponto interno e tangência', () => {
  run(`
    bool Near(float a, float b) => Mathf.Abs(a-b) < .00001f;
    void Start() {
        var a = (BoxCollider2D)Shape("Outra");
        var b = (BoxCollider2D)Shape("Caixa");
        b.offset = Vector2.zero;
        b.size = new Vector2(2,2);
        a.transform.rotation = b.transform.rotation = Quaternion.identity;
        a.transform.position = Vector3.zero;
        foreach (var scale in new [] { Vector3.one, new Vector3(2,.5f,1) }) {
            a.transform.localScale = b.transform.localScale = scale;
            Physics2D.SyncTransforms();
            foreach (var axis in new [] { Vector2.right, Vector2.up }) {
                float half = scale.x*axis.x + scale.y*axis.y;
                Check(Near(Vector2.Dot(a.bounds.extents, axis), half), "bounds sem margem");
                foreach (float offset in new [] { 0, .005f, .02f, 1f }) {
                    var p = axis*(half+offset);
                    var q = a.ClosestPoint(p);
                    Check(a.OverlapPoint(p) == (offset==0), "interior sem margem");
                    Check(Vector2.Distance(q, axis*(half+Mathf.Min(.01f,offset))) < .00001f, "projeção");
                }
                foreach (float gap in new [] { -.125f, 0, .01999f, .02f, .02001f, .75f }) {
                    b.transform.position = axis*(half*2+gap);
                    Physics2D.SyncTransforms();
                    var d = Physics2D.Distance(a,b);
                    Check(d.isValid && Near(d.distance,gap-.02f) && d.isOverlapped == (gap<.02f), "distância");
                    Check(d.normal == (gap>.02f ? -axis : axis), "normal");
                    Check(Near(Vector2.Dot(d.pointA,axis),half+.01f) &&
                        Near(Vector2.Dot(d.pointB,axis),half+gap-.01f), "pontos");
                    if (gap==.02f) Check(d.distance==0 && d.pointA==d.pointB, "tangência");
                }
            }
        }
        Game.Win();
    }`)
})

test('Distância 2D · faces paralelas, ordem e recorte da face incidente em 64 poses', () => {
  run(`
    void Faces(int width, float shift) {
        var a = (BoxCollider2D)Shape("Outra");
        var b = (BoxCollider2D)Shape("Caixa");
        a.size = new Vector2(width,2);
        foreach (int angle in new [] {0, 30}) {
            var r = Quaternion.Euler(0,0,angle);
            Vector2 At(float x, float y) => (Vector2)(r * new Vector3(x,y,0));
            foreach (bool gap in new [] {true, false}) {
                var center = At(shift,gap ? 2.5f : 1.75f);
                var ab = Physics2D.Distance(a,Vector2.zero,angle,b,center,angle);
                var ba = Physics2D.Distance(b,center,angle,a,Vector2.zero,angle);
                var axis = At(0,gap ? -1 : 1);
                Check(ab.isValid && ba.isValid && ab.isOverlapped != gap && ba.isOverlapped != gap, "estado");
                Check(Vector2.Distance(ab.normal,axis) < .00001f && Vector2.Distance(ba.normal,-axis) < .00001f, "normal");
                Check(Mathf.Abs(ab.distance-(gap ? .48f : -.27f)) < .00001f &&
                    Mathf.Abs(ab.distance-ba.distance) < .00001f, "separação");
                float yB = gap ? 1.49f : .74f;
                // Na separação, o ponto divide o deslocamento na proporção das larguras.
                // No contato, recorte a face incidente pela face de apoio com 2 cm de margem.
                float half = width * .5f;
                float left = shift - 1, right = shift + 1;
                float xAB = shift * width / (width + 2), xBA = xAB;
                if (!gap) {
                    xAB = (Mathf.Max(-half-.02f,left) + Mathf.Min(half+.02f,right)) / 2;
                    xBA = (Mathf.Max(-half,left-.02f) + Mathf.Min(half,right+.02f)) / 2;
                }
                Check(xAB >= Mathf.Max(-half,left) && xAB <= Mathf.Min(half,right), "intervalo comum");
                Check(Vector2.Distance(ab.pointA,At(xAB,1.01f)) < .00001f &&
                    Vector2.Distance(ab.pointB,At(xAB,yB)) < .00001f, "pontos AB");
                Check(Vector2.Distance(ba.pointA,At(xBA,yB)) < .00001f &&
                    Vector2.Distance(ba.pointB,At(xBA,1.01f)) < .00001f, "pontos BA");
            }
        }
    }
    void Start() {
        var b = (BoxCollider2D)Shape("Caixa");
        b.offset = Vector2.zero;
        b.size = new Vector2(2,2);
        foreach (int width in new [] {2, 4})
            foreach (float shift in new [] {-.5f, 0f, .5f, 1.5f})
                Faces(width,shift);
        Game.Win();
    }`)
})

test('Distância 2D · SyncTransforms separa pose física, transformação pendente e pose explícita', () => {
  run(`
    bool Near(float a, float b) => Mathf.Abs(a-b) < .00001f;
    void Start() {
        var a = Shape("A"); var b = Shape("Cápsula");
        b.transform.position = new Vector3(8,0,3);
        b.transform.rotation = Quaternion.identity;
        Physics2D.autoSyncTransforms = false;
        b.transform.position = new Vector3(12,0,4);
        b.transform.rotation = Quaternion.Euler(0,0,90);
        b.transform.localScale = new Vector3(2,2,1);
        Physics.SyncTransforms();
        Check(Near(a.Distance(b).distance, 6.5f), "antes da sincronização");
        Check(Near(Physics2D.Distance(a,Vector2.zero,0,b,Vector2.right*8,90).distance,5.5f), "pose explícita");
        Check(Near(a.Distance(b).distance, 6.5f) && b.transform.position.z == 4, "pose original");
        Physics2D.SyncTransforms();
        Check(Near(Physics2D.Distance(a,b).distance,8), "nova pose física");
        Physics2D.autoSyncTransforms = true;
        b.transform.position = new Vector3(10,0,0);
        Check(Near(a.attachedRigidbody.Distance(b).distance,6), "sincronização automática");
        b.gameObject.SetActive(false);
        Check(!a.Distance(b).isValid && !Physics2D.Distance(null,b).isValid, "inativo");
        Game.Win();
    }`)
})

test('Distância 2D · disco e face alinhados preservam as testemunhas, a normal e o sinal no limiar', () => {
  run(`
    void Start() {
        var disk = (CircleCollider2D)Shape("A");
        var box = (BoxCollider2D)Shape("Outra");
        disk.radius = .2f;
        foreach (var axis in new [] { Vector2.right, Vector2.up, Vector2.left, Vector2.down }) {
            box.size = axis.x == 0 ? new Vector2(4,.2f) : new Vector2(.2f,4);
            Physics2D.SyncTransforms();
            ColliderDistance2D Probe(float x) {
                var ab = Physics2D.Distance(disk,axis*x,0,box,axis*.8f,0);
                var ba = Physics2D.Distance(box,axis*.8f,0,disk,axis*x,0);
                Check(ab.isValid && ba.isValid && ab.distance == ba.distance, "ordem");
                Check(ab.isOverlapped == (ab.distance < 0) && ab.isOverlapped == ba.isOverlapped, "sinal");
                Check(ab.normal == (ab.distance > 0 ? -axis : axis) && ab.normal == -ba.normal, "normal");
                Check(ab.pointA == ba.pointB && ab.pointB == ba.pointA, "pontos");
                Check(Vector2.Dot(ab.pointA,axis) == x+.2f && Vector2.Dot(ab.pointB,axis) == .69f, "face");
                return ab;
            }
            Check(Probe(0).distance == .48999998f, "separação");
            Check(Probe(.75f).distance == -.26f && Probe(.625560045f).distance == -.135560036f, "penetração");
            Check(Probe(.48999998f).distance > 0 && Probe(.49f).distance == 0 &&
                  Probe(.49000004f).distance < 0, "vizinhos da tangência");
        }
        Game.Win();
    }`)
})
