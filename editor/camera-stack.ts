// SPDX-License-Identifier: MIT
import { entity, isBaseCamera, part } from '../engine/model'
import type { Entity, Scene } from '../engine/model'

export const maxOverlays = 8

export function removeFromStacks(scene: Scene, ids: Set<string>) {
  for (const e of scene.entities) {
    const stack = e.camera?.cameraStack
    if (stack?.some((id) => ids.has(id))) e.camera!.cameraStack = stack.filter((id) => !ids.has(id))
  }
}

export function cameraType(scene: Scene, id: string, overlay: boolean) {
  const camera = scene.entities.find((e) => e.id === id)?.camera
  if (!camera || overlay === (camera.renderType === 'overlay')) return
  if (overlay) {
    if (scene.camera === id || camera.cameraStack?.length) return
    delete camera.cameraStack
    camera.renderType = 'overlay'
  } else {
    removeFromStacks(scene, new Set([id]))
    camera.renderType = 'base'
    if (!scene.camera) scene.camera = id
  }
}

// O rascunho só recebe a nova ordem depois de conferir os IDs atuais da cena.
export function setStack(scene: Scene, owner: string, ids: string[]) {
  const base = scene.entities.find((e) => e.id === owner)
  if (!isBaseCamera(base) || ids.length > maxOverlays || new Set(ids).size !== ids.length) return
  const valid = new Set(scene.entities.filter((e) => e.camera?.renderType === 'overlay').map((e) => e.id))
  if (ids.every((id) => valid.has(id))) base!.camera!.cameraStack = [...ids]
}

export function canCreateOverlay(scene: Scene, owner: Entity) {
  if (
    !isBaseCamera(owner) ||
    scene.entities.length >= 8192 ||
    (owner.camera?.cameraStack?.length ?? 0) >= maxOverlays
  )
    return false
  let depth = 0
  for (let parent = owner.parent; parent; parent = scene.entities.find((o) => o.id === parent)?.parent ?? '')
    if (++depth >= 64) return false
  return true
}

export function newOverlay(scene: Scene, ownerId: string) {
  const base = scene.entities.find((e) => e.id === ownerId)
  if (!base?.camera || !canCreateOverlay(scene, base)) return
  const { projection, size, fov, nearClip, farClip, renderShadows } = base.camera
  const names = new Set(scene.entities.map((e) => e.name))
  let index = 1
  while (names.has('Sobreposição ' + index)) index++
  const child = entity('Sobreposição ' + index, {
    parent: base.id,
    camera: part('camera', {
      projection,
      size,
      fov,
      nearClip,
      farClip,
      renderShadows,
      renderType: 'overlay',
      clearDepth: true,
      cullingMask: 0,
    }),
  })
  scene.entities.push(child)
  base.camera.cameraStack = [...(base.camera.cameraStack ?? []), child.id]
  return child.id
}
