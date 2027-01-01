import { useLayoutEffect, useRef, useState } from 'react'
import { Check, ChevronDown, Funnel, Search, Tag, X } from 'lucide-react'
import { tagKey, tagsFor, type HubTags } from './hub-tags'
import type { Summary } from './storage'

export const noFilters = { query: '', mode: '', favorites: false, tag: null as string | null }
type Filters = typeof noFilters
export type Picker = { anchor: HTMLButtonElement; kind: 'all' | 'tags' | 'project'; labels?: string[] }
export type FilterControls = {
  filters: Filters
  change: (patch: Partial<Filters>) => void
  picker?: Picker
  show: (picker?: Picker) => void
}

const normalized = (text: string) =>
  text.normalize('NFD').replace(/\p{M}/gu, '').toLocaleLowerCase('pt-BR').trim()
const hasTag = (a: string | null, b: string) => a !== null && tagKey(a) === tagKey(b)
const tagLabel = (s: string) => (s ? '#' + s : 'Sem etiquetas')

// A busca aceita prefixos sem acentos. O clique em #Ação seleciona só essa etiqueta.
export function projectMatcher(filters: Filters, tags: HubTags, favorites: string[]) {
  const term = normalized(filters.query)
  const { mode, tag } = filters
  const stars = new Set(favorites)
  return (project: Summary) => {
    if ((mode && mode !== project.mode) || (filters.favorites && !stars.has(project.id))) return false
    const labels = tagsFor(tags, project.id)
    if (tag !== null && (tag === '' ? labels.length > 0 : !labels.some((s) => hasTag(tag, s)))) return false
    if (term.startsWith('#')) return labels.some((s) => normalized(s).startsWith(term.slice(1)))
    return (
      !term || normalized(project.name).includes(term) || labels.some((s) => normalized(s).includes(term))
    )
  }
}

export function tagIndex(projects: Summary[], tags: HubTags) {
  const counts = new Map<string, { name: string; count: number }>()
  let untagged = 0
  for (const p of projects) {
    const labels = tagsFor(tags, p.id)
    if (!labels.length) untagged++
    for (const name of labels) {
      const key = tagKey(name)
      const found = counts.get(key)
      if (found) found.count++
      else counts.set(key, { name, count: 1 })
    }
  }
  const all = [...counts.values()].sort((a, b) => a.name.localeCompare(b.name, 'pt-BR', { numeric: true }))
  const popular = [...all].sort((a, b) => b.count - a.count).slice(0, 5)
  if (untagged && popular.length < 5) popular.push({ name: '', count: untagged })
  return { all, popular, untagged }
}
type Index = ReturnType<typeof tagIndex>

export function TagNavigation({ index, controls }: { index: Index; controls: FilterControls }) {
  const { filters, change, show, picker } = controls
  if (!index.all.length) return null
  return (
    <nav className="tag-navigation" aria-label="Etiquetas dos projetos">
      <button
        className="tag-heading"
        aria-label="Ver todas as etiquetas"
        aria-haspopup="dialog"
        aria-expanded={picker?.kind === 'tags'}
        onClick={(e) => show({ kind: 'tags', anchor: e.currentTarget })}
      >
        Etiquetas <ChevronDown size={15} />
      </button>
      {index.popular.map(({ name, count }) => {
        const active = hasTag(filters.tag, name)
        return (
          <button
            key={name}
            title={tagLabel(name)}
            aria-label={'Filtrar projetos por ' + tagLabel(name)}
            aria-pressed={active}
            onClick={() => change({ tag: active ? null : name })}
          >
            <Tag size={15} />
            <span>{name || 'Sem etiquetas'}</span>
            <small>{count}</small>
          </button>
        )
      })}
    </nav>
  )
}

export function ProjectTags({
  labels,
  controls,
  grid,
}: {
  labels: string[]
  controls: FilterControls
  grid: boolean
}) {
  const { filters, change, show, picker } = controls
  if (!labels.length) return null
  const visible = grid ? 1 : 2
  const selected = labels.find((tag) => hasTag(filters.tag, tag))
  const sorted =
    selected && labels.indexOf(selected) >= visible
      ? [selected, ...labels.filter((t) => t !== selected)]
      : labels
  return (
    <div className="project-tags">
      {sorted.slice(0, visible).map((tag) => (
        <button
          key={tag}
          title={'#' + tag}
          aria-label={'Filtrar por #' + tag}
          aria-pressed={selected === tag}
          onClick={() => change({ tag: selected === tag ? null : tag })}
        >
          <span>#{tag}</span>
        </button>
      ))}
      {labels.length > visible && (
        <button
          className="tag-more"
          title="Ver etiquetas do projeto"
          aria-label="Ver etiquetas do projeto"
          aria-haspopup="dialog"
          aria-expanded={picker?.labels === labels}
          onClick={(e) => show({ kind: 'project', labels, anchor: e.currentTarget })}
        >
          +{labels.length - visible}
        </button>
      )}
    </div>
  )
}

export function FilterButton({ controls }: { controls: FilterControls }) {
  const { filters, show, picker } = controls
  return (
    <button
      className="btn hub-filter"
      aria-label="Filtrar"
      title="Filtrar por tipo e etiqueta"
      aria-haspopup="dialog"
      aria-expanded={picker?.kind === 'all'}
      data-filtered={!!filters.mode || filters.tag !== null}
      onClick={(e) => show({ kind: 'all', anchor: e.currentTarget })}
    >
      <Funnel />
      <span>{filters.mode || 'Filtrar'}</span>
      <ChevronDown />
    </button>
  )
}

