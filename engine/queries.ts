// SPDX-License-Identifier: MIT
import type { Entity, Mode, Vec } from './model'
import { bodyKind, shapeCode, simulated } from './body-access'
import { colliderRotation } from './collider-pose'
import { rotate } from './angular-math'
import { sharedKernel } from './kernel'
import { QueryMode, queryBody, queryResult } from './query-core'
import type { QueryCore } from './query-core'
import type { CollisionFilters } from './collision-filters'
import type { QueryPose } from './query-transforms'
import { querySurface, solidSurface, type SurfaceHit, type SurfaceQuery } from './mesh-query'

interface QueryScene {
  filters: CollisionFilters
  mode: Mode
  core?: QueryCore
  poses?: Pick<WeakMap<Entity, QueryPose>, 'get'>
  queriesStartInColliders?: boolean
  queriesHitBackfaces?: boolean
  entities: Entity[]
  active: (e: Entity) => boolean
  tileBodies: (e: Entity) => Entity[]
  tileCache: Map<string, { key: string; bodies: Entity[] }>
}

// Bit de controle de native/queries.hpp. Sobreposições e mira não são raios.
const castMode = (scene: QueryScene, d: number, mode: QueryMode) =>
  d === 2 && scene.queriesStartInColliders === false ? mode | 0x100 : mode

// A mesma caixa por linha usada pelo passo de física, inclusive se um script
// mover o mapa entre duas consultas, antes de o próximo passo atualizar o cache.
function rows(scene: QueryScene, map: Entity, pose: QueryPose) {
  const key = pose.position.join(',') + '/' + pose.scale.join(',')
  let cached = scene.tileCache.get(map.id)
  if (cached?.key !== key) {
    cached = { key, bodies: scene.tileBodies(pose === map ? map : { ...map, ...pose }) }
    scene.tileCache.set(map.id, cached)
  }
  return cached.bodies
}

interface Search {
  surface: SurfaceQuery
  mask: number
  triggers: number
  begin: () => number
  cast: boolean
  all?: boolean
  first?: boolean
  minZ?: number
  maxZ?: number
  sortDepth?: boolean
  capacity?: number
  source?: Entity
  target?: string
  dimensions: number
}

// Consultas globais só usam os filtros explícitos. A varredura do próprio
// corpo também respeita os pares, máscaras e juntas do passo de física.
function canSweep(scene: QueryScene, source: Entity, body: Entity, owner: Entity) {
  const a = source.collider!,
    b = body.collider
  if (source === owner || scene.filters.pair(source.id, owner.id)) return false
  if (a.type === 'dynamic' && a.joint?.target === owner.id && !a.joint.connected) return false
  if (b?.type === 'dynamic' && b.joint?.target === source.id && !b.joint.connected) return false
  const la = a.layer & (b?.mask ?? 65535),
    lb = (b?.layer ?? 1) & a.mask
  for (let bits = la; bits; bits &= bits - 1)
    if (scene.filters.layerMask(3, 31 - Math.clz32(bits & -bits)) & lb) return true
  return false
}

