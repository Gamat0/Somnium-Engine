// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { orientation, rotate } from '../engine/angular-math'
import { querySurface, surfaceProperty } from '../engine/mesh-query'
import { entity, part, project, validate, vec, type Entity, type Vec } from '../engine/model'
import { raycast } from '../engine/ray'
import { add, scale } from '../engine/terrain-triangle'
import { World } from '../engine/world'
import { world } from './managed'

function near(actual: number, expected: number, epsilon = 2e-5) {
  assert.ok(Math.abs(actual - expected) < epsilon, actual + ' em vez de ' + expected)
}

function vector(actual: Vec, expected: Vec) {
  actual.forEach((a, i) => near(a, expected[i]))
}

function mesh(vertices: Vec[], indices: number[]) {
  return entity('Malha', {
    collider: part('collider', {
      type: 'static',
      layer: 2,
      size: vec(100, 100, 100),
      triangleMesh: { vertices, indices },
    }),
  })
}

// Três quadrados de 2 × 2 formam um L no plano XZ.
function corner() {
  return mesh(
    [vec(), vec(2), vec(4), vec(0, 0, 2), vec(2, 0, 2), vec(4, 0, 2), vec(0, 0, 4), vec(2, 0, 4)],
    [0, 3, 1, 1, 3, 4, 1, 4, 2, 2, 4, 5, 3, 6, 4, 4, 6, 7],
  )
}

test('Consultas de malha · última extremidade do raio e origem na superfície', () => {
  const e = corner()
  const options = { origin: vec(0.5, 3, 0.75), direction: vec(0, -1), openRay: true }
  assert.equal(querySurface(e, e, { ...options, limit: 3 }), undefined)
  near(querySurface(e, e, { ...options, limit: 3.0001 })!.distance, 3)
  assert.equal(querySurface(e, e, { ...options, origin: vec(0.5, 0, 0.75) }), undefined)
})

function setup(...entities: Entity[]) {
  const p = project('Consultas', '3D')
  p.scenes[0].entities.push(...entities)
  const w = new World(validate(p))
  const query = (kind: string, args: string, origin: Vec = vec()) =>
    w.managedCall('query', kind, args, ...origin)
  return { w, query }
}

const up = vec(0, 1),
  down = vec(0, -1)
for (const tilt of [false, true]) {
  test(
    'Malha · raios e esferas na face, no verso, na aresta e no recorte ' + (tilt ? 'inclinado' : 'plano'),
    () => {
      const e = corner()
      if (tilt) {
        e.position = vec(11, 13, 17)
        e.rotation = vec(30, 45)
        e.scale = vec(1.5, 2, 0.75)
      }
      const q = orientation(e.rotation)
      if (tilt) {
        const get = (key: string) => surfaceProperty(e, e, key, vec()).split(',').map(Number) as Vec
        // A caixa local guarda também o canto vazio do L. Com 30° em X
        // e 45° em Y, o lado de 3 projeta 1,5 em Y e 3 cos(30°) em XZ.
        const x = 6 / Math.SQRT2
        const z = (3 * Math.sqrt(3)) / (2 * Math.SQRT2)
        vector(get('surfaceCenter'), vec(11 + (x + z) / 2, 13 - 0.75, 17 + (z - x) / 2))
        vector(get('surfaceSize'), vec(x + z, 1.5, x + z))
      }
      const n = rotate(q, up)
      const right = rotate(q, vec(1))
      const local = (x: number, z: number) =>
        add(e.position, rotate(q, vec(x * e.scale[0], 0, z * e.scale[2])))
      const face = local(0.5, 0.75),
        arm = local(1.5, 3.25),
        gap = local(3, 3),
        edge = add(local(2, 3), right, 0.15)
      function cast(target: Vec, radius = 0, side = 1, backfaces = false) {
        return querySurface(
          e,
          e,
          { origin: add(target, n, 3 * side), direction: scale(n, -7 * side), radius },
          backfaces,
        )
      }
      const hit = cast(face)!
      near(hit.distance, 3)
      assert.equal(hit.triangleIndex, 0)
      vector(hit.barycentric!, vec(0.375, 0.375, 0.25))
      vector(hit.normal, n)
      vector(hit.point, face)
      const second = cast(arm)!
      assert.equal(second.triangleIndex, 5)
      vector(second.barycentric!, vec(0.375, 0.25, 0.375))
      assert.equal(cast(edge), undefined)
      assert.equal(cast(gap), undefined)
      assert.equal(cast(gap, 0.25), undefined)
      near(cast(face, 0.25)!.distance, 2.75)
      const side = cast(edge, 0.25)!
      near(side.distance, 3 - Math.sqrt(0.25 ** 2 - 0.15 ** 2))
      vector(side.point, local(2, 3))
      vector(side.normal, add(scale(n, 0.8), right, 0.6))
      for (const radius of [0, 0.25]) {
        assert.equal(cast(face, radius, -1), undefined)
        const back = cast(face, radius, -1, true)!
        near(back.distance, 3 - radius)
        vector(back.normal, n)
        vector(back.point, face)
      }
      for (const dy of [-0.1, 0.1]) {
        assert.ok(querySurface(e, e, { origin: add(face, n, dy), radius: 0.25 }))
        assert.ok(querySurface(e, e, { origin: add(edge, n, dy), radius: 0.25 }))
        assert.equal(querySurface(e, e, { origin: add(gap, n, dy), radius: 0.25 }), undefined)
      }
    },
  )
}

