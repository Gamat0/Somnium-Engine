// SPDX-License-Identifier: MIT
import type { Entity, Vec } from './model'
import { shapeCode } from './body-access'
import { colliderRotation } from './collider-pose'
import type { QueryPose } from './query-transforms'

// Mesmo contrato de native/queries.hpp. Os dados pertencem à instância atual
// do núcleo. Copiamos o acerto antes da próxima consulta ou alocação pelo Lua.
export const enum QueryMode {
  Area,
  Ray,
  Aim,
  CapsuleArea,
  Sweep,
  ContactSweep,
  CapsuleSweep,
}
export interface QueryCore {
  memory: WebAssembly.Memory
  query_begin(dimensions: number, mode: QueryMode, limit: number, ...vectors: [...Vec, ...Vec]): number
  query_capsule(dx: number, dy: number, dz: number, radius: number, initial: number): number
  query_box(
    hx: number,
    hy: number,
    hz: number,
    qx: number,
    qy: number,
    qz: number,
    qw: number,
    initial: number,
  ): number
  query_rotation(x: number, y: number, z: number, w: number): number
  query_test(shape: number, ...vectors: [...Vec, ...Vec, ...Vec, ...Vec]): number
  query_buffer(): number
  query_forward(pitch: number, yaw: number): number
}

export function queryBody(core: QueryCore, body: Entity, dimensions: number, pose: QueryPose = body) {
  const c = body.collider
  if (!c) return false
  // Evita montar um array de argumentos por colisor durante a varredura.
  const p = pose.position,
    o = c.offset,
    s = pose.scale,
    size = c.size
  const r = pose.rotation
  if (
    (r[2] || (dimensions === 3 && (r[0] || r[1]))) &&
    !core.query_rotation(...colliderRotation(pose, dimensions))
  )
    return false
  return core.query_test(
    shapeCode(c, dimensions),
    p[0],
    p[1],
    p[2],
    o[0],
    o[1],
    o[2],
    s[0],
    s[1],
    s[2],
    size[0],
    size[1],
    size[2],
  )
}

export function queryResult(core: QueryCore) {
  const [distance, x, y, z, nx, ny, nz] = new Float64Array(core.memory.buffer, core.query_buffer(), 7)
  return { distance, point: [x, y, z] as Vec, normal: [nx, ny, nz] as Vec }
}
