// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import * as T from 'three'
import { applySurfaceDelta, renderEntity, rendererVisible } from '../engine/material-runtime'
import { entity, part, project, validate, type Scene } from '../engine/model'
import { Stage } from '../engine/stage'
import { world } from './managed'

test('Renderer · C# altera somente a malha, preserva o filho e combina as sombras com o bloco de material', () => {
  const p = project('Visibilidade', '3D')
  const owner = entity('Pai', {
    mesh: part('mesh', { enabled: false }),
    light: part('light'),
    components: [{ id: 'vis', script: 'vis', enabled: true, values: {} }],
  })
  const child = entity('Filho', { parent: owner.id, mesh: part('mesh', { shape: 'sprite' }) })
  p.scenes[0].entities.push(owner, child)
  p.scripts = [
    {
      id: 'vis',
      name: 'Visibilidade.cs',
      code: `using UnityEngine;
using UnityEngine.Rendering;
public class Visibilidade : MonoBehaviour {
    int frame;
    void Update() {
        Renderer r = GetComponent<MeshRenderer>();
        var sprite = GetComponentInChildren<SpriteRenderer>();
        switch (++frame) {
            case 1:
                var block = new MaterialPropertyBlock();
                block.SetFloat("_Metallic", .75f);
                r.SetPropertyBlock(block);
                r.receiveShadows = false;
                break;
            case 2:
                r.enabled = true;
                r.forceRenderingOff = true;
                r.shadowCastingMode = ShadowCastingMode.Off;
                break;
            case 3:
                r.forceRenderingOff = false;
                r.receiveShadows = true;
                sprite.enabled = false;
                break;
            case 4:
                r.shadowCastingMode = ShadowCastingMode.On;
                r.SetPropertyBlock(null);
                sprite.enabled = true;
                break;
            case 5:
                r.enabled = true;
                r.receiveShadows = true;
                r.shadowCastingMode = ShadowCastingMode.TwoSided;
                break;
            case 6:
                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                break;
            case 7:
                r.shadowCastingMode = ShadowCastingMode.On;
                try { r.shadowCastingMode = (ShadowCastingMode)12; }
                catch (System.ArgumentOutOfRangeException) { Debug.Log("Modo inválido"); }
                break;
            case 8:
                r.shadowCastingMode = ShadowCastingMode.On;
                return;
        }
        Debug.Log(r.enabled + ":" + r.forceRenderingOff + ":" + r.receiveShadows + ":" +
            r.shadowCastingMode + ":" + sprite.enabled + ":" + sprite.gameObject.activeInHierarchy);
    }
}`,
    },
  ]
  const messages: string[] = []
  const w = world(validate(p), p.start, {
    sound() {},
    stopSound() {},
    log(line, error) {
      if (error || line.includes(' · ')) messages.push(line.slice(line.indexOf(' · ') + 3))
    },
  })
  try {
    const actor = w.find('Pai')!
    const sprite = w.find('Filho')!
    const screen = structuredClone(actor.mesh!)
    const step = () => {
      w.step()
      assert.equal(actor.active, true)
      assert.equal(sprite.active, true)
      const draw = renderEntity(actor)
      applySurfaceDelta(screen, JSON.parse(JSON.stringify(draw.materialChanges)))
      assert.deepEqual(screen, draw.mesh)
    }
    step()
    assert.equal(rendererVisible(screen), false)
    assert.equal(screen.metalness, 0.75)
    assert.equal(screen.receive, false)
    assert.equal(screen.cast, true)
    step()
    assert.equal(screen.enabled, true)
    assert.equal(rendererVisible(screen), false)
    assert.equal(screen.cast, false)
    assert.equal(rendererVisible(sprite.mesh!), true)
    step()
    assert.equal(rendererVisible(screen), true)
    assert.equal(screen.cast, false)
    assert.equal(screen.receive, true)
    assert.equal(rendererVisible(sprite.mesh!), false)
    step()
    assert.equal(screen.cast, true)
    assert.equal(screen.metalness, owner.mesh!.metalness)
    assert.equal(rendererVisible(sprite.mesh!), true)
    step()
    assert.equal(screen.shadowMode, 'twoSided')
    step()
    assert.equal(screen.shadowMode, 'only')
    assert.equal(screen.cast, true)
    step()
    assert.equal(screen.shadowMode, 'normal')
    const stable = renderEntity(actor).materialChanges
    step()
    assert.equal(renderEntity(actor).materialChanges, stable)
    assert.deepEqual(messages, [
      'False:False:False:On:True:True',
      'True:True:False:Off:True:True',
      'True:False:True:Off:False:True',
      'True:False:True:On:True:True',
      'True:False:True:TwoSided:True:True',
      'True:False:True:ShadowsOnly:True:True',
      'Modo inválido',
      'True:False:True:On:True:True',
    ])
  } finally {
    w.dispose()
  }
})