test('Malha · 256 diagonais atravessam a árvore preservando furos e índices de origem', () => {
  const vertices: Vec[] = [],
    indices = [0, 0, 0]
  for (let z = 0; z <= 16; ++z) for (let x = 0; x <= 16; ++x) vertices.push(vec(x, 0, z))
  const faces: number[] = []
  for (let z = 0; z < 16; ++z)
    for (let x = 0; x < 16; ++x) {
      const k = 17 * z + x
      const hole = !(k % 5)
      faces.push(hole ? -1 : indices.length / 3)
      if (!hole) indices.push(k, k + 17, k + 18, k, k + 18, k + 1)
    }
  const e = mesh(vertices, indices)
  for (let i = 0; i < faces.length; ++i) {
    const target = vec((i % 16) + 0.25, 0, Math.floor(i / 16) + 0.65)
    const direction = vec(i % 2 ? 11 : -11, -5, i % 3 ? -13 : 13)
    const origin = add(target, direction, -1)
    const hit = querySurface(e, e, { origin, direction })
    if (faces[i] < 0) {
      assert.equal(hit, undefined)
      assert.equal(querySurface(e, e, { origin, direction, radius: 0.025 }), undefined)
      continue
    }
    assert.equal(hit?.triangleIndex, faces[i])
    vector(hit!.point, target)
    near(hit!.distance, Math.hypot(...direction))
    const sphere = querySurface(e, e, { origin, direction, radius: 0.025 })
    near(sphere!.distance, Math.hypot(...direction) * (1 - 0.025 / 5))
  }
})

function parallel() {
  return mesh(
    [vec(-3, -2, 3), vec(0, 4, 3), vec(3, -2, 3), vec(-3, -2, 7), vec(0, 4, 7), vec(3, -2, 7)],
    [0, 1, 2, 3, 4, 5],
  )
}

