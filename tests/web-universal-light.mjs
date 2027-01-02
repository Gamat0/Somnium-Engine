// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { build } from 'esbuild'
import { browser, watch } from './browser.mjs'

const bundle = await build({
  stdin: {
    contents: 'export { Stage } from "./engine/stage"; export { entity, part, project } from "./engine/model"',
    resolveDir: process.cwd(),
  },
  loader: { '.hlsl': 'text' },
  globalName: 'LightTest',
  bundle: true,
  write: false,
})
const app = await browser()
try {
  const page = await app.newPage()
  const check = watch(page)
  await page.route('https://somnium.test/', (r) =>
    r.fulfill({ body: '<!doctype html>', contentType: 'text/html' }),
  )
  await page.goto('https://somnium.test/')
  await page.context().setOffline(true)
  await page.addScriptTag({ content: bundle.outputFiles[0].text })
  const { rows, grades } = await page.evaluate(() => {
    const { Stage, entity, part, project } = LightTest
    const p = project('Iluminação direta', '3D')
    p.width = p.height = 65
    const s = p.scenes[0]
    const eye = entity('Câmera', {
      position: [0, 0, 8],
      camera: part('camera', { projection: 'orthographic', size: 1 }),
    })
    const target = entity('Amostra', {
      mesh: part('mesh', { shape: 'plane', cast: false, color: '#ffffff', roughness: 1, metalness: 0 }),
      scale: [2, 2, 1],
    })
    const lamp = entity('Luz', {
      position: [0, 0, 1],
      light: part('light', {
        type: 'sun', aimFromRotation: true, range: 32, color: '#ffffff', spotAngle: 60, shadows: false,
      }),
    })
    Object.assign(s, {
      background: '#000000', sky: undefined, power: 0, fog: 0, volumes: [],
      camera: eye.id, entities: [eye, target, lamp],
    })
    const canvas = document.createElement('canvas')
    const stage = new Stage(canvas, (error) => { throw Error(error) })
    stage.resize(65, 65)
    const gl = stage.renderer.getContext()
    const pixel = new Uint8Array(4)
    const results = []
    try {
      for (const type of ['sun', 'point', 'spot']) {
        lamp.light.type = type
        for (const [roughness, metalness, power, angle] of [
          [1, 0, 0.5, 0],
          [1, 1, 1.5, 0],
          [0.5, 0.3, 0.2, 0],
          [0, 1, 0.00008, 0],
          [0.08, 1, 0.00008, 0],
          [0.125, 1, 0.00008, 0],
          [0.65, 0.5, 0.6, 35],
          [0.4, 0, 0.7, 70],
        ]) {
          Object.assign(target.mesh, { roughness, metalness })
          target.rotation = [0, angle, 0]
          lamp.light.power = power
          const values = []
          for (const profile of [undefined, 'urp', 'hdrp', 'urp', undefined]) {
            eye.camera.pipelineData = profile
            stage.sync(s, p)
            stage.draw(0)
            gl.readPixels(canvas.width >> 1, canvas.height >> 1, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, pixel)
            if (gl.getError() !== gl.NO_ERROR) throw Error('Leitura inválida')
            values.push(pixel[1])
          }
          results.push({ type, roughness, metalness, power, angle, values })
        }
      }
      target.rotation = [0, 0, 0]
      target.mesh.unlit = true
      target.mesh.color = '#ffffff'
      const grades = []
      for (const [pipelineData, colorGradingMode, colorGradingLutSize] of [
        ['urp', 'ldr', 32],
        ['urp', 'hdr', 32],
        ['urp', 'ldr', 16],
        ['urp', undefined, undefined],
        ['hdrp', 'ldr', 32],
        [undefined, 'ldr', 32],
        ['urp', 'ldr', 32],
      ]) {
        Object.assign(eye.camera, { pipelineData, colorGradingMode, colorGradingLutSize, postProcessing: true })
        const band = []
        for (const exposure of [-4, -2, -1, -0.5, 0, 0.5, 1]) {
          s.volumes = [{ enabled: true, weight: 1, overrides: ['exposure'], exposure }]
          stage.sync(s, p)
          stage.draw(0)
          gl.readPixels(canvas.width >> 1, canvas.height >> 1, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, pixel)
          if (gl.getError() !== gl.NO_ERROR) throw Error('Leitura inválida de exposição')
          band.push(pixel[1])
        }
        grades.push(band)
      }
      return { rows: results, grades }
    } finally {
      stage.dispose()
    }
  })
  check()
  assert.equal(rows.length, 24)
  assert.equal(grades.length, 7)
  assert.deepEqual(grades[0], grades[6])
  for (let i = 2; i <= 5; ++i) assert.deepEqual(grades[i], grades[1])
  assert.deepEqual(grades[0].slice(4), [254, 254, 254])
  assert.deepEqual(grades[1].slice(4), [255, 255, 255])
  for (const band of grades)
    for (const [i, v] of [71, 137, 188, 219].entries())
      assert.ok(Math.abs(v - band[i]) <= 2, JSON.stringify(band))
  for (const row of rows) {
    const { roughness, metalness, power, angle, values } = row
    const [initial, universal, hd, repeat, reset] = values
    const cos = Math.cos((angle * Math.PI) / 180)
    const a = Math.max(roughness ** 2, 1 / 128)
    const d = 1.00001 + cos ** 2 * (a * a - 1)
    const specular = (0.04 + 0.96 * metalness) * (a / d) ** 2 / (2 + 4 * a)
    const energy = power * cos * (0.96 * (1 - metalness) + specular)
    const expected = Math.round(255 * (energy < 0.0031308 ? 12.92 * energy : 1.055 * energy ** (1 / 2.4) - 0.055))
    const msg = JSON.stringify({ ...row, expected })
    assert.equal(initial, reset, msg)
    assert.equal(universal, repeat, msg)
    assert.ok(Math.abs(universal - expected) <= 2, msg)
    if (roughness === 1 && !metalness) assert.ok(Math.max(initial, hd) < 130 && initial > 95, msg)
  }
  console.log('Iluminação direta e troca de perfil em ' + rows.length + ' casos.')
} finally {
  await app.close()
}
