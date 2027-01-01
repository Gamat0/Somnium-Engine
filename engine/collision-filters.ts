// SPDX-License-Identifier: MIT
import type { Entity } from './model'

const layers = 16
const header = 1 + layers
const maxPairs = 32768
export const filterCapacity = header + 8192 + maxPairs

// O estado pertence ao mundo. O índice numérico de um corpo pode mudar a
// cada passo, enquanto o ID da raiz é estável, inclusive para mapas sólidos.
interface Group {
  others: Set<string>
  owner: number
}

export class CollisionFilters {
  private readonly rows2D = new Uint32Array(layers)
  private readonly rows3D = new Uint32Array(layers)
  private readonly groups = new Map<string, Group>()
  private pairs = 0

  clear() {
    this.rows2D.fill(0)
    this.rows3D.fill(0)
    this.groups.clear()
    this.pairs = 0
  }

  // As APIs públicas leem bits permitidos. No núcleo o zero significa
  // ausência de restrições, o que deixa o caminho padrão sem filtros.
  layerMask(d: number, layer: number, value = -1) {
    if ((d !== 2 && d !== 3) || !Number.isInteger(layer) || layer < 0 || layer >= layers) return 0
    const rows = d === 2 ? this.rows2D : this.rows3D
    if (value >= 0) {
      const bit = 1 << layer
      for (let i = 0; i < layers; ++i) rows[i] = value & (1 << i) ? rows[i] & ~bit : rows[i] | bit
      rows[layer] = ~value & 0xffff
    }
    return ~rows[layer] & 0xffff
  }

  private add(a: string, b: string) {
    let group = this.groups.get(a)
    if (!group) {
      group = { others: new Set(), owner: 0 }
      this.groups.set(a, group)
    }
    group.others.add(b)
  }

  private remove(a: string, b: string) {
    const group = this.groups.get(a)!
    group.others.delete(b)
    if (!group.others.size) this.groups.delete(a)
  }

  // -1 lê o estado. Remover um par não altera as máscaras nem as juntas.
  pair(a: string, b: string, value = -1) {
    if (a === b) return 0
    const ignored = this.groups.get(a)?.others.has(b) ?? false
    if (value < 0 || ignored === !!value) return +ignored
    if (value) {
      if (this.pairs >= maxPairs) return -1
      this.add(a, b)
      this.add(b, a)
      ++this.pairs
    } else {
      this.remove(a, b)
      this.remove(b, a)
      --this.pairs
    }
    return +!!value
  }

  forget(id: string) {
    const group = this.groups.get(id)
    if (!group) return
    for (const other of group.others) this.remove(other, id)
    this.pairs -= group.others.size
    this.groups.delete(id)
  }

  // Leiaute de native/physics.cpp. O bloco vazio custa uma palavra. Com
  // pares, a primeira ocorrência de cada raiz gera um índice a partir de 1.
  pack(objects: Entity[], d: number, data: Uint32Array) {
    const rows = d === 2 ? this.rows2D : this.rows3D
    const hasLayers = rows.some(Boolean)
    data[0] = hasLayers ? header : 0
    if (!hasLayers && !this.pairs) return
    data.set(rows, 1)
    if (!this.pairs) return
    for (const group of this.groups.values()) group.owner = 0
    for (let i = 0; i < objects.length; ++i) {
      const id = objects[i].id
      const tile = id.indexOf('@')
      const group = this.groups.get(tile < 0 ? id : id.slice(0, tile))
      if (group && !group.owner) group.owner = i + 1
      data[header + i] = group?.owner ?? 0
    }
    const start = header + objects.length
    let end = start
    for (const { owner, others } of this.groups.values()) {
      if (!owner) continue
      for (const id of others) {
        const other = this.groups.get(id)!.owner
        if (owner < other) data[end++] = ((owner - 1) << 13) | (other - 1)
      }
    }
    if (end > start) {
      data.subarray(start, end).sort()
      data[0] = end
    }
  }
}