test('Renderer · Light2D edita o cone em C#, mantém a identidade e respeita a transição de tipo', () => {
  const p = project('Luz local', '2D')
  const owner = entity('Refletor', {
    light: part('light', { type: 'spot2d', range: 5, power: 1 }),
    components: [{ id: 'local', script: 'local', enabled: true, values: {} }],
  })
  p.scenes[0].entities.push(owner)
  p.scripts.push({ id: 'local', name: 'Ajustar.cs', code: `using UnityEngine;
using UnityEngine.Rendering.Universal;
public class Ajustar : MonoBehaviour {
    void Start() {
        var luz = GetComponent<Light2D>();
        if (luz == null || luz != GetComponent<Light>() || GetComponents<Light2D>().Length != 1) return;
        luz.pointLightInnerRadius = 1.25f;
        luz.pointLightOuterRadius = 6.5f;
        luz.pointLightOuterAngle = 110;
        luz.pointLightInnerAngle = 45;
        luz.falloffIntensity = 2;
        if (luz.pointLightOuterRadius != 6.5f || luz.pointLightInnerRadius != 1.25f ||
            luz.pointLightOuterAngle != 110 || luz.pointLightInnerAngle != 45 || luz.falloffIntensity != 1) return;
        luz.lightType = Light2D.LightType.Global;
        if (luz.lightType != Light2D.LightType.Global || GetComponent<Light2D>() != luz) return;
        luz.lightType = Light2D.LightType.Point;
        if (luz.lightType != Light2D.LightType.Point) return;
        var velha = GetComponent<Light>();
        velha.type = LightType.Point;
        if (GetComponent<Light2D>() != null) return;
        GetComponent<Light>().type = LightType.Spot2D;
        GetComponent<Light2D>().intensity = 3.5f;
    }
}` })
  const w = world(validate(p), p.start, { sound() {}, stopSound() {}, log() {} })
  try {
    w.step()
    const light = w.find('Refletor')!.light!
    assert.equal(light.type, 'spot2d')
    assert.deepEqual([light.innerRadius, light.range, light.outerAngle2D, light.innerAngle2D, light.falloff2D, light.power],
      [1.25, 6.5, 110, 45, 1, 3.5])
    assert.equal(owner.light?.power, 1)
  } finally {
    w.dispose()
  }
})

// Exercita a sincronização das malhas sem abrir contexto gráfico no Node.
function testStage(scene: Scene): Stage {
  return Object.assign(Object.create(Stage.prototype), {
    renderer: { shadowMap: {} },
    spriteLights: [],
    litSprites: [],
    spriteBands: new Map(),
    spriteLayerIds: new Set(),
    spriteBase: new T.Color(),
    spriteTint: new T.Color(),
    sceneLighting: true,
    overlayCameras: [],
    preview: { compose: () => scene },
    pending: new Set(),
    onReady() {},
    onError() {},
    items: new Map(),
    textures: new Map(),
    scene: new T.Scene(),
    root: new T.Group(),
    ambient: new T.HemisphereLight(),
  })
}

