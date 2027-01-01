// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { entity, instantiate, project } from '../engine/model'
import { History } from '../editor/history'
import { pickKeys } from '../editor/selection'

test('Web · cliques distintos, escolha repetida e ramo de refazer', async () => {
  const { first, ids, history, expect } = setup()
  const [a, b, c] = ids
  const pick = async (id: string) => history.select(id, [id], id, true)
  history.select(a)
  await pick(b)
  await pick(b)
  await pick(c)
  history.undo()
  expect(first.id, [b], b)
  history.undo()
  expect(first.id, [a], a)
  assert.ok(!history.undoable)
  history.redo()
  expect(first.id, [b], b)
  history.redo()
  expect(first.id, [c], c)
  history.undo()
  history.undo()
  await pick(c)
  history.redo()
  expect(first.id, [b], b)
  assert.ok(!history.dirty)
})

test('Web · mudanças síncronas são um gesto e retornar à origem não cria etapa', async () => {
  const { first, ids, history, expect } = setup()
  const [a, b, c] = ids
  history.select(a)
  history.select(b, [b], b, true)
  history.select(a, [a], a, true)
  await Promise.resolve()
  assert.ok(!history.undoable)
  history.select(b, [b], b, true)
  history.select(c, [c], c, true)
  history.undo()
  expect(first.id, [a], a)
  assert.ok(!history.undoable)
  history.redo()
  expect(first.id, [c], c)
})

test('Web · separar o último clique manual de uma edição em grupo sem clonar o projeto', () => {
  const { first, ids, history, expect } = setup()
  const [a, b, c] = ids
  history.select(c, [a, b, c], a)
  const initial = history.p
  history.edit((scene) => {
    for (const item of scene.entities.slice(0, 3)) item.position[0] = 7
  })
  const edited = history.p
  history.saved = edited
  history.select('', [], '', true)
  history.select(b, [b], b, true)
  history.undo()
  expect(first.id, [a, b, c], c, a)
  assert.equal(history.p, edited)
  assert.ok(!history.dirty)
  history.undo()
  expect(first.id, [a, b, c], c, a)
  assert.equal(history.p, initial)
  assert.ok(history.dirty)
  assert.ok(!history.undoable)
  history.redo()
  expect(first.id, [a, b, c], c, a)
  assert.equal(history.p, edited)
  history.redo()
  expect(first.id, [b], b)
  assert.equal(history.p, edited)
  assert.ok(!history.redoable)
})

function setup() {
  const p = project('Histórico', '3D')
  const first = p.scenes[0]
  first.entities = ['A', 'B', 'C', 'D'].map((name) => entity(name))
  first.camera = ''
  const second = { ...structuredClone(first), id: 'second', name: 'Segunda' }
  p.scenes.push(second)
  const ids = first.entities.map((e) => e.id)
  const history = new History(p)
  function expect(scene: string, keys: string[], active = '', anchor = active) {
    assert.equal(history.scene.id, scene)
    assert.deepEqual(history.page.keys, keys)
    assert.equal(history.page.selection, active)
    assert.equal(history.page.anchor, anchor)
    assert.equal(history.selected?.id ?? '', active)
  }
  return { first, second, ids, history, expect }
}

test('Web · desfazer mantém um filho ativo mesmo quando o pai está selecionado', () => {
  const { first, ids, history, expect } = setup()
  const [a, b, c] = ids
  first.entities[2].parent = a
  history.select(c, [c, b, a], a)
  history.edit((scene) => {
    scene.entities[0].position[0] = 11
  })
  history.select(b, [b], b, true)
  history.undo()
  expect(first.id, [c, b, a], c, a)
  assert.equal(history.scene.entities[0].position[0], 11)
  history.undo()
  expect(first.id, [c, b, a], c, a)
  assert.equal(history.scene.entities[0].position[0], 0)
  history.redo()
  history.redo()
  expect(first.id, [b], b)
})

test('Web · seleção e âncora por cena ao desfazer e refazer, mesmo com IDs iguais', () => {
  const { first, second, ids, history, expect } = setup()
  const [a, b, c, d] = ids
  const reversed = pickKeys([d], d, b, { range: ids })
  history.select(a)
  history.select(b, reversed.keys, reversed.anchor)
  assert.ok(!history.undoable)
  history.edit((scene) => {
    scene.entities[0].name = 'Primeira'
  })
  // Uma ferramenta pode reutilizar a lista depois de selecionar.
  reversed.keys.length = 0
  history.open(second.id)
  history.select(d, [a, c, d], a)
  history.edit((scene) => {
    scene.entities[1].name = 'Segunda'
  })
  history.undo()
  expect(second.id, [a, c, d], d, a)
  history.undo()
  expect(first.id, [d, c, b], b, d)
  assert.deepEqual(pickKeys(history.page.keys, history.page.anchor, c, { range: ids }).keys, [d, c])
  assert.ok(!history.undoable)
  history.redo()
  expect(second.id, [a, c, d], d, a)
  history.redo()
  expect(second.id, [a, c, d], d, a)
  assert.ok(!history.redoable)
})

test('Web · duplicar, excluir e desfazer as duas operações restaura os dois conjuntos em ordem', () => {
  const { first, ids, history, expect } = setup()
  const order = [ids[2], ids[0], ids[3]]
  history.select(ids[3], order, ids[2])
  const copies = instantiate(order.map((id) => first.entities.find((o) => o.id === id)!))
  const copied = copies.map((o) => o.id)
  history.edit((scene) => {
    scene.entities.push(...copies)
  })
  history.select(copied[2], copied, copied[0])
  history.edit((scene) => {
    scene.entities = scene.entities.filter((o) => !copied.includes(o.id))
  })
  history.select('')
  expect(first.id, [])
  history.undo()
  expect(first.id, copied, copied[2], copied[0])
  history.undo()
  expect(first.id, order, order[2], order[0])
  assert.ok(!history.undoable)
  history.redo()
  expect(first.id, copied, copied[2], copied[0])
  history.redo()
  expect(first.id, [])
  assert.ok(!history.redoable)
})

test('Web · remover parte da seleção conserva o ativo e a âncora de Shift que ainda existem', () => {
  const { first, ids, history, expect } = setup()
  const [a, b, c, d] = ids
  history.select(d, [a, b, c, d], a)
  history.edit((scene) => {
    scene.entities.splice(1, 1)
  })
  expect(first.id, [a, c, d], d, a)
  history.undo()
  expect(first.id, [a, b, c, d], d, a)
  history.redo()
  expect(first.id, [a, c, d], d, a)
  history.edit((scene) => {
    scene.entities.splice(0, 1)
  })
  expect(first.id, [c, d], d, d)
  history.undo()
  expect(first.id, [a, c, d], d, a)
})
