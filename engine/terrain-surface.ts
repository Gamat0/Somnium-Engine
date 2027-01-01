// SPDX-License-Identifier: MIT
import type { Entity } from './model'
import type { QueryPose } from './query-transforms'

type Surface = NonNullable<Entity['terrain']>

export function solidTerrain(e: Entity, pose: QueryPose = e) {
  return (
    !!e.terrain?.solid &&
    !e.parent &&
    pose.rotation.every((a) => a % 360 === 0) &&
    Math.abs(pose.scale[0]) > 1e-8 &&
    Math.abs(pose.scale[2]) > 1e-8
  )
}

// A grade de autoria pode ter outra resolução. Reamostre só os vértices.
// A interpolação no interior de cada triângulo é plana, nunca bilinear.
export function terrainVertices(t: Surface) {
  const n = t.detail,
    h = t.heights,
    side = h ? Math.sqrt(h.length) : 0
  if (h && side === n + 1) return h
  const samples = new Float64Array((n + 1) ** 2)
  for (let j = 0; j <= n; j++)
    for (let i = 0; i <= n; i++) {
      const index = j * (n + 1) + i
      if (h && side >= 3 && Number.isInteger(side)) {
        const u = (i / n) * (side - 1),
          v = (j / n) * (side - 1)
        const a = Math.min(Math.floor(u), side - 2),
          b = Math.min(Math.floor(v), side - 2),
          k = a + b * side
        const low = h[k] + (h[k + 1] - h[k]) * (u - a)
        const high = h[k + side] + (h[k + side + 1] - h[k + side]) * (u - a)
        samples[index] = low + (high - low) * (v - b)
      } else {
        const x = i / n - 0.5,
          z = j / n - 0.5
        samples[index] =
          0.32 *
          (Math.sin(x * 9 + t.seed) * Math.cos(z * 11 - t.seed) +
            0.4 * Math.sin((x + z) * 18 - t.seed) +
            0.16 * Math.sin(x * 34) * Math.sin(z * 34 + t.seed))
      }
    }
  return samples
}

// Os quatro canais de cada vértice medem cobertura. A parcela sem pintura
// deixa aparecer o gradiente original de altitude.
export function terrainWeights(t: Surface) {
  if (!t.paint || !t.layers) return
  const raw = atob(t.paint)
  if (raw.length !== 4 * (t.detail + 1) ** 2) return
  return Uint8Array.from(raw, (c) => c.charCodeAt(0))
}

export function encodeWeights(weights: Uint8Array) {
  let raw = ''
  for (let i = 0; i < weights.length; i += 8192)
    raw += String.fromCharCode(...weights.subarray(i, i + 8192))
  return btoa(raw)
}

export function resizeSurface(t: Surface, detail: number) {
  if (t.detail === detail) return
  if (!Number.isInteger(detail) || detail < 2 || detail > 128)
    throw new RangeError('Resolução de terreno inválida.')
  const ratio = t.detail / detail
  if (t.holes?.length) {
    const holes = new Set(t.holes)
    const next: number[] = []
    for (let z = 0; z < detail; z++)
      for (let x = 0; x < detail; x++)
        if (holes.has(Math.floor((z + 0.5) * ratio) * t.detail + Math.floor((x + 0.5) * ratio)))
          next.push(z * detail + x)
    if (next.length) t.holes = next
    else delete t.holes
  }
  const src = terrainWeights(t)
  if (src) {
    const next = new Uint8Array(4 * (detail + 1) ** 2)
    for (let z = 0; z <= detail; z++)
      for (let x = 0; x <= detail; x++) {
        const i = (Math.round(z * ratio) * (t.detail + 1) + Math.round(x * ratio)) * 4
        next.set(src.subarray(i, i + 4), (z * (detail + 1) + x) * 4)
      }
    t.paint = encodeWeights(next)
  }
}

// Mesma diagonal, ordem de vértices e células abertas do Direct3D e do colisor.
export function terrainIndices(detail: number, holes?: number[]) {
  const removed = new Set(holes)
  const indices: number[] = []
  const side = detail + 1
  for (let z = 0; z < detail; z++)
    for (let x = 0; x < detail; x++) {
      if (removed.has(z * detail + x)) continue
      const i = z * side + x
      indices.push(i, i + side, i + side + 1, i, i + side + 1, i + 1)
    }
  return indices
}
