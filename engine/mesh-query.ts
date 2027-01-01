// SPDX-License-Identifier: MIT
import { orientation, rotate, type Orientation } from './angular-math'
import { buildTriangleTree, meshGeometry, solidMesh, type MeshGeometry } from './mesh-geometry'
import type { Entity, Vec } from './model'
import type { QueryPose } from './query-transforms'
import { solidTerrain, terrainIndices, terrainVertices } from './terrain-surface'
import {
  add,
  cross,
  dot,
  scale,
  roundDistance,
  separation,
  sub,
  type Pose,
  type Triangle,
} from './terrain-triangle'

type Terrain = NonNullable<Entity['terrain']>
type Cache = { source: Pick<Terrain, 'heights' | 'holes'>; state: number[]; tree?: MeshGeometry }
const terrainCache = new WeakMap<QueryPose, Cache>()
const zero: Vec = [0, 0, 0]

export function solidSurface(e: Entity, pose: QueryPose = e) {
  return solidMesh(e) || solidTerrain(e, pose)
}

function geometry(e: Entity, pose: QueryPose) {
  if (!solidTerrain(e, pose)) return meshGeometry(e, pose)
  const t = e.terrain!
  const { detail, seed, height, heights, holes } = t
  const state = [detail, seed, height, ...pose.position, ...pose.scale]
  const last = terrainCache.get(pose)
  if (
    last &&
    heights === last.source.heights &&
    holes === last.source.holes &&
    state.every((v, i) => v === last.state[i])
  )
    return last.tree

  const samples = terrainVertices(t)
  const indices = terrainIndices(detail, holes)
  const vertices: Vec[] = []
  for (let j = 0; j <= detail; ++j)
    for (let i = 0; i <= detail; ++i)
      vertices.push([i / detail - 0.5, height * samples[vertices.length], j / detail - 0.5])
  // Um terreno espelhado continua tendo a face superior como frente.
  if (pose.scale[0] * pose.scale[2] < 0)
    for (let i = 0; i < indices.length; i += 3) {
      const swap = indices[i + 1]
      indices[i + 1] = indices[i + 2]
      indices[i + 2] = swap
    }
  const tree = buildTriangleTree({ vertices, indices }, pose, zero)
  terrainCache.set(pose, { state, source: { heights, holes }, tree })
  return tree
}

// A esfera de raio zero mede a distância de um ponto à face finita.
function closest(tree: MeshGeometry, point: Vec) {
  const probe: Pose = { center: point, axes: [], radius: 0 }
  let result = point,
    best = Infinity
  const min: Vec = [...tree.min],
    max: Vec = [...tree.max]
  tree.visit(min, max, (tri) => {
    const hit = roundDistance(probe, tri)
    if (hit.gap < best) {
      result = hit.point!
      best = Math.max(0, hit.gap)
      if (best === 0) return true
      for (let i = 0; i < 3; ++i) {
        min[i] = point[i] - best
        max[i] = point[i] + best
      }
    }
  })
  return result
}

// Collider.bounds projeta a caixa local da malha, inclusive se um canto
// dessa caixa for vazio. O teste geométrico continua usando a árvore exata.
const shapeBounds = new WeakMap<MeshGeometry, { center: Vec; size: Vec }>()
function worldBox(tree: MeshGeometry, e: Entity, pose: QueryPose) {
  const stored = shapeBounds.get(tree)
  if (stored) return stored
  const c = e.collider!,
    mesh = c.triangleMesh!
  const min: Vec = [Infinity, Infinity, Infinity],
    max: Vec = [-Infinity, -Infinity, -Infinity]
  for (const index of mesh.indices) {
    const vertex = mesh.vertices[index]
    if (!vertex) continue
    for (let i = 0; i < 3; ++i) {
      const value = vertex[i] * pose.scale[i] + c.offset[i]
      min[i] = Math.min(value, min[i])
      max[i] = Math.max(value, max[i])
    }
  }
  const q = orientation(pose.rotation)
  const center = add(pose.position, rotate(q, scale(add(min, max), 0.5)))
  const size: Vec = [0, 0, 0]
  for (let i = 0; i < 3; ++i) {
    const axis: Vec = [0, 0, 0]
    axis[i] = max[i] - min[i]
    const direction = rotate(q, axis)
    for (let j = 0; j < 3; ++j) size[j] += Math.abs(direction[j])
  }
  const box = { center, size }
  shapeBounds.set(tree, box)
  return box
}

