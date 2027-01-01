// SPDX-License-Identifier: MIT
import { compose, inverse, rotate, type Orientation } from './angular-math'
import { colliderRotation } from './collider-pose'
import type { Entity, Vec } from './model'

type Joint = NonNullable<NonNullable<Entity['collider']>['joint']>
const forward: Vec = [0, 0, 1]
const identity: Orientation = [0, 0, 0, 1]
const rad = Math.PI / 180

function axis(joint: Joint, d: number): Vec {
  // O ângulo da dobradiça 2D mede o alvo em relação ao dono.
  if (d === 2) return [0, 0, -1]
  if (!joint.axis) return forward
  const length = Math.hypot(...joint.axis)
  return length > 1e-8 ? (joint.axis.map((x) => x / length) as Vec) : forward
}

// A referência é específica da instância física. A edição e o arquivo da cena
// não devem receber a pose temporária que fixa o zero do ângulo em Play.
export class HingeFrames {
  private frames = new WeakMap<
    Joint,
    {
      owner: Entity
      target?: Entity
      d: number
      zero: Orientation
      angle: number
      motorImpulse: number
    }
  >()

  private reference(owner: Entity, target: Entity | undefined, joint: Joint, d: number) {
    const frame = this.frames.get(joint)
    if (frame && frame.owner === owner && frame.target === target && frame.d === d) return frame
    const zero = compose(inverse(target ? colliderRotation(target, d) : identity), colliderRotation(owner, d))
    const initial = { owner, target, d, zero, angle: 0, motorImpulse: 0 }
    this.frames.set(joint, initial)
    return initial
  }

  pack(
    owner: Entity,
    target: Entity | undefined,
    joint: Joint,
    d: number,
    data: Float32Array,
    body: number,
    worldTarget = false,
  ) {
    const index = body + 84
    data.fill(0, index, index + 24)
    // O tipo 5 mantém os dois pivôs na extensão de dobradiça. Os três
    // campos da âncora comum ficam disponíveis para o acionamento por mola.
    data[body + 22] = Number(d === 3 && !!joint.spring)
    data[body + 23] = (joint.springTarget ?? 0) * rad
    data[body + 24] = Number(!!joint.useAcceleration)
    data[body + 26] = joint.springStrength ?? 0
    data[body + 27] = joint.springDamper ?? 0
    // Os pivôs estão no espaço local do Transform. O núcleo integra os centros das formas.
    for (let k = 0; k < d; ++k) {
      data[index + k] = (joint.pivot?.[k] ?? 0) * owner.scale[k] - owner.collider!.offset[k]
      data[index + 3 + k] = target
        ? joint.anchor[k] * target.scale[k] - target.collider!.offset[k]
        : joint.anchor[k]
    }
    data.set(axis(joint, d), index + 6)
    const ref = this.reference(owner, target, joint, d)
    if (target && worldTarget) {
      const q = colliderRotation(target, d)
      const anchor = rotate(q, joint.anchor.map((x, k) => x * target.scale[k]) as Vec)
      for (let k = 0; k < d; ++k) data[index + 3 + k] = target.position[k] + anchor[k]
      data.set(compose(q, ref.zero), index + 9)
    } else data.set(ref.zero, index + 9)
    data[index + 13] = Number(!!joint.limits)
    data[index + 14] = (joint.minAngle ?? -90) * rad
    data[index + 15] = (joint.maxAngle ?? 90) * rad
    data[index + 16] = Number(!!joint.motor)
    data[index + 17] = (joint.motorSpeed ?? 90) * rad
    data[index + 18] = joint.motorTorque ?? 10
    data[index + 19] = Number(d === 3 ? !!joint.freeSpin : joint.useConnectedAnchor === false)
    data[index + 20] = ref.angle
  }

  unpack(joint: Joint, value: number | undefined, motorImpulse = 0) {
    const frame = this.frames.get(joint)
    if (!frame) return
    if (value !== undefined && Number.isFinite(value)) frame.angle = value
    frame.motorImpulse = motorImpulse
  }

  read(owner: Entity, target: Entity | undefined, joint: Joint, d: number) {
    const ref = this.reference(owner, target, joint, d)
    const base = compose(target ? colliderRotation(target, d) : identity, ref.zero)
    const relative = compose(inverse(base), colliderRotation(owner, d))
    const local = axis(joint, d)
    const world = rotate(base, local)
    let sine = 0,
      rate = 0
    for (let k = 0; k < 3; ++k) {
      sine += relative[k] * local[k]
      rate +=
        world[k] *
        ((owner.collider?.angularVelocity?.[k] ?? 0) - (target?.collider?.angularVelocity?.[k] ?? 0))
    }
    const angle = 2 * Math.atan2(sine, relative[3])
    // Mantenha a volta atual inclusive nos dois fins de curso equivalentes a ±π.
    const delta = angle - ref.angle
    const signed = ref.angle + Math.atan2(Math.sin(delta), Math.cos(delta))
    const referenceAngle = (-2 * Math.atan2(ref.zero[2], ref.zero[3])) / rad
    return { angle: signed / rad, speed: rate / rad, referenceAngle, motorImpulse: ref.motorImpulse }
  }
}
