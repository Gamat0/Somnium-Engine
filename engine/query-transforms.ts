// SPDX-License-Identifier: MIT
import type { Entity } from './model'

export type QueryPose = Pick<Entity, 'position' | 'rotation' | 'scale'>
type Poses = WeakMap<Entity, QueryPose>

// Pertence ao World. Somente uma dimensão com atualização automática desligada
// precisa de memória adicional. A identidade do objeto evita reusar poses por id.
export class QueryTransforms {
  private poses: Partial<Record<number, Poses>> = {}

  auto(entities: Entity[], dimensions: number, value: number) {
    if (dimensions !== 2 && dimensions !== 3) return true
    if (value === 1) delete this.poses[dimensions]
    else if (value === 0 && !this.poses[dimensions]) {
      this.poses[dimensions] = new WeakMap()
      this.sync(entities, dimensions)
    }
    return !this.poses[dimensions]
  }

  sync(entities: Entity[], dimensions: number, onlyNew = false) {
    const poses = this.poses[dimensions]
    if (!poses) return
    for (const e of entities) {
      if (!e.collider && !e.tiles?.solid && !(dimensions === 3 && e.terrain?.solid)) continue
      const pose = poses.get(e)
      if (!pose) poses.set(e, { position: [...e.position], rotation: [...e.rotation], scale: [...e.scale] })
      else if (!onlyNew) {
        for (let i = 0; i < 3; ++i) {
          pose.position[i] = e.position[i]
          pose.rotation[i] = e.rotation[i]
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
    if (!this.poses[2] && !this.poses[3]) return
    // As variantes NonAlloc acrescentam :capacidade depois da dimensão.
    const limit = kind.indexOf(':')
    return this.poses[kind.at(limit < 0 ? -1 : limit - 1) === '2' ? 2 : 3]
  }

  depth2D(e: Entity) {
    return this.poses[2]?.get(e)?.position[2] ?? e.position[2]
  }
}
