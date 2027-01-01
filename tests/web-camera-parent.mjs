// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { build } from 'esbuild'
import { browser, watch } from './browser.mjs'

const source = await build({
  stdin: {
    resolveDir: process.cwd(),
    contents: [
      'export { Vector3 } from "three"',
      'export { Stage } from "./engine/stage"',
      'export { project, entity, part } from "./engine/model"',
    ].join('\n'),
  },
  bundle: true,
  globalName: 'CameraTest',
  write: false,
  loader: { '.hlsl': 'text' },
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
  await page.addScriptTag({ content: source.outputFiles[0].text })
  const frames = await page.evaluate(() => {
    const { Vector3, Stage, project, entity, part } = CameraTest
    const stage = new Stage(document.createElement('canvas'), (msg) => {
      throw Error(msg)
    })
    const p = project('Câmera filha', '3D')
    p.width = p.height = 257
    stage.resize(p.width, p.height)
    const gl = stage.renderer.getContext()
    const scene = p.scenes[0]
    const player = entity('Player', { position: [2, 3, -1], scale: [1, 2, 1] })
    const lens = scene.entities[0]
    lens.parent = player.id
    lens.position = [0, 0.75, 0]
    const overlay = entity('Sobreposição', {
      parent: lens.id,
      camera: part('camera', { renderType: 'overlay', projection: 'orthographic', cullingMask: 1 }),
    })
    const target = entity('Alvo', {
      scale: [0.18, 0.18, 0.18],
      mesh: part('mesh', { color: '#ff0000', unlit: true }),
    })
    scene.entities = [lens, overlay, player, target]
    scene.background = '#000000'
    const frames = []
    const eye = new Vector3(2, 4.5, -1)
    // A prévia usa as poses de edição. O Player pode receber a rotação interpolada do corpo.
    for (const live of [false, true]) {
      const body = {
        start: player.position,
        travel: [0, 0, 0],
        rotation: [0, 0, 0, 1],
        spin: [0, Math.PI / 2, 0],
      }
      const motion = live ? { alpha: 0.5, samples: new Map([[player.id, body]]) } : undefined
      const yaw = live ? Math.PI / 4 : 0
      const degrees = [0, 0.0001, 5.476, 5.4761, 6, 15, 30, 45, 60, 89, 90, 90.001, 179.999, 180]
      for (const pitch of [
        ...degrees,
        ...degrees.slice().reverse(),
        ...degrees.map((a) => -a),
        -5.4761,
        -5.476,
        0,
      ]) {
        lens.rotation[0] = pitch
        const x = (pitch * Math.PI) / 180
        const forward = new Vector3(-Math.sin(yaw) * Math.cos(x), Math.sin(x), -Math.cos(yaw) * Math.cos(x))
        const up = new Vector3(Math.sin(yaw) * Math.sin(x), Math.cos(x), Math.cos(yaw) * Math.sin(x))
        target.position = eye.clone().addScaledVector(forward, 8).toArray()
        for (const stacked of [false, true]) {
          // Apenas uma câmera por vez enxerga o alvo, inclusive na pilha.
          lens.camera.cullingMask = stacked ? 0 : 1
          lens.camera.cameraStack = stacked ? [overlay.id] : []
          stage.sync(scene, p, motion)
          stage.draw(0)
          const pixel = new Uint8Array(4)
          gl.readPixels(
            gl.drawingBufferWidth >> 1,
            gl.drawingBufferHeight >> 1,
            1,
            1,
            gl.RGBA,
            gl.UNSIGNED_BYTE,
            pixel,
          )
          frames.push({
            live,
            pitch,
            stacked,
            position: stage.camera.position.distanceTo(eye),
            direction: stage.camera.getWorldDirection(new Vector3()).distanceTo(forward),
            up: new Vector3(0, 1, 0).applyQuaternion(stage.camera.quaternion).distanceTo(up),
            norm: stage.camera.quaternion.length(),
            center: [...pixel.slice(0, 3)],
            error: gl.getError(),
          })
        }
      }
    }
    stage.dispose()
    return frames
  })
  for (const frame of frames) {
    const info = JSON.stringify(frame)
    assert.ok(frame.position < 1e-10, info)
    assert.ok(frame.direction < 1e-10, info)
    assert.ok(frame.up < 1e-10, info)
    assert.ok(Math.abs(frame.norm - 1) < 1e-10, info)
    assert.deepEqual(frame.center, [255, 0, 0], info)
    assert.equal(frame.error, 0, info)
  }
  check()
  console.log('Câmera filha Web · ' + frames.length + ' quadros, posição, direção e alvo central OK')
} finally {
  await b.close()
}
