// SPDX-License-Identifier: MIT
// Extensões compiladas junto ao Player. Não carregamos JavaScript do arquivo de projeto.
import type { Entity, Vec } from '../engine/model'
export const API_VERSION = 1
export interface Frame {
  dt: number
  time: number
  start: Readonly<Vec>
  player?: Readonly<Entity>
}
export type Behavior = {
  api: typeof API_VERSION
  name: string
  description: string
  fields: Record<string, { label: string; initial: number }>
  tick: (entity: Entity, values: Readonly<Record<string, number>>, frame: Frame) => void
}

const patrol: Behavior = {
  api: 1,
  name: 'Patrulha',
  description: 'Deslocamento periódico em torno da posição inicial.',
  fields: {
    x: { label: 'Alcance X', initial: 2 },
    y: { label: 'Alcance Y', initial: 0 },
    z: { label: 'Alcance Z', initial: 0 },
    period: { label: 'Período (s)', initial: 4 },
  },
  tick(e, v, f) {
    const offset = Math.sin((2 * Math.PI * f.time) / Math.max(0.05, v.period))
    e.position[0] = f.start[0] + v.x * offset
    e.position[1] = f.start[1] + v.y * offset
    e.position[2] = f.start[2] + v.z * offset
  },
}

const spin: Behavior = {
  api: 1,
  name: 'Giro contínuo',
  description: 'Velocidade angular em graus por segundo.',
  fields: {
    x: { label: 'Eixo X', initial: 0 },
    y: { label: 'Eixo Y', initial: 0 },
    z: { label: 'Eixo Z', initial: 45 },
  },
  tick(e, v, f) {
    e.rotation[0] += v.x * f.dt
    e.rotation[1] += v.y * f.dt
    e.rotation[2] += v.z * f.dt
  },
}

const orbit: Behavior = {
  api: 1,
  name: 'Satélite',
  description: 'Desenha uma órbita no plano XY ao redor do jogador.',
  fields: {
    radius: { label: 'Raio', initial: 2 },
    period: { label: 'Período (s)', initial: 3 },
    phase: { label: 'Fase (°)', initial: 0 },
  },
  tick(e, v, f) {
    if (!f.player || f.player.id === e.id) return
    const angle = (f.time * 2 * Math.PI) / Math.max(0.05, v.period) + (v.phase * Math.PI) / 180
    e.position[0] = f.player.position[0] + v.radius * Math.cos(angle)
    e.position[1] = f.player.position[1] + v.radius * Math.sin(angle)
  },
}

export const behaviors = new Map<string, Behavior>([
  ['spin', spin],
  ['patrol', patrol],
  ['orbit', orbit],
])

export function parameters(id: string, values: Record<string, number> = {}) {
  const fields = behaviors.get(id)?.fields ?? {}
  return Object.fromEntries(Object.entries(fields).map(([k, def]) => [k, values[k] ?? def.initial]))
}
