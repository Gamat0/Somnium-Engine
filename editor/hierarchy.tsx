// SPDX-License-Identifier: MIT
import { Fragment, useEffect, useMemo, useRef, useState } from 'react'
import {
  ChevronDown,
  ChevronRight,
  ChevronsDownUp,
  ChevronsUpDown,
  Copy,
  EllipsisVertical,
  Eye,
  EyeOff,
  Power,
  ListFilter,
  Tags,
  Layers,
  Lock,
  Plus,
  Search,
  Trash2,
  Unlock,
  X,
} from 'lucide-react'
import type { Entity, Prefab, Scene, Project } from '../engine/model'
import { componentNames, glyph, shapeNames } from './catalog'
import { componentTerms, objectTypes, parseFilter, matchesTerms, token } from './browser-search'
import './browsers.css'
import { Icon } from './ui'
import { materialDrag } from './material-controls'
import { assetDrag, hierarchyDrag, scriptDrag } from './hierarchy-ops'
import type { Placement } from './hierarchy-ops'
import type { PickMode } from './selection'
import type { Entry, Popup } from './menu'

type TreeProps = {
  header?: React.ReactNode
  hidden?: ReadonlySet<string>
  toggleHidden?: (id: string) => void
  revealAll?: () => void
  scripts?: Project['scripts']
  scene: Scene
  prefabs: Prefab[]
  selected?: Entity
  selection: ReadonlySet<string>
  select: (id: string, mode?: PickMode) => void
  create: () => void
  focus: () => void
  dirty: boolean
  change: (id: string, patch: Partial<Entity>) => void
  remove: () => void
  copy: () => void
  reparent: (id: string, target: string, where: Placement) => void
  context: (ev: React.MouseEvent, e?: Entity) => void
  use: (id: string) => void
  material: (key: string, id: string) => void
  attach: (script: string, target: string) => void
  renaming: string
  endRename: () => void
  popup: Popup
}
const shown = new Set<string>()
const rowAt = (event: React.DragEvent) => {
  const row = (event.target as HTMLElement).closest<HTMLElement>('[data-entity]')
  const id = row?.dataset.entity ?? ''
  const y = row ? event.clientY - row.getBoundingClientRect().top : 0
  const where: Placement = row && y < 5 ? 'before' : row && y > row.offsetHeight - 5 ? 'after' : 'inside'
  return { id, where }
}
export function Hierarchy({
  header,
  hidden = shown,
  toggleHidden,
  revealAll,
  scripts,
  scene: s,
  prefabs,
  selected: e,
  selection,
  select,
  create,
  focus,
  change,
  remove,
  copy,
  reparent,
  context,
  use,
  material,
  attach,
  renaming,
  endRename,
  popup,
  dirty,
}: TreeProps) {
  const [text, set] = useState('')
  const [hide, root] = useState(false)
  const names = useMemo(() => new Map(prefabs.map((f) => [f.id, f.name])), [prefabs])
  const parents = useMemo(() => new Set(s.entities.map((o) => o.parent).filter(Boolean)), [s.entities])
  const [collapsed, fold] = useState(parents)
  const [landing, mark] = useState<{ id: string; where: Placement }>()
  const active = useRef<HTMLDivElement>(null)
  const search = useRef<HTMLInputElement>(null)
  const tree = useRef<HTMLDivElement>(null)
  const query = text.trim()
  const terms = useMemo(() => parseFilter(query), [query])
  const sources = useMemo(() => new Map(scripts?.map((f) => [f.id, f.name])), [scripts])
  const state = useMemo(() => {
    const objects = new Map(s.entities.map((o) => [o.id, o]))
    const info = new Map<string, { inactive: boolean; hidden: boolean; inherited: boolean }>()
    function visit(o: Entity): { inactive: boolean; hidden: boolean; inherited: boolean } {
      const existing = info.get(o.id)
      if (existing) return existing
      const parent = objects.get(o.parent)
      const inherited = parent ? visit(parent) : undefined
      const result = {
        inactive: !o.active || !!inherited?.inactive,
        hidden: hidden.has(o.id) || !!inherited?.hidden,
        inherited: !!inherited?.hidden,
      }
      info.set(o.id, result)
      return result
    }
    s.entities.forEach(visit)
    return info
  }, [s.entities, hidden])
  const map = useMemo(() => {
    const groups = new Map<string, Entity[]>()
    for (const o of s.entities) {
      if (query) {
        const status = state.get(o.id)!
        if (
          !matchesTerms(terms, {
            name: o.name + ' ' + (names.get(o.prefab) ?? ''),
            tags: [o.tag],
            components: componentTerms(o, sources),
            type: objectTypes(o),
            states: [
              status.inactive ? 'inativo' : 'ativo',
              status.hidden ? 'oculto' : 'visível',
              o.locked ? 'bloqueado' : 'livre',
            ],
          })
        )
          continue
      }
      const key = query ? '' : o.parent
      if (!groups.has(key)) groups.set(key, [])
      groups.get(key)!.push(o)
    }
    return groups
  }, [s.entities, query, names, state, terms, sources])
  useEffect(() => {
    if (!e) return
    root(false)
    if (query && !map.get('')?.some((o) => o.id === e.id)) set('')
    if (e.parent)
      fold((old) => {
        const next = new Set(old)
        for (let id = e.parent; id; id = s.entities.find((o) => o.id === id)?.parent ?? '') next.delete(id)
        return next
      })
    const frame = requestAnimationFrame(() => active.current?.scrollIntoView({ block: 'nearest' }))
    return () => cancelAnimationFrame(frame)
  }, [e?.id, e?.parent, renaming])
  function toggle(id: string, descendants = false) {
    const next = new Set(collapsed),
      open = next.has(id)
    function branch(key: string) {
      if (open) next.delete(key)
      else next.add(key)
      if (descendants) map.get(key)?.forEach((child) => branch(child.id))
    }
    branch(id)
    fold(next)
  }
  function toggleScene(all: boolean) {
    root(!hide)
    if (all) fold(hide ? new Set() : parents)
  }
  function foldAll(collapse: boolean) {
    root(false)
    fold(collapse ? parents : new Set())
  }
  function clearSearch() {
    set('')
    root(false)
    search.current?.focus()
  }
  const visibleIds = () =>
    Array.from(tree.current!.querySelectorAll<HTMLElement>('[data-entity]'), (el) => el.dataset.entity!)
  function pick(ev: React.MouseEvent, id: string) {
    select(id, { toggle: ev.ctrlKey || ev.metaKey, range: ev.shiftKey ? visibleIds() : undefined })
  }
  function navigate(ev: React.KeyboardEvent) {
    if (ev.target instanceof HTMLInputElement) return
    if (ev.ctrlKey || ev.metaKey) {
      if (ev.key.toLowerCase() === 'a' && !ev.shiftKey && !ev.altKey) {
        ev.preventDefault()
        ev.stopPropagation()
        select('', { all: true, range: visibleIds() })
      }
      return
    }
    const keys = visibleIds()
    const choose = (id: string) => select(id, ev.shiftKey && id ? { range: keys } : undefined)
    const index = keys.indexOf(e?.id ?? '')
    if (
      ![
        'ArrowDown',
        'ArrowUp',
        'Home',
        'End',
        'PageDown',
        'PageUp',
        'ArrowRight',
        'ArrowLeft',
        'Enter',
      ].includes(ev.key)
    )
      return
    if (ev.key === 'Enter' && (ev.target as HTMLElement).closest('button:not(.node)')) return
    const page = Math.max(1, Math.floor(tree.current!.clientHeight / 20) - 1)
    if (ev.key === 'PageDown') choose(keys[Math.min(keys.length - 1, index + page)] ?? '')
    else if (ev.key === 'PageUp') choose(keys[Math.max(0, index - page)] ?? '')
    else if (ev.key === 'Enter' && e) focus()
    else if (ev.key === 'ArrowDown' && hide) root(false)
    else if (ev.key === 'ArrowDown') choose(keys[Math.min(keys.length - 1, index + 1)] ?? '')
    else if (ev.key === 'ArrowUp') choose(keys[index - 1] ?? '')
    else if (ev.key === 'Home') choose(keys[0] ?? '')
    else if (ev.key === 'End') choose(keys.at(-1) ?? '')
    else if (ev.key === 'ArrowRight') {
      if (!e || hide) {
        root(false)
        if (ev.altKey) fold(new Set())
      } else if (collapsed.has(e.id)) toggle(e.id, ev.altKey)
      else if (map.has(e.id)) select(map.get(e.id)![0].id)
    } else if (ev.key === 'ArrowLeft') {
      if (!e) {
        root(true)
        if (ev.altKey) fold(parents)
      } else if (!collapsed.has(e.id) && map.has(e.id)) toggle(e.id, ev.altKey)
      else select(e.parent)
    } else return
    tree.current?.focus({ preventScroll: true })
    ev.stopPropagation()
    ev.preventDefault()
  }
  function drag(ev: React.DragEvent) {
    const types = ev.dataTransfer.types
    if (!types.some((t) => [assetDrag, hierarchyDrag, scriptDrag, materialDrag].includes(t))) return
    const at = rowAt(ev)
    if ((types.includes(scriptDrag) || types.includes(materialDrag)) && !at.id) return
    ev.preventDefault()
    ev.dataTransfer.dropEffect = types.includes(hierarchyDrag) ? 'move' : 'copy'
    if (!types.includes(hierarchyDrag)) at.where = 'inside'
    if (at.id !== landing?.id || at.where !== landing?.where) mark(at)
  }
  function dropped(ev: React.DragEvent) {
    mark(undefined)
    const data = ev.dataTransfer,
      source = data.getData(hierarchyDrag),
      script = data.getData(scriptDrag),
      file = data.getData(assetDrag)
    const mat = data.getData(materialDrag)
    if (!source && !script && !file && !mat) return
    ev.preventDefault()
    ev.stopPropagation()
    const { id, where } = rowAt(ev)
    if (source) {
      if (query) set('')
      reparent(source, id, where)
    }
    if (script && id) {
      select(id)
      attach(script, id)
    }
    if (mat && id) material(mat, id)
    if (file) use(file)
  }
  function nodes(parent: string, depth = 0): React.ReactNode {
    if (depth > 64) return null
    return map.get(parent)?.map((o) => {
      const Glyph = glyph(o),
        current = o.id === e?.id,
        children = map.has(o.id),
        open = !collapsed.has(o.id)
      const kind = o.prefab
        ? 'prefab'
        : o.light
          ? 'light'
          : o.camera
            ? 'cam'
            : o.controller
              ? 'control'
              : o.ui
                ? 'interface'
                : o.mesh?.shape === 'sprite'
                  ? 'sprite'
                  : ''
      const renamingNow = renaming === o.id
      const status = state.get(o.id)!
      const local = hidden.has(o.id)
      return (
        <Fragment key={o.id}>
          <div
            className={
              'tree-row' +
              (selection.has(o.id) ? ' current' : '') +
              (current && selection.size > 1 ? ' primary' : '') +
              (status.inactive ? ' inactive' : '') +
              (status.hidden ? ' scene-hidden' : '') +
              (landing?.id === o.id ? ' drag-' + landing.where : '')
            }
            data-entity={o.id}
            data-prefab={o.prefab || undefined}
            ref={current ? active : null}
            style={{ minWidth: 126 + depth * 13 }}
            onClick={(ev) => {
              if (ev.target === ev.currentTarget) pick(ev, o.id)
            }}
            onContextMenu={(ev) => context(ev, o)}
            draggable={!renamingNow}
            onDragStart={(ev) => {
              ev.dataTransfer.setData(hierarchyDrag, o.id)
              ev.dataTransfer.effectAllowed = 'copyMove'
            }}
            onDragEnd={() => mark(undefined)}
          >
            {toggleHidden && (
              <Icon
                size={13}
                className={
                  'tree-eye' + (status.hidden ? '' : ' reveal') + (status.inherited ? ' inherited' : '')
                }
                icon={status.hidden ? EyeOff : Eye}
                title={status.inherited ? 'Oculto pelo pai' : local ? 'Mostrar na cena' : 'Ocultar na cena'}
                disabled={status.inherited}
                aria-pressed={local}
                onClick={() => toggleHidden(o.id)}
              />
            )}
            {depth > 0 && <span className="tree-guides" aria-hidden="true" style={{ width: depth * 13 }} />}
            {children ? (
              <Icon
                size={13}
                icon={open ? ChevronDown : ChevronRight}
                title={open ? 'Recolher filhos' : 'Expandir filhos'}
                aria-expanded={open}
                onClick={(ev) => toggle(o.id, ev.altKey)}
              />
            ) : (
              <span className="gap" />
            )}
            {renamingNow ? (
              <input
                autoFocus
                className="node-rename"
                aria-label="Renomear objeto"
                maxLength={100}
                defaultValue={o.name}
                onFocus={(ev) => ev.currentTarget.select()}
                onBlur={(ev) => {
                  const name = ev.currentTarget.value.trim()
                  if (name && name !== o.name) change(o.id, { name })
                  endRename()
                }}
                onKeyDown={(ev) => {
                  if (ev.key === 'Escape') {
                    ev.currentTarget.value = o.name
                    ev.currentTarget.blur()
                    tree.current?.focus()
                    ev.stopPropagation()
                  }
                  if (ev.key === 'Enter' && !ev.nativeEvent.isComposing) {
                    ev.currentTarget.blur()
                    tree.current?.focus()
                  }
                }}
              />
            ) : (
              <button
                className={'node ' + kind}
                title={[
                  o.name,
                  o.prefab ? 'Instância de ' + (names.get(o.prefab) ?? 'modelo ausente') : '',
                  o.tag ? 'Tag ' + o.tag : '',
                  status.inactive ? 'Inativo no jogo' : '',
                  status.hidden ? 'Oculto na cena' : '',
                ]
                  .filter(Boolean)
                  .join(' · ')}
                aria-pressed={selection.has(o.id)}
                aria-keyshortcuts="F F2"
                onClick={(ev) => pick(ev, o.id)}
                onDoubleClick={focus}
              >
                <Glyph size={14} />
                <span>{o.name}</span>
              </button>
            )}
            {!renamingNow && (
              <>
                <Icon
                  title={o.locked ? 'Desbloquear seleção' : 'Bloquear na cena'}
                  icon={o.locked ? Lock : Unlock}
                  size={12}
                  aria-pressed={o.locked}
                  className={o.locked ? 'tree-locked' : 'reveal'}
                  onClick={() => change(o.id, { locked: !o.locked })}
                />
                <Icon
                  title={o.active ? 'Desativar' : 'Ativar'}
                  icon={Power}
                  aria-pressed={o.active}
                  size={13}
                  className={o.active ? 'reveal' : 'power-off'}
                  onClick={() => change(o.id, { active: !o.active })}
                />
              </>
            )}
          </div>
          {children && open && nodes(o.id, depth + 1)}
        </Fragment>
      )
    })
  }
  function addFilter(field: string, value: string) {
    const t = token(field, value)
    set((old) => (old.trim() + ' ' + t + ' ').trimStart())
    root(false)
    requestAnimationFrame(() => search.current?.focus())
  }
  function filters(): Entry[] {
    const choices = (field: string, values: string[]) =>
      [...new Set(values.filter(Boolean))]
        .sort((a, b) => a.localeCompare(b, 'pt-BR'))
        .map((label) => ({ label, action: () => addFilter(field, label) }))
    const components = [
      ...Object.entries(componentNames)
        .filter(([k]) => s.entities.some((o) => o[k as keyof Entity]))
        .map(([, v]) => v[0]),
      ...s.entities.flatMap((o) => o.components?.map((c) => sources.get(c.script) ?? '') ?? []),
    ]
    const tags = choices(
      'tag',
      s.entities.map((o) => o.tag),
    )
    const types = choices('t', [
      ...s.entities.map((o) => (o.mesh ? shapeNames[o.mesh.shape][0] : '')),
      'Prefab',
      'C#',
      'Câmera',
      'Luz',
      'Interface',
      'Vazio',
    ])
    return [
      { label: 'Tipo', icon: Layers, children: types },
      { label: 'Componente', disabled: !components.length, children: choices('c', components) },
      { label: 'Tag', icon: Tags, disabled: !tags.length, children: tags },
      {
        label: 'Estado',
        children: choices('estado', [
          'Ativo',
          'Inativo',
          'Bloqueado',
          ...(toggleHidden ? ['Oculto', 'Visível'] : []),
        ]),
      },
      '-',
      { label: 'Limpar filtros', disabled: !query, action: clearSearch },
    ]
  }
  const count = query ? (map.get('')?.length ?? 0) : s.entities.length
  const collapsedAll =
    hide || (collapsed.size >= parents.size && [...parents].every((id) => collapsed.has(id)))
  const options: Entry[] = [
    { label: 'Mostrar todos na cena', icon: Eye, disabled: !hidden.size || !revealAll, action: revealAll },
    { label: 'Buscar objetos', icon: Search, shortcut: 'Ctrl+F', action: () => search.current?.select() },
    {
      label: 'Expandir tudo',
      icon: ChevronsUpDown,
      action: () => foldAll(false),
    },
    {
      label: 'Recolher tudo',
      icon: ChevronsDownUp,
      action: () => foldAll(true),
    },
  ]
  return (
    <div className="hierarchy panel">
      {header ?? (
        <header className="panel-header">
          <span className="pane-title">
            <Layers size={14} />
            Hierarquia
          </span>
          <div className="grow" />
          <Icon
            icon={EllipsisVertical}
            size={15}
            title="Opções da hierarquia"
            onClick={(ev) => popup(ev, options)}
          />
        </header>
      )}
      <div className="tree-tools">
        <Icon icon={Plus} title="Adicionar objeto (Ctrl + Shift + A)" aria-keyshortcuts="Control+Shift+A" onClick={create} />
        <div className="tree-search search" data-filtering={!!query}>
          <Search size={13} />
          <input
            ref={search}
            title="Exemplos • t:Cubo c:Eventos tag:player estado:oculto"
            placeholder="Buscar objetos"
            aria-label="Buscar objetos"
            aria-keyshortcuts="Control+F"
            value={text}
            onChange={(ev) => {
              set(ev.target.value)
              root(false)
            }}
            onKeyDown={(ev) => {
              if (ev.nativeEvent.isComposing) return
              if (ev.key === 'Escape') {
                set('')
                root(false)
                tree.current?.focus({ preventScroll: true })
                ev.stopPropagation()
              }
              const results = map.get('')
              if (results && ['Enter', 'ArrowDown', 'ArrowUp'].includes(ev.key)) {
                ev.preventDefault()
                ev.stopPropagation()
                select((ev.key === 'ArrowUp' ? results.at(-1)! : results[0]).id)
                tree.current?.focus()
              }
            }}
          />
          {text && <Icon title="Limpar" size={13} icon={X} onClick={clearSearch} />}
          <Icon
            title="Filtros da hierarquia"
            aria-haspopup="menu"
            size={13}
            icon={ListFilter}
            active={terms.some((t) => t.field)}
            onClick={(ev) => popup(ev, filters())}
          />
        </div>
        {header && (
          <Icon
            title="Opções da hierarquia"
            size={14}
            icon={EllipsisVertical}
            onClick={(ev) => popup(ev, options)}
          />
        )}
      </div>
      <div
        className="tree"
        tabIndex={0}
        aria-label="Objetos da cena"
        ref={tree}
        onKeyDown={navigate}
        onMouseDown={(ev) => {
          if (ev.target === ev.currentTarget) select('')
        }}
        onContextMenu={(ev) => context(ev)}
        onDragOver={drag}
        onDrop={dropped}
        onDragLeave={(ev) => {
          if (!ev.currentTarget.contains(ev.relatedTarget as Node | null)) mark(undefined)
        }}
      >
        <div className={'scene-row' + (!e ? ' selected' : '') + (landing?.id === '' ? ' drag-inside' : '')}>
          <Icon
            icon={hide ? ChevronRight : ChevronDown}
            size={13}
            title={hide ? 'Expandir cena' : 'Recolher cena'}
            aria-expanded={!hide}
            onClick={(ev) => toggleScene(ev.altKey)}
          />
          <button title={s.name} onClick={() => select('')}>
            <Layers size={14} />
            <b>{s.name}</b>
            {dirty && <i title="Alterações pendentes">*</i>}
          </button>
          {query ? (
            <small className="tree-count" role="status">{count} / {s.entities.length}</small>
          ) : parents.size > 0 && (
            <Icon
              title={collapsedAll ? 'Expandir todos os ramos' : 'Recolher todos os ramos'}
              icon={collapsedAll ? ChevronsUpDown : ChevronsDownUp}
              size={14}
              onClick={() => foldAll(!collapsedAll)}
            />
          )}
        </div>
        {!hide && nodes('')}
        {query && !map.size && (
          <div className="tree-empty">
            <p>Nenhum objeto encontrado.</p>
            <button className="link" onClick={clearSearch}>Limpar busca</button>
          </div>
        )}
      </div>
      <footer>
        <span>
          {selection.size > 1
            ? selection.size + ' selecionados'
            : s.entities.length + (s.entities.length === 1 ? ' objeto' : ' objetos')}
        </span>
        <div className="grow" />
        {!!hidden.size && revealAll && (
          <button
            className="show-hidden"
            aria-label="Mostrar todos na cena"
            title="Mostrar todos na cena"
            onClick={revealAll}
          >
            <EyeOff size={12} />
            {hidden.size}
          </button>
        )}
        <Icon title="Duplicar (Ctrl + D)" size={13} icon={Copy} disabled={!e} onClick={copy} />
        <Icon title="Excluir (Del)" size={13} icon={Trash2} disabled={!e} onClick={remove} />
      </footer>
    </div>
  )
}
