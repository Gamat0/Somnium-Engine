// SPDX-License-Identifier: MIT
import type { Entity, Mode, Vec } from './model'
import type { Orientation } from './angular-math'
import { arc, inverse, orientation, rotate, turn } from './angular-math'
import { centerOffset, hasPivot, maskAngular, simulated } from './body-access'

// Só a última dupla viaja com o quadro, mesmo depois de vários passos.
// A renderização intermediária dispensa uma nova chamada à simulação.
export interface BodyMotion {
  id: string
  start: Vec
  travel: Vec
  rotation: Orientation
  spin: Vec
  pivot?: Vec
}
type Previous = { position: Vec; rotation: Vec }
export type MotionView = { samples: ReadonlyMap<string, BodyMotion>; alpha: number }

const different = (a: Vec, b: Vec) => a[0] !== b[0] || a[1] !== b[1] || a[2] !== b[2]
function plus(a: Vec, b: Vec): Vec {
  return [a[0] + b[0], a[1] + b[1], a[2] + b[2]]
}
function minus(a: Vec, b: Vec): Vec {
  return [a[0] - b[0], a[1] - b[1], a[2] - b[2]]
}
function times(a: Vec, t: number): Vec {
  return [a[0] * t, a[1] * t, a[2] * t]
}

export function sampleBody(data: BodyMotion, alpha: number) {
  const t = Math.max(0, Math.min(1, alpha))
  const rotation = turn(data.rotation, data.spin, t)
  const center = plus(data.start, times(data.travel, t))
  const position = data.pivot ? minus(center, rotate(rotation, data.pivot)) : center
  return { position, rotation }
}

function describe(e: Entity, prior: Previous, mode: Mode, dt: number): BodyMotion | undefined {
  const c = e.collider!
  const predict = c.interpolation === 'extrapolate'
  if (
    !predict &&
    !different(e.position, prior.position) &&
    !different(e.rotation, prior.rotation) &&
    !c.angularVelocity?.some(Boolean)
  )
    return
  const before = orientation(prior.rotation)
  const now = orientation(e.rotation)
  const pivot = hasPivot(e) ? rotate(inverse(now), centerOffset(e, mode)) : undefined
  const first = pivot ? plus(prior.position, rotate(before, pivot)) : prior.position
  const last = pivot ? plus(e.position, rotate(now, pivot)) : e.position
  let travel = minus(last, first)
  let spin = arc(before, now)
  const step = times(maskAngular(e, mode, c.angularVelocity ?? [0, 0, 0]), dt)
  if (predict) {
    // MovePosition/MoveRotation podem guiar corpos cinemáticos sem velocidade declarada.
    if (c.type !== 'kinematic' || c.velocity.some(Boolean)) {
      travel = times(c.velocity, dt)
      if (mode === '2D') travel[2] = 0
      for (let i = 0; i < 3; i++) if ((c.locks ?? 0) & (1 << i)) travel[i] = 0
    }
    if (c.type !== 'kinematic' || step.some(Boolean)) spin = step
  } else if (Math.hypot(...step) >= Math.PI - 1e-8) {
    // Uma volta de 360° parece repouso se considerarmos apenas os extremos.
    // Preserve o sentido medido quando ele de fato conduz à orientação final.
    const integrated = turn(before, step, 1)
    if (Math.abs(integrated.reduce((sum, n, i) => sum + n * now[i], 0)) > 1 - 1e-12) spin = step
  }
  if (!travel.some(Boolean) && !spin.some(Boolean)) return
  return { id: e.id, start: predict ? last : first, travel, rotation: predict ? now : before, spin, pivot }
}

// A simulação guarda somente a última dupla de poses físicas. Nada aqui altera
// o objeto que scripts, áudio, consultas físicas ou o serializador enxergam.
export class BodyInterpolation {
  private previous = new Map<Entity, Previous>()
  readonly samples = new Map<string, BodyMotion>()

  clear() {
    this.previous.clear()
    this.samples.clear()
  }

  start(active: Entity[]) {
    this.clear()
    for (const e of active)
      if (e.collider?.interpolation && e.collider.interpolation !== 'none') this.track(e)
  }

  track(e: Entity) {
    const c = e.collider
    this.samples.delete(e.id)
    if (!e.active || !c || c.type === 'static' || !c.interpolation || c.interpolation === 'none') {
      this.previous.delete(e)
      return
    }
    this.previous.set(e, { position: [...e.position], rotation: [...e.rotation] })
  }

  forget(e: Entity) {
    this.previous.delete(e)
    this.samples.delete(e.id)
  }

  teleport(e: Entity, channel: 'position' | 'rotation') {
    const previous = this.previous.get(e)
    if (previous) previous[channel] = [...e[channel]]
    this.samples.delete(e.id)
  }

  finish(mode: Mode, dt: number) {
    for (const [e, prior] of this.previous) {
      if (!e.active || !e.collider || e.collider.type === 'static' || !simulated(e, mode)) continue
      const data = describe(e, prior, mode, dt)
      if (data) this.samples.set(e.id, data)
    }
    this.previous.clear()
  }

  packet() {
    return this.samples.size ? [...this.samples.values()] : undefined
  }

  receive(motion?: BodyMotion[]) {
    this.clear()
    if (motion) for (const data of motion) this.samples.set(data.id, data)
  }

  view(alpha: number): MotionView | undefined {
    if (this.samples.size && Number.isFinite(alpha)) return { samples: this.samples, alpha }
  }
}