test('Malha · um resultado por alvo, sensores, máscara, ordem e capacidade em buffers mistos', (t) => {
  const e = parallel()
  const trigger = entity('Sensor', {
    position: vec(0, 0, 1.5),
    collider: part('collider', { layer: 2, sensor: true }),
  })
  const box = entity('Caixa', { position: vec(0, 0, 5.5), collider: part('collider', { layer: 4 }) })
  const { w, query } = setup(box, e, trigger)
  t.after(() => w.dispose())
  const hits = (args: string, type = 'unityRayAll3', z = 0) =>
    query(type, args + ',0,0,8', vec(0, 0, z))
      .split(';')
      .filter(Boolean)
      .map((h) => h.split('|'))
  const both = hits('6,1,10')
  assert.deepEqual(
    both.map((h) => +h[1]),
    [1, 3, 5],
  )
  assert.equal(both[1][0], e.id + '@mesh')
  assert.equal(+both[1][4], 0)
  assert.equal(both[0].length, 4)
  assert.deepEqual(hits('6,1,10', 'unityRayAll3:2'), both.slice(0, 2))
  assert.deepEqual(hits('6,0,10'), both.slice(1))
  assert.deepEqual(hits('6,0,10', 'unityRay3'), [both[1]])
  assert.deepEqual(hits('6,1,10', 'unityRay3'), [both[0]])
  assert.deepEqual(hits('4,1,10'), [both[2]])
  assert.deepEqual(hits('2,0,3'), [])
  assert.deepEqual(hits('2,0,10', 'unityRayAll3', 3), [])
  const past = hits('2,0,10', 'unityRayAll3', 3.01)
  near(+past[0][1], 3.99)
  assert.equal(past[0][4], '1')
  assert.equal(hits('2,0,3', 'ray3')[0][1], '3')
  assert.equal(raycast(vec(), vec(0, 0, 1), [box, e])!.entity, e)
  assert.equal(raycast(vec(), vec(0, 0, 1), [e, trigger])!.entity, trigger)
  assert.equal(raycast(vec(10, 0, 0), vec(0, 0, 1), [e]), undefined)
  w.find(e.id)!.collider!.sensor = true
  assert.deepEqual(hits('2,0,10'), [])
  assert.deepEqual(hits('6,1,10'), both)
})

test('Malha · caixa e cápsula atravessam a segunda face apenas depois de passar pela primeira', (t) => {
  const { w, query } = setup(parallel())
  t.after(() => w.dispose())
  for (const z of [0, 2.75, 2.9, 3.5]) {
    const box = query('boxContact3', '2,0,.25,.25,.25,0,0,0,1,-Infinity,Infinity,10,0,0,1', vec(0, 0, z))
    const cap = query('capsuleCast3', '2,0,10,0,0,1,.25,0,.25,' + z, vec(0, -0.25, z))
    for (const hit of [box, cap]) {
      if (z === 2.75 || z === 2.9) assert.equal(hit, '')
      else {
        const fields = hit.split('|')
        near(+fields[1], z === 0 ? 2.75 : 3.25)
        near(+fields[2].split(',')[2], z === 0 ? 3 : 7)
        assert.equal(+fields[4], z === 0 ? 0 : 1)
      }
    }
  }
})

test('Malha · caixas orientadas, cápsula por segmento, distâncias e máscara do próprio corpo', (t) => {
  const surface = corner()
  const rigid = entity('Sonda', {
    position: vec(0.5, 3, 0.75),
    collider: part('collider', { type: 'dynamic', mask: 2, layer: 4 }),
  })
  const { w, query } = setup(surface, rigid)
  t.after(() => w.dispose())
  const q = orientation(vec(0, 0, 45))
  const args = '2,0,.25,.25,.25,' + q.join(',') + ',-Infinity,Infinity'
  const from = vec(0.5, 3, 0.75)
  near(+query('boxCast3', args + ',10,0,-1,0', from).split('|')[1], 3 - Math.SQRT2 / 4)
  assert.ok(query('boxCheck3', args, vec(0.5, 0.32, 0.75)))
  assert.equal(query('boxCheck3', args, vec(0.5, 0.36, 0.75)), '')
  assert.equal(query('boxCheck3', args, vec(3, 0, 3)), '')
  assert.equal(query('boxCast3', args + ',10,0,-1,0', vec(3, 3, 3)), '')
  assert.ok(query('firstCapsule3', '2,0,.1,3,.05,1', vec(-2, 0.05, 1)))
  assert.equal(query('capsule3', '2,0,.1,4,.05,3', vec(3, 0.05, 3)), '')
  assert.equal(query('capsuleCast3', '2,0,10,0,-1,0,.1,4,3,3', vec(3, 3, 3)), '')
  assert.ok(query('area3', '2,0,.1', vec(0.5, 0, 0.75)))
  assert.equal(query('area3', '2,0,.1', vec(3, 0, 3)), '')
  assert.equal(query('sweep3', '2,0,10,0,-1,0,.25', vec(3, 3, 3)), '')
  near(+query('sweep3', '2,0,10,0,-1,0,.25', vec(2.15, 3, 3)).split('|')[1], 2.8)
  const body = () => query('bodySweep3', rigid.id + ',1,10', down)
  near(+body().split('|')[1], 2.5)
  w.managedCall('ignoreCollision', rigid.id, surface.id, 3, 1, 0)
  assert.equal(body(), '')
  w.managedCall('ignoreCollision', rigid.id, surface.id, 3, 0, 0)
  w.find(surface.id)!.collider!.mask = 1
  assert.equal(body(), '')
  assert.ok(query('ray3', '2,0,10,0,-1,0', from))
})

