// SPDX-License-Identifier: MIT
import type { Entity, SpriteSheet } from './model'
type Mesh = NonNullable<Entity['mesh']>

export function spriteSheet(m: Mesh): SpriteSheet {
  return m.sheet ?? { columns: m.frames, rows: 1, start: 0, end: m.frames - 1, loop: true, pingpong: false }
}
export function spriteMoves(m: Mesh) {
  const s = m.shape === 'sprite' ? m.sheet : undefined
  return m.fps > 0 && (s ? s.fixed === undefined && s.end > s.start : m.frames > 1)
}

// Índices a partir de zero, da esquerda para a direita, de cima para baixo.
// Na ida e volta cada extremidade ocupa exatamente um passo.
export function spriteFrame(s: SpriteSheet, fps: number, time: number) {
  if (s.fixed !== undefined) return s.fixed
  const distance = s.end - s.start
  if (!distance || fps <= 0) return s.start
  const step = Math.floor(Math.max(0, time) * fps + 1e-9)
  if (!s.pingpong) return s.start + (s.loop ? step % (distance + 1) : Math.min(step, distance))
  const period = distance * 2
  const phase = s.loop ? step % period : Math.min(step, period)
  return s.start + (phase > distance ? period - phase : phase)
}

export function spriteUV({ columns, rows }: SpriteSheet, index: number) {
  const column = index % columns,
    row = Math.floor(index / columns)
  // A textura do Stage começa no canto inferior esquerdo.
  return { column, row, x: column / columns, y: (rows - 1 - row) / rows }
}
