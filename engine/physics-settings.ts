// SPDX-License-Identifier: MIT
import type { Entity, Vec } from './model'
import type { Kernel } from './kernel'
import { colliderOffset } from './collider-pose'

type Pose = { center: Vec; rotation: Vec; dimensions: number }

// A cena fornece a gravidade inicial. Cada partida e cada dimensão conservam
// suas substituições. O núcleo é compartilhado e recebe uma cópia por passo.
export class PhysicsSettings {
  private gravity: Partial<Record<string, Vec>> = {}
  private bounce: Record<string, number> = { 2: 0, 3: 0 }
  private asleep = new WeakMap<Entity, Pose>()
  private undetected = new WeakSet<Entity>()
  queriesStartInColliders = true
  queriesHitBackfaces = false
  triggerStay = true
  collisionCallbacks = true

  detects(e: Entity) {
    return !this.undetected.has(e)
  }

  detect(e: Entity, value: boolean) {
    if (value) this.undetected.delete(e)
    else this.undetected.add(e)
  }

  call(op: string, dimension: string, base: number, x: number, y: number, z: number) {
    if (dimension !== '2' && dimension !== '3') return ''
    switch (op) {
      case 'queriesStartInColliders':
        if (x >= 0) this.queriesStartInColliders = x !== 0
        return this.queriesStartInColliders ? '1' : '0'
      case 'queriesHitBackfaces':
        if (x >= 0) this.queriesHitBackfaces = x !== 0
        return this.queriesHitBackfaces ? '1' : '0'
      case 'triggerStay':
        if (x >= 0) this.triggerStay = x !== 0
        return this.triggerStay ? '1' : '0'
      case 'collisionCallbacks':
        if (x >= 0) this.collisionCallbacks = x !== 0
        return this.collisionCallbacks ? '1' : '0'
      case 'gravity':
        return (this.gravity[dimension] ?? [0, base, 0]).join(',')
      case 'setGravity':
        if ([x, y, z].every((v) => Number.isFinite(Math.fround(v))))
          this.gravity[dimension] = [x, y, dimension === '3' ? z : 0]
        break
      case 'bounceThreshold':
        return String(this.bounce[dimension])
      case 'setBounceThreshold':
        if (Number.isFinite(Math.fround(x))) this.bounce[dimension] = Math.max(0, x)
        break
    }
    return ''
  }

  prepare(kernel: Kernel, dimensions: number) {
    const g = this.gravity[dimensions]
    kernel.gravityX = g?.[0] ?? 0
    kernel.gravityYOverride = g?.[1]
    kernel.gravityZ = g?.[2] ?? 0
    kernel.bounceThreshold = this.bounce[dimensions]
  }

  sleep(e: Entity, dimensions = 3) {
    const c = e.collider
    if (c?.type !== 'dynamic') return
    c.velocity = [0, 0, 0]
    if (c.angularVelocity) c.angularVelocity = [0, 0, 0]
    const center: Vec = [0, 0, 0]
    // O núcleo recebe o centro em float32. Comparar a origem do Transform
    // após subtrair um deslocamento decimal confundiria arredondamento com movimento.
    const offset = colliderOffset(e, dimensions)
    for (let i = 0; i < 3; ++i) center[i] = Math.fround(e.position[i] + offset[i])
    this.asleep.set(e, { center, rotation: [...e.rotation], dimensions })
  }

  wake(e: Entity) {
    this.asleep.delete(e)
  }

  // A massa continua no solver. Impacto, junta, movimento ou transformação
  // externa acordam o corpo. Compare na precisão de posição do próprio núcleo.
  sleeping = (e: Entity): boolean => {
    const pose = this.asleep.get(e)
    if (!pose) return false
    const c = e.collider
    const offset = colliderOffset(e, pose.dimensions)
    if (
      c?.type === 'dynamic' &&
      !c.velocity.some(Boolean) &&
      !c.angularVelocity?.some(Boolean) &&
      e.position.every((n, i) => Math.fround(n + offset[i]) === pose.center[i]) &&
      e.rotation.every((n, i) => n === pose.rotation[i])
    )
      return true
    this.wake(e)
    return false
  }
}
