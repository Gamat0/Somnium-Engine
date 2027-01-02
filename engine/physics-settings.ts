// SPDX-License-Identifier: MIT
import type { Entity, Scene, Vec } from './model'
import type { Kernel } from './kernel'
import { colliderOffset } from './collider-pose'

type Rest = {
  center: Vec
  rotation: Vec
  dimensions: number
  gravityRevision: number
  idle?: { step: number; seconds: number; asleep: boolean }
}
type Move2D = { x: number; y: number; angle?: number; velocity?: Vec; spin?: Vec }
type BodyPose2D = (e: Entity) => Pick<Entity, 'position' | 'rotation'> | undefined

// A cena fornece a gravidade inicial. Cada partida e cada dimensão conservam
// suas substituições. O núcleo é compartilhado e recebe uma cópia por passo.
export class PhysicsSettings {
  // Distância máxima em um passo inteiro. Ausente em cenas anteriores.
  private translation2D?: number
  private readonly moves2D = new Map<Entity, Move2D>()

  private readonly initial: Partial<Record<string, [number, number]>> = {}

  constructor(
    limit2D?: number,
    scene?: Pick<Scene, 'mode' | 'gravityX' | 'gravityZ'>,
    private readonly imported2D = false,
    private readonly bodyPose2D?: BodyPose2D,
    readonly initialTriggers3D = false,
  ) {
    if (scene) {
      const planar = scene.mode === '2D'
      this.initial[planar ? '2' : '3'] = [scene.gravityX ?? 0, planar ? 0 : (scene.gravityZ ?? 0)]
    }
    this.translation2D = limit2D
  }

