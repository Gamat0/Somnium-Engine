// SPDX-License-Identifier: MIT
import { useLayoutEffect, useRef, useState } from 'react'
import { ChevronDown, ChevronsDownUp, ChevronsUpDown, CodeXml, Link2, Plus, Search, Unlink2, X } from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import type { Component, Entity, Project, Vec } from '../engine/model'
import type { Scripts } from './csharp'
import { componentNames } from './catalog'
import { Icon, Num } from './ui'

const clamp = (n: number) => Math.min(1e6, Math.max(-1e6, n))
const round = (n: number) => Math.round(n * 1e6) / 1e6
export function scaleAxes<T extends number[]>(base: T, index: number, value: number): T {
  const largest = Math.max(...base.map(Math.abs))
  const peak = clamp((value / base[index]) * largest)
  return base.map((n) => round((n / largest) * peak)) as T
}

// A seção recolhida desmonta seus campos. A corrente e a proporção de cada
// objeto pertencem à seleção, para que a aparência do botão acompanhe a edição.
export function useScaleLink(members: Entity[]) {
  const [ratios, setRatios] = useState<Map<string, Vec>>()
  function reference(o: Entity, axis: number) {
    const base = ratios?.get(o.id)
    if (!base) return
    // Evite acumular erros de arredondamento ao passar por escalas pequenas.
    // Um ajuste externo (por exemplo, Desfazer) pode ter mudado a proporção.
    if (!o.scale[axis]) return base
    const expected = scaleAxes(base, axis, o.scale[axis])
    return expected.every((n, i) => Math.abs(n - o.scale[i]) <= 1e-6) ? base : o.scale
  }
  return {
    active: !!ratios,
    blocked: !ratios && members.some((o) => o.scale.includes(0)),
    toggle: () => setRatios(ratios ? undefined : new Map(members.map((o) => [o.id, [...o.scale] as Vec]))),
    reference,
    first: (axis: number) => reference(members[0], axis),
  }
}

type AxisRange = { min: number; max: number }
const formatRange = new Intl.NumberFormat('pt-BR', { maximumSignificantDigits: 12 })

