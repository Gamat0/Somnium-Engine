// SPDX-License-Identifier: MIT
import type { Vec } from './model'

export type Triangle = { points: Vec[]; edges: Vec[]; normal: Vec }
export type Pose = { center: Vec; axes: Vec[]; radius: number }
export type Separation = { gap: number; normal: Vec; point?: Vec }

export function dot(a: Vec, b: Vec) {
  return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
}
export function add(a: Vec, b: Vec, t = 1): Vec {
  return [a[0] + b[0] * t, a[1] + b[1] * t, a[2] + b[2] * t]
}
export function sub(a: Vec, b: Vec): Vec {
  return add(a, b, -1)
}
export function cross(a: Vec, b: Vec): Vec {
  return [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]]
}
export function scale(a: Vec, t: number): Vec {
  return [a[0] * t, a[1] * t, a[2] * t]
}

export function triangle(a: Vec, b: Vec, c: Vec): Triangle {
  const edges = [sub(b, a), sub(c, b), sub(a, c)]
  const n = cross(edges[0], edges[1])
  return { points: [a, b, c], edges, normal: scale(n, Math.sign(n[1]) / Math.hypot(...n)) }
}

// Os treze eixos separam a caixa orientada do triângulo finito. Testar só
// o plano e a projeção XZ dá falsos toques perto de uma borda ou de um furo.
function boxDistance({ center, axes }: Pose, tri: Triangle): Separation {
  const [a, b, c] = tri.points.map((p) => sub(p, center))
  let gap = -Infinity,
    normal = tri.normal
  function test(axis: Vec) {
    const length = Math.hypot(...axis)
    if (!length) return
    const width = Math.abs(dot(axis, axes[0])) + Math.abs(dot(axis, axes[1])) + Math.abs(dot(axis, axes[2]))
    const u = dot(a, axis),
      v = dot(b, axis),
      w = dot(c, axis)
    const front = -Math.max(u, v, w),
      back = Math.min(u, v, w)
    const distance = (Math.max(front, back) - width) / length
    if (distance > gap + 1e-12) {
      gap = distance
      normal = scale(axis, (front >= back ? 1 : -1) / length)
    }
  }
  test(tri.normal)
  for (const axis of axes) {
    test(axis)
    for (const edge of tri.edges) test(cross(axis, edge))
  }
  return { gap, normal }
}

const clamp = (s: number) => Math.max(0, Math.min(1, s))

// A projeção do segmento central de uma cápsula pode atravessar o interior
// sem nenhuma ponta lá dentro. Recorte o intervalo nos três semiplanos e
// compare o mínimo na face aos mínimos segmento/aresta. Esfera = ponto.
export function roundDistance({ center, axes, radius }: Pose, tri: Triangle): Separation {
  const r = axes[0] ?? [0, 0, 0]
  const a = sub(center, r),
    d = scale(r, 2),
    dd = dot(d, d)
  let low = 0,
    high = 1
  let square = Infinity,
    point = tri.points[0],
    difference = tri.normal
  function candidate(s: number, p: Vec) {
    const v = sub(add(a, d, s), p)
    const dist = dot(v, v)
    if (dist < square) {
      square = dist
      difference = v
      point = p
    }
  }
  for (let i = 0; i < 3; i++) {
    const p = tri.points[i],
      e = tri.edges[i],
      w = sub(a, p)
    const h = cross(tri.normal, e)
    const sign = Math.sign(dot(h, tri.edges[(i + 1) % 3]))
    const v = sign * dot(h, w),
      speed = sign * dot(h, d)
    if (speed > 0) low = Math.max(low, -v / speed)
    else if (speed < 0) high = Math.min(high, -v / speed)
    else if (v < 0) high = -1

    const ee = dot(e, e),
      de = dot(d, e),
      dw = dot(d, w),
      ew = dot(e, w)
    const det = dd * ee - de * de
    let s = det > 0 ? clamp((de * ew - ee * dw) / det) : 0
    const t = (ew + de * s) / ee
    if (dd && (t < 0 || t > 1)) s = clamp((de * clamp(t) - dw) / dd)
    candidate(s, add(p, e, clamp(t)))
  }
  if (low <= high) {
    const start = dot(sub(a, tri.points[0]), tri.normal),
      delta = dot(d, tri.normal)
    const s = delta ? Math.max(low, Math.min(high, -start / delta)) : (low + high) / 2
    candidate(s, add(add(a, d, s), tri.normal, -start - delta * s))
  }
  const distance = Math.sqrt(square)
  return { gap: distance - radius, normal: distance ? scale(difference, 1 / distance) : tri.normal, point }
}

export function separation(pose: Pose, tri: Triangle) {
  return pose.radius ? roundDistance(pose, tri) : boxDistance(pose, tri)
}

// A normal de apoio pode selecionar uma aresta inteira do colisor. Se o seu
// centro ficar fora da face, use um ponto real da parte que toca o triângulo.
export function contactPoint(pose: Pose, tri: Triangle, hit: Separation, tolerance: number) {
  let support = add(pose.center, hit.normal, -pose.radius)
  for (const axis of pose.axes) {
    const side = dot(axis, hit.normal)
    if (Math.abs(side) > 1e-12) support = add(support, axis, -Math.sign(side))
  }
  if (
    dot(hit.normal, tri.normal) > 1 - 1e-10 &&
    tri.edges.every((edge, i) => {
      const inward = cross(tri.normal, edge)
      return (
        dot(inward, sub(support, tri.points[i])) * Math.sign(dot(inward, tri.edges[(i + 1) % 3])) >=
        -tolerance * Math.hypot(...edge)
      )
    })
  )
    return
  if (hit.point) return hit.point
  let polygon = tri.points
  for (const axis of pose.axes) {
    const length = Math.hypot(...axis)
    for (const sign of [-1, 1]) {
      const normal = scale(axis, sign / length)
      const cut: Vec[] = []
      let a = polygon[polygon.length - 1]
      let da = dot(normal, sub(a, pose.center)) - length - tolerance
      for (const b of polygon) {
        const db = dot(normal, sub(b, pose.center)) - length - tolerance
        if (da > 0 !== db > 0) cut.push(add(a, sub(b, a), da / (da - db)))
        if (db <= 0) cut.push(b)
        a = b
        da = db
      }
      if (!cut.length) return support
      polygon = cut
    }
  }
  // Desfaça a folga do recorte nos eixos de apoio. Em uma quina quase
  // paralela ao solo, a folga lateral seria grande o bastante para
  // produzir um segundo impulso falso na costura de dois triângulos.
  const average = scale(
    polygon.reduce((a, b) => add(a, b)),
    1 / polygon.length,
  )
  for (const axis of pose.axes)
    if (Math.abs(dot(axis, hit.normal)) <= 1e-12)
      support = add(
        support,
        axis,
        Math.max(-1, Math.min(1, dot(axis, sub(average, pose.center)) / dot(axis, axis))),
      )
  return support
}
