// SPDX-License-Identifier: MIT
import type { Entity, Mode, Vec } from './model'
import { compose, inverse, orientation, rotate } from './angular-math'
import { shiftedAxes } from './inertia'
import type { PrincipalAxes } from './inertia'
import type { QueryPose } from './query-transforms'
import { solidTerrain } from './terrain-surface'

// A posição é o valor no contrato com os núcleos. A precedência depende da dimensão.
export const materialCombinations = ['default', 'average', 'minimum', 'multiply', 'maximum', 'mean'] as const
export const defaultMaxLinearVelocity = 1e16

const types = ['dynamic', 'kinematic', 'static'] as const
const axes = ['x', 'y', 'z'] as const
const interpolations = ['none', 'interpolate', 'extrapolate'] as const

// Convenção de native/physics.cpp e native/queries.hpp. A vista 2D usa Y
// para uma cápsula Z vinda de uma cena 3D.
export function shapeCode(c: NonNullable<Entity['collider']>, dimensions = 3) {
  if (c.shape !== 'capsule') return c.shape === 'sphere' ? 1 : 0
  return c.capsuleAxis === 'x' ? 2 : c.capsuleAxis === 'z' && dimensions === 3 ? 4 : 3
}

// Aceita dimensões completas (limites e gizmos) ou semieixos (tabela nativa).
export function fitCapsule(size: number[] | Float32Array, i: number, d: number, axis: number) {
  const r = d === 2 ? size[i + 1 - axis] : Math.min(size[i + ((axis + 1) % 3)], size[i + ((axis + 2) % 3)])
  for (let k = 0; k < d; ++k) size[i + k] = k === axis ? Math.max(r, size[i + k]) : r
}

export function bodyKind(e: Entity, mode: Mode, pose: QueryPose = e) {
  if (mode === '3D' && solidTerrain(e, pose)) return 'terrain'
  if (mode === '3D' && !e.parent && e.collider?.type === 'static' && e.collider.triangleMesh) return 'mesh'
  if (!e.collider) return mode === '2D' ? 'tiles2d' : 'tiles'
  if (e.collider.shape === 'capsule') return mode === '2D' ? 'capsule2d' : 'capsule'
  const ball = e.collider.shape === 'sphere'
  return mode === '2D' ? (ball ? 'circle' : 'box2d') : ball ? 'sphere' : 'box'
}

function dimensions(e: Entity, mode: Mode) {
  const c = e.collider!,
    d = mode === '2D' ? 2 : 3
  const size = c.size.map((s, i) => Math.max(0.002, Math.abs(s * e.scale[i]))) as Vec
  if (c.shape === 'sphere') size.fill(Math.min(...size.slice(0, d)))
  if (c.shape === 'capsule') fitCapsule(size, 0, d, shapeCode(c, d) - 2)
  if (d === 2) size[2] = 0
  return size
}

// A suspensão é uma propriedade da física 2D. Scripts e renderização continuam ativos.
export function simulated(e: Entity, mode: Mode) {
  return mode !== '2D' || e.collider?.simulated !== false
}

function automaticMass(e: Entity, size: Vec) {
  const c = e.collider!
  const density = c.density ?? 1
  if (c.sensor || !density) return 1
  if (c.shape === 'sphere') return density * Math.PI * (size[0] / 2) ** 2
  if (c.shape === 'capsule') {
    const axis = shapeCode(c, 2) - 2
    const diameter = size[1 - axis]
    return density * (diameter * (size[axis] - diameter) + Math.PI * (diameter / 2) ** 2)
  }
  return density * size[0] * size[1]
}

// A massa serializada continua disponível no editor. O cálculo em tempo de
// execução acompanha mudanças de escala, forma e densidade no mesmo passo.
export function effectiveMass(e: Entity, mode: Mode) {
  const c = e.collider!
  if (mode !== '2D' || !c.useAutoMass || c.type !== 'dynamic') return c.mass
  return Math.max(0.0001, Math.min(1e6, automaticMass(e, dimensions(e, mode))))
}

function massless(e: Entity, mode: Mode) {
  const c = e.collider!
  return c.sensor || (mode === '2D' && c.useAutoMass && c.density === 0)
}