export function InspectorVector<T extends number[]>({
  value,
  label,
  change,
  previewDrag,
  title,
  scale,
  step = 0.01,
  min = -1e6,
  max = 1e6,
  ranges,
}: {
  value: T
  label: string
  change: (v: T, dragged?: boolean, index?: number) => void
  previewDrag?: (v: T | undefined, index: number) => void
  ranges?: (index?: number, delta?: number) => AxisRange[]
  title?: string
  scale?: ReturnType<typeof useScaleLink>
  step?: number
  min?: number
  max?: number
}) {
  const [preview, show] = useState<{ values: T; axis: number }>()
  const control = useRef<AbortController | null>(null)
  useLayoutEffect(() => () => control.current?.abort(), [])
  const limit = (n: number) => Math.min(max, Math.max(min, n))
  function next(index: number, n: number) {
    const values = [...value] as T
    const base = scale?.first(index)
    if (base) return scaleAxes([...base], index, n) as T
    values[index] = limit(n)
    return values
  }
  function drag(ev: React.PointerEvent<HTMLElement>, index: number) {
    if (ev.button !== 0 || control.current) return
    ev.preventDefault()
    const el: HTMLElement = ev.currentTarget,
      id = ev.pointerId
    el.focus({ preventScroll: true })
    el.setPointerCapture(id)
    const listeners = new AbortController()
    control.current = listeners
    // O mesmo sinal limpa a prévia se o campo desmontar no meio do gesto.
    listeners.signal.addEventListener('abort', () => previewDrag?.(undefined, index), { once: true })
    const opts = { signal: listeners.signal, capture: true }
    let last = ev.clientX,
      current = value[index],
      result = value
    const finish = (commit: boolean) => {
      listeners.abort()
      control.current = null
      if (el.hasPointerCapture(id)) el.releasePointerCapture(id)
      show(undefined)
      if (commit && result.some((v, i) => v !== value[i])) change(result, true, index)
    }
    // Se o gesto for cancelado, não há edição nem entrada vazia em Desfazer.
    el.addEventListener(
      'pointermove',
      (event) => {
        if (event.pointerId !== id) return
        const delta = (event.clientX - last) * step * (event.shiftKey ? 0.1 : event.ctrlKey ? 10 : 1)
        last = event.clientX
        current = limit(current + delta)
        result = next(index, round(current))
        show({ values: result, axis: index })
        previewDrag?.(result, index)
      },
      opts,
    )
    el.addEventListener(
      'pointerup',
      (event) => {
        if (event.pointerId === id) finish(true)
      },
      opts,
    )
    el.addEventListener('lostpointercapture', () => finish(false), opts)
    el.addEventListener('pointercancel', () => finish(false), opts)
    window.addEventListener('blur', () => finish(false), opts)
    window.addEventListener(
      'keydown',
      (event) => {
        if (event.key === 'Escape') {
          event.preventDefault()
          event.stopPropagation()
          finish(false)
        }
      },
      opts,
    )
  }
  const hint = 'Arraste para ajustar · Shift para precisão · Ctrl para acelerar · Esc para cancelar'
  const limits = ranges?.(preview?.axis, preview && preview.values[preview.axis] - value[preview.axis])
  const summaries = limits?.map(({ min, max }, i) =>
    min === max
      ? ''
      : label +
        ' ' +
        'XYZ'[i] +
        ' · Valores diferentes de ' +
        formatRange.format(min) +
        ' a ' +
        formatRange.format(max),
  )
  return (
    <div className="field vector" title={title}>
      <span className="vector-name">
        <span>{label}</span>
        {scale && (
          <Icon
            icon={scale.active ? Link2 : Unlink2}
            size={13}
            title={
              scale.active
                ? 'Desvincular escala'
                : scale.blocked
                  ? 'Ajuste os eixos zerados antes de vincular'
                  : 'Vincular escala proporcional'
            }
            aria-pressed={scale.active}
            active={scale.active}
            disabled={scale.blocked}
            onClick={scale.toggle}
          />
        )}
      </span>
      <div
        className={preview ? 'scrubbing' : ''}
        style={{ gridTemplateColumns: 'repeat(' + value.length + ',minmax(0,1fr))' }}
      >
        {(preview?.values ?? value).map((n, i) => (
          <div
            key={i}
            className={'axis axis' + i + (summaries?.[i] ? ' mixed-axis' : '')}
            title={summaries?.[i] || undefined}
          >
            <b
              tabIndex={-1}
              title={summaries?.[i] ? summaries[i] + ' · ' + hint : hint}
              onPointerDown={(ev) => drag(ev, i)}
            >
              {'XYZ'[i]}
            </b>
            <Num
              label={label + ' ' + 'XYZ'[i]}
              value={n}
              min={min}
              max={max}
              mixed={!!summaries?.[i]}
              change={(x) => {
                if (summaries?.[i] || value[i] !== x) change(next(i, x), false, i)
              }}
            />
          </div>
        ))}
      </div>
      {preview && summaries?.[preview.axis] && (
        <small role="status" className="mixed-preview">
          {summaries[preview.axis]}
        </small>
      )}
    </div>
  )
}

const keywords: Partial<Record<Component, string>> = {
  mesh: 'forma malha renderizador material renderer',
  collider: 'sensor rigidbody trigger collider corpo malha meshcollider junta dobradiça hinge motor atrito',
  controller: 'personagem player movimento',
  sound: 'som audio source',
  rules: 'regra lógica',
  animator: 'animador animator',
  agent: 'agente caminho',
  ui: 'botão texto hud',
  tiles: 'tilemap grade',
  light: 'iluminação',
  behavior: 'comportamento',
}
const normalize = (s: string) => s.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase()

const aliases = new Map(
  Object.entries(componentNames).map(([key, [name]]) => [name, key + ' ' + (keywords[key as Component] ?? '')]),
)
aliases.set('Transformação', 'transform position rotation scale posição rotação escala')

