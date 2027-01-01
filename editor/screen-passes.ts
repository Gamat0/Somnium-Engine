// SPDX-License-Identifier: MIT
import { createMaterial } from '../engine/materials'
import { part } from '../engine/model'
import type { Entity, Material, Project, Scene } from '../engine/model'

export const maxScreenPasses = 4
export type ScreenPass = NonNullable<NonNullable<Entity['camera']>['screenPasses']>[number]
export type ScreenEdit =
  | { op: 'add'; material: string }
  | { op: 'gray' }
  | { op: 'remove'; index: number }
  | { op: 'move'; index: number; by: -1 | 1 }
  | { op: 'set'; index: number; patch: Partial<ScreenPass> }

export function passWarning(material?: Material) {
  if (!material) return 'Material ausente. Escolha outro material com grafo.'
  if (!material.graph) return 'Material sem grafo. Adicione um grafo ou troque o material.'
  return ''
}

function newGrayMaterial(p: Project) {
  const names = new Set(p.materials.map((m) => m.name.toLowerCase()))
  let name = 'Tons de cinza'
  for (let i = 2; names.has(name.toLowerCase()); i++) name = 'Tons de cinza ' + i
  return createMaterial(
    p,
    part('mesh', {
      graph: {
        output: 'out',
        nodes: [
          { id: 'base', op: 'base', x: 45, y: 110 },
          { id: 'out', op: 'gray', a: 'base', x: 277, y: 110 },
        ],
      },
    }),
    name,
  )
}

// Uma transação do histórico inclui a criação do material e seu vínculo à câmera.
export function editScreenPass(s: Scene, p: Project, id: string, action: ScreenEdit) {
  const camera = s.entities.find((e) => e.id === id)?.camera
  if (!camera || camera.renderType === 'overlay') return
  const list = camera.screenPasses ?? []
  const hasGraph = (key: string) => p.materials.some((m) => m.id === key && m.graph)
  if (action.op === 'gray' || action.op === 'add') {
    if (list.length >= maxScreenPasses) return
    if (action.op === 'gray' ? p.materials.length >= 1000 : !hasGraph(action.material)) return
    const material = action.op === 'gray' ? newGrayMaterial(p).id : action.material
    if (action.op === 'gray') camera.postProcessing = true
    camera.screenPasses = [...list, { material, intensity: 1, enabled: true }]
    return
  }

  const i = action.index
  if (!list[i]) return
  if (action.op === 'move') {
    const j = i + action.by
    if (!list[j]) return
    const first = list[i]
    list[i] = list[j]
    list[j] = first
  } else if (action.op === 'remove') {
    list.splice(i, 1)
    if (!list.length) delete camera.screenPasses
  } else {
    const { material, intensity } = action.patch
    if (material !== undefined && !hasGraph(material)) return
    if (intensity !== undefined && (!Number.isFinite(intensity) || intensity < 0 || intensity > 1)) return
    Object.assign(list[i], action.patch)
  }
}
