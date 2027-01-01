// SPDX-License-Identifier: MIT
import { arc, compose, orientation, rotate, turn, type Orientation } from './angular-math'
import { centerOffset } from './body-access'
import { colliderSupport } from './collider-pose'
import type { Entity, Vec } from './model'
import {
  add,
  contactPoint,
  cross,
  dot,
  scale,
  separation,
  sub,
  triangle,
  type Triangle,
} from './terrain-triangle'

export type Grid = { owner: Entity; detail: number; samples: ArrayLike<number>; holes: Set<number> }
export type Hit = {
  time: number
  height: number
  nx: number
  nz: number
  owner: Entity
  axes: Vec[]
  offset: Vec
  radius: number
  pose?: { position: Vec; rotation: Vec; point?: Vec }
}

const tolerance = 2e-7
const identity: Orientation = [0, 0, 0, 1]
const basis: Vec[] = [
  [1, 0, 0],
  [0, 1, 0],
  [0, 0, 1],
]

// Convenção YXZ de physics-angular.hpp. Mantenha o ramo mais próximo
// do início, inclusive no polo, onde só a combinação de Y e Z é conhecida.
export function euler([x, y, z, w]: Orientation, start: Vec): Vec {
  const degrees = 180 / Math.PI
  const s = 2 * (x * w - y * z),
    a = 2 * (x * z + y * w),
    b = 1 - 2 * (x * x + y * y)
  const c = Math.hypot(a, b)
  const pitch = Math.atan2(s, c) * degrees
  function nearest(angle: number, i: number) {
    return angle + 360 * Math.round((start[i] - angle) / 360)
  }
  if (c < 1e-12) {
    const combined = Math.atan2(2 * (y * w - x * z), 1 - 2 * (y * y + z * z)) * degrees
    return [nearest(pitch, 0), nearest(combined + Math.sign(s) * start[2], 1), start[2]]
  }
  const yaw = Math.atan2(a, b) * degrees,
    roll = Math.atan2(2 * (x * y + z * w), 1 - 2 * (x * x + z * z)) * degrees
  const first = [pitch, yaw, roll].map(nearest) as Vec
  const second = [180 - pitch, yaw + 180, roll + 180].map(nearest) as Vec
  return Math.hypot(...sub(first, start)) <= Math.hypot(...sub(second, start)) ? first : second
}

export function terrainMotion(e: Entity, position: Vec, rotation: Vec, dt: number, released = false) {
  const before = orientation(rotation),
    now = orientation(e.rotation)
  let spin = arc(before, now)
  const step = scale(e.collider!.angularVelocity ?? [0, 0, 0], dt)
  // A velocidade já passou por torque, travas, limite e amortecimento.
  // Só recupere as voltas se o giro medido explicar a pose entregue pelo núcleo.
  if (Math.hypot(...step) >= Math.PI - 1e-8) {
    const end = turn(before, step, 1)
    if (Math.abs(end.reduce((v, q, i) => v + q * now[i], 0)) > 1 - 1e-12) spin = step
  }
  const angle = Math.hypot(...spin)
  if (!angle) return
  const initial = { ...e, rotation }
  const { axes, offset, radius } = colliderSupport(initial, 3)
  const pivot = centerOffset(initial, '3D'),
    lever = sub(offset, pivot)
  const start = add(position, pivot),
    travel = sub(add(e.position, centerOffset(e, '3D')), start)
  let corners = [lever]
  for (const axis of axes) corners = corners.flatMap((v) => [add(v, axis), sub(v, axis)])
  const unit = scale(spin, 1 / angle)
  const orbit = corners.map((v) => ({ along: dot(unit, v), radial: Math.hypot(...cross(unit, v)) }))
  const speed = angle * Math.max(...orbit.map((p) => p.radial))
  // A dilatação esférica não gira. A projeção do círculo de cada canto
  // limita todo o arco, sem amostrar ângulos nem perder voltas completas.
  function low(n: Vec) {
    const cosine = dot(unit, n),
      sine = Math.hypot(...cross(unit, n))
    let bound = Infinity
    for (const { along, radial } of orbit) bound = Math.min(bound, along * cosine - radial * sine)
    let initial = dot(lever, n)
    for (const axis of axes) initial -= Math.abs(dot(axis, n))
    return Math.max(bound, initial - speed * sine) - radius - tolerance
  }
  const min = basis.map((n, i) => start[i] + Math.min(0, travel[i]) + low(n))
  const max = basis.map((n, i) => start[i] + Math.max(0, travel[i]) - low(scale(n, -1)))
  return {
    rotation,
    before,
    spin,
    start,
    travel,
    pivot,
    axes,
    offset,
    radius,
    lever,
    corners,
    speed,
    min,
    max,
    low,
    released,
  }
}
type Motion = NonNullable<ReturnType<typeof terrainMotion>>

