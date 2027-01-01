// SPDX-License-Identifier: MIT
// Texturas periódicas do modelo Prisma, geradas de forma determinística para o build.
import fs from 'node:fs'
import { deflateSync, crc32 } from 'node:zlib'

const size = 512
const count = size * size
let seed = 37041
const random = () => (seed = (Math.imul(1664525, seed) + 1013904223) >>> 0) / 4294967296
const limit = (n) => Math.min(255, Math.max(0, Math.round(n)))
const wrap = (i) => (i + size) % size
function chunk(type, data) {
  const bytes = Buffer.alloc(data.length + 12)
  bytes.writeUInt32BE(data.length)
  bytes.write(type, 4, 'ascii')
  data.copy(bytes, 8)
  bytes.writeUInt32BE(crc32(bytes.subarray(4, -4)), bytes.length - 4)
  return bytes
}
function texture(name, color) {
  const header = Buffer.alloc(13)
  header.writeUInt32BE(size)
  header.writeUInt32BE(size, 4)
  header[8] = 8
  header[9] = 2
  const stride = size * 3 + 1
  const pixels = Buffer.alloc(size * stride)
  for (let y = 0; y < size; y++)
    for (let x = 0; x < size; x++) {
      const offset = y * stride + 1 + x * 3
      const c = color(x, y)
      for (let i = 0; i < 3; i++) pixels[offset + i] = limit(c[i])
    }
  const png = Buffer.concat([
    Buffer.from('89504e470d0a1a0a', 'hex'),
    chunk('IHDR', header),
    chunk('IDAT', deflateSync(pixels, { level: 9 })),
    chunk('IEND', Buffer.alloc(0)),
  ])
  fs.mkdirSync('build/art', { recursive: true })
  fs.writeFileSync('build/art/' + name + '.png', png)
}
const height = new Float32Array(count)
for (let i = 0; i < 1800; i++) {
  const cx = random() * size,
    cy = random() * size
  const radius = 1.6 + Math.pow(random(), 7) * 20
  const extent = Math.ceil(radius * 1.4)
  const strength = 0.18 + random() * 0.82
  for (let y = -extent; y <= extent; y++)
    for (let x = -extent; x <= extent; x++) {
      const u = Math.floor(cx) + x,
        v = Math.floor(cy) + y
      const d = Math.hypot(u - cx, v - cy) / radius
      const rim = 21 * Math.exp(-Math.pow((d - 0.91) * 7, 2))
      const basin = -16 * Math.max(0, 1 - d * d)
      height[wrap(v) * size + wrap(u)] += strength * (rim + basin)
    }
}
texture('regolith', (x, y) => {
  const light = height[y * size + wrap(x - 1)] - height[wrap(y - 1) * size + wrap(x + 1)]
  const large =
    Math.sin((x * Math.PI) / 64 + Math.cos((y * Math.PI) / 32) * 0.7) + Math.cos(((x + y) * Math.PI) / 128)
  const g = 124 + 7 * large + height[y * size + x] + light * 0.8 + random() * 6
  return [g * 0.98, g, g * 1.045]
})
texture('porcelain', (x, y) => {
  const d = Math.min(x, y, size - 1 - x, size - 1 - y)
  if (d < 1) return [110, 146, 172]
  if (d < 2) return [170, 193, 213]
  if (d < 3) return [199, 216, 235]
  return [232, 247, 255]
})
texture('checker', (x, y) => (((x >> 6) + (y >> 6)) % 2 ? [228, 230, 231] : [81, 85, 88]))
