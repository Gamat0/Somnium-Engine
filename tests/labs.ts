// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { readFileSync } from 'node:fs'
import { impactStudy, pipelineStudy } from '../editor/labs'
import { world } from './managed'

test('Impactos · três cápsulas, barreira fina, gatilho e restituição em um passo', () => {
  const w = world(impactStudy())
  try {
    const find = (name: string) => w.scene.entities.find((e) => e.name === name)!
    const x = () => ['coral', 'azul', 'verde'].map((name) => find('Cápsula ' + name).position[0])
    w.step()
    assert(x().every((k) => Math.abs(k + 5.8) < 0.001))
    w.input.taps.add('Space')
    w.step()
    w.step()
    const [a, b, c] = x()
    assert(a > 1 && a < 5 && Math.abs(b + 0.27) < 0.01 && c < -5.9, JSON.stringify(x()))
    assert.equal(find('Sensor 1').mesh!.color, '#425775')
    assert.notEqual(find('Sensor 2').mesh!.color, '#425775')
    assert.notEqual(find('Sensor 3').mesh!.color, '#425775')
    assert.equal(find('Parede 1').mesh!.color, '#bfdbe9')
    assert.notEqual(find('Parede 2').mesh!.color, '#bfdbe9')
    assert.notEqual(find('Parede 3').mesh!.color, '#bfdbe9')
    w.input.taps.add('KeyR')
    w.step()
    w.step()
    assert(x().every((k) => Math.abs(k + 5.8) < 0.001))
    const prediction = () => find('Parada prevista').position[0]
    const toggle = () => {
      w.input.taps.add('KeyI')
      w.step()
    }
    assert.ok(Math.abs(prediction() - b) < 0.001, 'A previsão deve coincidir com o primeiro disparo')
    toggle()
    assert.ok(Math.abs(prediction() - 3.77) < 0.001, 'Próxima parada no coletor')
    toggle()
    assert.ok(Math.abs(prediction() - b) < 0.001, 'O segundo toque reativa a parede')
    toggle()
    w.input.taps.add('Space')
    w.step()
    w.step()
    assert.ok(Math.abs(x()[1] - prediction()) < 0.001, 'O corpo parou na posição prevista')
    assert.notEqual(find('Sensor 2').mesh!.color, '#425775', 'O par ignorado preserva o gatilho')
    w.input.taps.add('KeyR')
    w.step()
    w.step()
    assert.ok(Math.abs(prediction() - b) < 0.001, 'O filtro não sobrevive ao reinício')
  } finally {
    w.dispose()
  }
})
test('Laboratório de luz · mudanças de perfil por índice e ciclo com Espaço', () => {
  const p = pipelineStudy(JSON.parse(readFileSync('art/pipelines.json', 'utf8')))
  assert.deepEqual(
    p.scenes.map((s) => s.volumes?.length ?? 0),
    [0, 2, 2, 0],
  )
  assert.equal(p.materials?.length, 8)
  const w = world(p)
  try {
    w.step()
    const surface = () => w.scene.entities.find((e) => e.name === 'URP-Lit')!.mesh!
    const original = structuredClone(surface())
    w.input.taps.add('KeyM')
    w.step()
    assert.ok(Math.abs(surface().metalness - 0.1) < 0.0001)
    assert.ok(Math.abs(surface().roughness - 0.15) < 0.0001)
    assert.ok(Math.abs(surface().emissionIntensity! - 2.8) < 0.0001)
    assert.notEqual(surface().emission, original.emission)
    assert.deepEqual(p.scenes[0].entities.find((e) => e.name === 'URP-Lit')!.mesh, original)
    w.input.taps.add('KeyM')
    w.step()
    for (const field of ['metalness', 'roughness', 'emission'] as const)
      assert.equal(surface()[field], original[field])
    for (const [key, scene] of [
      ['Digit3', 'Volume HDRP'],
      ['Space', 'Órbita de âmbar'],
      ['Space', 'Materiais'],
      ['Digit2', 'Volume URP'],
      ['Digit1', 'Materiais'],
    ]) {
      w.input.taps.add(key)
      w.step()
      w.step()
      assert.equal(w.scene.name, scene)
      if (scene === 'Órbita de âmbar') {
        const lens = w.scene.entities.find((e) => e.id === w.scene.camera)!.camera!
        const ring = w.scene.entities.find((e) => e.id === lens.cameraStack![0])!.camera!
        const [gray, negative] = lens.screenPasses!
        assert.equal(lens.cameraStack!.length, 2)
        const key = (code: string) => {
          w.input.taps.add(code)
          w.step()
        }
        key('KeyZ')
        assert.equal(ring.clearDepth, true)
        key('KeyX')
        assert.equal(ring.enabled, false)
        key('KeyG')
        key('KeyN')
        assert.equal(gray.enabled, true)
        assert.equal(negative.enabled, true)
        key('KeyI')
        assert.ok(Math.abs(negative.intensity! - 0.4) < 1e-5)
        assert.equal(p.scenes[3].entities[0].camera!.screenPasses![1].enabled, false)
        continue
      }
      assert.equal(w.scene.entities.filter((e) => e.mesh?.shape === 'sphere').length, 6)
      const v = w.scene.volumes?.[0]
      if (v) {
        const exposure = v.exposure,
          weight = v.weight
        const tap = (k: string) => {
          w.input.taps.add(k)
          w.step()
        }
        tap('KeyV')
        assert.equal(v.weight, 0)
        tap('KeyV')
        assert.ok(Math.abs(v.weight - weight) < 1e-6)
        tap('KeyH')
        assert.ok(Math.abs(v.exposure - exposure + 2) < 1e-6)
        tap('KeyT')
        assert.ok(Math.abs(v.gainR! - 1.1) < 1e-6 && v.overrides?.includes('liftW'))
        assert.ok(Math.abs(v.exposure - exposure + 2) < 1e-6)
        tap('KeyH')
        assert.ok(Math.abs(v.exposure - exposure) < 1e-6 && v.overrides?.includes('gammaW'))
        tap('KeyT')
        assert.ok(!v.overrides?.includes('gainR') && !v.effects?.includes('LiftGammaGain'))
      }
    }
  } finally {
    w.dispose()
  }
})
test('Câmera · consultar, limitar e reordenar passes de tela por C#', () => {
  const p = pipelineStudy(JSON.parse(readFileSync('art/pipelines.json', 'utf8')))
  const s = p.scenes[3]
  p.start = s.id
  p.scripts.find((script) => script.name === 'Perfis.cs')!.code = `using UnityEngine;
public class Perfis : MonoBehaviour {
  void Start(){
    var lens=Camera.main;
    var slot=lens.GetScreenPass(0);
    if(lens.screenPassCount!=2 || !slot.materialName.Contains("Monocromático")) throw new System.Exception("Passe inicial");
    var id=slot.materialId;
    slot.enabled=true;
    slot.intensity=2;
    if(!slot.enabled || slot.intensity!=1 || !lens.MoveScreenPass(0,1) || lens.MoveScreenPass(-1,0) || lens.MoveScreenPass(2,0)) throw new System.Exception("Movimento");
    if(slot.materialId==id || lens.GetScreenPass(1).materialId!=id || slot.enabled) throw new System.Exception("Vínculo do slot");
    slot.intensity=-.2f;
    bool invalid=false;
    try { lens.GetScreenPass(2); } catch (System.ArgumentOutOfRangeException) {invalid=true;}
    if(!invalid) throw new System.Exception("Faixa");
  }
}`
  const w = world(p)
  try {
    const original = s.entities[0].camera!.screenPasses!
    w.step()
    const actual = w.scene.entities.find((e) => e.id === s.camera)!.camera!.screenPasses!
    assert.deepEqual(
      actual.map((pass) => pass.material),
      [original[1].material, original[0].material],
    )
    assert.equal(actual[1].enabled, true)
    assert.equal(actual[0].intensity, 0)
    assert.equal(original[0].enabled, false)
  } finally {
    w.dispose()
  }
})
