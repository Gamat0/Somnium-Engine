// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { build } from 'esbuild'
import { browser, file, watch } from './browser.mjs'

const result = await build({
  entryPoints: ['engine/terrain-generator.ts'],
  format: 'esm',
  bundle: true,
  write: false,
})
const { generateTerrain, defaultTerrainRecipe, readRaw, writeRaw } = await import(
  'data:text/javascript;base64,' + Buffer.from(result.outputFiles[0].contents).toString('base64')
)
// Referência Float32 de LandscapeGenerator.cs.
for (const [preset, hash] of Object.entries({
  hills: 3874300089,
  mountains: 456761610,
  dunes: 3304535885,
  island: 200678620,
  flat: 1852066719,
})) {
  const samples = generateTerrain(48, 42, { ...defaultTerrainRecipe, preset })
  let h = 2166136261
  for (const v of new Uint32Array(samples.buffer)) h = Math.imul(h ^ v, 16777619) >>> 0
  assert.equal(h, hash, preset)
}
const source = generateTerrain(64, 42, { ...defaultTerrainRecipe, erosion: 4 })
const right = generateTerrain(64, 42, { ...defaultTerrainRecipe, erosion: 4, offsetX: 1 })
for (let z = 0; z <= 64; z++) assert.equal(source[z * 65 + 64], right[z * 65])
for (const bits of [8, 16])
  for (const littleEndian of [false, true])
    for (const flip of [false, true]) {
      const format = { bits, littleEndian, flip }
      const values = readRaw(writeRaw(source, format), 65, format)
      assert.ok(values.every((v, i) => Math.abs(v - source[i]) <= 1 / (2 ** bits - 1)))
      assert.throws(() => readRaw(new ArrayBuffer(13), 65, format), /quadrado/)
    }
const b = await browser()
const pg = await b.newPage({ viewport: { width: 1366, height: 840 }, acceptDownloads: true })
try {
  const check = watch(pg)
  pg.setDefaultTimeout(8000)
  await pg.context().setOffline(true)
  const d = pg.getByRole('dialog', { name: 'Editar terreno' })
  const button = (name, scope = pg) => scope.getByRole('button', { name, exact: true })
  const click = (name, scope = pg) => button(name, scope).click()
  const terrain = (name) => click(name, d)
  const menu = (name) => pg.getByRole('menuitem', { name, exact: true })
  const field = (name) => d.getByLabel(name, { exact: true })
  const set = async (name, value) => {
    await field(name).fill(String(value))
    await field(name).blur()
  }
  const raw = async () => {
    const down = pg.waitForEvent('download')
    await terrain('Exportar RAW')
    return readFileSync(await (await down).path())
  }
  await pg.goto(file(process.argv[2] ?? 'dist/index.html'))
  await click('Novo projeto')
  await pg.locator('.creator nav button').filter({ hasText: 'Cena 3D' }).click()
  await click('Criar projeto')
  await click('Objeto')
  await menu('Formas 3D').hover()
  await menu('Terreno').click()
  const open = () => click('Editar terreno')
  await open()
  const preset = field('Relevo')
  const resolution = field('Resolução do terreno')
  await preset.selectOption('mountains')
  await set('Largura X', 14)
  await set('Fundo Z', 11)
  await set('Altura Y', 4)
  await set('Semente do terreno', 314)
  await pg.screenshot({ path: 'build/terrain-web/terreno.png', animations: 'disabled' })
  await terrain('Cancelar')
  await open()
  assert.notEqual(await field('Semente do terreno').inputValue(), '314')
  await resolution.selectOption('33')
  await preset.selectOption('flat')
  await d.getByText('Mapa de alturas RAW', { exact: true }).click()
  const zero = await raw()
  assert.equal(zero.length, 33 * 33 * 2)
  assert.ok(zero.every((v) => v === 0))
  await terrain('Elevar')
  const canvas = d.locator('canvas')
  await canvas.click()
  const raised = await raw()
  assert.ok(raised.some((v) => v > 0))
  await terrain('Desfazer no terreno')
  assert.deepEqual(await raw(), zero)
  await terrain('Refazer no terreno')
  assert.deepEqual(await raw(), raised)
  const importRaw = (buffer) =>
    d
      .locator('input[type=file]')
      .setInputFiles({ name: 'teste.raw', mimeType: 'application/octet-stream', buffer })
  await importRaw(Buffer.alloc(5))
  await d.getByText(/Escolha um RAW quadrado/).waitFor()
  assert.deepEqual(await raw(), raised)
  await importRaw(zero)
  await d.getByText(/^RAW ·/).waitFor()
  assert.deepEqual(await raw(), zero)
  await terrain('Pintar')
  await terrain('Camada 3')
  await canvas.click()
  await terrain('Recortar')
  await canvas.click()
  await resolution.selectOption('129')
  await preset.selectOption('island')
  await set('Semente do terreno', -745)
  await set('Largura X', 16)
  await field('Colisão do terreno').check()
  const saved = await raw()
  assert.equal(saved.length, 129 * 129 * 2)
  assert.ok(saved.some((v) => v > 0))
  await terrain('Aplicar')
  await pg.keyboard.press('Control+z')
  await open()
  assert.notEqual(await field('Semente do terreno').inputValue(), '-745')
  await terrain('Cancelar')
  await pg.keyboard.press('Control+y')
  await open()
  assert.equal(await field('Semente do terreno').inputValue(), '-745')
  assert.equal(await field('Largura X').inputValue(), '16')
  assert.equal(await preset.inputValue(), 'island')
  assert.ok(await field('Colisão do terreno').isChecked())
  await d.getByText('Mapa de alturas RAW', { exact: true }).click()
  assert.deepEqual(await raw(), saved)
  await terrain('Cancelar')
  check()
  console.log('Terreno Web: gerador, bordas, RAW, pincéis, prévia, colisão, aplicar, cancelar e histórico OK')
} catch (error) {
  await pg.screenshot({ path: 'build/terrain-web/erro.png' }).catch(() => {})
  throw error
} finally {
  await b.close()
}