// Uma única travessia para raios, volumes, varreduras e mapas sólidos.
function search(scene: QueryScene, options: Search): string {
  const {
    mask,
    triggers,
    begin,
    cast,
    all,
    first,
    sortDepth,
    source,
    target,
    capacity = Infinity,
    minZ = -Infinity,
    maxZ = Infinity,
  } = options
  if (!(mask & 65535) || !(minZ <= maxZ) || !begin()) return ''
  const core = scene.core ?? sharedKernel.queries
  const encode = (e: Entity) => e.id + '@' + bodyKind(e, scene.mode, scene.poses?.get(e))
  const results: { key: number; value: string }[] = []
  let nearest: Entity | undefined
  let meshHit: SurfaceHit | undefined
  let nearestDepth = Infinity
  function hit(owner: Entity, sample: SurfaceHit = meshHit ?? queryResult(core)) {
    const { distance, point, normal, triangleIndex, barycentric } = sample
    const fields = [encode(owner), distance, point.join(','), normal.join(',')]
    if (triangleIndex !== undefined && barycentric) fields.push(triangleIndex, barycentric.join(','))
    return { key: distance, value: fields.join('|') }
  }
  function test(body: Entity, owner: Entity, pose: QueryPose = body) {
    const c = body.collider
    const surface = options.dimensions === 3 && scene.mode === '3D' && solidSurface(body, pose)
    if ((!c && !surface) || !((c?.layer ?? 1) & mask) || (!triggers && c?.sensor)) return false
    if (source && !canSweep(scene, source, body, owner)) return false
    // O núcleo guarda o melhor acerto das primitivas. Só precisamos ler a
    // distância ao cruzar as duas famílias de alvos, preservando os empates.
    if (surface) {
      const sample = querySurface(body, pose, options.surface, scene.queriesHitBackfaces)
      if (!sample) return false
      if (!cast) return true
      if (!nearest || sample.distance < (meshHit ?? queryResult(core)).distance) {
        meshHit = sample
        nearest = owner
      }
      return false
    }
    if (c?.triangleMesh) return false
    if (!queryBody(core, body, options.dimensions, pose)) return false
    if (!cast) return true
    if (meshHit && queryResult(core).distance >= meshHit.distance) return false
    meshHit = undefined
    nearest = owner
    return false
  }
  for (const e of scene.entities) {
    if (
      (target && e.id !== target) ||
      (!e.collider && !e.tiles?.solid && !(options.dimensions === 3 && e.terrain?.solid)) ||
      !simulated(e, scene.mode) ||
      !scene.active(e)
    )
      continue
    const pose = scene.poses?.get(e) ?? e
    const depth = pose.position[2]
    if (depth < minZ || depth > maxZ || (first && sortDepth && depth >= nearestDepth)) continue
    if (test(e, e, pose) || (e.tiles?.solid && rows(scene, e, pose).some((row) => test(row, e)))) {
      if (first && !sortDepth) return encode(e)
      if (first) {
        nearest = e
        nearestDepth = depth
      } else {
        results.push({ key: depth, value: encode(e) })
        if (!sortDepth && results.length === capacity) break
      }
    }
    // Todas as linhas do mapa disputam o menor tempo de um mesmo dono.
    if (all && nearest) {
      // Em buffers pequenos conservamos só os N primeiros por distância.
      // Um empate preserva a ordem da cena, inclusive com mapas de várias linhas.
      if (capacity <= 32) {
        const sample = meshHit ?? queryResult(core)
        let index = results.length
        while (index && results[index - 1].key > sample.distance) --index
        if (index < capacity) {
          results.splice(index, 0, hit(nearest, sample))
          if (results.length > capacity) results.pop()
        }
      } else results.push(hit(nearest))
      nearest = undefined
      meshHit = undefined
      begin()
    }
  }
  if (first) return nearest ? encode(nearest) : ''
  if (cast && !all) return nearest ? hit(nearest).value : ''
  if ((all && capacity > 32) || sortDepth) results.sort((a, b) => a.key - b.key)
  if (results.length > capacity) results.length = capacity
  return results.map((r) => r.value).join(all ? ';' : ',')
}