// O filtro só muda a visibilidade das seções já montadas. Os índices dos
// scripts e o estado de cada componente permanecem intactos durante a busca.
export function ComponentFilter() {
  const input = useRef<HTMLInputElement>(null)
  const filtering = useRef(false)
  const [text, setText] = useState('')
  const [count, setCount] = useState(0)
  const query = text.trim()
  const sections = () =>
    input.current!.closest('.property-inspector')!.querySelectorAll<HTMLElement>(':scope > .fold')
  useLayoutEffect(() => {
    if (!query && !filtering.current) return
    filtering.current = Boolean(query)
    const terms = normalize(query).split(/\s+/)
    let visible = 0
    for (const section of sections()) {
      const title = section.querySelector('header > button:first-child')?.textContent?.trim() ?? ''
      const search = normalize(title + ' ' + (aliases.get(title) ?? ''))
      const show = terms.every((term) => search.includes(term))
      if (section.hidden !== !show) section.hidden = !show
      if (show) visible++
    }
    setCount(visible)
  })
  function clear() {
    setText('')
    input.current?.focus()
  }
  function expand(open: boolean) {
    for (const section of sections()) {
      if (!section.hidden)
        section.querySelector<HTMLButtonElement>('header > button[aria-expanded="' + !open + '"]')?.click()
    }
  }
  return (
    <>
      <div className="component-filter">
        <div className="search">
          <Search size={13} />
          <input
            ref={input}
            aria-label="Filtrar componentes"
            placeholder="Filtrar componentes"
            value={text}
            onChange={(event) => setText(event.target.value)}
            onKeyDown={(event) => {
              if (event.nativeEvent.isComposing) return
              if (event.key === 'Escape') clear()
              else if (event.key === 'Enter' || event.key === 'ArrowDown') {
                for (const section of sections()) {
                  if (section.hidden) continue
                  section.querySelector<HTMLButtonElement>('header > button')?.focus()
                  break
                }
              } else return
              event.preventDefault()
              event.stopPropagation()
            }}
          />
          {query && <small aria-live="polite">{count}</small>}
          {text && <Icon icon={X} title="Limpar filtro de componentes" size={13} onClick={clear} />}
        </div>
        <Icon icon={ChevronsUpDown} title="Expandir componentes visíveis" size={14} onClick={() => expand(true)} />
        <Icon icon={ChevronsDownUp} title="Recolher componentes visíveis" size={14} onClick={() => expand(false)} />
      </div>
      {query && !count && <p className="hint" role="status">Nenhum componente encontrado.</p>}
    </>
  )
}

