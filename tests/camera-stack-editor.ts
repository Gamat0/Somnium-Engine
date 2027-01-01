// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import { strFromU8, unzlibSync } from 'fflate'
import { pack } from '../engine/export'
import { createMaterial } from '../engine/materials'
import { editScreenPass, passWarning } from '../editor/screen-passes'
import type { ScreenEdit } from '../editor/screen-passes'
import assert from 'node:assert/strict'
import {
  activeBaseCamera,
  clone,
  entity,
  isBaseCamera,
  part,
  problems,
  project,
  validate,
} from '../engine/model'
import { cameraType, canCreateOverlay, newOverlay, setStack } from '../editor/camera-stack'
import { capturePrefab, cleanLinks, copyObjects, insertPrefab, restorePrefab } from '../editor/prefab-ops'
import { History } from '../editor/history'

test('Pilhas · arquivos antigos, câmera desativada e hierarquia da Base substituta', () => {
  const p = validate(project('Câmeras', '3D'))
  const s = p.scenes[0]
  const [base] = s.entities
  assert.equal(base.camera?.renderType, undefined)
  assert.equal(activeBaseCamera(s), base)
  const first = newOverlay(s, s.camera)!
  const overlay = s.entities.find((o) => o.id === first)!
  assert.equal(overlay.parent, base.id)
  assert.deepEqual(overlay.position, [0, 0, 0])
  assert.equal(overlay.camera?.projection, base.camera?.projection)
  assert.equal(overlay.camera?.cullingMask, 0)
  assert.equal(overlay.camera?.clearDepth, true)
  assert.equal(newOverlay(s, first), undefined)
  const holder = entity('Suporte', { active: false })
  const second = entity('Segunda', { parent: holder.id, camera: part('camera') })
  s.entities.push(holder, second)
  base.camera!.enabled = false
  assert.equal(base.active, true)
  assert.equal(activeBaseCamera(s), undefined)
  assert.ok(problems(p).some((x) => x.includes('câmera ativa')))
  holder.active = true
  assert.equal(activeBaseCamera(s), second)
  assert.equal(s.camera, base.id)
  base.camera!.enabled = true
  assert.equal(activeBaseCamera(s), base)
  assert.deepEqual(problems(p), [])
})

test('Pilhas · edição, limite de oito e desfazer a mudança de tipo em várias Bases', () => {
  const h = new History(project('Câmeras', '2D'))
  const owner = h.scene.camera
  const other = entity('Outra', { camera: part('camera') })
  h.edit((s) => {
    s.entities.push(other)
    cameraType(s, owner, true)
    assert.ok(isBaseCamera(s.entities[0]))
    for (let n = 0; n < 8; n++) assert.ok(newOverlay(s, owner))
    assert.equal(canCreateOverlay(s, s.entities[0]), false)
    assert.equal(newOverlay(s, owner), undefined)
  })
  const stack = () => h.scene.entities[0].camera!.cameraStack!
  const ids = [...stack()].reverse()
  const id = ids[0]
  h.edit((s) => {
    setStack(s, owner, ids)
    setStack(s, other.id, [id])
    setStack(s, owner, [owner])
    setStack(s, owner, [id, id])
    setStack(s, owner, ['ausente'])
    setStack(s, id, [ids[1]])
    cameraType(s, other.id, true)
  })
  assert.deepEqual(stack(), ids)
  assert.ok(isBaseCamera(h.scene.entities[1]))
  h.edit((s) => cameraType(s, id, false))
  assert.deepEqual(stack(), ids.slice(1))
  assert.deepEqual(h.scene.entities[1].camera?.cameraStack, [])
  h.undo()
  assert.deepEqual(stack(), ids)
  assert.deepEqual(h.scene.entities[1].camera?.cameraStack, [id])
  h.redo()
  assert.deepEqual(stack(), ids.slice(1))
  h.edit((s, p) => {
    const removed = new Set([ids[1]])
    s.entities = s.entities.filter((o) => !removed.has(o.id))
    cleanLinks(p, s, removed)
  })
  assert.deepEqual(stack(), ids.slice(2))
  h.undo()
  assert.deepEqual(stack(), ids.slice(1))
  assert.deepEqual(problems(validate(h.p)), [])
})

test('Pilhas · rejeitar vínculos inválidos no arquivo e na verificação de jogo', () => {
  const p = project('Câmeras', '3D')
  const s = p.scenes[0]
  const first = newOverlay(s, s.camera)!
  const other = newOverlay(s, s.camera)!
  const invalid = () => {
    assert.throws(() => validate(p))
    assert.ok(problems(p).length)
  }
  const base = s.entities[0]
  for (const stack of [[s.camera], [s.entities[1].id], [first, first], ['ausente'], Array(9).fill(first)]) {
    base.camera!.cameraStack = stack
    invalid()
  }
  base.camera!.cameraStack = [first]
  const front = s.entities.find((o) => o.id === first)!
  front.camera!.cameraStack = [other]
  invalid()
  delete front.camera!.cameraStack
  s.camera = other
  invalid()
  s.camera = base.id
  front.camera!.clearDepth = false
  front.camera!.enabled = false
  assert.deepEqual(validate(p).scenes[0].entities.find((o) => o.id === first)?.camera, front.camera)
})

