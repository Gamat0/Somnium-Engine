// SPDX-License-Identifier: MIT
import { useEffect, useRef, useState } from 'react'
import {
  Ban,
  ChartLine,
  ChevronDown,
  CircleAlert,
  CodeXml,
  Copy,
  Info,
  Layers2,
  ListEnd,
  MonitorCog,
  Pause,
  Play,
  Search,
  TriangleAlert,
  X,
} from 'lucide-react'
import type { Diagnostic } from '../engine/managed'
import type { Stats } from '../player/session'
import { Icon } from './ui'
import type { Popup } from './menu'
import './diagnostics.css'

export type Log = { text: string; err: boolean; time: string; source?: Diagnostic }
const levels = {
  info: ['Mensagens', Info],
  warning: ['Avisos', TriangleAlert],
  error: ['Erros', CircleAlert],
} as const
type Level = keyof typeof levels
type Row = { first: Log; last: Log; count: number; level: Level }
const severity = (m: Log): Level => (m.err ? 'error' : m.source?.severity === 'warning' ? 'warning' : 'info')
export type Options = {
  group: boolean
  clearOnPlay: boolean
  pauseOnError: boolean
  clock: boolean
  follow: boolean
}
export const defaults: Options = {
  group: false,
  clearOnPlay: false,
  pauseOnError: false,
  clock: true,
  follow: true,
}
const normalize = (t: string) =>
  t
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
export function Console({
  logs,
  clear,
  locate,
  popup,
  options,
  set,
  notify,
}: {
  logs: Log[]
  clear: () => void
  locate?: (d: Diagnostic) => void
  popup: Popup
  options: Options
  set: (o: Options) => void
  notify: (text: string, err?: boolean) => void
}) {
  const [query, search] = useState('')
  const [filter, toggle] = useState<Record<Level, boolean>>({ info: true, warning: true, error: true })
  const [current, select] = useState<Log>()
  const box = useRef<HTMLDivElement>(null)
  const needle = normalize(query.trim())
  const rows: Row[] = [],
    grouped = new Map<string, Row>()
  const totals = { info: 0, warning: 0, error: 0 }
  const flip = (k: keyof Options) => set({ ...options, [k]: !options[k] })
  for (const m of logs) {
    const level = severity(m)
    totals[level]++
    if (!filter[level] || (needle && !normalize(m.text).includes(needle))) continue
    const key = level + '|' + m.text + '|' + (m.source?.file ?? '') + '|' + (m.source?.line ?? '')
    const group = grouped.get(key)
    if (group && options.group) {
      group.last = m
      group.count++
    } else {
      const row = { first: m, last: m, count: 1, level }
      rows.push(row)
      grouped.set(key, row)
    }
  }
  const active = rows.findIndex((r) => r.first === current)
  const selected = rows[active]
  useEffect(() => {
    if (options.follow && box.current && active === -1) box.current.scrollTop = box.current.scrollHeight
  }, [logs, options.follow, active, query, options.group])
  useEffect(() => {
    box.current?.querySelector('.picked')?.scrollIntoView({ block: 'nearest' })
  }, [current])
  function open(m: Log) {
    if (m.source?.file && locate) locate(m.source)
  }
  async function copy(m: Log) {
    try {
      await navigator.clipboard.writeText(m.text)
      notify('Mensagem copiada')
    } catch {
      select(m)
      notify('Selecione o texto do detalhe e use Ctrl + C.', true)
    }
  }
  return (
    <div className="console-window diagnostics">
      <div className="diagnostic-tools">
        <button
          title="Limpar console"
          aria-label="Limpar console"
          onClick={() => {
            select(undefined)
            clear()
          }}
        >
          <Ban size={13} />
          <span>Limpar</span>
        </button>
        <Icon
          title="Preferências do Console"
          icon={ChevronDown}
          size={14}
          onClick={(ev) =>
            popup(ev, [
              {
                label: 'Limpar ao iniciar o jogo',
                checked: options.clearOnPlay,
                action: () => flip('clearOnPlay'),
              },
              {
                label: 'Pausar o jogo em caso de erro',
                checked: options.pauseOnError,
                action: () => flip('pauseOnError'),
              },
              { label: 'Mostrar horário', checked: options.clock, action: () => flip('clock') },
              {
                label: 'Acompanhar novas mensagens',
                checked: options.follow,
                action: () => {
                  select(undefined)
                  flip('follow')
                },
              },
            ])
          }
        />
        <i />
        <button
          title="Agrupar mensagens iguais"
          aria-label="Agrupar mensagens iguais"
          aria-pressed={options.group}
          onClick={() => {
            select(undefined)
            flip('group')
          }}
        >
          <Layers2 size={13} />
          <span>Agrupar</span>
        </button>
        <button
          title="Pausar o jogo em caso de erro"
          aria-label="Pausar o jogo em caso de erro"
          aria-pressed={options.pauseOnError}
          onClick={() => flip('pauseOnError')}
        >
          <Pause size={13} />
          <span>Pausar no erro</span>
        </button>
        <div className="grow" />
        <div className="search">
          <Search size={13} />
          <input
            type="search"
            aria-label="Filtrar console"
            placeholder="Filtrar mensagens"
            value={query}
            onChange={(e) => search(e.target.value)}
          />
        </div>
        <Icon
          title="Ir ao fim do Console"
          icon={ListEnd}
          size={14}
          onClick={() => {
            select(undefined)
            if (box.current) box.current.scrollTop = box.current.scrollHeight
          }}
        />
        <i />
        {(Object.keys(levels) as Level[]).map((k) => {
          const [title, Glyph] = levels[k]
          return (
            <button
              key={k}
              className={'level-count ' + k}
              aria-label={title}
              title={title}
              aria-pressed={filter[k]}
              onClick={() => toggle({ ...filter, [k]: !filter[k] })}
            >
              <Glyph size={13} />
              {totals[k]}
            </button>
          )
        })}
      </div>
      <div
        className="diagnostic-list"
        role="listbox"
        aria-label="Registros do Console"
        tabIndex={0}
        ref={box}
        onKeyDown={(e) => {
          if (e.ctrlKey || e.metaKey || e.altKey || !rows.length) return
          if (e.key === 'ArrowDown') select(rows[Math.min(active + 1, rows.length - 1)].first)
          else if (e.key === 'ArrowUp')
            select(rows[active < 0 ? rows.length - 1 : Math.max(active - 1, 0)].first)
          else if (e.key === 'Home') select(rows[0].first)
          else if (e.key === 'End') select(rows.at(-1)!.first)
          else if (e.key === 'Escape') select(undefined)
          else if (e.key === 'Enter' && selected) open(selected.last)
          else return
          e.preventDefault()
          e.stopPropagation()
        }}
      >
        {rows.map(({ first, last: m, count, level }, i) => {
          const Glyph = levels[level][1]
          return (
            <div
              role="option"
              aria-selected={i === active}
              key={i}
              className={'record-line ' + level + (i === active ? ' picked' : '')}
              onClick={() => {
                select(first)
                box.current?.focus({ preventScroll: true })
              }}
              onDoubleClick={() => open(m)}
              onContextMenu={(ev) =>
                popup(ev, [
                  { label: 'Copiar mensagem', icon: Copy, action: () => void copy(m) },
                  {
                    label: 'Ir à origem',
                    icon: CodeXml,
                    disabled: !locate || !m.source?.file,
                    action: () => open(m),
                  },
                ])
              }
            >
              <Glyph size={14} />
              {options.clock && <time>{m.time}</time>}
              <span>{m.text}</span>
              {count > 1 && <b>× {count}</b>}
              {m.source?.file && locate && (
                <button
                  className="diagnostic-jump"
                  title={'Ir a ' + m.source.file + ' na linha ' + m.source.line}
                  onClick={(ev) => {
                    ev.stopPropagation()
                    open(m)
                  }}
                >
                  <CodeXml size={14} />
                  Abrir na linha {m.source.line}
                </button>
              )}
            </div>
          )
        })}
        {!rows.length && (
          <p className="hint">{logs.length ? 'Nenhuma mensagem para este filtro.' : 'Nenhuma mensagem.'}</p>
        )}
      </div>
      {selected && (
        <div className="diagnostic-detail">
          <pre>{selected.last.text}</pre>
          <Icon title="Copiar mensagem" icon={Copy} size={14} onClick={() => void copy(selected.last)} />
          <Icon
            title="Fechar detalhe"
            icon={X}
            size={15}
            onClick={() => {
              select(undefined)
              box.current?.focus()
            }}
          />
        </div>
      )}
    </div>
  )
}
const series = {
  fps: ['Quadros/s', 'FPS'],
  ms: ['CPU por quadro', 'ms'],
  step: ['Simulação', 'ms'],
  draws: ['Desenhos', ''],
  triangles: ['Triângulos', ''],
  bodies: ['Corpos', ''],
  memory: ['Texturas', ''],
  dropped: ['Passos perdidos', ''],
} as const
type Metric = keyof typeof series
const fmt = (n: number, k: Metric) =>
  n.toLocaleString('pt-BR', {
    maximumFractionDigits: 2,
    minimumFractionDigits: k === 'step' || k === 'ms' ? 2 : 0,
  }) +
  ' ' +
  series[k][1]
