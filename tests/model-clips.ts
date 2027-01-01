// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { hangarStudy } from '../editor/hangar'
import { world } from './managed'
import { modelCommand, hasModelClips, clipCatalog, attachClips } from '../engine/model-clips'
import type { LiveEntity } from '../engine/model'

test('Lume · Play e CrossFade de clipes do modelo FBX, controle e reinício', () => {
  const p = hangarStudy(readFileSync('art/guide/Guia.glb', 'base64'))
  const before = JSON.stringify(p)
  const errors: string[] = []
  const w = world(p, p.start, {
    sound() {},
    stopSound() {},
    log: (s, bad) => {
      if (bad) errors.push(s)
    },
  })
  const move = (n: number) => {
    for (let i = 0; i < n; i++) w.step()
  }
  try {
    const hero: LiveEntity = w.scene.entities.find((e) => e.name === 'Lume')!
    move(3)
    assert.deepEqual(errors, [])
    assert.equal(hero.modelMotion?.index, 0)
    assert.equal(w.managedCall('animHas', hero.id, 'ACENAR', 0, 0, 0), '1')
    assert.equal(w.managedCall('animHas', hero.id, 'Dormir', 0, 0, 0), '0')
    w.input.taps.add('Space')
    move(10)
    assert.equal(hero.modelMotion?.index, 1)
    assert.equal(hero.modelMotion?.previous, 0)
    assert.equal(w.managedCall('animBlend', hero.id, '', 0, 0, 0), '1')
    move(65)
    const info = JSON.parse(w.managedCall('animInfo', hero.id, '', 0, 0, 0))
    assert.equal(info.name, 'ACENAR')
    assert.equal(info.length, 3)
    assert.ok(info.normalizedTime > 0.39 && info.normalizedTime < 0.43)
    assert.equal(w.managedCall('animBlend', hero.id, '', 0, 0, 0), '0')
    w.input.held.add('KeyA')
    move(30)
    w.input.held.clear()
    assert.ok(Math.abs(hero.rotation[1]) > 50)
    move(66)
    assert.equal(hero.modelMotion?.index, 0)
    assert.equal(hero.modelMotion?.previous, 1)
    w.input.taps.add('KeyR')
    move(2)
    assert.deepEqual(hero.rotation, [0, 0, 0])
    assert.equal(hero.modelMotion?.duration, 0)
    assert.equal(JSON.stringify(p), before)
  } finally {
    w.dispose()
  }
})

test('Lume · duas instâncias independentes, busca por índice e duração em ciclos', () => {
  const p = hangarStudy(readFileSync('art/guide/Guia.glb', 'base64'))
  const robot: LiveEntity = p.scenes[0].entities.find((e) => e.name === 'Lume')!
  const other: LiveEntity = structuredClone(robot)
  assert.ok(hasModelClips(p, robot))
  assert.equal(modelCommand(p, robot, 'animFade', '#1', 10, 0.5, 0.25, 0.2), '1')
  const info = JSON.parse(modelCommand(p, robot, 'animInfo', '', 10))
  assert.equal(info.name, 'ACENAR')
  assert.equal(info.normalizedTime, 0.25)
  assert.equal(robot.modelMotion?.duration, 1.5)
  assert.equal(robot.modelMotion?.start, 9.7)
  assert.equal(modelCommand(p, other, 'animBlend', '', 10), '0')
  assert.equal(JSON.parse(modelCommand(p, other, 'animInfo', '', 10)).name, 'VOAR')
  assert.equal(modelCommand(p, robot, 'animPlay', 'ausente', 10), '0')
  assert.equal(modelCommand(p, robot, 'animBlend', '', 11.3), '0')
  assert.equal(robot.modelMotion?.index, 1)
})

test('Clipes no Worker · nomes repetidos, duração sem máximo e troca de modelo', () => {
  const p = hangarStudy(readFileSync('art/guide/Guia.glb', 'base64'))
  const robot: LiveEntity = p.scenes[0].entities.find((e) => e.name === 'Lume')!
  const asset = p.assets.find((a) => a.id === robot.mesh?.asset)!
  const bin = Buffer.from(asset.data.split(',')[1], 'base64')
  const n = bin.readUInt32LE(12)
  const json = JSON.parse(bin.subarray(20, 20 + n).toString())
  for (const a of json.accessors) delete a.max
  json.animations[1].name = 'VOAR'
  const header = JSON.stringify(json)
  const payload = Buffer.from(
    header.padEnd(Math.ceil(Buffer.byteLength(header) / 4) * 4 - Buffer.byteLength(header) + header.length),
  )
  const model = Buffer.concat([bin.subarray(0, 20), payload, bin.subarray(20 + n)])
  model.writeUInt32LE(model.length, 8)
  model.writeUInt32LE(payload.length, 12)
  asset.data = 'data:model/gltf-binary;base64,' + model.toString('base64')
  const catalog = structuredClone(clipCatalog(p))
  p.assets = []
  attachClips(p, catalog)
  robot.mesh!.clip = '#1'
  assert.equal(JSON.parse(modelCommand(p, robot, 'animInfo', '', 0)).id, '#1')
  assert.equal(modelCommand(p, robot, 'animPlay', 'VOAR', 5), '0')
  assert.equal(modelCommand(p, robot, 'animPlay', '#1', 5), '1')
  const state = JSON.parse(modelCommand(p, robot, 'animInfo', '', 6.5))
  assert.equal(state.length, 3)
  assert.equal(state.normalizedTime, 0.5)
  catalog.get(asset.id)!.pop()
  assert.equal(JSON.parse(modelCommand(p, robot, 'animInfo', '', 6.5)).id, '#0')
})
