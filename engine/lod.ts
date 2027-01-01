// SPDX-License-Identifier: MIT
import { OrthographicCamera, Vector3, type Camera, type Group, type Object3D } from 'three'
import type { Entity } from './model'
type LodGroup = NonNullable<Entity['lodGroup']>

// Os limites medem uma fração da altura da tela. Como no caminho nativo,
// a maior escala dos eixos ajusta a altura de referência do grupo.
export function selectLod(
  group: LodGroup,
  scale: number,
  projectionY: number,
  distance: number,
  ortho: boolean,
) {
  const ratio = (group.size * scale * Math.abs(projectionY) * 0.5) / (ortho ? 1 : Math.max(distance, 1e-5))
  return group.heights.findIndex((min) => ratio >= min)
}

type Entry = { root: Group; source?: Entity }
export function hideDetails(items: Map<string, Entry>, camera: Camera, hidden: Object3D[]) {
  const eye = camera.getWorldPosition(new Vector3()),
    pivot = new Vector3()
  for (const { source, root } of items.values()) {
    if (!source?.lodGroup) continue
    root.getWorldPosition(pivot)
    const level = selectLod(
      source.lodGroup,
      root.matrixWorld.getMaxScaleOnAxis(),
      camera.projectionMatrix.elements[5],
      eye.distanceTo(pivot),
      camera instanceof OrthographicCamera,
    )
    for (const child of root.children) {
      const index = items.get(child.userData.entity)?.source?.lodIndex
      if (child.visible && index != null && index !== level) {
        child.visible = false
        hidden.push(child)
      }
    }
  }
}
