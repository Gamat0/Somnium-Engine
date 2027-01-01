// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { test } from 'node:test'
import { unzipSync } from 'fflate'
import { runEditorTool } from './managed'
import { createList, createObject } from '../editor/catalog'
import { History } from '../editor/history'
import { ToolQueue, applyChanges, componentRequest, positionRequest } from '../editor/scene-tools'
import type { Catalog, ToolResult } from '../editor/scene-tools'
import { defaults, entity, part, project, shapes, validate, vec } from '../engine/model'
import type { Component } from '../engine/model'

test('Editor C# · DLL isolada do Player e catálogo completo nos dois modos', () => {
  const assembly = 'Somnium.Editor.dll'
  const filter = ({ name }: { name: string }) => name === assembly
  const archive = (file: string) => unzipSync(readFileSync(file), { filter })[assembly]
  assert.ok(archive('engine/compiler.bin')?.length)
  assert.equal(archive('engine/runtime.bin'), undefined)
  const catalog = runEditorTool<Catalog>('catalog', shapes)
  for (const mode of ['2D', '3D'] as const) {
    const p = project('Catálogo', mode)
    const types = Object.values(createList).flat()
    assert.deepEqual(Object.keys(catalog[mode]).sort(), [...types].sort())
    const items = types.map((type) => createObject(type, mode, undefined, catalog))
    p.scenes[0].entities.push(...items)
    validate(p)
    const player = items.find((o) => o.controller)!
    assert.equal(player.controller!.mode, mode === '2D' ? 'top' : 'walk')
    assert.equal(player.collider!.gravity, mode === '2D' ? 0 : 1)
    player.position[0] = 99
    assert.equal(createObject('player', mode, undefined, catalog).position[0], 0)
    assert.equal(items.find((o) => o.ui?.type === 'button')?.rules?.[0].when, 'click')
  }
})

test('Editor C# · componentes em lote preservam personalizações e histórico', () => {
  const p = project('Componentes', '3D')
  const sc = p.scenes[0]
  const a = entity('A', { collider: part('collider', { mass: 8, velocity: [2, 3, 4] }) })
  const b = entity('B', { tag: 'inimigo' })
  sc.entities = [a, b]
  sc.camera = ''
  const history = new History(p)
  const ids = new Set([a.id, b.id])
  function add(key: Component) {
    const request = componentRequest(history.scene, key, ids)
    const result = runEditorTool<ToolResult>('component', request)
    history.edit((s) => applyChanges(s, result))
  }
  add('controller')
  assert.equal(history.scene.entities[0].collider?.mass, 8)
  assert.deepEqual(history.scene.entities[0].collider?.velocity, [2, 3, 4])
  assert.equal(history.scene.entities[0].tag, 'player')
  assert.equal(history.scene.entities[1].tag, 'inimigo')
  assert.equal(history.scene.entities[1].collider?.type, 'dynamic')
  assert.equal(history.scene.entities[1].controller?.mode, 'walk')
  history.undo()
  assert.equal(history.p, p)
  history.redo()
  for (const key of Object.keys(defaults()) as Component[]) add(key)
  assert.equal(history.scene.camera, a.id)
  assert.equal(history.scene.entities[1].mesh?.shape, 'terrain')
  assert.equal(history.scene.entities[1].rules?.[0].when, 'interact')
  validate(history.p)
})

test('Editor C# · comandos consecutivos preservam a ordem e rejeitam respostas antigas', async () => {
  const history = new History(project('Fila', '2D'))
  const queue = new ToolQueue()
  const id = history.scene.entities[0].id
  const add = (key: Component) =>
    queue.run(history, async (scene) =>
      runEditorTool<ToolResult>('component', componentRequest(scene, key, new Set([id]))),
    )
  const both = Promise.all([add('collider'), add('rules')])
  assert.ok(queue.busy)
  await both
  assert.ok(!queue.busy)
  assert.ok(history.scene.entities[0].collider)
  assert.ok(history.scene.entities[0].rules?.length)
  history.undo()
  assert.ok(history.scene.entities[0].collider)
  assert.equal(history.scene.entities[0].rules, undefined)
  const pending = add('rules')
  history.edit((s) => {
    s.entities[0].name = 'Outra revisão'
  })
  await assert.rejects(pending, /cena mudou/)
  assert.ok(!queue.busy)
  assert.equal(history.scene.entities[0].rules, undefined)
  assert.equal(history.scene.entities[0].name, 'Outra revisão')
})

test('Editor C# · distribuição estável, último objeto como referência e bloqueios', () => {
  const p = project('Posições', '2D')
  const scene = p.scenes[0]
  const objects = (scene.entities = [9, -3, 1, 1].map((x, i) =>
    entity('Peça ' + i, { position: vec(x, i, 0) }),
  ))
  const execute = (command: string, axis: number) =>
    applyChanges(scene, runEditorTool<ToolResult>(command, positionRequest(objects, axis)))
  execute('distribute', 0)
  assert.deepEqual(
    objects.map((o) => o.position[0]),
    [9, -3, 1, 5],
  )
  execute('align', 1)
  assert.deepEqual(
    objects.map((o) => o.position[1]),
    [3, 3, 3, 3],
  )
  objects[0].locked = true
  assert.throws(() => execute('align', 0), /desbloqueados/)
  objects[0].locked = false
  objects[1].parent = objects[0].id
  assert.throws(() => execute('align', 0), /mesmo pai/)
  assert.deepEqual(
    objects.map((o) => o.position[0]),
    [9, -3, 1, 5],
  )
})
