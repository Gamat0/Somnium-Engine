// SPDX-License-Identifier: MIT
import type { Entity, Mode, Vec } from './model'
import { defaultMaxLinearVelocity, effectiveMass, simulated } from './body-access'

// Em 3D, o corpo recebe aceleração e variação de velocidade. Em 2D,
// continuous guarda newtons e o impulso altera a velocidade imediatamente.
type Pending = { continuous: Vec; delta: Vec }

function bounded(n: number) {
  return Math.max(-1e30, Math.min(1e30, n))
}

export class Forces {
  private pending = new Map<Entity, Pending>()
  private legacy = new Map<Entity, Pending>()

  clear() {
    this.pending.clear()
    this.legacy.clear()
  }

  remove(e: Entity) {
    this.pending.delete(e)
    this.legacy.delete(e)
  }

  overrideVelocity(e: Entity) {
    this.legacy.delete(e)
  }

  add(e: Entity, mode: Mode, code: string, value: Vec, preview: boolean) {
    const c = e.collider
    if (c?.type !== 'dynamic' || !e.active || !value.every(Number.isFinite)) return
    const flat = mode === '2D'
    if (code === 'set' && flat) {
      this.remove(e)
      code = '0'
    }
    if (!value.some(Boolean)) return
    const impulse = code === '1' || code === '2'
    if (!impulse && code !== '0' && code !== '5') return
    if (flat && impulse) {
      const scale = code === '1' ? 1 / effectiveMass(e, mode) : 1
      for (let i = 0; i < 2; ++i) c.velocity[i] = bounded(c.velocity[i] + value[i] * scale)
      return
    }
    const map = preview ? this.legacy : this.pending
    let item = map.get(e)
    if (!item) {
      item = { continuous: [0, 0, 0], delta: [0, 0, 0] }
      map.set(e, item)
    }
    const target = impulse ? item.delta : item.continuous
    const scale = flat
      ? code === '5'
        ? effectiveMass(e, mode)
        : 1
      : code === '0' || code === '1'
        ? 1 / c.mass
        : 1
    for (let i = 0; i < (flat ? 2 : 3); ++i) target[i] = bounded(target[i] + value[i] * scale)
  }

  read(e: Entity, mode: Mode, step: number): Vec {
    const total: Vec = [0, 0, 0]
    if (!e.collider || !(step > 0) || !Number.isFinite(step)) return total
    for (const item of [this.pending.get(e), this.legacy.get(e)]) {
      if (!item) continue
      for (let i = 0; i < 3; ++i) {
        const value =
          mode === '2D' ? item.continuous[i] : e.collider.mass * (item.continuous[i] + item.delta[i] / step)
        total[i] = bounded(total[i] + value)
      }
    }
    return total
  }

  // Compatibilidade Somnium: o script já enxerga a velocidade projetada.
  // Somente Pack a grava, enquanto o acumulador ainda pode ser substituído.
  velocity(e: Entity, mode: Mode, dt: number, commit = false): Vec {
    const c = e.collider
    if (!c) return [0, 0, 0]
    const legacy = this.legacy.get(e)
    const item = commit ? this.pending.get(e) : undefined
    if ((!item && !legacy) || !simulated(e, mode)) return c.velocity
    const factor = mode === '2D' ? dt / effectiveMass(e, mode) : dt
    const v: Vec = [...c.velocity]
    for (const entry of [legacy, item]) {
      if (!entry) continue
      for (let i = 0; i < 3; ++i) v[i] = bounded(v[i] + entry.continuous[i] * factor + entry.delta[i])
    }
    return v
  }

  flush(bodies: Entity[], mode: Mode, dt: number) {
    const hasForces = this.pending.size || this.legacy.size
    if (!hasForces && mode === '2D') return
    for (const e of bodies) {
      const c = e.collider
      if (c?.type !== 'dynamic') continue
      if (hasForces && (this.pending.has(e) || this.legacy.has(e))) {
        c.velocity = this.velocity(e, mode, dt, true)
        this.remove(e)
      }
      if (mode !== '3D') continue
      const limit = c.maxLinearVelocity ?? defaultMaxLinearVelocity
      const [x, y, z] = c.velocity
      const speedSquared = x * x + y * y + z * z
      if (speedSquared > limit * limit) {
        const ratio = limit / Math.sqrt(speedSquared)
        for (let i = 0; i < 3; ++i) c.velocity[i] *= ratio
      }
    }
  }
}
