// SPDX-License-Identifier: MIT
import { useEffect, useLayoutEffect, useRef, useState } from 'react'
import {
  Box,
  Check,
  ChevronDown,
  ChevronsDown,
  ChevronsUp,
  Columns3,
  EllipsisVertical,
  FolderOpen,
  Gamepad2,
  Layers,
  LayoutPanelLeft,
  Maximize,
  Minimize,
  PanelBottom,
  PanelsTopLeft,
  PanelLeft,
  PanelRight,
  PanelTop,
  Plus,
  RotateCcw,
  Save,
  Settings2,
  SquareSplitHorizontal,
  Trash2,
  X,
} from 'lucide-react'
import { config } from './storage'
import { tabs } from './panels'
import { Icon, Modal } from './ui'
import type { Entry, Popup } from './menu'
import {
  activate,
  arrangePanels,
  closeTab,
  locate,
  moveTab,
  panels,
  preset,
  presetNames,
  resize,
  stacks,
  validTree,
} from './workspace-layout'
import type { Destination, Edge, Handle, Panel, Preset, Rect, Stack, Tree } from './workspace-layout'

export const titles = {
  scene: ['Cena', Box],
  camera: ['Jogo', Gamepad2],
  hierarchy: ['Hierarquia', Layers],
  inspector: ['Inspetor', Settings2],
  ...tabs,
} as const
const edges: Record<Edge, string> = { left: 'Esquerda', right: 'Direita', top: 'Acima', bottom: 'Abaixo' }
const icons = {
  standard: LayoutPanelLeft,
  horizontal: PanelBottom,
  vertical: Columns3,
  code: PanelsTopLeft,
  tall: PanelLeft,
  wide: PanelRight,
  compare: SquareSplitHorizontal,
}
const label = (group: Stack) => titles[group.active][0]
type Layout = { tree: Tree; base: Preset; name?: string; modified?: boolean }
type Saved = Layout & { name: string }
type View = { model: Layout; large?: string; collapsed?: string }
type Outline = { rect: Rect; destination: Destination; description: string; marker?: number }
const create = (base: Preset): Layout => ({ tree: preset(base), base })
const isPreset = (s: unknown): s is Preset => typeof s === 'string' && Object.hasOwn(presetNames, s)
const isLayout = (x: Layout) =>
  !!x && isPreset(x.base) && validTree(x.tree) && (!x.name || typeof x.name === 'string')
const savedKey = 'studio.layouts.v2',
  activeKey = 'studio.active.v2'
function readSaved() {
  const entries = config.read<Saved[]>(savedKey, [])
  return Array.isArray(entries)
    ? entries.filter((x) => isLayout(x) && typeof x.name === 'string' && !!x.name.trim()).slice(0, 24)
    : []
}
function readActive(): View {
  const restored = config.read<Layout | undefined>(activeKey, undefined)
  if (restored && isLayout(restored)) return { model: restored }
  const previous = config.read('studio.preset', 'standard')
  const model = create(isPreset(previous) ? previous : 'standard')
  return { model }
}
function nameOf(model: Layout) {
  return model.name ?? (model.modified ? 'Personalizado' : presetNames[model.base])
}
export const available = (tab: Panel, playing: boolean) =>
  !playing || ['scene', 'camera', 'console', 'stats'].includes(tab)
const changed = (m: Layout, tree: Tree): Layout => ({ ...m, tree, modified: true })
const mark = (g: Stack, key: Panel) => g.active === key
const keyName = (s: string) => s.trim().toLocaleLowerCase('pt-BR')

