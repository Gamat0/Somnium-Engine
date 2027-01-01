// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { Matrix4, Vector3 } from 'three'
import { entity, instantiate, part, project, validate, vec } from '../engine/model'
import type { Volume } from '../engine/model'
import { blendVolumes } from '../engine/post'
import { world } from './managed'

test('C# · filtros de sombra e coeficientes de contato independentes são locais à partida', () => {
  const p = project('Luz e atrito', '3D')
  const obj = entity('Oficina', {
    collider: part('collider', { friction: 0.25 }),
    light: part('light', { type: 'spot', shadows: true }),
    components: [{ id: 'edit', script: 'lamp', enabled: true, values: {} }],
  })
  p.scenes[0].entities.push(obj)
  p.scripts = [{
    id: 'lamp', name: 'Lamp.cs', code: `using UnityEngine;
public class Lamp : MonoBehaviour {
  void Start() {
    var l = GetComponent<Light>();
    if (l.shadows != LightShadows.Soft || l.shadowStrength != 1f) return;
    l.shadows = LightShadows.Hard;
    l.shadowStrength = 1.5f;
    if (l.shadows != LightShadows.Hard || l.shadowStrength != 1f) return;
    l.shadows = LightShadows.None;
    l.shadowStrength = -1f;
    if (l.shadows != LightShadows.None || l.shadowStrength != 0f) return;
    l.shadows = LightShadows.Soft;
    l.shadowStrength = .5f;
    var c = GetComponent<Collider>();
    if (c.staticFriction != .25f) return;
    c.staticFriction = .75f;
    c.dynamicFriction = .125f;
    c.frictionCombine = PhysicsMaterialCombine.Mean;
    if (c.staticFriction == .75f && c.friction == .125f && c.frictionCombine == PhysicsMaterialCombine.Mean)
      Game.Win("OK");
  }
}`,
  }]
  const w = world(validate(p), p.start, {
    sound() {}, stopSound() {}, log(line, error) { assert.ok(!error, line) },
  })
  try {
    w.step()
    assert.equal(w.status, 'won')
    const live = w.find(obj.id)!
    assert.equal(live.light!.hardShadows, false)
    assert.equal(live.light!.shadowStrength, 0.5)
    assert.equal(live.collider!.frictionCombine, 'mean')
    assert.equal(obj.light!.shadowStrength, undefined)
    assert.equal(obj.collider!.staticFriction, undefined)
    assert.equal(obj.collider!.friction, 0.25)
  } finally { w.dispose() }
})

