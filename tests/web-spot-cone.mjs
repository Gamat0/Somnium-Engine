// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { build } from 'esbuild'
import { browser, watch } from './browser.mjs'

const bundle = await build({
  stdin: {
    contents: [
      'export * as T from "three"',
      'export { Stage } from "./engine/stage"',
      'export { entity, part, project, validate } from "./engine/model"',
    ].join('\n'),
    resolveDir: process.cwd(),
  },
  loader: { '.hlsl': 'text' },
  globalName: 'SpotTest',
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
  const result = await page.evaluate(() => {
    const { T, Stage, entity, part, project, validate } = SpotTest
    const p = project('Cones', '3D')
    p.shadows = true
    const s = p.scenes[0]
    const mesh = part('mesh', { shape: 'plane', cast: false, color: '#ffffff', roughness: 1, metalness: 0 })
    const lamp = entity('Projetor', {
      position: [0, 0, 2],
      light: part('light', {
        type: 'spot',
        color: '#ffffff',
        power: 8,
        range: 20,
        spotAngle: 60,
        penumbra: 2 / 3,
        shadows: false,
      }),
    })
    Object.assign(s, {
      background: '#000000',
      sky: undefined,
      power: 0,
      fog: 0,
      volumes: [],
      camera: '',
      entities: [entity('Parede', { mesh, scale: [2, 2, 1] }), lamp],
    })
    const canvas = document.createElement('canvas')
    const stage = new Stage(canvas, (error) => {
      throw Error(error)
    })
    stage.resize(65, 65)
    const gl = stage.renderer.getContext()
    const debug = gl.getExtension('WEBGL_debug_renderer_info')
    const adapter = gl.getParameter(debug ? debug.UNMASKED_RENDERER_WEBGL : gl.RENDERER)
    const camera = new T.OrthographicCamera(-0.5, 0.5, 0.5, -0.5, 0.01, 32)
    camera.position.z = 8
    const linear = (x) => (x <= 0.04045 ? x / 12.92 : ((x + 0.055) / 1.055) ** 2.4)
    const pixel = new Uint8Array(4)
    function sample(degrees) {
      lamp.rotation = [0, degrees, 0]
      stage.sync(s, p)
      stage.draw(0, camera)
      gl.readPixels(canvas.width >> 1, canvas.height >> 1, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, pixel)
      if (gl.getError() !== gl.NO_ERROR) throw Error('Erro ao ler o centro do cone')
      return [linear(pixel[0] / 255), linear(pixel[1] / 255)]
    }
    const peak = sample(0)[1]
    const rows = []
    for (const [quadratic, inner] of [
      [false, 20],
      [true, 20],
      [true, 0],
    ]) {
      if (quadratic) lamp.light.quadraticSpot = true
      lamp.light.penumbra = 1 - inner / 60
      const saved = validate(JSON.parse(JSON.stringify(p))).scenes[0].entities[1].light
      if (saved.quadraticSpot !== lamp.light.quadraticSpot) throw Error('Curva alterada ao reabrir')
      for (const angle of [0, 5, 10, 12.5, 15, 17.5, 20, 22.5, 25, 27.5, 29, 30, 32, 45])
        rows.push({ quadratic, inner, angle, ratio: sample(angle)[1] / peak })
    }
    lamp.light.penumbra = 0
    const hard = [sample(29)[1], sample(31)[1]]
    lamp.light.penumbra = 2 / 3
    lamp.position[2] = 4
    const far = [sample(0)[1]]
    lamp.light.quadraticSpot = false
    far.push(sample(0)[1])
    // Duas fontes sobrepostas. Alterne a ordem interna dos mapas de sombra.
    lamp.position[2] = 2
    lamp.light.color = '#ff0000'
    const second = entity('Outro', {
      position: [0, 0, 2],
      rotation: [0, 20, 0],
      light: { ...lamp.light, color: '#00ff00', quadraticSpot: true },
    })
    s.entities.push(second)
    const mixed = []
    for (const first of [true, false]) {
      lamp.light.shadows = first
      second.light.shadows = !first
      mixed.push(sample(20).map((x) => x / peak))
    }

    // Cada perfil tem sua referência de potência. Multiplicar a fonte por d²
    // isola o alcance e o raio próximo até em um alvo sRGB de oito bits.
    s.entities.pop()
    const eye = entity('Câmera', {
      position: [0, 0, 8],
      camera: part('camera', { projection: 'orthographic', size: 3 }),
    })
    s.camera = eye.id
    s.entities.push(eye)
    p.width = p.height = 256
    lamp.rotation = [0, 0, 0]
    Object.assign(lamp.light, { color: '#ffffff', shadows: false, penumbra: 0 })
    function green(x = 32, y = 32) {
      gl.readPixels(x, y, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, pixel)
      if (gl.getError() !== gl.NO_ERROR) throw Error('Leitura da superfície')
      return linear(pixel[1] / 255)
    }
    function frame() {
      stage.sync(s, p)
      stage.draw(0)
      return green()
    }
    function radial(d, range) {
      lamp.position[2] = d
      lamp.light.range = range
      lamp.light.power = d === 0 ? 1 : 0.6 * d * d
      return frame()
    }
    for (const type of ['point', 'spot']) {
      lamp.light.type = type
      for (const profile of ['urp', 'hdrp', undefined]) {
        eye.camera.pipelineData = profile
        const radius = profile === 'hdrp' ? 0.025 : 0
        const reference = radial(0.5, 0) * (1 + 4 * radius ** 2)
        if (!(reference > 0.05 && reference < 0.9)) throw Error('Fonte sem faixa útil')
        for (const d of [0, 0.002, 0.01, 0.02, 0.05, 0.1, 0.5, 0.9, 1, 1.2]) {
          const fade = Math.max(0, 1 - d ** 4)
          const expected = (d ** 2 / Math.max(profile ? 0.0001 : 0.01, d ** 2 + radius ** 2)) * fade ** 2
          const ratio = radial(d, 1) / reference
          if (Math.abs(expected - ratio) > 0.022) throw Error(JSON.stringify({ type, profile, d, expected, ratio }))
        }
      }
    }
    // O raio é uma propriedade da fonte. A câmera escolhe se ela afeta a iluminação.
    const radiusRatios = []
    for (const type of ['point', 'spot']) {
      lamp.light.type = type
      eye.camera.pipelineData = 'hdrp'
      const defaultLevel = radial(0.03, 0)
      const reference = radial(0.5, 0) * (1 + 4 * 0.025 ** 2)
      for (const radius of [0, 0.00075, 0.012, 0.025, 0.037, 0.125]) {
        lamp.light.sourceRadius = radius
        for (const d of [0.002, 0.01, 0.03, 0.5]) {
          const value = radial(d, 0)
          const expected = d ** 2 / Math.max(0.0001, d ** 2 + radius ** 2)
          if (Math.abs(value / reference - expected) >= 0.022)
            throw Error(JSON.stringify({ type, radius, d, value, reference, expected }))
          if (radius === 0.025 && d === 0.03 && value !== defaultLevel) throw Error('Raio padrão HDRP')
        }
        if (radial(0.1, 0.1) !== 0) throw Error('Raio alterou o alcance')
      }
      for (const reachMM of [750, 1750, 5250]) {
        for (const pct of [4, 30, 65, 89]) {
          const d = (reachMM * pct) / 100000
          lamp.position[2] = d
          lamp.light.range = reachMM / 1000
          lamp.light.power = (0.6 * d ** 2) / (1 - (pct / 100) ** 4) ** 2
          lamp.light.sourceRadius = 0.012
          const scale = frame()
          for (const radiusMM of [37, 125]) {
            const radius = radiusMM / 1000
            lamp.light.sourceRadius = radius
            const ratio = frame() / scale
            const expected = (d ** 2 + 0.012 ** 2) / (d ** 2 + radius ** 2)
            if (!(Math.abs(ratio - expected) < 0.022))
              throw Error(JSON.stringify({ type, reachMM, pct, radiusMM, ratio, expected }))
            radiusRatios.push({ type, reachMM, pct, radiusMM, ratio })
          }
        }
      }
      lamp.light.sourceRadius = 0.012
      const red = radial(0.03, 0)
      lamp.light.sourceRadius = 0.125
      const greenLevel = frame()
      const pair = entity('Raio verde', {
        position: [0, 0, 0.03],
        light: { ...lamp.light, color: '#00ff00' },
      })
      lamp.light.sourceRadius = 0.012
      lamp.light.color = '#ff0000'
      s.entities.push(pair)
      for (const first of [true, false]) {
        lamp.light.shadows = first
        lamp.light.hardShadows = first
        pair.light.shadows = !first
        frame()
        if (linear(pixel[0] / 255) !== red || linear(pixel[1] / 255) !== greenLevel)
          throw Error('Raios de fontes trocados pela ordem das sombras')
      }
      s.entities.pop()
      Object.assign(lamp.light, { color: '#ffffff', shadows: false, hardShadows: false })
      if (type === 'spot') {
        lamp.light.penumbra = 2 / 3
        lamp.light.quadraticSpot = true
        const center = radial(0.07, 0)
        lamp.rotation = [0, 20, 0]
        const cos = (a) => Math.cos((a * Math.PI) / 180)
        const t = (cos(20) - cos(30)) / (cos(10) - cos(30))
        if (Math.abs(frame() / center - t * t) >= 0.022) throw Error('Curva quadrática com raio HDRP')
        lamp.rotation = [0, 0, 0]
        Object.assign(lamp.light, { penumbra: 0, quadraticSpot: false })
      }
      delete lamp.light.sourceRadius
      if (radial(0.03, 0) !== defaultLevel) throw Error('Restaurar raio HDRP')
      for (const profile of ['urp', undefined]) {
        eye.camera.pipelineData = profile
        const original = radial(0.03, 0)
        lamp.light.sourceRadius = 0.125
        if (radial(0.03, 0) !== original) throw Error('Raio fora do perfil HDRP')
        delete lamp.light.sourceRadius
      }
    }
    if (stage.renderer.extensions.has('EXT_color_buffer_float')) {
      eye.camera.pipelineData = 'urp'
      eye.camera.postProcessing = true
      s.volumes = [{ enabled: true, weight: 1, overrides: ['filmic'], filmic: 1 }]
      lamp.light.power = 1000
      lamp.position[2] = 0.01
      if (frame() < 0.99) throw Error('Pico especular perdeu energia ao gravar em FP16')
      s.volumes = []
      delete eye.camera.pipelineData
    }
    s.entities.splice(1, 1)
    s.entities[0].scale = [10, 10, 1]
    Object.assign(mesh, { unlit: true, alphaMode: 'opaque', alphaCut: 0.5, opacity: 0.5 })
    if (frame() !== 1) throw Error('Recorte opaco na igualdade')
    mesh.opacity = 0.49
    if (frame() !== 0) throw Error('Recorte abaixo do limiar')
    mesh.opacity = 0.5
    mesh.alphaMode = 'blend'
    if (stage.renderer.extensions.has('EXT_color_buffer_float') && Math.abs(frame() - 0.5) > 0.01)
      throw Error('Mistura fracionária fora do espaço linear')
    Object.assign(mesh, { alphaMode: 'opaque', opacity: 1 })
    Object.assign(s, { fog: 0.22, fogStart: 1, fogEnd: 7 })
    eye.position[2] = 4
    for (const projection of ['orthographic', 'perspective']) {
      eye.camera.projection = projection
      for (const mode of ['linear', 'exp', 'exp2']) {
        s.fogMode = mode
        for (const near of [0.25, 1.5]) {
          eye.camera.nearClip = near
          const z = 4 - near
          const expected = mode === 'linear' ? (7 - z) / 6
            : mode === 'exp' ? Math.exp(-0.22 * z * Math.sqrt(Math.LN2)) : Math.exp(-((0.22 * z) ** 2))
          const center = frame()
          if (Math.abs(center - expected) > 0.01 || green(6, 9) !== center)
            throw Error(JSON.stringify({ projection, mode, near, center, expected }))
        }
      }
    }
    stage.dispose()
    return { adapter, peak, rows, hard, far, mixed, radiusRatios }
  })
  check()
  const { peak, rows, hard, far, mixed } = result
  assert.ok(peak > 0.25 && peak < 0.95)
  const cos = (a) => Math.cos((a * Math.PI) / 180)
  for (const { quadratic, inner, angle, ratio } of rows) {
    const t = Math.max(0, Math.min(1, (cos(angle) - cos(30)) / (cos(inner / 2) - cos(30))))
    const target = t * t * (quadratic ? 1 : 3 - 2 * t)
    assert.ok(Math.abs(ratio - target) < 0.016, JSON.stringify({ quadratic, inner, angle, ratio, target }))
  }
  assert.deepEqual(hard, [peak, 0])
  assert.ok(far[0] === far[1] && far[0] > peak * 0.2 && far[0] < peak * 0.3)
  const reference = rows.filter((r) => r.angle === 20 && r.inner === 20).map((r) => r.ratio)
  for (const pair of mixed) assert.deepEqual(pair, reference)
  console.log(JSON.stringify(result))
} finally {
  await app.close()
}