// Um apoio em t=0 consome o impulso, mas não o passo inteiro. Integre
// o movimento tangencial já corrigido e teste outro encontro no mesmo arco.
export function releaseSupport(e: Entity, dt: number) {
  const c = e.collider!,
    start: Vec = [...e.position],
    rotation: Vec = [...e.rotation]
  const pivot = centerOffset(e, '3D')
  const q = turn(identity, c.angularVelocity ?? [0, 0, 0], dt)
  const position = sub(add(add(start, pivot), c.velocity, dt), rotate(q, pivot))
  const angles = euler(compose(q, orientation(rotation)), rotation)
  for (let k = 0; k < 3; k++) {
    e.position[k] = position[k]
    e.rotation[k] = angles[k]
  }
  return terrainMotion(e, start, rotation, dt, true)
}

// Ao longo da normal separadora n cada canto descreve uma senoide + reta.
// O módulo da segunda derivada é limitado por |n × ω| vezes a maior
// velocidade orbital. A primeira raiz da cota quadrática dá um avanço
// seguro, inclusive ao raspar uma aresta em uma fração curta do passo.
export function advance(m: Motion, q: Orientation, normal: Vec, gap: number) {
  const axis = cross(normal, m.spin),
    linear = dot(normal, m.travel)
  const acceleration = Math.hypot(...axis) * m.speed
  const corners = m.corners.map((p) => rotate(q, p))
  let low = Infinity,
    step = Infinity
  for (const p of corners) low = Math.min(low, dot(normal, p))
  for (const p of corners) {
    const g = gap + (dot(normal, p) - low)
    const v = linear + dot(axis, p)
    if (acceleration || v < 0) {
      const root = Math.sqrt(v * v + 2 * acceleration * g)
      step = Math.min(step, v <= 0 ? (2 * g) / (root - v) : (root + v) / acceleration)
    }
  }
  return step
}

function impact(m: Motion, owner: Entity, tri: Triangle, end: number, sensor: boolean): Hit | undefined {
  const initial = dot(tri.normal, sub(m.start, tri.points[0])) + m.low(tri.normal)
  const travel = dot(tri.normal, m.travel)
  if (initial > 0 && initial + travel * end > 0) return
  let t = initial > 0 ? -initial / travel : 0
  // Ignore voltas anteriores à chegada da órbita à célula.
  for (let k = 0; k < 3; ++k) {
    const speed = m.travel[k]
    if (!speed) continue
    const [a, b, c] = tri.points
    const low = Math.min(a[k], b[k], c[k]),
      high = Math.max(a[k], b[k], c[k])
    if (speed > 0) {
      t = Math.max(t, 1 + (low - m.max[k]) / speed)
      end = Math.min(end, (high - m.min[k]) / speed)
    } else {
      t = Math.max(t, 1 + (high - m.min[k]) / speed)
      end = Math.min(end, (low - m.max[k]) / speed)
    }
  }
  const speed = Math.hypot(...m.travel) + m.speed
  for (let iteration = 0; iteration < 256 && t <= end; iteration++) {
    const q = turn(identity, m.spin, t)
    const center = add(m.start, m.travel, t),
      offset = rotate(q, m.offset)
    const position = sub(center, rotate(q, m.pivot))
    const pose = { center: add(position, offset), axes: m.axes.map((v) => rotate(q, v)), radius: m.radius }
    const hit = separation(pose, tri),
      n = hit.normal
    let step: number
    if (hit.gap > tolerance) step = advance(m, q, n, hit.gap - tolerance * 0.25)
    else {
      // O terreno é uma superfície aberta. Uma passagem pelo verso não
      // exclui outro encontro com a face de cima no restante da volta.
      if (n[1] > 1e-8 && dot(n, tri.normal) > 0 && (t === 0 || hit.gap >= -tolerance)) {
        const point = contactPoint(pose, tri, hit, 4 * tolerance)
        const angular = cross(n, m.spin)
        let closing = dot(n, m.travel)
        if (point) closing += dot(angular, sub(point, center))
        else {
          closing += dot(angular, rotate(q, m.lever))
          for (const axis of pose.axes) {
            const side = dot(axis, n),
              speed = dot(angular, axis)
            closing -= Math.abs(side) > 1e-12 ? Math.sign(side) * speed : Math.abs(speed)
          }
        }
        if (
          (sensor && closing <= tolerance) ||
          closing < -(m.released ? 8 : 1) * tolerance ||
          (!m.released && t === 0 && closing <= tolerance)
        )
          return {
            time: t,
            owner,
            height: pose.center[1],
            nx: n[0] / n[1],
            nz: n[2] / n[1],
            axes: pose.axes,
            offset,
            radius: pose.radius,
            pose: { position, rotation: euler(compose(q, m.before), m.rotation), point },
          }
        step = advance(m, q, n, Math.max(0, hit.gap) + tolerance / 2)
      } else {
        step = Math.max(4 * tolerance, -hit.gap) / speed
      }
    }
    if (!(step > 0) || t + step > end || t + step === t) break
    t += step
  }
}

