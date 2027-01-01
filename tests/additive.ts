// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { entity, part, project, scene, validate, vec } from '../engine/model'
import { world } from './managed'
import { World } from '../engine/world'
import { ScenePreview } from '../engine/scene-set'

test('Composição · prévia preserva a seleção, reutiliza malhas e acompanha edições na fonte', () => {
  const p = project('Estudo', '3D')
  const base = p.scenes[0],
    partScene = scene('Floresta', '3D')
  const plant = entity('Planta', { position: vec(5, 1, 0) })
  partScene.entities = [plant]
  p.scenes.push(partScene)
  base.additive = [{ scene: partScene.id, offset: vec(1, 0, -3) }]
  const preview = new ScenePreview()
  const first = preview.compose(base, p)
  const tree = first.entities.at(-1)!
  assert.equal(first.additive, undefined)
  assert.deepEqual(tree.position, [6, 1, -3])
  assert.equal(tree.locked, true)
  assert.notEqual(plant.locked, true)
  assert.equal(preview.compose({ ...base }, p).entities.at(-1), tree)
  const next = { ...partScene, entities: [{ ...plant, position: vec(0, 1, 1) }] }
  assert.deepEqual(
    preview.compose(base, { ...p, scenes: [base, next] }).entities.at(-1)!.position,
    [1, 1, -2],
  )
  assert.equal(preview.compose(first, p), first)
  assert.equal(preview.compose({ ...base, additive: [] }, p).entities.length, base.entities.length)
})

test('Composição · identificadores, matrizes, animação, física, referência local e reinício', () => {
  const p = project('Teste de composição', '3D')
  const base = p.scenes[0],
    forest = scene('Floresta', '3D')
  const shared = entity('Planta', { position: vec(1, 1, 1), collider: part('collider') })
  const arm = entity('Ramo', { position: vec(1, 2, 3), parent: shared.id })
  const child = entity('Fruto', {
    animator: part('animator', { auto: true, keys: [{ time: 0, track: 'x', value: 5, ease: 'linear' }] }),
    agent: part('agent', { target: shared.id }),
    position: vec(5, 1, 0),
    collider: part('collider', {
      joint: {
        kind: 'rope',
        connected: false,
        anchor: vec(0, 1, 1),
        target: shared.id,
        distance: 1,
        stiffness: 1,
        damper: 1,
      },
    }),
    rules: [{ when: 'start', action: 'move', target: arm.id, test: '', value: '0,1,0', once: true }],
  })
  const fixed = entity('Âncora', {
    collider: part('collider', {
      joint: {
        kind: 'fixed',
        connected: false,
        anchor: vec(1, 1, 1),
        target: '',
        distance: 0,
        stiffness: 1,
        damper: 1,
      },
    }),
  })
  // IDs repetidos entre cenas são válidos no documento original.
  base.entities.push(entity('Outro', { id: shared.id }))
  forest.entities.push(shared, arm, child, fixed)
  p.scenes.push(forest)
  base.additive = [{ scene: forest.id, offset: vec(3, 2, -6) }]
  const expected = structuredClone(p)
  const w = new World(validate(p))
  const id = w.find('Planta')!.id
  assert.notEqual(id, shared.id)
  assert.equal(w.scene.id, base.id)
  assert.equal(w.camera!.id, base.camera)
  assert.deepEqual(w.find('Planta')!.position, [4, 3, -5])
  assert.equal(w.find('Ramo')!.parent, id)
  assert.deepEqual(w.find('Ramo')!.position, [1, 3, 3])
  assert.equal(w.find('Fruto')!.agent!.target, id)
  assert.equal(w.find('Fruto')!.collider!.joint!.target, id)
  assert.equal(w.find('Fruto')!.animator!.keys[0].value, 8)
  assert.deepEqual(w.find('Âncora')!.collider!.joint!.anchor, [4, 3, -5])
  assert.deepEqual(w.find('Fruto')!.collider!.joint!.anchor, [0, 1, 1])
  w.step()
  w.restart()
  assert.notEqual(w.find('Planta')!.id, id)
  assert.equal(w.scene.entities.length, base.entities.length + forest.entities.length)
  assert.deepEqual(expected, p)
  w.dispose()
})