test('Malha · SyncTransforms, troca de geometria, verso, limites e ponto mais próximo', (t) => {
  const e = corner()
  const { w, query } = setup(e)
  t.after(() => w.dispose())
  const body = w.find(e.id)!
  const hit = () => query('colliderRay3', e.id + ',Infinity,0,1,0', vec(0.5, -3, 0.75))
  assert.equal(hit(), '')
  w.managedCall('queriesHitBackfaces', '', '3', 1, 0, 0)
  near(+hit().split('|')[1], 3)
  const get = (key: string) => w.managedCall('bodyGet', e.id, key, 3, 2, 2.5)
  assert.equal(get('surfaceCenter'), '2,0,2')
  assert.equal(get('surfaceSize'), '4,0,4')
  assert.equal(get('surfaceClosest'), '3,0,2')
  w.managedCall('autoSyncTransforms', '', '', 3, 0, 0)
  body.position[1] = 3
  near(+hit().split('|')[1], 3)
  assert.equal(get('surfaceCenter'), '2,0,2')
  w.managedCall('syncTransforms', '', '', 3, 0, 0)
  near(+hit().split('|')[1], 6)
  assert.equal(get('surfaceCenter'), '2,3,2')
  body.collider!.offset = vec(0, 2, 0)
  near(+hit().split('|')[1], 8)
  body.collider!.triangleMesh!.indices = [0, 0, 0]
  assert.equal(hit(), '')
  assert.equal(surfaceProperty(body, body, 'surfaceSize', vec()), '0,0,0')
})

test('Terreno · grade real sem caixa, furos, espelhamento, sincronismo e filtro de sensor', (t) => {
  const terrain = entity('Rampa', {
    position: vec(0, 1, 0),
    scale: vec(-4, 2, 4),
    terrain: part('terrain', {
      detail: 2,
      solid: true,
      height: 1,
      heights: [0, 0.5, 1, 0, 0.5, 1, 0, 0.5, 1],
      holes: [3],
    }),
  })
  const { w, query } = setup(terrain)
  t.after(() => w.dispose())
  const floor = w.find(terrain.id)!
  const cast = (x: number) => query('ray3', '1,0,Infinity,0,-8,0', vec(x, 5, 1))
  assert.equal(cast(-1), '')
  const fields = cast(1).split('|')
  near(+fields[1], 3.5)
  assert.equal(fields[0], terrain.id + '@terrain')
  assert.equal(query('area3', '1,1,.1', vec(-1, 2.5, 1)), '')
  assert.ok(query('area3', '1,1,.1', vec(1, 1.5, 1)))
  w.managedCall('autoSyncTransforms', '', '', 3, 0, 0)
  floor.position[1] = 2
  near(+cast(1).split('|')[1], 3.5)
  w.managedCall('syncTransforms', '', '', 3, 0, 0)
  near(+cast(1).split('|')[1], 2.5)
  floor.terrain!.holes = []
  near(+cast(-1).split('|')[1], 1.5)
  floor.collider = part('collider', { sensor: true })
  assert.equal(cast(1), '')
  assert.ok(query('ray3', '1,1,10,0,-1,0', vec(1, 5, 1)))
})