export function ActiveFilters({
  controls,
  count,
  total,
}: {
  controls: FilterControls
  count: number
  total: number
}) {
  const { filters, change } = controls
  const chip = (name: string, reset: Partial<Filters>) => (
    <button
      aria-label={'Remover filtro ' + name}
      title={'Remover filtro ' + name}
      onClick={() => change(reset)}
    >
      <span>{name}</span>
      <X size={13} />
    </button>
  )
  return (
    <div className="active-filters">
      <span role="status">
        {count} de {total}
      </span>
      {filters.favorites && chip('Favoritos', { favorites: false })}
      {filters.mode && chip(filters.mode, { mode: '' })}
      {filters.tag !== null && chip(tagLabel(filters.tag), { tag: null })}
      <button className="link" onClick={() => change(noFilters)}>
        Limpar tudo
      </button>
    </div>
  )
}

export function FilterPopup({
  index,
  controls,
  picker,
}: {
  index: Index
  controls: FilterControls
  picker: Picker
}) {
  const { anchor, kind, labels } = picker
  const { show, change, filters } = controls
  const panel = useRef<HTMLDivElement>(null)
  const [query, search] = useState('')
  const list = labels ? labels.map((name) => ({ name, count: 0 })) : index.all
  const term = normalized(query)
  function close(focus: boolean) {
    show()
    if (focus) anchor.focus({ preventScroll: true })
  }
  useLayoutEffect(() => {
    const popup = panel.current!
    const position = () => {
      const r = anchor.getBoundingClientRect()
      const below = innerHeight - r.bottom - 10
      const above = r.top - 10
      const up = below < 325 && above > below
      popup.style.left = Math.max(6, Math.min(innerWidth - popup.offsetWidth - 6, r.left)) + 'px'
      popup.style.maxHeight = Math.min(410, up ? above : below) + 'px'
      popup.style.top = up ? 'auto' : r.bottom + 4 + 'px'
      popup.style.bottom = up ? innerHeight - r.top + 4 + 'px' : 'auto'
    }
    position()
    const initial =
      popup.querySelector('input') ||
      popup.querySelector<HTMLElement>('button[aria-pressed="true"]') ||
      popup.querySelector('button')
    initial?.focus({ preventScroll: true })
    initial?.scrollIntoView({ block: 'nearest' })
    const outside = (e: Event) => {
      if (!popup.contains(e.target as Node) && !anchor.contains(e.target as Node)) close(false)
    }
    const events = new AbortController()
    const opts = { signal: events.signal, capture: true }
    window.addEventListener('pointerdown', outside, opts)
    window.addEventListener('focusin', outside, opts)
    window.addEventListener('resize', position, opts)
    window.addEventListener('scroll', outside, opts)
    return () => events.abort()
  }, [anchor])
  function apply(next: Partial<Filters>) {
    close(true)
    change(next)
  }
  function navigate(e: React.KeyboardEvent) {
    if (e.key === 'Escape') close(true)
    else if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      const choices = [...panel.current!.querySelectorAll<HTMLElement>('button,input')]
      const next = choices.indexOf(document.activeElement as HTMLElement) + (e.key === 'ArrowDown' ? 1 : -1)
      choices[(next + choices.length) % choices.length]?.focus()
    } else return
    e.preventDefault()
  }
  const row = (name: string | null, count?: number) => {
    const active = name === null ? filters.tag === null : hasTag(filters.tag, name)
    const title = name === null ? 'Todas as etiquetas' : tagLabel(name)
    return (
      <button
        key={name === null ? 'all' : '#' + name}
        aria-label={title}
        aria-pressed={active}
        title={title}
        onClick={() => apply({ tag: active ? null : name })}
      >
        <Check size={15} />
        <span>{title}</span>
        {!!count && <small>{count}</small>}
      </button>
    )
  }
  const matches = list.filter(({ name }) => normalized(name).includes(term.replace(/^#/, '')))
  return (
    <div
      ref={panel}
      className="hub-filter-popup"
      role="dialog"
      aria-label={kind === 'all' ? 'Filtros de projeto' : 'Escolher etiqueta'}
      onKeyDown={navigate}
    >
      {kind === 'all' && (
        <>
          <h3>Tipo de projeto</h3>
          <div className="filter-modes">
            {['', '2D', '3D'].map((mode) => (
              <button
                key={mode}
                aria-pressed={mode === filters.mode}
                onClick={() => apply({ mode: mode === filters.mode ? '' : mode })}
              >
                {mode || 'Todos'}
              </button>
            ))}
          </div>
        </>
      )}
      <h3>{labels ? 'Etiquetas do projeto' : 'Etiquetas'}</h3>
      {list.length > 6 && (
        <div className="search">
          <Search size={14} />
          <input
            placeholder="Buscar etiqueta"
            aria-label="Buscar etiqueta"
            value={query}
            onChange={(e) => search(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter' && matches.length) apply({ tag: matches[0].name })
            }}
          />
        </div>
      )}
      {!term && row(null)}
      {!term && !labels && row('', index.untagged)}
      {matches.map(({ name, count }) => row(name, count))}
      {term && !matches.length && <p role="status">Nenhuma etiqueta encontrada</p>}
    </div>
  )
}
