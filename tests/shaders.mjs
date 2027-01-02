// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { execFileSync } from 'node:child_process'
import { build } from 'esbuild'
import { browser, watch } from './browser.mjs'

if (process.platform === 'win32')
  execFileSync(
    'powershell.exe',
    ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', 'scripts/shaders.ps1'],
    {
      windowsHide: true,
      stdio: 'inherit',
    },
  )

// O pacote de teste é independente dos jogos exportados e do diretório dist.
const bundle = await build({
  stdin: {
    contents: `
      export * as T from 'three'
      export { Stage, free } from './engine/stage'
      export { editorSky, editorGrid } from './editor/editor-grid'
      export { SelectionOutline } from './editor/overlay-selection'
    `,
    resolveDir: process.cwd(),
  },
  loader: { '.hlsl': 'text' },
  globalName: 'Effects',
  bundle: true,
  write: false,
})
const b = await browser()
try {
  const pg = await b.newPage()
  const check = watch(pg)
  await pg.addScriptTag({ content: bundle.outputFiles[0].text })
  const result = await pg.evaluate(() => {
    const { T, Stage, free, editorSky, editorGrid, SelectionOutline } = Effects
    const n = 192
    const stage = new Stage(document.createElement('canvas'), (message) => {
      throw Error(message)
    })
    stage.resize(n, n)
    const gl = stage.renderer.getContext()
    const pixels = new Uint8Array(n * n * 4)
    function read() {
      gl.readPixels(0, 0, n, n, gl.RGBA, gl.UNSIGNED_BYTE, pixels)
    }
    function measure(match) {
      read()
      let count = 0,
        x = 0,
        y = 0
      for (let i = 0; i < n * n; i++) {
        if (match(pixels[4 * i], pixels[4 * i + 1], pixels[4 * i + 2])) {
          count++
          x += i % n
          y += Math.floor(i / n)
        }
      }
      return { count, x: x / count, y: y / count }
    }
    const sky = editorSky()
    stage.scene.add(sky)
    const perspective = new T.PerspectiveCamera(60, 1, 0.01, 100)
    perspective.position.z = 6
    stage.draw(0, perspective)
    read()
    const skyBlue = pixels[pixels.length - 2]
    const groundBlue = pixels[2]
    free(sky)
    const grid = editorGrid()
    stage.scene.add(grid)
    const ortho = new T.OrthographicCamera(-4, 4, 4, -4, 0.01, 100)
    const axes = [0, 1, 2].map((axis) => {
      grid.material.uniforms.normalAxis.value = axis
      ortho.position.set(0, 0, 0).setComponent(axis, 6)
      ortho.up.set(0, axis === 1 ? 0 : 1, axis === 1 ? -1 : 0)
      ortho.lookAt(0, 0, 0)
      stage.draw(0, ortho)
      return measure((r, g, b) => Math.max(r, g, b) > 75).count
    })
    free(grid)
    const outline = new SelectionOutline()
    const mesh = new T.Mesh(new T.BoxGeometry(2, 2, 2), new T.MeshBasicMaterial())
    stage.scene.add(mesh)
    stage.draw(0, ortho)
    outline.draw(stage.renderer, stage.scene, ortho, [mesh])
    const orange = measure((r, g, b) => r > 245 && g > 134 && g < 165 && b < 55).count
    outline.dispose()
    free(mesh)

    // Compare o passe real da engine com o mesmo material sem o adaptador,
    // incluindo recorte por máscara, transparência, instâncias e neblina.
    const surfaces = ['sprite', 'box', 'tiles'].map((shape) => {
      const tiled = shape === 'tiles'
      const entity = {
        id: shape,
        position: [0, 0, 0],
        rotation: [0, 0, 0],
        scale: [4, 4, 1],
        active: true,
        ...(tiled
          ? { tiles: { cell: 1, data: { '0,0': '#44dd88' } } }
          : {
              mesh: {
                shape,
                // A prova de neblina compara duas profundidades pelo recorte da frente.
                cullFace: shape === 'box' ? 'none' : undefined,
                color: '#ffcc99',
                opacity: 0.75,
                metalness: 0.2,
                roughness: 0.5,
                emission: '#150902',
              },
            }),
      }
      stage.sync(
        {
          background: '#000000',
          ambient: '#ffffff',
          power: 2,
          fog: shape === 'box' ? 0.13 : 0,
          entities: [entity],
        },
        { shadows: false, width: n, height: n, assets: [] },
      )
      const material = stage.items.get(shape).root.children[0].material
      if (!tiled) {
        material.map = new T.DataTexture(new Uint8Array([231, 128, 48, 184]), 1, 1)
        material.map.colorSpace = T.SRGBColorSpace
        material.map.needsUpdate = true
        material.alphaMap = new T.DataTexture(new Uint8Array([0, 0, 0, 255, 0, 170, 0, 255]), 2, 1)
        material.alphaMap.needsUpdate = true
        material.alphaTest = 0.02
      }
      const camera = shape === 'box' ? perspective : ortho
      stage.draw(0, camera)
      read()
      const actual = pixels.slice()
      const calls = stage.renderer.info.render.calls
      const adapted = material.onBeforeCompile !== T.Material.prototype.onBeforeCompile
      // A neblina é composta em luz linear. O material de referência do Three
      // faz a mistura no espaço do destino. Compare os dois no mesmo alvo linear
      // e confira também o canvas sRGB inteiro sem neblina.
      const fog = stage.scene.fog
      const target = fog ? new T.WebGLRenderTarget(n, n) : null
      function sampleTarget(output) {
        stage.renderer.setRenderTarget(output)
        stage.draw(0, camera)
        if (output) {
          stage.renderer.readRenderTargetPixels(output, 0, 0, n, n, pixels)
          if (!pixels.some((value, index) => index % 4 === 0 && value > 0))
            throw Error('A superfície com neblina não chegou ao alvo linear')
        } else read()
        stage.renderer.setRenderTarget(null)
        return pixels.slice()
      }
      const linear = target && sampleTarget(target)
      stage.scene.fog = null
      const clear = target ? sampleTarget(null) : actual
      material.onBeforeCompile = T.Material.prototype.onBeforeCompile
      material.needsUpdate = true
      let maxDiff = 0
      function compare(before, after) {
        for (let i = 0; i < before.length; i++) maxDiff = Math.max(maxDiff, Math.abs(before[i] - after[i]))
      }
      compare(clear, sampleTarget(null))
      if (target) {
        stage.scene.fog = fog
        compare(linear, sampleTarget(target))
        target.dispose()
      }
      const sample = (x) => [...actual.slice(4 * ((n * n) / 2 + x), 4 * ((n * n) / 2 + x) + 3)]
      return {
        shape,
        adapted,
        maxDiff,
        calls,
        originalCalls: stage.renderer.info.render.calls,
        left: sample(n / 2 - 24),
        right: sample(n / 2 + 24),
      }
    })

    // Um único ponto permite medir a trajetória em pixels, inclusive após uma volta.
    const emitter = {
      id: 'fx',
      position: [-2, 1, 0],
      rotation: [0, 0, 0],
      scale: [1, 1, 1],
      active: true,
      particles: {
        color: '#ff0000',
        end: '#0000ff',
        count: 1,
        size: 0.16,
        spread: 0,
        velocity: [2, 0, 0],
        gravity: -2,
        lifetime: 2,
      },
    }
    stage.sync(
      { background: '#000000', ambient: '#ffffff', power: 1, entities: [emitter] },
      { shadows: false, width: n, height: n, assets: [] },
    )
    const geometry = stage.items.get('fx').root.children[0].geometry
    const phase = geometry.getAttribute('phase').getX(0)
    const sample = (age, camera) => {
      stage.draw(2 * (1 - phase + age), camera)
      let red = 0,
        blue = 0
      const shape = measure((r, g, b) => {
        red += r
        blue += b
        return Math.max(r, b) > 40
      })
      return { ...shape, red, blue }
    }
    const first = sample(0.25, ortho)
    const next = sample(0.5, ortho)
    const late = sample(0.75, ortho)
    const loop = sample(1.25, ortho)
    const distant = sample(0.5, perspective)
    const versions = Object.values(geometry.attributes).map((attr) => attr.version)
    const lagoon = { background: '#000000', ambient: '#ffffff', sky: 'lagoon', power: 1, entities: [] }
    const shape = { shadows: false, width: n, height: n, assets: [] }
    stage.sync(lagoon, shape)
    stage.draw(1, perspective)
    const turquoise = measure((r, g, b) => b > 128 && g > 90 && b > r + 50).count
    const volume = {
      name: 'Composição',
      enabled: true,
      weight: 1,
      local: true,
      center: [0, 0, 6],
      radius: 1,
      falloff: 2,
      exposure: 0,
      contrast: 0,
      saturation: -1,
      temperature: 0,
      vignette: 0.2,
      distortion: 0.12,
      fringe: 0.4,
      grain: 0,
      filmic: 0.55,
      tint: '#ffffff',
      bloom: 0.5,
      spread: 1.1,
      threshold: 0.3,
    }
    stage.sync({ ...lagoon, volumes: [volume] }, shape)
    stage.draw(1, perspective)
    const gray = measure((r, g, b) => r > 48 && Math.max(r, g, b) - Math.min(r, g, b) < 3).count
    perspective.position.z = 10
    stage.draw(1, perspective)
    const outside = measure((r, g, b) => b > 128 && g > 90 && b > r + 50).count
    // Um alvo de alto contraste permite medir a projeção e o halo pelo framebuffer.
    const target = new T.Mesh(new T.PlaneGeometry(4, 4), new T.MeshBasicMaterial({ color: 0xffffff }))
    stage.scene.add(target)
    perspective.position.z = 6
    const optics = (changes) => {
      const base = {
        ...volume,
        local: false,
        saturation: 0,
        vignette: 0,
        fringe: 0,
        filmic: 0,
        bloom: 0,
        distortion: 0,
      }
      stage.sync({ ...lagoon, sky: undefined, volumes: [{ ...base, ...changes }] }, shape)
      stage.draw(1, perspective)
      read()
      let wide = 0,
        high = 0,
        red = 0,
        blue = 0,
        noise = 0,
        total = 0
      for (let y = 0; y < n; y++)
        for (let x = 0; x < n; x++) {
          const i = 4 * (y * n + x),
            r = pixels[i],
            g = pixels[i + 1],
            b = pixels[i + 2]
          if (g > 120) {
            if (y === n / 2) wide++
            if (x === n / 2) high++
            total += x
          }
          if (r > b + 15) red++
          if (b > r + 15) blue++
          if (Math.abs(x - n / 2) < 32 && Math.abs(y - n / 2) < 32) noise += 255 - g
        }
      const middle = 4 * ((n * n) / 2 + n / 2)
      return { wide, high, red, blue, noise, total, pixel: [...pixels.slice(middle, middle + 3)] }
    }
    const snapshots = {
      plain: optics({}),
      x: optics({ distortion: 1, lensAxisY: 0 }),
      y: optics({ distortion: 1, lensAxisX: 0 }),
      shifted: optics({ distortion: 1, lensAxisY: 0, lensX: 0.25, lensY: 0.5 }),
      zoom: optics({ distortion: 0.1, lensScale: 1.2 }),
      bothOff: optics({ distortion: 1, lensAxisX: 0, lensAxisY: 0, lensScale: 1.2 }),
      warm: optics({ bloom: 1, bloomTint: '#ff0000' }),
      cool: optics({ bloom: 1, bloomTint: '#0000ff' }),
      uniform: optics({ grain: 1, grainResponse: 0 }),
      adaptive: optics({ grain: 1, grainResponse: 1 }),
    }
    target.material.color.setRGB(0.25, 0.25, 0.25)
    const wheels = {
      gray: optics({}).pixel,
      neutral: optics({ liftR: 1, gammaG: 1, gainW: 0 }).pixel,
      lift: optics({ liftW: 0.125 }).pixel,
      gamma: optics({ gammaW: 0.5 }).pixel,
      gain: optics({ gainW: -0.5 }).pixel,
      half: optics({ gainW: -0.5, weight: 0.5 }).pixel,
      red: optics({ liftR: 1.7 }).pixel,
      masked: optics({ gainW: -0.5, overrides: ['liftR'] }).pixel,
    }
    free(target)
    const error = gl.getError()
    stage.dispose()
    return {
      snapshots,
      wheels,
      skyBlue,
      groundBlue,
      axes,
      orange,
      surfaces,
      first,
      next,
      late,
      loop,
      distant,
      versions,
      error,
      turquoise,
      gray,
      outside,
    }
  })
  check()
  assert.equal(result.error, 0)
  const { plain, x, y, shifted, zoom, bothOff, warm, cool, uniform, adaptive } = result.snapshots
  const w = result.wheels
  const mid = w.gray[1]
  assert.deepEqual(w.neutral, w.gray)
  assert.deepEqual(w.masked, w.gray)
  assert.ok(mid > 100 && mid < 165 && w.lift[1] > mid + 20 && w.gamma[1] > mid + 25, JSON.stringify(w))
  assert.ok(w.gain[1] < mid - 25 && w.gain[1] < w.half[1] && w.half[1] < mid, JSON.stringify(w))
  assert.ok(w.red[0] > mid + 10 && w.red[1] < mid && w.red[1] === w.red[2], JSON.stringify(w))
  const detail = JSON.stringify(result.snapshots)
  assert.ok(
    x.wide < plain.wide && x.high === plain.high && y.high < plain.high && y.wide === plain.wide,
    'Eixos da lente ' + detail,
  )
  assert.ok(shifted.total !== x.total && zoom.wide > plain.wide, 'Centro e escala ' + detail)
  assert.deepEqual(bothOff, plain, 'Desativar os dois eixos remove também o zoom')
  assert.ok(warm.red > 10 && cool.blue > 10 && !cool.red && !warm.blue, 'Cor do brilho ' + detail)
  assert.ok(
    uniform.noise > 1000 && adaptive.noise < uniform.noise * 0.1,
    'Resposta do grão nas luzes ' + detail,
  )
  assert.ok(
    result.turquoise > 18000 && result.gray > 30000 && result.outside === result.turquoise,
    'Céu Lagoa e composição local / ' + JSON.stringify([result.turquoise, result.gray, result.outside]),
  )
  assert.ok(result.skyBlue > result.groundBlue + 70, 'Gradiente do céu')
  for (const count of result.axes) assert.ok(count > 100 && count < 4000, 'Linhas da grade em cada plano')
  assert.ok(result.orange > 100, 'Contorno da seleção')
  for (const surface of result.surfaces) {
    assert.ok(surface.adapted && surface.maxDiff <= 1, 'Composição do material ' + surface.shape)
    assert.equal(surface.calls, surface.originalCalls, 'Número de chamadas em ' + surface.shape)
    if (surface.shape === 'tiles') assert.ok(surface.right[1] > 180, 'Cor da instância')
    else {
      if (surface.shape === 'sprite') assert.deepEqual(surface.left, [0, 0, 0], 'Recorte da máscara')
      // A face traseira do cubo aparece pelo recorte da frente, com mais neblina.
      else assert.ok(surface.left[0] > 0 && surface.left[0] < surface.right[0], 'Profundidade da neblina')
      assert.ok(surface.right[0] > 10 && surface.right[0] > surface.right[1], 'Textura em ' + surface.shape)
    }
  }
  assert.ok(result.first.count > 20 && result.distant.count > 0, 'Partículas 2D e 3D')
  assert.ok(
    result.first.red > result.first.blue && result.late.blue > result.late.red,
    'Cor ao longo do ciclo',
  )
  assert.ok(Math.abs(result.next.x - result.first.x - 24) < 1, 'Velocidade da partícula')
  assert.ok(Math.abs(result.next.y - result.first.y + 18) < 1, 'Gravidade da partícula')
  assert.deepEqual(result.loop, result.first, 'Reinício do ciclo da partícula')
  assert.deepEqual(result.versions, [0, 0], 'Atributos estáticos sem reenvio por quadro')
  console.log(
    'WebGL 2 OK • materiais 2D e 3D, céu, grade, contorno, partículas, lente, brilho, grão e LiftGammaGain em GPU',
  )
} finally {
  await b.close()
}
