// SPDX-License-Identifier: MIT
import { effectiveMass } from './body-access'
import { colliderSupport } from './collider-pose'
import { combineSurface as combined, type ContactFrame } from './contact-frame'
import type { CollisionFilters } from './collision-filters'
import { meshPath, sweepTriangle } from './mesh-sweep'
import type { Entity, Vec } from './model'
import type { Kernel } from './kernel'
import { releaseSupport, sweepArc, terrainMotion, visitTerrain, type Grid, type Hit } from './terrain-arc'
import type { Triangle } from './terrain-triangle'
import { terrainVertices } from './terrain-surface'
export { solidTerrain } from './terrain-surface'

const epsilon = 1e-5
const timeTolerance = 1e-8

// O apoio linear pode ajustar a altura na posição final mesmo quando a
// primeira entrada ocorreu antes. O instante continua ordenando os eventos.
type TerrainHit = Hit & { adjustAtEnd?: boolean }

function allowed(filters: CollisionFilters, e: Entity, other: Entity) {
  const a = e.collider!,
    b = other.collider
  if (a.joint?.target === other.id && !a.joint.connected) return false
  const mask = a.mask & (b?.layer ?? 1)
  if (!mask || filters.pair(e.id, other.id)) return false
  for (let bits = a.layer & (b?.mask ?? 65535); bits; bits &= bits - 1)
    if (mask & filters.layerMask(3, 31 - Math.clz32(bits & -bits))) return true
  return false
}

