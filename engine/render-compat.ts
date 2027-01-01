// SPDX-License-Identifier: MIT
import type { Entity, Project, Scene } from './model'

const clamp = (v: number, low: number, high: number) => Math.max(low, Math.min(high, v))
const fogModes = ['linear', 'exp', 'exp2'] as const
const lights = ['spot', 'sun', 'point', 'ambient', 'global2d', 'spot2d'] as const
const color = (s: string) => /^#[0-9a-f]{6}$/i.test(s)

// Os dados pertencem à cena em execução. A troca de cena restaura os valores de autoria.
export function environment(scene: Scene, key: string, text: string, n: number, write: boolean) {
  const enabled = scene.fogEnabled ?? scene.fog > 0
  const density = scene.fogDensity ?? (scene.fogMode !== 'linear' && scene.fog > 0 ? scene.fog : 0.01)
  if (write) {
    if (key === 'fog' || key === 'density' || key === 'mode') {
      scene.fogDensity = key === 'density' ? clamp(n, 0, 1) : density
      scene.fogEnabled = key === 'fog' ? !!n : enabled
      if (key === 'mode') scene.fogMode = fogModes[n - 1] ?? 'exp2'
      scene.fog = !scene.fogEnabled ? 0 : scene.fogMode === 'linear' ? 1 : scene.fogDensity
    }
    if (key === 'start') scene.fogStart = clamp(n, 0, 999999)
    if (key === 'end') scene.fogEnd = clamp(n, 0, 1e6)
    if (key === 'power') scene.power = clamp(n, 0, 100)
    if (color(text)) {
      if (key === 'fogColor') scene.fogColor = text
      if (key === 'ambient' || key === 'sky') scene.ambient = text
      if (key === 'ambient' || key === 'ground') scene.ambientGround = text
    }
  }
  switch (key) {
    case 'fog':
      return String(+(scene.fogEnabled ?? scene.fog > 0))
    case 'density':
      return String(scene.fogDensity ?? density)
    case 'mode':
      return String(fogModes.indexOf(scene.fogMode ?? 'exp2') + 1)
    case 'start':
      return String(scene.fogStart ?? 0)
    case 'end':
      return String(scene.fogEnd ?? 300)
    case 'power':
      return String(scene.power)
    case 'fogColor':
      return scene.fogColor ?? scene.background
    case 'sky':
    case 'ambient':
      return scene.ambient
    case 'ground':
      return scene.ambientGround ?? '#d2bcda'
    default:
      return ''
  }
}

export function layerName(p: Project, index: number) {
  if (!Number.isInteger(index) || index < 0 || index > 15) return ''
  return p.layerNames?.[index] ?? (index === 0 ? 'Padrão' : 'Camada ' + index)
}

export function lightSetting(e: Entity, field: string, n: number, write: boolean) {
  const l = e.light
  if (!l) return ''
  if (write && Number.isFinite(n)) {
    if (field === 'enabled') l.enabled = !!n
    if (field === 'type' && lights[n]) {
      if (lights[n] === 'spot2d' && l.type !== 'spot2d' && !(l.range > 0)) l.range = 5
      l.type = lights[n]
      l.aimFromRotation = l.type === 'sun'
    }
    if (field === 'range') l.range = clamp(n, l.type === 'spot2d' || l.type === 'global2d' ? 0 : 0.01, 1e6)
    if (field === 'innerRadius') l.innerRadius = clamp(n, 0, 1e6)
    if (field === 'outerAngle2D') l.outerAngle2D = clamp(n, 0, 360)
    if (field === 'innerAngle2D') l.innerAngle2D = clamp(n, 0, 360)
    if (field === 'falloff2D') l.falloff2D = clamp(n, 0, 1)
    if (field === 'shadows') {
      l.shadows = !!n
      if (n) l.hardShadows = n === 1
    }
    if (field === 'shadowStrength') l.shadowStrength = clamp(n, 0, 1)
    if (field === 'spotAngle') {
      const inside = (l.spotAngle ?? 120) * (1 - (l.penumbra ?? 0))
      l.spotAngle = clamp(n, 1, 178)
      l.penumbra = 1 - Math.min(inside / l.spotAngle, 1)
    }
    if (field === 'innerSpotAngle') l.penumbra = 1 - clamp(n / (l.spotAngle ?? 120), 0, 1)
    if (color(field)) l.color = field
  }
  switch (field) {
    case 'enabled':
      return String(+(l.enabled !== false))
    case 'type':
      return String(lights.indexOf(l.type))
    case 'range':
      return String(l.range)
    case 'innerRadius':
      return String(l.innerRadius ?? 0)
    case 'outerAngle2D':
    case 'innerAngle2D':
      return String(l[field] ?? 360)
    case 'falloff2D':
      return String(l.falloff2D ?? 0.5)
    case 'shadows':
      return l.shadows ? (l.hardShadows ? '1' : '2') : '0'
    case 'shadowStrength':
      return String(l.shadowStrength ?? 1)
    case 'spotAngle':
      return String(l.spotAngle ?? 120)
    case 'innerSpotAngle':
      return String((l.spotAngle ?? 120) * (1 - (l.penumbra ?? 0)))
    default:
      return l.color
  }
}
