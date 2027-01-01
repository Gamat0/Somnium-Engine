// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { animate, previewFrame, sample } from '../engine/animation'
import { Kernel } from '../engine/kernel'
import { entity, part, vec } from '../engine/model'
import { cursor } from '../editor/timeline.model'

test('C++ · prévia, curvas simultâneas, tempos repetidos e edição de chaves', () => {
  const object = entity('Ponte', {
    mesh: part('mesh'),
    light: part('light'),
    animator: part('animator', {
      duration: 1,
      keys: [
        { track: 'x', time: 1, value: 4, ease: 'linear' },
        { track: 'x', time: 0, value: 0, ease: 'smooth' },
        { track: 'y', time: 0, value: 1, ease: 'step' },
        { track: 'y', time: 0.5, value: 2, ease: 'linear' },
        { track: 'y', time: 0.5, value: 3, ease: 'linear' },
        { track: 'y', time: 1, value: 5, ease: 'linear' },
        { track: 'rz', time: 0.75, value: 90, ease: 'step' },
        { track: 'sz', time: 0, value: 1, ease: 'linear' },
        { track: 'sz', time: 2, value: 3, ease: 'linear' },
        { track: 'opacity', time: 0, value: 2, ease: 'linear' },
        { track: 'intensity', time: 0, value: -1, ease: 'linear' },
      ],
    }),
  })
  const original = structuredClone(object)
  const frame = previewFrame(object, 0.25)
  assert.deepEqual(object, original)
  assert.equal(frame.animator?.keys, object.animator?.keys)
  assert.deepEqual(frame.position, vec(0.625, 1, 0))
  assert.deepEqual(frame.rotation, vec(0, 0, 90))
  assert.deepEqual(frame.scale, vec(1, 1, 1.25))
  assert.equal(frame.mesh?.opacity, 1)
  assert.equal(frame.light?.power, 0)
  sample(object, 0.5)
  assert.equal(object.position[1], 2)
  sample(object, 0.75)
  assert.equal(object.position[1], 4)
  sample(object, 10)
  assert.equal(object.scale[2], 2)
  sample(object, -1)
  assert.equal(object.position[0], 0)
  const keys = object.animator!.keys
  keys[0].value = 10
  keys[0].time = 0.5
  keys[1].ease = 'linear'
  sample(object, 0.25)
  assert.equal(object.position[0], 5)
  keys[0].track = 'z'
  sample(object, 0.25)
  assert.deepEqual(object.position, vec(0, 1, 10))
  keys.length = 0
  sample(object, 0.5)
  assert.deepEqual(object.position, vec(0, 1, 10))
})

test('C++ · relógio da linha do tempo e do jogo nos extremos da ida e volta', () => {
  const clip = part('animator', {
    duration: 1,
    pingpong: true,
    keys: [
      { track: 'ry', time: 0, value: 0, ease: 'linear' },
      { track: 'ry', time: 1, value: 100, ease: 'linear' },
    ],
  })
  const actor = entity('Braço', { animator: clip })
  const timeline = actor.animator!
  for (const [elapsed, expected, reverse] of [
    [0, 0, false],
    [1, 1, false],
    [1.25, 0.75, true],
    [2, 0, false],
    [3.25, 0.75, true],
  ] as const) {
    assert.deepEqual(cursor(elapsed, timeline), { time: expected, reverse, ended: false })
    assert.equal(animate(actor, elapsed), false)
    assert.equal(actor.rotation[1], expected * 100)
  }
  timeline.loop = false
  assert.equal(animate(actor, 1), false)
  assert.equal(animate(actor, 2), true)
  assert.equal(actor.rotation[1], 0)
  assert.deepEqual(cursor(3, timeline), { time: 0, reverse: true, ended: true })
  timeline.pingpong = false
  assert.equal(animate(actor, 1), true)
  assert.equal(actor.rotation[1], 100)
  timeline.keys.length = 0
  assert.equal(animate(actor, 1), true)
})

test('C++ · clipes de 10 mil chaves, reuso do espaço e crescimento de memória', () => {
  const k = new Kernel()
  const clip = (base: number) =>
    entity('Trilha', {
      animator: part('animator', {
        duration: 10,
        keys: Array.from({ length: 10000 }, (_, i) => ({
          time: (9999 - i) / 1000,
          value: base + 9999 - i,
          track: 'x',
          ease: 'linear',
        })),
      }),
    })
  const a = clip(0),
    b = clip(10000)
  for (const key of a.animator!.keys) Object.freeze(key)
  Object.freeze(a.animator!.keys)
  for (const o of [a, a, b, a]) {
    animate(o, 1.25, k.animations)
    assert.equal(o.position[0], o === a ? 1250 : 11250)
  }
  k.animations.memory.grow(1)
  animate(a, 2.5, k.animations)
  assert.equal(a.position[0], 2500)
  k.dispose()
})
