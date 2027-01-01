// SPDX-License-Identifier: MIT
export type TerrainRecipe = {
  preset: 'hills' | 'mountains' | 'dunes' | 'island' | 'flat'
  frequency: number
  octaves: number
  persistence: number
  lacunarity: number
  offsetX: number
  offsetZ: number
  erosion: number
  terraces: number
}

const clamp = (x: number) => Math.max(0, Math.min(1, x))
const mix = (a: number, b: number, t: number) => a + (b - a) * t

export const defaultTerrainRecipe: TerrainRecipe = {
  preset: 'hills',
  frequency: 3,
  octaves: 5,
  persistence: 0.5,
  lacunarity: 2,
  offsetX: 0,
  offsetZ: 0,
  erosion: 0,
  terraces: 0,
}

function smooth(a: number, b: number, x: number) {
  const t = clamp((x - a) / (b - a))
  return t * t * (3 - 2 * t)
}
const fade = (t: number) => t * t * t * (t * (t * 6 - 15) + 10)

// Mesma sequência de inteiros de 32 bits e arredondamentos de LandscapeGenerator.cs.
function gradient(seed: number, i: number, j: number, x: number, z: number) {
  let h = seed ^ Math.imul(i, 0x9e3779b1) ^ Math.imul(j, 0x85ebca77)
  h = Math.imul(h ^ (h >>> 16), 0x7feb352d)
  h = Math.imul(h ^ (h >>> 15), 0x846ca68b)
  switch ((h ^ (h >>> 16)) & 7) {
    case 0:
      return x
    case 1:
      return -x
    case 2:
      return z
    case 3:
      return -z
    case 4:
      return (x + z) * Math.SQRT1_2
    case 5:
      return (x - z) * Math.SQRT1_2
    case 6:
      return (z - x) * Math.SQRT1_2
    default:
      return (-x - z) * Math.SQRT1_2
  }
}
function noise(seed: number, x: number, z: number) {
  const i = Math.floor(x),
    j = Math.floor(z)
  x -= i
  z -= j
  const t = fade(x)
  const low = mix(gradient(seed, i, j, x, z), gradient(seed, i + 1, j, x - 1, z), t)
  const high = mix(gradient(seed, i, j + 1, x, z - 1), gradient(seed, i + 1, j + 1, x - 1, z - 1), t)
  return 1.4 * mix(low, high, fade(z))
}
function sample(seed: number, r: TerrainRecipe, detail: number, ix: number, iz: number) {
  const x = ((r.offsetX * detail + ix) / detail) * r.frequency + 7.31
  const z = ((r.offsetZ * detail + iz) / detail) * r.frequency - 4.63
  const warp = noise(seed ^ 0x3ba1, x * 0.47, z * 0.47)
  const drift = noise(seed ^ 0x571d, x * 0.39, z * 0.39)
  let u = x + 0.56 * warp,
    v = z + 0.56 * drift
  let sum = 0,
    weight = 0,
    ridges = 0,
    gain = 1,
    freq = r.frequency
  for (let k = 0; k < r.octaves; ++k) {
    const w = k === 0 ? gain : gain * (1 - smooth(0.28, 0.6, freq / detail))
    if (!w) break
    const n = noise(seed + k * 7919, u, v)
    const ridge = 1 - Math.abs(n)
    sum += n * w
    ridges += ridge * ridge * w
    weight += w
    const a = (0.8 * u + 0.6 * v) * r.lacunarity
    v = (0.8 * v - 0.6 * u) * r.lacunarity
    u = a
    gain *= r.persistence
    freq *= r.lacunarity
  }
  const hills = sum / weight,
    crest = ridges / weight
  let height = 0.46 + 0.62 * hills + 0.28 * warp
  if (r.preset === 'mountains')
    height = 0.035 + 0.97 * crest * crest * (0.72 + 0.28 * smooth(-0.4, 0.45, drift)) + 0.12 * hills
  else if (r.preset === 'dunes') {
    const phase = 1.54 * (x + 0.29 * z) + 0.64 * warp + 0.16 * hills
    const t = phase - Math.floor(phase)
    const wave = t < 0.74 ? smooth(0, 0.74, t) : 1 - smooth(0.74, 1, t)
    height = 0.17 + 0.11 * hills + 0.13 * drift + wave * (0.39 + 0.14 * warp)
  } else if (r.preset === 'island') {
    const a = (2 * ix) / detail - 1,
      b = (2 * iz) / detail - 1
    const radius = Math.sqrt(a * a + b * b)
    const mask = 1 - smooth(0.38, 0.96, radius + 0.22 * drift * (1 - smooth(0.6, 1, radius)))
    height = mask * (0.23 + 0.63 * crest * crest + 0.21 * hills + 0.1 * warp)
  }
  height = clamp(height)
  if (r.terraces < 2) return height
  const bands = height * r.terraces,
    step = Math.floor(bands)
  return (step + smooth(0.32, 0.68, bands - step)) / r.terraces
}

