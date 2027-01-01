// SPDX-License-Identifier: MIT
import type { Entity, Scene, Volume } from './model'

type Channel = NonNullable<Volume['overrides']>[number]
const effects = new Set([
  'Bloom',
  'Vignette',
  'ColorAdjustments',
  'WhiteBalance',
  'ChannelMixer',
  'SplitToning',
  'LiftGammaGain',
  'ChromaticAberration',
  'FilmGrain',
  'LensDistortion',
  'Tonemapping',
])
const unit = [0, 1] as const
const signed = [-1, 1] as const
const mixer = [-2, 2] as const
// Valide a mensagem recebida da VM antes de alterar o perfil da cena.
export const volumeChannels: Record<Channel, readonly [number, number] | 'color'> = {
  bloom: [0, 4],
  threshold: [0, 8],
  spread: [0.25, 4],
  vignette: unit,
  vignetteColor: 'color',
  vignetteSmoothness: [0.01, 1],
  vignetteX: unit,
  vignetteY: unit,
  exposure: [-6, 6],
  contrast: signed,
  saturation: signed,
  hue: signed,
  tint: 'color',
  temperature: signed,
  whiteTint: signed,
  mixRR: mixer,
  mixRG: mixer,
  mixRB: mixer,
  mixGR: mixer,
  mixGG: mixer,
  mixGB: mixer,
  mixBR: mixer,
  mixBG: mixer,
  mixBB: mixer,
  splitShadows: 'color',
  splitHighlights: 'color',
  splitBalance: signed,
  liftR: [0, 2],
  liftG: [0, 2],
  liftB: [0, 2],
  liftW: signed,
  gammaR: [0, 2],
  gammaG: [0, 2],
  gammaB: [0, 2],
  gammaW: signed,
  gainR: [0, 2],
  gainG: [0, 2],
  gainB: [0, 2],
  gainW: signed,
  fringe: unit,
  grain: unit,
  distortion: signed,
  lensX: unit,
  lensY: unit,
  lensAxisX: unit,
  lensAxisY: unit,
  lensScale: [0.01, 5],
  bloomTint: 'color',
  grainResponse: unit,
  filmic: unit,
}
const keys = Object.keys(volumeChannels) as Channel[]
const clamp = (n: number, low: number, high: number) => Math.max(low, Math.min(high, n))
const byPriority = (a: Volume, b: Volume) => (a.priority ?? 0) - (b.priority ?? 0)

export function addVolume(scene: Scene, owner: Entity) {
  const list = (scene.volumes ??= [])
  if (list.length >= 16 || list.some((v) => v.owner === owner.id)) return false
  list.push({
    owner: owner.id,
    name: owner.name || 'Volume',
    layer: owner.renderLayer ?? 0,
    enabled: true,
    weight: 1,
    priority: 0,
    effects: [],
    overrides: [],
    local: false,
    center: [0, 0, 0],
    radius: 5,
    falloff: 0,
    quadraticFalloff: true,
    exposure: 0,
    contrast: 0,
    saturation: 0,
    temperature: 0,
    filmic: 0,
    tint: '#ffffff',
    vignette: 0,
    distortion: 0,
    fringe: 0,
    grain: 0,
    bloom: 0,
    threshold: 1,
    spread: 1,
  })
  list.sort(byPriority)
  return true
}

function applyProfile(layer: Volume, json: string) {
  const data = JSON.parse(json)
  const fields = data?.fields
  if (!fields || typeof fields !== 'object' || !Array.isArray(data.effects)) return false
  const active: Channel[] = []
  let dirty = false
  for (const key of keys) {
    if (!Object.hasOwn(fields, key)) continue
    const bounds = volumeChannels[key]
    let value = fields[key]
    if (bounds === 'color') {
      if (typeof value !== 'string' || !/^#[0-9a-f]{6}$/i.test(value)) continue
    } else {
      if (!Number.isFinite(value)) continue
      value = clamp(value, ...bounds)
    }
    active.push(key)
    if (layer[key] === value) continue
    Object.assign(layer, { [key]: value })
    dirty = true
  }
  layer.effects = [...new Set<string>(data.effects.filter((name: string) => effects.has(name)))]
  const previous = layer.overrides ?? keys
  if (previous.length !== active.length || active.some((key) => !previous.includes(key))) dirty = true
  layer.overrides = active
  return dirty
}

export function volumeCall(
  scene: Scene,
  owner: Entity | undefined,
  key: string,
  x: number,
  write: boolean,
  changed: (structure: boolean, bindings?: boolean) => void,
) {
  const layer = owner && scene.volumes?.find((v) => v.owner === owner.id)
  if (key === 'present') return layer ? '1' : '0'
  if (!layer) return ''
  if (!write) {
    if (key === 'profile') return JSON.stringify(layer)
    if (key === 'enabled') return layer.enabled ? '1' : '0'
    if (key === 'global') return layer.local ? '0' : '1'
    if (key === 'weight' || key === 'priority' || key === 'falloff') return String(layer[key] ?? 0)
    return ''
  }
  if (key.startsWith('profile:')) {
    if (applyProfile(layer, key.slice(8))) changed(true, false)
    return ''
  }
  if (key === 'enabled' && layer.enabled !== !!x) layer.enabled = !!x
  else if (key === 'global' && layer.local !== !x) layer.local = !x
  else if (key === 'weight' && layer.weight !== clamp(x, 0, 1)) layer.weight = clamp(x, 0, 1)
  else if (key === 'falloff' && layer.falloff !== clamp(x, 0, 1e5)) layer.falloff = clamp(x, 0, 1e5)
  else if (key === 'priority' && (layer.priority ?? 0) !== x) {
    layer.priority = x
    scene.volumes!.sort(byPriority)
  } else return ''
  changed(true, false)
  return ''
}
