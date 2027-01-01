// SPDX-License-Identifier: MIT
import type { Entity } from '../engine/model'

export type PickMode = { toggle?: boolean; range?: readonly string[]; all?: boolean }
export function pickKeys(old: readonly string[], anchor: string, id: string, mode: PickMode = {}) {
  const keys = mode.range
  if (mode.all && keys) return { keys: [...keys], anchor: keys[0] ?? '' }
  if (keys && id && anchor) {
    const a = keys.indexOf(anchor),
      b = keys.indexOf(id)
    if (a >= 0 && b >= 0) {
      const range = keys.slice(Math.min(a, b), Math.max(a, b) + 1)
      if (a > b) range.reverse()
      const included = new Set(range)
      const keep = mode.toggle ? old.filter((k) => !included.has(k)) : []
      return { keys: keep.concat(range), anchor }
    }
  }
  if (mode.toggle && id) {
    const next = old.includes(id) ? old.filter((k) => k !== id) : [...old, id]
    return { keys: next, anchor: next.at(-1) ?? '' }
  }
  return { keys: id ? [id] : [], anchor: id }
}

// A ordem da seleção define o objeto ativo. Raízes primeiro para que a
// duplicação inclua cada subárvore uma vez e religue referências entre elas.
export function selectedRoots(entities: Entity[], keys: readonly string[]) {
  const ids = new Set(keys)
  const lookup = new Map(entities.map((o) => [o.id, o]))
  const members: Entity[] = []
  const roots: Entity[] = []
  for (const id of ids) {
    const o = lookup.get(id)
    if (!o) continue
    members.push(o)
    let parent = o.parent
    while (parent && !ids.has(parent)) parent = lookup.get(parent)?.parent ?? ''
    if (!parent) roots.push(o)
  }
  return { ids, members, roots }
}
export function descendants(entities: Entity[], roots: Entity[]) {
  const children = new Map<string, Entity[]>()
  for (const o of entities) {
    if (!o.parent) continue
    const list = children.get(o.parent)
    if (list) list.push(o)
    else children.set(o.parent, [o])
  }
  const items = roots.slice()
  for (const parent of items) for (const child of children.get(parent.id) ?? []) items.push(child)
  return items
}

// Uma seleção de filhos pode apontar várias vezes para a mesma instância.
export function prefabRoots(entities: Entity[], members: Entity[]) {
  if (!members.length) return []
  const nodes = new Map(entities.map((o) => [o.id, o]))
  const roots = new Set<string>()
  for (const item of members) {
    let node: Entity | undefined = item
    while (node && !node.prefab) node = nodes.get(node.parent)
    if (node) roots.add(node.id)
  }
  return [...roots]
}

export function branchParents(entities: Entity[], roots: Entity[]) {
  const nodes = new Map(entities.map((o) => [o.id, o]))
  const ids = new Set<string>()
  for (const item of roots) {
    let node: Entity | undefined = item
    while (node && !ids.has(node.id)) {
      ids.add(node.id)
      node = nodes.get(node.parent)
    }
  }
  return ids
}
