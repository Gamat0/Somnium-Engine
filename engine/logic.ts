// SPDX-License-Identifier: MIT
import type { Entity, Rule } from './model'

type Block = NonNullable<Entity['logic']>['nodes'][number]
type Entry = Extract<Block, { kind: 'event' }>
type Operand = Extract<Block, { kind: 'branch' }>['left']
type Update = Extract<Block, { kind: 'variable' }>
type Comparison = Extract<Block, { kind: 'branch' }>['op']
interface Environment {
  frame: number
  time: number
  score: number
  health: number
  variables: Map<string, number>
  input: { has(action: string, tapped?: boolean): boolean }
}
export interface LogicTrace {
  id: string
  branch?: boolean
}
interface Hooks {
  perform: (owner: Entity, rule: Rule) => void
  active: (owner: Entity) => boolean
  grounded: (id: string) => boolean
  warn: (reason: string) => void
  trace?: (owner: Entity, sample: LogicTrace) => void
}
interface Deferred {
  next: string
  due: number
}
interface Instance {
  nodes: Map<string, Block>
  events: Map<Rule['when'], Entry[]>
  fired: Set<string>
  timers: Map<string, number>
  pending: Deferred[]
  warned: Set<string>
  frame: number
  used: number
}
const tolerance = 1e-7
function compare(op: Comparison, left: number, right: number) {
  const delta = left - right
  switch (op) {
    case 'gt':
      return delta > tolerance
    case 'gte':
      return delta >= -tolerance
    case 'lt':
      return delta < -tolerance
    case 'lte':
      return delta <= tolerance
    case 'eq':
      return Math.abs(delta) <= tolerance
    case 'neq':
      return Math.abs(delta) > tolerance
  }
}
function arithmetic(op: Update['operation'], a: number, b: number) {
  switch (op) {
    case 'set':
      return b
    case 'add':
      return a + b
    case 'subtract':
      return a - b
    case 'multiply':
      return a * b
    case 'divide':
      return b === 0 ? NaN : a / b
    case 'min':
      return Math.min(a, b)
    case 'max':
      return Math.max(a, b)
  }
}