// Momentos nos eixos principais através do centro de massa. A cápsula é
// decomposta no trecho central e nas duas metades das pontas, com densidade uniforme.
function automaticInertia(e: Entity, mode: Mode): Vec {
  const c = e.collider!
  if (massless(e, mode)) return mode === '2D' ? [0, 0, 1] : [1, 1, 1]
  const size = dimensions(e, mode)
  // A inércia usa a distribuição real, antes dos limites da propriedade mass.
  const m = mode === '2D' && c.useAutoMass ? automaticMass(e, size) : c.mass
  const [x, y, z] = size
  if (c.shape === 'sphere') {
    const i = (m * x * x) / 10
    return mode === '2D' ? [0, 0, (m * x * x) / 8] : [i, i, i]
  }
  if (c.shape === 'capsule') {
    const axis = shapeCode(c, mode === '2D' ? 2 : 3) - 2
    const r = size[axis === 0 ? 1 : 0] * 0.5
    const h = Math.max(0, size[axis] - 2 * r)
    if (mode === '2D') {
      const core = (m * (2 * h)) / (2 * h + Math.PI * r)
      const ends = m - core
      // A inércia de CapsuleCollider2D medida nos dois eixos usa o raio
      // no termo central e distribui a massa das pontas em ±h/2.
      const i = (core * (r * r + h * h)) / 12 + ends * ((r * r) / 2 + (h * h) / 4)
      return [0, 0, i]
    }
    const core = (m * h) / (h + (4 * r) / 3),
      ends = m - core
    const i = (core * (3 * r * r + h * h)) / 12 + ends * ((2 * r * r) / 5 + (h * h) / 4 + (3 * h * r) / 8)
    const tensor: Vec = [i, i, i]
    tensor[axis] = (0.5 * core + 0.4 * ends) * r * r
    return tensor
  }
  const iz = (m * (x * x + y * y)) / 12
  return mode === '2D' ? [0, 0, iz] : [(m * (y * y + z * z)) / 12, (m * (x * x + z * z)) / 12, iz]
}

function maskPrincipal(e: Entity, mode: Mode, v: Vec): Vec {
  const mask = (e.collider?.rotationLocks ?? 0) | (mode === '2D' ? 3 : 0)
  return [mask & 1 ? 0 : v[0], mask & 2 ? 0 : v[1], mask & 4 ? 0 : v[2]]
}

// A velocidade é mundial, mas as travas X/Y/Z acompanham a base do tensor.
// Inércia e travas são diagonais nessa base, inclusive com um pivô deslocado.
export function maskAngular(e: Entity, mode: Mode, v: Vec): Vec {
  const locks = e.collider?.rotationLocks ?? 0
  if (mode === '2D' || locks === 7) return maskPrincipal(e, mode, v)
  if (!locks) return v
  const local = e.collider!.centerOfMass
    ? massProperties(e, mode).rotation
    : e.collider!.inertiaTensorRotation
  if (!local && !e.rotation.some(Boolean)) return maskPrincipal(e, mode, v)
  const body = orientation(e.rotation)
  const q = local ? compose(body, orientation(local)) : body
  const result = rotate(q, maskPrincipal(e, mode, rotate(inverse(q), v)))
  // Uma rotação exata de 90° pode deixar um resíduo nos eixos bloqueados.
  const epsilon = 8 * Number.EPSILON * Math.max(Math.abs(v[0]), Math.abs(v[1]), Math.abs(v[2]))
  for (let i = 0; i < 3; i++) if (Math.abs(result[i]) <= epsilon) result[i] = 0
  return result
}

export function massProperties(e: Entity, mode: Mode): PrincipalAxes {
  const c = e.collider!
  if (mode === '2D' && c.type !== 'dynamic') return { moments: [0, 0, 0] }
  const moments = c.inertiaTensor ?? automaticInertia(e, mode)
  if (mode === '3D' && c.centerOfMass && !c.inertiaTensor && !c.sensor) {
    const delta = c.centerOfMass.map((n, i) => n - c.offset[i] * e.scale[i]) as Vec
    return shiftedAxes(moments, c.mass, delta)
  }
  return { moments, rotation: c.inertiaTensorRotation }
}