function boxQuery(kind: string, text: string, origin: Vec, scene: QueryScene, capacity: number) {
  const dimensions = kind.endsWith('2') ? 2 : 3
  const all =
    kind === 'boxCastAll2' || kind === 'boxCastAll3' || kind === 'boxContactAll2' || kind === 'boxContactAll3'
  const cast =
    all || kind === 'boxCast2' || kind === 'boxCast3' || kind === 'boxContact2' || kind === 'boxContact3'
  const initial = kind.startsWith('boxContact')
    ? dimensions === 2
      ? 2
      : all
        ? 4
        : 3
    : kind === 'boxCastAll3'
      ? 1
      : 0
  const first = kind === 'boxFirst2' || kind === 'boxCheck3'
  if (!cast && !first && kind !== 'box2' && kind !== 'box3') return ''
  const [mask, triggers, hx, hy, hz, qx, qy, qz, qw, minZ, maxZ, limit = 0, dx = 0, dy = 0, dz = 0] = text
    .split(',')
    .map(Number)
  const core = scene.core ?? sharedKernel.queries
  const begin = () =>
    core.query_begin(
      dimensions,
      cast ? castMode(scene, dimensions, QueryMode.Ray) : QueryMode.Area,
      limit,
      ...origin,
      dx,
      dy,
      dz,
    ) && core.query_box(hx, hy, hz, qx, qy, qz, qw, initial)
  return search(scene, {
    surface: {
      origin,
      direction: cast ? [dx, dy, dz] : undefined,
      limit,
      half: [hx, hy, hz],
      rotation: [qx, qy, qz, qw],
      initial: initial === 1 || initial === 4,
    },
    dimensions,
    mask,
    triggers,
    begin,
    cast,
    all,
    first,
    minZ,
    maxZ,
    sortDepth: !cast && dimensions === 2,
    capacity,
  })
}

function bodySweep(scene: QueryScene, text: string, direction: Vec, all: boolean) {
  const [id, sensors, range, converted] = text.split(',')
  const source = scene.entities.find((e) => e.id === id)
  if (!source?.collider || scene.mode !== '3D' || !scene.active(source) || solidSurface(source)) return ''
  const c = source.collider
  const pose = scene.poses?.get(source) ?? source
  const rotation = colliderRotation(pose, 3)
  const offset = rotate(rotation, c.offset)
  const center = pose.position.map((n, i) => n + offset[i]) as Vec
  const half = c.size.map((v, i) => Math.max(0.001, Math.abs(v * pose.scale[i]) * 0.5)) as Vec
  const core = scene.core ?? sharedKernel.queries
  const box = c.shape === 'box'
  const axis = shapeCode(c) - 2
  const radius = axis < 0 ? Math.min(...half) : Math.min(half[(axis + 1) % 3], half[(axis + 2) % 3])
  let segment: Vec = [0, 0, 0]
  if (axis >= 0) {
    const extent = Math.max(0, half[axis] - radius)
    segment[axis] = extent * 2
    segment = rotate(rotation, segment)
    for (let i = 0; i < 3; i++) center[i] -= segment[i] * 0.5
  }
  const begin = () =>
    core.query_begin(
      3,
      box ? QueryMode.Ray : QueryMode.CapsuleSweep,
      Number(range),
      ...center,
      ...direction,
    ) &&
    (box
      ? core.query_box(...half, ...rotation, converted === '1' ? 3 : 0)
      : core.query_capsule(...segment, radius, 0))
  return search(scene, {
    surface: {
      origin: center,
      direction,
      limit: Number(range),
      ...(box ? { half, rotation } : { segment, radius }),
    },
    dimensions: 3,
    mask: c.mask,
    triggers: Number(sensors),
    begin,
    cast: true,
    all,
    source,
  })
}