type Choice = { name: string; icon: LucideIcon; group: string; run: () => void; extra?: string }
export function ComponentPicker({
  cs,
  e,
  members,
  p,
  keys,
  add,
}: {
  cs?: Scripts
  e: Entity
  members?: Entity[]
  p: Project
  keys: Component[]
  add: (key: Component) => void
}) {
  const [open, toggle] = useState(false)
  const [search, filter] = useState('')
  const [index, select] = useState(0)
  const anchor = useRef<HTMLButtonElement>(null)
  const pane = useRef<HTMLDivElement>(null)
  const input = useRef<HTMLInputElement>(null)
  const choices: Choice[] = []
  if (open) {
    const target = members?.map((o) => o.id) ?? e.id
    if (cs) choices.push({ name: 'Novo script C#', icon: CodeXml, group: 'C#', run: () => cs.create(target) })
    for (const key of keys) {
      if (
        (members ?? [e]).every((o) => !!o[key]) ||
        ((members ?? [e]).some((o) => o.parent) && ['controller', 'agent', 'collider'].includes(key))
      )
        continue
      const [name, icon] = componentNames[key]
      choices.push({
        name,
        icon,
        group: 'Componentes',
        extra: key + ' ' + (keywords[key] ?? ''),
        run: () => add(key),
      })
    }
    if (cs)
      for (const f of p.scripts)
        choices.push({ name: f.name, icon: CodeXml, group: 'Scripts C#', run: () => cs.attach(f.id, target) })
  }
  const words = normalize(search.trim()).split(/\s+/)
  const list = choices.filter((v) =>
    words.every((word) => normalize(v.name + ' ' + v.group + ' ' + (v.extra ?? '')).includes(word)),
  )
  const close = (focus: boolean) => {
    toggle(false)
    if (focus) anchor.current?.focus({ preventScroll: true })
  }
  useLayoutEffect(() => {
    if (!open) return
    const node = pane.current!,
      button = anchor.current!
    const position = () => {
      const r = button.getBoundingClientRect()
      const below = innerHeight - r.bottom - 8,
        above = r.top - 8
      const up = below < 300 && above > below
      const width = Math.min(innerWidth - 12, Math.max(250, r.width))
      Object.assign(node.style, {
        width: width + 'px',
        left: Math.max(6, Math.min(innerWidth - width - 6, r.right - width)) + 'px',
        top: up ? 'auto' : r.bottom + 3 + 'px',
        bottom: up ? innerHeight - r.top + 3 + 'px' : 'auto',
        maxHeight: Math.min(364, up ? above : below) + 'px',
      })
    }
    node.showPopover()
    position()
    input.current?.focus({ preventScroll: true })
    const events = new AbortController(),
      opts = { signal: events.signal, capture: true }
    window.addEventListener(
      'pointerdown',
      (ev) => {
        if (!node.contains(ev.target as Node) && !button.contains(ev.target as Node)) close(false)
      },
      opts,
    )
    window.addEventListener('blur', () => close(false), { signal: events.signal })
    window.addEventListener('resize', position, opts)
    button.closest('.inspector')?.addEventListener('scroll', position, opts)
    return () => {
      events.abort()
      if (node.isConnected) node.hidePopover()
    }
  }, [open])
  useLayoutEffect(() => {
    if (open) pane.current?.querySelector('.chosen')?.scrollIntoView({ block: 'nearest' })
  }, [index, search, open])
  function choose(entry?: Choice) {
    if (!entry) return
    close(true)
    entry.run()
  }
  function navigate(ev: React.KeyboardEvent) {
    if (ev.key === 'Escape' || ev.key === 'Tab') close(true)
    else if (ev.key === 'Enter') choose(list[index])
    else if (ev.key === 'ArrowUp' || ev.key === 'ArrowDown') {
      if (list.length) select((index + list.length + (ev.key === 'ArrowUp' ? -1 : 1)) % list.length)
    } else return
    ev.stopPropagation()
    ev.preventDefault()
  }
  return (
    <div className="attach">
      <button
        ref={anchor}
        className="btn sub-btn"
        aria-expanded={open}
        aria-haspopup="dialog"
        onClick={() => {
          filter('')
          select(0)
          toggle(!open)
        }}
      >
        <Plus />
        Adicionar componente
        <ChevronDown />
      </button>
      {open && (
        <div
          className="component-picker"
          role="dialog"
          aria-label="Adicionar componente"
          popover="manual"
          ref={pane}
          onKeyDown={navigate}
        >
          <label>
            <Search size={14} />
            <input
              ref={input}
              type="search"
              aria-label="Buscar componente"
              placeholder="Buscar componente"
              value={search}
              onChange={(ev) => {
                filter(ev.target.value)
                select(0)
              }}
            />
          </label>
          <div className="options">
            {list.map(({ icon: Glyph, group, name }, i) => (
              <div key={group + name}>
                {group !== list[i - 1]?.group && <small>{group}</small>}
                <button
                  type="button"
                  tabIndex={-1}
                  className={i === index ? 'chosen' : ''}
                  onMouseMove={() => select(i)}
                  onClick={() => choose(list[i])}
                >
                  <Glyph />
                  <span>{name}</span>
                </button>
              </div>
            ))}
            {!list.length && <p>Nenhum componente disponível.</p>}
          </div>
        </div>
      )}
    </div>
  )
}
