// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { build } from 'esbuild'
import { browser, file, watch } from './browser.mjs'

const bundle = await build({
  stdin: {
    contents: [
      'export * as T from "three"',
      'export { Stage } from "./engine/stage"',
      'export { project, entity, part, validate } from "./engine/model"',
      'export { playerData } from "./engine/export"',
      'export { lightSetting } from "./engine/render-compat"',
    ].join('\n'),
    resolveDir: process.cwd(),
  },
  loader: { '.hlsl': 'text' },
  globalName: 'Sprites',
  bundle: true,
  write: false,
})
const b = await browser()
try {
  const page = await b.newPage({ viewport: { width: 1450, height: 900 } })
  const check = watch(page)
  await page.route('https://somnium.test/', (r) =>
    r.fulfill({ body: '<!doctype html>', contentType: 'text/html' }),
  )
  await page.goto('https://somnium.test/')
  await page.context().setOffline(true)
  await page.addScriptTag({ content: bundle.outputFiles[0].text })
  const r = await page.evaluate(() => {
    const { T, Stage, project, entity, part, validate, playerData, lightSetting } = Sprites
    const p = project('Luz de recorte', '2D')
    const scene = p.scenes[0]
    const s = entity('Lâmina', {
      mesh: part('mesh', { shape: 'sprite', color: '#ffffff', spriteLit: true, spriteLayer: -2147483648 }),
    })
    const parent = entity('Grupo')
    const lamp = entity('Recorte', {
      parent: parent.id,
      renderLayer: 2,
      light: part('light', {
        type: 'global2d',
        color: '#ff0000',
        power: 1,
        spriteLayers: [-2147483648, -2147483648],
      }),
    })
    const fill = entity('Preenchimento', {
      light: part('light', { type: 'global2d', color: '#0000ff', power: 0.25 }),
    })
    Object.assign(scene, { background: '#000000', fog: 0, sky: undefined })
    scene.entities = [...scene.entities.filter((e) => e.camera), s, lamp, parent, fill]
    const saved = playerData(p).project.scenes[0].entities
    const stage = new Stage(document.createElement('canvas'), (msg) => {
      throw Error(msg)
    })
    stage.resize(128, 128)
    const gl = stage.renderer.getContext()
    const eye = new T.OrthographicCamera(-1, 1, 1, -1, 0.01, 100)
    eye.position.z = 5
    eye.userData.renderMask = 1
    function sample(sync = true) {
      if (sync) stage.sync(scene, p)
      stage.draw(0, eye)
      const pixel = new Uint8Array(4)
      gl.readPixels(64, 64, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, pixel)
      const mat = stage.items.get(s.id).mesh.material
      return { rgb: mat.color.toArray(), opacity: mat.opacity, pixel: [...pixel] }
    }
    const both = sample(),
      repeat = sample(false)
    const noPoint = !stage.items.get(lamp.id).light && !stage.items.get(fill.id).light
    parent.active = false
    const disabledParent = sample()
    parent.active = true
    lamp.light.enabled = false
    const disabledLamp = sample()
    lamp.light.enabled = true
    lamp.light.spriteLayers = []
    const empty = sample()
    lamp.light.spriteLayers = [2147483647]
    const unmatched = sample()
    s.mesh.spriteLayer = 2147483647
    const maxId = sample()
    stage.items.get(parent.id).root.visible = false
    const hiddenParent = sample(false)
    fill.light.power = 0
    lamp.light.power = 0
    const dark = sample()
    stage.sceneLighting = false
    const editor = sample(false)
    stage.sceneLighting = true
    delete s.mesh.spriteLit
    const legacy = sample()
    s.mesh.spriteLit = true
    s.mesh.opacity = 0.42
    lamp.light.color = '#808080'
    lamp.light.power = 2
    const hdr = sample()
    const type = lightSetting(lamp, 'type', 0, false)
    lightSetting(lamp, 'type', 2, true)
    sample()
    const point = !!stage.items.get(lamp.id).light?.isPointLight
    lightSetting(lamp, 'type', 4, true)
    const restored = sample()
    const invalid = []
    for (const layers of [[2147483648], [-2147483649], [1.25], Array(257).fill(0)]) {
      lamp.light.spriteLayers = layers
      try {
        validate(p)
        invalid.push(false)
      } catch {
        invalid.push(true)
      }
    }
    stage.dispose()
    return {
      both,
      repeat,
      noPoint,
      disabledParent,
      disabledLamp,
      empty,
      unmatched,
      maxId,
      hiddenParent,
      dark,
      editor,
      legacy,
      hdr,
      type,
      point,
      restored,
      invalid,
      savedLight: saved.find((o) => o.id === lamp.id).light,
      savedMesh: saved.find((o) => o.id === s.id).mesh,
    }
  })
  assert.equal(r.noPoint, true)
  assert.equal(r.type, '4')
  assert.equal(r.point, true)
  assert.deepEqual(r.both.rgb, [1, 0, 0.25])
  assert.deepEqual(r.repeat, r.both)
  assert.deepEqual(r.maxId, r.both)
  assert.ok(r.both.pixel[0] > 200 && r.both.pixel[1] < 2 && r.both.pixel[2] > 85 && r.both.pixel[2] < 180)
  for (const key of ['disabledParent', 'disabledLamp', 'empty', 'unmatched', 'hiddenParent']) {
    assert.deepEqual(r[key].rgb, [0, 0, 0.25], key)
    assert.equal(r[key].pixel[0], 0)
  }
  assert.deepEqual(r.dark.pixel.slice(0, 3), [0, 0, 0])
  assert.deepEqual(r.editor.rgb, [1, 1, 1])
  assert.deepEqual(r.legacy, r.editor)
  assert.ok(Math.abs(r.hdr.rgb[0] - 0.431721) < 0.00001)
  assert.equal(r.hdr.opacity, 0.42)
  assert.deepEqual(r.restored, r.hdr)
  assert.deepEqual(r.invalid, [true, true, true, true])
  assert.equal(r.savedLight.type, 'global2d')
  assert.equal(r.savedLight.spriteLayers[0], -2147483648)
  assert.equal(r.savedMesh.spriteLayer, -2147483648)
  assert.equal(r.savedMesh.spriteLit, true)
  console.log('WebGL · pixels de sprite', r.both.pixel, r.disabledParent.pixel, r.dark.pixel, r.legacy.pixel)
  check()

  await page.goto(file(process.argv[2] ?? 'dist/index.html'))
  const button = (name, root = page) => root.getByRole('button', { name, exact: true })
  const menu = (name) => page.getByRole('menuitem', { name, exact: true })
  await button('Novo projeto').click()
  await page.locator('.creator nav button').filter({ hasText: 'Cena 2D' }).click()
  await button('Criar projeto').click()
  async function add(name) {
    await button('Objeto').click()
    await menu('Arte 2D').hover()
    await menu(name).click()
  }
  await add('Sprite')
  const field = (name) => page.getByLabel(name, { exact: true })
  const width = field('Largura do sprite')
  const height = field('Altura do sprite')
  await width.fill('2.125')
  await height.fill('0.375')
  await height.blur()
  await field('Inverter X').check()
  await field('Inverter Y').check()
  await field('Inverter Y').blur()
  await page.keyboard.press('Control+z')
  assert.ok(await field('Inverter X').isChecked())
  assert.equal(await field('Inverter Y').isChecked(), false)
  await page.keyboard.press('Control+y')
  assert.ok(await field('Inverter Y').isChecked())
  await page.getByLabel('Receber luz 2D').check()
  const layer = page.getByLabel('ID de ordenação', { exact: true })
  await layer.fill('-1337001')
  await layer.blur()
  await add('Luz global 2D')
  const all = page.getByLabel('Todas as camadas', { exact: true })
  await all.uncheck()
  const ids = page.getByLabel('IDs de ordenação', { exact: true })
  await ids.fill('-1337001, 0, 0')
  await ids.press('Enter')
  assert.equal(await ids.inputValue(), '-1337001, 0')
  await ids.fill('2147483648')
  await ids.blur()
  assert.equal(await ids.getAttribute('aria-invalid'), 'true')
  await ids.press('Escape')
  assert.equal(await ids.inputValue(), '-1337001, 0')
  await all.check()
  assert.equal(await ids.count(), 0)
  await all.blur()
  await page.keyboard.press('Control+z')
  assert.equal(await ids.inputValue(), '-1337001, 0')
  await button('Sprite', page.locator('.tree')).click()
  assert.equal(await layer.inputValue(), '-1337001')
  assert.equal(await width.inputValue(), '2.125')
  assert.equal(await height.inputValue(), '0.375')
  if (process.argv[3]) await page.screenshot({ path: process.argv[3] + '/Sprite.png' })
  await button('Exportar').click()
  await page.getByText('Projeto editável', { exact: true }).click()
  const download = page.waitForEvent('download')
  await button('Exportar projeto').click()
  const project = JSON.parse(readFileSync(await (await download).path(), 'utf8'))
  const objects = project.scenes[0].entities
  const sprite = objects.find((e) => e.mesh?.spriteLit)
  assert.deepEqual(sprite.mesh.spriteSize, [2.125, 0.375])
  assert.equal(sprite.mesh.spriteFlip, 3)
  assert.deepEqual(sprite.scale, [1, 1, 1])
  assert.equal(sprite.mesh.spriteLayer, -1337001)
  assert.deepEqual(objects.find((e) => e.light?.type === 'global2d').light.spriteLayers, [-1337001, 0])
  check()
  console.log('Web · luz 2D, camadas, tamanho, inversões, limites, histórico e exportação OK')
} finally {
  await b.close()
}
