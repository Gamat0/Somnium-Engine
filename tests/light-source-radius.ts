// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { entity, instantiate, part, project, validate } from '../engine/model'

test('Luz HDRP · raio opcional distingue zero, ausência e valores explícitos na cena e no prefab', () => {
  const p = project('Luzes', '3D')
  const objects = [undefined, 0, 0.0001, 0.025, 0.75, 1000].map((value, i) => {
    const light = part('light', { type: i % 2 ? 'point' : 'spot' })
    if (value !== undefined) light.sourceRadius = value
    return entity('Fonte ' + i, { light })
  })
  p.scenes[0].entities.push(...objects)
  const [root, ...children] = instantiate(objects)
  for (const child of children) child.parent = root.id
  p.prefabs.push({ id: 'fontes', name: 'Fontes', entities: [root, ...children] })
  const saved = validate(JSON.parse(JSON.stringify(validate(p))))
  const lamps = saved.scenes[0].entities.slice(-objects.length)
  const copies = instantiate(saved.prefabs[0].entities)
  for (const list of [lamps, copies]) {
    assert.equal(Object.hasOwn(list[0].light!, 'sourceRadius'), false)
    assert.deepEqual(list.map((o) => o.light), objects.map((o) => o.light))
  }
})

test('Luz HDRP · raio da fonte aceita somente números finitos de 0 a 1.000 metros', () => {
  const p = project('Validação', '3D')
  const lamp = entity('Fonte', { light: part('light') })
  p.scenes[0].entities.push(lamp)
  for (const sourceRadius of [-0.001, 1000.001, NaN, Infinity, -Infinity, '0.025', null, true]) {
    Object.assign(lamp.light!, { sourceRadius })
    assert.throws(() => validate(p), /light\.sourceRadius/)
  }
})