// A grade preserva a diagonal vista no editor e os recortes. A varredura
// mista e o arco exclusivo do terreno percorrem as mesmas faces candidatas.
export function visitTerrain(
  { owner, samples, holes, detail: n }: Grid,
  m: Pick<Motion, 'min' | 'max'>,
  visit: (tri: Triangle) => void,
) {
  const p = owner.position,
    dx = owner.scale[0] / n,
    dz = owner.scale[2] / n
  const height = owner.scale[1] * owner.terrain!.height
  const bounds = (i: number, step: number) => {
    const a = (m.min[i] - p[i]) / step + n / 2,
      b = (m.max[i] - p[i]) / step + n / 2
    return [Math.max(0, Math.floor(Math.min(a, b))), Math.min(n - 1, Math.floor(Math.max(a, b)))]
  }
  const [x0, x1] = bounds(0, dx),
    [z0, z1] = bounds(2, dz)
  if (x0 > x1 || z0 > z1) return
  // Uma região coplanar sem recortes equivale a dois triângulos grandes.
  // Comprove a igualdade dos vértices antes de eliminar as costuras.
  function planar() {
    if (holes.size || (x1 === x0 && z1 === z0)) return false
    const k = x0 + z0 * (n + 1),
      origin = samples[k]
    const sx = samples[k + 1] - origin,
      sz = samples[k + n + 1] - origin
    for (let j = z0; j <= z1 + 1; ++j)
      for (let i = x0; i <= x1 + 1; ++i)
        if (samples[i + j * (n + 1)] !== origin + (i - x0) * sx + (j - z0) * sz) return false
    return true
  }
  const merged = planar()
  const width = merged ? x1 - x0 + 1 : 1,
    depth = merged ? z1 - z0 + 1 : 1
  for (let j = z0; j <= z1; j += depth)
    for (let i = x0; i <= x1; i += width) {
      if (holes.has(i + j * n)) continue
      const k = i + j * (n + 1),
        x = p[0] + (i - n / 2) * dx,
        z = p[2] + (j - n / 2) * dz
      const a = p[1] + samples[k] * height,
        b = p[1] + samples[k + width] * height
      const c = p[1] + samples[k + depth * (n + 1)] * height,
        d = p[1] + samples[k + depth * (n + 1) + width] * height
      if (m.min[1] > Math.max(a, b, c, d) || m.max[1] < Math.min(a, b, c, d)) continue
      const lo: Vec = [x, a, z],
        hi: Vec = [x + dx * width, d, z + dz * depth]
      visit(triangle(lo, [hi[0], b, z], hi))
      visit(triangle(lo, [x, c, hi[2]], hi))
    }
}

export function sweepArc(grid: Grid, m: Motion, sensor: boolean) {
  let best: Hit | undefined
  visitTerrain(grid, m, (tri) => {
    const hit = impact(m, grid.owner, tri, Math.min(1, (best?.time ?? 1) + 1e-8), sensor)
    if (hit && (!best || hit.time < best.time - 1e-8 || (best.pose?.point && !hit.pose?.point))) best = hit
  })
  return best
}
