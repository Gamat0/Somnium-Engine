// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { Box3, Vector3, OrthographicCamera, Group, BoxGeometry, Mesh, InstancedMesh, Matrix4 } from 'three'
import { SceneCamera, selectionBounds } from '../editor/scene-camera'
import { part, project, validate, type Vec, type Scene } from '../engine/model'

function close(a: number, b: number) {
  assert.ok(Math.abs(a - b) < 1e-8, a + ' ≠ ' + b)
}
function same(a: Vector3, b: Vector3) {
  close(a.distanceTo(b), 0)
}
test('A câmera da Cena preserva o enquadramento do modelo e usa o aspecto de referência em vistas estreitas', () => {
  const initial: NonNullable<Scene['editorView']> = {
    position: [0, 3.2, 12.8],
    rotation: [0, 0, 0],
    camera: part('camera', { projection: 'perspective', fov: 48 }),
    fitAspect: 1.6,
  }
  const view = new SceneCamera(false, false, false, initial)
  view.resize(960, 540)
  same(view.camera.position, new Vector3(0, 3.2, 12.8))
  close(view.snapshot().camera.fov, 48)
  view.resize(540, 540)
  close(view.snapshot().camera.fov, (Math.atan(1.6 * Math.tan((Math.PI * 24) / 180)) * 360) / Math.PI)
  view.drag('look', 24, -15)
  view.fly(new Set(['KeyW']), false, 0.1)
  assert.deepEqual(initial.position, [0, 3.2, 12.8])
  const snapshot = view.snapshot()
  const restored = new SceneCamera(false, false, false, snapshot)
  same(restored.camera.position, view.camera.position)
  same(restored.camera.getWorldDirection(new Vector3()), view.camera.getWorldDirection(new Vector3()))
  view.home(false, initial)
  view.resize(1600, 900)
  same(view.camera.position, new Vector3(0, 3.2, 12.8))
  close(view.snapshot().camera.fov, 48)
  view.frame(new Box3(new Vector3(-2, -3, -1), new Vector3(4, 4, 5)))
  for (const pt of [new Vector3(-2, -3, -1), new Vector3(4, 4, 5)]) {
    pt.project(view.camera)
    assert.ok(Math.abs(pt.x) < 1 && Math.abs(pt.y) < 1)
  }
})
test('Enquadramento ortográfico de uma cena 2D guarda centro, escala e zoom', () => {
  const a = new SceneCamera(true, true, false, {
    position: [5, 2, 15],
    rotation: [0, 0, 0],
    camera: part('camera', { projection: 'orthographic', size: 8 }),
  })
  a.resize(1100, 720)
  close(a.visibleHeight, 8)
  a.zoom(0.4, 0, 0)
  a.resize(350, 640)
  close(a.visibleHeight, 3.2)
  const b = new SceneCamera(true, true, false, a.snapshot())
  b.resize(800, 600)
  same(a.camera.position, b.camera.position)
  close(b.visibleHeight, 3.2)
})

test('Vista ortográfica 3D mantém o pivô deslocado ao salvar e reabrir o projeto', () => {
  const source = new SceneCamera(false, true, false)
  source.resize(1000, 720)
  source.frame(new Box3(new Vector3(110, 6, -7), new Vector3(114, 12, -4)))
  source.drag('pan', 96, -42)
  source.drag('orbit', 120, 30)
  const p = project('Pivô', '3D')
  p.scenes[0].editorView = source.snapshot()
  const saved = validate(JSON.parse(JSON.stringify(p))).scenes[0].editorView!
  close(saved.focusDepth!, source.distance)
  const restored = new SceneCamera(false, true, false, saved)
  restored.resize(1000, 720)
  same(restored.pivot, source.pivot)
  same(restored.camera.position, source.camera.position)
  close(restored.visibleHeight, source.visibleHeight)
  source.drag('orbit', 95, -75)
  restored.drag('orbit', 95, -75)
  same(restored.camera.position, source.camera.position)
  same(restored.pivot, source.pivot)
})

test('Vista antiga ortográfica calcula a profundidade no plano da origem sem mover o olho', () => {
  const rig = new SceneCamera(false, true, false, {
    position: [100, 20, 31],
    rotation: [0, 0, 0],
    camera: part('camera', { projection: 'orthographic', size: 12 }),
  })
  same(rig.camera.position, new Vector3(100, 20, 31))
  same(rig.pivot, new Vector3(100, 20, 0))
  rig.drag('orbit', 20, 0)
  close(rig.distance, 31)
  same(rig.pivot, new Vector3(100, 20, 0))
})

const camera = (parallel = false, flat = false) => {
  const rig = new SceneCamera(flat, parallel, true)
  rig.resize(960, 540)
  return rig
}
const forward = (r: SceneCamera) => r.camera.getWorldDirection(new Vector3())
const center = (r: SceneCamera) => {
  const p = r.pivot.clone().project(r.camera)
  close(p.x, 0)
  close(p.y, 0)
}

