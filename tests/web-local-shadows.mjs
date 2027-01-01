// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { mkdirSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'
import { build } from 'esbuild'
import { browser, watch } from './browser.mjs'

const report = process.argv[2]
const bundle = await build({
  stdin: {
    contents: [
      'export * as T from "three"',
      'export { Stage } from "./engine/stage"',
      'export { entity, part, project } from "./engine/model"',
    ].join('\n'),
    resolveDir: process.cwd(),
  },
  loader: { '.hlsl': 'text' },
  globalName: 'LocalShadowTest',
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
  const { results, pictures } = await page.evaluate(async (capture) => {
    const { T, Stage, project, part, entity } = LocalShadowTest
    const p = project('Sombras locais', '3D')
    const scene = p.scenes[0]
    Object.assign(scene, {
      sky: undefined,
      background: '#000000',
      camera: '',
      fog: 0,
      power: 0,
      volumes: [],
    })
    const canvas = document.createElement('canvas')
    const stage = new Stage(canvas, (error) => {
      throw Error(error)
    })
    stage.resize(321, 201)
    const gl = stage.renderer.getContext()
    const debug = gl.getExtension('WEBGL_debug_renderer_info')
    const eye = new T.OrthographicCamera(-3.2, 3.2, 2, -2, 0.001, 200)
    eye.position.z = 8
    const mesh = (shape, props) =>
      part('mesh', {
        shape,
        color: '#ffffff',
        roughness: 1,
        metalness: 0,
        emission: '#000000',
        ...props,
      })
    const wall = entity('Receptor', { mesh: mesh('plane', { cast: false }), scale: [6.4, 4, 1] })
    const box = entity('Bloqueio', {
      mesh: mesh('box'),
      position: [-1, 0, 1.25],
      scale: [0.44, 0.95, 0.24],
      renderLayer: 1,
    })
    const parent = entity('Suporte')
    const lamp = entity('Fonte', {
      renderLayer: 2,
      position: [-2, 0, 2.5],
      parent: parent.id,
      light: part('light', {
        type: 'spot',
        color: '#ffffff',
        power: 20,
        range: 8,
        spotAngle: 128,
        shadows: true,
      }),
    })
    const base = [wall, box, parent, lamp]
    scene.entities = base
    const pixel = (x = 0, y = 0) => {
      const out = new Uint8Array(4)
      gl.readPixels(
        Math.floor(canvas.width * (0.5 + x / 6.4)),
        Math.floor(canvas.height * (0.5 + y / 4)),
        1,
        1,
        gl.RGBA,
        gl.UNSIGNED_BYTE,
        out,
      )
      return [...out].slice(0, 3)
    }
    const results = {
      adapter: debug ? gl.getParameter(debug.UNMASKED_RENDERER_WEBGL) : gl.getParameter(gl.RENDERER),
      software: stage.software,
    }
    const pictures = {}
    function draw(label, shot = false, stack = false) {
      stage.sync(scene, p)
      stage.draw(0, stack ? stage.camera : eye)
      if (capture && shot) pictures[label] = canvas.toDataURL()
      const lights = scene.entities.flatMap((e) => {
        const l = stage.items.get(e.id)?.light
        if (!l?.castShadow || !l.shadow?.map) return []
        return [
          {
            name: e.name,
            width: l.shadow.map.width,
            height: l.shadow.map.height,
            id: l.shadow.map.texture.id,
            near: l.shadow.camera.near,
            far: l.shadow.camera.far,
          },
        ]
      })
      results[label] = {
        center: pixel(),
        side: pixel(0, 1.4),
        box: pixel(-1, 0),
        lights,
        textures: stage.renderer.info.memory.textures,
      }
      if (gl.getError() !== gl.NO_ERROR) throw Error('WebGL · ' + label)
    }
    function edges(type, source) {
      for (const hard of [false, true]) {
        source.light.hardShadows = hard
        const label = type + (hard ? 'HardEdge' : 'SoftEdge')
        draw(label, true)
        const scan = new Uint8Array(44 * 4)
        gl.readPixels(Math.floor(canvas.width / 2), Math.floor(canvas.height / 2), 44, 1, gl.RGBA, gl.UNSIGNED_BYTE, scan)
        results[label].scan = [...scan].filter((_, i) => i % 4 === 0)
      }
      delete source.light.hardShadows
    }
    for (const type of ['spot', 'point']) {
      lamp.light.type = type
      lamp.light.shadows = false
      draw(type + 'Off', true)
      lamp.light.shadows = true
      draw(type + 'On', true)
      edges(type, lamp)
      lamp.light.shadowStrength = 0.5
      draw(type + 'Half', true)
      lamp.light.shadowStrength = 0
      draw(type + 'Zero')
      delete lamp.light.shadowStrength
      box.mesh.shadowMode = 'only'
      draw(type + 'Only', true)
      box.mesh.shadowMode = 'twoSided'
      draw(type + 'Both')
      delete box.mesh.shadowMode
      box.position[1] = 0.7
      draw(type + 'Moved', true)
      box.position[1] = 0
      box.mesh.cast = false
      draw(type + 'NoCast')
      box.mesh.cast = true
      wall.mesh.receive = false
      draw(type + 'NoReceive')
      wall.mesh.receive = true
      eye.userData.renderShadows = false
      draw(type + 'Camera')
      eye.userData.renderShadows = true
      p.shadows = false
      draw(type + 'Project')
      p.shadows = true
      eye.userData.renderMask = 5
      draw(type + 'MaskCast')
      eye.userData.renderMask = 3
      draw(type + 'MaskLight')
      eye.userData.renderMask = 65535
      lamp.light.enabled = false
      draw(type + 'Disabled')
      lamp.light.enabled = true
      parent.active = false
      draw(type + 'Hidden')
      parent.active = true
      // Mesmo triângulo fonte / bloqueio / receptor em décimos de unidade.
      wall.scale = [0.64, 0.4, 0.1]
      box.scale = [0.044, 0.095, 0.024]
      box.position = [-0.1, 0, 0.125]
      lamp.position = [-0.2, 0, 0.25]
      lamp.light.range = 0.8
      lamp.light.power = 0.2
      eye.zoom = 10
      eye.updateProjectionMatrix()
      draw(type + 'Small', true)
      lamp.light.shadows = false
      draw(type + 'SmallOff')
      wall.scale = [6.4, 4, 1]
      box.scale = [0.44, 0.95, 0.24]
      box.position = [-1, 0, 1.25]
      lamp.position = [-2, 0, 2.5]
      Object.assign(lamp.light, { range: 8, power: 20, shadows: true })
      eye.zoom = 1
      eye.updateProjectionMatrix()
      draw(type + 'Restored')
    }
    // A mesma projeção vista dos seis eixos atravessa todas as faces do atlas.
    wall.parent = box.parent = parent.id
    box.position[0] = -1.25
    lamp.position[0] = -2.5
    for (const [i, turn] of [
      [0, 0],
      [90, 0],
      [-90, 0],
      [0, 90],
      [0, -90],
      [0, 180],
    ].entries()) {
      parent.rotation = [...turn, 0]
      eye.rotation.set((turn[0] * Math.PI) / 180, (turn[1] * Math.PI) / 180, 0, 'YXZ')
      eye.position.set(0, 0, 8).applyQuaternion(eye.quaternion)
      draw('axis' + i)
      const seam = new Uint8Array(19 * 19 * 4)
      gl.readPixels(
        Math.floor(canvas.width / 2) - 9,
        Math.floor(canvas.height / 2) - 9,
        19,
        19,
        gl.RGBA,
        gl.UNSIGNED_BYTE,
        seam,
      )
      results['axis' + i].peak = Math.max(...seam.filter((_, j) => j % 4 === 0))
    }
    box.position[0] = -1
    lamp.position[0] = -2
    eye.rotation.set(0, 0, 0)
    eye.position.set(0, 0, 8)
    parent.rotation = [0, 0, 0]
    for (const type of ['spot', 'point']) {
      lamp.light.type = type
      lamp.light.range = 0
      draw(type + 'Infinite')
      for (const distance of [90, 95, 101]) {
        const scale = distance / Math.hypot(2, 2.5)
        parent.scale = [scale, scale, scale]
        lamp.light.power = 20 * scale * scale
        eye.position.z = 8 * scale
        eye.zoom = 1 / scale
        eye.far = 500
        eye.updateProjectionMatrix()
        draw(type + 'Falloff' + distance)
      }
      eye.position.z = 8
      eye.zoom = 1
      eye.far = 200
      eye.updateProjectionMatrix()
      lamp.light.power = 20
      parent.scale = [1, 1, 1]
      lamp.light.range = -1
      draw(type + 'Negative')
      lamp.light.range = 8
    }
    wall.parent = box.parent = ''
    scene.entities = [wall, parent, lamp]
    const pixels = () => {
      const colors = new Uint8Array(canvas.width * canvas.height * 4)
      gl.readPixels(0, 0, canvas.width, canvas.height, gl.RGBA, gl.UNSIGNED_BYTE, colors)
      return colors
    }
    for (const type of ['spot', 'point']) {
      lamp.light.type = type
      for (const angle of [0, 36]) {
        const label = type + 'Self' + angle
        wall.rotation[1] = angle
        wall.mesh.cast = false
        draw(label + 'Reference')
        const reference = pixels()
        wall.mesh.cast = true
        draw(label, true)
        const shaded = pixels()
        let worst = 0,
          count = 0
        for (let i = 0; i < reference.length; i += 4) {
          const diff = Math.abs(shaded[i] - reference[i])
          if (diff > 2) count++
          worst = Math.max(worst, diff)
        }
        results[label].errors = [worst, count]
      }
    }
    wall.mesh.cast = false
    wall.rotation[1] = 0

    // Recorte alfa no objeto que projeta, inclusive após carregar a textura.
    const stencil = document.createElement('canvas')
    stencil.width = stencil.height = 64
    const brush = stencil.getContext('2d')
    brush.fillRect(32, 24, 32, 40)
    brush.globalAlpha = 0.6
    brush.fillRect(32, 0, 32, 24)
    p.assets = [{ id: 'cutout', name: 'Recorte', kind: 'image', data: stencil.toDataURL() }]
    const cut = entity('Recorte', {
      mesh: mesh('plane', { asset: 'cutout', alphaMode: 'opaque', alphaCut: 0.5 }),
      position: [-1, 0, 1.25],
      scale: [0.44, 0.95, 1],
    })
    scene.entities = [wall, cut, parent, lamp]
    stage.sync(scene, p)
    await Promise.all(stage.pending)
    const cutSamples = () => [pixel(-0.24), pixel(0.24), pixel(0.24, 0.55)]
    for (const type of ['spot', 'point']) {
      lamp.light.type = type
      draw(type + 'Cut', true)
      results[type + 'Cut'].samples = cutSamples()
      cut.mesh.opacity = 0.75
      draw(type + 'PartialCut')
      results[type + 'PartialCut'].samples = cutSamples()
      cut.mesh.opacity = 0.25
      draw(type + 'FadedCut', true)
      results[type + 'FadedCut'].samples = cutSamples()
      cut.mesh.opacity = 1
      cut.mesh.alphaMode = 'blend'
      cut.mesh.alphaCut = 0
      draw(type + 'BlendCut', true)
      results[type + 'BlendCut'].samples = cutSamples()
      cut.mesh.opacity = 0
      draw(type + 'Invisible')
      results[type + 'Invisible'].samples = cutSamples()
      Object.assign(cut.mesh, { opacity: 1, alphaMode: 'opaque', alphaCut: 0.5 })
    }
    p.assets = []

    // O desempate segue a ordem da cena, não a ordem de criação dos objetos.
    const source = (name, type, color, power = 10, position = [-2, 0, 2.5]) =>
      entity(name, {
        position,
        light: part('light', { type, color, power, range: 8, spotAngle: 128, shadows: true }),
      })
    const a = source('A', 'spot', '#ff0000')
    const b = source('B', 'spot', '#0000ff')
    const c = source('C', 'spot', '#00ff00')
    const r = source('R', 'point', '#ff0000')
    const g = source('G', 'point', '#00ff00')
    const unlit = source('Apagada', 'spot', '#000000', 1000)
    const far = source('Fora', 'point', '#ffffff', 100000, [100, 0, 2])
    const farSpot = source('Fora do cone', 'spot', '#ffffff', 100000, [100, 0, 2])
    scene.entities = [wall, box, a, b, c, r, g, unlit, far, farSpot]
    draw('tie', true)
    // A esfera de alcance cruza a câmera. Somente o terceiro cone alcança a imagem.
    farSpot.position = [4.5, 0, 2.5]
    farSpot.rotation[1] = -90
    draw('outward', true)
    farSpot.rotation[1] = 0
    farSpot.light.spotAngle = 12
    draw('tooNarrow')
    farSpot.light.spotAngle = 30
    draw('grazing')
    farSpot.position = [100, 0, 2]
    farSpot.light.spotAngle = 128
    scene.entities = [wall, box, c, b, a, g, r, farSpot, far]
    draw('reordered')
    g.light.color = '#008000'
    g.light.power = 25
    a.light.power = 15
    draw('rank')
    a.position = [-2, 0, -3]
    g.position = [-2, 0, 6]
    draw('distance')
    stage.quality = 'performance'
    draw('performance')
    stage.quality = 'full'
    draw('full')
    stage.quality = 'auto'
    stage.software = true
    draw('softwareAuto')
    stage.software = results.software
    const maxTexture = stage.renderer.capabilities.maxTextureSize
    stage.renderer.capabilities.maxTextureSize = 512
    draw('smallAtlas')
    stage.renderer.capabilities.maxTextureSize = 128
    draw('noAtlas')
    stage.renderer.capabilities.maxTextureSize = maxTexture
    stage.sceneLighting = false
    draw('lightsOff')
    stage.sceneLighting = true
    scene.entities = [wall, box, r]
    draw('one')
    scene.entities = [wall]
    draw('none')

    // A seleção e a gravação do atlas se repetem a cada câmera da pilha.
    p.width = 321
    p.height = 201
    const lens = (name, isOverlay) =>
      entity(name, {
        position: [0, 0, 8],
        camera: part('camera', {
          projection: 'orthographic',
          size: 4,
          renderType: isOverlay ? 'overlay' : 'base',
          cullingMask: isOverlay ? 11 : 7,
          clearDepth: true,
          postProcessing: false,
        }),
      })
    const main = lens('Principal', false)
    const overlay = lens('Sobreposição', true)
    main.camera.cameraStack = [overlay.id]
    scene.camera = main.id
    r.renderLayer = 2
    g.renderLayer = 3
    g.position = [2, 0, 2.5]
    g.light.color = '#00ff00'
    g.light.power = 10
    scene.entities = [wall, box, r, g, main, overlay]
    const layers = []
    stage.scene.onAfterRender = () => {
      const owners = [r, g].map((e) => stage.items.get(e.id)?.light?.shadow.map?.texture.id ?? null)
      layers.push({ owners, center: pixel() })
    }
    draw('stack', false, true)
    g.position = [-2, 0, 2.5]
    draw('stackMoved', false, true)
    overlay.camera.renderShadows = false
    draw('stackOff', false, true)
    stage.scene.onAfterRender = () => {}
    results.layers = layers
    main.camera.cameraStack = []
    scene.camera = ''

    const sun = entity('Sol', {
      rotation: [0, (-Math.atan(2 / 2.5) * 180) / Math.PI, 0],
      light: part('light', { type: 'sun', power: 2, color: '#ffffff', aimFromRotation: true, shadows: true }),
    })
    scene.sun = sun.id
    scene.entities = [wall, box, sun]
    draw('sun')
    edges('sun', sun)
    sun.light.shadowStrength = 0.5
    draw('sunHalf')
    sun.light.shadowStrength = 0
    draw('sunZero')
    sun.light.shadowStrength = 1
    draw('sunFull')
    eye.userData.renderShadows = false
    draw('sunCameraOff')
    eye.userData.renderShadows = true
    p.shadows = false
    draw('sunProjectOff')
    p.shadows = true
    // O sol continua fixo. Transladar câmera e objetos juntos conserva a oclusão.
    wall.parent = box.parent = parent.id
    scene.entities = [wall, box, parent, sun]
    parent.position = [84, -27, 125]
    eye.position.set(84, -27, 133)
    draw('sunTranslated', true)
    const edge = new Uint8Array(35 * 4)
    let reference
    let delta = 0
    for (let step = 0; step <= 6; ++step) {
      eye.position.x = 84 + step * 6.4 / canvas.width
      stage.draw(0, eye)
      gl.readPixels(Math.floor(canvas.width / 2) - step, Math.floor(canvas.height / 2), 35, 1, gl.RGBA, gl.UNSIGNED_BYTE, edge)
      if (!reference) reference = edge.slice()
      else for (let i = 0; i < edge.length; i += 4) delta = Math.max(delta, Math.abs(reference[i] - edge[i]))
    }
    results.sunMotion = { delta, start: reference[0], end: reference[reference.length - 4] }
    eye.position.x = 84
    sun.light.hardShadows = true
    draw('sunTranslatedHard', true)
    eye.position.z = 215
    draw('sunFarCamera', true)
    scene.entities.push(entity('Primeiro plano', {
      parent: parent.id, mesh: mesh('box', { cast: false }), position: [3.08, 0, 87], scale: [0.08, 0.08, 0.08],
    }))
    draw('sunNearEdge')
    scene.entities.pop()
    eye.userData.renderShadows = false
    draw('sunFarOff')
    eye.userData.renderShadows = true
    parent.position = [-53, 31, -92]
    eye.position.set(-53, 31, -84)
    draw('sunRegion')
    delete sun.light.hardShadows
    wall.parent = box.parent = ''
    parent.position = [0, 0, 0]
    eye.position.set(0, 0, 8)
    draw('sunRestored')
    // Com a câmera afastada, meça a faixa final do mapa no mesmo ponto do receptor.
    eye.zoom = 0.125
    eye.updateProjectionMatrix()
    const coverage = []
    for (const step of [83, 85, 86, 87, 89]) {
      eye.position.y = (step * 32) / canvas.height
      stage.draw(0, eye)
      const value = new Uint8Array(4)
      gl.readPixels(Math.floor(canvas.width / 2), Math.floor(canvas.height / 2) - step, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, value)
      coverage.push(value[0])
    }
    results.sunCoverage = coverage
    eye.position.y = 0
    eye.zoom = 1
    eye.updateProjectionMatrix()
    scene.entities = [wall, box, r, sun]
    draw('together')
    // Uma direcional orientada pela rotação também pode iluminar sem ser
    // marcada como sol principal do céu.
    scene.sun = ''
    scene.entities = [wall, box, parent, sun]
    sun.parent = parent.id
    parent.scale = [1, 1, -1]
    draw('rotatedDirection', true)
    sun.parent = ''
    parent.scale = [1, 1, 1]
    // Uma escala negativa no pai afeta a posição, mas não a orientação do foco.
    scene.entities = [wall, parent, lamp]
    lamp.position = [0, 0, 0]
    parent.position = [-2, 0, 2.5]
    lamp.rotation[1] = (-Math.atan(2 / 2.5) * 180) / Math.PI
    Object.assign(lamp.light, { type: 'spot', spotAngle: 24, shadows: true })
    draw('aimOriginal', true)
    parent.scale = [0.2, 3, 4]
    draw('aimStretched', true)
    parent.scale = [1, 1, -1]
    draw('aimMirrored', true)
    scene.entities.push(box)
    draw('aimBlocked', true)
    lamp.light.shadows = false
    draw('aimUnshadowed')
    stage.dispose()
    results.disposed = stage.renderer.info.memory.textures
    return { results, pictures }
  }, !!report)
  check()
  if (report) {
    mkdirSync(report, { recursive: true })
    for (const [key, url] of Object.entries(pictures))
      writeFileSync(join(report, key + '.png'), Buffer.from(url.split(',')[1], 'base64'))
    writeFileSync(join(report, 'pixels.json'), JSON.stringify(results, null, 2))
  }
  const linear = (code) => ((code / 255 + 0.055) / 1.055) ** 2.4
  for (const type of ['spot', 'point', 'sun']) {
    const hard = results[type + 'HardEdge'].scan, soft = results[type + 'SoftEdge'].scan
    assert.equal(hard[0], 0)
    assert.ok(hard.at(-1) > 60 && soft.at(-1) > 60)
    assert.ok(hard.some((v, i) => Math.abs(v - soft[i]) > 4), type + ' · bordas distintas')
    const half = results[type + 'Half'].center[0],
      lit = results[type + 'Zero'].center[0]
    assert.ok(
      lit > 110 && Math.abs(linear(half) / linear(lit) - 0.5) < 0.015,
      type + ' · força em RGB linear',
    )
  }
  for (const type of ['spot', 'point']) {
    const at = (key) => results[type + key]
    const lit = at('Off').center[0]
    assert.ok(lit > 110, type + ' sem sombra')
    for (const key of ['On', 'Only', 'Both', 'Restored', 'Small']) {
      assert.ok(at(key).center[0] < 10, type + key + ' · oclusão')
      assert.ok(at(key).side[0] > 95, type + key + ' · luz lateral')
    }
    // Uma caixa branca mais próxima pode ser mais clara que o fundo.
    // Compare a mesma coordenada com a camada do oclusor retirada.
    assert.deepEqual(at('Only').box, at('MaskCast').box, type + ' · oclusor invisível')
    assert.deepEqual(at('Both').box, at('On').box, type + ' · cor preservada nas duas faces')
    assert.notDeepEqual(at('Only').box, at('On').box, type + ' · distinguiu caixa e fundo')
    assert.ok(at('Moved').side[0] < 10, type + ' · movimento da sombra')
    for (const key of ['Moved', 'NoCast', 'NoReceive', 'Camera', 'Project', 'MaskCast', 'SmallOff'])
      assert.ok(Math.abs(at(key).center[0] - lit) <= 2, type + key + ' · receptor livre')
    for (const key of ['MaskLight', 'Disabled', 'Hidden'])
      assert.deepEqual(at(key).center, [0, 0, 0], type + key)
    for (const key of ['Off', 'Zero', 'Camera', 'Project', 'MaskLight', 'Disabled', 'Hidden'])
      assert.equal(at(key).textures, 0, type + key)
    for (const key of ['Infinite', 'Negative']) {
      assert.equal(at(key).lights[0].far, 100)
      assert.equal(at(key).center[0], 0)
    }
    const [open, closed, partial] = at('Cut').samples
    assert.ok(open[0] > 120 && closed[0] < 10 && partial[0] < 10, type + ' · recorte alfa')
    const [, covered, faded] = at('PartialCut').samples
    assert.ok(faded[0] > 120 && covered[0] < 10, type + ' · opacidade multiplica o alfa da textura')
    assert.deepEqual(at('BlendCut').samples, at('Cut').samples, type + ' · transparência mantém os furos')
    for (const key of ['FadedCut', 'Invisible'])
      assert.ok(at(key).samples.every(([v]) => v > 120), type + key + ' · opacidade respeitada no mapa')
    assert.ok(at('Falloff90').center[0] <= 3)
    const outside = at('Falloff101').center[0]
    assert.ok(outside > 110)
    assert.ok(
      Math.abs(linear(at('Falloff95').center[0]) / linear(outside) - 0.5) < 0.015,
      type + ' · transição sem alcance finito',
    )
    for (const angle of [0, 36])
      assert.equal(at('Self' + angle).errors[1], 0, type + ' · plano a ' + angle + '°')
  }
  for (let i = 0; i < 6; i++) assert.equal(results['axis' + i].peak, 0, 'costura ' + i)
  const selected = (key) => results[key].lights.map((l) => l.name).sort()
  assert.deepEqual(selected('tie'), ['A', 'B', 'R'])
  for (const key of ['outward', 'tooNarrow']) {
    assert.deepEqual(selected(key), selected('tie'))
    assert.deepEqual(results[key].center, results.tie.center, key + ' · mantém sombra útil')
  }
  assert.deepEqual(selected('grazing'), ['A', 'Fora do cone', 'R'])
  assert.deepEqual(selected('reordered'), ['B', 'C', 'G'])
  assert.deepEqual(selected('rank'), ['A', 'C', 'R'])
  assert.deepEqual(selected('distance'), ['B', 'C', 'G'])
  for (const key of ['tie', 'reordered', 'rank', 'distance', 'performance', 'full']) {
    assert.equal(results[key].textures, 3, key)
    assert.deepEqual(results[key].lights.map((l) => l.id).sort(), results.tie.lights.map((l) => l.id).sort())
  }
  const normal = results.software ? 256 : 512
  assert.deepEqual(
    results.tie.lights.map((l) => l.width),
    [normal, normal, normal * 4],
  )
  assert.deepEqual(
    results.softwareAuto.lights.map((l) => l.width),
    [256, 256, 1024],
  )
  assert.deepEqual(
    results.smallAtlas.lights.map((l) => l.width),
    [normal, normal, 512],
  )
  assert.deepEqual(
    results.noAtlas.lights.map((l) => l.width),
    [128, 128],
  )
  assert.equal(results.noAtlas.textures, 2)
  assert.deepEqual(
    results.performance.lights.map((l) => l.width),
    [256, 256, 1024],
  )
  assert.deepEqual(
    results.full.lights.map((l) => l.width),
    [1024, 1024, 2048],
  )
  assert.ok(results.tie.center[1] > 120 && results.tie.center[0] < 5, 'Fontes excedentes ainda iluminam')
  assert.ok(results.reordered.center[0] > 120 && results.reordered.center[1] < 5)
  assert.equal(results.lightsOff.textures, 0)
  assert.equal(results.one.textures, 1)
  assert.equal(results.none.textures, 0)
  const [base0, over0, base1, over1, base2, over2] = results.layers
  for (const layer of [base0, base1, base2]) {
    assert.deepEqual(layer.center, [0, 0, 0])
    assert.deepEqual(layer.owners, [base0.owners[0], null])
  }
  assert.ok(base0.owners[0] !== null)
  assert.deepEqual(over0.owners, [null, base0.owners[0]])
  assert.ok(over0.center[1] > 120)
  assert.deepEqual(over1.center, [0, 0, 0])
  assert.deepEqual(over2.owners, [null, null])
  assert.ok(over2.center[1] > 120)
  assert.deepEqual(results.sun.center, [0, 0, 0])
  for (const name of ['sunTranslated', 'sunTranslatedHard', 'sunFarCamera', 'sunNearEdge', 'sunRegion', 'sunRestored']) {
    assert.ok(results[name].center[0] <= 5 && results[name].side[0] > 100, name + ' · sol acompanha a câmera')
  }
  assert.ok(results.sunFarOff.center[0] > 100)
  assert.ok(results.sunMotion.start <= 5 && results.sunMotion.end > 100 && results.sunMotion.delta <= 3,
    'Borda solar em movimento · ' + JSON.stringify(results.sunMotion))
  const fade = results.sunCoverage
  assert.ok(fade[0] < 5 && fade.at(-1) > 100 && fade.every((n, i) => !i || n > fade[i - 1]),
    'Saída gradual do mapa solar · ' + fade)
  assert.ok(results.sunCameraOff.center[0] > 120 && results.sunProjectOff.center[0] > 120)
  assert.deepEqual(results.together.center, [0, 0, 0])
  assert.ok(results.rotatedDirection.center[0] < 5 && results.rotatedDirection.side[0] > 100,
    'Direcional sem vínculo com o céu mantém a rotação sob escala negativa')
  assert.ok(results.aimOriginal.center[0] > 100 && results.aimOriginal.side[0] === 0)
  for (const name of ['aimMirrored', 'aimStretched', 'aimUnshadowed']) {
    assert.deepEqual(results[name].center, results.aimOriginal.center, name + ' · direção independente da escala')
    assert.deepEqual(results[name].side, results.aimOriginal.side)
  }
  assert.deepEqual(results.aimBlocked.center, [0, 0, 0])
  assert.equal(results.disposed, 0)
  console.log('WebGL · sombras locais de ponto e holofote, movimento, máscaras, escalas e controles OK')
} finally {
  await app.close()
}
