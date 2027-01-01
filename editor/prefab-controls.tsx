// SPDX-License-Identifier: MIT
import { useMemo, useState } from 'react'
import {
  ArrowDownToLine,
  ArrowUpFromLine,
  BookOpen,
  ChevronRight,
  Ellipsis,
  FolderOpen,
  GitFork,
  Layers,
  Link2Off,
  ListTree,
  Package,
  PackagePlus,
  RefreshCw,
  TriangleAlert,
} from 'lucide-react'
import type { Entity, Prefab, Project, Scene } from '../engine/model'
import type { Entry, Popup } from './menu'
import type { Edit } from './history'
import { Icon, Modal, textError } from './ui'
import type { Notice } from './ui'
import { capturePrefab, instanceList, instanceOf, restorePrefab, unlink } from './prefab-ops'
import type { PrefabPlan } from './prefab-ops'
import { glyph } from './catalog'
import './prefab-controls.css'

interface Options {
  p: Project
  s: Scene
  e?: Entity
  edit: (fn: Edit) => void
  select: (id: string) => void
  locate: (scene: string, id: string) => void
  reveal: () => void
  help: () => void
  notify: Notice
  log: (text: string, err?: boolean) => void
  popup: Popup
}
export interface ProjectPrefabs {
  initial: string
  counts: Map<string, number>
  list: (file: Prefab) => void
  actions: (file: Prefab) => Entry[]
}

const labels = {
  create: ['Salvar como prefab', 'Criar', 'Prefab criado'],
  variant: ['Criar variante independente', 'Criar variante', 'Variante criada'],
  apply: ['Aplicar alterações ao prefab', 'Aplicar', 'Prefab atualizado'],
  revert: ['Reverter instância', 'Reverter', 'Instância restaurada'],
  all: ['Atualizar todas as instâncias', 'Atualizar todas', 'Instâncias atualizadas'],
  detach: ['Desvincular instância', 'Desvincular', 'Instância desvinculada'],
} as const
type Kind = keyof typeof labels
type Request = { kind: Kind; project: Project; plan: PrefabPlan; root?: Entity }
const quantity = (n: number, single: string, many = single + 's') => n + ' ' + (n === 1 ? single : many)
const instanceCount = (n: number) => quantity(n, 'instância')
const duplicate = (p: Project, name: string) =>
  p.prefabs.some((f) => f.name.toLocaleLowerCase() === name.toLocaleLowerCase())
function uniqueName(p: Project, name: string) {
  const base = name.trim().slice(0, 240) || 'Prefab'
  let value = base,
    n = 1
  while (duplicate(p, value)) value = base + ' (' + ++n + ')'
  return value
}

function Confirm({
  request,
  p,
  close,
  commit,
}: {
  request: Request
  p: Project
  close: () => void
  commit: (name: string) => void
}) {
  const { kind, plan, root } = request
  const { file, instances, affectedScenes, removed, added, external } = plan
  const [title, action] = labels[kind]
  const creating = kind === 'create' || kind === 'variant'
  const replacing = kind === 'revert' || kind === 'all'
  const [name, rename] = useState(() =>
    uniqueName(p, kind === 'variant' ? file.name.slice(0, 220) + ' (variante)' : file.name),
  )
  const [approved, accept] = useState(false)
  const error =
    p !== request.project
      ? 'O projeto mudou. Feche esta janela e repita a operação.'
      : creating && duplicate(p, name.trim())
        ? 'Já existe um prefab com esse nome.'
        : ''
  const disabled = !!error || (creating && !name.trim()) || (kind === 'all' && !approved)
  return (
    <Modal
      title={title}
      close={close}
      wide="prefab-dialog"
      actions={
        <>
          <button className="btn" onClick={close}>
            Cancelar
          </button>
          <button
            className={'btn ' + (replacing ? 'danger' : 'primary')}
            disabled={disabled}
            onClick={() => commit(name.trim())}
          >
            {action}
          </button>
        </>
      }
    >
      <div className="prefab-summary">
        <Package size={21} />
        <div>
          <strong>{creating ? root?.name : file.name}</strong>
          <small>
            {kind === 'all'
              ? instanceCount(instances) + ' em ' + quantity(affectedScenes, 'cena')
              : kind === 'detach'
                ? 'Instância · ' + root?.name
                : quantity(file.entities.length, 'objeto') + (creating ? ' na seleção' : ' no prefab')}
          </small>
        </div>
      </div>
      {creating && (
        <label className="stack">
          Nome do prefab
          <input
            autoFocus
            value={name}
            maxLength={256}
            onChange={(ev) => rename(ev.target.value)}
            onFocus={(ev) => ev.currentTarget.select()}
            onKeyDown={(ev) => {
              if (ev.key === 'Enter' && !disabled) {
                ev.preventDefault()
                commit(name.trim())
              }
            }}
          />
        </label>
      )}
      {kind === 'create' && (
        <p>O modelo inclui este objeto e todos os seus filhos. Esta seleção se torna a primeira instância.</p>
      )}
      {kind === 'variant' && (
        <p>
          Esta instância e seus filhos passarão a usar o novo prefab. A variante é independente e o modelo
          original ficará intacto.
        </p>
      )}
      {kind === 'apply' && (
        <p>
          Os componentes e filhos de <b>{root?.name}</b> passam a definir o prefab. As próximas cópias usarão
          esse modelo. As instâncias existentes permanecem como estão até você atualizá-las.
        </p>
      )}
      {kind === 'detach' && (
        <p>
          O objeto e seus filhos continuam nesta cena com os valores atuais. As próximas atualizações do
          prefab não terão efeito sobre eles.
        </p>
      )}
      {replacing && (
        <p>
          Serão mantidos o nome, o pai e a posição de cada raiz. As propriedades dos objetos, inclusive os
          componentes e os filhos, serão restauradas a partir do prefab.
        </p>
      )}
      {(replacing || kind === 'apply') && (
        <div className="prefab-delta">
          <span>{quantity(added, 'filho')} a incluir</span>
          <span>{quantity(removed, 'filho')} a remover</span>
        </div>
      )}
      {external > 0 && (
        <p className="prefab-note">
          {quantity(external, 'referência externa', 'referências externas')}{' '}
          {replacing
            ? 'da cena com destino local. Esses vínculos serão preservados.'
            : 'na seleção. Esses destinos ficam na cena e não são copiados para o modelo.'}
        </p>
      )}
      {plan.legacy && (
        <p>
          Esta versão antiga identifica filhos pelo pai, nome e ordem entre irmãos. Confira os vínculos após a
          operação.
        </p>
      )}
      {replacing && (
        <div className="prefab-warning">
          <TriangleAlert size={17} />
          <span>
            {kind === 'all'
              ? 'Os ajustes locais serão descartados em todas as cenas, inclusive nos filhos.'
              : 'Os ajustes locais desta instância serão descartados, inclusive os filhos adicionados à cena.'}
          </span>
        </div>
      )}
      {kind === 'all' && (
        <label className="prefab-consent">
          <input type="checkbox" checked={approved} onChange={(ev) => accept(ev.currentTarget.checked)} />
          Substituir os ajustes locais de todas as instâncias
        </label>
      )}
      {error ? <p className="err">{error}</p> : <small>Você pode desfazer com Ctrl + Z.</small>}
    </Modal>
  )
}

