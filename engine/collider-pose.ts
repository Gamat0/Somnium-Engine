// SPDX-License-Identifier: MIT
import { orientation, rotate } from './angular-math'
import { fitCapsule, shapeCode } from './body-access'
import type { Orientation } from './angular-math'
import type { Entity, Vec } from './model'

// Corpos físicos são raízes. A pose pode vir da cena ou da última sincronização.
export function colliderRotation(e: Pick<Entity, 'rotation'>, d: number): Orientation {
  return orientation(d === 2 ? [0, 0, e.rotation[2]] : e.rotation)
}

// O deslocamento do colisor já está em unidades físicas. A escala é aplicada só
// às dimensões da primitiva. O plano de simulação 2D ignora a profundidade.
export function colliderOffset(e: Pick<Entity, 'rotation' | 'collider'>, d: number): Vec {
  const offset = e.collider?.offset
  if (!offset || !offset.some(Boolean)) return [0, 0, 0]
  return rotate(colliderRotation(e, d), d === 2 ? [offset[0], offset[1], 0] : offset)
}

// Uma caixa orientada, um segmento ou um ponto, dilatado pelo raio local.
// A projeção no plano de apoio usa os eixos reais. Só a grade usa a AABB.
export function colliderSupport(e: Entity, d: number) {
  const c = e.collider
  const size = e.scale.map((s, i) => Math.max(0.001, Math.abs(s * (c?.size[i] ?? 1)) * 0.5))
  const shape = c ? shapeCode(c, d) : 0
  if (shape === 1) size.fill(Math.min(...size.slice(0, d)))
  if (shape >= 2) fitCapsule(size, 0, d, shape - 2)
  const radius = shape ? size[shape === 2 ? 1 : 0] : 0
  const rotation = colliderRotation(e, d)
  const axes: Vec[] = []
  for (let k = 0; k < d; ++k) {
    const axis: Vec = [0, 0, 0]
    axis[k] = size[k] - radius
    if (axis[k]) axes.push(rotate(rotation, axis))
  }
  const project = (x: number, y: number, z: number) => {
    let width = radius ? radius * Math.hypot(x, y, z) : 0
    for (const a of axes) width += Math.abs(x * a[0] + y * a[1] + z * a[2])
    return width
  }
  const half: Vec = [project(1, 0, 0), project(0, 1, 0), d === 3 ? project(0, 0, 1) : 0]
  return { axes, radius, half, project, offset: colliderOffset(e, d) }
}