test('Cena · F inclui instâncias e pais transformados, exclui descendentes ocultos e considera raízes vazias', () => {
  const parent = new Group(),
    child = new Group(),
    empty = new Group()
  const hidden = new Mesh(new BoxGeometry(120, 120, 120))
  const tiles = new InstancedMesh(new BoxGeometry(2, 2, 2), undefined, 2)
  tiles.setMatrixAt(0, new Matrix4().makeTranslation(1, 0, 0))
  tiles.setMatrixAt(1, new Matrix4().makeTranslation(4, 0, 0))
  hidden.visible = false
  child.add(hidden, tiles)
  parent.add(child)
  parent.position.set(2, 7, 3)
  parent.rotation.z = Math.PI / 2
  empty.position.set(-10, 9, 3)
  const bounds = selectionBounds([child, empty])
  same(bounds.min, new Vector3(-10, 7, 2))
  same(bounds.max, new Vector3(3, 12, 4))
})

test('Cena · olhar fixa o olho, orbitar fixa o pivô e deslocar move ambos', () => {
  for (const parallel of [false, true]) {
    const r = camera(parallel)
    const eye = r.camera.position.clone(),
      pivot = r.pivot.clone(),
      d = r.distance
    r.drag('look', 128, -56)
    same(r.camera.position, eye)
    assert.ok(r.pivot.distanceTo(pivot) > 1)
    close(r.distance, d)
    center(r)
    pivot.copy(r.pivot)
    r.drag('orbit', -78, 80)
    same(r.pivot, pivot)
    close(r.distance, d)
    assert.ok(eye.distanceTo(r.camera.position) > 1)
    center(r)
    eye.copy(r.camera.position)
    const before = forward(r)
    r.drag('pan', 127, -31)
    same(forward(r), before)
    same(r.pivot.clone().sub(pivot), r.camera.position.clone().sub(eye))
    const p = pivot.clone().project(r.camera)
    close(p.x * 480, 127)
    close(-p.y * 270, -31)
    center(r)
  }
})

test('Cena · voltas contínuas sem deriva, polos limitados e movimento inválido descartado', () => {
  const r = camera()
  const eye = r.camera.position.clone()
  const front = forward(r)
  const radius = r.distance
  for (let i = 0; i < 2000; ++i) r.drag('look', (2 * Math.PI) / 0.004 / 20, 0)
  same(forward(r), front)
  same(r.camera.position, eye)
  close(r.distance, radius)
  r.drag('look', Infinity, 5)
  r.drag('look', 50, NaN)
  same(forward(r), front)
  r.drag('look', 0, -100000)
  same(forward(r), new Vector3(0, 1, 0))
  r.drag('look', 0, 100000)
  same(forward(r), new Vector3(0, -1, 0))
  same(r.camera.position, eye)
})

test('Cena · voo em seis sentidos, diagonal normalizada, Shift e velocidade limitada', () => {
  const r = camera()
  r.drag('look', 502, 91)
  const right = new Vector3(1, 0, 0).applyQuaternion(r.camera.quaternion)
  const up = new Vector3(0, 1, 0)
  const f = forward(r)
  for (const [key, expected] of [
    ['W', f],
    ['S', f.clone().negate()],
    ['D', right],
    ['A', right.clone().negate()],
    ['Q', up.clone().negate()],
    ['E', up],
  ] as const) {
    const old = r.camera.position.clone()
    const pivot = r.pivot.clone()
    assert.ok(r.fly(new Set(['Key' + key]), false, 0.2))
    same(r.camera.position.clone().sub(old), expected)
    same(r.pivot.clone().sub(pivot), expected)
    same(forward(r), f)
  }
  const a = r.camera.position.clone()
  assert.equal(r.fly(new Set(['KeyW', 'KeyS']), false, 1), false)
  r.adjustSpeed(-1)
  close(r.speed, 6.25)
  same(r.camera.position, a)
  r.fly(new Set(['KeyW', 'KeyD', 'KeyE']), true, 0.5)
  close(a.distanceTo(r.camera.position), 6.25 * 3 * 0.5)
  r.adjustSpeed(1)
  close(r.speed, 5)
  r.adjustSpeed(100)
  close(r.speed, 0.05)
  r.adjustSpeed(-100)
  close(r.speed, 500)
  r.home(true)
  close(r.speed, 5)
  same(r.camera.position, new Vector3(4.2, 3.1, 8.8))
})

