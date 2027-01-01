// SPDX-License-Identifier: MIT
import { Euler, Matrix4, Quaternion, Vector3 } from 'three'
import type { Entity, Scene, Vec } from '../engine/model'
import { subtree } from '../engine/model'

export type Placement = 'inside' | 'before' | 'after'
export const hierarchyDrag = 'somnium/entity'
export const scriptDrag = 'somnium/csharp'
export const assetDrag = 'somnium-asset'
const radians = Math.PI / 180
const rounded = (n: number) => Number(n.toFixed(7))
const tuple = (v: Vector3): Vec => [rounded(v.x), rounded(v.y), rounded(v.z)]
function transform(e: Entity) {
  const [x, y, z] = e.rotation
  return new Matrix4().compose(
    new Vector3(...e.position),
    new Quaternion().setFromEuler(new Euler(x * radians, y * radians, z * radians, 'YXZ')),
    new Vector3(...e.scale),
  )
}
function world(byId: Map<string, Entity>, id: string) {
  const result = new Matrix4()
  for (let key = id; key;) {
    const node = byId.get(key)
    if (!node) throw Error('O objeto não existe mais nesta cena.')
    result.premultiply(transform(node))
    key = node.parent
  }
  return result
}

// Calcula o novo espaço local antes de gravar. Recusa as situações que não
// podem ser representadas pelos três vetores da Transformação.
function reparent(nodes: Map<string, Entity>, node: Entity, parent: string) {
  if (parent && (node.collider || node.agent || node.controller || node.tiles?.solid))
    throw Error('Objetos com física ou navegação precisam ficar na raiz da cena.')
  const base = world(nodes, parent)
  if (Math.abs(base.determinant()) < 1e-12)
    throw Error('O novo pai tem escala nula. Ajuste a escala antes de mover o objeto.')
  const local = base.invert().multiply(world(nodes, node.id))
  const position = new Vector3(),
    q = new Quaternion(),
    scale = new Vector3()
  local.decompose(position, q, scale)
  const euler = new Euler().setFromQuaternion(q, 'YXZ')
  const rotation: Vec = [rounded(euler.x / radians), rounded(euler.y / radians), rounded(euler.z / radians)]
  const next = { ...node, position: tuple(position), rotation, scale: tuple(scale), parent }
  if ([...next.position, ...rotation, ...next.scale].some((n) => !Number.isFinite(n) || Math.abs(n) > 1e6))
    throw Error('A transformação resultante é inválida. Confira a escala e a posição do objeto.')
  const reconstructed = transform(next)
  if (
    local.elements.some((n, i) => Math.abs(n - reconstructed.elements[i]) > 1e-5 * Math.max(1, Math.abs(n)))
  )
    throw Error('Essa combinação de rotações e escalas deformaria o objeto. Use uma escala uniforme no pai.')
  return next
}

export function arrange(scene: Scene, source: string, target: string, where: Placement) {
  if (source === target) return
  const nodes = new Map(scene.entities.map((e) => [e.id, e]))
  const node = nodes.get(source),
    anchor = nodes.get(target)
  if (!node || (target && !anchor)) return
  const parent = where === 'inside' ? target : (anchor?.parent ?? '')
  const family = subtree(scene.entities, source)
  if (family.some((e) => e.id === parent))
    throw Error('O objeto não pode ser filho de si mesmo nem de seus descendentes.')
  if (node.parent !== parent) {
    let parentDepth = 0
    for (let key = parent; key; key = nodes.get(key)?.parent ?? '') parentDepth++
    for (const child of family) {
      let depth = parentDepth
      for (let key = child.id; key !== source; key = nodes.get(key)!.parent) depth++
      if (depth > 64) throw Error('A hierarquia permite até 64 níveis abaixo da raiz.')
    }
    Object.assign(node, reparent(nodes, node, parent))
  }
  const index = scene.entities.indexOf(node)
  scene.entities.splice(index, 1)
  const next =
    anchor && where !== 'inside'
      ? scene.entities.indexOf(anchor) + (where === 'before' ? 0 : 1)
      : scene.entities.length
  scene.entities.splice(next, 0, node)
}
