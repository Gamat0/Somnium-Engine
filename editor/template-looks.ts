// SPDX-License-Identifier: MIT
import { clone, type Project, type Volume } from '../engine/model'

// O mesmo catálogo alimenta o Hub nativo, a Web e as capas de cada projeto.
// Cada perfil modifica apenas os canais listados. O restante vem da cena.
type Channel = NonNullable<Volume['overrides']>[number]
function profile(name: string, values: Partial<Pick<Volume, Channel>>): Volume {
  return {
    name: 'Estilo • ' + name,
    weight: 1,
    enabled: true,
    local: false,
    center: [0, 0, 0],
    radius: 5,
    falloff: 0,
    priority: 100,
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
    ...values,
    overrides: Object.keys(values) as Channel[],
  }
}

export function neutralVolume(): Volume {
  const v = profile('Neutro', {})
  v.name = 'Volume'
  v.overrides = []
  return v
}

export const templateLooks = [
  { key: 'original', name: 'Original', profile: null },
  {
    key: 'amber',
    name: 'Âmbar',
    profile: profile('Âmbar', {
      tint: '#ffe0bc',
      temperature: 0.46,
      exposure: 0.19,
      contrast: 0.08,
      saturation: 0.08,
      bloom: 0.28,
      threshold: 0.64,
      spread: 1.45,
      bloomTint: '#ffbe71',
      vignette: 0.21,
      vignetteColor: '#3c100a',
      splitShadows: '#786c97',
      splitHighlights: '#aa9272',
      splitBalance: 0.06,
    }),
  },
  {
    key: 'moon',
    name: 'Luar',
    profile: profile('Luar', {
      exposure: -0.78,
      temperature: -0.5,
      tint: '#a8caff',
      contrast: 0.04,
      saturation: -0.12,
      bloom: 0.38,
      threshold: 0.54,
      spread: 1.8,
      bloomTint: '#8becff',
      vignette: 0.42,
      vignetteColor: '#05132e',
      splitShadows: '#686da9',
      splitHighlights: '#65968b',
      splitBalance: 0.04,
    }),
  },
  {
    key: 'noir',
    name: 'Noir',
    profile: profile('Noir', {
      saturation: -1,
      contrast: 0.19,
      exposure: 0.04,
      grain: 0.29,
      grainResponse: 0.85,
      bloom: 0.17,
      threshold: 0.74,
      spread: 1.6,
      bloomTint: '#ffffff',
      vignette: 0.47,
      vignetteColor: '#030303',
      vignetteSmoothness: 0.45,
      distortion: -0.09,
      lensScale: 1.02,
      lensAxisX: 1,
      lensAxisY: 0.56,
    }),
  },
] as const
export type TemplateLook = (typeof templateLooks)[number]['key']

export function applyTemplateLook(p: Project, look: TemplateLook): Project {
  const entry = templateLooks.find((item) => item.key === look)
  if (!entry) throw new Error('Estilo de projeto desconhecido')
  if (!entry.profile) return p
  const sizes = new Map(p.scenes.map((s) => [s.id, (s.volumes?.length ?? 0) + 1]))
  if (
    p.scenes.some(
      (s) =>
        (sizes.get(s.id) ?? 1) +
          (s.additive ?? []).reduce((sum, link) => sum + (sizes.get(link.scene) ?? 0), 0) >
        16,
    )
  )
    throw new Error('A composição atingiu o limite de 16 volumes')
  for (const scene of p.scenes) {
    const list = (scene.volumes ??= [])
    const layer = clone(entry.profile)
    layer.priority = Math.max(layer.priority ?? 100, ...list.map((v) => (v.priority ?? 0) + 1))
    list.push(layer)
  }
  return p
}
