// SPDX-License-Identifier: MIT
import type { Entity, Mode, Vec } from './model'
import type { Kernel } from './kernel'
import { compose, inverse, orientation, rotate } from './angular-math'
import { massProperties, maskAngular } from './body-access'

type Pending = { acceleration: Vec; impulse: Vec; planar?: number }

// Transforma no referencial do tensor, aplica I ou I⁻¹ e volta ao mundo.
// Um momento nulo representa um eixo de inércia infinita.
function throughTensor(e: Entity, mode: Mode, v: Vec, divide: boolean): Vec {
  const { moments: inertia, rotation: local } = massProperties(e, mode)
  const locks = e.collider?.rotationLocks ?? 0
  const scale = (x: number, i: number) =>
    inertia[i] > 0 && !(locks & (1 << i)) ? (divide ? x / inertia[i] : x * inertia[i]) : 0
  if (mode === '2D') return [0, 0, scale(v[2], 2)]
  const body = orientation(e.rotation)
  const q = local ? compose(body, orientation(local)) : body
  return rotate(q, rotate(inverse(q), v).map(scale) as Vec)
}

function finite(value: number) {
  return Number.isFinite(value) ? Math.max(-1e30, Math.min(1e30, value)) : 0
}

export class Torques {
  private pending = new Map<Entity, Pending>()

  clear() {
    this.pending.clear()
  }
  remove(e: Entity) {
    this.pending.delete(e)
  }

  add(e: Entity, mode: Mode, code: string, torque: Vec) {
    const c = e.collider
    if (!c || c.type !== 'dynamic' || !e.active || !torque.some(Boolean)) return
    const impulse = code === '1' || code === '2'
    if (!impulse && code !== '0' && code !== '5') return
    // No Rigidbody2D um impulso já é visível para código do mesmo callback.
    if (mode === '2D' && impulse) {
      const delta = maskAngular(e, mode, code === '1' ? throughTensor(e, mode, torque, true) : torque)
      c.angularVelocity = [0, 0, finite((c.angularVelocity?.[2] ?? 0) + delta[2])]
      return
    }
    let item = this.pending.get(e)
    if (!item) {
      item = { acceleration: [0, 0, 0], impulse: [0, 0, 0] }
      this.pending.set(e, item)
    }
    if (mode === '2D') {
      // totalTorque permanece legível com a rotação congelada. A trava
      // só impede que essa força produza aceleração durante o passo.
      item.planar = finite((item.planar ?? 0) + torque[2])
      return
    }
    const delta =
      code === '0' || code === '1' ? throughTensor(e, mode, torque, true) : maskAngular(e, mode, torque)
    const value = impulse ? item.impulse : item.acceleration
    for (let i = 0; i < 3; ++i) value[i] = finite(value[i] + delta[i])
  }

  // Impulsos e forças contínuas têm dimensões diferentes. Apenas a parcela
  // impulsiva é dividida pelo intervalo pedido por GetAccumulatedTorque.
  read(e: Entity, mode: Mode, step: number): Vec {
    const item = this.pending.get(e)
    if (!item || !e.collider || !(step > 0)) return [0, 0, 0]
    if (item.planar !== undefined) return [0, 0, item.planar]
    const a = item.acceleration.map((v, i) => finite(v + item.impulse[i] / step)) as Vec
    return throughTensor(e, mode, a, false).map(finite) as Vec
  }

  flush(bodies: Entity[], kernel: Kernel, dt: number) {
    if (!this.pending.size) return
    for (const e of bodies) {
      const item = this.pending.get(e)
      if (!item) continue
      // Instâncias criadas no meio da atualização só entram no próximo Pack.
      this.pending.delete(e)
      if (e.collider?.type !== 'dynamic') continue
      const acceleration =
        item.planar === undefined ? item.acceleration : throughTensor(e, '2D', [0, 0, item.planar], true)
      kernel.addAngularDelta(e, item.impulse.map((v, i) => finite(v + acceleration[i] * dt)) as Vec)
    }
  }
}
