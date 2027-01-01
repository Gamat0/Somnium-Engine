// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { test } from 'node:test'
import { entity, part, project, validate, vec } from '../engine/model'
import { world } from './managed'

test('C# · exemplos do guia entregam um evento por toque e reaproveitam a mesma cópia', () => {
  const guide = readFileSync('docs/Eventos-e-reuso-Windows.md', 'utf8')
  const p = project('Marcadores', '3D')
  p.scripts = [...guide.matchAll(/^```csharp\r?\n([\s\S]*?)^```/gm)].map(([, code]) => {
    const id = /public class (\w+)/.exec(code)![1]
    return { id, name: id + '.cs', code }
  })
  assert.deepEqual(
    p.scripts.map((s) => s.id),
    ['Contador', 'Marcador'],
  )
  const model = entity('Modelo', { active: false, mesh: part('mesh') })
  const owner = entity('Controle', {
    position: vec(1, 2, 3),
    components: [
      { id: 'contador', enabled: true, script: 'Contador', values: {} },
      { id: 'marcador', enabled: true, script: 'Marcador', values: { modelo: model.id } },
    ],
  })
  p.scenes[0].entities.push(model, owner)
  const events: string[] = []
  const w = world(validate(p), p.start, {
    sound() {},
    stopSound() {},
    log(message, error) {
      if (error || message.includes('Toques ')) events.push(message.split(' · ').at(-1)!)
    },
  })
  try {
    let first = ''
    for (let i = 1; i <= 3; i++) {
      w.input.press('Space')
      w.step()
      w.step()
      const copy = w.find('Modelo(Clone)')!
      assert.ok(copy.active)
      assert.deepEqual(copy.position, owner.position)
      if (i === 1) first = copy.id
      assert.equal(copy.id, first)
      w.input.release('Space')
      w.step()
      assert.equal(w.find(first)?.active, false)
      assert.equal(w.find(model.id)?.active, false)
    }
    assert.deepEqual(events, ['Toques 1', 'Toques 2', 'Toques 3'])
  } finally {
    w.dispose()
  }
})