export function generateTerrain(detail: number, seed: number, r: TerrainRecipe) {
  if (!Number.isInteger(detail) || detail < 2 || detail > 128) throw Error('Resolução de terreno inválida.')
  const side = detail + 1
  if (r.preset === 'flat') return new Float32Array(side * side)
  const pad = r.erosion,
    stride = side + 2 * pad
  let heights = new Float32Array(stride * stride)
  for (let z = 0; z < stride; z++)
    for (let x = 0; x < stride; x++) heights[x + z * stride] = sample(seed, r, detail, x - pad, z - pad)
  if (!pad) return heights
  // Cada passo afeta só os quatro vizinhos. Uma margem por passo evita emendas.
  let next = new Float32Array(heights.length)
  const talus = 1.15 / detail
  const flux = (d: number) => Math.sign(d) * Math.max(0, Math.abs(d) - talus)
  for (let step = 1; step <= pad; ++step) {
    for (let z = step; z < stride - step; z++)
      for (let x = step; x < stride - step; x++) {
        const i = x + z * stride,
          h = heights[i]
        const transfer =
          flux(heights[i - 1] - h) +
          flux(heights[i + 1] - h) +
          flux(heights[i - stride] - h) +
          flux(heights[i + stride] - h)
        next[i] = h + 0.18 * transfer
      }
    const old = heights
    heights = next
    next = old
  }
  const out = new Float32Array(side * side)
  for (let z = 0; z < side; z++) {
    const i = (z + pad) * stride + pad
    out.set(heights.subarray(i, i + side), z * side)
  }
  return out
}

// Colunas em +X e linhas em +Z. Ao redimensionar, conserve os quatro cantos.
function resizeGrid(size: number, target: number, read: (i: number) => number) {
  const grid = new Float32Array(target * target)
  const ratio = (size - 1) / (target - 1)
  for (let z = 0; z < target; ++z) {
    const v = z * ratio
    const b = Math.min(Math.floor(v), size - 2)
    for (let x = 0; x < target; ++x) {
      const u = x * ratio
      const a = Math.min(Math.floor(u), size - 2)
      const i = a + b * size
      grid[x + z * target] = clamp(
        mix(mix(read(i), read(i + 1), u - a), mix(read(i + size), read(i + size + 1), u - a), v - b),
      )
    }
  }
  return grid
}

export function resizeHeights(heights: ArrayLike<number>, target: number) {
  const size = Math.sqrt(heights.length)
  if (!Number.isInteger(size) || size < 2) throw Error('A grade de alturas precisa ser quadrada.')
  return resizeGrid(size, target, (i) => heights[i])
}

export type RawOptions = { bits: 8 | 16; littleEndian: boolean; flip: boolean }
function rawOffset(i: number, size: number, format: RawOptions) {
  const row = Math.floor(i / size)
  return ((format.flip ? size - 1 - row : row) * size + (i % size)) * (format.bits / 8)
}

export function readRaw(buffer: ArrayBuffer, target: number, format: RawOptions) {
  const size = Math.sqrt(buffer.byteLength / (format.bits / 8))
  if (!Number.isInteger(size) || size < 2 || size > 4097)
    throw Error('Escolha um RAW quadrado de 2 a 4.097 amostras por lado e confira os bits.')
  const data = new DataView(buffer)
  return resizeGrid(size, target, (i) => {
    const offset = rawOffset(i, size, format)
    return format.bits === 8
      ? data.getUint8(offset) / 255
      : data.getUint16(offset, format.littleEndian) / 65535
  })
}

export function writeRaw(heights: Float32Array, format: RawOptions) {
  const data = new DataView(new ArrayBuffer(heights.length * (format.bits / 8)))
  const size = Math.sqrt(heights.length)
  for (let i = 0; i < heights.length; ++i) {
    const offset = rawOffset(i, size, format)
    const h = clamp(heights[i])
    if (format.bits === 8) data.setUint8(offset, Math.round(h * 255))
    else data.setUint16(offset, Math.round(h * 65535), format.littleEndian)
  }
  return data.buffer
}
