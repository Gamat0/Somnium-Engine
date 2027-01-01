// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { Vector3 } from 'three'
import { attachVolumes, copyVolumes, entity, instantiate, part, project, validate } from '../engine/model'
import { addVolume } from '../engine/volume-api'
import { blendVolumes } from '../engine/post'
import { world } from './managed'

function fixture(name: string, code: string) {
  const p = project(name, '3D')
  const scene = p.scenes[0]
  const owner = entity('Perfil', {
    components: [{ id: 'probe', script: 'probe', enabled: true, values: {} }],
  })
  const other = entity('Outro volume')
  scene.entities.push(owner, other)
  assert.ok(addVolume(scene, owner))
  assert.ok(addVolume(scene, other))
  assert.ok(!addVolume(scene, owner))
  const [layer, spare] = scene.volumes!
  layer.effects = ['Bloom', 'FilmGrain']
  layer.overrides = ['bloom', 'temperature']
  layer.bloom = 0.25
  layer.temperature = 0.15
  spare.priority = 2
  p.scripts = [{ id: 'probe', name: name + '.cs', code }]
  const messages: string[] = []
  const w = world(validate(p), p.start, {
    sound() {},
    stopSound() {},
    log(line, error) {
      if (error || line.includes(' · ')) messages.push(line.slice(line.indexOf(' · ') + 3))
    },
  })
  return { w, messages, layer, live: () => w.scene.volumes!.find((v) => v.owner === owner.id)! }
}

test('Volumes · copiar uma hierarquia atualiza o vínculo e mantém os parâmetros independentes', () => {
  const s = project('Zona', '3D').scenes[0]
  const region = entity('Região')
  const owner = entity('Efeito', { parent: region.id })
  region.camera = part('camera', { volumeAnchor: owner.id })
  const source = [region, owner]
  s.entities.push(...source)
  assert.ok(addVolume(s, owner))
  const v = s.volumes![0]
  v.priority = 4
  v.local = true
  v.center = [1, 2, 3]
  const independent = { ...v, owner: undefined, priority: 5 }
  s.volumes!.push(independent)
  const batch = instantiate(source)
  const added = copyVolumes(s.volumes, source, batch)
  assert.equal(added.length, 1)
  assert.equal(added[0].owner, batch[1].id)
  assert.equal(added[0].owner, batch[0].camera!.volumeAnchor)
  added[0].center[0] = 50
  assert.equal(v.center[0], 1)
  attachVolumes(s, added)
  assert.deepEqual(
    s.volumes!.map((p) => p.owner),
    [owner.id, batch[1].id, undefined],
  )
})

test('Volumes · Instantiate cria um perfil independente e Destroy libera o vínculo', () => {
  const { w, messages } = fixture(
    'CopyVolume',
    `using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
public class CopyVolume : MonoBehaviour {
    GameObject clone;
    int frames;
    void Start() {
        var other = GameObject.Find("Outro volume");
        var v = other.GetComponent<Volume>();
        v.weight = .5f;
        v.profile.Add<Bloom>().intensity.Override(.75f);
        clone = Instantiate(other);
        var copy = clone.GetComponent<Volume>();
        Debug.Log(copy.weight + ":" + (copy.priority == v.priority));
        if (!copy.profile.TryGet(out Bloom glow)) return;
        Debug.Log(glow.intensity.value);
        copy.weight = .25f;
        glow.intensity.Override(2);
    }
    void Update() {
        if (++frames == 2) Destroy(clone);
    }
}`,
  )
  try {
    w.step()
    assert.deepEqual(messages, ['0.5:True', '0.75'])
    const name = (id: string) => w.scene.entities.find((e) => e.id === id)?.name
    const original = w.scene.volumes!.find((v) => name(v.owner!) === 'Outro volume')!
    const copied = w.scene.volumes!.find((v) => name(v.owner!) === 'Outro volume(Clone)')!
    assert.equal(copied.bloom, 2)
    assert.equal(copied.weight, 0.25)
    assert.equal(original.bloom, 0.75)
    assert.equal(original.weight, 0.5)
    w.step()
    w.step()
    assert.equal(w.scene.volumes!.length, 2)
    assert.ok(!w.scene.volumes!.some((v) => v.owner === copied.owner))
  } finally {
    w.dispose()
  }
})

test('Volumes · exemplo Clima do guia cria o volume e alterna seu peso', () => {
  const code = readFileSync('docs/Volumes-CSharp.md', 'utf8').split('```csharp')[1].split('```')[0]
  const p = project('Clima', '3D')
  const target = entity('Clima', {
    components: [{ id: 'clima', script: 'clima', enabled: true, values: {} }],
  })
  p.scenes[0].entities.push(target)
  p.scripts = [{ name: 'Clima.cs', id: 'clima', code }]
  const w = world(validate(p))
  try {
    w.step()
    const layer = w.scene.volumes![0]
    assert.equal(layer.owner, target.id)
    assert.equal(layer.bloom, 1.2)
    assert.equal(layer.vignette, 0.65)
    assert.equal(layer.weight, 1)
    w.input.press('KeyH')
    w.step()
    assert.equal(layer.weight, 0)
    w.input.release('KeyH')
    w.step()
    w.input.press('KeyH')
    w.step()
    assert.equal(layer.weight, 1)
    assert.equal(p.scenes[0].volumes?.length ?? 0, 0)
  } finally {
    w.dispose()
  }
})

