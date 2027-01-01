// SPDX-License-Identifier: MIT
import { effectiveMass } from './body-access'
import type { CollisionFilters } from './collision-filters'
import { combineSurface, type ContactFrame } from './contact-frame'
import type { Kernel } from './kernel'
import { meshGeometry, type MeshGeometry } from './mesh-geometry'
import { meshPath, sweepTriangle, type MeshHit, type Start } from './mesh-sweep'
import type { Entity, Vec } from './model'
import type { PhysicsSettings } from './physics-settings'
import { releaseSupport } from './terrain-arc'
import type { TerrainContacts } from './terrain-contact'
import { add, dot, scale, sub, type Triangle } from './terrain-triangle'

export { solidMesh } from './mesh-geometry'

type Surface = { owner: Entity; tree: MeshGeometry }
type Impact = MeshHit & { owner: Entity }
type Capture = Start & { body: Entity; index: number }
const timeTolerance = 1e-8

function allowed(filters: CollisionFilters, e: Entity, mesh: Entity) {
  const a = e.collider!,
    b = mesh.collider!
  if (!a.sensor && !b.sensor && a.type !== 'dynamic') return false
  if (a.joint?.target === mesh.id && !a.joint.connected) return false
  const mask = a.mask & b.layer
  if (!mask || filters.pair(e.id, mesh.id)) return false
  for (let bits = a.layer & b.mask; bits; bits &= bits - 1)
    if (mask & filters.layerMask(3, 31 - Math.clz32(bits & -bits))) return true
  return false
}

function pairKey(body: Entity, mesh: Entity) {
  const a = body.id.split('@', 1)[0],
    b = mesh.id
  return a < b ? a + ':' + b : b + ':' + a
}

// Em duas bordas distintas, o ponto de aplicação do impulso resultante
// pode ficar entre os apoios. Ambas já passaram pelo teste de contato.
function bridge(a: Impact, b: Impact, velocity: Vec) {
  if (!a.point || !b.point || Math.abs(a.gap - b.gap) > 2e-7) return
  const span = sub(b.point, a.point)
  const length2 = dot(span, span)
  if (length2 < 1e-12) return
  if (dot(a.normal, b.normal) > 1 - 1e-10) {
    // A face plana de uma caixa pode apoiar sobre os dois lados do vão.
    const t = Math.max(0, Math.min(1, dot(span, sub(a.support, a.point)) / length2))
    const point = add(a.point, span, t)
    return { ...a, point: Math.hypot(...sub(point, a.support)) < 2e-7 ? undefined : point }
  }
  // Uma esfera apoiada simetricamente nas duas bordas recebe dois
  // impulsos iguais. Evite alternar a borda escolhida a cada passo.
  const sum = add(a.normal, b.normal)
  const cosine = Math.hypot(...sum) / 2
  if (cosine < 1e-6 || Math.abs(dot(span, velocity)) > 1e-7 * Math.sqrt(length2)) return
  const normal = scale(sum, 0.5 / cosine)
  if (Math.abs(dot(normal, a.triangle.normal)) < 1 - 1e-10) return
  return { ...a, point: add(a.point, span, 0.5), normal, gap: Math.min(a.gap, b.gap) / cosine }
}

// Em uma costura plana, duas faces podem tocar a mesma forma. A face que
// contém o apoio central representa o conjunto, sem torque na diagonal.
// Em uma quina real, mantenha as duas normais para conter os dois movimentos.
function include(contacts: Impact[], candidate: Impact, velocity: Vec) {
  const face = candidate.triangle
  for (let i = 0; i < contacts.length; i++) {
    const other = contacts[i]
    if (other.owner !== candidate.owner) continue
    const coplanar =
      Math.abs(dot(other.triangle.normal, face.normal)) >= 1 - 1e-10 &&
      Math.abs(dot(face.normal, sub(face.points[0], other.triangle.points[0]))) <= 1e-7
    if (coplanar) {
      const combined = bridge(other, candidate, velocity)
      if (combined) {
        contacts[i] = combined
        return
      }
    }
    if (dot(other.normal, candidate.normal) < 1 - 1e-6 && (!coplanar || (other.point && candidate.point)))
      continue
    if (
      (other.point && !candidate.point) ||
      (!!other.point === !!candidate.point && candidate.gap < other.gap)
    )
      contacts[i] = candidate
    return
  }
  contacts.push(candidate)
}

function respond(
  e: Entity,
  index: number,
  hit: Impact,
  delta: Vec,
  kernel: Kernel,
  ground: Set<string>,
  record?: ContactFrame['record'],
) {
  const c = e.collider!,
    floor = hit.owner.collider
  const n = hit.normal
  const free = n.map((v, i) => ((c.locks ?? 0) & (1 << i) ? 0 : v)) as Vec
  const depth = -hit.gap - dot(n, delta)
  if (depth > 0) {
    // Como nas primitivas do núcleo, projete a separação nos eixos livres.
    // Dividir pela projeção ao quadrado amplificaria inclinações muito pequenas.
    const move = scale(free, depth)
    for (let i = 0; i < 3; i++) {
      e.position[i] += move[i]
      delta[i] += move[i]
    }
  }
  if (n[1] > 0.65) ground.add(e.id)
  const before = record ? [...c.velocity] : undefined
  kernel.surfaceImpact(
    e,
    index,
    n[0],
    n[2],
    combineSurface(c, floor, 'bounce'),
    combineSurface(c, floor, 'friction'),
    hit.point,
    n[1],
    combineSurface(c, floor, 'staticFriction'),
  )
  if (record && before) {
    const data = new Float32Array(16)
    data.set(hit.point ?? add(hit.support, delta))
    data.set(n, 3)
    data.set(before, 6)
    const mass = effectiveMass(e, '3D')
    for (let i = 0; i < 3; i++) {
      data[9 + i] = mass * (c.velocity[i] - before[i])
      data[13] += n[i] * data[9 + i]
    }
    data[12] = Math.min(0, hit.gap)
    record(e.id, hit.owner.id, data, 0)
  }
}

