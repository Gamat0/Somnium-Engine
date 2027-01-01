// SPDX-License-Identifier: MIT
import { useState } from 'react'
import { Link2 } from 'lucide-react'
import { inverse, rotate } from '../engine/angular-math'
import { colliderOffset, colliderRotation } from '../engine/collider-pose'
import { vec, type Entity, type Scene, type Vec } from '../engine/model'
import { InspectorVector } from './inspector-controls'
import { Field, Num, Select } from './ui'

type Body = NonNullable<Entity['collider']>
type Joint = NonNullable<Body['joint']>
type Props = {
  body: Body
  entity: Entity
  scene: Scene
  edit: (fn: (body: Body) => void, group?: string) => void
}

const kinds: [Joint['kind'] | '', string][] = [
  ['', 'Nenhuma'],
  ['hinge', 'Dobradiça'],
  ['fixed', 'Fixa'],
  ['distance', 'Distância'],
  ['rope', 'Corda'],
  ['spring', 'Mola'],
]

// Dobradiças usam o Transform. As demais juntas medem os deslocamentos
// a partir do centro físico, nos eixos mundiais.
function point(e: Entity, value: Vec, hinge: boolean, d: number): Vec {
  const offset = hinge
    ? rotate(colliderRotation(e, d), value.map((x, i) => x * e.scale[i]) as Vec)
    : colliderOffset(e, d)
  return offset.map((x, i) => (i < d ? e.position[i] + x + (hinge ? 0 : value[i]) : 0)) as Vec
}

function anchor(world: Vec, target: Entity | undefined, hinge: boolean, d: number) {
  if (!target) return world
  const base = point(target, vec(), hinge, d)
  const delta = world.map((x, i) => x - base[i]) as Vec
  if (!hinge) return delta
  const local = rotate(inverse(colliderRotation(target, d)), delta)
  for (let i = 0; i < d; i++) {
    if (Math.abs(target.scale[i]) < 1e-7) return
    local[i] /= target.scale[i]
  }
  return local
}