export function Profiler({ stats }: { stats: Stats[] }) {
  const [metric, change] = useState<Metric>('fps')
  const [pinned, pin] = useState<Stats[]>()
  const [point, hover] = useState<number>()
  const data = pinned ?? stats
  const top = Math.max(metric === 'fps' ? 60 : 1, ...data.map((s) => s[metric]))
  const mean = data.reduce((total, s) => total + s[metric], 0) / Math.max(data.length, 1)
  const current = data[point ?? -1] ?? data.at(-1)
  const items = Object.keys(series) as Metric[]
  if (!stats.length || !current)
    return (
      <div className="file-empty">
        <MonitorCog />
        Inicie o jogo para medir a simulação e a renderização.
      </div>
    )
  return (
    <div className="sampler">
      <div className="diagnostic-tools">
        <button
          aria-label={pinned ? 'Retomar gráfico' : 'Congelar gráfico'}
          aria-pressed={!!pinned}
          onClick={() => {
            hover(undefined)
            pin(pinned ? undefined : stats)
          }}
        >
          {pinned ? <Play size={12} /> : <Pause size={12} />}
          {pinned ? 'Retomar' : 'Congelar'}
        </button>
        <i />
        <ChartLine size={14} />
        <select
          aria-label="Métrica do gráfico"
          value={metric}
          onChange={(e) => change(e.target.value as Metric)}
        >
          {items.map((k) => (
            <option key={k} value={k}>
              {series[k][0]}
            </option>
          ))}
        </select>
        <div className="grow" />
        <small>{data.length} / 60 amostras</small>
        <i />
        <span>Média {fmt(mean, metric)}</span>
      </div>
      <div className="samples">
        <div
          className="sample-chart"
          aria-label={'Histórico de ' + series[metric][0]}
          role="img"
          onMouseLeave={() => hover(undefined)}
        >
          <small>{fmt(top, metric)}</small>
          <div className="sample-bars">
            {data.map((s, i) => (
              <i
                key={i}
                className={point === i ? 'hover' : ''}
                style={{ height: Math.max(0.5, (s[metric] * 100) / top) + '%' }}
                onMouseEnter={() => hover(i)}
                title={fmt(s[metric], metric)}
              />
            ))}
          </div>
          <small>0</small>
        </div>
        <div className="sample-metrics">
          {items.map((k) => (
            <button key={k} aria-pressed={k === metric} onClick={() => change(k)}>
              <small>{series[k][0]}</small>
              <b>{fmt(current[k], k)}</b>
            </button>
          ))}
        </div>
      </div>
    </div>
  )
}
