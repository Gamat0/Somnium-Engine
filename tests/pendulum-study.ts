// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { pendulumStudy } from '../editor/pendulum-study'
import { world } from './managed'

test('Oficina · comandos C#, mola, motor, malha e luzes na mesma partida', () => {
  const p = pendulumStudy()
  assert.equal(p.template, 'pendulum')
  const original = JSON.stringify(p)
  const errors: string[] = []
  const w = world(p, p.start, { sound() {}, stopSound() {}, log(msg, error) { if (error) errors.push(msg) } })
  try {
    const drive = w.find('Pêndulo a motor')!, spring = w.find('Pêndulo com mola')!
    const sphere = w.find('Esfera sobre a malha')!
    const min = [0, 0], max = [0, 0]
    for (let i = 0; i < 300; ++i) {
      w.step()
      for (const [n, body] of [drive, spring].entries()) {
        min[n] = Math.min(min[n], body.rotation[2])
        max[n] = Math.max(max[n], body.rotation[2])
      }
    }
    assert.deepEqual(errors, [])
    for (const n of [0, 1]) {
      assert.ok(min[n] < -20 && max[n] > 20 && max[n] < 46 && min[n] > -46, [min[n], max[n]].join(','))
    }
    assert.ok(sphere.position[1] > -1.28 && sphere.position[1] < -1, sphere.position.join(','))
    function press(code: string) {
      w.input.press(code)
      w.step()
      w.input.release(code)
      w.step()
    }
    for (const enabled of [false, true]) {
      press('Space')
      press('KeyL')
      press('KeyS')
      assert.equal(drive.collider!.joint!.motor, enabled)
      assert.equal(spring.collider!.joint!.springTarget === 0, !enabled)
      for (const name of ['Holofote âmbar', 'Luz azul']) {
        const light = w.find(name)!.light!
        assert.equal(light.hardShadows, !enabled)
        assert.equal(light.shadowStrength, enabled ? 1 : 0.5)
      }
    }
    assert.deepEqual(errors, [])
  } finally {
    w.dispose()
  }
  assert.equal(JSON.stringify(p), original)
})
