// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { boreal } from '../editor/boreal'
import { clone, problems, project, validate } from '../engine/model'
import type { Project } from '../engine/model'
import type { World } from '../engine/world'

// O chamador inicializa a VM .NET. Os três percursos usam apenas ações de entrada.
export function testBoreal(world: (p: Project) => World) {
  const p = validate(boreal(project('Estação Boreal', '3D', 'boreal')))
  const before = clone(p)
  assert.deepEqual(problems(p), [])
  assert.ok(p.scenes[0].entities.every((e) => !e.script))
  const w = world(p)
  const steps = (count: number) => {
    for (let i = 0; i < count; i++) w.step()
  }
  const key = (letter: string, count: number) => {
    w.input.press('Key' + letter)
    steps(count)
    w.input.release('Key' + letter)
  }
  const interact = (name: string) => {
    assert.equal(w.aim(3)?.entity.name, name)
    key('E', 1)
  }
  const finish = (ending: string) => {
    interact('TX · Transmissor')
    assert.equal(w.find('Sinal')!.active, true)
    steps(55)
    const pct = w.variables.get('signal')!
    assert.ok(pct > 0 && pct < 100)
    assert.equal(w.status, 'playing')
    steps(70)
    assert.equal(w.variables.get('signal'), 100)
    assert.equal(w.status, 'won')
    assert.equal(w.score, 3)
    assert.equal(w.result, w.label(ending))
  }
  try {
    // O percurso do manual também deve funcionar sem girar a câmera.
    key('A', 68)
    key('W', 70)
    interact('Relé 01')
    assert.equal(w.score, 1)
    assert.equal(w.find('Objetivo')!.ui!.text, '@second')
    key('D', 132)
    interact('Relé 02')
    key('A', 60)
    key('W', 155)
    assert.ok(w.find('Comporta do observatório')!.position[1] < -1.9)
    key('A', 70)
    interact('Relé 03')
    key('D', 60)
    finish('@rescued')

    // A comporta bloqueia a passagem sem energia. Os dois relés iniciais aceitam qualquer ordem.
    w.restart()
    assert.equal(w.score, 0)
    assert.equal(w.find('Sinal')!.active, false)
    assert.equal(w.variables.has('signal'), false)
    key('W', 180)
    assert.equal(w.aim(3)?.entity.name, 'Comporta do observatório')
    assert.ok(w.player!.position[2] > -1.65)
    w.restart()
    key('D', 66)
    key('W', 72)
    interact('Relé 02')
    interact('Relé 02')
    assert.equal(w.score, 1)
    assert.equal(w.message, w.label('@online'))
    key('A', 134)
    interact('Relé 01')
    key('D', 60)
    key('W', 154)
    interact('TX · Transmissor')
    assert.equal(w.message, w.label('@third'))
    assert.equal(w.find('Sinal')!.active, false)
    key('A', 65)
    interact('Relé 03')
    key('D', 60)
    finish('@rescued')

    // Recuperação opcional dos dois registros, incluindo a leitura de um deles mais de uma vez.
    w.language = 'en'
    w.restart()
    key('J', 90)
    interact('Gravador 01')
    interact('Gravador 01')
    assert.equal(w.variables.get('records'), 1)
    assert.match(w.message, /^Log 01/)
    key('L', 90)
    key('A', 70)
    key('W', 70)
    interact('Relé 01')
    key('D', 135)
    interact('Relé 02')
    key('A', 60)
    key('W', 155)
    key('A', 70)
    interact('Relé 03')
    key('D', 132)
    interact('Gravador 02')
    assert.equal(w.variables.get('records'), 2)
    key('A', 60)
    finish('@recovered')
    assert.match(w.result, /Both Nix logs/)
    assert.deepEqual(p, before)
  } finally {
    w.dispose()
  }
}