function localCenter(e: Entity, mode: Mode): Vec {
  const c = e.collider!
  if (c.centerOfMass) return mode === '2D' ? [c.centerOfMass[0], c.centerOfMass[1], 0] : [...c.centerOfMass]
  if (massless(e, mode)) return [0, 0, 0]
  const offset = c.offset.map((s, i) => s * e.scale[i]) as Vec
  if (mode === '2D') offset[2] = 0
  return offset
}

export function hasPivot(e: Entity) {
  const c = e.collider!
  return c.centerOfMass ? c.centerOfMass.some(Boolean) : !c.sensor && c.offset.some(Boolean)
}

export function centerOffset(e: Entity, mode: Mode): Vec {
  const offset = localCenter(e, mode)
  return rotate(orientation(mode === '2D' ? [0, 0, e.rotation[2]] : e.rotation), offset)
}

export function bodyGet(e: Entity, key: string, mode: Mode): string {
  const c = e.collider
  if (key === 'layer') return String(c?.layer ?? (e.tiles?.solid || (mode === '3D' && e.terrain?.solid) ? 1 : 0))
  if (!c) return ''
  switch (key) {
    case 'size':
    case 'offset':
      return c[key].join(',')
    case 'bounds':
      return dimensions(e, mode).join(',')
    case 'angularVelocity':
      return maskAngular(e, mode, c.angularVelocity ?? [0, 0, 0]).join(',')
    case 'inertiaTensor':
      return maskPrincipal(e, mode, massProperties(e, mode).moments).join(',')
    case 'inertiaTensorRotation':
      return massProperties(e, mode).rotation?.join(',') ?? '0,0,0'
    case 'automaticInertiaTensor':
      return c.inertiaTensor ? '0' : '1'
    case 'automaticCenterOfMass':
      return c.centerOfMass ? '0' : '1'
    case 'centerOfMass':
      return localCenter(e, mode).join(',')
    case 'worldCenterOfMass':
      return centerOffset(e, mode)
        .map((v, i) => v + e.position[i])
        .join(',')
    case 'angularDamping':
      return String(c.angularDamping ?? 0.05)
    case 'maxAngularVelocity':
      return String(c.maxAngularVelocity ?? (mode === '2D' ? Math.PI * 120 : 50))
    case 'maxLinearVelocity':
      return String(c.maxLinearVelocity ?? defaultMaxLinearVelocity)
    case 'interpolation':
      return String(interpolations.indexOf(c.interpolation ?? 'none'))
    case 'type':
      return String(types.indexOf(c.type))
    case 'capsuleAxis':
      return String(shapeCode(c, mode === '2D' ? 2 : 3) - 2)
    case 'continuous':
      return c.continuous ? (mode === '3D' && c.speculative ? '3' : '1') : '0'
    case 'simulated':
      return simulated(e, mode) ? '1' : '0'
    case 'useAutoMass':
      return mode === '2D' && c.useAutoMass ? '1' : '0'
    case 'density':
      return String(c.density ?? 1)
    case 'mass':
      return String(effectiveMass(e, mode))
    case 'frictionCombine':
    case 'bounceCombine':
      return String(materialCombinations.indexOf(c[key] ?? 'default'))
    case 'staticFriction':
      return String(c.staticFriction ?? c.friction ?? 0)
    case 'friction':
    case 'bounce':
    case 'gravity':
    case 'drag':
    case 'rotationLocks':
    case 'locks':
      return String(c[key] ?? 0)
    default:
      return ''
  }
}

