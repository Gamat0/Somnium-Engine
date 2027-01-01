// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { build } from 'esbuild'
import { browser, watch } from './browser.mjs'
const bundle = await build({
  stdin: {
    contents: [
      'export * as T from "three"',
      'export {Stage} from "./engine/stage"',
      'export {lodSchema,defaults,entity} from "./engine/model"',
      'export {selectLod} from "./engine/lod"',
    ].join('\n'),
    resolveDir: process.cwd(),
  },
  loader: { '.hlsl': 'text' },
  globalName: 'Levels',
  bundle: true,
  write: false,
})
const b = await browser()
try {
  const page = await b.newPage()
  const check = watch(page)
  await page.route('https://somnium.test/', (r) =>
    r.fulfill({ body: '<!doctype html><title>Somnium LOD</title>', contentType: 'text/html' }),
  )
  await page.goto('https://somnium.test/')
  await page.context().setOffline(true)
  await page.addScriptTag({ content: bundle.outputFiles[0].text })
  const data = await page.evaluate(() => {
    const { T, Stage, lodSchema, defaults, entity, selectLod } = Levels
    const spec = { size: 4, heights: [0.34, 0.12, 0.025] }
    const invalid = [[], [0.2, 0.35], [0.2, 0.2], [1.1, 0], [1, 0.9, 0.8, 0.7, 0.6, 0.5, 0.4], [-0.3]]
    const schemas = invalid.map((heights) => lodSchema.safeParse({ ...spec, heights }).success)
    const boundaries = [0.34, 0.339, 0.12, 0.025, 0.01].map((height) =>
      selectLod(spec, 1, height / 2, 1, true),
    )
    const stage = new Stage(document.createElement('canvas'), (message) => {
      throw Error(message)
    })
    const n = 256
    stage.resize(n, n)
    const gl = stage.renderer.getContext()
    const group = entity('Pinheiro', { id: 'root', lodGroup: lodSchema.parse(spec), renderLayer: 3 })
    const levels = [0, 1, 2].map((i) => entity('galho' + i, { id: 'l' + i, parent: 'root', lodIndex: i }))
    const parts = ['#ff0000', '#00ff00', '#0000ff'].map((color, i) =>
      entity('folha' + i, {
        id: 'p' + i,
        parent: levels[i].id,
        scale: [3, 3, 3],
        renderLayer: 2,
        mesh: { ...defaults().mesh, color, unlit: true },
      }),
    )
    const project = { shadows: false, width: n, height: n, assets: [] }
    const scene = {
      ambient: '#ffffff',
      background: '#000000',
      power: 1,
      fog: 0,
      entities: [...parts, ...levels, group],
    }
    stage.sync(scene, project)
    const camera = new T.PerspectiveCamera(50, 1, 0.01, 5000)
    const ortho = new T.OrthographicCamera(-12.5, 12.5, 12.5, -12.5, 0.01, 5000)
    function draw(eye, distance, mask = 65535) {
      eye.position.set(0, 0, distance)
      eye.userData.renderMask = mask
      stage.draw(0, eye)
      const pixel = new Uint8Array(4)
      gl.readPixels(n / 2, n / 2, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, pixel)
      const selected = stage.pick(0, 0, eye)?.id ?? null
      return [
        selected,
        [...pixel.subarray(0, 3)],
        stage.renderer.info.render.calls,
        [...stage.items.values()].every(
          (item) => item.root.visible && item.root.children.every((child) => child.visible),
        ),
      ]
    }
    const results = [6, 20, 66, 255].map((distance) => draw(camera, distance))
    results.push(draw(ortho, 255), draw(ortho, 8), draw(camera, 6, 4), draw(camera, 6, 8))
    group.scale = [1, 3, 1]
    stage.sync(scene, project)
    results.push(draw(ortho, 255))
    group.scale = [1, 1, 1]
    delete levels[2].lodIndex
    stage.sync(scene, project)
    results.push(draw(camera, 255))
    stage.dispose()
    return { schemas, boundaries, results }
  })
  assert.deepEqual(data.schemas, Array(6).fill(false))
  assert.deepEqual(data.boundaries, [0, 1, 1, 2, -1])
  const expected = [0, 1, 2, -1, 1, 1, 0, -1, 0, 2]
  for (const [i, [hit, pixel, draws, restored]] of data.results.entries()) {
    const level = expected[i]
    assert.equal(hit, level === -1 ? null : 'p' + level, 'seleção ' + i)
    assert.equal(draws, level === -1 ? 0 : 1)
    if (level === -1) assert.deepEqual(pixel, [0, 0, 0])
    else assert.ok(pixel[level] > 150 && pixel[(level + 1) % 3] < 10, JSON.stringify({ i, pixel }))
    assert.ok(restored)
  }
  check()
  console.log('LOD Web · 10 vistas, pixels, seleção, níveis aninhados, escala, máscaras e limites OK')
} finally {
  await b.close()
}