test('Renderer · Luz global 2D não cria uma fonte 3D nem conserva a luz antiga ao trocar de tipo', () => {
  const p = project('Sinal', '2D')
  const scene = p.scenes[0]
  const light = entity('Global', { light: part('light', { type: 'global2d', power: 1 }) })
  const sprite = entity('Lâmpada', { mesh: part('mesh', { shape: 'sprite', spriteLit: true }) })
  scene.entities.push(light, sprite)
  const stage = testStage(scene)
  for (const type of ['global2d', 'point', 'spot2d', 'global2d'] as const) {
    light.light!.type = type
    stage.sync(scene, p)
    const item = stage.items.get(light.id)!
    assert.equal(!!item.light, type === 'point')
    assert.equal(item.root.children.some((child) => child instanceof T.Light), type === 'point')
  }
  assert.ok(stage.items.get(sprite.id)!.mesh!.material instanceof T.MeshBasicMaterial)
})

test('Renderer · a cena Three.js mantém a luz e a filha visíveis quando a malha do pai some', () => {
  const p = project('Malha', '3D')
  const scene = p.scenes[0]
  const owner = entity('Pai', { mesh: part('mesh', { enabled: false }), light: part('light') })
  const child = entity('Filho', { parent: owner.id, mesh: part('mesh') })
  scene.entities.push(owner, child)
  const stage = testStage(scene)
  stage.sync(scene, p)
  const parent = stage.items.get(owner.id)!
  const nested = stage.items.get(child.id)!
  assert.equal(nested.root.parent, parent.root)
  assert.equal(parent.root.visible, true)
  assert.equal(parent.light!.visible, true)
  assert.equal(parent.mesh!.visible, false)
  assert.equal(nested.mesh!.visible, true)
  Object.assign(owner.mesh!, { enabled: true, forceRenderingOff: true, cast: false, receive: false })
  stage.sync(scene, p)
  assert.equal(parent.mesh!.visible, false)
  owner.mesh!.forceRenderingOff = false
  stage.sync(scene, p)
  assert.equal(stage.items.get(owner.id), parent)
  assert.equal(parent.mesh!.visible, true)
  assert.equal(parent.mesh!.castShadow, false)
  assert.equal(parent.mesh!.receiveShadow, false)
  assert.equal(nested.mesh!.receiveShadow, true)
  assert.equal(nested.mesh!.castShadow, true)
})

test('Renderer · GLB usa os valores mais recentes durante o carregamento e preserva a animação', async () => {
  const p = project('Modelo', '3D')
  const scene = p.scenes[0]
  const actor = entity('Lume', { mesh: part('mesh', { shape: 'model', asset: 'lume' }) })
  scene.entities.push(actor)
  p.assets.push({
    id: 'lume',
    name: 'Guia.glb',
    kind: 'model',
    data: 'data:model/gltf-binary;base64,' + readFileSync('art/guide/Guia.glb', 'base64'),
  })
  const stage = testStage(scene)
  stage.sync(scene, p)
  const item = stage.items.get(actor.id)!
  const changed = structuredClone(actor)
  Object.assign(changed.mesh!, { forceRenderingOff: true, cast: false, receive: false })
  scene.entities[scene.entities.indexOf(actor)] = changed
  stage.sync(scene, p)
  await Promise.all(stage.pending)
  const glb = item.root.children[0]
  assert.equal(glb.visible, false)
  const parts: T.Mesh[] = []
  glb.traverse((o) => {
    if (o instanceof T.Mesh) parts.push(o)
  })
  assert.ok(parts.length > 1 && parts.every((o) => !o.castShadow && !o.receiveShadow))
  const animation = item.sampleModel
  assert.ok(animation)
  animation(0.25)
  Object.assign(changed.mesh!, { forceRenderingOff: false, cast: true, receive: true })
  stage.sync(scene, p)
  assert.equal(stage.items.get(actor.id)!.sampleModel, animation)
  assert.equal(glb.visible, true)
  assert.ok(parts.every((o) => o.castShadow && o.receiveShadow))
  animation(0.5)
})
