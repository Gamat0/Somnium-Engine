// SPDX-License-Identifier: MIT
import { useEffect, useMemo, useState } from 'react'
import { ArrowLeft, Check, FolderOpen, Link2Off, Palette, PenLine, Plus, Trash2 } from 'lucide-react'
import { part } from '../engine/model'
import type { Entity, Material, Project, Scene } from '../engine/model'
import {
  assignMaterial,
  createMaterial,
  removeMaterial,
  supportsMaterial,
  unlinkMaterial,
  updateMaterial,
} from '../engine/materials'
import type { Edit } from './history'
import { Color, Field, Icon, Modal, Num, Select, textError } from './ui'
import type { Notice } from './ui'
import { MaterialPreview } from './material-preview'
import { assetDrag } from './hierarchy-ops'
import './material-controls.css'

export const materialDrag = 'somnium/material'
export function VisibleFaces({
  value,
  change,
}: {
  value: Material['cullFace']
  change: (side: Material['cullFace']) => void
}) {
  return (
    <Field
      label="Faces visíveis"
      title="A opção automática respeita a forma, o modo da cena e o material do GLB."
    >
      <Select
        label="Faces visíveis"
        value={value ?? ''}
        change={(side) => change(side === 'back' || side === 'front' || side === 'none' ? side : undefined)}
        options={[
          ['', 'Automáticas'],
          ['back', 'Frontais'],
          ['front', 'Traseiras'],
          ['none', 'Ambas'],
        ]}
      />
    </Field>
  )
}
type Usage = { scenes: number; prefabs: number }
const usages = (counts: Usage) => counts.scenes + counts.prefabs
const usageText = (counts: Usage) => counts.scenes + ' em cenas · ' + counts.prefabs + ' em prefabs'
const empty = { scenes: 0, prefabs: 0 }
type Mesh = NonNullable<Entity['mesh']>
interface Options {
  p: Project
  s: Scene
  e?: Entity
  edit: (fn: Edit) => void
  select: (id: string) => void
  reveal: () => void
  inspect: () => void
  notify: Notice
  log: (text: string, err?: boolean) => void
}
interface Draft {
  base: Material
  value: Material
}
type Action =
  { kind: 'new'; name: string; mesh: Mesh; target?: Entity } | { kind: 'delete' | 'update'; value: Material }
function materialName(p: Project, initial: string) {
  const base = initial.slice(0, 240) || 'Material'
  let name = base,
    n = 1
  while (p.materials.some((m) => m.name.toLowerCase() === name.toLowerCase())) name = base + ' ' + ++n
  return name
}
function Meter({ name, value, set }: { name: string; value: number; set: (n: number) => void }) {
  return (
    <div className="field mat-meter">
      <span>{name}</span>
      <div>
        <input
          type="range"
          aria-label={name + ' controle deslizante'}
          min={0}
          max={1}
          step={0.01}
          value={value}
          onChange={(ev) => set(ev.target.valueAsNumber)}
        />
        <Num label={name} min={0} max={1} step={0.01} value={value} change={set} />
      </div>
    </div>
  )
}