export function surfaceProperty(e: Entity, pose: QueryPose, key: string, point: Vec) {
  const tree = geometry(e, pose)
  if (key === 'surfaceClosest') return (tree ? closest(tree, point) : point).join(',')
  if (!tree) return '0,0,0'
  if (solidMesh(e)) {
    const box = worldBox(tree, e, pose)
    return (key === 'surfaceCenter' ? box.center : box.size).join(',')
  }
  const value = key === 'surfaceCenter' ? scale(add(tree.min, tree.max), 0.5) : sub(tree.max, tree.min)
  return value.join(',')
}

export interface SurfaceQuery {
  origin: Vec
  direction?: Vec
  limit?: number
  radius?: number
  segment?: Vec
  half?: Vec
  rotation?: Orientation
  initial?: boolean
  openRay?: boolean
}

export interface SurfaceHit {
  point: Vec
  normal: Vec
  distance: number
  triangleIndex?: number
  barycentric?: Vec
}

function shape(q: SurfaceQuery): Pose {
  if (q.half) {
    const rotation = q.rotation
    const length = rotation ? Math.hypot(...rotation) : 0
    const unit: Orientation =
      rotation && length ? (rotation.map((x) => x / length) as Orientation) : [0, 0, 0, 1]
    const axes = q.half.map((v, i) => {
      const axis: Vec = [0, 0, 0]
      axis[i] = Math.max(1e-12, v)
      return rotate(unit, axis)
    })
    return { center: q.origin, axes, radius: 0 }
  }
  const axis = q.segment ? scale(q.segment, 0.5) : zero
  return {
    center: add(q.origin, axis),
    axes: q.segment ? [axis] : [],
    radius: q.radius ?? 0,
  }
}

// A ordem é a da malha serializada. A árvore pode visitar as faces em
// outra ordem e a consulta do verso ainda usa a mesma normal e os mesmos pesos.
function barycentric(tri: Triangle, point: Vec): Vec {
  const a = tri.edges[0],
    b = scale(tri.edges[2], -1)
  const p = sub(point, tri.points[0])
  const area = dot(tri.normal, cross(a, b))
  const y = dot(tri.normal, cross(p, b)) / area,
    z = dot(tri.normal, cross(a, p)) / area
  return [1 - y - z, y, z]
}

function ray(tri: Triangle, origin: Vec, direction: Vec, end: number): SurfaceHit | undefined {
  const speed = dot(direction, tri.normal)
  if (!speed) return
  const distance = dot(sub(tri.points[0], origin), tri.normal) / speed
  if (!(distance >= -1e-12 && distance <= end)) return
  const point = add(origin, direction, Math.max(0, distance))
  const weights = barycentric(tri, point)
  if (Math.min(...weights) < -1e-10) return
  return { distance: Math.max(0, distance), point, normal: tri.normal, barycentric: weights }
}

// Recorte do próprio triângulo pelos seis planos da sonda. A média dos
// pontos remanescentes pertence à face, inclusive no toque por uma aresta.
function boxPoint(tri: Triangle, pose: Pose, epsilon: number) {
  let polygon = tri.points
  for (const axis of pose.axes) {
    const length = Math.hypot(...axis)
    for (const sign of [-1, 1]) {
      const normal = scale(axis, sign / length)
      const cut: Vec[] = []
      let a = polygon[polygon.length - 1]
      let da = dot(normal, sub(a, pose.center)) - length - epsilon
      for (const b of polygon) {
        const db = dot(normal, sub(b, pose.center)) - length - epsilon
        if (da > 0 !== db > 0) cut.push(add(a, sub(b, a), da / (da - db)))
        if (db <= 0) cut.push(b)
        a = b
        da = db
      }
      if (!cut.length) return
      polygon = cut
    }
  }
  return scale(
    polygon.reduce((a, b) => add(a, b)),
    1 / polygon.length,
  )
}