export function useLayout(playing: boolean, notify: (s: string, err?: boolean) => void) {
  const host = useRef<HTMLDivElement>(null)
  const [view, set] = useState(readActive)
  const [saved, setSaved] = useState(readSaved)
  const [dialog, ask] = useState<'save' | 'remove'>()
  const [name, rename] = useState('')
  const [{ w, h, height }, screen] = useState({ w: innerWidth, h: innerHeight - 81, height: 25 })
  const [drag, preview] = useState<Outline>()
  const [dragging, holding] = useState(false)
  const [focused, focus] = useState('center')
  const previous = useRef<View>(null)
  const ignore = useRef(false)
  const operation = useRef<AbortController>(null)
  const { model, large, collapsed } = view
  const { tree } = model
  const groups = stacks(tree)
  const geometry = arrangePanels(tree, w, h, large, collapsed, height)
  // Uma aba maximizada não destrói o estado de rolagem, seleção e edição das vizinhas.
  const slots = large
    ? arrangePanels(tree, w, h, undefined, collapsed, height).slots.map(
        (s) => geometry.slots.find((v) => v.group.id === s.group.id) ?? s,
      )
    : geometry.slots
  const collapsible = (key: string) =>
    geometry.handles.some((h) => h.branch.axis === 'y' && h.branch.second.id === key)
  const slot = (key: Panel) => geometry.slots.find((g) => mark(g.group, key) && g.group.id !== collapsed)
  const allVisible = geometry.slots.map((g) => g.group.id)
  const largeValid = large && allVisible.includes(large) ? large : undefined
  useLayoutEffect(() => {
    const el = host.current!
    function update() {
      const next = {
        w: el.clientWidth,
        h: el.clientHeight,
        height: parseFloat(getComputedStyle(el).getPropertyValue('--tab-height')) || 25,
      }
      screen((s) => (s.w === next.w && s.h === next.h && s.height === next.height ? s : next))
    }
    update()
    const ro = new ResizeObserver(update)
    ro.observe(el)
    return () => {
      ro.disconnect()
      operation.current?.abort()
    }
  }, [])
  const latest = useRef(model)
  if (!playing) latest.current = model
  useEffect(() => {
    if (playing) return
    const token = setTimeout(() => {
      try {
        config.set(activeKey, latest.current)
      } catch {}
    }, 160)
    return () => clearTimeout(token)
  }, [model, playing])
  useEffect(
    () => () => {
      try {
        config.set(activeKey, latest.current)
      } catch {}
    },
    [],
  )
  function apply(m: Layout) {
    set({ model: m })
    focus(locate(m.tree, 'scene')!.id)
  }
  function show(tab: Panel) {
    set((v) => {
      const tree = activate(v.model.tree, tab)
      const g = locate(tree, tab)!
      return {
        model: { ...v.model, tree },
        large: v.large === g.id ? v.large : undefined,
        collapsed: v.collapsed === g.id ? undefined : v.collapsed,
      }
    })
    focus(locate(tree, tab)?.id ?? '')
  }
  function toggle(id: string) {
    set((v) => ({
      ...v,
      large: v.large === id ? undefined : id,
      collapsed: id === v.collapsed ? undefined : v.collapsed,
    }))
    focus(id)
  }
  function collapse(id: string) {
    set((v) => ({ ...v, collapsed: v.collapsed === id ? undefined : id, large: undefined }))
  }
  function restore() {
    set((v) => ({ ...v, large: undefined, collapsed: undefined }))
  }
  function enterPlay(max: boolean) {
    previous.current = view
    const next = activate(tree, 'camera'),
      group = locate(next, 'camera')!
    set({
      model: { ...model, tree: next },
      large: max || large === group.id ? group.id : undefined,
      collapsed: group.id === collapsed ? undefined : collapsed,
    })
    focus(group.id)
  }
  function exitPlay() {
    const before = previous.current
    if (before) set(before)
    previous.current = null
  }
  function move(key: Panel, dest: Destination) {
    if (playing) return
    const next = moveTab(tree, key, dest)
    if (next === tree) return
    set({ model: changed(model, next) })
    focus(locate(next, key)!.id)
  }
  function close(key: Panel) {
    if (playing || key === 'scene') return
    set({ model: changed(model, closeTab(tree, key)) })
  }
  function markTarget(x: number, y: number, key: Panel): Outline | undefined {
    const origin = host.current!.getBoundingClientRect()
    const px = x - origin.left,
      py = y - origin.top
    const box = geometry.slots.find(
      (b) => px >= b.left && py >= b.top && px < b.left + b.width && py < b.top + b.height,
    )
    if (!box) return
    const { group, left, top, width, height: h } = box
    const rect = { left, top, width, height: h }
    const singles = group.tabs.length === 1 && group.active === key
    if (singles) return
    const destination: Destination = { target: group.id }
    const name = titles[key][0]
    if (py - top < height) {
      const row = host.current!.querySelector('[data-slot="' + group.id + '"] .tab-scroll')
      const items = [...(row?.querySelectorAll<HTMLButtonElement>('[data-panel]') ?? [])]
      const before = items.find((el) => {
        const r = el.getBoundingClientRect()
        return x < r.x + r.width * 0.5
      })
      const last = items.at(-1)
      if (before) destination.before = before.dataset.panel as Panel
      const marker =
        (before?.getBoundingClientRect().left ?? last?.getBoundingClientRect().right ?? x) - origin.left
      return {
        rect,
        destination,
        description: name + ' · Encaixar na barra',
        marker: Math.min(Math.max(marker, left), left + width - 2),
      }
    }
    const l = (px - left) / width,
      t = (py - top - height) / Math.max(h - height, 1)
    const distances: [Edge, number][] = [
      ['left', l],
      ['right', 1 - l],
      ['top', t],
      ['bottom', 1 - t],
    ]
    const [edge, distance] = distances.sort((a, b) => a[1] - b[1])[0]
    const across = edge === 'left' || edge === 'right'
    if (distance < 0.235 && (across ? width > 380 : h > 224)) {
      destination.edge = edge
      if (across) {
        rect.width /= 2
        if (edge === 'right') rect.left += rect.width
      } else {
        rect.height /= 2
        if (edge === 'bottom') rect.top += rect.height
      }
    }
    return {
      rect,
      destination,
      description:
        name + ' · ' + (destination.edge ? edges[destination.edge] : 'Agrupar com ' + label(group)),
    }
  }
  function start(ev: React.PointerEvent<HTMLElement>, key: Panel) {
    if (playing || large || ev.button !== 0) return
    const button = ev.currentTarget
    const { clientX: x, clientY: y, pointerId } = ev
    operation.current?.abort()
    const controller = new AbortController()
    operation.current = controller
    const opts = { signal: controller.signal }
    let active = false
    function end(event?: PointerEvent) {
      controller.abort()
      if (button.hasPointerCapture(pointerId)) button.releasePointerCapture(pointerId)
      if (!active) return
      holding(false)
      preview(undefined)
      ignore.current = true
      setTimeout(() => {
        ignore.current = false
      }, 0)
      if (event) {
        const goal = markTarget(event.clientX, event.clientY, key)
        if (goal) move(key, goal.destination)
      }
    }
    window.addEventListener(
      'pointermove',
      (e) => {
        if (e.pointerId !== pointerId) return
        if (!active && Math.hypot(e.clientX - x, e.clientY - y) < 5) return
        if (!active) {
          button.setPointerCapture(pointerId)
          active = true
          holding(true)
        }
        preview(markTarget(e.clientX, e.clientY, key))
      },
      opts,
    )
    window.addEventListener(
      'pointerup',
      (e) => {
        if (e.pointerId === pointerId) end(e)
      },
      opts,
    )
    window.addEventListener('pointercancel', () => end(), opts)
    window.addEventListener('blur', () => end(), opts)
    window.addEventListener(
      'keydown',
      (e) => {
        if (active) {
          e.preventDefault()
          e.stopImmediatePropagation()
          if (e.key === 'Escape') end()
        }
      },
      { ...opts, capture: true },
    )
  }
  function adjust(handle: Handle, amount?: number) {
    set((v) => ({
      ...v,
      model: changed(v.model, resize(v.model.tree, handle, amount)),
      collapsed: undefined,
    }))
  }
  function separator(handle: Handle) {
    const { branch: b, top, left, width, height, size, min, max } = handle
    const x = b.axis === 'x'
    const name =
      b.id === 'lhs'
        ? 'Largura da hierarquia'
        : b.id === 'rhs'
          ? 'Largura do inspetor'
          : b.id === 'below'
            ? 'Altura do painel inferior'
            : (x ? 'Largura' : 'Altura') + ' de ' + label(stacks(b.first)[0])
    const inverted = ['rhs', 'below'].includes(b.id)
    const measure = (v: number) => (inverted ? handle.length - v : v)
    return (
      <div
        key={b.id}
        className={'split ' + (x ? 'vert' : 'horiz')}
        style={{ top, left, width, height }}
        tabIndex={0}
        role="separator"
        aria-label={name}
        title={name + ' · Clique duas vezes para restaurar'}
        aria-orientation={x ? 'vertical' : 'horizontal'}
        aria-valuenow={measure(size)}
        aria-valuemin={measure(inverted ? max : min)}
        aria-valuemax={measure(inverted ? min : max)}
        onDoubleClick={() => adjust(handle)}
        onKeyDown={(e) => {
          const d = e.shiftKey ? 32 : 8
          if (e.key === 'Home') adjust(handle)
          else if (e.key === (x ? 'ArrowRight' : 'ArrowDown')) adjust(handle, d)
          else if (e.key === (x ? 'ArrowLeft' : 'ArrowUp')) adjust(handle, -d)
          else return
          e.preventDefault()
        }}
        onPointerDown={(e) => {
          if (e.button !== 0) return
          const el = e.currentTarget,
            start = x ? e.clientX : e.clientY
          el.setPointerCapture(e.pointerId)
          el.onpointermove = (evt) => adjust(handle, (x ? evt.clientX : evt.clientY) - start)
          el.onlostpointercapture = () => {
            el.onpointermove = null
            el.onlostpointercapture = null
          }
        }}
      />
    )
  }
  function storeSaved(next: Saved[]) {
    try {
      config.set(savedKey, next)
      setSaved(next)
      return true
    } catch {
      notify('O dispositivo não pôde gravar o layout.', true)
      return false
    }
  }
  const replacing = saved.some((s) => keyName(s.name) === keyName(name))
  const valid =
    !!name.trim() &&
    !Object.values(presetNames).some((n) => keyName(n) === keyName(name)) &&
    keyName(name) !== 'personalizado' &&
    (replacing || saved.length < 24)
  function commit() {
    if (dialog === 'save' && !valid) return
    const next = saved.filter((l) => keyName(l.name) !== keyName(name))
    const item = { tree, base: model.base, name: name.trim() }
    if (!storeSaved(dialog === 'save' ? [...next, item] : next)) return
    if (dialog === 'save') apply(item)
    else if (model.name === name) apply({ ...model, name: undefined, modified: true })
    ask(undefined)
    notify(dialog === 'save' ? 'Layout salvo · ' + name.trim() : 'Layout removido · ' + name.trim())
  }
  const options: Entry[] = (Object.keys(presetNames) as Preset[]).map((k) => ({
    label: presetNames[k],
    icon: icons[k],
    checked: !model.name && model.base === k && !model.modified,
    action: () => apply(create(k)),
  }))
  if (saved.length)
    options.push(
      '-',
      ...saved.map((s) => ({
        label: s.name,
        icon: FolderOpen,
        checked: model.name === s.name,
        action: () => apply(s),
      })),
    )
  options.push(
    '-',
    {
      label: 'Salvar layout…',
      icon: Save,
      action: () => {
        rename(model.name ?? '')
        ask('save')
      },
    },
    {
      label: 'Excluir layout',
      icon: Trash2,
      disabled: !saved.length,
      children: saved.map((s) => ({
        label: s.name,
        action: () => {
          rename(s.name)
          ask('remove')
        },
      })),
    },
    { label: 'Restaurar layout', icon: RotateCcw, action: () => apply(create('standard')) },
  )
  const modal = dialog && (
    <Modal
      title={dialog === 'save' ? 'Salvar layout' : 'Excluir layout'}
      close={() => ask(undefined)}
      actions={
        <>
          <button className="btn" onClick={() => ask(undefined)}>
            Cancelar
          </button>
          <button
            className={'btn ' + (dialog === 'save' ? 'primary' : 'danger')}
            disabled={dialog === 'save' && !valid}
            onClick={commit}
          >
            {dialog === 'remove' ? 'Excluir' : replacing ? 'Substituir' : 'Salvar'}
          </button>
        </>
      }
    >
      {dialog === 'remove' ? (
        <>Remover “{name}” da lista de layouts deste dispositivo?</>
      ) : (
        <label className="stack">
          Nome do layout
          <input
            autoFocus
            placeholder="Meu espaço"
            value={name}
            maxLength={34}
            onFocus={(e) => e.target.select()}
            onChange={(e) => rename(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter' && valid && !replacing) commit()
            }}
          />
          <small>
            {!valid && name.trim()
              ? saved.length >= 24
                ? 'Exclua um layout antes de salvar outro.'
                : 'Escolha um nome diferente dos layouts internos.'
              : replacing
                ? 'O layout salvo com esse nome será substituído.'
                : 'Guarda abas, painéis e tamanhos neste dispositivo.'}
          </small>
        </label>
      )}
    </Modal>
  )
  return {
    host,
    groups,
    tree,
    show,
    toggle,
    restore,
    large: largeValid,
    collapsed,
    collapse,
    close,
    move,
    start,
    ignore,
    focused,
    focus,
    modal,
    options,
    enterPlay,
    exitPlay,
    slot,
    slots,
    collapsible,
    height,
    splitters: geometry.handles.map(separator),
    label: nameOf(model),
    key: model.base,
    guide: dragging && (
      <div className="tab-shield">
        {drag && (
          <>
            <div className="tab-target" style={drag.rect}>
              <span>{drag.description}</span>
            </div>
            {drag.marker !== undefined && <i style={{ left: drag.marker, top: drag.rect.top, height }} />}
          </>
        )}
      </div>
    ),
  }
}
type LayoutControls = ReturnType<typeof useLayout>
export function TabBar({
  group,
  layout,
  playing,
  errors,
  popup,
  activate: open,
  children,
  more = [],
}: {
  group: Stack
  layout: LayoutControls
  playing: boolean
  errors: number
  popup: Popup
  activate: (key: Panel) => void
  children?: React.ReactNode
  more?: Entry[]
}) {
  const scroller = useRef<HTMLDivElement>(null)
  const [overflow, update] = useState(false)
  const { id, active } = group
  const isLarge = layout.large === id,
    small = layout.collapsed === id
  const lower = !['scene', 'camera', 'hierarchy', 'inspector'].includes(active)
  const canCollapse = layout.collapsible(id) && lower

  useLayoutEffect(() => {
    const el = scroller.current!
    const adjust = () => {
      const selected = el.querySelector<HTMLButtonElement>('.on')
      if (!selected) return
      const left = selected.offsetLeft
      if (left < el.scrollLeft) el.scrollLeft = left
      else if (left + selected.offsetWidth > el.clientWidth + el.scrollLeft)
        el.scrollLeft = left + selected.offsetWidth - el.clientWidth
      update(el.scrollWidth > el.clientWidth + 1)
    }
    adjust()
    const observer = new ResizeObserver(adjust)
    observer.observe(el)
    const wheel = (ev: WheelEvent) => {
      if (el.scrollWidth > el.clientWidth) {
        ev.preventDefault()
        el.scrollLeft += ev.deltaY || ev.deltaX
      }
    }
    el.addEventListener('wheel', wheel, { passive: false })
    return () => {
      observer.disconnect()
      el.removeEventListener('wheel', wheel)
    }
  }, [group])
  function entries(key: Panel): Entry[] {
    const options: Entry[] = [
      {
        label: isLarge ? 'Restaurar painéis' : 'Maximizar painel',
        icon: isLarge ? Minimize : Maximize,
        shortcut: 'Shift+Espaço',
        action: () => {
          open(key)
          layout.toggle(id)
        },
      },
      {
        label: 'Adicionar aba',
        icon: Plus,
        disabled: playing,
        children: panels
          .filter((k) => !group.tabs.includes(k))
          .map((k) => ({
            label: titles[k][0],
            icon: titles[k][1],
            action: () => layout.move(k, { target: id }),
          })),
      },
      {
        label: 'Mover para',
        icon: PanelTop,
        disabled: playing || layout.groups.length < 2,
        children: layout.groups
          .filter((g) => g.id !== id)
          .map((g) => ({
            label: label(g),
            icon: titles[g.active][1],
            action: () => layout.move(key, { target: g.id }),
          })),
      },
      {
        label: 'Dividir painel',
        icon: SquareSplitHorizontal,
        disabled: playing || group.tabs.length === 1,
        children: (Object.keys(edges) as Edge[]).map((edge) => ({
          label: edges[edge],
          icon: { left: PanelLeft, right: PanelRight, top: PanelTop, bottom: PanelBottom }[edge],
          action: () => layout.move(key, { target: id, edge }),
        })),
      },
      { label: 'Fechar aba', icon: X, disabled: playing || key === 'scene', action: () => layout.close(key) },
    ]
    if (more.length && active === key && !playing) options.unshift(...more, '-')
    return options
  }
  return (
    <header className="work-header" onContextMenu={(ev) => popup(ev, entries(active))}>
      <div className="tab-scroll" ref={scroller}>
        {group.tabs.map((k) => {
          const [text, Glyph] = titles[k]
          return (
            <button
              key={k}
              title={text}
              aria-label={text}
              aria-pressed={active === k && !small}
              className={'work-tab' + (active === k ? ' on' : '')}
              data-panel={k}
              disabled={!available(k, playing)}
              onPointerDown={(ev) => layout.start(ev, k)}
              onContextMenu={(ev) => popup(ev, entries(k))}
              onClick={() => {
                if (!layout.ignore.current) open(k)
              }}
              onDoubleClick={() => layout.toggle(id)}
              onAuxClick={(ev) => {
                if (ev.button === 1 && !playing) layout.close(k)
              }}
              onKeyDown={(ev) => {
                if (ev.key === 'ArrowLeft' || ev.key === 'ArrowRight') {
                  const list = group.tabs.filter((k) => available(k, playing))
                  const n =
                    list[(list.indexOf(k) + (ev.key === 'ArrowRight' ? 1 : -1) + list.length) % list.length]
                  open(n)
                  scroller.current
                    ?.querySelector<HTMLButtonElement>('[data-panel="' + n + '"]')
                    ?.focus({ preventScroll: true })
                  ev.preventDefault()
                }
              }}
            >
              <Glyph size={14} />
              <span>{text}</span>
              {k === 'console' && !!errors && <span className="red-dot" />}
            </button>
          )
        })}
      </div>
      {overflow && (
        <Icon
          title="Listar abas do painel"
          icon={ChevronDown}
          size={14}
          onClick={(ev) =>
            popup(
              ev,
              group.tabs.map((k) => ({
                label: titles[k][0],
                icon: k === active ? Check : titles[k][1],
                disabled: !available(k, playing),
                action: () => open(k),
              })),
            )
          }
        />
      )}
      <div className="grow" />
      {children}
      {canCollapse && !isLarge && (
        <Icon
          title={small ? 'Expandir painel' : 'Recolher painel'}
          size={14}
          icon={small ? ChevronsUp : ChevronsDown}
          onClick={() => layout.collapse(id)}
        />
      )}
      {(lower || active === 'scene' || active === 'camera' || isLarge) && (
        <Icon
          title={
            lower
              ? isLarge
                ? 'Restaurar painel inferior'
                : 'Ampliar painel inferior'
              : isLarge
                ? 'Restaurar painéis'
                : 'Ampliar área'
          }
          size={13}
          icon={isLarge ? Minimize : Maximize}
          onClick={() => layout.toggle(id)}
        />
      )}
      <Icon
        icon={EllipsisVertical}
        title={'Menu da aba ' + label(group)}
        size={15}
        onClick={(ev) => popup(ev, entries(active))}
      />
    </header>
  )
}
