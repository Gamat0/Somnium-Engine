// SPDX-License-Identifier: MIT
import { memo, useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react'
import type { CSSProperties, KeyboardEvent, MouseEvent, PointerEvent, RefObject } from 'react'
import {
  ArrowLeftRight,
  Clapperboard,
  ClipboardPaste,
  Copy,
  CopyPlus,
  DiamondPlus,
  Magnet,
  PanelRight,
  Pause,
  Play,
  Repeat,
  RotateCcw,
  Rows3,
  Spline,
  StepBack,
  StepForward,
  Trash2,
  ZoomIn,
  ZoomOut,
} from 'lucide-react'
import { part } from '../engine/model'
import type { Entity, Track } from '../engine/model'
import { read, previewFrame } from '../engine/animation'
import { Icon, isTyping, Num, Select } from './ui'
import {
  clamp,
  cursor,
  easing,
  format,
  freeTime,
  limit,
  ordinate,
  path,
  properties,
  round,
  rows,
  ruler,
  same,
  seconds,
  trackLabels,
} from './timeline.model'
import type { Clip, Frame, Point } from './timeline.model'
import './timeline.css'

interface AnimationProps {
  e?: Entity
  time?: number
  seek: (n?: number) => void
  change: (patch: Partial<Entity>, group?: string) => void
}
type Lane = ReturnType<typeof rows>[number]
type Drag = { id: number; startX: number; startY: number; key?: Point; next?: Point }
const gutter = 21
const rowHeight = 31

function useWidth(ref: RefObject<HTMLElement | null>) {
  const [width, set] = useState(0)
  useLayoutEffect(() => {
    const observer = new ResizeObserver(([entry]) => set(Math.floor(entry.contentRect.width)))
    observer.observe(ref.current!)
    return () => observer.disconnect()
  }, [ref])
  return width
}

// Um clipe pode ter até dez mil chaves. Mantenha no DOM apenas a parte
// visível das tabelas longas, com algumas linhas antes e depois para o Tab.
function useTableWindow(
  list: RefObject<HTMLDivElement | null>,
  points: Point[],
  selected: number | undefined,
  open: boolean,
) {
  const [range, set] = useState({ from: 0, to: 16 })
  const count = points.length
  useLayoutEffect(() => {
    const el = list.current
    if (!el || count < 50) return
    const scroll = () => {
      const from = Math.max(0, Math.floor(el.scrollTop / rowHeight) - 6)
      const to = from + Math.ceil(el.clientHeight / rowHeight) + 12
      set((old) => (old.from === from && old.to === to ? old : { from, to }))
    }
    const observer = new ResizeObserver(scroll)
    observer.observe(el)
    el.addEventListener('scroll', scroll)
    scroll()
    return () => {
      observer.disconnect()
      el.removeEventListener('scroll', scroll)
    }
  }, [list, open, count])
  useLayoutEffect(() => {
    const el = list.current
    const i = points.findIndex((p) => p.index === selected)
    if (!el || i < 0) return
    const visible = el.clientHeight - el.firstElementChild!.clientHeight
    if (i * rowHeight < el.scrollTop) el.scrollTop = i * rowHeight
    else if ((i + 1) * rowHeight > el.scrollTop + visible) el.scrollTop = (i + 1) * rowHeight - visible
  }, [list, selected, open, points])
  const from = count < 50 ? 0 : Math.min(range.from, count)
  const to = count < 50 ? count : Math.min(range.to, count)
  return { visible: points.slice(from, to), before: from * rowHeight, after: (count - to) * rowHeight }
}

// A passagem do cursor não altera a geometria dos quadros ou das curvas.
const Plot = memo(function Plot({
  points,
  duration,
  curves,
  min,
  max,
  selected,
  moving,
}: {
  points: Point[]
  duration: number
  curves: boolean
  min: number
  max: number
  selected?: number
  moving?: Point
}) {
  const keys = moving ? points.map((p) => (p.index === moving.index ? moving : p)) : points
  return (
    <>
      {curves && (
        <svg viewBox="0 0 1000 100" preserveAspectRatio="none" aria-hidden="true">
          <path
            d={path(moving ? [...keys].sort((a, b) => a.time - b.time) : keys, duration, min, max)}
            vectorEffect="non-scaling-stroke"
          />
        </svg>
      )}
      {keys.map((p) => (
        <button
          key={p.index}
          data-frame={p.index}
          aria-label={'Ir ao quadro ' + (p.index + 1)}
          aria-pressed={p.index === selected}
          title={trackLabels[p.track] + ' · ' + format(p.time) + ' s · ' + format(p.value)}
          className={'tl-key' + (p.index === selected ? ' tl-picked' : '')}
          style={{
            left: clamp((p.time / duration) * 100, 0, 100) + '%',
            top: (curves ? clamp(ordinate(p.value, min, max), 9, 91) : 50) + '%',
          }}
        />
      ))}
    </>
  )
})

function usePreview(clip: Clip, time: number | undefined, seek: AnimationProps['seek']) {
  const [running, play] = useState(false)
  const reverse = useRef(false)
  const now = clamp(time ?? 0, 0, clip.duration)
  const pause = (t?: number) => {
    play(false)
    reverse.current = false
    seek(t === undefined ? undefined : clamp(t, 0, clip.duration))
  }
  useEffect(() => {
    if (time === undefined) {
      play(false)
      reverse.current = false
    }
  }, [time])
  useEffect(() => {
    if (!running) return
    const base = performance.now()
    const offset = clip.pingpong && reverse.current ? 2 * clip.duration - now : now
    let frame = 0
    const tick = (stamp: number) => {
      const t = cursor(offset + Math.max(0, stamp - base) / 1000, clip)
      reverse.current = t.reverse && !t.ended
      seek(t.time)
      if (t.ended) play(false)
      else frame = requestAnimationFrame(tick)
    }
    frame = requestAnimationFrame(tick)
    return () => cancelAnimationFrame(frame)
  }, [running, clip, seek])
  const toggle = () => {
    if (!running) seek(now >= clip.duration && !clip.pingpong ? 0 : now)
    play(!running)
  }
  return { running, now, pause, toggle }
}

export function Timeline({ e, ...props }: AnimationProps) {
  if (!e)
    return (
      <div className="file-empty">
        <Clapperboard size={19} />
        Selecione um objeto para animar.
      </div>
    )
  if (!e.animator)
    return (
      <div className="file-empty">
        <button className="btn" onClick={() => props.change({ animator: part('animator') })}>
          <Clapperboard />
          Criar animação em {e.name}
        </button>
      </div>
    )
  return <Editor key={e.id} e={e} clip={e.animator} {...props} />
}

function Editor({ e, clip, time, seek, change }: AnimationProps & { e: Entity; clip: Clip }) {
  const { keys, duration } = clip
  const { now, running, pause, toggle } = usePreview(clip, time, seek)
  const [track, choose] = useState<Track>(keys[0]?.track ?? 'x')
  const [selected, select] = useState<number>()
  const [curves, graph] = useState(false)
  const [snap, magnet] = useState(true)
  const [zoom, magnify] = useState(1)
  const [table, setTable] = useState<boolean>()
  const [clipboard, copy] = useState<Frame>()
  const [notice, report] = useState('')
  const [draft, preview] = useState<Point>()
  const root = useRef<HTMLDivElement>(null)
  const viewport = useRef<HTMLDivElement>(null)
  const list = useRef<HTMLDivElement>(null)
  const drag = useRef<Drag | undefined>(undefined)
  const axisShift = useRef<boolean | undefined>(undefined)
  const total = useWidth(root)
  const area = useWidth(viewport)
  const showTable = table ?? total >= 780
  const sidebar = area < 500 ? 147 : 167
  const width = Math.max(120, area - sidebar - 2 * gutter) * zoom
  const { major, minor, ticks } = useMemo(() => ruler(duration, width), [duration, width])
  const lanes = useMemo(() => rows(keys, track), [keys, track])
  const active = lanes.find((l) => l.track === track)!
  const current = active.points.find((p) => p.index === selected)
  const { visible, before, after } = useTableWindow(list, active.points, selected, showTable)
  const frame = useMemo(() => (time === undefined ? e : previewFrame(e, now)), [e, now, time])

  useEffect(() => {
    if (!notice) return
    const timer = setTimeout(() => report(''), 2400)
    return () => clearTimeout(timer)
  }, [notice])
  useLayoutEffect(() => {
    const v = viewport.current!
    const x = (now * width) / duration
    if (zoom === 1) v.scrollLeft = 0
    else if (x < v.scrollLeft || x > v.scrollLeft + width / zoom)
      v.scrollLeft = x - (width / zoom) * (running ? 0.15 : 0.5)
  }, [zoom, width, now, duration, running])
  useLayoutEffect(() => {
    if (!current || draft) return
    viewport.current
      ?.querySelector('.tl-current .tl-label')
      ?.scrollIntoView({ block: 'nearest', inline: 'nearest' })
  }, [selected, track, showTable, curves])

  const update = (patch: Partial<Clip>, group?: string) => change({ animator: { ...clip, ...patch } }, group)
  const move = (t?: number) => {
    select(undefined)
    pause(t)
  }
  const pick = (index: number) => {
    const k = keys[index]
    choose(k.track)
    select(index)
    pause(k.time)
  }
  const property = (t: Track) => {
    choose(t)
    select(undefined)
    pause(time)
  }
  const append = (key: Frame) => {
    if (keys.length >= 10000) {
      report('O clipe já tem 10 mil quadros.')
      return
    }
    report('')
    update({ keys: [...keys, key] })
    choose(key.track)
    select(keys.length)
    pause(key.time)
  }
  const edit = (index: number, patch: Partial<Frame>, group?: string) => {
    const key = keys[index]
    const next = { ...key, ...patch }
    if (
      next.time !== key.time &&
      keys.some((k, i) => i !== index && k.track === key.track && same(k.time, next.time))
    ) {
      report('Já existe um quadro nessa posição da trilha.')
      pick(index)
      return
    }
    if (key.time !== next.time || key.value !== next.value || key.ease !== next.ease)
      update({ keys: keys.map((k, i) => (i === index ? next : k)) }, group)
    choose(key.track)
    select(index)
    pause(next.time)
  }
  const record = (track: Track, t: number) => {
    const time = seconds(t, duration)
    const value = read(e, track)
    const i = keys.findIndex((k) => k.track === track && same(k.time, time))
    if (i < 0) append({ track, time, value, ease: 'linear' })
    else edit(i, { value })
  }
  const duplicate = (key: Frame, at: number) => {
    const time = freeTime(active.points, at, duration, minor)
    if (time === undefined) {
      report('Não há espaço livre nesta trilha.')
      return
    }
    append({ track, time, value: limit(track, key.value), ease: key.ease })
  }
  const copyCurrent = () => {
    if (!current) return
    copy(current)
    report('Quadro copiado.')
  }
  const remove = (index: number) => {
    const next = keys.filter((_, i) => index !== i)
    update({ keys: next })
    move(next.length ? now : undefined)
    root.current?.focus({ preventScroll: true })
  }
  const jump = (direction: number) => {
    const ordered = active.points
    const target =
      direction > 0
        ? (ordered.find((k) => k.time > now + 0.0005) ?? ordered[0])
        : ([...ordered].reverse().find((k) => k.time < now - 0.0005) ?? ordered.at(-1))
    if (target) pick(target.index)
  }
  const snapTime = (t: number, shift: boolean) => {
    if (t <= 0 || t >= duration) return clamp(t, 0, duration)
    if (snap && !shift) {
      const tick = Math.round(t / minor) * minor
      if ((Math.abs(t - tick) * width) / duration <= 6) t = tick
    }
    return seconds(t, duration)
  }

  // Ao arrastar, mantenha somente uma prévia local. Soltar confirma uma única
  // entrada no histórico. Cancelar preserva as chaves originais.
  type Pointer = PointerEvent<HTMLDivElement>
  const timeAt = (ev: MouseEvent<HTMLDivElement>) =>
    snapTime(((ev.clientX - ev.currentTarget.getBoundingClientRect().left) * duration) / width, ev.shiftKey)
  const press = (ev: Pointer, lane: Lane) => {
    if (ev.button !== 0 || drag.current) return
    const marker = (ev.target as HTMLElement).closest<HTMLButtonElement>('[data-frame]')
    const key = marker ? lane.points.find((p) => p.index === Number(marker.dataset.frame)) : undefined
    ev.preventDefault()
    const target = marker ?? ev.currentTarget
    target.setPointerCapture(ev.pointerId)
    target.focus({ preventScroll: true })
    drag.current = { id: ev.pointerId, startX: ev.clientX, startY: ev.clientY, key }
    if (key) pick(key.index)
    else {
      choose(lane.track)
      move(timeAt(ev))
    }
  }
  const slide = (ev: Pointer, lane: Lane) => {
    const d = drag.current
    if (!d || d.id !== ev.pointerId) return
    if (!d.key) {
      move(timeAt(ev))
      return
    }
    const dx = ev.clientX - d.startX,
      dy = ev.clientY - d.startY
    if (!d.next && Math.abs(dx) < 2 && (!curves || Math.abs(dy) < 2)) return
    const time = Math.abs(dx) < 2 ? d.key.time : snapTime(d.key.time + (dx * duration) / width, ev.shiftKey)
    const span = lane.max - lane.min || 1
    const value =
      curves && Math.abs(dy) >= 3
        ? limit(lane.track, round(d.key.value - (dy * span) / (ev.currentTarget.clientHeight * 0.76)))
        : d.key.value
    d.next = { ...d.key, time, value }
    preview(d.next)
    pause(time)
  }
  const finish = (cancel = false) => {
    const d = drag.current
    drag.current = undefined
    preview(undefined)
    if (!d?.next) return
    if (cancel) pick(d.next.index)
    else edit(d.next.index, { time: d.next.time, value: d.next.value })
  }
  const shortcut = (ev: KeyboardEvent) => {
    const ctrl = ev.ctrlKey || ev.metaKey
    const onAxis = ev.target instanceof HTMLInputElement && ev.target.type === 'range'
    if (isTyping(ev.target) && !(onAxis && (ctrl || ev.key === 'Escape'))) return
    const key = ev.key.toLowerCase()
    if (key === 'escape') {
      if (drag.current) finish(true)
      else move()
    } else if (drag.current) {
      if (ctrl && key === 'z') finish(true)
    } else if (ctrl) {
      if (key === 'd') {
        if (current) duplicate(current, current.time)
      } else if (key === 'c') copyCurrent()
      else if (key === 'v') {
        if (clipboard) duplicate(clipboard, now)
      } else return
    } else if (key === 'delete' || key === 'backspace') {
      if (current) remove(current.index)
    } else if (current && (key === 'arrowleft' || key === 'arrowright')) {
      const t = current.time + (key === 'arrowright' ? 1 : -1) * (ev.shiftKey ? 0.1 : 0.01)
      edit(current.index, { time: seconds(t, duration) }, 'timeline.nudge.' + current.index)
    } else if (key === ' ' && !ev.shiftKey && !(ev.target as HTMLElement).closest('button:not([data-frame])'))
      toggle()
    else return
    ev.preventDefault()
    ev.stopPropagation()
  }

  const cursorX = (now * width) / duration
  const vars = {
    '--side': sidebar + 'px',
    '--gutter': gutter + 'px',
    '--axis-width': width + 'px',
    '--cursor': cursorX + 'px',
    '--major': (major * width) / duration + 'px',
    '--minor': (minor * width) / duration + 'px',
  } as CSSProperties
  return (
    <div
      className="timeline"
      role="region"
      aria-label="Linha do tempo"
      tabIndex={-1}
      ref={root}
      onKeyDown={shortcut}
    >
      <div className="tl-bar">
        <Icon title="Voltar ao estado original" size={14} icon={RotateCcw} onClick={() => move()} />
        <Icon
          title="Quadro anterior"
          size={14}
          icon={StepBack}
          disabled={!active.points.length}
          onClick={() => jump(-1)}
        />
        <Icon
          title={running ? 'Pausar prévia' : 'Reproduzir prévia'}
          size={14}
          icon={running ? Pause : Play}
          className="tl-play"
          onClick={toggle}
          active={running}
        />
        <Icon
          title="Próximo quadro"
          size={14}
          icon={StepForward}
          disabled={!active.points.length}
          onClick={() => jump(1)}
        />
        <Num label="Tempo atual" value={round(now)} min={0} max={duration} step={0.01} change={move} />
        <span className="tl-total">/ {format(duration)} s</span>
        <Icon
          title="Repetir animação"
          size={14}
          icon={Repeat}
          active={clip.loop}
          aria-pressed={clip.loop}
          onClick={() => update({ loop: !clip.loop })}
        />
        <Icon
          title="Ida e volta na animação"
          size={15}
          icon={ArrowLeftRight}
          active={clip.pingpong}
          aria-pressed={clip.pingpong}
          onClick={() => update({ pingpong: !clip.pingpong })}
        />
        <i />
        <Select
          label="Propriedade da animação"
          value={track}
          change={(t) => property(t as Track)}
          options={properties}
        />
        <button
          className="btn tiny"
          title="Registrar o valor do Inspetor neste instante"
          onClick={() => record(track, now)}
        >
          <DiamondPlus />
          Quadro-chave
        </button>
        <div className="grow" />
        <Icon
          title="Trilhas"
          size={15}
          icon={Rows3}
          active={!curves}
          aria-pressed={!curves}
          onClick={() => graph(false)}
        />
        <Icon
          title="Curvas"
          size={15}
          icon={Spline}
          active={curves}
          aria-pressed={curves}
          onClick={() => graph(true)}
        />
        <Icon
          title="Encaixar na régua"
          size={14}
          icon={Magnet}
          active={snap}
          aria-pressed={snap}
          onClick={() => magnet(!snap)}
        />
        <i />
        <Icon
          title="Diminuir zoom"
          size={14}
          icon={ZoomOut}
          disabled={zoom === 1}
          onClick={() => magnify(zoom / 2)}
        />
        <button
          className="tl-zoom"
          aria-label="Ajustar animação à janela"
          title="Ajustar animação à janela"
          onClick={() => magnify(1)}
        >
          {zoom * 100}%
        </button>
        <Icon
          title="Aumentar zoom"
          size={14}
          icon={ZoomIn}
          disabled={zoom === 32}
          onClick={() => magnify(zoom * 2)}
        />
        <i />
        <Icon
          title="Lista de quadros"
          size={15}
          icon={PanelRight}
          active={showTable}
          aria-pressed={showTable}
          onClick={() => setTable(!showTable)}
        />
      </div>
      <div className="tl-area">
        <div className="tl-scroll" ref={viewport} style={vars}>
          <div className="tl-sheet">
            <div className="tl-grid" />
            <div className="tl-row tl-head">
              <div className="tl-label" title={e.name}>
                <Clapperboard size={13} />
                <b>{e.name}</b>
              </div>
              <div className="tl-axis">
                {ticks.map((t) => (
                  <span key={t} style={{ left: (t * 100) / duration + '%' }}>
                    {format(t)}
                  </span>
                ))}
                <input
                  type="range"
                  aria-label="Tempo"
                  aria-valuetext={format(now) + ' s'}
                  value={now}
                  min={0}
                  max={duration}
                  step={0.001}
                  onPointerDown={(ev) => {
                    axisShift.current = ev.shiftKey
                    move(now)
                  }}
                  onPointerMove={(ev) => {
                    if (ev.buttons) axisShift.current = ev.shiftKey
                  }}
                  onPointerUp={() => {
                    axisShift.current = undefined
                  }}
                  onPointerCancel={() => {
                    axisShift.current = undefined
                  }}
                  onChange={(ev) => move(snapTime(ev.currentTarget.valueAsNumber, axisShift.current ?? true))}
                />
                {time !== undefined && <i />}
              </div>
            </div>
            {lanes.map((lane) => {
              const { track: k } = lane
              const moving = draft?.track === k ? draft : undefined
              const pad = lane.min === lane.max ? 0.5 : 0
              const min = Math.min(lane.min - pad, moving?.value ?? lane.min)
              const max = Math.max(lane.max + pad, moving?.value ?? lane.max)
              const tint = k === 'opacity' ? 'alpha' : k === 'intensity' ? 'light' : k.slice(-1)
              const value = format(read(frame, k))
              return (
                <div
                  className={
                    'tl-row tl-track tl-' +
                    tint +
                    (track === k ? ' tl-current' : '') +
                    (curves ? ' tl-curve' : '')
                  }
                  key={k}
                >
                  <button
                    className="tl-label"
                    aria-label={trackLabels[k]}
                    title={trackLabels[k] + ' · ' + value}
                    aria-pressed={track === k}
                    onClick={() => property(k)}
                  >
                    <i />
                    {trackLabels[k]}
                    <output>{value}</output>
                    {curves && !pad && (
                      <>
                        <span>{format(max)}</span>
                        <span>{format(min)}</span>
                      </>
                    )}
                  </button>
                  <div
                    className="tl-lane"
                    tabIndex={-1}
                    onPointerDown={(ev) => press(ev, lane)}
                    onPointerMove={(ev) => slide(ev, lane)}
                    onPointerUp={() => finish()}
                    onPointerCancel={() => finish(true)}
                    onLostPointerCapture={() => finish(true)}
                    onClick={(ev) => {
                      const index = (ev.target as HTMLElement).dataset.frame
                      if (!ev.detail && index !== undefined) pick(Number(index))
                    }}
                    onDoubleClick={(ev) => {
                      if ((ev.target as HTMLElement).closest('[data-frame]')) setTable(true)
                      else record(k, timeAt(ev))
                    }}
                  >
                    <Plot
                      points={lane.points}
                      duration={duration}
                      min={min}
                      max={max}
                      curves={curves}
                      moving={moving}
                      selected={track === k ? current?.index : undefined}
                    />
                  </div>
                </div>
              )
            })}
            {time !== undefined && <i className="tl-playhead" />}
          </div>
        </div>
        {showTable && (
          <div
            className="tl-list"
            aria-label={'Quadros de ' + trackLabels[track]}
            ref={list}
            style={{ '--row': rowHeight + 'px' } as CSSProperties}
          >
            <div className="tl-fields tl-head">
              <span>Tempo (s)</span>
              <span>Valor</span>
              <span title="Interpolação até o quadro seguinte">Curva</span>
              <Icon
                title="Copiar quadro (Ctrl + C)"
                icon={Copy}
                size={13}
                disabled={!current}
                onClick={copyCurrent}
              />
              <Icon
                title="Colar quadro (Ctrl + V)"
                icon={ClipboardPaste}
                size={13}
                disabled={!clipboard}
                onClick={() => clipboard && duplicate(clipboard, now)}
              />
            </div>
            {!active.points.length && (
              <p className="hint">
                Clique em <b>Quadro-chave</b> para gravar o valor de {trackLabels[track]} no instante atual.
              </p>
            )}
            {before > 0 && <div style={{ height: before }} />}
            {visible.map((p) => {
              const { index: i } = p
              const k = draft?.index === i ? draft : p
              return (
                <div
                  className={'tl-fields' + (i === current?.index ? ' tl-picked' : '')}
                  key={i}
                  onFocus={(ev) => {
                    if (isTyping(ev.target)) pick(i)
                  }}
                >
                  <Num
                    label="Tempo do quadro"
                    min={0}
                    max={duration}
                    step={0.01}
                    value={k.time}
                    change={(n) => edit(i, { time: seconds(n, duration) }, 'timeline.time.' + i)}
                  />
                  <Num
                    label="Valor da propriedade"
                    min={limit(track, -1e6)}
                    max={limit(track, 1e6)}
                    value={k.value}
                    change={(n) => edit(i, { value: n }, 'timeline.value.' + i)}
                  />
                  <Select
                    label="Interpolação do quadro"
                    value={k.ease}
                    change={(n) => edit(i, { ease: n as Frame['ease'] })}
                    options={easing}
                  />
                  <Icon
                    title="Duplicar quadro"
                    icon={CopyPlus}
                    size={14}
                    onClick={() => duplicate(k, k.time)}
                  />
                  <Icon title="Remover quadro" icon={Trash2} size={14} onClick={() => remove(i)} />
                </div>
              )
            })}
            {after > 0 && <div style={{ height: after }} />}
          </div>
        )}
      </div>
      {notice && (
        <div role="status" className="tl-toast">
          {notice}
        </div>
      )}
    </div>
  )
}