test('Volumes · TryGet, perfil local, peso, ordem, parâmetros em espera e restauração', () => {
  const { w, messages, layer, live } = fixture(
    'LocalVolume',
    `using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
public class LocalVolume : MonoBehaviour {
    Volume volume;
    VolumeProfile source;
    Bloom glow;
    Vignette edge;
    int frame;
    void Start() {
        volume = GetComponent<Volume>();
        source = volume.sharedProfile;
        Debug.Log(volume.isActiveAndEnabled + ":" + volume.HasInstantiatedProfile() + ":" + source.components.Count);
        var profile = volume.profile;
        if (!profile.TryGet(out Bloom first)) return;
        glow = first;
        Debug.Log(volume.HasInstantiatedProfile() + ":" + glow.intensity.value + ":" +
            profile.Has<WhiteBalance>() + ":" + profile.Has<FilmGrain>() + ":" + profile.Has<Vignette>());
        profile.TryGet<WhiteBalance>(out var balance);
        Debug.Log((Mathf.Abs(balance.temperature.value - 15) < .0001f) + ":" +
            glow.intensity.overrideState + ":" + glow.threshold.overrideState);
        volume.priority = 5;
        volume.weight = .5f;
        volume.isGlobal = false;
        volume.blendDistance = 7;
        glow.intensity.Override(1.75f);
        glow.scatter.Override(.4f);
        glow.threshold.Override(.5f);
        edge = profile.Add<Vignette>();
        edge.center.Override(new Vector2(.25f, .75f));
        edge.intensity.Override(.8f);
        edge.color.Override(Color.green);
        source.TryGet(out Bloom shared);
        Debug.Log(shared.intensity.value + ":" + edge.IsActive() + ":" + edge.AnyPropertiesIsOverridden());
    }
    void Update() {
        switch (++frame) {
        case 2:
            glow.active = false;
            edge.center.overrideState = false;
            edge.smoothness.value = .75f;
            break;
        case 3:
            glow.intensity.value = 2;
            volume.weight = .5f;
            edge.smoothness.value = .65f;
            break;
        case 4:
            glow.active = true;
            edge.smoothness.overrideState = true;
            volume.enabled = false;
            break;
        case 5:
            volume.enabled = true;
            volume.isGlobal = true;
            volume.profile = null;
            Debug.Log(volume.HasInstantiatedProfile() + ":" + volume.profile.Has<Vignette>());
            break;
        }
    }
}`,
  )
  try {
    w.step()
    assert.deepEqual(messages, [
      'True:False:3',
      'True:0.25:True:True:False',
      'True:True:False',
      '0.25:True:True',
    ])
    assert.equal(w.scene.volumes?.at(-1), live())
    assert.equal(live().local, true)
    assert.equal(live().falloff, 7)
    assert.equal(live().weight, 0.5)
    assert.equal(live().bloom, 1.75)
    assert.equal(layer.bloom, 0.25)
    assert.ok(Math.abs(live().threshold - 0.21404114) < 1e-6)
    assert.equal(live().spread, 1.75)
    assert.equal(live().vignetteX, 0.25)
    assert.equal(live().vignetteY, 0.25)
    assert.equal(live().vignetteColor, '#00ff00')
    const grade = blendVolumes([live()], new Vector3())!
    assert.equal(grade.glare.x, 0.875)
    assert.equal(grade.lens.x, 0.4)
    assert.equal(grade.balance.z, -0.125)
    assert.equal(grade.balance.w, 0.125)
    w.step()
    for (const key of [
      'bloom',
      'spread',
      'threshold',
      'vignetteX',
      'vignetteY',
      'vignetteSmoothness',
    ] as const)
      assert.ok(!live().overrides!.includes(key))
    const unchanged = w.scene
    w.step()
    assert.equal(w.scene, unchanged)
    w.step()
    assert.equal(live().bloom, 2)
    assert.equal(live().vignetteSmoothness, 0.65)
    assert.equal(blendVolumes([live()], new Vector3()), null)
    w.step()
    assert.equal(messages.at(-1), 'False:False')
    assert.equal(live().local, false)
    assert.equal(live().bloom, 0.25)
    assert.deepEqual([...live().overrides!].sort(), ['bloom', 'temperature'])
  } finally {
    w.dispose()
  }
})