test('Câmera · URP, HDRP, âncora de volume, camadas, ambiente e enumeração no script real', () => {
  const p = project('Câmeras', '3D')
  p.layerNames = Array.from({ length: 16 }, (_, i) => (i === 3 ? 'Jogador' : 'L' + i))
  const s = p.scenes[0],
    c = s.entities[0]
  c.tag = 'MainCamera'
  const anchor = entity('Tripé', { position: vec(1, 2, 3) })
  const hd = entity('HD', { camera: part('camera', { pipelineData: 'hdrp' }) })
  s.entities.push(anchor, hd, entity('Desligada', { active: false, camera: part('camera') }))
  c.components = [{ id: 'inst', script: 'check', enabled: true, values: {} }]
  p.scripts = [
    {
      id: 'check',
      name: 'ColorCheck.cs',
      code: `using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.HighDefinition;
public class ColorCheck : MonoBehaviour {
  void Start() {
    var c = Camera.main;
    var temp = new Camera[Camera.allCamerasCount];
    Debug.Log(Camera.GetAllCameras(temp) + ":" + (temp[0] == c));
    var data = c.GetUniversalAdditionalCameraData();
    data.renderShadows = false;
    data.renderPostProcessing = true;
    data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
    data.volumeLayerMask = LayerMask.GetMask("Jogador", "L7");
    var pivot = GameObject.Find("Tripé");
    data.volumeTrigger = pivot.transform;
    pivot.layer = LayerMask.NameToLayer("Jogador");
    Debug.Log(data.volumeLayerMask.value + ":" + LayerMask.LayerToName(pivot.layer) + ":" + (c.GetComponent<UniversalAdditionalCameraData>() == data));
    var hd = GameObject.Find("HD").GetComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>();
    hd.volumeAnchorOverride = data.volumeTrigger;
    hd.volumeLayerMask = 1 << 5;
    hd.antialiasing = HDAdditionalCameraData.AntialiasingMode.FastApproximateAntialiasing;
    if (hd.antialiasing != HDAdditionalCameraData.AntialiasingMode.FastApproximateAntialiasing ||
        data.antialiasing != AntialiasingMode.FastApproximateAntialiasing) Debug.Log("FXAA ausente");
    Debug.Log(hd.volumeAnchorOverride.name + ":" + (hd.GetComponent<UniversalAdditionalCameraData>() == null));
    c.nearClipPlane = .5f;
    c.farClipPlane = 60;
    c.backgroundColor = Color.green;
    RenderSettings.fogDensity = .125f;
    RenderSettings.fogMode = FogMode.Linear;
    RenderSettings.fog = true;
    RenderSettings.fogStartDistance = 1;
    RenderSettings.fogEndDistance = 6;
    RenderSettings.ambientLight = Color.magenta;
  }
}`,
    },
  ]
  const log: string[] = []
  const w = world(validate(p), p.start, {
    sound() {},
    stopSound() {},
    log(line, error) {
      assert.ok(!error, line)
      if (line.includes(' · ')) log.push(line.split(' · ').at(-1)!)
    },
  })
  try {
    w.step()
    assert.deepEqual(log, ['2:True', '136:Jogador:True', 'Tripé:True'])
    const lens = w.camera!.camera!
    assert.equal(lens.pipelineData, 'urp')
    assert.equal(lens.nearClip, 0.5)
    assert.equal(lens.farClip, 60)
    assert.equal(lens.backgroundColor, '#00ff00')
    assert.equal(lens.volumeAnchor, anchor.id)
    assert.equal(lens.renderShadows, false)
    assert.equal(lens.postProcessing, true)
    assert.equal(lens.fxaa, true)
    assert.equal(w.scene.entities.find((e) => e.id === hd.id)!.camera?.fxaa, true)
    assert.equal(lens.cullingMask, undefined)
    assert.equal(w.scene.entities.find((e) => e.id === hd.id)!.camera?.volumeMask, 32)
    assert.equal(w.scene.fogMode, 'linear')
    assert.equal(w.scene.fog, 1)
    assert.equal(w.scene.fogDensity, 0.125)
    assert.equal(w.scene.ambientGround, '#ff00ff')
    assert.equal(w.scene.ambient, '#ff00ff')
    assert.equal(c.camera?.nearClip, undefined)
    assert.equal(s.fog, 0)
    const [a, b] = instantiate([w.camera!, w.scene.entities.find((e) => e.id === anchor.id)!])
    assert.equal(a.camera?.volumeAnchor, b.id)
    assert.notEqual(b.id, anchor.id)
  } finally {
    w.dispose()
  }
})

test('Skybox · seleção da luz pelo script, rotação ao vivo e retorno ao modo automático', () => {
  const p = project('Sol e lua', '3D', 'space')
  const s = p.scenes[0]
  assert.equal(s.sky, 'skybox')
  const other = entity('Oeste', { light: part('light', { type: 'sun', power: 0.5 }) })
  other.components = [{ id: 'probe', script: 'solar', enabled: true, values: {} }]
  s.entities.push(other)
  p.scripts = [{
    id: 'solar',
    name: 'Solar.cs',
    code: `using UnityEngine;
public class Solar : MonoBehaviour {
  void Start() {
    var source = GetComponent<Light>();
    Debug.Log(RenderSettings.sun.gameObject.name);
    RenderSettings.sun = source;
    Debug.Log(RenderSettings.sun.gameObject.name);
    RenderSettings.sun.transform.localEulerAngles = new Vector3(-20, 155, 0);
    source.intensity = 0;
    Debug.Log(RenderSettings.sun.gameObject.name);
    source.enabled = false;
    Debug.Log(RenderSettings.sun.gameObject.name);
    source.enabled = true;
    RenderSettings.sun = null;
    Debug.Log(RenderSettings.sun.gameObject.name);
    RenderSettings.sun = source;
  }
}`,
  }]
  const log: string[] = []
  const w = world(validate(p), p.start, {
    sound() {}, stopSound() {},
    log(line, error) {
      assert.ok(!error, line)
      if (line.includes(' · ')) log.push(line.split(' · ').at(-1)!)
    },
  })
  try {
    w.step()
    assert.deepEqual(log, ['Sol', 'Oeste', 'Oeste', 'Sol', 'Sol'])
    assert.equal(w.scene.sun, other.id)
    assert.deepEqual(w.scene.entities.find(e => e.id === other.id)?.rotation.map(Math.round), [-20, 155, 0])
    assert.equal(s.sun, undefined)
    assert.deepEqual(other.rotation, [0, 0, 0])
  } finally {
    w.dispose()
  }
})

