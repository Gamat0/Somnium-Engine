// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { Vector3 } from 'three'
import { clone, validate, project, problems, type Volume } from '../engine/model'
import { applyTemplateLook, templateLooks } from '../editor/template-looks'
import { makeProject, templates } from '../editor/templates'
import { blendVolumes } from '../engine/post'

test('Os quatro estilos preservam as cenas, os componentes e os perfis dos dez modelos', () => {
  assert.equal(templates.length, 10)
  assert.equal(templateLooks.length, 4)
  for (const t of templates) {
    const p = makeProject(t.key, t.name)
    for (const style of templateLooks) {
      const copy = applyTemplateLook(clone(p), style.key)
      assert.deepEqual(problems(copy), [])
      assert.deepEqual(validate(JSON.parse(JSON.stringify(copy))), copy)
      if (!style.profile) assert.deepEqual(copy, p)
      for (const [i, s] of copy.scenes.entries()) {
        const base = p.scenes[i]
        assert.deepEqual(s.entities, base.entities)
        if (!style.profile) continue
        const stack = s.volumes!
        assert.deepEqual(stack.slice(0, -1), base.volumes ?? [])
        const layer = stack.at(-1)!
        assert.equal(layer.name, style.profile.name)
        assert.notEqual(layer, style.profile)
        assert.ok(layer.overrides!.every((k) => layer[k] != null))
        assert.ok(blendVolumes(stack, new Vector3()))
        assert.ok(stack.slice(0, -1).every((v) => (v.priority ?? 0) < layer.priority!))
      }
    }
  }
})

test('O estilo não altera nenhuma cena se faltar espaço no último perfil', () => {
  const p = project('Sem espaço', '3D')
  p.scenes.push(project('Segunda', '3D').scenes[0])
  p.scenes[1].volumes = Array.from({ length: 16 }, () => clone(templateLooks[1].profile))
  const before = clone(p)
  assert.throws(() => applyTemplateLook(p, 'noir'), /16 volumes/)
  assert.deepEqual(p, before)
})

test('Óptica · eixos, cor linear, origem Y, herança e compatibilidade de perfis anteriores', () => {
  const prior: Volume = {
    ...templateLooks[1].profile,
    overrides: ['distortion', 'grain'],
    distortion: 0.5,
    grain: 1,
  }
  const eye = new Vector3()
  const before = blendVolumes([prior], eye)!
  assert.deepEqual(before.radial.toArray(), [0.5, 0.5, 1, 1])
  assert.deepEqual(before.bloomTint.toArray(), [1, 1, 1, 1])
  assert.equal(before.grainSettings.x, 0)
  const first: Volume = {
    ...prior,
    overrides: ['lensX', 'lensY', 'lensAxisX', 'lensScale', 'bloomTint', 'grainResponse'],
    lensX: 0.25,
    lensY: 0.25,
    lensAxisX: 0,
    lensScale: 2,
    bloomTint: '#ff0080',
    grainResponse: 0.75,
  }
  const second: Volume = {
    ...prior,
    weight: 0.5,
    overrides: ['lensAxisY', 'lensScale', 'bloomTint'],
    lensX: 0,
    lensAxisY: 0,
    lensScale: 4,
    bloomTint: '#00ff00',
  }
  const after = blendVolumes([prior, first, second], eye)!
  assert.deepEqual(after.radial.toArray(), [0.25, 0.75, 0, 0.5])
  assert.deepEqual(after.bloomTint.toArray().slice(0, 2), [0.5, 0.5])
  assert.ok(Math.abs(after.bloomTint.z - 0.10793) < 0.00001)
  assert.equal(after.bloomTint.w, 3)
  assert.equal(after.grainSettings.x, 0.75)
  assert.equal(after.grainSettings.y, 0)
  const wheels: Volume = {
    ...prior,
    overrides: ['liftG', 'gammaW', 'gainB'],
    weight: 0.5,
    liftG: 0.5,
    gammaW: 0.25,
    gainB: 1.5,
    gainR: 0,
  }
  const legacy = { ...prior, overrides: undefined }
  const stack = blendVolumes([wheels, legacy], eye)!
  assert.deepEqual(stack.liftGrade.toArray(), [1, 0.75, 1, 0])
  assert.deepEqual(stack.gammaGrade.toArray(), [1, 1, 1, 0.125])
  assert.deepEqual(stack.gainGrade.toArray(), [1, 1, 1.25, 0])
  assert.equal(stack.grainSettings.y, 1)
  assert.equal(after.lens.y, 0.5)
  assert.equal(blendVolumes([first], eye, 0), null)
  for (const bad of [
    { liftR: -0.01 },
    { gammaG: 2.01 },
    { gainW: -1.01 },
    { lensX: -1 },
    { lensAxisY: 1.2 },
    { grainResponse: 2 },
    { lensScale: 0 },
    { lensScale: 5.1 },
    { bloomTint: 'azul' },
  ]) {
    const p = project('Inválido', '2D')
    p.scenes[0].volumes = [{ ...first, ...bad }]
    assert.throws(() => validate(p))
  }
})
