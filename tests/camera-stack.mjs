// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { build } from 'esbuild'
import { browser, watch } from './browser.mjs'

const bundle = await build({
  stdin: {
    contents: [
      'export {Stage, cameraFor} from "./engine/stage"',
      'export {defaults, entity} from "./engine/model"',
    ].join('\n'),
    resolveDir: process.cwd(),
  },
  loader: { '.hlsl': 'text' },
  globalName: 'Stack',
  bundle: true,
  write: false,
})
const b = await browser()
try {
  const page = await b.newPage()
  const check = watch(page)
  await page.route('https://somnium.test/', (r) =>
    r.fulfill({ body: '<!doctype html><title>Pilha de câmeras</title>', contentType: 'text/html' }),
  )
  await page.goto('https://somnium.test/')
  await page.context().setOffline(true)
  await page.addScriptTag({ content: bundle.outputFiles[0].text })
  const cached = process.argv[2] ? JSON.parse(readFileSync(process.argv[2], 'utf8')) : null
  const { frames, stackCounts } = await page.evaluate((imported) => {
    const { Stage, cameraFor, defaults, entity } = Stack
    const stage = new Stage(document.createElement('canvas'), (message) => {
      throw Error(message)
    })
    const width = 384,
      height = 256
    stage.resize(width, height)
    const gl = stage.renderer.getContext()
    const project = { shadows: false, width, height, assets: [] }
    const lenses = ['base', 'hud', 'arma', 'mapa'].map((id, i) =>
      entity(id, {
        id,
        position: [0, 0, 10],
        camera: {
          ...defaults().camera,
          size: 6,
          nearClip: 0.1,
          farClip: 50,
          cullingMask: 1 << i,
          clearDepth: i !== 2,
          enabled: i !== 3,
          renderType: i ? 'overlay' : 'base',
          postProcessing: false,
          backgroundColor: i ? '#ff00ff' : '#000000',
        },
      }),
    )
    const [main, hud, gun, map] = lenses
    main.camera.cameraStack = ['hud', 'arma', 'mapa']
    const shapes = ['#ff0000', '#00ff00', '#0000ff', '#ffeb04'].map((color, i) =>
      entity('Alvo ' + i, {
        id: 'alvo' + i,
        renderLayer: i,
        position: [0, 0, -i],
        scale: [6 - i * 1.5, 5 - i * 1.2, 0.2],
        mesh: { ...defaults().mesh, unlit: true, color },
      }),
    )
    const scene = {
      camera: main.id,
      ambient: '#ffffff',
      background: '#000000',
      power: 1,
      fog: 0,
      entities: [...lenses, ...shapes],
    }
    function read(x) {
      const v = new Uint8Array(4)
      gl.readPixels(x, 128, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, v)
      return [...v.slice(0, 3)]
    }
    const frames = []
    const draw = (key, expected, preview = false, border = true) => {
      stage.sync(scene, project)
      const background = stage.scene.background
      stage.draw(0, preview ? cameraFor(main, width / height) : stage.camera)
      frames.push({
        key,
        expected,
        center: read(192),
        rim: border ? read(80) : null,
        sky: border ? read(4) : null,
        restored:
          stage.renderer.autoClear &&
          stage.renderer.getRenderTarget() === null &&
          stage.scene.background === background &&
          shapes.every((e) => stage.items.get(e.id).mesh.visible),
        error: gl.getError(),
      })
    }
    draw('inicio', '00ff00')
    hud.camera.enabled = false
    draw('profundidade', 'ff0000')
    gun.camera.clearDepth = true
    draw('limpar', '0000ff')
    hud.camera.enabled = true
    draw('ordem', '0000ff')
    main.camera.cameraStack = ['arma', 'hud', 'mapa']
    draw('inverter', '00ff00')
    map.camera.enabled = true
    draw('mapa', 'ffeb04')
    main.camera.postProcessing = true
    main.camera.fxaa = true
    draw('fxaa', 'ffeb04')
    draw('cena', 'ff0000', true)
    draw('retorno', 'ffeb04')
    main.camera.cameraStack = ['ausente', 'base', 'arma', 'arma', 'mapa']
    draw('referencias', 'ffeb04')
    map.parent = hud.id
    map.position = [0, 0, 0]
    hud.position = [1.25, 0, 10]
    draw('pai', '0000ff')
    hud.active = false
    draw('inativo', '0000ff')
    main.camera.enabled = false
    gun.camera.renderType = 'base'
    draw('substituta', '0000ff', false, false)
    gun.camera.enabled = false
    draw('sem câmera', '000000', false, false)
    map.parent = ''
    main.camera.enabled = true
    main.camera.cameraStack = []
    draw('limpar próximo quadro', 'ff0000')
    // A entrada do grafo é a cor linear já composta. O editor livre e os quadros
    // seguintes não podem herdar a variante ou o buffer de uma câmera anterior.
    const material = (id, op) => ({
      id,
      name: id,
      graph: {
        output: 'out',
        nodes: [
          { id: 'source', x: 0, y: 0, op: 'base' },
          { id: 'out', x: 1, y: 0, op, a: 'source' },
        ],
      },
    })
    project.materials = [material('inv', 'invert'), material('gray', 'gray'), material('red', 'x')]
    const passes = (...ids) => (main.camera.screenPasses = ids.map((material) => ({ material })))
    main.camera.fxaa = false
    passes('inv')
    draw('negativo', '00ffff', false, false)
    main.camera.screenPasses[0].intensity = 0.5
    draw('meia força linear', 'bcbcbc', false, false)
    main.camera.screenPasses[0].enabled = false
    draw('desativado', 'ff0000')
    passes('ausente', 'gray', 'red')
    draw('cinza e vermelho', '7f7f7f', false, false)
    passes('red', 'gray')
    draw('ordem de canais', 'ffffff', false, false)
    passes('red', 'gray', 'inv', 'inv')
    draw('quatro efeitos', 'ffffff', false, false)
    draw('editor sem efeitos', 'ff0000', true)
    main.camera.postProcessing = false
    draw('pós desligado', 'ff0000')
    main.camera.postProcessing = true
    main.camera.fxaa = true
    hud.active = true
    hud.position = [0, 0, 10]
    main.camera.cameraStack = ['hud']
    passes('inv')
    draw('pilha e FXAA', 'ff00ff', false, false)
    passes()
    draw('remover efeitos', '00ff00')
    project.materials.push({
      id: 'coord',
      graph: { output: 'uv', nodes: [{ id: 'uv', x: 0, y: 0, op: 'uv' }] },
    })
    passes('coord')
    draw('UV da tela', 'bcbc00', false, false)
    const top = new Uint8Array(4)
    gl.readPixels(192, 224, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, top)
    if (Math.abs(top[1] - 99) > 6) throw Error('Eixo Y do grafo de tela ' + top[1])
    const math = {
      id: 'math',
      name: 'Math',
      graph: {
        output: 'n8',
        nodes: [
          { id: 'n0', op: 'base', x: 0, y: 0 },
          { id: 'n1', op: 'number', x: 180, y: 0, value: 0.25 },
          { id: 'n2', op: 'subtract', x: 360, y: 0, a: 'n1', b: 'n0' },
          { id: 'n3', op: 'abs', x: 540, y: 0, a: 'n2' },
          { id: 'n4', op: 'number', x: 720, y: 0, value: 0.5 },
          { id: 'n5', op: 'min', x: 900, y: 0, a: 'n3', b: 'n4' },
          { id: 'n6', op: 'number', x: 1080, y: 0, value: 0.3 },
          { id: 'n7', op: 'max', x: 1260, y: 0, a: 'n5', b: 'n6' },
          { id: 'n8', op: 'smooth', x: 1440, y: 0, a: 'n7' },
          { id: 'n9', op: 'step', x: 1620, y: 0, a: 'n4', b: 'n8' },
        ],
      },
    }
    project.materials.push(math)
    main.camera.cameraStack = []
    main.camera.fxaa = false
    passes('math')
    draw('mínimo, máximo, módulo e transição', 'bc8080', false, false)
    math.graph.output = 'n9'
    draw('degrau inclui igualdade', 'ff0000', false, false)
    math.graph.nodes[1].value = 0.8
    draw('editar parâmetro sem recriar o grafo', '00ffff', false, false)
    if (imported) {
      project.materials = imported
      main.camera.cameraStack = []
      main.camera.fxaa = false
      for (const [name, expected] of [
        ['Fraco', 'ed6c6c'],
        ['Forte', '3ff9f9'],
        ['Basico', 'cc5b5b'],
      ]) {
        passes(imported.find((m) => m.name === name).id)
        draw('Fullscreen URP ' + name, expected, false, false)
      }
    }
    // Dois painéis de 32 × 32 compartilham 16 colunas. A limpeza do Z
    // decide qual câmera conserva os 512 pixels da interseção.
    stage.renderer.setPixelRatio(1)
    stage.renderer.setSize(64, 64, false)
    const panels = ['#ff0000', '#00ff00'].map((color, i) =>
      entity('Painel ' + i, {
        renderLayer: i,
        position: [i - 0.5, 0, 8 - 2 * i],
        scale: [2, 2, 1],
        mesh: { ...defaults().mesh, shape: 'plane', color, unlit: true },
      }),
    )
    const pair = ['A', 'B'].map((id, i) =>
      entity(id, {
        id,
        position: [0, 0, 10],
        camera: {
          ...defaults().camera,
          projection: 'orthographic',
          size: 4,
          cullingMask: 1 << i,
          renderType: i ? 'overlay' : 'base',
          cameraStack: i ? [] : ['B'],
          postProcessing: false,
        },
      }),
    )
    const target = { ...scene, background: '#0000ff', camera: 'A', entities: [...pair, ...panels] }
    const stackCounts = []
    const pixels = new Uint8Array(64 * 64 * 4)
    for (const clear of [true, false, true]) {
      pair[1].camera.clearDepth = clear
      stage.sync(target, { ...project, width: 64, height: 64 })
      stage.draw(0)
      gl.readPixels(0, 0, 64, 64, gl.RGBA, gl.UNSIGNED_BYTE, pixels)
      const rgb = [0, 0, 0]
      for (let i = 0; i < pixels.length; i += 4)
        for (let channel = 0; channel < 3; ++channel)
          if (pixels[i + channel] > 250 && pixels[i + (channel + 1) % 3] < 5 && pixels[i + (channel + 2) % 3] < 5)
            rgb[channel]++
      stackCounts.push(rgb)
    }
    stage.dispose()
    return { frames, stackCounts }
  }, cached)
  assert.deepEqual(stackCounts, [[512, 1024, 2560], [1024, 512, 2560], [512, 1024, 2560]])
  for (const f of frames) {
    const close = (actual, hex) =>
      assert.ok(
        actual.every((v, i) => Math.abs(v - parseInt(hex.slice(i * 2, i * 2 + 2), 16)) < 12),
        JSON.stringify(f),
      )
    close(f.center, f.expected)
    if (f.rim) close(f.rim, 'ff0000')
    if (f.sky) close(f.sky, '000000')
    assert.equal(f.error, 0, f.key)
    assert.ok(f.restored, f.key)
  }
  check()
  console.log(
    'Pilha de câmeras Web · ' +
      frames.length +
      ' quadros, pixels, camadas, profundidade, FXAA e hierarquia OK · 64² ' +
      stackCounts.map((counts) => counts.join('/')).join(' → '),
  )
} finally {
  await b.close()
}
