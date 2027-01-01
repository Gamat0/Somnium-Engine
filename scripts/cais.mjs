// SPDX-License-Identifier: MIT
// Cada plano vira um PNG independente embutido no projeto. Nenhum arquivo externo no Player.
import { crc32, deflateSync } from 'node:zlib'
import { readFileSync } from 'node:fs'
import assert from 'node:assert/strict'

const w = 384, h = 216
const u32 = (n) => {
  const bytes = Buffer.alloc(4)
  bytes.writeUInt32BE(n)
  return bytes
}
function chunk(name, data = Buffer.alloc(0)) {
  const body = Buffer.concat([Buffer.from(name), data])
  return Buffer.concat([u32(data.length), body, u32(crc32(body))])
}
function layer() {
  const stride = w * 4 + 1
  const pixels = Buffer.alloc(stride * h)
  function rect(x, y, width, height, rgb, alpha = 255) {
    for (let j = Math.max(0, y); j < Math.min(y + height, h); j++)
      for (let i = Math.max(0, x); i < Math.min(x + width, w); i++) {
        const pos = j * stride + 1 + 4 * i
        pixels.writeUIntBE(rgb, pos, 3)
        pixels[pos + 3] = alpha
      }
  }
  function disk(x, y, radius, rgb, alpha = 255) {
    for (let j = -radius; j <= radius; j++) {
      const r = Math.floor(Math.sqrt(radius * radius - j * j))
      rect(x - r, y + j, r * 2 + 1, 1, rgb, alpha)
    }
  }
  function png() {
    return 'data:image/png;base64,' + Buffer.concat([
      Buffer.from('89504e470d0a1a0a', 'hex'),
      chunk('IHDR', Buffer.concat([u32(w), u32(h), Buffer.from([8, 6, 0, 0, 0])])),
      chunk('IDAT', deflateSync(pixels, { level: 9 })),
      chunk('IEND'),
    ]).toString('base64')
  }
  return { rect, disk, png }
}