// Varredura do centro contra a superfície superior expandida pelo colisor.
// Projete os semieixos sobre cada plano. Para uma forma inclinada, o recorte
// nas bordas dos triângulos é conservador. Refine as arestas para as verticais.
function sweep(g: Grid, e: Entity, start: Vec, endY = e.position[1]): TerrainHit | undefined {
  const { owner, detail: n, samples, holes } = g
  const { half, radius, offset, axes, project } = colliderSupport(e, 3)
  const rx = n / owner.scale[0],
    rz = n / owner.scale[2]
  const x = (start[0] + offset[0] - owner.position[0]) * rx + n / 2
  const y = start[1] + offset[1] - owner.position[1]
  const z = (start[2] + offset[2] - owner.position[2]) * rz + n / 2
  const dx = (e.position[0] - start[0]) * rx,
    dy = endY - start[1],
    dz = (e.position[2] - start[2]) * rz
  const hx = half[0] * Math.abs(rx),
    hz = half[2] * Math.abs(rz)
  const minX = Math.max(0, Math.floor(x + Math.min(0, dx) - hx))
  const maxX = Math.min(n - 1, Math.floor(x + Math.max(0, dx) + hx))
  const minZ = Math.max(0, Math.floor(z + Math.min(0, dz) - hz))
  const maxZ = Math.min(n - 1, Math.floor(z + Math.max(0, dz) + hz))
  if (minX > maxX || minZ > maxZ) return
  const height = owner.scale[1] * owner.terrain!.height
  const diagonal = project(rx, 0, -rz)
  let best: TerrainHit | undefined,
    enter = 0,
    exit = 1,
    gap = 0,
    endGap = 0,
    nx = 0,
    nz = 0
  // Restrinja o intervalo de tempo pela desigualdade a + b*t <= 0.
  function clip(a: number, b: number) {
    if (b < 0) enter = Math.max(enter, -a / b)
    else if (b > 0) exit = Math.min(exit, -a / b)
    else if (a > 0) return false
    return enter <= exit
  }
  function triangle(u: number, v: number, lo: number, hi: number, mid: number, right: boolean) {
    enter = 0
    exit = 1
    if (
      !clip(-u - hx, -dx) ||
      !clip(u - 1 - hx, dx) ||
      !clip(-v - hz, -dz) ||
      !clip(v - 1 - hz, dz) ||
      !clip((right ? v - u : u - v) - diagonal, right ? dz - dx : dx - dz)
    )
      return
    gap = endGap = -Infinity
    const lateral = enter
    let impactX = 0,
      impactZ = 0
    const sx = right ? mid - lo : hi - mid,
      sz = right ? hi - mid : mid - lo
    // A distância de apoio do colisor é medida em unidades do mundo.
    function plane(a: number, b: number) {
      const ax = a * rx,
        bz = b * rz
      const intercept = Math.max(lo, hi - a - b, mid - (right ? a : b))
      const support = project(-ax, 1, -bz)
      const startGap = y - intercept - a * u - b * v - support,
        delta = dy - a * dx - b * dz
      gap = Math.max(gap, startGap)
      if (startGap + delta > endGap) {
        endGap = startGap + delta
        nx = -ax
        nz = -bz
      }
      const previous = enter
      if (!clip(startGap - epsilon, delta)) return false
      if (enter > previous) {
        impactX = -ax
        impactZ = -bz
      }
      return true
    }
    if (!plane(sx, sz)) return
    if (
      (sx || sz) &&
      (!plane(0, 0) || !plane(sx, 0) || !plane(0, sz) || !plane(hi - lo, 0) || !plane(0, hi - lo))
    )
      return
    // Uma superfície aberta não empurra objetos que chegam por baixo.
    if (gap < -half[1] - epsilon || (lateral > 0 && enter <= lateral && gap < -epsilon)) return
    if (gap <= epsilon && endGap > gap + epsilon) return
    const end = exit >= 1
    if (!end && (enter === lateral || gap <= epsilon)) return
    let level = end ? y + dy - endGap : y + dy * enter
    if (end && radius && half[0] === radius && half[2] === radius) {
      // A projeção do ponto de tangência precisa estar no triângulo. Fora
      // dele, o contato real pertence a uma aresta ou a uma das suas pontas.
      const px = u + dx,
        pz = v + dz
      const wx = sx * rx,
        wz = sz * rz
      const r = radius / Math.hypot(1, wx, wz)
      const tx = px + r * wx * rx,
        tz = pz + r * wz * rz
      if (tx < 0 || tx > 1 || tz < 0 || tz > 1 || (right ? tx < tz : tx > tz)) {
        level = -Infinity
        // Parametrize a aresta pela distância horizontal. O máximo de
        // altura(t) + sqrt(raio² - distância²(t)) tem solução fechada.
        function edge(a: number, b: number, h: number, du: number, dv: number, dh: number) {
          const x = (a - px) / rx,
            z = (b - pz) / rz
          const ex = du / rx,
            ez = dv / rz,
            length = Math.hypot(ex, ez)
          const across = (ex * z - ez * x) / length
          const available = radius * radius - across * across
          if (available < 0) return
          const t = Math.max(
            0,
            Math.min(
              1,
              -(x * ex + z * ez) / (length * length) +
                (dh * Math.sqrt(available)) / (length * Math.hypot(length, dh)),
            ),
          )
          const cx = x + t * ex,
            cz = z + t * ez
          const square = radius * radius - cx * cx - cz * cz
          if (square <= 0) return
          const rise = Math.sqrt(square),
            top = h + t * dh + rise + half[1] - radius
          if (top > level) {
            level = top
            nx = -cx / rise
            nz = -cz / rise
          }
        }
        const a = right ? 1 : 0,
          b = 1 - a
        edge(0, 0, lo, a, b, mid - lo)
        edge(a, b, mid, b, a, hi - mid)
        edge(0, 0, lo, 1, 1, hi - lo)
        if (level < y + dy - epsilon) return
      }
    }
    level += owner.position[1]
    if (!best || level > best.height || (level === best.height && enter < best.time))
      best = {
        time: enter,
        adjustAtEnd: end,
        height: level,
        nx: end ? nx : impactX,
        nz: end ? nz : impactZ,
        owner,
        axes,
        offset,
        radius,
      }
  }
  for (let j = minZ; j <= maxZ; j++)
    for (let i = minX; i <= maxX; i++) {
      if (holes.has(i + j * n)) continue
      const k = i + j * (n + 1),
        lo = samples[k] * height,
        hi = samples[k + n + 2] * height
      const a = samples[k + 1] * height,
        b = samples[k + n + 1] * height
      if (
        Math.min(y, y + dy) - half[1] > Math.max(lo, hi, a, b) + epsilon ||
        y + half[1] < Math.min(lo, hi, a, b) - epsilon
      )
        continue
      triangle(x - i, z - j, lo, hi, a, true)
      triangle(x - i, z - j, lo, hi, b, false)
    }
  return best
}

