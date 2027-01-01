// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { build } from 'esbuild'
import { browser, watch } from './browser.mjs'

const bundle = await build({
  stdin: {
    contents: [
      'export * as T from "three"',
      'export { GLTFExporter } from "three/addons/exporters/GLTFExporter.js"',
      'export { Stage } from "./engine/stage"',
      'export { entity, part, project } from "./engine/model"',
    ].join('\n'),
    resolveDir: process.cwd(),
  },
  loader: { '.hlsl': 'text' },
  globalName: 'Cull',
  bundle: true,
  write: false,
})
const b = await browser()
try {
  const page = await b.newPage()
  const check = watch(page)
  await page.route('https://somnium.test/', (r) =>
    r.fulfill({ body: '<!doctype html>', contentType: 'text/html' }),
  )
  await page.goto('https://somnium.test/')
  await page.context().setOffline(true)
  await page.addScriptTag({ content: bundle.outputFiles[0].text })
  const result = await page.evaluate(async () => {
    const { T, Stage, GLTFExporter, project, entity, part } = Cull
    const p = project('Faces', '3D')
    const scene = p.scenes[0]
    const stage = new Stage(document.createElement('canvas'), (message) => {
      throw Error(message)
    })
    stage.resize(128, 128)
    const gl = stage.renderer.getContext()
    const eye = new T.PerspectiveCamera(50, 1, 0.01, 100)
    const box = entity('Cubo', { mesh: part('mesh', { shape: 'box', unlit: true, color: '#ff0000' }) })
    Object.assign(scene, { entities: [box], camera: '', background: '#000000', fog: 0, sky: undefined })
    function sample(z) {
      eye.position.z = z
      eye.rotation.y = z < 0 ? Math.PI : 0
      stage.draw(0, eye)
      const pixel = new Uint8Array(4)
      gl.readPixels(64, 64, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, pixel)
      return [pixel[0] > 100, stage.pick(0, 0, eye)?.id === box.id]
    }
    function draw() {
      stage.sync(scene, p)
      return [sample(3), sample(0)]
    }
    const normal = draw()
    const item = stage.items.get(box.id)
    box.scale[0] = -1
    const mirrored = draw()
    box.mesh.cullFace = 'none'
    const both = draw()
    box.mesh.cullFace = 'front'
    const inward = draw()
    scene.mode = '2D'
    box.mesh.cullFace = 'back'
    const explicit = draw()
    delete box.mesh.cullFace
    const flat = draw()
    const reused = item === stage.items.get(box.id)
    scene.mode = '3D'
    scene.entities = [{ ...box, mesh: { ...box.mesh, shape: 'plane', cullFace: 'front' } }]
    stage.sync(scene, p)
    const rear = [sample(3), sample(-3)]
    const shapes = [
      'plane',
      'circle',
      'text',
      'sprite',
      'terrain',
      'sphere',
      'torus',
      'capsule',
      'crystal',
      'cone',
      'cylinder',
    ]
    scene.entities = shapes.map((shape) => entity(shape, { mesh: part('mesh', { shape }) }))
    stage.sync(scene, p)
    const sided = scene.entities.map((e) => stage.items.get(e.id).mesh.material.side)

    // Dois materiais do mesmo GLB e duas instâncias com escolhas independentes.
    const source = new T.Group()
    for (const side of [T.FrontSide, T.DoubleSide])
      source.add(new T.Mesh(new T.BoxGeometry(), new T.MeshStandardMaterial({ side })))
    const bytes = await new GLTFExporter().parseAsync(source, { binary: true })
    const data = 'data:model/gltf-binary;base64,' + btoa(String.fromCharCode(...new Uint8Array(bytes)))
    p.assets = [{ id: 'glb', kind: 'model', name: 'Pares.glb', data }]
    const [a, other] = (scene.entities = ['A', 'B'].map((name) =>
      entity(name, { mesh: part('mesh', { shape: 'model', asset: 'glb' }) }),
    ))
    stage.sync(scene, p)
    const first = stage.items.get(a.id)
    a.mesh.cullFace = 'front'
    await Promise.all(stage.pending)
    const sides = (id) => {
      const result = []
      stage.items.get(id).root.traverse((o) => {
        if (o.isMesh) result.push(o.material.side)
      })
      return result
    }
    const imported = [sides(a.id), sides(other.id)]
    a.mesh.cullFace = 'none'
    stage.sync(scene, p)
    imported.push(sides(a.id))
    a.mesh.cullFace = 'back'
    stage.sync(scene, p)
    imported.push(sides(a.id))
    delete a.mesh.cullFace
    stage.sync(scene, p)
    imported.push(sides(a.id), sides(other.id))
    const sameModel = stage.items.get(a.id) === first
    stage.dispose()
    return { normal, mirrored, both, inward, explicit, flat, rear, reused, sided, imported, sameModel }
  })
  const out = [
    [true, true],
    [false, false],
  ]
  const both = [
    [true, true],
    [true, true],
  ]
  for (const name of ['normal', 'mirrored', 'explicit']) assert.deepEqual(result[name], out, name)
  for (const name of ['both', 'inward', 'flat']) assert.deepEqual(result[name], both, name)
  assert.ok(result.reused && result.sameModel)
  assert.deepEqual(result.rear, [
    [false, false],
    [true, true],
  ])
  assert.deepEqual(result.sided, [2, 2, 2, 2, 0, 0, 0, 0, 0, 0, 0])
  assert.deepEqual(result.imported, [
    [1, 1],
    [0, 2],
    [2, 2],
    [0, 0],
    [0, 2],
    [0, 2],
  ])
  check()
  console.log('WebGL · interior e exterior, seleção, espelho, 2D, formas e GLB com faces independentes OK')
} finally {
  await b.close()
}
