// SPDX-License-Identifier: MIT
import { useLayoutEffect, useMemo, useRef, useState } from 'react'
import {
  ArrowRight,
  Box,
  CodeXml,
  Command,
  CornerDownLeft,
  FileMusic,
  FolderSearch,
  Image,
  Layers,
  Package,
  Palette,
  Search,
  SquareMousePointer,
} from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import type { Project, Scene } from '../engine/model'
import { glyph } from './catalog'
import { componentTerms, objectTypes, parseFilter, matchesTerms } from './browser-search'
import type { Entry } from './menu'
import type { FolderKey } from './project-browser'
import { Modal } from './ui'

type Result = {
  label: string
  hint: string
  icon: LucideIcon
  group: Group
  path?: string
  keywords?: string[]
  shortcut?: string
  action: () => void
  reveal?: () => void
  tags?: string[]
  components?: string[]
}
const groups = { all: 'Tudo', entity: 'Objetos', asset: 'Projeto', command: 'Comandos' }
type Group = keyof typeof groups
type Options = {
  p: Project
  scene: Scene
  menus: Record<string, Entry[]>
  close: () => void
  inspect: (scene: string, key: string) => void
  showFile: (folder: FolderKey, id: string, open: boolean) => void
}
const strip = (s: string) =>
  s
    .toLocaleLowerCase('pt-BR')
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
const icons: Record<string, LucideIcon> = {
  model: Box,
  image: Image,
  audio: FileMusic,
  scenes: Layers,
  prefabs: Package,
  scripts: CodeXml,
  materials: Palette,
}
const kinds: Record<string, string> = {
  image: 'Imagem',
  model: 'Modelo 3D',
  audio: 'Áudio',
  scripts: 'Script C#',
  scenes: 'Cena',
  prefabs: 'Prefab',
  materials: 'Material',
}
function index({ p, scene, menus, inspect, showFile }: Options) {
  const out: Result[] = []
  function commands(path: string, entries: Entry[]) {
    for (const x of entries) {
      if (x === '-' || x.disabled || x.label === 'Buscar em tudo…') continue
      if (x.children) commands(path + ' / ' + x.label, x.children)
      else if (x.action)
        out.push({
          label: x.label,
          hint: path,
          icon: x.icon ?? Command,
          shortcut: x.shortcut,
          group: 'command',
          action: x.action,
        })
    }
  }
  for (const [name, items] of Object.entries(menus)) commands(name, items)
  for (const folder of ['scenes', 'scripts', 'materials', 'prefabs', 'assets'] as const) {
    for (const f of p[folder]) {
      const key = 'kind' in f ? f.kind : folder
      const open = folder === 'scripts' || folder === 'scenes'
      out.push({
        label: f.name,
        group: 'asset',
        icon: icons[key] ?? Package,
        hint: kinds[key] ?? 'Arquivo',
        keywords: folder === 'scripts' ? ['C#', 'script'] : [key],
        action: () => showFile(folder, f.id, open),
        reveal: open ? () => showFile(folder, f.id, false) : undefined,
      })
    }
  }
  const files = new Map(p.scripts.map((s) => [s.id, s.name]))
  for (const sc of [scene, ...p.scenes.filter((s) => s.id !== scene.id)]) {
    const parents = new Map(sc.entities.map((o) => [o.id, o.name]))
    for (const o of sc.entities) {
      const parent = parents.get(o.parent)
      out.push({
        label: o.name,
        hint: sc.name + (parent ? ' / ' + parent : ''),
        icon: glyph(o),
        group: 'entity',
        tags: [o.tag],
        components: componentTerms(o, files),
        keywords: objectTypes(o),
        action: () => inspect(sc.id, o.id),
      })
    }
  }
  return out
}
export function GlobalSearch(props: Options) {
  const [scope, select] = useState<Group>('all')
  const [text, search] = useState('')
  const [current, move] = useState(0)
  const input = useRef<HTMLInputElement>(null)
  const list = useRef<HTMLDivElement>(null)
  const entries = useMemo(() => index(props), [props.p, props.scene, props.menus])
  const query = text.trim()
  const group = query.startsWith('>') ? 'command' : scope
  const filter = strip((query.startsWith('>') ? query.slice(1) : query).trim())
  const results = useMemo(() => {
    const terms = parseFilter(filter)
    const rows = entries.filter(
      (r) =>
        (group === 'all' || group === r.group) &&
        matchesTerms(terms, {
          name: r.label + ' ' + r.hint,
          type: [groups[r.group], r.hint, ...(r.keywords ?? [])],
          tags: r.tags,
          components: r.components,
        }),
    )
    if (!filter) return rows
    function order(r: Result) {
      const name = strip(r.label)
      return name === filter
        ? 0
        : name.startsWith(filter)
          ? 1
          : name.includes(filter)
            ? 2
            : r.group === 'entity'
              ? 3
              : 4
    }
    return rows.sort((a, b) => order(a) - order(b))
  }, [entries, group, filter])
  const shown = results.slice(0, 120)
  const item = shown[current]
  useLayoutEffect(() => {
    list.current?.querySelector('[aria-selected="true"]')?.scrollIntoView({ block: 'nearest' })
  }, [current, text, scope])
  function run(r: Result, reveal = false) {
    props.close()
    ;(reveal && r.reveal ? r.reveal : r.action)()
  }
  function change(group: Group) {
    select(group)
    move(0)
    input.current?.focus()
    if (text.trimStart().startsWith('>')) search(text.trimStart().slice(1))
  }
  return (
    <Modal title="Busca global" wide="global-search" close={props.close}>
      <div className="finder-box">
        <Search size={16} />
        <input
          autoFocus
          ref={input}
          role="combobox"
          aria-expanded="true"
          aria-controls="search-results"
          aria-autocomplete="list"
          aria-activedescendant={item ? 'match-' + current : undefined}
          aria-label="Buscar em tudo"
          value={text}
          placeholder="Objetos, arquivos ou > comando"
          onChange={(ev) => {
            search(ev.target.value)
            move(0)
          }}
          onKeyDown={(ev) => {
            const n = shown.length
            if (ev.key === 'Enter' && item) run(item, ev.shiftKey)
            else if (ev.key === 'ArrowUp' && n) move((current + n - 1) % n)
            else if (ev.key === 'ArrowDown' && n) move((current + 1) % n)
            else if (ev.key === 'PageDown' && n) move(Math.min(n - 1, current + 8))
            else if (ev.key === 'PageUp') move(Math.max(0, current - 8))
            else if (ev.key === 'Tab') {
              const keys = Object.keys(groups) as Group[]
              change(keys[(keys.indexOf(group) + (ev.shiftKey ? 3 : 1)) % keys.length])
            } else return
            ev.preventDefault()
          }}
        />
        <kbd>Esc</kbd>
      </div>
      <div className="finder-scopes">
        {(Object.keys(groups) as Group[]).map((k) => (
          <button key={k} aria-pressed={group === k} onClick={() => change(k)}>
            {groups[k]}
          </button>
        ))}
        <div className="grow" />
        <small>
          {shown.length < results.length ? '120 de ' : ''}
          {results.length} {results.length === 1 ? 'item' : 'itens'}
        </small>
      </div>
      <div
        className="finder-items"
        role="listbox"
        id="search-results"
        ref={list}
        aria-label="Resultados da busca"
      >
        {shown.map((r, i) => (
          <button
            key={i}
            title={r.hint + ' / ' + r.label}
            type="button"
            role="option"
            aria-selected={i === current}
            id={'match-' + i}
            onMouseMove={() => move(i)}
            onMouseDown={(ev) => ev.preventDefault()}
            onClick={(ev) => run(r, ev.shiftKey)}
          >
            <r.icon size={15} />
            <span>{r.label}</span>
            <span className="search-path">{r.hint}</span>
            <div className="grow" />
            {r.shortcut ? (
              <kbd>{r.shortcut}</kbd>
            ) : r.group === 'entity' ? (
              <SquareMousePointer size={13} />
            ) : r.group === 'asset' ? (
              <FolderSearch size={13} />
            ) : (
              <ArrowRight size={12} />
            )}
          </button>
        ))}
        {!item && <p className="hint">Nenhum resultado. Experimente um nome, t:Cubo ou tag:player.</p>}
      </div>
      <div className="finder-help">
        <kbd>↑ ↓</kbd> Navegar <kbd>Tab</kbd> Categoria <div className="grow" />
        {item?.reveal && (
          <>
            <kbd>Shift + Enter</kbd> Mostrar no Projeto
          </>
        )}
        <CornerDownLeft size={13} />
        {item?.group === 'entity' ? 'Enquadrar' : item?.group === 'command' ? 'Executar' : 'Abrir'}
      </div>
    </Modal>
  )
}
