// SPDX-License-Identifier: MIT
import { compose, turn } from './angular-math'
import type { Orientation } from './angular-math'
import type { Vec } from './model'

export interface PrincipalAxes {
  moments: Vec
  rotation?: Vec
}

function eulerYXZ([x, y, z, w]: Orientation): Vec {
  const deg = 180 / Math.PI
  const sine = 2 * (x * w - y * z)
  const yawX = 2 * (x * z + y * w),
    yawZ = 1 - 2 * (x * x + y * y)
  const cosine = Math.hypot(yawX, yawZ)
  const pitch = Math.atan2(sine, cosine) * deg
  if (cosine < 1e-10) return [pitch, Math.atan2(2 * (y * w - x * z), 1 - 2 * (y * y + z * z)) * deg, 0]
  return [pitch, Math.atan2(yawX, yawZ) * deg, Math.atan2(2 * (x * y + z * w), 1 - 2 * (x * x + z * z)) * deg]
}

// Teorema dos eixos paralelos para um pivô manual. Se o deslocamento
// combinar vários eixos, os termos fora da diagonal também geram torque.
export function shiftedAxes(base: Vec, mass: number, [x, y, z]: Vec): PrincipalAxes {
  const moments: Vec = [
    base[0] + mass * (y * y + z * z),
    base[1] + mass * (x * x + z * z),
    base[2] + mass * (x * x + y * y),
  ]
  const xy = -mass * x * y,
    xz = -mass * x * z,
    yz = -mass * y * z
  if (!xy && !xz && !yz) return { moments }
  const matrix: Vec[] = [
    [moments[0], xy, xz],
    [xy, moments[1], yz],
    [xz, yz, moments[2]],
  ]
  let q: Orientation = [0, 0, 0, 1]
  // Jacobi para uma matriz simétrica 3 × 3. A cada rotação anula-se o
  // maior termo cruzado e acumulam-se os eixos que definem o tensor.
  for (let sweep = 0; sweep < 20; sweep++) {
    let a = 0,
      b = 1
    if (Math.abs(matrix[0][2]) > Math.abs(matrix[a][b])) b = 2
    if (Math.abs(matrix[1][2]) > Math.abs(matrix[a][b])) {
      a = 1
      b = 2
    }
    const cross = matrix[a][b]
    if (Math.abs(cross) <= Number.EPSILON * Math.max(...moments)) break
    const diff = matrix[a][a] - matrix[b][b]
    const theta = diff === 0 ? Math.PI / 4 : Math.atan((2 * cross) / diff) * 0.5
    const c = Math.cos(theta),
      s = Math.sin(theta)
    const k = 3 - a - b
    const axis: Vec = [0, 0, 0]
    axis[k] = k === 1 ? -theta : theta
    q = compose(q, turn([0, 0, 0, 1], axis, 1))
    const u = matrix[k][a],
      v = matrix[k][b]
    matrix[k][a] = matrix[a][k] = c * u + s * v
    matrix[k][b] = matrix[b][k] = c * v - s * u
    matrix[a][a] += Math.tan(theta) * cross
    matrix[b][b] -= Math.tan(theta) * cross
    matrix[a][b] = matrix[b][a] = 0
  }
  return {
    moments: base.map((_, i) => Math.max(Math.min(...base), matrix[i][i])) as Vec,
    rotation: eulerYXZ(q),
  }
}
