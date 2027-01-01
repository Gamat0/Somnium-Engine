// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { orientation, rotate } from '../engine/angular-math'
import { entity, part, project, vec } from '../engine/model'
import type { Vec } from '../engine/model'
import { raycast } from '../engine/ray'
import { World } from '../engine/world'

function near(actual: number, expected: number) {
  assert.ok(Math.abs(actual - expected) < 1e-7, actual + ' ≠ ' + expected)
}

function hit(text: string) {
  assert.ok(text, 'A consulta deveria encontrar um colisor')
  const [owner, distance, point, normal] = text.split('|')
  return {
    id: owner.split('@')[0],
    distance: Number(distance),
    point: point.split(',').map(Number),
    normal: normal.split(',').map(Number),
  }
}

for (const d of [2, 3]) {
  test('Consultas ' + d + 'D · faces inclinadas, volumes, varreduras e sincronização', () => {
    const p = project('Rampa', d === 2 ? '2D' : '3D')
    const target = entity('Rampa', {
      position: vec(5, 0, 0),
      rotation: d === 2 ? vec(71, 59, 45) : vec(0, 45, 0),
      collider: part('collider', { size: vec(1, 6, 6) }),
    })
    const wall = entity('Parede', {
      position: vec(8, 0, 0),
      collider: part('collider', { size: vec(1, 4, 4) }),
    })
    p.scenes[0].entities.push(target, wall)
    const w = new World(p)
    const query = (kind: string, args: string, origin: Vec = vec()) =>
      w.managedCall('query', kind + d, args, ...origin)
    try {
      const ray = '1,1,10,7,0,0'
      const entry = 5 - Math.SQRT1_2
      const first = hit(query('ray', ray))
      assert.equal(first.id, target.id)
      near(first.distance, entry)
      near(first.point[0], entry)
      near(first.point[d - 1], 0)
      near(first.normal[0], -Math.SQRT1_2)
      near(first.normal[d - 1], d === 2 ? -Math.SQRT1_2 : Math.SQRT1_2)
      const both = query('castAll', ray + ',0')
        .split(';')
        .map(hit)
      assert.equal(both.length, 2)
      near(both[1].distance, 7.5)
      assert.deepEqual(both[1].normal, [-1, 0, 0])
      const inside = d === 2 ? vec(4, 1, 0) : vec(4, 0, -1)
      const outside = d === 2 ? vec(5, 1.5, 0) : vec(5, 0, -1.5)
      const s = Math.sin(Math.PI / 8),
        c = Math.cos(Math.PI / 8)
      const q = d === 2 ? [0, 0, s, c] : [0, s, 0, c]
      const box = '1,1,.25,.25,.25,' + q.join(',') + ',-Infinity,Infinity'
      for (const [kind, args] of [
        ['area', '1,1,.1'],
        ['box', box],
      ]) {
        assert.ok(query(kind, args, inside))
        assert.equal(query(kind, args, outside), '')
      }
      const tangent = d === 2 ? vec(-0.5, 0.5, 0) : vec(0.5, 0, 0.5)
      const start = tangent.map((n) => -n) as Vec
      const distance = 5 - 0.75 * Math.SQRT2
      near(hit(query('sweep', ray + ',.25')).distance, distance)
      near(hit(query('boxCast', box + ',10,7,0,0')).distance, distance)
      near(hit(query('capsuleCast', ray + ',.25,' + tangent.join(','), start)).distance, distance)
      const end = inside.map((n, i) => n + tangent[i])
      assert.ok(query('capsule', '1,1,.1,' + end.join(','), inside))
      if (d === 3) {
        assert.equal(hit(query('unityRay', ray, inside)).id, wall.id)
        const overlap = hit(query('boxCastAll', box + ',10,7,0,0', inside).split(';')[0])
        assert.equal(overlap.distance, 0)
        assert.deepEqual(overlap.point, [0, 0, 0])
      }
      w.managedCall('autoSyncTransforms', '', '', d, 0, 0)
      w.find(target.id)!.rotation.fill(0)
      near(hit(query('ray', ray)).distance, entry)
      w.managedCall('syncTransforms', '', '', d, 0, 0)
      near(hit(query('ray', ray)).distance, 4.5)
    } finally {
      w.dispose()
    }
  })
}

test('Mira · ordem YXZ, deslocamento local sem escala, cápsula e esfera', () => {
  for (const shape of ['box', 'capsule', 'sphere'] as const) {
    const target = entity('Alvo', {
      position: vec(4, 0, 0),
      rotation: vec(90, 90, 0),
      scale: vec(1, -2, 1),
      collider: part('collider', { shape, size: vec(1, 3, 1), offset: vec(0, 1, 0) }),
    })
    const result = raycast(vec(), vec(1, 0, 0), [target])
    assert.ok(result)
    near(result.distance, shape === 'sphere' ? 4.5 : 2)
  }
})

test('SweepTest · a caixa e a cápsula de origem giram com o corpo', () => {
  for (const shape of ['box', 'capsule'] as const) {
    const p = project('Sonda', '3D')
    const source = entity('Corpo', {
      rotation: vec(0, 0, 90),
      collider: part('collider', { shape, size: vec(1, 4, 1), offset: vec(0, -1, 0) }),
    })
    const wall = entity('Parede', { position: vec(6.5, 0, 0), collider: part('collider') })
    p.scenes[0].entities.push(source, wall)
    const w = new World(p)
    try {
      const result = hit(w.managedCall('query', 'bodySweep3', source.id + ',1,10,0', 1, 0, 0))
      assert.equal(result.id, wall.id)
      near(result.distance, 3)
      near(result.point[0], 6)
    } finally {
      w.dispose()
    }
  }
})

test('BoxCast 3D · o ponto médio da face paralela à cápsula acompanha a rotação da cena', () => {
  const p = project('Contato paralelo', '3D')
  const target = entity('Cápsula', {
    rotation: vec(27, 33, 14),
    position: vec(5, 2, 1),
    collider: part('collider', { shape: 'capsule', size: vec(1.6, 2.1, 1) }),
  })
  p.scenes[0].entities.push(target)
  const q = orientation(target.rotation)
  const point = (local: Vec) => rotate(q, local).map((n, i) => n + target.position[i]) as Vec
  const direction = rotate(q, vec(1, 0, 0))
  const params = [1, 1, 0.2, 0.45, 0.2, ...q, -Infinity, Infinity, 10, ...direction]
  const w = new World(p)
  try {
    const result = hit(w.managedCall('query', 'boxCast3', params.join(','), ...point(vec(-4, 0.15, 0))))
    near(result.distance, 3.3)
    // A face cobre [-0,30, 0,60] e o segmento da cápsula cobre [-0,55, 0,55].
    const expected = point(vec(-0.5, 0.125, 0))
    for (let i = 0; i < 3; ++i) {
      near(result.point[i], expected[i])
      near(result.normal[i], -direction[i])
    }
  } finally {
    w.dispose()
  }
})
