// SPDX-License-Identifier: MIT
import { orientation, rotate } from './angular-math'
import type { Entity, Vec } from './model'
import type { QueryPose } from './query-transforms'
import { add, cross, dot, scale, sub, type Triangle } from './terrain-triangle'

type Bounds = { min: Vec; max: Vec }
type Branch = Bounds & { first: number; limit: number; left?: Branch; right?: Branch }
type Visitor = (tri: Triangle, index: number) => boolean | void

export type MeshGeometry = Bounds & {
  count: number
  // Retornar true encerra a busca. O índice é o original, antes da divisão espacial.
  visit(
    min: readonly number[],
    max: readonly number[],
    fn: Visitor,
    intersects?: (bounds: Bounds) => boolean,
  ): boolean
}

export function solidMesh(e: Entity) {
  return !e.parent && e.collider?.type === 'static' && !!e.collider.triangleMesh
}

type Mesh = NonNullable<NonNullable<Entity['collider']>['triangleMesh']>
type Entry = { vertices: Vec[]; indices: number[]; transform: number[]; tree?: MeshGeometry }
const cache = new WeakMap<QueryPose, Entry>()

// A simulação e as consultas podem usar poses diferentes quando o sincronismo
// automático está desligado. A malha serializada é imutável durante o passo.
export function meshGeometry(owner: Entity, pose: QueryPose = owner): MeshGeometry | undefined {
  const c = owner.collider
  if (!solidMesh(owner) || !c?.triangleMesh) return
  const { vertices, indices } = c.triangleMesh
  const transform = [
    ...pose.position,
    ...pose.rotation,
    ...pose.scale,
    ...c.offset,
    vertices.length,
    indices.length,
  ]
  const last = cache.get(pose)
  if (
    last?.vertices === vertices &&
    last.indices === indices &&
    transform.every((x, i) => x === last.transform[i])
  )
    return last.tree
  const tree = buildTriangleTree(c.triangleMesh, pose, c.offset)
  cache.set(pose, { vertices, indices, transform, tree })
  return tree
}

export function buildTriangleTree(mesh: Mesh, pose: QueryPose, offset: Vec): MeshGeometry | undefined {
  const q = orientation(pose.rotation)
  // O deslocamento local já usa unidades físicas, como nas primitivas.
  const positions = mesh.vertices.map((v) =>
    add(pose.position, rotate(q, v.map((p, i) => p * pose.scale[i] + offset[i]) as Vec)),
  )
  // Uma consulta já iniciada precisa manter os índices correspondentes às
  // posições acima mesmo se o projeto trocar sua geometria durante a visita.
  const indices = new Uint32Array(mesh.indices)
  const capacity = Math.floor(indices.length / 3)
  const order = new Uint32Array(capacity)
  // Seis doubles por face. Só as folhas visitadas materializam arestas e normais.
  const bounds = new Float64Array(capacity * 6)
  let count = 0
  for (let t = 0; t < capacity; ++t) {
    const a = positions[indices[3 * t]],
      b = positions[indices[3 * t + 1]],
      c = positions[indices[3 * t + 2]]
    if (!a || !b || !c) continue
    const x = sub(b, a),
      y = sub(c, a),
      n = cross(x, y)
    if (!(dot(n, n) > 1e-24 * dot(x, x) * dot(y, y))) continue
    for (let i = 0; i < 3; ++i) {
      bounds[t * 6 + i] = Math.min(a[i], b[i], c[i])
      bounds[t * 6 + i + 3] = Math.max(a[i], b[i], c[i])
    }
    order[count++] = t
  }
  if (!count) return

  // Hierarquia de caixas em espaço mundial. Corte espacial na dimensão mais
  // longa, com bisseção por quantidade quando os centros ficam concentrados.
  function split(first: number, limit: number): Branch {
    const min: Vec = [Infinity, Infinity, Infinity],
      max: Vec = [-Infinity, -Infinity, -Infinity]
    for (let j = first; j < limit; ++j) {
      const k = order[j] * 6
      for (let i = 0; i < 3; ++i) {
        min[i] = Math.min(min[i], bounds[k + i])
        max[i] = Math.max(max[i], bounds[k + i + 3])
      }
    }
    const node: Branch = { first, limit, min, max }
    if (limit - first <= 8) return node
    let axis = 0
    for (let i = 1; i < 3; ++i) if (max[i] - min[i] > max[axis] - min[axis]) axis = i
    const center = (t: number) => bounds[6 * t + axis] + bounds[6 * t + axis + 3]
    const cut = min[axis] + max[axis]
    let mid = first
    for (let i = first; i < limit; ++i) {
      const t = order[i]
      if (center(t) < cut) {
        order[i] = order[mid]
        order[mid++] = t
      }
    }
    if (Math.min(limit - mid, mid - first) < (limit - first) / 8) {
      order.subarray(first, limit).sort((a, b) => center(a) - center(b))
      mid = (first + limit) >>> 1
    }
    node.left = split(first, mid)
    node.right = split(mid, limit)
    return node
  }

  const root = split(0, count)
  function visit(
    min: readonly number[],
    max: readonly number[],
    fn: Visitor,
    intersects?: (bounds: Bounds) => boolean,
  ) {
    function walk(node: Branch): boolean {
      for (let i = 0; i < 3; ++i) if (node.min[i] > max[i] || node.max[i] < min[i]) return false
      if (intersects && !intersects(node)) return false
      if (node.left && node.right) return walk(node.left) || walk(node.right)
      for (let j = node.first; j < node.limit; ++j) {
        const t = order[j],
          k = t * 6
        if (
          bounds[k] > max[0] ||
          bounds[k + 3] < min[0] ||
          bounds[k + 1] > max[1] ||
          bounds[k + 4] < min[1] ||
          bounds[k + 2] > max[2] ||
          bounds[k + 5] < min[2]
        )
          continue
        const a = positions[indices[t * 3]],
          b = positions[indices[t * 3 + 1]],
          c = positions[indices[t * 3 + 2]]
        const edges = [sub(b, a), sub(c, b), sub(a, c)]
        // A normal de uma parede vertical não pode depender do sinal de seu Y.
        const n = cross(edges[0], edges[1])
        if (fn({ points: [a, b, c], edges, normal: scale(n, 1 / Math.hypot(...n)) }, t)) return true
      }
      return false
    }
    return walk(root)
  }
  return { min: root.min, max: root.max, count, visit }
}