function sweep(tri: Triangle, start: Pose, dir: Vec, limit: number): SurfaceHit | undefined {
  const pose = { ...start }
  const epsilon = 1e-10
  let distance = 0
  // A projeção da velocidade num eixo separador ativo dá o avanço
  // conservativo até o próximo teste. Nenhuma distância de passo fixa.
  for (let i = 0; i < 64; ++i) {
    const hit = separation(pose, tri)
    if (hit.gap <= epsilon) {
      if (!distance && (hit.gap < -epsilon || start.axes.length)) {
        return { distance: 0, point: zero, normal: scale(dir, -1) }
      }
      const point = hit.point ?? boxPoint(tri, pose, 4 * epsilon)
      if (!point) return
      const normal = dot(hit.normal, tri.normal) < 0 ? scale(hit.normal, -1) : hit.normal
      return { distance, point, normal, barycentric: barycentric(tri, point) }
    }
    const speed = -dot(dir, hit.normal)
    if (speed <= 0) return
    const next = distance + hit.gap / speed
    if (!(next > distance && next <= limit + epsilon)) return
    distance = Math.min(next, limit)
    pose.center = add(start.center, dir, distance)
  }
}

export function querySurface(e: Entity, pose: QueryPose, q: SurfaceQuery, backfaces = false) {
  const tree = geometry(e, pose)
  if (!tree) return
  const probe = shape(q)
  const cast = !!q.direction
  const direct = cast && !q.half && !q.segment && !q.radius
  const direction = cast ? scale(q.direction!, 1 / Math.hypot(...q.direction!)) : zero
  let end = cast ? (q.limit ?? Infinity) : 0
  const min: Vec = [0, 0, 0],
    max: Vec = [0, 0, 0],
    extents: Vec = [0, 0, 0]
  // Restrinja também as consultas infinitas aos limites espaciais da árvore.
  for (let i = 0; i < 3; ++i) {
    const extent = probe.axes.reduce((r, a) => r + Math.abs(a[i]), probe.radius) + 1e-9
    extents[i] = extent
    min[i] = probe.center[i] - extent
    max[i] = probe.center[i] + extent
    const v = direction[i]
    if (v > 0) end = Math.min(end, (tree.max[i] - min[i]) / v)
    if (v < 0) end = Math.min(end, (tree.min[i] - max[i]) / v)
  }
  if (!(end >= 0 && Number.isFinite(end))) return
  for (let i = 0; i < 3; ++i) {
    min[i] += Math.min(direction[i] * end, 0)
    max[i] += Math.max(direction[i] * end, 0)
  }
  let best: SurfaceHit | undefined
  // Uma diagonal longa pode cobrir a árvore inteira em sua AABB. Restrinja
  // cada ramo ao intervalo em que o centro cruza a caixa expandida.
  function intersects(bounds: { min: Vec; max: Vec }) {
    let low = 0,
      high = end
    for (let i = 0; i < 3; ++i) {
      const speed = direction[i]
      if (!speed) continue
      const a = (bounds.min[i] - probe.center[i] - extents[i]) / speed
      const b = (bounds.max[i] - probe.center[i] + extents[i]) / speed
      low = Math.max(low, Math.min(a, b))
      high = Math.min(high, Math.max(a, b))
      if (low > high) return false
    }
    return true
  }
  tree.visit(
    min,
    max,
    (tri, index) => {
      if (!cast) {
        const touch = q.half ? separation(probe, tri) : roundDistance(probe, tri)
        if (touch.gap > 1e-10) return
        best = { point: zero, normal: zero, distance: 0 }
        return true
      }
      if (!backfaces && dot(direction, tri.normal) > 0) return
      const hit = direct ? ray(tri, q.origin, direction, end) : sweep(tri, probe, direction, end)
      if (!hit || (best && hit.distance === end && index >= best.triangleIndex!)) return
      // Na medição QueryBuffer17 uma face em t=0 descarta o alvo inteiro,
      // mesmo quando a segunda face da malha continua adiante.
      if (
        (direct && q.openRay && (!hit.distance || hit.distance === q.limit)) ||
        (!direct && !hit.barycentric && !q.initial)
      ) {
        best = undefined
        return true
      }
      best = hit
      best.triangleIndex = index
      end = hit.distance
    },
    cast && tree.count > 8 ? intersects : undefined,
  )
  return best
}
