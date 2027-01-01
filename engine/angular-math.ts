// SPDX-License-Identifier: MIT
// Rotações YXZ iguais às do Stage e do System.Numerics, sem carregar o renderizador na VM.
import type { Vec } from './model'

export type Orientation = [number, number, number, number]

export function orientation(angles: Vec): Orientation {
  const k = Math.PI / 360
  const x = (angles[0] % 360) * k,
    y = (angles[1] % 360) * k,
    z = (angles[2] % 360) * k
  const sx = Math.sin(x),
    cx = Math.cos(x),
    sy = Math.sin(y),
    cy = Math.cos(y)
  const sz = Math.sin(z),
    cz = Math.cos(z)
  return [
    sx * cy * cz + cx * sy * sz,
    cx * sy * cz - sx * cy * sz,
    cx * cy * sz - sx * sy * cz,
    cx * cy * cz + sx * sy * sz,
  ]
}

export function inverse([x, y, z, w]: Orientation): Orientation {
  return [-x, -y, -z, w]
}

export function compose([x, y, z, w]: Orientation, [a, b, c, d]: Orientation): Orientation {
  return [
    w * a + x * d + y * c - z * b,
    w * b + y * d + z * a - x * c,
    w * c + z * d + x * b - y * a,
    w * d - x * a - y * b - z * c,
  ]
}

export function rotate([x, y, z, w]: Orientation, [a, b, c]: Vec): Vec {
  const u = 2 * (y * c - z * b),
    v = 2 * (z * a - x * c),
    t = 2 * (x * b - y * a)
  return [a + w * u + y * t - z * v, b + w * v + z * u - x * t, c + w * t + x * v - y * u]
}

// O logaritmo relativo guarda o arco curto em radianos. q e -q são a mesma pose.
export function arc(start: Orientation, end: Orientation): Vec {
  const [x, y, z, w] = compose(end, inverse(start))
  const n = Math.hypot(x, y, z)
  if (n < 1e-14) return [0, 0, 0]
  const k = ((w < 0 ? -2 : 2) * Math.atan2(n, Math.abs(w))) / n
  return [x * k, y * k, z * k]
}

// exp(t log(q1 q0^-1)) q0 equivale a Slerp e também aceita voltas completas conhecidas.
export function turn(start: Orientation, [x, y, z]: Vec, fraction: number): Orientation {
  const length = Math.hypot(x, y, z)
  if (!length || !fraction) return start
  const half = fraction * length * 0.5
  const k = Math.sin(half) / length
  return compose([x * k, y * k, z * k, Math.cos(half)], start)
}
