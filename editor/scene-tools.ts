// SPDX-License-Identifier: MIT
import { checkCameraStacks, defaults } from '../engine/model'
import type { Component, Entity, Project, Scene } from '../engine/model'
import type { History } from './history'

export type Patch = Partial<Pick<Entity, 'tag' | 'position' | 'rotation' | 'scale' | 'rules'>> & {
  [K in Exclude<Component, 'rules'>]?: Partial<NonNullable<Entity[K]>>
}
export type Catalog = Record<Scene['mode'], Record<string, Patch>>
export type ToolResult = { changes: { id: string; patch: Patch }[]; camera?: string }
export type Arrange = 'align' | 'distribute'

// Cada comando observa o resultado do anterior, inclusive na primeira carga
// da VM. Uma mudança de cena ou uma edição externa invalida o lote pendente.
export class ToolQueue {
  private tail?: Promise<Project>

  get busy() {
    return !!this.tail
  }

  async run(history: History, execute: (scene: Scene) => Promise<ToolResult>) {
    const { p, scene } = history.page
    const previous = this.tail
    const task = (async () => {
      const expected = previous ? await previous : p
      const check = () => {
        if (history.p !== expected || history.page.scene !== scene)
          throw Error('A cena mudou durante a edição. Repita o comando na cena atual.')
      }
      check()
      const result = await execute(history.scene)
      check()
      if (result.changes.length) history.edit((sc) => applyChanges(sc, result))
      return history.p
    })()
    this.tail = task
    try {
      await task
    } finally {
      if (this.tail === task) this.tail = undefined
    }
  }
}

// Um componente vazio solicita os valores padrão do formato. Preserva
// propriedades existentes, por exemplo a massa ao adicionar um controlador.
export function applyPatch(o: Entity, patch: Patch) {
  const base = defaults()
  for (const [key, value] of Object.entries(patch)) {
    if (key === 'rules') Object.assign(o, { rules: Array.isArray(value) ? value : base.rules })
    else if (Object.hasOwn(base, key)) {
      const k = key as Component
      Object.assign(o, { [k]: Object.assign({}, o[k] ?? base[k], value) })
    } else if (['tag', 'position', 'rotation', 'scale'].includes(key)) Object.assign(o, { [key]: value })
    else throw Error('Campo desconhecido da ferramenta de cena · ' + key)
  }
}

export function applyChanges(scene: Scene, result: ToolResult) {
  const objects = new Map(scene.entities.map((o) => [o.id, o]))
  for (const { id, patch } of result.changes) {
    const object = objects.get(id)
    if (!object) throw Error('O objeto da edição não está mais na cena.')
    applyPatch(object, patch)
  }
  if (result.camera !== undefined) scene.camera = result.camera
  if (result.camera !== undefined || result.changes.some(({ patch }) => patch.camera))
    checkCameraStacks(scene.entities, scene.camera)
}

export function componentRequest(scene: Scene, key: Component, ids: Set<string>) {
  const targets = scene.entities
    .filter((o) => ids.has(o.id) && !o[key])
    .map(({ id, parent, tag, controller }) => ({ id, parent, tag, controller: !!controller }))
  return { key, mode: scene.mode, camera: scene.camera, targets }
}

export function positionRequest(members: Entity[], axis: number) {
  const objects = members.map(({ id, parent, locked, position }) => ({ id, parent, locked, position }))
  return { axis, objects }
}