// Na borda de um recorte uma esfera ou cápsula alcança o plano estendido
// antes da aresta. Para ordenar as superfícies, use o mesmo teste geométrico
// da malha. A altura de apoio no fim do movimento continua sendo a do relevo.
function entryTime(field: Grid, path: ReturnType<typeof meshPath>, sensor: boolean) {
  let first = Infinity
  visitTerrain(field, path, (triangle) => {
    const hit = sweepTriangle(path, triangle, Math.min(1, first), sensor, true)
    if (hit) first = hit.time
  })
  return first
}

function land(e: Entity, start: Vec, hit: TerrainHit, ground: Set<string>, kernel: Kernel, index: number) {
  const c = e.collider!,
    locks = c.locks ?? 0,
    floor = hit.owner.collider
  if (hit.pose) {
    // Travas lineares restringem o centro de massa. A origem ainda pode
    // girar ao redor dele, mesmo com a translação completamente bloqueada.
    for (let i = 0; i < 3; i++) {
      e.position[i] = hit.pose.position[i]
      e.rotation[i] = hit.pose.rotation[i]
    }
  } else {
    if (locks & 2) return
    if (!hit.adjustAtEnd && hit.time < 1) {
      for (const i of [0, 2]) e.position[i] = start[i] + (e.position[i] - start[i]) * hit.time
    }
    e.position[1] = hit.height - hit.offset[1]
  }
  if (Math.hypot(hit.nx, hit.nz, 1) * 0.65 < 1) ground.add(e.id)
  kernel.surfaceImpact(
    e,
    index,
    hit.nx,
    hit.nz,
    combined(c, floor, 'bounce'),
    combined(c, floor, 'friction'),
    hit.pose?.point,
    1,
    combined(c, floor, 'staticFriction'),
  )
}

