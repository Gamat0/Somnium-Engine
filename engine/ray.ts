// SPDX-License-Identifier: MIT
import type { Entity, Vec } from './model'
import { sharedKernel } from './kernel'
import { simulated } from './body-access'
import { QueryMode, queryBody, queryResult } from './query-core'
import { querySurface, solidSurface } from './mesh-query'

export function forward(rotation: Vec, core = sharedKernel.queries): Vec {
  const address = core.query_forward(rotation[0], rotation[1])
  const [x, y, z] = new Float64Array(core.memory.buffer, address, 3)
  return [x, y, z]
}
export interface Hit {
  entity: Entity
  distance: number
  point: Vec
}
// direction é normalizada internamente. Origem dentro de um corpo produz distância zero.
export function raycast(
  origin: Vec,
  direction: Vec,
  objects: Entity[],
  limit = 1e6,
  dimensions = 3,
  core = sharedKernel.queries,
): Hit | undefined {
  if (!core.query_begin(dimensions, QueryMode.Aim, limit, ...origin, ...direction)) return
  let entity: Entity | undefined
  let surface: Hit | undefined
  const mode = dimensions === 2 ? '2D' : '3D'
  for (const e of objects) {
    if (!e.active || !simulated(e, mode)) continue
    if (dimensions === 3 && solidSurface(e)) {
      const sample = querySurface(e, e, { origin, direction, limit })
      if (sample && (!entity || sample.distance <= (surface ?? queryResult(core)).distance)) {
        entity = e
        surface = { entity, distance: sample.distance, point: sample.point }
      }
    } else if (!e.collider?.triangleMesh && queryBody(core, e, dimensions)) {
      if (surface && surface.distance < queryResult(core).distance) continue
      surface = undefined
      entity = e
    }
  }
  if (surface) return surface
  if (!entity) return
  const { distance, point } = queryResult(core)
  return { entity, distance, point }
}
