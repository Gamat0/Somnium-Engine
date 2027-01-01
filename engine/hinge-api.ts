// SPDX-License-Identifier: MIT
import { inverse, rotate } from './angular-math'
import { colliderRotation } from './collider-pose'
import type { HingeFrames } from './hinge'
import { part, vec, type Entity, type Mode, type Vec } from './model'

type Joint = NonNullable<NonNullable<Entity['collider']>['joint']>

function pointValid(v: Vec) {
  return v.every((x) => Math.abs(x) <= 1e6)
}

// O pivô pertence ao Transform do dono. A outra âncora é mundial ou local
// ao Transform do alvo. Nenhum dos dois pontos usa o offset do colisor.
function fitted(owner: Entity, target: Entity | undefined, pivot: Vec, d: number): Vec | undefined {
  const r = rotate(colliderRotation(owner, d), pivot.map((x, i) => x * owner.scale[i]) as Vec)
  const v = vec()
  for (let i = 0; i < d; i++) v[i] = owner.position[i] + r[i] - (target?.position[i] ?? 0)
  const anchor = target ? rotate(inverse(colliderRotation(target, d)), v) : v
  if (target) {
    for (let i = 0; i < d; i++) {
      if (Math.abs(target.scale[i]) < 1e-7) return
      anchor[i] /= target.scale[i]
    }
  }
  return pointValid(anchor) ? anchor : undefined
}

export function addHinge(owner: Entity, type: string, mode: Mode) {
  const c = owner.collider
  if (
    type !== (mode === '2D' ? 'HingeJoint2D' : 'HingeJoint') ||
    owner.parent ||
    owner.tiles?.solid ||
    owner.terrain?.solid ||
    c?.triangleMesh ||
    c?.joint ||
    c?.type === 'kinematic'
  )
    return false
  const anchor = fitted(owner, undefined, vec(), mode === '2D' ? 2 : 3)
  if (!anchor) return false
  const body = (owner.collider ??= part('collider'))
  if (body.type === 'static') {
    body.type = 'dynamic'
    body.gravity = 1
  }
  body.joint = {
    kind: 'hinge',
    target: '',
    connected: false,
    anchor,
    autoAnchor: true,
    distance: 0,
    stiffness: 0,
    damper: 0,
  }
  return true
}

function limitState(j: Joint, angle: number, speed: number) {
  if (!j.limits) return 0
  const lo = j.minAngle ?? -90,
    hi = j.maxAngle ?? 90
  if (lo === hi) return 3
  // O passo que atinge exatamente o batente ainda pode ter velocidade.
  // O estado muda quando o batente efetivamente retém o corpo.
  if (Math.abs(speed) > 1e-4) return 0
  if (angle <= lo + 1e-4) return 1
  if (angle >= hi - 1e-4) return 2
  return 0
}

export function hingeCall(
  e: Entity,
  map: Map<string, Entity>,
  mode: Mode,
  frames: HingeFrames,
  physics: { wake(owner: Entity): void },
  write: boolean,
  key: string,
  x: number,
  y: number,
  z: number,
) {
  const j = e.collider?.joint
  if (j?.kind !== 'hinge') return ''
  const d = mode === '2D' ? 2 : 3
  const target = j.target ? map.get(j.target) : undefined
  if (!write) {
    switch (key) {
      case 'is2D':
        return d === 2 ? '1' : ''
      case 'is3D':
        return d === 3 ? '1' : ''
      case 'target':
        return target?.id ?? ''
      case 'pivot':
        return (j.pivot ?? vec()).join(',')
      case 'anchor':
        return j.anchor.join(',')
      case 'axis':
        return (j.axis ?? vec(0, 0, 1)).join(',')
      case 'useConnectedAnchor':
        return j.useConnectedAnchor === false ? '0' : '1'
      case 'motorValues':
        return [j.motorSpeed ?? 90, j.motorTorque ?? 10, +!!j.freeSpin].join(',')
      case 'springValues':
        return d === 3 ? [j.springStrength ?? 0, j.springDamper ?? 0, j.springTarget ?? 0].join(',') : ''
      case 'spring':
      case 'useAcceleration':
        return d !== 3 ? '' : j[key] ? '1' : '0'
      case 'range':
        return [j.minAngle ?? -90, j.maxAngle ?? 90, 0].join(',')
      case 'connected':
      case 'autoAnchor':
      case 'limits':
      case 'motor':
        return j[key] ? '1' : '0'
      case 'referenceAngle':
      case 'angle':
      case 'speed':
      case 'motorImpulse':
      case 'limitState': {
        if (j.target && !target) return '0'
        const s = frames.read(e, target, j, d)
        return String(key === 'limitState' ? limitState(j, s.angle, s.speed) : s[key])
      }
      default:
        return ''
    }
  }
  if (![x, y, z].every(Number.isFinite)) return ''
  if (key.startsWith('target:')) {
    const id = key.slice(7)
    const next = id ? map.get(id) : undefined
    if (id && (!next?.collider || next === e)) return ''
    if (j.autoAnchor) {
      const anchor = fitted(e, next, j.pivot ?? vec(), d)
      if (!anchor) return ''
      j.anchor = anchor
    }
    j.target = id
    if (next) physics.wake(next)
  } else
    switch (key) {
      case 'autoAnchor':
      case 'pivot': {
        const pivot = key === 'pivot' ? vec(x, y, d === 2 ? 0 : z) : (j.pivot ?? vec())
        const automatic = key === 'autoAnchor' ? !!x : !!j.autoAnchor
        if (!pointValid(pivot)) return ''
        if (automatic) {
          if (j.target && !target) return ''
          const anchor = fitted(e, target, pivot, d)
          if (!anchor) return ''
          j.anchor = anchor
        }
        if (key === 'pivot') j.pivot = pivot
        else j.autoAnchor = automatic
        break
      }
      case 'anchor': {
        const anchor = vec(x, y, d === 2 ? 0 : z)
        if (!pointValid(anchor)) return ''
        j.anchor = anchor
        j.autoAnchor = false
        break
      }
      case 'axis': {
        const length = Math.hypot(x, y, z)
        if (d !== 3 || length < 1e-8 || !Number.isFinite(length)) return ''
        j.axis = vec(x / length, y / length, z / length)
        break
      }
      case 'range':
        if (x < -180 || y > 180 || x > y) return ''
        j.minAngle = x
        j.maxAngle = y
        if (d === 2) j.limits = true
        break
      case 'motorValues':
        if (Math.abs(x) > 1e6 || y < 0 || y > 1e9) return ''
        j.motorSpeed = x
        j.motorTorque = y
        if (d === 3) j.freeSpin = !!z
        else j.motor = true
        break
      case 'springValues':
        if (d !== 3 || x < 0 || x > 1e9 || y < 0 || y > 1e9 || Math.abs(z) > 180) return ''
        j.springStrength = x
        j.springDamper = y
        j.springTarget = z
        break
      case 'spring':
      case 'useAcceleration':
        if (d !== 3) return ''
        j[key] = !!x
        break
      case 'useConnectedAnchor':
      case 'connected':
      case 'limits':
      case 'motor':
        j[key] = !!x
        break
      default:
        return ''
    }
  physics.wake(e)
  if (target) physics.wake(target)
  return '1'
}