  private gravity: Partial<Record<string, Vec>> = {}
  // Uma revisão por dimensão permite acordar os corpos na próxima consulta
  // ou no preparo do passo, sem percorrer a cena a cada escrita na gravidade.
  private gravityRevision: Record<string, number> = { 2: 0, 3: 0 }
  private bounce: Record<string, number> = { 2: 0, 3: 0 }
  private rest = new WeakMap<Entity, Rest>()
  private step = 0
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
      case 'gravity': {
        const [gx, gz] = this.initial[dimension] ?? [0, 0]
        return (this.gravity[dimension] ?? [gx, base, gz]).join(',')
      }
      case 'setGravity': {
        if (![x, y, z].every((v) => Number.isFinite(Math.fround(v)))) break
        const [gx, gz] = this.initial[dimension] ?? [0, 0]
        const previous = this.gravity[dimension] ?? [gx, base, gz]
        const next: Vec = [x, y, dimension === '3' ? z : 0]
        // Em 2D importa atribuir um vetor não nulo. Em 3D importa mudar
        // o vetor na precisão do núcleo, inclusive ao zerar a gravidade.
        const wake =
          dimension === '2'
            ? Math.fround(x) !== 0 || Math.fround(y) !== 0
            : next.some((v, i) => Math.fround(v) !== Math.fround(previous[i]))
        if (wake) ++this.gravityRevision[dimension]
        this.gravity[dimension] = next
        break
      }
      case 'maxTranslationSpeed':
        return dimension === '2' && this.translation2D !== undefined ? String(this.translation2D) : ''
      case 'setMaxTranslationSpeed':
        if (dimension === '2' && Number.isFinite(Math.fround(x))) this.translation2D = Math.max(0.0001, x)
        break
      case 'clearMaxTranslationSpeed':
        if (dimension === '2') this.translation2D = undefined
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
    const axes = this.initial[dimensions]
    kernel.gravityX = g?.[0] ?? axes?.[0] ?? 0
    kernel.gravityYOverride = g?.[1]
    kernel.gravityZ = g?.[2] ?? axes?.[1] ?? 0
    kernel.bounceThreshold = this.bounce[dimensions]
    // Sem teto declarado, uma cena importada ainda aceita alvos no próximo passo.
    const limit = this.translation2D ?? (this.imported2D ? Infinity : undefined)
    kernel.maxTranslationSpeed2D = dimensions === 2 ? limit : undefined
  }

  get deferred2D() {
    return this.imported2D || this.translation2D !== undefined
  }

  // Uma cena nativa sem configuração conserva o posicionamento imediato anterior.
  // A distância é limitada no núcleo, com o teto vigente ao simular.
  move2D(e: Entity, x: number, y: number) {
    if (!this.deferred2D || !e.collider || e.collider.type === 'static') {
      this.cancelMove2D(e)
      return false
    }
    this.moves2D.set(e, { x, y, angle: this.moves2D.get(e)?.angle })
    return true
  }

  // MovePositionAndRotation chega pela ponte como dois comandos seguidos.
  turnWithMove2D(e: Entity, angle?: number) {
    const move = this.moves2D.get(e)
    if (!move) return false
    move.angle = angle
    return true
  }

  turning2D(e: Entity) {
    return this.moves2D.get(e)?.angle !== undefined
  }

  cancelMove2D(e: Entity) {
    this.moves2D.delete(e)
  }

  moving2D(e: Entity) {
    return this.moves2D.has(e)
  }

  prepareMoves2D(bodies: Entity[], dt: number) {
    if (!this.moves2D.size || !(dt > 0)) return
    for (const e of bodies) {
      const move = this.moves2D.get(e)
      const c = e.collider
      if (!move || !c || c.type === 'static') continue
      this.wake(e)
      // Impulsos e escritas diretas já afetaram a velocidade persistente.
      // O passo recebe outro vetor para que as forças contínuas atuem só nele.
      move.velocity = c.velocity
      // No voo livre, o alvo fornece a velocidade pelo inverso do passo.
      // Conserve a divisão nos subpassos de contato, sensores, CCD e juntas.
      if (bodies.length === 1 && !c.continuous && !c.joint && dt === Math.fround(dt)) {
        const inv = Math.fround(1 / dt)
        c.velocity = [
          Math.fround(Math.fround(move.x - e.position[0]) * inv),
          Math.fround(Math.fround(move.y - e.position[1]) * inv),
          c.velocity[2],
        ]
      } else c.velocity = [(move.x - e.position[0]) / dt, (move.y - e.position[1]) / dt, c.velocity[2]]
      if (move.angle !== undefined) {
        move.spin = c.angularVelocity
        let angle = (move.angle - e.rotation[2]) % 360
        if (angle > 180) angle -= 360
        if (angle < -180) angle += 360
        c.angularVelocity = [0, 0, (angle * Math.PI) / (180 * dt)]
      }
    }
  }

  finishMoves2D(bodies: Entity[]) {
    if (!this.moves2D.size) return
    for (const e of bodies) {
      const move = this.moves2D.get(e)
      if (!move?.velocity || !e.collider) continue
      e.collider.velocity = move.velocity
      if (move.angle !== undefined) {
        if (move.spin) e.collider.angularVelocity = move.spin
        else delete e.collider.angularVelocity
      }
    }
    this.moves2D.clear()
  }

  private sleepPose(e: Entity, dimensions: number) {
    const pose = dimensions === 2 && this.bodyPose2D?.(e)
    return pose ? { position: pose.position, rotation: pose.rotation, collider: e.collider } : e
  }

  private restPose(e: Entity, dimensions: number): Rest {
    const center: Vec = [0, 0, 0]
    // O núcleo recebe o centro em float32. Comparar a origem do Transform
    // após subtrair um deslocamento decimal confundiria arredondamento com movimento.
    const body = this.sleepPose(e, dimensions)
    const offset = colliderOffset(body, dimensions)
    for (let i = 0; i < 3; ++i) center[i] = Math.fround(body.position[i] + offset[i])
    return {
      center,
      rotation: [...body.rotation],
      dimensions,
      gravityRevision: this.gravityRevision[dimensions],
    }
  }

  sleep(e: Entity, dimensions = 3) {
    const c = e.collider
    if (c?.type !== 'dynamic') return
    c.velocity = [0, 0, 0]
    if (c.angularVelocity) c.angularVelocity = [0, 0, 0]
    this.rest.set(e, this.restPose(e, dimensions))
  }

  wake(e: Entity) {
    this.rest.delete(e)
  }

  private unchanged(e: Entity, pose: Rest) {
    const c = e.collider
    const kinematic = pose.dimensions === 3 && c?.type === 'kinematic'
    const gravityChanged = pose.gravityRevision !== this.gravityRevision[pose.dimensions]
    if (!c || (c.type !== 'dynamic' && !kinematic)) return false
    if (gravityChanged && !kinematic && (pose.dimensions === 3 || c.gravity !== 0)) return false
    const body = this.sleepPose(e, pose.dimensions)
    const offset = c.offset.some(Boolean) ? colliderOffset(body, pose.dimensions) : c.offset
    for (let i = 0; i < 3; ++i) {
      if (
        body.rotation[i] !== pose.rotation[i] ||
        Math.fround(body.position[i] + offset[i]) !== pose.center[i]
      )
        return false
    }
    return true
  }

  private hasGravity(dimensions: number, base: number) {
    const g = this.gravity[dimensions]
    return g ? g.some(Boolean) : !!base || !!this.initial[dimensions]?.some(Boolean)
  }

  // Só observe corpos livres. Mesmo velocidades muito baixas podem ser
  // intencionais. Um eixo travado também pode ocultar uma força persistente.
  private free(e: Entity, dimensions: number, gravity: boolean) {
    const c = e.collider
    return (
      c?.type === 'dynamic' &&
      (!gravity || c.gravity === 0) &&
      e.active &&
      (dimensions !== 2 || c.simulated !== false) &&
      !c.sensor &&
      !c.continuous &&
      !c.joint &&
      !c.locks &&
      !c.rotationLocks &&
      !e.controller &&
      !e.agent
    )
  }

  private linked(bodies: Entity[], pairs: ReadonlySet<string>) {
    const blocked = new Set<string>()
    for (const key of pairs) {
      const split = key.indexOf(':')
      blocked.add(key.slice(0, split))
      blocked.add(key.slice(split + 1))
    }
    for (const e of bodies) {
      const target = e.collider?.joint?.target
      if (target) blocked.add(target)
    }
    return blocked
  }

  // Depois de resolver todas as superfícies, antes dos callbacks de contato.
  // A janela exige passos consecutivos, inclusive ao reativar uma entidade.
  updateSleep(bodies: Entity[], scene: Scene, dt: number, pairs: ReadonlySet<string>) {
    ++this.step
    const dimensions = scene.mode === '2D' ? 2 : 3
    const gravity = this.hasGravity(dimensions, scene.gravity)
    const delta = Math.fround(dt)
    let blocked: Set<string> | undefined
    for (const e of bodies) {
      const c = e.collider!
      // O número do passo invalida a janela dos corpos ausentes ou excluídos.
      if (!this.free(e, dimensions, gravity) || c.velocity.some(Boolean) || c.angularVelocity?.some(Boolean))
        continue
      blocked ??= this.linked(bodies, pairs)
      if (blocked.has(e.id)) continue
      const state = this.rest.get(e)
      if (state && !state.idle) continue // Sleep() explícito
      let idle = state?.idle
      if (!state || !idle || idle.step !== this.step - 1 || !this.unchanged(e, state)) {
        idle = { step: this.step, seconds: 0, asleep: false }
        this.rest.set(e, { ...this.restPose(e, dimensions), idle })
      }
      idle.step = this.step
      if (idle.asleep) continue
      // Em 3D confirme a imobilidade por mais um passo após 0,4 s.
      const elapsed = Math.fround(idle.seconds + delta)
      idle.asleep = dimensions === 2 ? elapsed >= 0.5 : idle.seconds >= Math.fround(0.4)
      idle.seconds = elapsed
    }
  }

  // Somente Sleep() pode suspender a aceleração. O repouso automático
  // mantém a massa, as velocidades e a gravidade originais no solucionador.
  suspendsGravity(e: Entity) {
    const state = this.rest.get(e)
    return !!state && !state.idle && this.sleeping(e)
  }

  sleeping(e: Entity, base = 0): boolean {
    const state = this.rest.get(e)
    if (!state) return false
    const { idle, dimensions } = state
    const c = e.collider
    if (
      c &&
      !c.velocity.some(Boolean) &&
      !c.angularVelocity?.some(Boolean) &&
      (!idle || (idle.step === this.step && this.free(e, dimensions, this.hasGravity(dimensions, base)))) &&
      this.unchanged(e, state)
    )
      return idle?.asleep ?? true
    this.wake(e)
    return false
  }
}
