// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { STEP } from '../engine/input'
import { project, problems, validate } from '../engine/model'
import { tides } from '../editor/tides'
import { world } from './managed'

test('Jardim das Marés · travessia, retorno, farol e reinício por entrada real', () => {
  const p = tides(project('Jardim das Marés', '2D', 'tides'))
  const original = JSON.stringify(p)
  assert.deepEqual(validate(JSON.parse(original)), p)
  assert.deepEqual(problems(p), [])
  const logs: string[] = []
  const w = world(p, p.start, {
    log(s, err) {
      if (err) logs.push(s)
    },
    sound() {},
    stopSound() {},
  })
  const steps = (n: number) => {
    for (let i = 0; i < n; i++) w.step()
  }
  const land = (x: number) => {
    const dx = x - w.player!.position[0]
    const code = dx > 0 ? 'KeyD' : 'KeyA'
    w.input.press('Space')
    w.input.press(code)
    steps(Math.round(Math.abs(dx) / w.player!.controller!.speed / STEP))
    w.input.release(code)
    w.input.release('Space')
    steps(24)
    assert.deepEqual(logs, [])
  }
  try {
    steps(24)
    land(-2.3)
    assert.equal(w.score, 1)
    land(1.8)
    assert.equal(w.score, 2)
    assert.equal(w.find('Sinal 1')!.active, true)
    w.input.press('ArrowRight')
    steps(26)
    w.input.release('ArrowRight')
    steps(65)
    assert.ok(Math.abs(w.player!.position[0] - 1.8) < 0.03)
    assert.equal(w.score, 2)
    land(5.9)
    land(10)
    assert.equal(w.find('Sinal 2')!.active, true)
    land(14.1)
    assert.equal(w.score, 5)
    assert.equal(w.find('Facho')!.active, true)
    land(18.2)
    assert.equal(w.status, 'won')
    assert.equal(w.result, 'O farol voltou a brilhar!')
    w.restart()
    steps(20)
    assert.equal(w.score, 0)
    assert.equal(w.find('Sinal 1')!.active, false)
    assert.equal(w.find('Facho')!.active, false)
    assert.equal(w.status, 'playing')
    // Salte sobre a terceira pérola e volte pelo mesmo caminho após o aviso.
    w.language = 'en'
    land(-2.3)
    land(1.8)
    w.input.press('ArrowRight')
    steps(14)
    w.input.release('ArrowRight')
    land(6.95)
    assert.equal(w.score, 2)
    land(10)
    land(14.1)
    land(18.2)
    assert.equal(w.status, 'playing')
    assert.equal(w.score, 4)
    assert.equal(w.message, w.label('@ultima'))
    land(14.1)
    land(10)
    land(5.9)
    assert.equal(w.score, 5)
    assert.equal(w.player!.mesh!.spriteFlip, 1)
    land(10)
    land(14.1)
    land(18.2)
    assert.equal(w.status, 'won')
    assert.equal(w.result, 'The lighthouse shines again!')
    assert.equal(JSON.stringify(p), original)
    assert.deepEqual(logs, [])
  } finally {
    w.dispose()
  }
})
