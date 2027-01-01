// SPDX-License-Identifier: MIT
import { useLayoutEffect, useRef } from 'react'
import { Boxes, Copy, Focus, LockKeyhole, Move3D, Trash2 } from 'lucide-react'
import type { Entity, Vec } from '../engine/model'
import type { Edit } from './history'
import type { PreviewTransform } from './viewport'
import { InspectorVector, scaleAxes, useScaleLink } from './inspector-controls'
import { Section, Icon, Field } from './ui'
import './multi-inspector.css'

type Props = {
  members: Entity[]
  previewTransform: PreviewTransform
  picker: React.ReactNode
  edit: (fn: Edit, group?: string) => void
  select: (id: string) => void
  duplicate: () => void
  remove: () => void
  frame: () => void
}
function Mixed({
  items,
  field,
  label,
  set,
}: {
  items: Entity[]
  field: 'active' | 'locked'
  label: string
  set: (v: boolean) => void
}) {
  const el = useRef<HTMLInputElement>(null)
  const all = items.every((o) => o[field])
  const mixed = !all && items.some((o) => o[field])
  useLayoutEffect(() => {
    if (el.current) el.current.indeterminate = mixed
  }, [mixed, all, items])
  return (
    <input
      ref={el}
      type="checkbox"
      checked={all}
      aria-label={label}
      title={label}
      onChange={(ev) => set(ev.target.checked)}
    />
  )
}
export function MultiInspector({ picker, members, edit, previewTransform, select, duplicate, remove, frame }: Props) {
  const scaleLink = useScaleLink(members)
  const first = members[0]
  const ids = new Set(members.map((o) => o.id))
  function apply(mutate: (o: Entity) => void, group = '') {
    edit((sc) => {
      for (const o of sc.entities) if (ids.has(o.id)) mutate(o)
    }, group)
  }
  const mixedTag = members.some((o) => o.tag !== first.tag)
  type TransformKey = 'position' | 'rotation' | 'scale'
  function projected(o: Entity, key: TransformKey, index: number, input: number, dragged: boolean): Vec {
    const n = dragged ? Math.max(-1e6, Math.min(1e6, Math.round((o[key][index] + input) * 1e6) / 1e6)) : input
    const base = key === 'scale' && scaleLink.reference(o, index)
    if (base) return scaleAxes(base, index, n)
    const result: Vec = [...o[key]]
    result[index] = n
    return result
  }
  // A prévia usa o mesmo deslocamento da edição. Assim os eixos que continuam
  // diferentes não passam a mostrar as coordenadas de um único membro.
  function ranges(key: TransformKey, index?: number, delta = 0) {
    const result = first[key].map(() => ({ min: Infinity, max: -Infinity }))
    for (const o of members) {
      const vector = index === undefined ? o[key] : projected(o, key, index, delta, true)
      for (let i = 0; i < vector.length; i++) {
        result[i].min = Math.min(result[i].min, vector[i])
        result[i].max = Math.max(result[i].max, vector[i])
      }
    }
    return result
  }
  return (
    <div className="inspector property-inspector multi-inspector">
      <div className="multi-title">
        <Boxes size={19} />
        <Mixed
          items={members}
          field="active"
          label="Ativar objetos selecionados"
          set={(v) =>
            apply((o) => {
              o.active = v
            })
          }
        />
        <b>{members.length} objetos selecionados</b>
        <div className="grow" />
        <Icon icon={Focus} title="Enquadrar grupo" size={14} onClick={frame} />
      </div>
      <div className="multi-common">
        <Field label="Tag">
          <input
            aria-label="Tag da seleção"
            maxLength={256}
            value={mixedTag ? '' : first.tag}
            placeholder={mixedTag ? 'Valores diferentes' : ''}
            onChange={(ev) => {
              const tag = ev.target.value
              apply((o) => {
                o.tag = tag
              }, 'multi-tag')
            }}
          />
        </Field>
        <Field label="Bloquear">
          <div className="row">
            <Mixed
              items={members}
              field="locked"
              label="Bloquear seleção na Cena"
              set={(v) =>
                apply((o) => {
                  o.locked = v
                })
              }
            />
            <LockKeyhole size={12} /> Na Cena
          </div>
        </Field>
      </div>
      <Section icon={Move3D} title="Transformação">
        {(
          [
            ['position', 'Posição'],
            ['rotation', 'Rotação'],
            ['scale', 'Escala'],
          ] as const
        ).map(([key, label]) => (
          <InspectorVector
            key={key}
            label={label}
            value={first[key]}
            scale={key === 'scale' ? scaleLink : undefined}
            step={key === 'rotation' ? 0.25 : 0.01}
            ranges={(index, delta) => ranges(key, index, delta)}
            previewDrag={(value, index) => {
              if (!value) return previewTransform()
              const delta = value[index] - first[key][index]
              previewTransform((o) =>
                ids.has(o.id) ? { ...o, [key]: projected(o, key, index, delta, true) } : o,
              )
            }}
            change={(value, dragged, index) => {
              if (index === undefined) return
              const delta = value[index] - first[key][index]
              apply(
                (o) => {
                  const result = projected(o, key, index, dragged ? delta : value[index], !!dragged)
                  if (result.some((n, i) => n !== o[key][i])) o[key] = result
                },
                dragged ? '' : 'multi-' + key + index,
              )
            }}
          />
        ))}
        <p className="multi-hint">
          Passe o mouse no traço para ver o intervalo. Digite para igualar um eixo ou arraste a letra para
          deslocar os valores juntos.
        </p>
      </Section>
      {picker}
      <div className="multi-actions">
        <button className="btn sub-btn" onClick={duplicate}>
          <Copy size={14} />
          Duplicar grupo
        </button>
        <button className="btn sub-btn" onClick={remove}>
          <Trash2 size={14} />
          Excluir grupo
        </button>
      </div>
      <Section icon={Boxes} title="Objetos da seleção">
        <div className="multi-list">
          {members.slice(0, 80).map((o) => (
            <button key={o.id} title={'Inspecionar apenas ' + o.name} onClick={() => select(o.id)}>
              <span>{o.name}</span>
              <small>{o.tag}</small>
            </button>
          ))}
          {members.length > 80 && <small>Mais {members.length - 80} na Hierarquia</small>}
        </div>
      </Section>
    </div>
  )
}
