// SPDX-License-Identifier: MIT
import { useLayoutEffect, useRef, useState } from 'react'
import type { KeyboardEvent, PointerEvent, ReactNode } from 'react'
import { ChevronDown, GripHorizontal, GripVertical, PanelsTopLeft, RotateCcw } from 'lucide-react'
import type { Entry, Popup } from './menu'
import './scene-overlays.css'

type Side = 'left' | 'top' | 'right' | 'bottom' | 'free'
interface Placement {
  side: Side
  horizontal: boolean
  x: number
  y: number
}
const key = 'somnium.scene.overlays.v1'
const defaults = {
  toolbar: true,
  handles: true,
  markers: true,
  orientation: true,
  preview: true,
  outline: true,
  place: { side: 'left', horizontal: false, x: 0, y: 0 } as Placement,
}
type Settings = typeof defaults
const clamp = (n: number) => Math.max(0, Math.min(n, 1))
const sides = { left: 'Esquerda', top: 'Topo', right: 'Direita', bottom: 'Base', free: 'Flutuante' }
function load(): Settings {
  const result = { ...defaults }
  try {
    const saved = JSON.parse(localStorage.getItem(key) ?? '{}')
    for (const id of Object.keys(defaults) as (keyof Settings)[]) {
      if (id !== 'place' && typeof saved[id] === 'boolean') result[id] = saved[id]
    }
    const p = saved.place
    if (p && Object.hasOwn(sides, p.side) && Number.isFinite(p.x) && Number.isFinite(p.y)) {
      result.place = { side: p.side, horizontal: !!p.horizontal, x: clamp(p.x), y: clamp(p.y) }
    }
  } catch {}
  return result
}

export function useSceneOverlays(popup: Popup) {
  const [state, set] = useState(load)
  const change = (patch: Partial<Settings>) => {
    const next = { ...state, ...patch }
    set(next)
    try {
      localStorage.setItem(key, JSON.stringify(next))
    } catch {}
  }
  const place = (place: Placement) => change({ place, toolbar: true })
  const item = (label: string, k: Exclude<keyof Settings, 'place'>) => ({
    label,
    checked: state[k],
    action: () => change({ [k]: !state[k] }),
  })
  const menu: Entry[] = [
    item('Barra de ferramentas', 'toolbar'),
    {
      label: 'Encaixar barra',
      children: (Object.keys(sides) as Side[]).map((side) => ({
        label: sides[side],
        checked: state.place.side === side,
        action: () =>
          place({
            side,
            horizontal: side === 'free' ? state.place.horizontal : side === 'top' || side === 'bottom',
            x: side === 'free' ? 0.5 : 0,
            y: side === 'free' ? 0.5 : side === 'right' ? 0.5 : 0,
          }),
      })),
    },
    {
      label: 'Barra horizontal',
      checked: state.place.horizontal,
      action: () => place({ ...state.place, horizontal: !state.place.horizontal }),
    },
    '-',
    item('Gizmos de transformação', 'handles'),
    item('Contorno da seleção', 'outline'),
    item('Marcadores da cena', 'markers'),
    item('Orientação da vista', 'orientation'),
    item('Prévia da câmera', 'preview'),
    '-',
    { label: 'Restaurar sobreposições', icon: RotateCcw, action: () => change(defaults) },
  ]
  return {
    state,
    place,
    toggleMarkers: () => change({ markers: !state.markers }),
    openMenu: (ev: React.MouseEvent) => popup(ev, menu),
    button: (
      <button
        type="button"
        className="scene-overlays-menu"
        title="Sobreposições"
        aria-label="Sobreposições"
        aria-haspopup="menu"
        onClick={(ev) => popup(ev, menu)}
      >
        <PanelsTopLeft size={15} />
        <ChevronDown size={11} />
      </button>
    ),
  }
}

interface Props {
  children: ReactNode
  position: Placement
  onChange: (p: Placement) => void
  openMenu: (ev: React.MouseEvent) => void
}
const margin = 9