test('C# · RaycastHit, MeshCollider, TerrainCollider, consultas com buffer e SyncTransforms', (t) => {
  const p = project('Sonda C#', '3D')
  const e = corner()
  e.components = [{ id: 'probe', script: 'check', enabled: true, values: {} }]
  const ground = entity('Terreno', {
    position: vec(0, -3, 0),
    scale: vec(10, 1, 10),
    terrain: part('terrain', { detail: 2, solid: true, heights: Array(9).fill(0) }),
  })
  p.scenes[0].entities.push(e, ground)
  p.scripts = [
    {
      id: 'check',
      name: 'Check.cs',
      code: `
using UnityEngine;
public class Check : MonoBehaviour {
    void Verify(bool valid, string step) {
        if (valid) return;
        Game.Lose(step);
        throw new System.Exception(step);
    }
    void Start() {
        var c = GetComponent<MeshCollider>();
        var start = new Vector3(.5f,3,.75f);
        var end = new Vector3(.5f,-2,.75f);
        var ray = new Ray(start, Vector3.down);
        Verify(c != null && !c.convex && c == GetComponent<Collider>() && GetComponent<BoxCollider>() == null,
            "tipo da malha");
        Verify(c.attachedRigidbody == null, "malha estática");
        Verify(c.bounds.center == new Vector3(2,0,2) && c.bounds.size == new Vector3(4,0,4), "limites");
        Verify(c.ClosestPoint(new Vector3(3,1,2.5f)) == new Vector3(3,0,2), "ponto mais próximo");
        Verify(Physics.Linecast(start,end,out var hit,2) && hit.collider == c && hit.triangleIndex == 0 &&
            hit.barycentricCoordinate == new Vector3(.375f,.375f,.25f), "segmento");
        var all = Physics.RaycastAll(ray);
        Verify(all.Length == 2 && all[0].collider == c && all[1].collider is TerrainCollider &&
            all[1].distance == 6 && all[1].rigidbody == null, "alvos");
        var results = new RaycastHit[1];
        Verify(Physics.RaycastNonAlloc(ray,results) == 1 && results[0].collider == c &&
            results[0].barycentricCoordinate == hit.barycentricCoordinate, "buffer");
        Verify(Physics.SphereCast(ray,.25f,out hit) && hit.collider == c && hit.distance == 2.75f, "esfera");
        Verify(Physics.BoxCast(start,Vector3.one*.25f,Vector3.down,out hit) &&
            hit.collider == c && hit.distance == 2.75f, "caixa");
        Verify(Physics.CapsuleCast(start,start + Vector3.up,.25f,Vector3.down,out hit) &&
            hit.collider == c && hit.distance == 2.75f, "cápsula");
        Verify(!Physics.queriesHitBackfaces && !Physics.Raycast(end,Vector3.up,10,2), "verso desligado");
        Physics.queriesHitBackfaces = true;
        Verify(Physics.Raycast(end,Vector3.up,out hit,10,2) && hit.normal == Vector3.up, "verso ligado");
        Physics.autoSyncTransforms = false;
        transform.position = Vector3.up;
        Verify(c.Raycast(ray,out hit,8) && hit.distance == 3 && c.bounds.center.y == 0, "pose antes do sync");
        Physics.SyncTransforms();
        Verify(c.Raycast(ray,out hit,8) && hit.distance == 2 && c.bounds.center.y == 1, "pose após o sync");
        Verify(!Physics.Raycast(new Vector3(3,3,3),Vector3.down,out hit,8,2) &&
            hit.triangleIndex == -1 && hit.barycentricCoordinate == Vector3.zero, "recorte");
        Game.Win();
    }
}`,
    },
  ]
  const w = world(validate(p))
  t.after(() => w.dispose())
  w.step()
  assert.equal(w.status, 'won', w.result || 'A sonda não terminou.')
  assert.deepEqual(e.position, vec())
})