test('Volumes · perfil HDRP compartilhado, criação em execução e onze efeitos', () => {
  const { w, messages, live } = fixture(
    'DynamicVolume',
    `using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
public class DynamicVolume : MonoBehaviour {
    VolumeProfile look;
    Volume added;
    int frame;
    void Start() {
        var a = GetComponent<Volume>();
        var target = new GameObject("Luz");
        added = target.AddComponent<Volume>();
        look = ScriptableObject.CreateInstance<VolumeProfile>();
        added.sharedProfile = look;
        a.sharedProfile = look;
        var grade = look.Add<ColorAdjustments>();
        grade.contrast.Override(25);
        grade.saturation.Override(-60);
        grade.colorFilter.Override(Color.red);
        grade.postExposure.Override(1.5f);
        grade.hueShift.Override(-90);
        look.Add<WhiteBalance>().tint.Override(-25);
        var mix = look.Add<ChannelMixer>(true);
        mix.redOutGreenIn.value = 125;
        mix.blueOutRedIn.value = -40;
        var rodas = look.Add<LiftGammaGain>();
        rodas.lift.Override(new Vector4(.75f, 1, 1, -.25f));
        rodas.gamma.Override(new Vector4(1, 1.25f, 1, .125f));
        rodas.gain.Override(new Vector4(1, 1, .5f, 0));
        var split = look.Add<SplitToning>();
        split.shadows.Override(Color.cyan);
        split.highlights.Override(Color.yellow);
        split.balance.Override(-50);
        look.Add<LensDistortion>().intensity.Override(-.5f);
        look.Add<ChromaticAberration>().intensity.Override(.8f);
        look.Add<FilmGrain>().intensity.Override(3);
        look.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
        look.Add<Bloom>().intensity.Override(.5f);
        look.Add<Vignette>().intensity.Override(.125f);
        Debug.Log(look.components.Count + ":" + mix.IsActive() + ":" + (added == target.GetComponent<Volume>()));
    }
    void Update() {
        if (++frame != 2) return;
        added.profile.TryGet(out ChannelMixer own);
        own.SetAllOverridesTo(false);
        added.profile.TryGet(out LiftGammaGain local);
        local.gamma.overrideState = false;
        look.Remove<FilmGrain>();
        look.TryGet(out Vignette edge);
        edge.active = false;
        Debug.Log(own.AnyPropertiesIsOverridden() + ":" + look.Has<FilmGrain>() + ":" + added.profile.Has<FilmGrain>());
    }
}`,
  )
  try {
    w.step()
    assert.deepEqual(messages, ['11:True:True'])
    const extra = w.scene.volumes!.find((v) => v.owner === w.find('Luz')?.id)!
    assert.equal(extra.enabled, true)
    assert.deepEqual(extra.overrides, live().overrides)
    assert.equal(extra.contrast, 0.25)
    assert.equal(extra.saturation, -0.6)
    assert.equal(extra.exposure, 1.5)
    assert.equal(extra.tint, '#ff0000')
    assert.equal(extra.hue, -0.5)
    assert.equal(extra.whiteTint, -0.25)
    assert.equal(extra.fringe, 0.8)
    assert.equal(extra.grain, 1)
    assert.equal(extra.filmic, 1)
    assert.equal(extra.distortion, -0.5)
    assert.equal(extra.mixRR, 1)
    assert.equal(extra.mixRG, 1.25)
    assert.equal(extra.mixBR, -0.4)
    assert.ok(extra.effects!.includes('LiftGammaGain'))
    assert.equal(extra.splitBalance, -0.5)
    assert.equal(extra.splitShadows, '#00ffff')
    assert.equal(extra.splitHighlights, '#ffeb04')
    const grade = blendVolumes([extra], new Vector3())!
    assert.deepEqual(grade.liftGrade.toArray(), [0.75, 1, 1, -0.25])
    assert.deepEqual(grade.gammaGrade.toArray(), [1, 1.25, 1, 0.125])
    assert.deepEqual(grade.gainGrade.toArray(), [1, 1, 0.5, 0])
    assert.deepEqual(grade.mixRed.toArray(), [1, 1.25, 0, 1])
    assert.equal(grade.splitHighlights.w, 1)
    w.step()
    assert.equal(messages.at(-1), 'False:False:True')
    assert.ok(!extra.overrides!.includes('mixRG'))
    assert.ok(!extra.overrides!.some((key) => key.startsWith('gamma')))
    assert.equal(live().overrides!.filter((key) => key.startsWith('gamma')).length, 4)
    assert.deepEqual(blendVolumes([extra], new Vector3())!.gammaGrade.toArray(), [1, 1, 1, 0])
    assert.ok(live().overrides!.includes('mixRG'))
    assert.ok(extra.overrides!.includes('grain'))
    assert.ok(!live().overrides!.includes('grain'))
    assert.ok(!live().overrides!.includes('vignette'))
  } finally {
    w.dispose()
  }
})
