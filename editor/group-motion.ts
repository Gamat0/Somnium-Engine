// SPDX-License-Identifier: MIT
import { Box3, Euler, Matrix3, Matrix4, Object3D, Quaternion, Vector3 } from 'three'
import type { Entity, Vec } from '../engine/model'

type Root = { entity: Entity; node: Object3D }
export type Transform = Pick<Entity, 'position' | 'rotation' | 'scale'>
export type Changes = Map<string, Transform>
const number = (v: number) => Math.round(v * 1e6) / 1e6
const tuple = (v: Vector3): Vec => [number(v.x), number(v.y), number(v.z)]
const near = (a: Matrix4, b: Matrix4) =>
  a.elements.every((x, i) => Math.abs(x - b.elements[i]) <= 1e-6 * Math.max(1, Math.abs(x)))
const degrees = 180 / Math.PI

// Corrige apenas os eixos mundiais pedidos. O inverso linear do pai converte
// o deslocamento sem decompor a matriz, inclusive sob escala não uniforme.
export function alignGrid(roots: Root[], step: number, axes: string, together = false) {
  if (!roots.length || !(step > 0) || !Number.isFinite(step)) return
  const bounds = new Box3()
  const parts = roots.map(({ entity, node }) => {
    const world = node.getWorldPosition(new Vector3())
    bounds.expandByPoint(world)
    return { entity, world, parent: node.parent?.matrixWorld ?? new Matrix4() }
  })
  const center = bounds.getCenter(new Vector3())
  const updates: Changes = new Map()
  for (const { entity, world, parent } of parts) {
    if (Math.abs(parent.determinant()) < 1e-12) return
    const offset = new Vector3()
    for (const axis of ['x', 'y', 'z'] as const) {
      if (!axes.includes(axis)) continue
      const n = (together ? center : world)[axis]
      const delta = Math.sign(n) * Math.round(Math.abs(n) / step) * step - n
      if (Math.abs(delta) > 1e-7) offset[axis] = delta
    }
    if (offset.lengthSq() === 0) continue
    offset.applyMatrix3(new Matrix3().setFromMatrix4(parent).invert())
    const position = entity.position.map((old, i) => {
      const d = offset.getComponent(i)
      if (Math.abs(d) < 1e-13) return old
      const next = Math.round((old + d) * 1e12) / 1e12
      return next === 0 ? 0 : next
    }) as Vec
    if (position.some((v) => !Number.isFinite(v) || Math.abs(v) > 1e6)) return
    updates.set(entity.id, { position, rotation: entity.rotation, scale: entity.scale })
  }
  return updates
}

// O pivô pertence apenas à camada de ferramentas. Nenhum objeto muda de pai.
// Todo movimento é calculado a partir das matrizes do início do gesto.
export function prepareGroup(pivot: Object3D, roots: Root[], local: boolean) {
  if (!roots.length) return
  const center = new Vector3()
  const parts: (Root & {
    initial: Matrix4
    orientation: Quaternion
    world: Matrix4
    parentInverse: Matrix4
  })[] = []
  for (const { entity, node } of roots) {
    node.updateWorldMatrix(true, false)
    const parent = node.parent?.matrixWorld ?? new Matrix4()
    if (Math.abs(parent.determinant()) < 1e-12 || Math.abs(node.matrixWorld.determinant()) < 1e-12) return
    center.add(new Vector3().setFromMatrixPosition(node.matrixWorld))
    parts.push({
      entity,
      node,
      initial: node.matrix.clone(),
      orientation: node.quaternion.clone(),
      world: node.matrixWorld.clone(),
      parentInverse: parent.clone().invert(),
    })
  }
  pivot.position.copy(center.multiplyScalar(1 / parts.length))
  pivot.scale.setScalar(1)
  pivot.quaternion.identity()
  if (local) roots.at(-1)!.node.getWorldQuaternion(pivot.quaternion).normalize()
  pivot.updateMatrix()
  const start = pivot.matrix.clone(),
    inverse = start.clone().invert()
  const mat = new Matrix4(),
    check = new Matrix4(),
    pos = new Vector3(),
    rot = new Quaternion(),
    scale = new Vector3()
  function apply(finish = false) {
    pivot.updateMatrix()
    const delta = new Matrix4().multiplyMatrices(pivot.matrix, inverse)
    const updates: Changes = new Map()
    const moveOnly = delta.elements.every(
      (x, i) => (i >= 12 && i <= 14) || Math.abs(x - (i % 5 === 0 ? 1 : 0)) < 1e-8,
    )
    for (const part of parts) {
      const { entity, node, initial, world, parentInverse } = part
      mat.multiplyMatrices(parentInverse, delta).multiply(world)
      if (moveOnly) {
        pos.setFromMatrixPosition(mat)
        node.quaternion.copy(part.orientation)
        node.position.copy(pos)
        node.scale.fromArray(entity.scale)
      } else {
        if (Math.abs(mat.determinant()) < 1e-12) return
        mat.decompose(pos, rot, scale)
        if (!near(mat, check.compose(pos, rot, scale))) return
        node.position.copy(pos)
        node.quaternion.copy(rot)
        node.scale.copy(scale)
      }
      if (!finish || initial.elements.every((x, i) => Math.abs(x - mat.elements[i]) < 1e-7)) continue
      const angles = new Euler().setFromQuaternion(rot, 'YXZ')
      const rotation: Vec = moveOnly
        ? entity.rotation
        : [number(angles.x * degrees), number(angles.y * degrees), number(angles.z * degrees)]
      const next = { position: tuple(pos), rotation, scale: moveOnly ? entity.scale : tuple(scale) }
      if (
        Object.values(next)
          .flat()
          .some((n) => !Number.isFinite(n) || Math.abs(n) > 1e6)
      )
        return
      updates.set(entity.id, next)
    }
    return updates
  }
  return {
    apply,
    reset() {
      start.decompose(pivot.position, pivot.quaternion, pivot.scale)
      for (const { node, entity } of parts) {
        node.position.fromArray(entity.position)
        node.rotation.set(
          entity.rotation[0] / degrees,
          entity.rotation[1] / degrees,
          entity.rotation[2] / degrees,
          'YXZ',
        )
        node.scale.fromArray(entity.scale)
      }
    },
  }
}