// O núcleo consome as propriedades do corpo na preparação do próximo passo.
// As consultas de área e os raios já observam a mudança no mesmo callback.
export function bodySet(e: Entity, key: string, v: Vec, mode: Mode): void {
  const c = e.collider
  if (!c) return
  const x = v[0]
  switch (key) {
    case 'angularVelocity':
      if (c.type === 'dynamic' || (mode === '2D' && c.type === 'kinematic'))
        c.angularVelocity = maskAngular(e, mode, v.map((n) => Math.max(-1e6, Math.min(1e6, n))) as Vec)
      break
    case 'inertiaTensor':
      c.inertiaTensor = v.map((n) => Math.max(0, Math.min(1e12, n))) as Vec
      break
    case 'inertiaTensorRotation':
      c.inertiaTensor ??= massProperties(e, mode).moments
      c.inertiaTensorRotation = v.map((n) => n % 360) as Vec
      break
    case 'automaticInertiaTensor':
      if (!x) {
        const { moments, rotation } = massProperties(e, mode)
        c.inertiaTensor = moments
        if (rotation) c.inertiaTensorRotation = rotation
        break
      }
    case 'resetInertiaTensor':
      delete c.inertiaTensor
      delete c.inertiaTensorRotation
      break
    case 'centerOfMass':
      c.centerOfMass = v.map((n, i) =>
        mode === '2D' && i === 2 ? 0 : Math.min(1e6, Math.max(-1e6, n)),
      ) as Vec
      break
    case 'automaticCenterOfMass':
      if (!x) {
        c.centerOfMass = localCenter(e, mode)
        break
      }
    case 'resetCenterOfMass':
      delete c.centerOfMass
      break
    case 'rotationLocks':
      c.rotationLocks = x & (mode === '2D' ? 4 : 7)
      if (c.angularVelocity) c.angularVelocity = maskAngular(e, mode, c.angularVelocity)
      break
    case 'angularDamping':
      c.angularDamping = Math.max(0, Math.min(1000, x))
      break
    case 'maxAngularVelocity':
      c.maxAngularVelocity = Math.max(0, Math.min(1e6, x))
      break
    case 'maxLinearVelocity':
      if (mode === '3D' && Number.isFinite(x))
        c.maxLinearVelocity = Math.max(0, Math.min(defaultMaxLinearVelocity, x))
      break
    case 'interpolation':
      if (interpolations[x]) c.interpolation = interpolations[x]
      break
    case 'size':
      c.size = v.map((n) => Math.min(1e6, Math.max(0.0001, Math.abs(n)))) as Vec
      break
    case 'offset':
      c.offset = v.map((n) => Math.min(1e6, Math.max(-1e6, n))) as Vec
      break
    case 'simulated':
      if (mode === '2D') c.simulated = x !== 0
      break
    case 'useAutoMass':
      if (mode === '2D') {
        if (c.useAutoMass && !x) c.mass = effectiveMass(e, mode)
        c.useAutoMass = x !== 0
      }
      break
    case 'density':
      if (mode === '2D' && c.type === 'dynamic' && c.useAutoMass && Number.isFinite(x))
        c.density = Math.max(0, Math.min(1e6, x))
      break
    case 'mass':
      if (mode !== '2D' || !c.useAutoMass) c.mass = Math.max(0.001, Math.min(1e5, x))
      break
    case 'continuous':
      c.continuous = x !== 0
      c.speculative = mode === '3D' && x === 3
      break
    case 'capsuleAxis':
      if (c.shape === 'capsule' && axes[x]) c.capsuleAxis = axes[x]
      break
    case 'frictionCombine':
    case 'bounceCombine':
      if (materialCombinations[x]) c[key] = materialCombinations[x]
      break
    case 'friction':
      c.friction = Math.max(0, Math.min(4, x))
      break
    case 'staticFriction':
      c.staticFriction = Math.max(0, Math.min(4, x))
      break
    case 'bounce':
      c.bounce = Math.max(0, Math.min(1, x))
      break
    case 'gravity':
      c.gravity = Math.max(-1e6, Math.min(1e6, x))
      break
    case 'drag':
      c.drag = Math.max(0, Math.min(1000, x))
      break
    case 'locks':
      c.locks = x & 7
      break
    case 'sensor':
      c.sensor = x !== 0
      break
    case 'type':
      if (types[x] && !c.triangleMesh && !(mode === '3D' && solidTerrain(e))) {
        c.type = types[x]
        if (c.type === 'static') c.velocity = [0, 0, 0]
        if (c.type === 'static' || (mode === '3D' && c.type === 'kinematic')) delete c.angularVelocity
      }
      break
  }
}
