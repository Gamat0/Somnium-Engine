// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { ScriptCursor } from '../engine/cursor'
import { project, validate } from '../engine/model'
import { world } from './managed'

test('Cursor · modo solicitado, retorno da janela e Esc não entram em disputa', () => {
  const cursor = new ScriptCursor(1)
  assert.equal(cursor.mode, null)
  assert.equal(cursor.take(), undefined)
  assert.equal(cursor.effectiveMode, 1)
  cursor.call('cursorSetVisible', '', 0, 0, 0)
  assert.deepEqual(cursor.take(), { mode: null, visible: false, shape: null })
  cursor.call('cursorSetLock', '', 1, 0, 0)
  assert.equal(cursor.take()?.mode, 1)
  cursor.report(0)
  assert.equal(cursor.call('cursorLock', '', 0, 0, 0), '0')
  cursor.call('cursorSetLock', '', 1, 0, 0)
  assert.equal(cursor.take(), undefined)
  cursor.call('cursorSetLock', '', 2, 0, 0)
  assert.equal(cursor.effectiveMode, 2)
  cursor.report(5)
  assert.equal(cursor.effectiveMode, 2)
  cursor.reset()
  assert.equal(cursor.take(), null)
  assert.equal(cursor.effectiveMode, 1)
  assert.equal(cursor.visible, true)
})

test('Cursor · um pacote de imagem por alteração, sem aceitar pixels, ponto ou modo inválidos', () => {
  const cursor = new ScriptCursor()
  const rgba = btoa(String.fromCharCode(50, 70, 130, 255))
  const shape = (encoded: string, w: number, h: number, z: number) =>
    cursor.call('cursorSetShape', encoded, w, h, z)
  shape(rgba, 1, 1, 65536)
  const first = cursor.take()
  assert.ok(first?.shape?.software)
  const display = new ScriptCursor()
  display.receive(first)
  display.report(2)
  display.receive(undefined)
  assert.equal(display.shape?.rgba, rgba)
  assert.equal(display.effectiveMode, 2)
  shape(rgba, 1, 1, 65536)
  shape(rgba, 1, 1, 1)
  shape(rgba, 1, 1, 256)
  shape(rgba, 1, 1, 131072)
  shape(rgba, 1.1, 1, 0)
  shape('!!!!!!!!', 1, 1, 0)
  shape(btoa('x'.repeat(65 * 4)), 65, 1, 0)
  cursor.call('cursorSetLock', '', -1, 0, 0)
  assert.equal(cursor.take(), undefined)
  assert.equal(cursor.shape?.rgba, rgba)
  shape('', 0, 0, 0)
  assert.equal(cursor.take()?.shape, null)
  display.receive(null)
  assert.equal(display.shape, null)
})

test('Cursor · os exemplos do manual compilam e rodam no mesmo ambiente dos jogos', () => {
  const guide = readFileSync('docs/Cursor-CSharp-Windows.md', 'utf8')
  const examples = [...guide.matchAll(/```csharp\r?\n([\s\S]*?)```/g)].map((match) => match[1])
  assert.equal(examples.length, 2)
  for (const [i, code] of examples.entries()) {
    const p = project('Cursor', '2D')
    p.scripts = [{ id: 'controle', name: i === 0 ? 'MouseDoJogo.cs' : 'Mira.cs', code }]
    p.scenes[0].entities[0].components = [{ id: 'teste', script: 'controle', enabled: true, values: {} }]
    const w = world(validate(p))
    try {
      w.step()
      assert.equal(w.cursor.mode, i === 0 ? 1 : 2)
      assert.equal(w.cursor.visible, i !== 0)
      if (i === 1) {
        assert.equal(w.cursor.shape?.width, 17)
        assert.equal(w.cursor.shape?.hotY, 8)
      }
      w.input.press(i === 0 ? 'KeyM' : 'KeyR')
      w.step()
      assert.equal(w.cursor.visible, true)
      assert.equal(w.cursor.shape, null)
      if (i === 0) assert.equal(w.cursor.mode, 0)
    } finally {
      w.dispose()
    }
  }
})
