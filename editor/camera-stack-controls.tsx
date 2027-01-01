// SPDX-License-Identifier: MIT
import { ArrowUp, ArrowDown, Plus, X } from 'lucide-react'
import { Field, Icon, Select } from './ui'
import type { Entity, Scene } from '../engine/model'
import type { Edit } from './history'
import { cameraType, canCreateOverlay, maxOverlays, newOverlay, setStack } from './camera-stack'

interface Props {
  s: Scene
  e: Entity
  layerNames?: string[]
  projection?: React.ReactNode
  edit: (fn: Edit) => void
  select?: (id: string) => void
}

export function CameraStackControls({ s, e, edit, select, layerNames, projection }: Props) {
  if (!e.camera) return null
  const camera = e.camera
  const stack = camera.cameraStack ?? []
  const overlay = camera.renderType === 'overlay'
  const main = s.camera === e.id
  const mask = camera.cullingMask ?? 65535
  const setMask = (next: number) =>
    edit((sc) => {
      const target = sc.entities.find((o) => o.id === e.id)
      if (target?.camera) target.camera.cullingMask = next
    })
  const available = s.entities.filter((o) => o.camera?.renderType === 'overlay' && !stack.includes(o.id))
  const bases = overlay ? s.entities.filter((o) => o.camera?.cameraStack?.includes(e.id)) : []
  const change = (next: string[]) => edit((scene) => setStack(scene, e.id, next))
  const move = (i: number, d: number) => {
    const next = [...stack]
    const [item] = next.splice(i, 1)
    next.splice(i + d, 0, item)
    change(next)
  }
  const setFlag = (key: 'enabled' | 'clearDepth', value: boolean) =>
    edit((scene) => {
      const target = scene.entities.find((o) => o.id === e.id)
      if (target?.camera) target.camera[key] = value
    })
  const reason = main
    ? 'Escolha outra câmera principal antes de usar esta como sobreposição.'
    : stack.length
      ? 'Retire as câmeras da pilha antes de mudar o tipo.'
      : ''
  return (
    <>
      <Field label="Câmera ativa">
        <input
          type="checkbox"
          aria-label="Câmera ativa"
          checked={camera.enabled !== false}
          onChange={(ev) => setFlag('enabled', ev.target.checked)}
        />
      </Field>
      <Field label="Tipo de câmera">
        <select
          aria-label="Tipo de câmera"
          value={overlay ? 'overlay' : 'base'}
          title={reason}
          onChange={(ev) => edit((sc) => cameraType(sc, e.id, ev.target.value === 'overlay'))}
        >
          <option value="base">Base</option>
          <option value="overlay" disabled={!!reason}>
            Sobreposição
          </option>
        </select>
      </Field>
      {projection}
      {overlay ? (
        <>
          <div className="camera-depth">
            <Field
              label="Limpar profundidade"
              title="Desmarque para testar a profundidade dos objetos já desenhados."
            >
              <input
                type="checkbox"
                aria-label="Limpar profundidade"
                checked={camera.clearDepth !== false}
                onChange={(ev) => setFlag('clearDepth', ev.target.checked)}
              />
            </Field>
          </div>
          <div className="camera-stack">
            {camera.cullingMask === 0 && (
              <small>Escolha as camadas visíveis abaixo para desenhar esta câmera.</small>
            )}
            {bases.length ? (
              <>
                <small>Trocar para Base retira esta câmera das pilhas abaixo.</small>
                {bases.map((base) => (
                  <button
                    key={base.id}
                    type="button"
                    className="btn"
                    onClick={() => select?.(base.id)}
                    title={'Selecionar ' + base.name}
                  >
                    {base.name}
                  </button>
                ))}
              </>
            ) : (
              <small>Adicione esta câmera à pilha de uma Base.</small>
            )}
          </div>
        </>
      ) : (
        <div className="camera-stack">
          <strong>
            Pilha de câmeras{' '}
            <span>
              {stack.length} / {maxOverlays}
            </span>
          </strong>
          {stack.map((id, i) => {
            const item = s.entities.find((o) => o.id === id)
            const name = item?.name ?? 'Ausente'
            const state =
              !item?.active || item.camera?.enabled === false
                ? ' · inativa'
                : item.camera?.cullingMask === 0
                  ? ' · vazia'
                  : ''
            return (
              <div key={id} className="stack-row">
                <button
                  type="button"
                  className="btn"
                  title={'Selecionar ' + name}
                  onClick={() => select?.(id)}
                >
                  {i + 1} · {name}
                  {state}
                </button>
                <Icon title={'Subir ' + name} icon={ArrowUp} disabled={!i} onClick={() => move(i, -1)} />
                <Icon
                  title={'Descer ' + name}
                  icon={ArrowDown}
                  disabled={i === stack.length - 1}
                  onClick={() => move(i, 1)}
                />
                <Icon
                  title={'Retirar ' + name + ' da pilha'}
                  icon={X}
                  onClick={() => change(stack.filter((key) => key !== id))}
                />
              </div>
            )
          })}
          {stack.length < maxOverlays && (
            <>
              {available.length > 0 && (
                <Select
                  label="Adicionar à pilha"
                  value=""
                  options={[
                    ['', 'Adicionar à pilha…'],
                    ...available.map((o) => [o.id, o.name] as [string, string]),
                  ]}
                  change={(id) => {
                    if (id) change([...stack, id])
                  }}
                />
              )}
              <button
                type="button"
                className="btn"
                disabled={!canCreateOverlay(s, e)}
                title="Cria uma câmera filha alinhada, sem camadas visíveis"
                onClick={() => {
                  let id: string | undefined
                  edit((scene) => {
                    id = newOverlay(scene, e.id)
                  })
                  if (id) select?.(id)
                }}
              >
                <Plus size={14} />
                Nova sobreposição
              </button>
            </>
          )}
        </div>
      )}
      <details key={e.id} className="camera-layers">
        <summary>
          Camadas visíveis{' '}
          <small>
            {mask === 0
              ? 'Nenhuma'
              : mask === 65535
                ? 'Todas'
                : mask.toString(2).replaceAll('0', '').length + ' de 16'}
          </small>
        </summary>
        <div className="layers-list">
          <button type="button" className="btn" onClick={() => setMask(65535)}>
            Todas
          </button>
          <button type="button" className="btn" onClick={() => setMask(0)}>
            Nenhuma
          </button>
          {Array.from({ length: 16 }, (_, i) => {
            const name = layerNames?.[i] ?? (i === 0 ? 'Padrão' : 'Camada ' + i)
            const bit = 1 << i
            return (
              <label key={i} title={name}>
                <input
                  type="checkbox"
                  checked={!!(mask & bit)}
                  aria-label={'Mostrar ' + name}
                  onChange={() => setMask(mask ^ bit)}
                />
                <span>{name}</span>
              </label>
            )
          })}
        </div>
      </details>
    </>
  )
}