export function useMaterials({ p, s, e, edit, select, reveal, inspect, notify, log }: Options) {
  const [draft, setDraft] = useState<Draft>()
  const [action, ask] = useState<Action>()
  const [initial, highlight] = useState('')
  const value = draft?.value
  const counts = useMemo(() => {
    const map = new Map<string, Usage>()
    if (p.materials.length)
      for (const a of [...p.scenes, ...p.prefabs])
        for (const o of a.entities) {
          const key = o.mesh?.material
          if (!key) continue
          const record = map.get(key) ?? { ...empty }
          if ('mode' in a) record.scenes++
          else record.prefabs++
          map.set(key, record)
        }
    return map
  }, [p.scenes, p.prefabs, p.materials])
  const dirty = !!draft && JSON.stringify(draft.base) !== JSON.stringify(draft.value)
  useEffect(() => {
    if (!dirty) setDraft(undefined)
  }, [s.id, e?.id])
  useEffect(() => {
    if (draft && !p.materials.includes(draft.base)) setDraft(undefined)
  }, [p.materials])
  const show = (key: string) => {
    highlight(key)
    reveal()
  }
  const done = (message: string) => {
    notify(message)
    log(message)
  }
  const fail = (err: unknown) => {
    notify(textError(err), true)
    log(textError(err), true)
  }
  const protect = () => {
    if (!dirty) return false
    inspect()
    notify('Aplique ou cancele a edição do material no Inspetor.')
    return true
  }
  function open(key: string) {
    inspect()
    if (value?.id === key || protect()) return
    const file = p.materials.find((f) => f.id === key)
    if (file) setDraft({ base: file, value: file })
  }
  function create(target?: Entity) {
    if (protect()) return
    const mesh = target?.mesh ?? part('mesh')
    ask({
      kind: 'new',
      name: materialName(p, target ? target.name + ' · Material' : 'Material'),
      target,
      mesh,
    })
  }
  function remove(m: Material) {
    if (!protect()) ask({ kind: 'delete', value: m })
  }
  function attach(key: string, target: string) {
    if (protect()) return
    const material = p.materials.find((m) => m.id === key)
    const obj = s.entities.find((o) => o.id === target)
    if (!obj?.mesh || !supportsMaterial(obj.mesh)) {
      notify(
        'Solte o material sobre uma malha simples. Modelos GLB, sprites e textos mantêm a aparência própria.',
        true,
      )
      return
    }
    try {
      edit((scene) => {
        const mesh = scene.entities.find((o) => o.id === target)!.mesh!
        if (!key) unlinkMaterial(mesh)
        else if (material) assignMaterial(mesh, material)
      })
      setDraft(undefined)
      select(target)
      log(obj.name + ' · ' + (material?.name ?? 'Aparência independente'))
    } catch (err) {
      fail(err)
    }
  }
  function commit() {
    if (!action) return
    try {
      if (action.kind === 'new') {
        let key = ''
        edit((scene, project) => {
          const mesh = action.target
            ? scene.entities.find((o) => o.id === action.target!.id)?.mesh
            : part('mesh')
          if (!mesh) throw Error('A malha foi removida.')
          key = createMaterial(project, mesh, action.name.trim()).id
        })
        show(key)
        if (!action.target) openNew(key)
        done('Material criado · ' + action.name.trim())
      } else if (action.kind === 'update') {
        const m = action.value
        let n = 0
        edit((_, project) => {
          n = updateMaterial(project, m)
        })
        done('Material atualizado · ' + n + (n === 1 ? ' uso' : ' usos'))
      } else {
        edit((_, project) => {
          removeMaterial(project, action.value.id)
        })
        done('Material removido · aparências preservadas')
      }
      setDraft(undefined)
      ask(undefined)
    } catch (err) {
      ask(undefined)
      fail(err)
    }
  }
  const [created, openNew] = useState('')
  useEffect(() => {
    if (created) {
      open(created)
      openNew('')
    }
  }, [created])
  const patch = (v: Partial<Material>) => setDraft((d) => d && { ...d, value: { ...d.value, ...v } })
  const getImage = (m: { asset: string }) => p.assets.find((a) => a.id === m.asset && a.kind === 'image')
  const linked = e?.mesh?.material && p.materials.find((m) => m.id === e.mesh!.material)
  const canAssign = supportsMaterial(e?.mesh)
  function invalid(name: string, except?: string) {
    if (!name.trim()) return 'Digite o nome do material.'
    if (p.materials.some((m) => m.id !== except && m.name.toLowerCase() === name.trim().toLowerCase()))
      return 'Já existe um material com esse nome.'
    return ''
  }
  const slot = canAssign && e && (
    <div className="mat-source">
      <div className="row">
        <span>Material</span>
        <Select
          label="Material"
          value={e.mesh!.material ?? ''}
          options={[['', 'Independente'], ...p.materials.map((m) => [m.id, m.name] as [string, string])]}
          change={(key) => attach(key, e.id)}
        />
        <Icon title="Criar material da aparência" size={14} icon={Plus} onClick={() => create(e)} />
      </div>
      {linked && (
        <div className="mat-link">
          <MaterialPreview value={linked} image={getImage(linked)} />
          <button onClick={() => open(linked.id)} title="Editar material">
            <PenLine size={12} />
            Editar material
          </button>
          <Icon
            icon={FolderOpen}
            title="Mostrar material no Projeto"
            size={14}
            onClick={() => show(linked.id)}
          />
          <Icon icon={Link2Off} title="Tornar independente" size={14} onClick={() => attach('', e.id)} />
        </div>
      )}
    </div>
  )
  const usage = value ? (counts.get(value.id) ?? empty) : empty
  const error = value && invalid(value.name, value.id)
  const editor = value && (
    <div
      className="inspector material-editor"
      onDragOver={(ev) => {
        if (ev.dataTransfer.types.includes(assetDrag)) ev.preventDefault()
      }}
      onDrop={(ev) => {
        const key = ev.dataTransfer.getData(assetDrag)
        if (!key) return
        ev.stopPropagation()
        ev.preventDefault()
        if (p.assets.some((a) => a.kind === 'image' && a.id === key)) patch({ asset: key })
        else notify('Escolha uma imagem para a textura.', true)
      }}
    >
      <header className="row">
        <Icon
          icon={ArrowLeft}
          title="Voltar ao objeto"
          disabled={dirty}
          onClick={() => setDraft(undefined)}
        />
        <Palette size={15} />
        <strong>Material</strong>
        <div className="grow" />
        <Icon icon={FolderOpen} title="Mostrar material no Projeto" onClick={() => show(value.id)} />
        <Icon icon={Trash2} title="Excluir material" disabled={dirty} onClick={() => remove(value)} />
      </header>
      <div className="mat-preview">
        <MaterialPreview value={value} image={getImage(value)} size={240} />
      </div>
      <div className="mat-fields">
        <label className="stack">
          Nome do material
          <input maxLength={256} value={value.name} onChange={(ev) => patch({ name: ev.target.value })} />
        </label>
        {error && <small className="err">{error}</small>}
        <Color label="Cor" value={value.color} change={(color) => patch({ color })} />
        <Field label="Sem luz">
          <input
            type="checkbox"
            checked={value.unlit}
            onChange={(ev) => patch({ unlit: ev.target.checked })}
          />
        </Field>
        {!value.unlit && (
          <>
            <Color label="Emissão" value={value.emission} change={(emission) => patch({ emission })} />
            <Meter name="Rugosidade" value={value.roughness} set={(roughness) => patch({ roughness })} />
            <Meter name="Metálico" value={value.metalness} set={(metalness) => patch({ metalness })} />
          </>
        )}
        <Meter name="Opacidade" value={value.opacity} set={(opacity) => patch({ opacity })} />
        <VisibleFaces
          value={value.cullFace}
          change={(side) => {
            if (side) patch({ cullFace: side })
            else {
              const automatic = { ...value }
              delete automatic.cullFace
              setDraft((d) => d && { ...d, value: automatic })
            }
          }}
        />
        <Field label="Textura">
          <Select
            label="Textura"
            value={value.asset}
            change={(asset) => patch({ asset })}
            options={[
              ['', 'Nenhuma'],
              ...p.assets.filter((a) => a.kind === 'image').map((a) => [a.id, a.name] as [string, string]),
            ]}
          />
        </Field>
        {!value.unlit && (
          <details
            open={!!value.normalMap || !!value.metalRoughMap || !!value.emissionMap || !!value.occlusionMap}
          >
            <summary>Mapas de superfície</summary>
            {(
              [
                ['normalMap', 'Normais'],
                ['metalRoughMap', 'Metal / rugosidade'],
                ['occlusionMap', 'Oclusão'],
                ['emissionMap', 'Emissão'],
              ] as const
            ).map(([slot, title]) => (
              <Field key={slot} label={title}>
                <Select
                  label={'Mapa de ' + title}
                  value={value[slot] ?? ''}
                  change={(id) => patch({ [slot]: id })}
                  options={[
                    ['', 'Nenhum'],
                    ...p.assets
                      .filter((a) => a.kind === 'image')
                      .map((a) => [a.id, a.name] as [string, string]),
                  ]}
                />
              </Field>
            ))}
            {value.normalMap && (
              <Field label="Força da normal">
                <Num
                  label="Força da normal"
                  value={value.normalScale ?? 1}
                  min={0}
                  max={4}
                  step={0.01}
                  change={(normalScale) => patch({ normalScale })}
                />
              </Field>
            )}
            {value.occlusionMap && (
              <Meter
                name="Força da oclusão"
                value={value.occlusionStrength ?? 1}
                set={(occlusionStrength) => patch({ occlusionStrength })}
              />
            )}
            <small>Oclusão no vermelho, rugosidade no verde e metálico no azul.</small>
          </details>
        )}
        <Field label="Repetição">
          <Num
            label="Repetição"
            value={value.tile}
            min={0.01}
            max={256}
            step={0.1}
            change={(tile) => patch({ tile })}
          />
        </Field>
        <small>Arraste uma imagem do Projeto para usar como textura.</small>
      </div>
      <footer>
        <small>
          {usages(usage)} {usages(usage) === 1 ? 'uso' : 'usos'} · {usageText(usage)}
        </small>
        <div className="row">
          <button className="btn" onClick={() => setDraft(undefined)}>
            Cancelar
          </button>
          <button
            className="btn mat-apply"
            disabled={!dirty || !!error}
            onClick={() => ask({ kind: 'update', value })}
          >
            <Check />
            Aplicar alterações
          </button>
        </div>
      </footer>
    </div>
  )
  const creating = action?.kind === 'new'
  const errorName = creating ? invalid(action.name) : ''
  const affected = action && action.kind !== 'new' ? (counts.get(action.value.id) ?? empty) : empty
  const count = usages(affected)
  const modal = action && (
    <Modal
      title={creating ? 'Criar material' : action.kind === 'delete' ? 'Excluir material' : 'Aplicar material'}
      close={() => ask(undefined)}
      actions={
        <>
          <button className="btn" onClick={() => ask(undefined)}>
            Cancelar
          </button>
          <button
            className={'btn ' + (action.kind === 'delete' ? 'danger' : 'primary')}
            disabled={!!errorName}
            onClick={commit}
          >
            {creating ? 'Criar' : action.kind === 'delete' ? 'Excluir' : 'Aplicar'}
          </button>
        </>
      }
    >
      {creating ? (
        <div className="mat-create">
          <MaterialPreview value={action.mesh} image={getImage(action.mesh)} size={172} />
          <div>
            <label className="stack">
              Nome do material
              <input
                autoFocus
                value={action.name}
                maxLength={256}
                onFocus={(ev) => ev.target.select()}
                onChange={(ev) => ask({ ...action, name: ev.target.value })}
                onKeyDown={(ev) => {
                  if (ev.key === 'Enter' && !errorName) commit()
                }}
              />
            </label>
            {errorName ? (
              <small className="err">{errorName}</small>
            ) : (
              <small>
                {action.target
                  ? 'Usa a aparência atual e liga o material a “' + action.target.name + '”.'
                  : 'O material será aberto no Inspetor.'}
              </small>
            )}
          </div>
        </div>
      ) : (
        <>
          <div className="mat-create">
            <MaterialPreview value={action.value} image={getImage(action.value)} size={160} />
            <div>
              <b>{action.value.name}</b>
              <p>
                {count} {count === 1 ? 'uso' : 'usos'} · {usageText(affected)}
              </p>
            </div>
          </div>
          <p>
            {action.kind === 'delete'
              ? 'Os objetos e prefabs conservarão a aparência atual como valores independentes.'
              : 'Todos os objetos ligados receberão os novos valores. A forma, as sombras e as transformações de cada objeto serão preservadas.'}
          </p>
          <small>Ctrl + Z desfaz a operação inteira.</small>
        </>
      )}
    </Modal>
  )
  return {
    editor,
    slot,
    modal,
    create,
    open,
    remove,
    attach,
    protect,
    initial,
    counts,
    canAssign,
    dirty,
    close: () => setDraft(undefined),
  }
}
export type Materials = ReturnType<typeof useMaterials>
