// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { Matrix4, Vector3 } from 'three'
import { entity, maxSceneVolumes, project, scene, validate, vec, type Volume } from '../engine/model'
import { ScenePreview, SceneSet } from '../engine/scene-set'
import { addVolume } from '../engine/volume-api'
import { blendVolumes } from '../engine/post'
import { world } from './managed'

function fixture() {
  const p = project('Perfis', '3D')
  const main = p.scenes[0],
    layer = scene('Floresta', '3D')
  p.scenes.push(layer)
  const obj = entity('Luz', { position: vec(3, 0, 0) })
  const original = entity('Original', { id: obj.id })
  main.entities.push(original)
  layer.entities.push(obj)
  addVolume(main, original)
  addVolume(layer, obj)
  const linked = layer.volumes![0]
  Object.assign(linked, {
    local: true,
    center: vec(4),
    ownerOrigin: vec(3),
    radius: 0.5,
    overrides: ['exposure'],
    effects: ['ColorAdjustments'],
    exposure: 1,
  })
  const free = (name: string, priority = 0): Volume => ({
    ...structuredClone(linked),
    name,
    priority,
    owner: undefined,
    center: vec(6),
    exposure: 2,
  })
  layer.volumes = [free('Antes'), linked, free('Depois'), free('Primeiro', -1)]
  return { p, main, layer, obj, free }
}

test('Cenas · prévia remapeia IDs, desloca uma vez e preserva a ordem dos volumes com a mesma prioridade', () => {
  const { p, main, layer, obj } = fixture()
  main.additive = [{ scene: layer.id, offset: vec(10) }]
  const before = structuredClone(p)
  const preview = new ScenePreview()
  const first = preview.compose(main, p)
  const owner = first.entities.find((e) => e.name === 'Luz')!
  assert.notEqual(owner.id, obj.id)
  const layers = first.volumes!
  assert.deepEqual(
    layers.map((v) => v.name),
    ['Primeiro', 'Original', 'Antes', 'Luz', 'Depois'],
  )
  assert.equal(layers[1].owner, obj.id)
  assert.equal(layers[3].owner, owner.id)
  assert.deepEqual(layers[2].center, [16, 0, 0])
  assert.deepEqual(layers[3].center, [4, 0, 0])
  const sample = (x: number) =>
    blendVolumes(layers, new Vector3(x, 0, 0), 65535, (id) =>
      id === owner.id
        ? { world: new Matrix4().makeTranslation(...owner.position), layer: 0, active: true }
        : undefined,
    )?.grade.x
  assert.equal(sample(4), undefined)
  assert.equal(sample(14), 1)
  assert.equal(sample(16), 2)
  assert.equal(preview.compose({ ...main }, p).volumes![3], layers[3])
  const newBase = { ...main, volumes: [{ ...main.volumes![0], priority: 9 }] }
  assert.equal(preview.compose(newBase, p).volumes!.at(-1)!.name, 'Original')
  assert.equal(preview.compose({ ...main, additive: [] }, p).volumes!.length, 1)
  assert.deepEqual(p, before)
})

test('Volumes · a união usa a menor distância e aplica o peso uma vez após salvar e reabrir', () => {
  const { p, main, free } = fixture()
  const v: Volume = {
    ...free('Salas'),
    center: vec(),
    boxSize: vec(2, 2, 2),
    falloff: 2,
    quadraticFalloff: true,
    exposure: 4,
    weight: 0.5,
    additionalShapes: [
      { center: vec(6), radius: 1 },
      { center: vec(6, 6), boxSize: vec(4, 1, 1), boxRotation: vec(0, 0, 90) },
      { center: vec(), radius: 1 },
    ],
  }
  main.volumes = [v]
  const [saved] = validate(JSON.parse(JSON.stringify(p))).scenes[0].volumes!
  assert.deepEqual(saved.additionalShapes, v.additionalShapes)
  const sample = (x: number, y = 0) => blendVolumes([saved], new Vector3(x, y, 0))?.grade.x ?? 0
  assert.equal(sample(0), 2)
  assert.equal(sample(2), 1.5)
  assert.equal(sample(3), 0)
  assert.equal(sample(4), 1.5)
  assert.equal(sample(6), 2)
  assert.equal(sample(6, 7.5), 2)
  assert.equal(sample(7.5, 6), 1.5)
  saved.quadraticFalloff = false
  assert.equal(sample(4.5), 1.6875)
  saved.falloff = 0
  assert.equal(sample(5), 2)
  assert.equal(sample(4.999), 0)
  saved.local = false
  assert.equal(sample(100), 2)
  v.additionalShapes = [{ center: vec() }]
  assert.throws(() => validate(p))
  v.additionalShapes = [{ center: vec(), radius: -1 }]
  assert.throws(() => validate(p))
})

