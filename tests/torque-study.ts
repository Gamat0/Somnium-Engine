// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { torqueStudy } from '../editor/labs'
import { world } from './managed'

test('Bancada · mesmo impulso, três massas, freio, inversão, interpolação e reinício', () => {
  const w = world(torqueStudy())
  try {
    const spin = () => [0, 1, 2].map((i) => w.find('Rotor ' + i)!.collider!.angularVelocity![2])
    const press = (key: string) => {
      w.input.taps.add(key)
      w.step()
    }
    w.step()
    const [a, b, c] = spin()
    assert.ok(Math.abs(a - 3.992) < 0.00001)
    assert.equal(a, 2 * b)
    assert.equal(b, 2 * c)
    assert.equal(w.interpolation.samples.size, 3)
    press('KeyI')
    assert.equal(w.find('Rotor 0')!.collider!.interpolation, 'extrapolate')
    press('KeyI')
    assert.equal(w.interpolation.packet(), undefined)
    press('KeyB')
    assert.deepEqual(spin(), [0, 0, 0])
    w.click(w.find('Inverter')!.id)
    w.step()
    assert.deepEqual(spin(), [-a, -b, -c])
    press('KeyR')
    w.step()
    assert.deepEqual(spin(), [a, b, c])
  } finally {
    w.dispose()
  }
})