export class MeshContacts {
  private readonly surfaces: Surface[] = []
  private readonly starts: Capture[] = []
  hasSensor = false

  begin() {
    this.surfaces.length = 0
    this.starts.length = 0
    this.hasSensor = false
  }

  add(owner: Entity) {
    const tree = meshGeometry(owner)
    if (!tree) return
    this.surfaces.push({ owner, tree })
    this.hasSensor ||= !!owner.collider?.sensor
  }

  capture(bodies: Entity[], settings?: PhysicsSettings) {
    if (!this.surfaces.length) return
    for (let index = 0; index < bodies.length; index++) {
      const body = bodies[index]
      const c = body.collider
      if (
        !body.active ||
        !c ||
        (c.type !== 'dynamic' && !c.sensor && !this.hasSensor) ||
        (settings && !settings.detects(body))
      )
        continue
      this.starts.push({ body, index, position: [...body.position], rotation: [...body.rotation] })
    }
  }

  resolve(
    kernel: Kernel,
    ground: Set<string>,
    pairs: Set<string>,
    record?: ContactFrame['record'],
    terrains?: TerrainContacts,
  ) {
    for (const start of this.starts) {
      const e = start.body
      let from: Start = start
      let mixed = false
      for (let pass = 0; pass < 2; pass++) {
        const path = meshPath(e, from, kernel.stepSeconds, !!pass)
        const sensors = new Map<Entity, number>()
        const contacts: Impact[] = []
        let time = 1
        // No apoio em t=0 a direção do avanço pode mudar. O comprimento
        // percorrido pelo centro e o arco extremo também cobrem uma parede
        // alcançável no rebote, fora da caixa do percurso livre.
        const reach =
          !pass && terrains?.hasCapture(e) ? Math.hypot(...path.travel) + (path.orbit?.speed ?? 0) : undefined
        function check(owner: Entity, triangle: Triangle, terrainPath?: typeof path) {
          const sensor = !!(e.collider!.sensor || owner.collider?.sensor)
          const hit = sweepTriangle(
            terrainPath ?? path,
            triangle,
            Math.min(1, time + timeTolerance),
            sensor,
            !!terrainPath,
          )
          if (!hit) return
          if (sensor) {
            sensors.set(owner, Math.min(sensors.get(owner) ?? 1, hit.time))
            return hit.time === 0
          }
          if (hit.time < time - timeTolerance) contacts.length = 0
          time = Math.min(time, hit.time)
          include(contacts, { ...hit, owner }, e.collider!.velocity)
        }
        for (const { owner, tree } of this.surfaces) {
          if (!owner.active || !allowed(kernel.filters, e, owner)) continue
          if (
            !mixed &&
            reach !== undefined &&
            tree.min.every((v, i) => v <= path.max[i] + reach && tree.max[i] >= path.min[i] - reach)
          )
            mixed = true
          tree.visit(path.min, path.max, (triangle) => check(owner, triangle))
        }
        // Detecte nas duas superfícies antes de emitir gatilhos ou aplicar
        // impulsos. Uma malha alheia à trajetória não muda o apoio no relevo.
        if (mixed && terrains) {
          if (!pass) terrains.takeForSweep(e)
          // Sem CCD angular o relevo ainda varre a translação com a pose final.
          const sweep = path.discrete
            ? meshPath(e, { position: from.position, rotation: e.rotation }, kernel.stepSeconds, !!pass)
            : path
          terrains.visit(kernel.filters, e, sweep, (owner, triangle) => check(owner, triangle, sweep))
        }
        for (const [owner, touch] of sensors) if (touch <= time + timeTolerance) pairs.add(pairKey(e, owner))
        if (!contacts.length) break
        const first = contacts[0]
        for (let i = 0; i < 3; i++) {
          e.position[i] = first.position[i]
          e.rotation[i] = first.rotation[i]
        }
        const delta: Vec = [0, 0, 0]
        for (const hit of contacts) {
          pairs.add(pairKey(e, hit.owner))
          respond(e, start.index, hit, delta, kernel, ground, record)
        }
        // Assim como no terreno, um impacto novo encerra o arco. Só o apoio
        // inicial é liberado para permitir deslizamento e um segundo toque.
        if (time !== 0 || pass) break
        from = { position: [...e.position], rotation: [...e.rotation] }
        releaseSupport(e, kernel.stepSeconds)
      }
    }
    terrains?.resolve(kernel, ground, pairs, record)
  }
}