test('Pilhas · remapear cópias, prefabs e vínculos externos da instância', () => {
  const p = project('Câmeras', '2D')
  const s = p.scenes[0]
  const [base] = s.entities
  const child = newOverlay(s, base.id)!
  const outside = entity('Externa', { camera: part('camera', { renderType: 'overlay' }) })
  s.entities.push(outside)
  setStack(s, base.id, [outside.id, child])
  const branch = [base, s.entities[1]]
  const local = copyObjects(p, branch)
  assert.deepEqual(local[0].camera?.cameraStack, [outside.id, local[1].id])
  const distant = copyObjects(
    p,
    branch,
    s.entities.map((o) => o.id),
  )
  assert.deepEqual(distant[0].camera?.cameraStack, [distant[1].id])

  const model = capturePrefab(p, s, base)
  p.prefabs = model.prefabs!
  p.scenes = model.scenes
  const file = model.file
  assert.deepEqual(file.entities[0].camera?.cameraStack, [file.entities[1].id])
  const inserted = insertPrefab(p, file)
  assert.deepEqual(inserted[0].camera?.cameraStack, [inserted[1].id])
  p.scenes[0].entities.push(...inserted)
  const applied = restorePrefab(p, file)
  assert.deepEqual(applied.scenes[0].entities.find((o) => o.id === base.id)?.camera?.cameraStack, [
    outside.id,
    child,
  ])
  assert.deepEqual(problems(validate({ ...p, scenes: applied.scenes })), [])
  const another = entity('Base externa', { camera: part('camera', { cameraStack: [child] }) })
  p.scenes[0].entities.push(another)
  const changed = clone(file)
  changed.entities[0].camera!.cameraStack = []
  changed.entities[1].camera!.renderType = 'base'
  assert.throws(() => restorePrefab(p, changed), /sobreposição/)
})

test('Passes de tela · criar exemplo, reordenar, ajustar e desfazer sem criar materiais órfãos', () => {
  const p = project('Passes', '3D')
  p.scenes[0].entities[0].camera!.postProcessing = false
  const h = new History(p)
  const camera = () => h.scene.entities[0].camera!
  const change = (edit: ScreenEdit) => h.edit((s, p) => editScreenPass(s, p, s.camera, edit))
  change({ op: 'gray' })
  assert.equal(camera().postProcessing, true)
  assert.equal(camera().screenPasses?.[0].intensity, 1)
  assert.equal(h.p.materials[0].graph?.nodes[1].op, 'gray')
  h.undo()
  assert.equal(h.p.materials.length, 0)
  assert.equal(camera().screenPasses, undefined)
  assert.equal(camera().postProcessing, false)
  h.redo()
  change({ op: 'gray' })
  const [first, second] = h.p.materials
  assert.notEqual(first.name, second.name)
  change({ op: 'add', material: first.id })
  change({ op: 'add', material: second.id })
  change({ op: 'gray' })
  assert.equal(h.p.materials.length, 2)
  assert.equal(camera().screenPasses?.length, 4)
  change({ op: 'set', index: 1, patch: { enabled: false, intensity: 0.25 } })
  change({ op: 'set', index: 1, patch: { intensity: 1.2 } })
  change({ op: 'move', index: 1, by: -1 })
  assert.deepEqual(camera().screenPasses?.[0], { material: second.id, intensity: 0.25, enabled: false })
  change({ op: 'remove', index: 1 })
  change({ op: 'set', index: 1, patch: { material: second.id } })
  assert.deepEqual(
    camera().screenPasses?.map((x) => x.material),
    [second.id, second.id, second.id],
  )
  assert.deepEqual(problems(validate(h.p)), [])
})

test('Passes de tela · ignorar materiais sem grafo, permitir correção e limitar intensidade e quantidade', () => {
  const p = project('Avisos', '3D')
  const s = p.scenes[0]
  const camera = s.entities[0].camera!
  const child = newOverlay(s, s.camera)!
  editScreenPass(s, p, child, { op: 'gray' })
  assert.equal(p.materials.length, 0)
  const m = createMaterial(p, part('mesh'), 'Sem grafo')
  editScreenPass(s, p, s.camera, { op: 'add', material: m.id })
  assert.equal(camera.screenPasses, undefined)
  assert.match(passWarning(m), /sem grafo/)
  assert.match(passWarning(undefined), /ausente/)
  camera.screenPasses = [{ material: m.id }, { material: 'ausente' }]
  assert.deepEqual(problems(validate(p)), [])
  assert.equal(camera.screenPasses[1].enabled, undefined)
  camera.screenPasses = [{ material: m.id, intensity: 1.01 }]
  assert.throws(() => validate(p))
  camera.screenPasses = Array(5).fill({ material: m.id })
  assert.throws(() => validate(p))
})

test('Passes de tela · exportar grafos e imagens de câmera em cena e em prefab sem instâncias', () => {
  const p = project('Exportação', '3D')
  const s = p.scenes[0]
  editScreenPass(s, p, s.camera, { op: 'gray' })
  editScreenPass(s, p, s.camera, { op: 'gray' })
  const [one, two] = p.materials
  p.assets.push({ id: 'imagem', kind: 'image', name: 'Textura', data: 'data:image/png;base64,AA==' })
  two.normalMap = 'imagem'
  createMaterial(p, part('mesh'), 'Sem uso')
  editScreenPass(s, p, s.camera, { op: 'remove', index: 1 })
  p.prefabs.push({
    id: 'camera',
    name: 'Câmera',
    entities: [
      entity('Câmera', { camera: part('camera', { screenPasses: [{ material: two.id, enabled: false }] }) }),
    ],
  })
  const game = validate(JSON.parse(strFromU8(unzlibSync(Buffer.from(pack(p), 'base64')))))
  assert.deepEqual(
    game.materials.map((m) => m.id),
    [one.id, two.id],
  )
  assert.equal(game.materials[1].graph?.nodes[1].op, 'gray')
  assert.equal(game.assets[0].id, 'imagem')
  assert.equal(game.prefabs[0].entities[0].camera?.screenPasses?.[0].material, two.id)
  assert.equal(p.materials.length, 3)
  assert.deepEqual(problems(game), [])
})
