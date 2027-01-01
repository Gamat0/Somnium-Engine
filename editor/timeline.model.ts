// SPDX-License-Identifier: MIT
import type { Entity, Track } from '../engine/model'
import { tracks } from '../engine/model'

export type Clip = NonNullable<Entity['animator']>
export type Frame = Clip['keys'][number]
export type Point = Frame & { index: number }

export const trackLabels: Record<Track, string> = {
  x: 'Posição X',
  y: 'Posição Y',
  z: 'Posição Z',
  rx: 'Rotação X',
  ry: 'Rotação Y',
  rz: 'Rotação Z',
  sx: 'Escala X',
  sy: 'Escala Y',
  sz: 'Escala Z',
  opacity: 'Opacidade',
  intensity: 'Luz',
}
export const properties: [string, string][] = tracks.map((k) => [k, trackLabels[k]])
export const easing: [string, string][] = [
  ['linear', 'Linear'],
  ['smooth', 'Suave'],
  ['step', 'Degrau'],
]
export const clamp = (value: number, min: number, max: number) => Math.max(min, Math.min(value, max))
export const round = (time: number) => Number(time.toFixed(3))
export const format = (n: number) => String(round(n)).replace('.', ',')
export const seconds = (n: number, duration: number) => clamp(round(n), 0, duration)
export const limit = (track: Track, value: number) =>
  clamp(value, track === 'intensity' || track === 'opacity' ? 0 : -1e6, track === 'opacity' ? 1 : 1e6)
export const same = (a: number, b: number) => Math.abs(a - b) < 0.0005

// O índice no arquivo identifica o quadro durante a edição, mesmo ao cruzar outra chave.
export function rows(keys: Frame[], selected: Track) {
  const groups = new Map<Track, Point[]>([[selected, []]])
  keys.forEach((key, index) => {
    if (!groups.has(key.track)) groups.set(key.track, [])
    groups.get(key.track)!.push({ ...key, index })
  })
  return tracks
    .filter((track) => groups.has(track))
    .map((track) => {
      const points = groups.get(track)!.sort((a, b) => a.time - b.time)
      const values = points.map((k) => k.value)
      const min = values.length ? Math.min(...values) : 0
      const max = values.length ? Math.max(...values) : 0
      return { track, points, min, max }
    })
}

// Prefira um intervalo visível ao duplicar. Se o fim do clipe estiver cheio,
// procure também antes da chave e, por fim, em intervalos de 1 ms.
export function freeTime(points: Point[], at: number, duration: number, step: number) {
  const used = new Set(points.map((k) => round(k.time)))
  const start = seconds(at, duration)
  for (const interval of [step, 0.001]) {
    for (let i = 0; i <= used.size; i++) {
      const a = round(start + i * interval),
        b = round(start - i * interval)
      if (a > duration && b < 0) break
      if (a <= duration && !used.has(a)) return a
      if (b >= 0 && !used.has(b)) return b
    }
  }
}

// A régua muda de escala sem multiplicar marcas para animações longas.
export function ruler(duration: number, width: number) {
  const target = (duration * 58) / width
  const unit = Math.pow(10, Math.floor(Math.log10(target)))
  const major = Math.max(0.001, [1, 2, 5, 10].find((n) => unit * n >= target)! * unit)
  const minor = Math.max(0.001, major / (major === unit * 2 ? 4 : 5))
  const ticks = [0]
  for (let t = major; t < duration; t += major)
    if (((duration - t) * width) / duration > 46) ticks.push(round(t))
  ticks.push(duration)
  return { major, minor, ticks }
}

export { clipCursor as cursor } from '../engine/animation'

export function ordinate(value: number, min: number, max: number) {
  return min === max ? 50 : 88 - (76 * (value - min)) / (max - min)
}

// Em modo Suave, com os controles em 1/3 e 2/3 do intervalo, a Bézier
// equivale exatamente a f²(3−2f). A interpolação pertence à chave da esquerda.
export function path(points: Point[], duration: number, min: number, max: number) {
  if (!points.length) return ''
  let x = 0,
    y = ordinate(points[0].value, min, max)
  let d = 'M0 ' + y
  points.forEach(({ time, value }, i) => {
    const nextX = (time * 1000) / duration,
      nextY = ordinate(value, min, max)
    const mode = points[i - 1]?.ease
    if (mode === 'step') d += ' H' + nextX + ' V' + nextY
    else if (mode === 'smooth') {
      const third = (nextX - x) / 3
      d += ' C' + (x + third) + ' ' + y + ' ' + (nextX - third) + ' ' + nextY + ' ' + nextX + ' ' + nextY
    } else d += ' L' + nextX + ' ' + nextY
    x = nextX
    y = nextY
  })
  return d + ' H1000'
}
