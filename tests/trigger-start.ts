// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { entity, part, project, validate, vec } from '../engine/model'
import { playerData } from '../engine/export'
import { world } from './managed'

function sensor(slope: number, imported: boolean, reverse = false) {
  const p = project('Queda', '3D')
  const s = p.scenes[0]
  s.gravity = -9.81
  s.entities.push(
    entity('Massa', {
      collider: part('collider', { type: 'dynamic', shape: 'sphere', size: vec(0.4, 0.4, 0.4), gravity: 1, drag: 0 }),
    }),
    entity('Área', {
      position: vec(0, -2.5, 0),
      rotation: vec(0, 0, slope),
      collider: part('collider', { type: 'static', shape: 'box', sensor: true, size: vec(4, 0.1, 4) }),
    }),
  )
  if (reverse) s.entities.reverse()
  if (imported)
    p.unityImports = [
      { fingerprint: 'a'.repeat(64), scenes: [s.id], prefabs: [], assets: [], scripts: [], materials: [] },
    ]
  return p
}

test('Sensor 3D · nos projetos importados, entrada e permanência usam a pose inicial do passo', () => {
  for (const [angle, first] of [[0, 42], [30, 41]]) {
    const p = sensor(angle, true, angle !== 0)
    const packed = playerData(p).project
    assert.equal(packed.unityImports, undefined)
    assert.equal(packed.scenes[0].initialTriggers3D, true)
    assert.equal(p.scenes[0].initialTriggers3D, undefined)
    const src = angle ? packed : p
    const body = src.scenes[0].entities.find(e => e.name === 'Massa')!
    body.components = [{ id: 'receiver', script: 'probe', enabled: true, values: {} }]
    src.scripts = [{
      id: 'probe', name: 'Detector.cs', code: `
using UnityEngine;
public class Detector : MonoBehaviour {
    void OnTriggerEnter(Collider other) { Debug.Log("EVENT entry"); }
    void OnTriggerStay(Collider other) { Debug.Log("EVENT stay"); }
    void OnTriggerExit(Collider other) { Debug.Log("EVENT exit"); }
}`,
    }]
    const events: string[] = []
    let tick = 0
    const w = world(validate(src), src.start, {
      sound() {}, stopSound() {},
      log(line, bad) {
        assert.ok(!bad, line)
        const event = /EVENT (\w+)/.exec(line)
        if (event) events.push(tick + '-' + event[1])
      },
    })
    try {
      for (tick = 1; tick <= 60; tick++) {
        w.step()
        assert.equal(w.status, 'playing', w.result)
        assert.equal(w.contactCount, 0)
        assert.equal(w.sensorCount, +(tick >= first && tick < 46))
      }
      const expected = [first + '-entry']
      for (let i = first; i < 46; i++) expected.push(i + '-stay')
      assert.deepEqual(events, [...expected, '46-exit'])
    } finally {
      w.dispose()
    }
  }
})

test('Sensor 3D · o projeto nativo mantém a passagem durante o percurso e os filtros continuam ativos', () => {
  for (const imported of [false, true]) {
    const p = sensor(0, imported)
    if (imported) p.scenes[0].entities.find(e => e.name === 'Área')!.collider!.mask = 0
    const w = world(validate(p))
    try {
      const frames: number[] = []
      for (let i = 1; i <= 60; i++) {
        w.step()
        assert.equal(w.status, 'playing', w.result)
        if (w.sensorCount) frames.push(i)
      }
      assert.deepEqual(frames, imported ? [] : [41, 42, 43, 44, 45])
    } finally {
      w.dispose()
    }
  }
})