test('Volumes · mistura linear RGB, tonalização, filtro por camada e herança de parâmetros', () => {
  const base: Volume = {
    name: 'Primeiro',
    enabled: true,
    weight: 1,
    local: false,
    center: [0, 0, 0],
    radius: 2,
    falloff: 1,
    exposure: 0,
    contrast: 0,
    saturation: 0,
    temperature: 0,
    vignette: 0,
    distortion: 0,
    fringe: 0,
    grain: 0,
    tint: '#ffffff',
    filmic: 0,
    bloom: 0,
    threshold: 1,
    spread: 1,
  }
  const eye = new Vector3()
  const before = blendVolumes([base], eye)!
  assert.deepEqual(before.mixRed.toArray(), [1, 0, 0, 0])
  assert.deepEqual(before.splitHighlights.toArray(), [0, 0, 0, 0])
  const mixer: Volume = {
    ...base,
    layer: 3,
    mixRR: 0,
    mixRB: 1,
    mixGB: -1.5,
    weight: 0.5,
    overrides: ['mixRR', 'mixRB', 'mixGB'],
  }
  const tones: Volume = {
    ...base,
    layer: 2,
    splitHighlights: '#ff8080',
    splitShadows: '#008080',
    splitBalance: -0.5,
    overrides: ['splitHighlights', 'splitShadows', 'splitBalance'],
  }
  const result = blendVolumes([mixer, tones], eye)!
  assert.deepEqual(result.mixRed.toArray(), [0.5, 0, 0.5, 1])
  assert.deepEqual(result.mixGreen.toArray(), [0, 1, -0.75, 0])
  assert.deepEqual(result.splitShadows.toArray(), [-1, 0, 0, -0.5])
  assert.deepEqual(result.splitHighlights.toArray(), [1, 0, 0, 1])
  assert.equal(blendVolumes([mixer, tones], eye, 0), null)
  const fxaa = blendVolumes([], eye, 0, undefined, true)!
  assert.equal(fxaa.glare.w, 2)
  assert.deepEqual(fxaa.film.toArray(), [1, 1, 1, 0])
  assert.equal(blendVolumes([mixer, tones], eye, 4)!.mixRed.w, 0)
  assert.equal(blendVolumes([mixer, tones], eye, 8)!.splitHighlights.w, 0)
  const volume: Volume = {
    ...mixer,
    owner: 'zone',
    ownerOrigin: [2, 0, 0],
    ownerScale: [2, 1, 1],
    center: [4, 0, 0],
    boxSize: [2, 1, 1],
    falloff: 0,
    local: true,
  }
  const zone = { world: new Matrix4().makeScale(2, 1, 1).setPosition(2, 0, 0), active: true, layer: 2 }
  const blend = (x: number, z = 0) => blendVolumes([volume], new Vector3(x, 0, z), 4, () => zone)
  assert.ok(blend(4))
  assert.equal(blend(2), null)
  zone.world
    .makeRotationY(Math.PI / 2)
    .scale(new Vector3(4, 1, 1))
    .setPosition(3, 0, 0)
  assert.ok(blend(3, -5))
  assert.equal(blend(3, -7), null)
  assert.equal(blend(4), null)
  zone.active = false
  assert.equal(blend(3, -5), null)
  zone.active = true
  zone.layer = 3
  assert.equal(blend(3, -5), null)
  zone.layer = 2
  delete volume.boxSize
  volume.radius = 2
  assert.ok(blend(6, -4))
  assert.equal(blend(8, -4), null)
  assert.equal(
    blendVolumes([volume], eye, 4, () => undefined),
    null,
  )
  const p = project('Volumes', '3D')
  p.scenes[0].volumes = [mixer, tones]
  assert.deepEqual(validate(p).scenes[0].volumes, [mixer, tones])
  mixer.mixRR = 3
  assert.throws(() => validate(p))
  mixer.mixRR = 0
  mixer.layer = 16
  assert.throws(() => validate(p))
})
