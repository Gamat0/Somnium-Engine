// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { project, validate, problems, clone } from '../engine/model'
import { lookout } from '../editor/lookout'
import { world } from './managed'

test('Mirante do Sol · engrenagens, travessia, queda, retorno e dois percursos', () => {
  const original = lookout(project('Mirante do Sol', '3D', 'lookout'))
  const p = validate(JSON.parse(JSON.stringify(original)))
  assert.deepEqual(p, original)
  assert.deepEqual(problems(p), [])
  const before = clone(p)
  const logs: string[] = []
  const w = world(p, p.start, {
    sound() {},
    stopSound() {},
    log(text, error) {
      if (error) logs.push(text)
    },
  })
  const steps = (count: number) => {
    for (let i = 0; i < count; i++) w.step()
  }
  const key = (code: string, count = 1) => {
    w.input.press('Key' + code)
    steps(count)
    w.input.release('Key' + code)
  }
  function use(name: string) {
    assert.equal(w.aim(3)?.entity.name, name)
    key('E')
  }
  function finish() {
    use('Astrolábio')
    assert.equal(w.score, 3)
    assert.equal(w.find('Aurora')!.active, true)
    steps(70)
    assert.equal(w.status, 'playing')
    assert.ok(w.variables.get('luz')! > 0 && w.variables.get('luz')! < 100)
    steps(80)
    assert.equal(w.variables.get('luz'), 100)
    assert.equal(w.status, 'won')
    assert.equal(w.result, w.label('@fim'))
  }
  const west = 'Relógio oeste',
    east = 'Relógio leste',
    bridge = 'Ponte das marés'
  try {
    // O percurso direto não exige girar a câmera.
    key('A', 60)
    key('W', 70)
    steps(4)
    assert.equal(w.find('Interação')!.active, true)
    use(west)
    assert.equal(w.find('Visor oeste')!.ui!.text, '@oeste1')
    assert.equal(w.find('Visor leste')!.ui!.text, '@leste2')
    use(west)
    use(west)
    assert.equal(w.score, 0)
    key('D', 120)
    use(east)
    assert.equal(w.score, 2)
    assert.ok(w.find(bridge)!.position[1] < 0)
    key('A', 60)
    key('W', 189)
    assert.equal(w.find(bridge)!.position[1], 0)
    finish()

    w.language = 'en'
    w.restart()
    assert.equal(w.find('Aurora')!.active, false)
    assert.equal(w.score, 0)
    assert.ok(w.find(bridge)!.position[1] < -3)
    key('H')
    assert.equal(w.variables.get('oeste'), 3)
    assert.equal(w.variables.get('leste'), 1)
    assert.equal(w.find('Objetivo')!.ui!.text, '@dica')
    key('D', 60)
    key('W', 70)
    // Um giro a mais dá a volta no contador. Não há estado insolúvel.
    use(east)
    use(east)
    assert.equal(w.variables.get('leste'), 3)
    for (let i = 0; i < 3; i++) use(east)
    assert.equal(w.variables.get('leste'), 0)
    key('A', 60)
    key('W', 78)
    steps(60)
    assert.ok(Math.abs(w.player!.position[2] - 10.2) < 0.01)
    assert.equal(w.variables.get('leste'), 0)
    assert.equal(w.message, w.label('@volta'))
    key('A', 60)
    key('W', 70)
    use(west)
    use(west)
    use(west)
    use(west)
    assert.equal(w.score, 2)
    key('D', 60)
    key('W', 189)
    finish()
    assert.match(w.result, /beacon/)
    assert.deepEqual(logs, [])
    assert.deepEqual(p, before)
  } finally {
    w.dispose()
  }
})
