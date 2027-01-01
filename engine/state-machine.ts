// SPDX-License-Identifier: MIT
import { animate, read, write } from './animation'
import type { AnimationCore } from './animation'
import type { Entity, Track } from './model'

type Graph = NonNullable<Entity['stateMachine']>
type State = Graph['states'][number]
type Edge = Graph['transitions'][number]
type Condition = Edge['conditions'][number]
interface Signals {
  time: number
  score: number
  health: number
  variables: ReadonlyMap<string, number>
}

const epsilon = 1e-7
const cycle = ({ clip }: State) => clip.duration * (clip.pingpong ? 2 : 1)

// A existência de um parâmetro local, inclusive quando vale zero, distingue
// uma entrada do Animator de uma variável de partida com o mesmo nome.
export class AnimatorParameters {
  private values = new Map<string, number>()
  private triggers = new Set<string>()

  get(name: string) {
    return this.values.get(name)
  }
  set(name: string, value: number, trigger = false) {
    this.values.set(name, value)
    if (trigger && value !== 0) this.triggers.add(name)
    else this.triggers.delete(name)
  }
  clear(name: string) {
    this.values.delete(name)
    this.triggers.delete(name)
  }
  consume(route: Edge) {
    // Não consumir durante a avaliação. Uma condição posterior pode falhar,
    // ou uma aresta anterior na lista pode ter prioridade.
    for (const c of route.conditions)
      if (c.source === 'variable' && this.triggers.delete(c.variable)) this.values.set(c.variable, 0)
  }
}

function matches(op: Condition['op'], actual: number, expected: number) {
  const delta = actual - expected
  switch (op) {
    case 'gt':
      return delta > epsilon
    case 'gte':
      return delta >= -epsilon
    case 'lt':
      return delta < -epsilon
    case 'lte':
      return delta <= epsilon
    case 'eq':
      return Math.abs(delta) <= epsilon
    case 'neq':
      return Math.abs(delta) > epsilon
  }
}

// Uma instância pertence a um único objeto em jogo. Nenhum dado de reprodução
// é escrito no grafo ou em e.animator, que pode voltar a ser o clipe ativo.
export class AnimationMachine {
  private state: State
  private since: number
  private outgoing: Edge[]
  private blend = 0
  private blendSince = 0
  private manualAt = -Infinity
  private origin = new Map<Track, number>()

  constructor(
    private graph: Graph,
    now: number,
  ) {
    this.since = now
    this.state = graph.states.find((n) => n.id === graph.initial)!
    this.outgoing = this.routes()
  }
  get current() {
    return this.state.id
  }
  get blending() {
    return this.blend > 0
  }
  info(now: number) {
    const { id, name, clip } = this.state
    const length = cycle(this.state)
    const elapsed = Math.max(0, now - this.since) / length
    return {
      id,
      name,
      length,
      normalizedTime: clip.loop ? elapsed : Math.min(1, elapsed),
      loop: clip.loop,
      pingPong: clip.pingpong,
    }
  }
  private resolve(key: string) {
    const exact = this.graph.states.find((state) => state.id === key)
    if (exact) return exact
    const named = this.graph.states.filter((state) => state.name === key)
    return named.length === 1 ? named[0] : undefined
  }
  hasState(key: string) {
    return !!this.resolve(key)
  }
  play(
    key: string,
    e: Entity,
    now: number,
    core: AnimationCore,
    options: { duration: number; offset: number; progress: number; seconds: boolean },
  ) {
    const target = this.resolve(key)
    if (!target) return false
    const { duration, offset, progress, seconds } = options
    if (![duration, offset, progress].every(Number.isFinite)) return false
    const blend = Math.max(0, duration) * (seconds ? 1 : cycle(this.state))
    const start = Math.max(0, offset) * (seconds ? 1 : cycle(target))
    if (!Number.isFinite(blend) || !Number.isFinite(start)) return false
    this.manualAt = now
    this.enter(target, e, now, core, blend, start, Math.min(1, Math.max(0, progress)))
    return true
  }
  private enter(
    target: State,
    e: Entity,
    now: number,
    core: AnimationCore,
    blend: number,
    offset = 0,
    progress = 0,
  ) {
    this.state = target
    this.outgoing = this.routes()
    // O avanço do clipe e o progresso da mistura têm origens independentes.
    this.since = now - offset
    this.blendSince = now - progress * blend
    this.blend = blend
    this.origin.clear()
    if (blend > 0)
      for (const { track } of target.clip.keys)
        if (!this.origin.has(track)) this.origin.set(track, read(e, track))
    this.sample(e, now, core)
  }
  private routes() {
    return this.graph.transitions.filter(
      (t) => (t.from === '*' || t.from === this.state.id) && t.to !== this.state.id,
    )
  }
  private parameter(
    c: Condition,
    e: Entity,
    world: Signals,
    grounded: boolean,
    elapsed: number,
    local?: AnimatorParameters,
  ) {
    const velocity = e.collider?.velocity
    switch (c.source) {
      case 'speed':
        return velocity ? Math.hypot(...velocity) : 0
      case 'vx':
        return velocity?.[0] ?? 0
      case 'vy':
        return velocity?.[1] ?? 0
      case 'vz':
        return velocity?.[2] ?? 0
      case 'grounded':
        return +grounded
      case 'time':
        return elapsed
      case 'cycles':
        return elapsed / cycle(this.state)
      case 'health':
        return world.health
      case 'score':
        return world.score
      case 'variable':
        return local?.get(c.variable) ?? world.variables.get(c.variable) ?? 0
    }
  }
  private sample(e: Entity, now: number, core: AnimationCore) {
    animate(e, Math.max(0, now - this.since), core, this.state.clip)
    if (this.blend <= 0) return
    const elapsed = Math.max(0, now - this.blendSince)
    if (elapsed + epsilon >= this.blend) {
      this.blend = 0
      this.origin.clear()
      return
    }
    // A origem fica congelada na pose de saída. A entrada continua animada
    // durante a mistura. Só os canais gravados no destino participam dela.
    const f = elapsed / this.blend
    const weight = f * f * (3 - 2 * f)
    for (const [key, value] of this.origin) {
      let delta = read(e, key) - value
      if (key[0] === 'r') delta = (((delta % 360) + 540) % 360) - 180
      write(e, key, value + delta * weight)
    }
  }
  step(e: Entity, world: Signals, grounded: boolean, core: AnimationCore, local?: AnimatorParameters) {
    const elapsed = Math.max(0, world.time - this.since)
    this.sample(e, world.time, core)
    if (this.blend > 0 || this.manualAt === world.time) return
    // No máximo uma troca por passo. A ordem da lista estabelece prioridade
    // inclusive para rotas globais. Todas as condições da rota devem valer.
    for (const edge of this.outgoing) {
      if (elapsed + epsilon < edge.exit) continue
      if (
        !edge.conditions.every((c) =>
          matches(c.op, this.parameter(c, e, world, grounded, elapsed, local), c.value),
        )
      )
        continue
      local?.consume(edge)
      this.enter(
        this.graph.states.find((n) => n.id === edge.to)!,
        e,
        world.time,
        core,
        edge.blend,
      )
      return
    }
  }
}
