// SPDX-License-Identifier: MIT
import { materialCombinations } from './body-access'
import type { Entity } from './model'

type Contact = { a: string; b: string; data: Float32Array }
const key = (a: string, b: string) => (a < b ? a + ':' + b : b + ':' + a)

const priority2D = [0, 1, 4, 3, 5, 2], priority3D = [0, 1, 3, 4, 5, 2]

export function combineSurface(a: Entity['collider'], b: Entity['collider'], key: 'bounce' | 'friction' | 'staticFriction', d = 3) {
  const x = a?.[key] ?? (key === 'staticFriction' ? a?.friction : 0) ?? 0,
    y = b?.[key] ?? (key === 'staticFriction' ? b?.friction : 0) ?? 0,
    prop = key === 'bounce' ? 'bounceCombine' : 'frictionCombine'
  const order = d === 2 ? priority2D : priority3D
  const m = materialCombinations.indexOf(a?.[prop] ?? 'default')
  const n = materialCombinations.indexOf(b?.[prop] ?? 'default')
  switch (order[m] >= order[n] ? m : n) {
    case 1: return (x + y) * 0.5
    case 2: return Math.min(x, y)
    case 3: return x * y
    case 5: return Math.sqrt(x * y)
    default: return Math.max(x, y)
  }
}

// A memória do núcleo é compartilhada por várias partidas. Copie apenas as linhas
// ocupadas antes dos callbacks. Uma chamada de um script pode mover ou destruir o alvo.
export class ContactFrame {
  private byPair = new Map<string, Contact[]>()
  private byObject = new Map<string, Contact[]>()
  private bodies?: Map<string, Entity>
  private dimensions = 3

  begin(bodies?: Map<string, Entity>, dimensions = 3) {
    this.dimensions = dimensions
    this.byPair.clear()
    this.byObject.clear()
    this.bodies = bodies
  }

  record = (a: string, b: string, data: Float32Array, offset: number) => {
    // Um mapa pode gerar várias linhas do núcleo para o mesmo par lógico.
    const row = new Float32Array(17)
    row.set(data.subarray(offset, offset + 15))
    const ca = this.bodies?.get(a)?.collider,
      cb = this.bodies?.get(b)?.collider
    row[15] = combineSurface(ca, cb, 'friction', this.dimensions)
    row[16] = combineSurface(ca, cb, 'bounce', this.dimensions)
    const contact = { a, b, data: row }
    this.add(this.byPair, key(a, b), contact)
    this.add(this.byObject, a, contact)
    this.add(this.byObject, b, contact)
  }

  private add(index: Map<string, Contact[]>, id: string, item: Contact) {
    const list = index.get(id)
    if (list) list.push(item)
    else index.set(id, [item])
  }

  // Um gatilho participa de IsTouching, mas não fornece pontos ou impulsos.
  sensor(a: string, b: string) {
    const contact = { a, b, data: new Float32Array(0) }
    this.add(this.byPair, key(a, b), contact)
    this.add(this.byObject, a, contact)
    this.add(this.byObject, b, contact)
  }

  read(id: string, other: string, includeSensors: boolean) {
    const contacts = other ? this.byPair.get(key(id, other)) : this.byObject.get(id)
    if (!contacts) return ''
    const lines: string[] = []
    for (const { a, b, data: v } of contacts) {
      const target = id === a ? b : a
      if (!v.length) {
        if (includeSensors) lines.push(target)
        continue
      }
      const s = id === a ? 1 : -1
      // Normal e impulso aplicados ao receptor. A velocidade do contato
      // usa o outro corpo como referência móvel (outro menos receptor).
      lines.push(
        [
          target,
          v[0],
          v[1],
          v[2],
          s * v[3],
          s * v[4],
          s * v[5],
          -s * v[6],
          -s * v[7],
          -s * v[8],
          s * v[9],
          s * v[10],
          s * v[11],
          v[12],
          v[13],
          -v[14],
          v[15],
          v[16],
        ].join(','),
      )
    }
    return lines.join(';')
  }
}
