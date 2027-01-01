// SPDX-License-Identifier: MIT
import { compose, rotate, turn, type Orientation } from './angular-math'
import { colliderSupport } from './collider-pose'
import type { Entity, Vec } from './model'
import { advance, euler, terrainMotion } from './terrain-arc'
import {
  add,
  contactPoint,
  cross,
  dot,
  scale,
  separation,
  sub,
  type Pose,
  type Triangle,
} from './terrain-triangle'

export type Start = { position: Vec; rotation: Vec }
export type MeshHit = Start & {
  time: number
  normal: Vec
  gap: number
  point?: Vec
  support: Vec
  triangle: Triangle
}

const tolerance = 2e-7
const identity: Orientation = [0, 0, 0, 1]

export function meshPath(e: Entity, from: Start, seconds: number, released: boolean) {
  const orbit = e.collider!.continuous
    ? terrainMotion(e, from.position, from.rotation, seconds, released)
    : undefined
  const { axes, radius, half, offset } = colliderSupport(e, 3)
  // Sem CCD angular, uma rotação nova só participa na pose final. A
  // translação sem giro usa a varredura linear, como nas malhas de terreno.
  const discrete = !orbit && from.rotation.some((angle, i) => angle !== e.rotation[i])
  const start = discrete ? e.position : from.position
  const center = add(start, offset)
  const travel = orbit?.travel ?? sub(e.position, start)
  const min = orbit?.min ?? center.map((v, i) => v + Math.min(0, travel[i]) - half[i] - tolerance)
  const max = orbit?.max ?? center.map((v, i) => v + Math.max(0, travel[i]) + half[i] + tolerance)
  return { orbit, start, travel, min, max, axes, radius, center, rotation: e.rotation, discrete, released }
}
type Path = ReturnType<typeof meshPath>

// Uma face é acessível dos dois lados. O plano de uma malha fechada
// não preenche o seu interior e não deve expulsar objetos de dentro dela.
function measure(pose: Pose, tri: Triangle, travel: Vec) {
  const hit = separation(pose, tri)
  if (pose.radius && hit.gap + pose.radius < 1e-10) {
    // O eixo de uma cápsula já atravessa a face. A distância mínima nula
    // não fornece direção; separe na direção do centro ou contra o movimento.
    const signed = dot(tri.normal, sub(pose.center, tri.points[0]))
    const side = Math.sign(signed) || -Math.sign(dot(tri.normal, travel)) || 1
    hit.normal = scale(tri.normal, side)
    hit.gap =
      Math.abs(signed) - pose.radius - (pose.axes.length ? Math.abs(dot(tri.normal, pose.axes[0])) : 0)
  }
  return hit
}

function supportPoint(pose: Pose, normal: Vec) {
  let p = add(pose.center, normal, -pose.radius)
  for (const axis of pose.axes) {
    const projection = dot(axis, normal)
    if (Math.abs(projection) > 1e-12) p = add(p, axis, -Math.sign(projection))
  }
  return p
}

// Uma esfera tangente ao plano pode entrar na folga da aresta da face
// vizinha antes de alcançar a costura. A distância à aresta então decresce,
// mas nenhum ponto atravessa o plano. Evite um impulso lateral artificial.
function staysOutside(path: Path, tri: Triangle) {
  const m = path.orbit
  for (const n of [tri.normal, scale(tri.normal, -1)]) {
    const low = m
      ? m.low(n) + tolerance
      : -path.axes.reduce((sum, axis) => sum + Math.abs(dot(n, axis)), path.radius)
    const initial = dot(n, sub(m?.start ?? path.center, tri.points[0])) + low
    if (initial >= -tolerance && dot(n, path.travel) >= -tolerance) return true
  }
  return false
}