export function managedQuery(kind: string, text: string, origin: Vec, scene: QueryScene): string {
  if (kind === 'tag' || kind === 'tags') {
    const ids: string[] = []
    for (const e of scene.entities)
      if (e.tag === text && scene.active(e)) {
        if (kind === 'tag') return e.id
        ids.push(e.id)
      }
    return ids.join(',')
  }
  const split = kind.indexOf(':')
  let capacity = Infinity
  if (split >= 0) {
    capacity = Number(kind.slice(split + 1))
    if (!Number.isSafeInteger(capacity) || capacity <= 0) return ''
    kind = kind.slice(0, split)
  }
  if (kind.startsWith('box')) return boxQuery(kind, text, origin, scene, capacity)
  if (kind === 'bodySweep3' || kind === 'bodySweepAll3')
    return bodySweep(scene, text, origin, kind === 'bodySweepAll3')
  const dimensions = kind.endsWith('2') ? 2 : 3
  const core = scene.core ?? sharedKernel.queries
  if (kind === 'colliderRay3') {
    const [target, limit, dx, dy, dz] = text.split(',')
    const begin = () =>
      core.query_begin(3, QueryMode.Ray, Number(limit), ...origin, Number(dx), Number(dy), Number(dz))
    const surface: SurfaceQuery = {
      origin,
      limit: Number(limit),
      direction: [Number(dx), Number(dy), Number(dz)],
    }
    return search(scene, { surface, dimensions, mask: 65535, triggers: 1, begin, cast: true, target })
  }
  const [mask, triggers, limit, dx = 0, dy = 0, dz = 0, radius, ex, ey, ez, minZ, maxZ] = text
    .split(',')
    .map(Number)
  if (kind === 'unityRay3' || kind === 'unityRayAll3') {
    const begin = () => core.query_begin(3, QueryMode.Ray | 0x200, limit, ...origin, dx, dy, dz)
    return search(scene, {
      surface: { origin, limit, direction: [dx, dy, dz], openRay: true },
      mask,
      triggers,
      begin,
      cast: true,
      all: kind === 'unityRayAll3',
      capacity,
      dimensions,
    })
  }
  const full = kind === 'capsuleCastAll3' || kind === 'capsuleCastAll2' || kind === 'capsuleContactAll2'
  if (full || kind === 'capsuleCast3' || kind === 'capsuleCast2' || kind === 'capsuleContact2') {
    const initial = kind.startsWith('capsuleContact') ? 2 : kind === 'capsuleCastAll3' ? 1 : 0
    const begin = () =>
      core.query_begin(
        dimensions,
        castMode(scene, dimensions, QueryMode.CapsuleSweep),
        limit,
        ...origin,
        dx,
        dy,
        dz,
      ) && core.query_capsule(ex - origin[0], ey - origin[1], ez - origin[2], radius, initial)
    const surface: SurfaceQuery = {
      origin,
      limit,
      direction: [dx, dy, dz],
      radius,
      segment: [ex - origin[0], ey - origin[1], ez - origin[2]],
      initial: initial === 1,
    }
    return search(scene, {
      surface,
      dimensions,
      mask,
      triggers,
      begin,
      cast: true,
      all: full,
      minZ,
      maxZ,
      capacity,
    })
  }
  const contact = kind === 'contact2' || kind === 'contactAll2'
  const all = kind === 'castAll2' || kind === 'castAll3' || kind === 'contactAll2'
  const sweep = contact || all || kind === 'sweep2' || kind === 'sweep3'
  const first = kind === 'firstCapsule2' || kind === 'firstCapsule3'
  const sortDepth = kind === 'areaFiltered2' || kind === 'capsuleFiltered2'
  const capsule = first || kind === 'capsule2' || kind === 'capsule3' || kind === 'capsuleFiltered2'
  const cast = sweep || kind === 'ray2' || kind === 'ray3'
  if (!cast && !capsule && !sortDepth && kind !== 'area2' && kind !== 'area3') return ''
  let mode = cast ? QueryMode.Ray : QueryMode.Area
  let data: Vec = [dx, dy, dz]
  if (capsule) {
    mode = QueryMode.CapsuleArea
    data = [dx - origin[0], dy - origin[1], dz - origin[2]]
  } else if (sweep) {
    if (!(radius >= 0 && Number.isFinite(radius)) || (contact && radius === 0)) return ''
    if (radius > 0) {
      mode = contact ? QueryMode.ContactSweep : QueryMode.Sweep
      // O comprimento do vetor centro → frente da sonda transporta seu raio.
      const length = Math.hypot(dx, dy, dimensions === 2 ? 0 : dz)
      if (!length || !Number.isFinite(length)) return ''
      data = [(dx / length) * radius, (dy / length) * radius, (dz / length) * radius]
    }
  }
  const begin = () =>
    core.query_begin(dimensions, cast ? castMode(scene, dimensions, mode) : mode, limit, ...origin, ...data)
  const surface: SurfaceQuery = cast
    ? { origin, limit, direction: [dx, dy, dz], radius: sweep ? radius : undefined }
    : { origin, radius: limit, segment: capsule ? data : undefined }
  return search(scene, { surface, dimensions, mask, triggers, begin, cast, all, first, sortDepth, capacity })
}
