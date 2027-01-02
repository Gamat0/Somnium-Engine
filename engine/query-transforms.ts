// SPDX-License-Identifier: MIT
import type { Entity, Vec } from './model'
import type { BodyInterpolation } from './body-interpolation'

export type QueryPose = Pick<Entity, 'position' | 'rotation' | 'scale'>
type Poses = WeakMap<Entity, QueryPose>
type CancelTarget = (e: Entity) => void
type Pose2D = QueryPose & { visualPosition?: Vec; visualRotation?: Vec }
const same = (a: Vec | undefined, b: Vec) => a && a[0] === b[0] && a[1] === b[1] && a[2] === b[2]

// A identidade do objeto evita reusar poses por id. A entidade continua sendo
// a pose visual até a simulação consumir os canais escritos no corpo.
export class QueryTransforms {
  private poses: Partial<Record<number, Poses>> = {}
  private readonly pending = new Map<Entity, Pose2D>()

  constructor(private readonly cancelTarget?: CancelTarget) {}

  write2D(e: Entity, channel: 'position' | 'rotation', body?: Vec) {
    const manual = this.poses[2]?.get(e)
    let p = this.pending.get(e)
    if (!p) {
      const source = manual ?? e
      p = {
        position: [...source.position],
        rotation: [...source.rotation],
        scale: source.scale,
        visualPosition: [...e.position],
        visualRotation: [...e.rotation],
      }
      this.pending.set(e, p)
    }
    if (body) {
      if (channel === 'position') p.position = [body[0], body[1], p.position[2]]
      else p.rotation = [p.rotation[0], p.rotation[1], body[2]]
      // Uma escrita no corpo publica só esse canal, mesmo em modo manual.
      if (manual) manual[channel] = [...p[channel]]
    } else if (channel === 'position') p.visualPosition = undefined
    else p.visualRotation = undefined
  }

  // Uma escrita explícita no Transform tem precedência até a próxima
  // sincronização. Uma troca de posição não invalida uma rotação física.
  private syncOne(e: Entity, p: Pose2D) {
    if (!same(p.visualPosition, e.position)) {
      this.cancelTarget?.(e)
      p.position = [...e.position]
      p.visualPosition = [...e.position]
    }
    if (!same(p.visualRotation, e.rotation)) {
      p.rotation = [...e.rotation]
      p.visualRotation = [...e.rotation]
    }
    p.scale = e.scale
    if (same(p.position, e.position) && same(p.rotation, e.rotation)) this.pending.delete(e)
  }

  private sync2D() {
    for (const [e, p] of this.pending) this.syncOne(e, p)
  }

  commitOne(e: Entity, interpolation: BodyInterpolation) {
    const p = this.pending.get(e)
    if (!p) return
    this.syncOne(e, p)
    if (!same(p.position, e.position)) {
      e.position = p.position
      interpolation.teleport(e, 'position')
    }
    if (!same(p.rotation, e.rotation)) {
      e.rotation = p.rotation
      interpolation.teleport(e, 'rotation')
    }
    this.pending.delete(e)
  }

  commit2D(interpolation: BodyInterpolation) {
    if (this.pending.size)
      for (const e of this.pending.keys()) this.commitOne(e, interpolation)
  }

  forget2D(e: Entity) {
    this.pending.delete(e)
  }

  // MoveRotation isolado conserva o caminho imediato. Mesmo um retorno ao
  // ângulo visual original precisa substituir uma rotação física pendente.
  movedRotation2D(e: Entity) {
    const p = this.pending.get(e)
    if (p) p.rotation = [...e.rotation]
  }

  body2D(e: Entity) {
    const p = this.pending.get(e)
    if (!p || this.poses[2]) return p
    this.syncOne(e, p)
    return this.pending.get(e)
  }

  shape2D(e: Entity) {
    return this.poses[2]?.get(e) ?? this.body2D(e)
  }

  auto(entities: Entity[], dimensions: number, value: number) {
    if (dimensions !== 2 && dimensions !== 3) return true
    if (dimensions === 2 && value === 1 && this.pending.size) this.sync2D()
    if (value === 1) delete this.poses[dimensions]
    else if (value === 0 && !this.poses[dimensions]) {
      this.poses[dimensions] = new WeakMap()
      this.sync(entities, dimensions)
    }
    return !this.poses[dimensions]
  }

  sync(entities: Entity[], dimensions: number, onlyNew = false) {
    if (dimensions === 2 && !onlyNew && this.pending.size) this.sync2D()
    const poses = this.poses[dimensions]
    if (!poses) return
    for (const e of entities) {
      if (!e.collider && !e.tiles?.solid && !(dimensions === 3 && e.terrain?.solid)) continue
      const pose = poses.get(e)
      const source = dimensions === 2 ? this.pending.get(e) ?? e : e
      if (!pose) poses.set(e, { position: [...source.position], rotation: [...source.rotation], scale: [...e.scale] })
      else if (!onlyNew) {
        for (let i = 0; i < 3; ++i) {
          pose.position[i] = source.position[i]
          pose.rotation[i] = source.rotation[i]
          pose.scale[i] = e.scale[i]
        }
      }
    }
  }

  // Instanciar um colisor estabelece sua pose inicial sem publicar alterações
  // ainda pendentes nos demais corpos da cena.
  register(entities: Entity[]) {
    this.sync(entities, 2, true)
    this.sync(entities, 3, true)
  }

  forQuery(kind: string) {
    if (!this.poses[2] && !this.poses[3] && !this.pending.size) return
    // As variantes NonAlloc acrescentam :capacidade depois da dimensão.
    const limit = kind.indexOf(':')
    const dimension = kind.at(limit < 0 ? -1 : limit - 1) === '2' ? 2 : 3
    if (dimension === 2 && !this.poses[2] && this.pending.size) {
      this.sync2D()
      return this.pending
    }
    return this.poses[dimension]
  }

  depth2D(e: Entity) {
    return this.poses[2]?.get(e)?.position[2] ?? e.position[2]
  }
}