// Interpretação por lista de operações conhecidas. O grafo nunca vira código
// nem carrega módulos. Fila e contadores pertencem à instância na cena atual.
export class LogicRuntime {
  private instances = new Map<string, Instance>()
  private frame = -1
  private used = 0
  private pending = 0
  constructor(private hooks: Hooks) {}
  clear() {
    this.instances.clear()
    this.frame = -1
    this.pending = this.used = 0
  }
  remove(id: string) {
    this.pending -= this.instances.get(id)?.pending.length ?? 0
    this.instances.delete(id)
  }
  register(owner: Entity, now: number) {
    if (!owner.logic?.enabled) return
    this.remove(owner.id)
    const state: Instance = {
      nodes: new Map(),
      events: new Map(),
      fired: new Set(),
      timers: new Map(),
      pending: [],
      frame: -1,
      used: 0,
      warned: new Set(),
    }
    for (const node of owner.logic.nodes) {
      state.nodes.set(node.id, node)
      if (node.kind !== 'event') continue
      const entries = state.events.get(node.when) ?? []
      entries.push(node)
      state.events.set(node.when, entries)
      if (node.when === 'timer') state.timers.set(node.id, now + Math.max(1 / 60, Number(node.test)))
    }
    this.instances.set(owner.id, state)
  }
  private warn(state: Instance, owner: Entity, text: string) {
    if (state.warned.has(text)) return
    state.warned.add(text)
    this.hooks.warn(owner.name + ' · ' + text)
  }
  private value(arg: Operand, e: Entity, world: Environment) {
    const v = e.collider?.velocity
    switch (arg.source) {
      case 'constant':
        return arg.value
      case 'variable':
        return world.variables.get(arg.variable) ?? 0
      case 'score':
        return world.score
      case 'health':
        return world.health
      case 'time':
        return world.time
      case 'x':
        return e.position[0]
      case 'y':
        return e.position[1]
      case 'z':
        return e.position[2]
      case 'speed':
        return v ? Math.hypot(...v) : 0
      case 'vx':
        return v?.[0] ?? 0
      case 'vy':
        return v?.[1] ?? 0
      case 'vz':
        return v?.[2] ?? 0
      case 'grounded':
        return +this.hooks.grounded(e.id)
    }
  }
  private consume(state: Instance, owner: Entity, frame: number) {
    if (this.frame !== frame) {
      this.frame = frame
      this.used = 0
    }
    if (state.frame !== frame) {
      state.frame = frame
      state.used = 0
    }
    if (this.used >= 8192 || state.used >= 256) {
      this.warn(state, owner, 'Limite de blocos por passo atingido. O fluxo atual foi interrompido.')
      return false
    }
    this.used++
    state.used++
    return true
  }
  private run(owner: Entity, state: Instance, next: string, world: Environment) {
    let count = 0
    while (next) {
      if (++count > 128) {
        this.warn(state, owner, 'Fluxo longo ou circular interrompido.')
        return
      }
      const node = state.nodes.get(next)
      if (!node || node.kind === 'event' || !this.consume(state, owner, world.frame)) return
      next = node.next
      if (node.kind === 'branch') {
        const branch = compare(
          node.op,
          this.value(node.left, owner, world),
          this.value(node.right, owner, world),
        )
        this.hooks.trace?.(owner, { id: node.id, branch })
        if (!branch) next = node.otherwise
        continue
      }
      this.hooks.trace?.(owner, { id: node.id })
      switch (node.kind) {
        case 'variable': {
          const value = arithmetic(
            node.operation,
            world.variables.get(node.name) ?? 0,
            this.value(node.right, owner, world),
          )
          if (!Number.isFinite(value) || Math.abs(value) > 1e9) {
            this.warn(
              state,
              owner,
              'Resultado fora do limite ou divisão por zero. A variável foi preservada.',
            )
            return
          }
          world.variables.set(node.name, value)
          break
        }
        case 'action':
          if (node.detached) {
            this.warn(state, owner, 'Uma ação sem destino foi ignorada. Refaça seu vínculo no grafo.')
            break
          }
          this.hooks.perform(owner, {
            when: 'start',
            test: '',
            once: false,
            action: node.action,
            target: node.target,
            value: node.value,
          })
          if (!this.hooks.active(owner)) return
          break
        case 'wait':
          if (!next) return
          if (this.pending >= 1024 || state.pending.length >= 32) {
            this.warn(state, owner, 'Limite de esperas simultâneas atingido. A nova espera foi descartada.')
            return
          }
          state.pending.push({ next, due: world.time + node.seconds })
          this.pending++
          return
      }
    }
  }
  resume(owner: Entity, world: Environment) {
    const state = this.instances.get(owner.id)
    if (!state?.pending.length) return
    // Só retoma esperas anteriores. Uma nova espera entra no próximo passo.
    const pending = state.pending
    state.pending = []
    this.pending -= pending.length
    for (const job of pending) {
      if (job.due <= world.time + tolerance && this.hooks.active(owner))
        this.run(owner, state, job.next, world)
      else {
        state.pending.push(job)
        this.pending++
      }
    }
  }
  trigger(owner: Entity, when: Rule['when'], world: Environment, other?: Entity) {
    const state = this.instances.get(owner.id)
    const entries = state?.events.get(when)
    if (!state || !entries) return
    for (const node of entries) {
      if (!this.hooks.active(owner)) break
      if (state.fired.has(node.id)) continue
      if (other && node.test && node.test !== other.tag && node.test !== other.name) continue
      if (when === 'key' && !world.input.has(node.test, true)) continue
      if (when === 'score' && world.score < Number(node.test)) continue
      if (when === 'timer') {
        const due = state.timers.get(node.id)!
        if (world.time + tolerance < due) continue
        state.timers.set(node.id, due + Math.max(1 / 60, Number(node.test)))
      }
      if (!this.consume(state, owner, world.frame)) break
      if (node.once) state.fired.add(node.id)
      this.hooks.trace?.(owner, { id: node.id })
      this.run(owner, state, node.next, world)
    }
  }
}