test('Volumes · formas extras acompanham o dono ou o deslocamento de cena, uma vez', () => {
  const { p, main, layer, free } = fixture()
  const linked = layer.volumes![1]
  linked.additionalShapes = [{ center: vec(8), radius: 1 }]
  const loose = free('Solto')
  loose.additionalShapes = [{ center: vec(9), radius: 1 }]
  layer.volumes = [linked, loose]
  main.additive = [{ scene: layer.id, offset: vec(10) }]
  const composed = new ScenePreview().compose(main, p)
  const [, attached, detached] = composed.volumes!
  assert.deepEqual(detached.additionalShapes![0].center, vec(19))
  assert.deepEqual(loose.additionalShapes![0].center, vec(9))
  assert.deepEqual(attached.additionalShapes![0].center, vec(8))
  const world = new Matrix4().makeScale(2, 1, 1).setPosition(13, 0, 0)
  const sample = (x: number, active = true) =>
    blendVolumes([attached], new Vector3(x, 0, 0), 65535, () => ({ world, active, layer: 0 }))?.grade.x ?? 0
  assert.equal(sample(25), 1)
  assert.equal(sample(25.01), 0)
  assert.equal(sample(23, false), 0)
})

test('Cenas · limite de edição protege a principal e todas as composições que usam a cena', () => {
  const { p, main, layer, free } = fixture()
  const other = scene('Noite', '3D')
  other.volumes = Array.from({ length: 12 }, (_, i) => free('Noite ' + i))
  p.scenes.push(other)
  main.additive = [{ scene: layer.id, offset: vec() }]
  other.additive = [{ scene: layer.id, offset: vec() }]
  assert.equal(maxSceneVolumes(p, main), 12)
  assert.equal(maxSceneVolumes(p, layer), 4)
  delete other.additive
  assert.equal(maxSceneVolumes(p, layer), 15)
  assert.equal(maxSceneVolumes(p, other), 16)
})

test('Cenas · a fila de aditivas reserva 16 volumes no total e libera as vagas na saída', () => {
  const { p, main, layer, free, obj } = fixture()
  const extra = scene('Chuva', '3D')
  extra.volumes = [free('Chuva')]
  p.scenes.push(extra)
  main.volumes = Array.from({ length: 12 }, (_, i) => free('Base ' + i))
  main.volumes[0].owner = obj.id
  main.additive = [layer, extra].map((s) => ({ scene: s.id, offset: vec() }))
  assert.throws(() => validate(p), /16 volumes/)
  delete main.additive
  const base = structuredClone(main)
  const groups = new SceneSet(p, base, new Map(base.entities.map((e) => [e.id, e])))
  assert.ok(groups.queue(layer.id))
  assert.equal(groups.volumeCapacity, 0)
  assert.equal(groups.queue(extra.id), false)
  groups.commit(new Set())
  assert.equal(base.volumes!.length, 16)
  assert.ok(groups.unload(layer.id))
  groups.commit(new Set())
  assert.equal(groups.volumeCapacity, 4)
  assert.deepEqual(base.volumes, main.volumes)
  assert.ok(groups.queue(extra.id))
  const w = world(validate(p))
  try {
    assert.equal(w.managedCall('sceneAdd', '', layer.id, 0, 0, 0), '1')
    assert.equal(w.managedCall('unity:native', main.camera, 'Volume', 0, 0, 0), '')
    assert.equal(w.managedCall('unity:clone', obj.id, '', 0, 0, 0), '')
    w.step()
    assert.equal(w.scene.volumes!.length, 16)
    assert.equal(w.managedCall('sceneUnload', '', layer.id, 0, 0, 0), '1')
    w.step()
    assert.equal(w.managedCall('unity:native', main.camera, 'Volume', 0, 0, 0), '1')
    assert.notEqual(w.managedCall('unity:clone', obj.id, '', 0, 0, 0), '')
    assert.equal(w.scene.volumes!.length, 14)
  } finally {
    w.dispose()
  }
})

test('Cenas · GetComponent<Volume> em C# encontra a cópia, libera clonagens e restaura o perfil ao recarregar', () => {
  const { p, main, layer, obj } = fixture()
  obj.components = [{ id: 'adjust', script: 'adjust', enabled: true, values: {} }]
  p.scripts = [
    {
      id: 'adjust',
      name: 'Adjust.cs',
      code: `using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
public class Adjust : MonoBehaviour {
    void Start() {
        if (name != "Luz") return;
        var v = GetComponent<Volume>();
        if (!v.profile.TryGet(out ColorAdjustments grade)) return;
        grade.postExposure.Override(grade.postExposure.value + 1);
        Instantiate(gameObject);
    }
}`,
    },
  ]
  const w = world(validate(p))
  try {
    let last = ''
    for (let i = 0; i < 2; i++) {
      const before = w.scene
      assert.equal(w.managedCall('sceneAdd', '', layer.id, 10, 0, 0), '1')
      w.step()
      assert.notEqual(w.scene, before)
      const live = w.find('Luz')!
      assert.notEqual(live.id, last)
      last = live.id
      w.step()
      assert.equal(w.scene.volumes!.find((v) => v.owner === last)!.exposure, 2)
      assert.equal(w.scene.volumes!.length, 6)
      const loaded = w.scene
      assert.equal(w.managedCall('sceneUnload', '', layer.id, 0, 0, 0), '1')
      w.step()
      assert.notEqual(w.scene, loaded)
      assert.deepEqual(w.scene.volumes, main.volumes)
      assert.equal(w.find('Luz(Clone)'), undefined)
    }
    assert.equal(layer.volumes![1].exposure, 1)
  } finally {
    w.dispose()
  }
})