export function usePrefabs({ p, s, e, edit, select, locate, reveal, help, notify, log, popup }: Options) {
  const [pending, ask] = useState<Request>()
  const [listing, list] = useState<Prefab>()
  const [initial, highlight] = useState('')
  const owner = useMemo(() => instanceOf(s, e), [s, e])
  const source = (o: Entity) => p.prefabs.find((f) => f.id === o.prefab)
  const file = owner && source(owner)
  const counts = useMemo(() => {
    const result = new Map<string, number>()
    if (p.prefabs.length)
      for (const scene of p.scenes)
        for (const o of scene.entities) if (o.prefab) result.set(o.prefab, (result.get(o.prefab) ?? 0) + 1)
    return result
  }, [p.scenes, p.prefabs])
  const show = (key: string) => {
    highlight(key)
    reveal()
  }
  function report(err: unknown) {
    const message = textError(err)
    notify(message, true)
    log(message, true)
  }
  function request(kind: Kind, o?: Entity, model?: Prefab) {
    try {
      if (kind === 'all' && model) {
        ask({ kind, project: p, plan: restorePrefab(p, model) })
        return
      }
      if (!o) return
      const original = source(o)
      let plan: PrefabPlan
      if (kind === 'detach') {
        plan = {
          file: original ?? { id: o.prefab, name: 'Modelo ausente', entities: [] },
          legacy: false,
          scenes: p.scenes.map((scene) => (s === scene ? unlink(s, new Set([o.id])) : scene)),
          affectedScenes: 1,
          instances: 1,
          added: 0,
          removed: 0,
          external: 0,
        }
      } else if (kind === 'revert') {
        if (!original) throw Error('O prefab de origem não foi encontrado.')
        plan = restorePrefab(p, original, { scene: s.id, root: o.id })
      } else {
        if (!o.prefab && instanceOf(s, o))
          throw Error(
            'Esta seleção é filha de um prefab. Mova-a para fora da instância ou desvincule a raiz primeiro.',
          )
        plan = capturePrefab(p, s, o, kind === 'apply')
        if (kind === 'variant' && original) plan.file.name = original.name
      }
      ask({ kind, project: p, plan, root: o })
    } catch (err) {
      report(err)
    }
  }
  function commit(name: string) {
    if (!pending || pending.project !== p) return
    const { kind, plan, root } = pending
    const creating = kind === 'create' || kind === 'variant'
    if (creating) plan.file.name = name
    edit((_, project) => {
      project.scenes = plan.scenes
      if (plan.prefabs) project.prefabs = plan.prefabs
    })
    if (root) select(root.id)
    if (creating) show(plan.file.id)
    const message = labels[kind][2] + ' · ' + plan.file.name
    log(message)
    notify(message)
    ask(undefined)
  }
  function save(key = e?.id) {
    const obj = s.entities.find((o) => o.id === key)
    if (!obj) return
    select(obj.id)
    request(obj.prefab ? 'variant' : 'create', obj)
  }
  function fileActions(model: Prefab): Entry[] {
    const disabled = !counts.get(model.id)
    return [
      { label: 'Localizar instâncias', icon: ListTree, disabled, action: () => list(model) },
      {
        label: 'Atualizar todas as instâncias',
        icon: RefreshCw,
        disabled,
        action: () => request('all', undefined, model),
      },
    ]
  }
  function actions(o: Entity): Entry[] {
    const model = source(o)
    return [
      { label: 'Criar variante independente', icon: GitFork, action: () => save(o.id) },
      ...(model ? fileActions(model) : []),
      { label: 'Desvincular instância', icon: Link2Off, action: () => request('detach', o) },
      '-',
      { label: 'Manual de prefabs', icon: BookOpen, action: help },
    ]
  }
  function menu(o?: Entity): Entry {
    const main = o === e ? owner : instanceOf(s, o)
    if (!main)
      return { label: 'Salvar como prefab', icon: PackagePlus, disabled: !o, action: () => save(o?.id) }
    const model = source(main)
    const commands: Entry[] = []
    if (main.id !== o?.id)
      commands.push({ label: 'Selecionar raiz', icon: Layers, action: () => select(main.id) })
    if (model)
      commands.push(
        { label: 'Mostrar no projeto', icon: FolderOpen, action: () => show(model.id) },
        '-',
        {
          label: 'Aplicar alterações ao prefab',
          icon: ArrowUpFromLine,
          action: () => request('apply', main),
        },
        { label: 'Reverter instância', icon: ArrowDownToLine, action: () => request('revert', main) },
      )
    return { label: 'Prefab', icon: Package, children: [...commands, ...actions(main)] }
  }
  const controls = owner && (
    <div className="prefab-controls">
      <div className="prefab-source">
        <button title="Mostrar prefab no Projeto" disabled={!file} onClick={() => file && show(file.id)}>
          <Package size={15} />
          <span>{file?.name ?? 'Modelo ausente'}</span>
        </button>
        {owner === e ? (
          <Icon
            icon={Ellipsis}
            title="Opções do prefab"
            size={15}
            onClick={(ev) => popup(ev, actions(owner))}
          />
        ) : (
          <button className="prefab-root" onClick={() => select(owner.id)} title={'Selecionar ' + owner.name}>
            Raiz
            <ChevronRight size={13} />
          </button>
        )}
      </div>
      {owner === e &&
        (file ? (
          <div className="prefab-buttons">
            <button title="Aplicar alterações ao prefab" onClick={() => request('apply', owner)}>
              <ArrowUpFromLine size={13} />
              Aplicar
            </button>
            <button title="Reverter instância" onClick={() => request('revert', owner)}>
              <ArrowDownToLine size={13} />
              Reverter
            </button>
            <button title="Criar variante independente" onClick={() => save(owner.id)}>
              <GitFork size={13} />
              Variante
            </button>
          </div>
        ) : (
          <button className="btn" onClick={() => request('detach', owner)}>
            Desvincular
          </button>
        ))}
    </div>
  )
  const modal = pending ? (
    <Confirm request={pending} p={p} close={() => ask(undefined)} commit={commit} />
  ) : listing ? (
    <Modal title="Localizar instâncias" wide="prefab-dialog" close={() => list(undefined)}>
      <div className="prefab-summary">
        <Package size={21} />
        <div>
          <strong>{listing.name}</strong>
          <small>{instanceCount(counts.get(listing.id) ?? 0)}</small>
        </div>
      </div>
      <div className="prefab-locations">
        {instanceList(p, listing.id).map(({ scene, root }) => (
          <button
            key={scene.id + '-' + root.id}
            onClick={() => {
              list(undefined)
              locate(scene.id, root.id)
            }}
          >
            <Layers size={13} />
            <span>{scene.name}</span>
            <ChevronRight size={13} />
            <b>{root.name}</b>
            <small>{root.position.map((n) => +n.toFixed(2)).join(' · ')}</small>
          </button>
        ))}
      </div>
    </Modal>
  ) : null
  const files: ProjectPrefabs = { initial, counts, list, actions: fileActions }
  return { save, menu, controls, files, modal }
}

export function PrefabPreview({ file, p, total }: { file: Prefab; p: Project; total: number }) {
  const item = file.entities.find((o) => o.mesh || o.ui) ?? file.entities[0]
  const Glyph = glyph(item)
  const color = item.mesh?.color ?? item.light?.color ?? item.ui?.color ?? '#89bbe7'
  const asset = item.mesh?.asset || item.ui?.asset
  const image = asset && p.assets.find((a) => a.id === asset && a.kind === 'image')
  return (
    <div className="prefab-art" style={{ '--object-color': color } as React.CSSProperties} aria-hidden="true">
      {image ? <img src={image.data} alt="" loading="lazy" draggable={false} /> : <Glyph />}
      <Package className="prefab-badge" />
      {total > 0 && <span data-total={total} />}
    </div>
  )
}