export function cais({ project, entity, part, validate, problems }) {
  const p = project('Luzes do Cais', '2D')
  p.goal = '1   Luar     ·     2   Lanternas     ·     3   Luz do mastro'
  const scene = p.scenes[0]
  scene.entities[0].camera.size = 10
  scene.background = '#101731'
  const sky = layer(), bay = layer(), lamps = layer()
  let seed = 4357
  const rand = (n) => Math.floor(((seed = (Math.imul(1664525, seed) + 1013904223) >>> 0) / 4294967296) * n)

  // A lua e as estrelas são a referência sem luz 2D.
  const dusk = [0x101332, 0x191e45, 0x29295a, 0x383468, 0x513d74, 0x784b78, 0xa0577d, 0xdb7379, 0xff9d7d]
  for (let i = 0; i < dusk.length; i++) sky.rect(0, 15 * i, w, 15, dusk[i])
  for (let i = 0; i < 145; i++) {
    const x = rand(w), y = rand(90)
    sky.rect(x, y, 1, 1, i % 4 ? 0x958cbe : 0xffedca)
    if (i % 23 === 0) {
      sky.rect(x - 1, y, 3, 1, 0xffedca)
      sky.rect(x, y - 1, 1, 3, 0xffedca)
    }
  }
  for (const [r, c] of [[40, 0x4b3f70], [33, 0x735580], [29, 0xb57c86], [26, 0xffdaa3], [24, 0xfff2cf]])
    sky.disk(247, 64, r, c)
  for (const [x, y, n] of [[216, 76, 20], [259, 55, 35], [168, 82, 54], [277, 61, 38], [108, 58, 41]]) {
    sky.rect(x, y, n, 2, 0xb76c8b)
    sky.rect(x + 5, y - 2, Math.floor(n / 2), 2, 0x935a87)
  }
  // A água e os prédios recebem a mesma luz, inclusive nas áreas atrás das lanternas.
  bay.rect(0, 128, w, 88, 0x6891ac)
  for (let y = 129; y < h; y++) {
    for (let i = 0; i < 12; i++) bay.rect(rand(w), y, rand(17) + 1, 1, [0x8db5c8, 0x4a647d, 0x3c516c][rand(3)])
    const reach = 9 + Math.floor((y - 128) / 3)
    if (rand(5)) bay.rect(247 + rand(reach) - reach, y, 2 + rand(reach), 1, 0xffeed6)
  }
  for (let x = 0; x < w; x++) {
    const top = Math.floor(108 - 10 * Math.sin(x / 21) - 6 * Math.cos(x / 11) - rand(3))
    bay.rect(x, top, 1, 128 - top, 0xa7a2b9)
  }
  for (let x = 0; x < w;) {
    const width = 6 + rand(13), top = 103 + rand(16)
    bay.rect(x, top, width, 128 - top, 0x383753)
    for (let j = top + 3; j < 126; j += 4)
      for (let i = x + 1; i < x + width - 2; i += 4)
        if (rand(5) === 0) lamps.rect(i, j, 2, 1, 0xffeba2)
    x += width + 1
  }
  for (const x of [45, 88, 134, 178]) {
    bay.rect(x, 151, 6, 57, 0x191728)
    bay.rect(x + 1, 156, 1, 41, 0x695262)
  }
  bay.rect(0, 150, 192, 9, 0x151327)
  bay.rect(0, 150, 192, 2, 0xcc9477)
  for (let i = 0; i < 20; i++) bay.rect(i * 10, 150, 1, 3, 0x1f1b30)
  for (const x of [45, 178]) {
    bay.rect(x, 51, 5, 99, 0x211a32)
    bay.rect(x + 4, 64, 1, 83, 0xc88e6e)
    bay.rect(x - 3, 50, 11, 3, 0x17172b)
  }
  const lights = []
  for (let x = 45; x <= 178; x++) {
    const t = (x - 45) / 133
    const y = Math.floor(53 + 102 * t * (1 - t))
    bay.rect(x, y, 2, 2, 0x17152f)
    if ((x - 54) % 19 !== 0) continue
    bay.rect(x, y, 1, 10, 0x251d2f)
    const cy = y + 13
    lights.push([x, cy])
  }
  for (let r = 19; r > 4; r--)
    for (const [x, cy] of lights) lamps.disk(x, cy, r, 0xffb96a, Math.round(122 * (1 - r / 20) ** 2))
  for (const [x, cy] of lights) {
    lamps.rect(x - 3, cy - 6, 7, 12, 0xffaa4b)
    lamps.rect(x - 4, cy - 4, 9, 8, 0xffd368)
    lamps.rect(x - 2, cy - 5, 5, 10, 0xffffe5)
    lamps.rect(x - 3, cy - 7, 7, 2, 0x52282b)
    lamps.rect(x - 3, cy + 5, 7, 2, 0x5b2f28)
    for (let j = 160; j < 201; j += 3 + rand(3)) lamps.rect(x - 4 + rand(5), j, 1 + rand(6), 1, 0xffca7f, 170)
  }
  // Barco, vela e reflexo no lado direito da baía.
  bay.rect(281, 96, 2, 64, 0x242035)
  lamps.rect(281, 96, 2, 64, 0, 0)
  for (let i = 1; i <= 47; i++) {
    const span = Math.ceil(i * 0.66)
    // Janelas ao fundo ficam ocultas pela vela, inclusive ao escurecer a baía.
    lamps.rect(280 - span, 99 + i, span, 1, 0, 0)
    lamps.rect(285, 99 + i, Math.floor(i * 0.38), 1, 0, 0)
    bay.rect(280 - span, 99 + i, span, 1, 0xffdfbd)
    bay.rect(285, 99 + i, Math.floor(i * 0.38), 1, 0xc3837b)
  }
  for (let j = 0; j < 9; j++) bay.rect(248 + j, 155 + j, 67 - 2 * j, 1, j === 0 ? 0xac8069 : 0x242035)
  for (let j = 0; j < 9; j++) lamps.rect(283, 95 + j, 17 - 2 * j, 1, 0xffaf6a)
  for (let j = 165; j < 194; j += 3) bay.rect(256 + rand(17), j, rand(28) + 3, 1, 0x283149)

  for (const [id, name, image, z] of [[0, 'Céu sem iluminação', sky, 0], [1, 'Baía', bay, 1], [2, 'Lanternas', lamps, 2]]) {
    const asset = 'plano' + id
    p.assets.push({ id: asset, name: name + '.png', kind: 'image', data: image.png() })
    scene.entities.push(entity(name, {
      position: [0, 0, z],
      mesh: part('mesh', { shape: 'sprite', asset, color: '#ffffff', cast: false,
        spriteSize: [10 * w / h, 10], spriteLit: id !== 0, spriteLayer: id }),
    }))
  }
  p.scripts.push({ id: 'luzes', name: 'LuzesDoCais.cs', code: readFileSync('art/components/LuzesDoCais.cs', 'utf8') })
  for (const [id, name, color] of [[1, 'Luar da baía', '#86bdff'], [2, 'Luz das lanternas', '#ffe9bd']])
    scene.entities.push(entity(name, {
      light: part('light', { type: 'global2d', color, power: 1, spriteLayers: [id] }),
      components: [{ id: 'interruptor' + id, script: 'luzes', enabled: true, values: { tecla: id } }],
    }))
  // O facho nasce no topo do mastro e atinge só parte da textura da baía.
  scene.entities.push(entity('Luz do mastro', {
    position: [4.15, 0.65, 1], rotation: [0, 0, 180],
    light: part('light', { type: 'spot2d', color: '#ffb769', power: 2.3, spriteLayers: [1],
      range: 4.5, innerRadius: 0.7, innerAngle2D: 32, outerAngle2D: 68, falloff2D: 0.5 }),
    components: [{ id: 'interruptor3', script: 'luzes', enabled: true, values: { tecla: 3, repouso: 0 } }],
  }))
  const result = validate(p)
  assert.deepEqual(problems(result), [])
  return result
}
