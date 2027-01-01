// Fixtures locais. Um triângulo glTF animado e um impulso suave em WAV.
import { browser, file, freeMouse, watch, shot } from './browser.mjs'
import assert from 'node:assert/strict'
import fs from 'node:fs'
const binary = Buffer.from(new Float32Array([-2, -2, 0, 2, -2, 0, 0, 2, 0, 0, 1, 0, 0, 0, 1.5, 0, 0]).buffer)
const info = JSON.stringify({
  asset: { version: '2.0' },
  scene: 0,
  scenes: [{ nodes: [0] }],
  nodes: [{ mesh: 0 }],
  meshes: [{ primitives: [{ attributes: { POSITION: 0 }, material: 0 }] }],
  materials: [
    {
      doubleSided: true,
      pbrMetallicRoughness: { baseColorFactor: [0.95, 0.05, 0.35, 1], metallicFactor: 0, roughnessFactor: 1 },
    },
  ],
  accessors: [
    { bufferView: 0, componentType: 5126, count: 3, type: 'VEC3', max: [2, 2, 0], min: [-2, -2, 0] },
    { bufferView: 1, componentType: 5126, count: 2, type: 'SCALAR', min: [0], max: [1] },
    { bufferView: 2, componentType: 5126, count: 2, type: 'VEC3' },
  ],
  animations: [
    {
      name: 'Mover',
      channels: [{ sampler: 0, target: { node: 0, path: 'translation' } }],
      samplers: [{ input: 1, output: 2, interpolation: 'LINEAR' }],
    },
  ],
  bufferViews: [
    { buffer: 0, byteOffset: 0, byteLength: 36 },
    { buffer: 0, byteOffset: 36, byteLength: 8 },
    { buffer: 0, byteOffset: 44, byteLength: 24 },
  ],
  buffers: [{ byteLength: binary.length }],
})
const head = Buffer.from(info.padEnd(Math.ceil(info.length / 4) * 4, ' '))
const b32 = (...numbers) => Buffer.from(new Uint32Array(numbers).buffer)
fs.writeFileSync(
  'build/test.glb',
  Buffer.concat([
    b32(0x46546c67, 2, 28 + head.length + binary.length, head.length, 0x4e4f534a),
    head,
    b32(binary.length, 0x004e4942),
    binary,
  ]),
)
const wave = Buffer.alloc(2048)
for (let i = 0; i < wave.length; i++) wave[i] = Math.round(128 + ((i % 5) - 2) * 4 * Math.exp(-i / 125))
fs.writeFileSync(
  'build/test.wav',
  Buffer.concat([
    Buffer.from('RIFF'),
    b32(36 + wave.length),
    Buffer.from('WAVEfmt '),
    b32(16, 65537, 22050, 22050, 524289),
    Buffer.from('data'),
    b32(wave.length),
    wave,
  ]),
)
const b = await browser()
try {
  const pg = await b.newPage({ viewport: { width: 1280, height: 800 } })
  const check = watch(pg)
  await pg.addInitScript(() => {
    window.sounds = 0
    const start = AudioBufferSourceNode.prototype.start
    AudioBufferSourceNode.prototype.start = function (...args) {
      window.sounds++
      return start.apply(this, args)
    }
  })
  const click = (name) => pg.getByRole('button', { name, exact: true }).first().click()
  await freeMouse(pg)
  await pg.goto(file('dist/index.html'))
  await click('Novo projeto')
  await pg.locator('.creator nav button').filter({ hasText: 'Cena 3D' }).click()
  await click('Criar projeto')
  await pg.locator('.files input[type=file]').setInputFiles(['build/test.glb', 'build/test.wav'])
  await pg.locator('.file-grid button').first().dblclick()
  await pg.locator('.file-grid button').last().dblclick()
  await pg.waitForTimeout(300)
  await click('Jogar (F5)')
  await pg.waitForFunction(() => window.sounds > 0)
  await pg.waitForTimeout(300)
  const image = () => pg.locator('.sn-game canvas').evaluate((c) => c.toDataURL())
  const a = await image()
  await pg.waitForTimeout(350)
  const end = await image()
  assert.ok(a !== end, 'Animação GLB não atualizou')
  await shot(pg, 'gltf')
  await click('Parar (F5)')
  await click('Exportar')
  const wait = pg.waitForEvent('download')
  await click('Exportar jogo')
  await (await wait).saveAs('build/test-glb.html')
  await pg.goto(file('build/test-glb.html'))
  await pg.locator('.sn-game canvas').waitFor()
  await pg.waitForFunction(() => window.sounds > 0)
  await pg.waitForTimeout(300)
  const first = await image()
  await pg.waitForTimeout(300)
  assert.notEqual(first === (await image()), true)
  check()
  console.log('GLB com animação e reprodução WAV no editor e no build OK')
} finally {
  await b.close()
}