function navigateTools(event: KeyboardEvent<HTMLDivElement>) {
  if (event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return
  const keys = ['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'Home', 'End']
  if (!keys.includes(event.key)) return
  const buttons = [...event.currentTarget.querySelectorAll('button:enabled')] as HTMLButtonElement[]
  const index = buttons.indexOf(event.target as HTMLButtonElement)
  if (index < 0) return
  event.preventDefault()
  event.stopPropagation()
  const step = event.key === 'ArrowUp' || event.key === 'ArrowLeft' ? -1 : 1
  const next = (index + step + buttons.length) % buttons.length
  buttons[event.key === 'Home' ? 0 : event.key === 'End' ? buttons.length - 1 : next].focus()
}

export function FloatingTools({ children, position, onChange, openMenu }: Props) {
  const node = useRef<HTMLDivElement>(null)
  const held = useRef<{ x: number; y: number; dx: number; dy: number; next?: Placement } | undefined>(
    undefined,
  )
  const [bounds, measure] = useState({ w: 0, h: 0, width: 0, height: 0 })
  const [draft, preview] = useState<Placement>()
  useLayoutEffect(() => {
    const bar = node.current!,
      host = bar.parentElement!
    const sync = () =>
      measure({ w: host.clientWidth, h: host.clientHeight, width: bar.offsetWidth, height: bar.offsetHeight })
    const observer = new ResizeObserver(sync)
    observer.observe(host)
    observer.observe(bar)
    sync()
    return () => observer.disconnect()
  }, [])
  const { w, h, width, height } = bounds
  const pos = draft ?? position
  const horizontal = h > 0 && h < 181 && w > h ? true : w > 0 && w < 181 && h > w ? false : pos.horizontal
  const maxX = Math.max(0, w - width - margin * 2),
    maxY = Math.max(0, h - height - margin * 2)
  const left = margin + maxX * (pos.side === 'left' ? 0 : pos.side === 'right' ? 1 : pos.x)
  const top = margin + maxY * (pos.side === 'top' ? 0 : pos.side === 'bottom' ? 1 : pos.y)
  const rotate = () => onChange({ ...position, horizontal: !position.horizontal })
  const start = (ev: PointerEvent<HTMLButtonElement>) => {
    if (ev.button !== 0 || held.current) return
    ev.currentTarget.setPointerCapture(ev.pointerId)
    const bar = node.current!.getBoundingClientRect()
    held.current = { x: ev.clientX, y: ev.clientY, dx: ev.clientX - bar.x, dy: ev.clientY - bar.y }
  }
  const move = (ev: PointerEvent<HTMLButtonElement>) => {
    const d = held.current
    if (!d || (!d.next && Math.hypot(ev.clientX - d.x, ev.clientY - d.y) < 4)) return
    const r = node.current!.parentElement!.getBoundingClientRect()
    const x = ev.clientX - r.x,
      y = ev.clientY - r.y
    const gap = Math.min(x, y, w - x, h - y)
    const side =
      gap > 25 ? 'free' : gap === x ? 'left' : gap === y ? 'top' : gap === w - x ? 'right' : 'bottom'
    d.next = {
      side,
      horizontal: side === 'free' ? position.horizontal : side === 'top' || side === 'bottom',
      x: clamp((x - d.dx - margin) / Math.max(1, maxX)),
      y: clamp((y - d.dy - margin) / Math.max(1, maxY)),
    }
    preview(d.next)
  }
  const finish = (cancel: boolean) => {
    const d = held.current
    held.current = undefined
    preview(undefined)
    if (!cancel && d) {
      if (d.next) onChange(d.next)
      else rotate()
    }
  }
  return (
    <>
      {draft && draft.side !== 'free' && <div className={'dock-guide dock-guide-' + draft.side} />}
      <div
        ref={node}
        className="tools floating-tools"
        role="toolbar"
        aria-label="Ferramentas da cena"
        aria-orientation={horizontal ? 'horizontal' : 'vertical'}
        data-edge={pos.side}
        data-drag={!!draft}
        style={{ left, top }}
        onKeyDown={navigateTools}
      >
        <button
          className="tool-grip"
          aria-label="Mover barra de ferramentas"
          title="Arraste para encaixar, clique para girar ou use o botão direito para ver as opções"
          onContextMenu={openMenu}
          onPointerDown={start}
          onPointerMove={move}
          onPointerUp={() => finish(false)}
          onPointerCancel={() => finish(true)}
          onLostPointerCapture={() => finish(true)}
          onClick={(ev) => {
            if (!ev.detail) rotate()
          }}
          onKeyDown={(ev) => {
            if (ev.key === 'Escape' && held.current) {
              ev.preventDefault()
              ev.stopPropagation()
              finish(true)
            }
          }}
        >
          {horizontal ? <GripVertical size={15} /> : <GripHorizontal size={15} />}
        </button>
        {children}
      </div>
    </>
  )
}