export function JointFields({ body, entity, scene, edit }: Props) {
  const [warning, setWarning] = useState('')
  const d = scene.mode === '2D' ? 2 : 3
  const joint = body.joint
  const hinge = joint?.kind === 'hinge'
  const pinned = !hinge || d === 3 || joint?.useConnectedAnchor !== false
  const targets = scene.entities.filter((o) => o !== entity && o.id !== entity.id && !o.parent && o.collider)
  const current = targets.find((o) => o.id === joint?.target)

  function change(patch: Partial<Joint>, group?: string) {
    const next = { ...joint!, ...patch }
    if (next.axis && Math.hypot(...next.axis) < 1e-8) {
      setWarning('O eixo precisa de uma direção. Defina primeiro um valor diferente de zero.')
      return
    }
    setWarning('')
    edit(
      (c) => {
        c.joint = next
      },
      group ? 'joint.' + group : undefined,
    )
  }

  function start(kind: Joint['kind'] | '') {
    if (!kind) {
      setWarning('')
      edit((c) => {
        delete c.joint
      })
      return
    }
    if (joint) {
      connect(kind, joint.target)
      return
    }
    const initial = point(entity, vec(), kind === 'hinge', d)
    if (kind !== 'hinge' && kind !== 'fixed') initial[1] += 2
    if (initial.some((x) => Math.abs(x) > 1e6)) {
      setWarning('A âncora inicial está além dos limites da cena.')
      return
    }
    setWarning('')
    edit((c) => {
      c.joint = { kind, target: '', connected: false, anchor: initial, distance: 2, stiffness: 40, damper: 5 }
    })
  }

  function setAnchor(world: Vec, patch: Partial<Joint>) {
    const kind = patch.kind ?? joint!.kind
    const target = patch.target ?? joint!.target
    const obj = targets.find((o) => o.id === target)
    const local = anchor(world, obj, kind === 'hinge', d)
    if (target && !obj) return setWarning('Escolha outro corpo ou o mundo.')
    if (!local) return setWarning('A escala do alvo precisa ser diferente de zero.')
    if (local.some((x) => !Number.isFinite(x) || Math.abs(x) > 1e6))
      return setWarning('A âncora está além dos limites da cena.')
    change({ ...patch, anchor: local })
  }

  function connect(kind: Joint['kind'], target: string) {
    const j = joint!
    const world = current ? point(current, j.anchor, hinge, d) : j.anchor
    setAnchor(world, { kind, target, autoAnchor: false })
  }

  function fit() {
    const j = joint!
    const self = point(entity, hinge ? (j.pivot ?? vec()) : vec(), hinge, d)
    if (hinge || j.kind === 'fixed') return setAnchor(self, {})
    const other = current ? point(current, j.anchor, false, d) : j.anchor
    const distance = Math.hypot(...self.slice(0, d).map((x, i) => x - other[i]))
    if (distance > 100000) return setWarning('A distância ultrapassa 100.000 unidades.')
    change({ distance })
  }

  function vector(key: 'axis' | 'pivot' | 'anchor', label: string, title: string) {
    const value = joint![key] ?? (key === 'axis' ? vec(0, 0, 1) : vec())
    return (
      <InspectorVector
        label={label}
        title={title}
        value={value.slice(0, d)}
        change={(v, dragged, i) => {
          const next = vec(v[0], v[1], v[2] ?? 0)
          if (key === 'pivot' && joint!.autoAnchor)
            return setAnchor(point(entity, next, true, d), { pivot: next })
          change(
            key === 'anchor' ? { anchor: next, autoAnchor: false } : { [key]: next },
            dragged ? undefined : key + '.' + i,
          )
        }}
      />
    )
  }
  function toggle(
    key: 'limits' | 'motor' | 'freeSpin' | 'connected' | 'useConnectedAnchor' | 'spring' | 'useAcceleration',
    label: string,
    title?: string,
  ) {
    return (
      <Field label={label} title={title}>
        <input
          type="checkbox"
          checked={joint![key] ?? key === 'useConnectedAnchor'}
          onChange={(e) => change({ [key]: e.target.checked })}
        />
      </Field>
    )
  }
  function number(
    key: 'distance' | 'stiffness' | 'damper' | 'minAngle' | 'maxAngle' | 'motorTorque' | 'motorSpeed'
      | 'springTarget' | 'springStrength' | 'springDamper',
    label: string,
    fallback = 0,
    min = 0,
    max = 1e5,
    step = 0.1,
  ) {
    return (
      <Field label={label}>
        <Num
          value={joint![key] ?? fallback}
          min={min}
          max={max}
          step={step}
          change={(v) => change({ [key]: v }, key)}
        />
      </Field>
    )
  }

  return (
    <div className="physics-part">
      <details open={!!joint}>
        <summary>
          <Link2 size={14} /> Junta{' '}
          <small>
            {hinge
              ? d === 2
                ? 'HingeJoint2D'
                : 'HingeJoint'
              : kinds.find(([k]) => k === (joint?.kind ?? ''))?.[1]}
          </small>
        </summary>
        <div>
          <Field label="Tipo de junta">
            <Select
              label="Tipo de junta"
              options={kinds}
              value={joint?.kind ?? ''}
              change={(kind) => start(kind as Joint['kind'] | '')}
            />
          </Field>
          {joint && (
            <>
              <Field label="Conectar a" title="A troca de corpo preserva a posição da âncora no mundo.">
                <Select
                  label="Conectar a"
                  value={joint.target}
                  options={[
                    ['', 'Mundo'],
                    ...targets.map((o, i) => [o.id, o.name + ' · ' + (i + 1)] as [string, string]),
                  ]}
                  change={(id) => connect(joint.kind, id)}
                />
              </Field>
              {joint.target && !current && (
                <small className="err">Alvo ausente. Escolha outro corpo ou o mundo.</small>
              )}
              {hinge &&
                d === 2 &&
                toggle(
                  'useConnectedAnchor',
                  'Prender o pivô',
                  'Desmarque para deixar o corpo se deslocar livremente com motor e limites.',
                )}
              {pinned && (
                <>
                  {hinge && vector('pivot', 'Pivô local', 'Coordenadas locais da dobradiça neste objeto.')}
                  {vector(
                    'anchor',
                    joint.target ? (hinge ? 'Âncora local' : 'Desvio do alvo') : 'Âncora mundial',
                    !joint.target
                      ? 'Coordenadas no mundo.'
                      : hinge
                        ? 'Coordenadas locais do objeto conectado.'
                        : 'Distância ao centro do colisor nos eixos mundiais.',
                  )}
                  {joint.kind !== 'fixed' &&
                    !hinge &&
                    number('distance', joint.kind === 'rope' ? 'Comprimento máximo' : 'Comprimento')}
                  <button className="btn sub-btn" type="button" onClick={fit}>
                    Ajustar à posição atual
                  </button>
                </>
              )}
              {hinge && (
                <>
                  {d === 3 ? (
                    vector('axis', 'Eixo local', 'Direção de rotação no espaço local do corpo.')
                  ) : (
                    <small>
                      Em 2D, velocidade positiva gira o corpo no sentido horário com o alvo parado.
                    </small>
                  )}
                  {toggle('limits', 'Limitar giro', 'Batentes relativos à pose de início do jogo.')}
                  {joint.limits && (
                    <>
                      {number('minAngle', 'Mínimo (°)', -90, -180, joint.maxAngle ?? 90, 1)}
                      {number('maxAngle', 'Máximo (°)', 90, joint.minAngle ?? -90, 180, 1)}
                    </>
                  )}
                  {toggle('motor', 'Motor')}
                  {d === 3 && toggle('spring', 'Mola angular')}
                  {d === 3 && joint.spring && (
                    <>
                      {joint.motor && <small>Desative o motor para a mola entrar em ação.</small>}
                      {number('springTarget', 'Alvo (°)', 0, -180, 180, 1)}
                      {number('springStrength', 'Rigidez angular', 0, 0, 1e9)}
                      {number('springDamper', 'Amortecimento', 0, 0, 1e9)}
                      {toggle('useAcceleration', 'Compensar a inércia')}
                    </>
                  )}
                  {joint.motor && (
                    <>
                      {number('motorSpeed', 'Velocidade (°/s)', 90, -1e6, 1e6, 5)}
                      {number('motorTorque', 'Torque máx. (N·m)', 10, 0, 1e9, 1)}
                      {d === 3 &&
                        toggle(
                          'freeSpin',
                          'Giro livre',
                          'Permite superar a velocidade do motor sem frenagem.',
                        )}
                    </>
                  )}
                </>
              )}
              {joint.kind === 'spring' && (
                <>
                  {number('stiffness', 'Rigidez')}
                  {number('damper', 'Amortecimento')}
                </>
              )}
              {joint.target && toggle('connected', 'Colidir com o alvo')}
            </>
          )}
          {warning && (
            <small className="err" role="alert">
              {warning}
            </small>
          )}
        </div>
      </details>
    </div>
  )
}