export class TerrainContacts {
  private readonly cache = new WeakMap<Entity, Grid & { seed: number; heights?: number[]; cuts?: number[] }>()
  private readonly fields: Grid[] = []
  private readonly starts = new Map<Entity, { position: Vec; rotation?: Vec; index: number }>()
  hasSensor = false
  begin() {
    this.fields.length = 0
    this.starts.clear()
    this.hasSensor = false
  }
  add(owner: Entity) {
    const t = owner.terrain!
    let grid = this.cache.get(owner)
    if (
      !grid ||
      grid.detail !== t.detail ||
      grid.seed !== t.seed ||
      grid.heights !== t.heights ||
      grid.cuts !== t.holes
    ) {
      grid = {
        owner,
        detail: t.detail,
        seed: t.seed,
        heights: t.heights,
        cuts: t.holes,
        samples: terrainVertices(t),
        holes: new Set(t.holes),
      }
      this.cache.set(owner, grid)
    }
    this.fields.push(grid)
    this.hasSensor ||= !!owner.collider?.sensor
  }
  capture(bodies: Entity[], settings?: import('./physics-settings').PhysicsSettings) {
    if (this.fields.length)
      for (let index = 0; index < bodies.length; ++index) {
        const e = bodies[index]
        if (e.collider?.type === 'dynamic' && (!settings || settings.detects(e)))
          this.starts.set(e, {
            position: [...e.position],
            rotation: e.collider.continuous ? [...e.rotation] : undefined,
            index,
          })
      }
  }
  // Quem disputa o primeiro toque com uma malha precisa do instante de
  // entrada na face, não da altura final usada pelo ajuste de apoio linear.
  // Retire só esses corpos da passagem exclusiva de terrenos.
  hasCapture(e: Entity) {
    return this.starts.has(e)
  }
  takeForSweep(e: Entity) {
    this.starts.delete(e)
  }
  visit(
    filters: CollisionFilters,
    e: Entity,
    bounds: { min: number[]; max: number[] },
    accept: (owner: Entity, triangle: Triangle) => void,
  ) {
    for (const field of this.fields) {
      const floor = field.owner
      if (!floor.active || !allowed(filters, e, floor)) continue
      visitTerrain(field, bounds, (tri) => accept(floor, tri))
    }
  }
  resolve(kernel: Kernel, ground: Set<string>, pairs: Set<string>, record?: ContactFrame['record']) {
    for (const [e, { position: start, rotation, index }] of this.starts) {
      let motion = rotation && terrainMotion(e, start, rotation, kernel.stepSeconds)
      for (;;) {
        const sensors: Hit[] = []
        let best: TerrainHit | undefined
        let path: ReturnType<typeof meshPath> | undefined
        for (const field of this.fields) {
          const floor = field.owner
          if (!floor.active || !allowed(kernel.filters, e, floor)) continue
          const sensor = !!(floor.collider?.sensor || e.collider?.sensor)
          const hit: TerrainHit | undefined = motion
            ? sweepArc(field, motion, sensor)
            : sweep(field, e, start)
          if (!hit) continue
          if (
            hit.adjustAtEnd &&
            hit.radius &&
            hit.time > 0 &&
            this.fields.length > 1 &&
            !e.collider!.sensor
          ) {
            path ??= meshPath(e, { position: start, rotation: e.rotation }, kernel.stepSeconds, false)
            const time = entryTime(field, path, sensor)
            if (time < Infinity) hit.time = time
          }
          if (sensor) sensors.push(hit)
          else if (!best || hit.time < best.time || (hit.time === best.time && hit.height > best.height))
            best = hit
        }
        let support: Vec | undefined
        for (const hit of sensors) {
          if (best && hit.time > best.time + timeTolerance) {
            // A entrada na face pode ser seguida de deslizamento. Reteste
            // apenas esse trecho com a altura corrigida, sem a queda livre.
            if (!best.adjustAtEnd) continue
            const t = best.time
            support ??= start.map((v, i) => v + (e.position[i] - v) * t) as Vec
            if (!sweep(this.cache.get(hit.owner)!, e, support, best.height - best.offset[1])) continue
          }
          pairs.add(key(e.id, hit.owner.id))
        }
        if (!best) break
        pairs.add(key(e.id, best.owner.id))
        const c = e.collider!
        const before = record ? [...c.velocity] : null
        const gap = e.position[1] + best.offset[1] - best.height
        land(e, start, best, ground, kernel, index)
        if (record && before) {
          const row = new Float32Array(16)
          const normal = [best.nx, 1, best.nz]
          const length = Math.hypot(...normal)
          const mass = effectiveMass(e, '3D')
          for (let i = 0; i < 3; i++) {
            const n = normal[i] / length
            let extent = n * best.radius
            for (const axis of best.axes) {
              const dot = best.nx * axis[0] + axis[1] + best.nz * axis[2]
              if (Math.abs(dot) > 1e-12) extent += Math.sign(dot) * axis[i]
            }
            row[i] = best.pose?.point?.[i] ?? e.position[i] + best.offset[i] - extent
            row[3 + i] = n
            row[6 + i] = before[i]
            row[9 + i] = mass * (c.velocity[i] - before[i])
            row[13] += n * row[9 + i]
          }
          row[12] = best.adjustAtEnd ? gap / length : 0
          record(e.id, best.owner.id, row, 0)
        }
        if (!motion || motion.released || best.time !== 0) break
        motion = releaseSupport(e, kernel.stepSeconds)
        if (!motion) break
      }
    }
  }
}
function key(a: string, b: string) {
  return a < b ? a + ':' + b : b + ':' + a
}