test('Cena · roda mantém o ponto do plano do pivô sob o cursor e inverte o zoom', () => {
  for (const parallel of [false, true]) {
    const r = camera(parallel)
    const before = r.camera.position.clone(),
      old = r.visibleHeight
    const point = r.pivot.clone().add(new Vector3(2, 1, 0).applyQuaternion(r.camera.quaternion))
    const { x, y } = point.clone().project(r.camera)
    r.zoom(0.7, x, y)
    close(r.visibleHeight, old * 0.7)
    close(point.clone().project(r.camera).x, x)
    close(point.clone().project(r.camera).y, y)
    r.zoom(1 / 0.7, x, y)
    same(r.camera.position, before)
    center(r)
  }
})

test('Cena · seis vistas exatas, polos estáveis e transição interrompível', () => {
  const r = camera()
  const d = r.distance
  const axes: Vec[] = [
    [0, 1, 0],
    [0, -1, 0],
    [0, 0, 1],
    [0, 0, -1],
    [1, 0, 0],
    [-1, 0, 0],
  ]
  for (const a of axes) {
    r.align(a, 1000)
    assert.ok(r.animate(1111))
    close(r.distance, d)
    center(r)
    assert.ok(r.animate(1200))
    assert.equal(r.animate(1201), false)
    same(forward(r), new Vector3(...a).negate())
    assert.equal(
      r.gridAxis,
      a.findIndex((v) => v !== 0),
    )
    close(r.gridLevel, 0)
    close(r.distance, d)
    center(r)
    r.drag('orbit', 1, 1)
    center(r)
  }
  r.align([0, 1, 0], 0)
  r.animate(64)
  r.drag('look', 11, -8)
  assert.equal(r.animate(300), false)
  center(r)
})

test('Cena · projeção e F durante o giro completam a vista pedida, inclusive em escalas extremas', () => {
  for (const size of [0.005, 8000])
    for (const ortho of [false, true]) {
      const r = camera(!ortho)
      r.align([1, 0, 0], 500)
      r.animate(532)
      r.projection(false, ortho)
      assert.ok(r.animate(558))
      const box = new Box3().setFromCenterAndSize(new Vector3(), new Vector3(size, size, size))
      r.frame(box)
      same(forward(r), new Vector3(-1, 0, 0))
      assert.equal(r.animate(702), false)
      const front = box.max.clone().project(r.camera)
      const back = box.min.clone().project(r.camera)
      close(front.y, 0.8)
      assert.ok(front.z > -1 && back.z < 1)
      r.home(true)
      close(r.camera.near, 0.01)
      close(r.camera.far, 5000)
    }
})

test('Cena · alternar projeção conserva o tamanho no pivô e 2D devolve a orientação anterior', () => {
  const r = camera()
  r.drag('orbit', 44, 22)
  const h = r.visibleHeight,
    f = forward(r),
    eye = r.camera.position.clone()
  const p = r.pivot.clone().add(new Vector3(3, -1, 0).applyQuaternion(r.camera.quaternion))
  const old = p.clone().project(r.camera)
  assert.ok(r.projection(false, true))
  assert.ok(r.camera instanceof OrthographicCamera)
  close(p.clone().project(r.camera).x, old.x)
  close(p.clone().project(r.camera).y, old.y)
  r.projection(true, true)
  r.drag('look', 35, -30)
  r.drag('orbit', -50, 25)
  assert.equal(r.fly(new Set(['KeyW']), true, 0.2), false)
  same(forward(r), new Vector3(0, 0, -1))
  r.projection(false, false)
  same(forward(r), f)
  close(r.visibleHeight, h)
  same(r.camera.position, eye)
  center(r)
})

test('Cena · F enquadra todos os cantos em painéis estreitos e largos, luzes e objetos vazios', () => {
  for (const flat of [false, true])
    for (const parallel of [false, true]) {
      for (const [w, h] of [
        [1140, 360],
        [213, 852],
        [854, 480],
      ]) {
        const r = camera(parallel, flat)
        r.resize(w, h)
        r.drag('look', -140, 28)
        const before = forward(r)
        const bounds = new Box3(new Vector3(-23, 4, 8), new Vector3(-6, 13, 17))
        r.frame(bounds)
        same(r.pivot, bounds.getCenter(new Vector3()))
        same(forward(r), before)
        center(r)
        let maximum = 0
        for (const x of [-23, -6])
          for (const y of [4, 13])
            for (const z of [8, 17]) {
              const p = new Vector3(x, y, z).project(r.camera)
              assert.ok(Math.abs(p.z) < 1)
              maximum = Math.max(maximum, Math.abs(p.x), Math.abs(p.y))
            }
        close(maximum, 0.8)
        const empty = new Vector3(-12, 53, 69)
        r.frame(new Box3(empty, empty))
        same(r.pivot, empty)
        center(r)
        assert.ok(r.visibleHeight >= 1.99)
        r.frame(new Box3())
        same(r.pivot, empty)
      }
    }
})