// Reduza o intervalo às poses em que a órbita pode atingir o plano da
// face. Vale também para voltas inteiras e para um pivô fora da forma.
function earliest(path: Path, tri: Triangle, end: number) {
  const m = path.orbit
  if (!m) return path.discrete ? 1 : 0
  let time = 0
  for (const n of [tri.normal, scale(tri.normal, -1)]) {
    const distance = dot(n, sub(m.start, tri.points[0])) + m.low(n)
    if (distance <= 0) continue
    const speed = dot(n, m.travel)
    if (distance + speed * end > 0) return Infinity
    time = Math.max(time, -distance / speed)
  }
  for (let i = 0; i < 3; ++i) {
    const v = m.travel[i]
    const [a, b, c] = tri.points
    if (v > 0) time = Math.max(time, 1 + (Math.min(a[i], b[i], c[i]) - m.max[i]) / v)
    if (v < 0) time = Math.max(time, 1 + (Math.max(a[i], b[i], c[i]) - m.min[i]) / v)
  }
  return time
}

// O afastamento no eixo separador limita o avanço sem amostras fixas.
// Para translação pura a projeção é linear. Para uma rotação, use a mesma
// cota de aceleração por canto que protege a varredura contra o terreno.
export function sweepTriangle(
  path: Path,
  tri: Triangle,
  end: number,
  sensor: boolean,
  terrain = false,
): MeshHit | undefined {
  const m = path.orbit
  let t = earliest(path, tri, end)
  for (let iteration = 0; iteration < 256 && t <= end; ++iteration) {
    const q = m ? turn(identity, m.spin, t) : identity
    const origin = m ? add(m.start, m.travel, t) : add(path.start, path.travel, t)
    const pose: Pose = m
      ? { center: add(origin, rotate(q, m.lever)), axes: m.axes.map((a) => rotate(q, a)), radius: m.radius }
      : { center: add(path.center, path.travel, t), axes: path.axes, radius: path.radius }
    const hit = measure(pose, tri, path.travel)
    const n = hit.normal
    const v = dot(path.travel, n)
    let dt: number
    if (hit.gap > tolerance) {
      const clearance = hit.gap - tolerance * 0.25
      dt = m ? advance(m, q, n, clearance) : v < 0 ? -clearance / v : Infinity
    } else if (terrain && (n[1] <= 1e-8 || dot(n, tri.normal) <= 0 || (t > 0 && hit.gap < -tolerance))) {
      // O verso do relevo é aberto. Uma volta pode encontrar a face
      // superior mais tarde, mesmo começando por baixo dela.
      if (!m) return
      dt = Math.max(4 * tolerance, -hit.gap) / (Math.hypot(...m.travel) + m.speed)
    } else {
      if (!sensor && !path.discrete && (t > 0 || path.released) && staysOutside(path, tri)) return
      const facing = dot(n, tri.normal) >= 0 ? tri : { ...tri, normal: scale(tri.normal, -1) }
      const point = contactPoint(pose, facing, hit, 4 * tolerance)
      const support = supportPoint(pose, n)
      let closing = v
      if (m) {
        const derivative = cross(n, m.spin)
        closing += dot(derivative, sub(point ?? support, origin))
        // Em contato de face também há cantos que se aproximam antes
        // do centro. Escolha a derivada do canto que fecha a menor folga.
        if (!point)
          for (const a of pose.axes) if (Math.abs(dot(a, n)) <= 1e-12) closing -= Math.abs(dot(derivative, a))
      }
      if (
        (sensor && (!terrain || closing <= tolerance)) ||
        path.discrete ||
        hit.gap < -tolerance ||
        closing < -tolerance * (path.released ? 8 : 1) ||
        (!path.released && t === 0 && closing <= tolerance)
      ) {
        return {
          time: t,
          gap: hit.gap,
          normal: n,
          support,
          point,
          triangle: tri,
          position: m ? sub(origin, rotate(q, m.pivot)) : origin,
          rotation: m ? euler(compose(q, m.before), m.rotation) : path.rotation,
        }
      }
      // Um apoio inicial que já recebeu impulso pode ser seguido de novo
      // impacto na mesma face durante o restante de uma volta.
      if (!m) return
      dt = advance(m, q, n, Math.max(0, hit.gap) + tolerance / 2)
    }
    if (!(dt > 0) || t + dt === t) return
    t += dt
  }
}