test('Composição · rejeita origem ausente, repetida, modo diferente, auto inclusão e excesso', () => {
  const p = project('Erros', '3D')
  const base = p.scenes[0],
    a = scene('Outra', '3D'),
    b = scene('Plana', '2D')
  p.scenes.push(a, b)
  for (const ids of [['missing'], [a.id, a.id], [base.id], [b.id], Array(33).fill(a.id)]) {
    base.additive = ids.map((scene) => ({ scene, offset: vec() }))
    assert.throws(() => validate(p))
  }
  base.additive = [{ scene: a.id, offset: vec() }]
  for (let i = a.entities.length; i < 8192; i++) a.entities.push(entity('Peça ' + i))
  assert.throws(() => validate(p), /8.192/)
})

test('SceneManager C# · carga aditiva, vínculos, script criado em cena, saída e substituição', () => {
  const p = project('Percurso', '3D')
  const base = p.scenes[0],
    part = scene('Floresta', '3D'),
    end = scene('Final', '3D')
  p.scenes.push(part, end)
  p.prefabs.push({ id: 'cone', name: 'Pinha', entities: [entity('Pinha')] })
  p.scripts = [
    {
      id: 'manager',
      name: 'Viagem.cs',
      code: `using Somnium;
public class Viagem:SomniumBehaviour {
  void Update(){
    int n=Time.frameCount;
    if(n==1){
      if(SceneManager.GetActiveScene().name=="Principal"&&SceneManager.sceneCount==1) Game.AddScore(1);
      if(SceneManager.LoadSceneAdditive("Floresta",new Vector3(5,1,0))) Game.AddScore(2);
      if(!SceneManager.IsSceneLoaded("Floresta")&&!SceneManager.LoadScene("Floresta",LoadSceneMode.Additive)) Game.AddScore(4);
    }
    if(n==3){
      var b=SceneManager.GetSceneAt(1);
      if(b.isLoaded&&b.name=="Floresta"&&b.id==SceneManager.GetSceneByName("Floresta").id
        &&SceneManager.sceneCount==2&&!SceneManager.GetSceneAt(2).IsValid()) Game.AddScore(8);
      if(SceneManager.UnloadScene(b)&&!SceneManager.UnloadScene("Principal")) Game.AddScore(16);
    }
    if(n==4){
      if(!SceneManager.IsSceneLoaded("Floresta")&&SceneManager.sceneCount==1)Game.AddScore(32);
      SceneManager.LoadScene("Floresta",LoadSceneMode.Additive);
    }
    if(n==6) SceneManager.LoadScene("Final");
  }
}`,
    },
    {
      id: 'tree',
      name: 'Arvore.cs',
      code: `using Somnium;
public class Arvore:SomniumBehaviour{
  void Start(){Game.Spawn("Pinha",transform.position);Game.AddScore(100);}
  void OnDestroy(){Game.AddScore(1000);}
}`,
    },
  ]
  base.entities.push(
    entity('Fase', { components: [{ id: 'driver', script: 'manager', enabled: true, values: {} }] }),
  )
  part.entities.push(
    entity('Raiz', {
      position: vec(2, 2, 0),
      components: [{ id: 'logic', script: 'tree', enabled: true, values: {} }],
    }),
  )
  const errors: string[] = []
  const w = world(validate(p), base.id, {
    log: (s, e) => {
      if (e) errors.push(s)
    },
    sound() {},
    stopSound() {},
  })
  w.step()
  assert.equal(w.score, 7)
  assert.deepEqual(w.find('Raiz')!.position, [7, 3, 0])
  const first = w.find('Raiz')!.id
  w.step()
  assert.equal(w.score, 107)
  assert.deepEqual(w.find('Pinha')!.position, [7, 3, 0])
  w.step()
  assert.equal(w.score, 1131)
  assert.equal(w.find('Pinha'), undefined)
  assert.equal(w.find(first), undefined)
  assert.equal(w.scene.entities.length, base.entities.length)
  w.step()
  assert.equal(w.score, 1163)
  assert.notEqual(w.find('Raiz')!.id, first)
  w.step()
  w.step()
  assert.equal(w.scene.id, end.id)
  assert.equal(w.scene.entities.length, end.entities.length)
  assert.equal(w.score, 2263)
  assert.deepEqual(errors, [])
  w.dispose()
})
