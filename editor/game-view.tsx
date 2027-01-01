// SPDX-License-Identifier: MIT
import { useMemo, useState } from 'react'
import {
  ChartNoAxesColumn,
  Crosshair,
  ChevronDown,
  Fullscreen,
  Maximize,
  Monitor,
  MousePointer2,
  Ratio,
  Smartphone,
  Tablet,
  Volume2,
  VolumeX,
} from 'lucide-react'
import type { Project } from '../engine/model'
import type { Stats } from '../player/session'
import { Icon, Modal } from './ui'
import { config } from './storage'
import type { Popup } from './menu'
import { clamp } from './workspace-layout'
import type { Rect } from './workspace-layout'

export const gameToolsHeight = 27
type Frame = { width: number; height: number }
const presetSizes = {
  project: ['Projeto', 0, 0, Monitor],
  free: ['Livre', 0, 0, Ratio],
  hd: ['16∶9', 1280, 720, Monitor],
  full: ['Full HD', 1920, 1080, Monitor],
  laptop: ['16∶10', 1440, 900, Monitor],
  classic: ['4∶3', 1024, 768, Tablet],
  square: ['Quadrado', 1024, 1024, Ratio],
  portrait: ['9∶16', 720, 1280, Smartphone],
  phone: ['9∶19,5', 720, 1560, Smartphone],
  custom: ['Personalizado', 0, 0, Ratio],
} as const
type Format = keyof typeof presetSizes
const validSize = (n: number) => Number.isInteger(n) && n >= 144 && n <= 8192
export function useGameView(p: Project, box: Rect | undefined, tabHeight: number, toggleFps: () => void) {
  const [format, choose] = useState<Format>('project')
  const [custom, store] = useState<Frame>({ width: 1600, height: 900 })
  const [draft, edit] = useState<Frame>()
  const [zoom, scale] = useState(1)
  const [pan, move] = useState({ x: 0, y: 0 })
  const [muted, mute] = useState(false)
  const [confine, setConfine] = useState(() => config.read<boolean>('studio.confinePlay', true) !== false)
  function capture(value: boolean) {
    setConfine(value)
    try {
      config.set('studio.confinePlay', value)
    } catch {}
  }
  const [maximize, toggle] = useState(() => config.read<boolean>('studio.maximizePlay', false) === true)
  const areaW = Math.max(1, box?.width ?? 1),
    areaH = Math.max(1, (box?.height ?? 1) - tabHeight - gameToolsHeight)
  const [text, width, height, Glyph] = presetSizes[format]
  const dims =
    format === 'project'
      ? p
      : format === 'custom'
        ? custom
        : format === 'free'
          ? { width: areaW, height: areaH }
          : { width, height }
  const project = useMemo(
    () =>
      p.width === dims.width && p.height === dims.height
        ? p
        : { ...p, width: dims.width, height: dims.height },
    [p, dims.width, dims.height],
  )
  const center = () => move({ x: 0, y: 0 })
  function frame(option: Format) {
    if (option === 'custom') {
      edit(custom)
      return
    }
    choose(option)
    scale(1)
    center()
  }
  function size(value: number) {
    scale(value)
    if (value <= 1) center()
  }
  const maxX = Math.max(0, (Math.min(areaW, (areaH * project.width) / project.height) * zoom - areaW) * 0.5)
  const maxY = Math.max(0, (Math.min(areaH, (areaW * project.height) / project.width) * zoom - areaH) * 0.5)
  const x = clamp(pan.x, -maxX, maxX),
    y = clamp(pan.y, -maxY, maxY)
  const viewport: React.HTMLAttributes<HTMLDivElement> = {
    style: {
      position: 'absolute',
      width: zoom * 100 + '%',
      height: zoom * 100 + '%',
      left: (areaW * (1 - zoom)) / 2 + x,
      top: (areaH * (1 - zoom)) / 2 + y,
    },
    onPointerDownCapture: (ev) => {
      if (ev.button !== 1 || zoom <= 1) return
      ev.preventDefault()
      ev.stopPropagation()
      const node = ev.currentTarget,
        sx = ev.clientX,
        sy = ev.clientY
      node.setPointerCapture(ev.pointerId)
      node.onpointermove = (e) =>
        move({ x: clamp(x + e.clientX - sx, -maxX, maxX), y: clamp(y + e.clientY - sy, -maxY, maxY) })
      node.onlostpointercapture = () => {
        node.onpointermove = null
        node.onlostpointercapture = null
      }
    },
  }
  const valid = draft && validSize(draft.width) && validSize(draft.height)
  function apply() {
    if (!valid) return
    store(draft)
    edit(undefined)
    choose('custom')
    scale(1)
    center()
  }
  const modal = draft && (
    <Modal
      title="Tamanho da prévia"
      close={() => edit(undefined)}
      actions={
        <>
          <button className="btn" onClick={() => edit(undefined)}>
            Cancelar
          </button>
          <button className="btn primary" disabled={!valid} onClick={apply}>
            Usar na prévia
          </button>
        </>
      }
    >
      <div className="fields">
        <div className="row">
          {(['width', 'height'] as const).map((k) => (
            <label className="stack" key={k}>
              {k === 'width' ? 'Largura' : 'Altura'}
              <input
                type="number"
                min={144}
                max={8192}
                step={1}
                autoFocus={k === 'width'}
                value={Number.isFinite(draft[k]) ? draft[k] : ''}
                onChange={(ev) => edit({ ...draft, [k]: ev.target.valueAsNumber })}
                onKeyDown={(e) => {
                  if (e.key === 'Enter') apply()
                }}
              />
            </label>
          ))}
        </div>
        <small>
          {valid
            ? 'A exportação mantém o tamanho configurado no projeto.'
            : 'Use números inteiros entre 144 e 8.192.'}
        </small>
      </div>
    </Modal>
  )
  function bar(
    popup: Popup,
    playing: boolean,
    stats: Stats | undefined,
    meter: boolean,
    setMeter: (value: boolean) => void,
    refocus: () => void,
  ) {
    const screen = project.width + ' × ' + project.height
    return (
      <>
        <div className="game-controls">
          <button
            className="game-format"
            title={'Prévia em ' + screen}
            aria-label="Proporção da prévia"
            onClick={(ev) =>
              popup(
                ev,
                (Object.keys(presetSizes) as Format[]).map((k) => {
                  const [name, w, h, icon] = presetSizes[k]
                  return {
                    label:
                      k === 'project'
                        ? 'Projeto · ' + p.width + ' × ' + p.height
                        : k === 'custom'
                          ? 'Personalizar tamanho…'
                          : !w
                            ? 'Proporção livre'
                            : name + ' · ' + w + ' × ' + h,
                    icon,
                    checked: k === format,
                    action: () => {
                      frame(k)
                      if (k !== 'custom') refocus()
                    },
                  }
                }),
              )
            }
          >
            <Glyph size={14} />
            <span>{format === 'custom' ? screen : text}</span>
            <ChevronDown size={12} />
          </button>
          <i />
          <label
            className="zoom-control"
            title="Arraste com o botão do meio para percorrer a prévia ampliada. Clique duas vezes para ajustar."
          >
            <span>Escala</span>
            <input
              aria-label="Escala da prévia"
              type="range"
              min={50}
              max={200}
              step={5}
              value={Math.round(zoom * 100)}
              onDoubleClick={() => size(1)}
              onChange={(ev) => size(ev.target.valueAsNumber / 100)}
              onPointerUp={refocus}
            />
            <button
              type="button"
              title="Ajustar ao painel"
              aria-label="Ajustar ao painel"
              onClick={() => {
                size(1)
                refocus()
              }}
            >
              {Math.round(zoom * 100)}%
            </button>
          </label>
          <div className="grow" />
          <Icon
            icon={muted ? VolumeX : Volume2}
            size={14}
            title={muted ? 'Ativar som da prévia' : 'Silenciar prévia'}
            active={muted}
            aria-pressed={muted}
            onClick={() => {
              mute(!muted)
              refocus()
            }}
          />
          <Icon
            icon={MousePointer2}
            title="Prender mouse ao jogar"
            size={15}
            active={confine}
            aria-pressed={confine}
            onClick={() => {
              capture(!confine)
              refocus()
            }}
          />
          <Icon
            icon={Crosshair}
            title="Mouse FPS (projeto)"
            size={15}
            active={!!p.fpsMouse}
            aria-pressed={!!p.fpsMouse}
            disabled={playing}
            onClick={() => {
              if (!p.fpsMouse) capture(true)
              toggleFps()
            }}
          />
          <Icon
            icon={ChartNoAxesColumn}
            title="Estatísticas do jogo"
            size={15}
            active={meter}
            aria-pressed={meter}
            onClick={() => {
              setMeter(!meter)
              refocus()
            }}
          />
          <i />
          <button
            className={'maximize-play' + (maximize ? ' active' : '')}
            title="Maximizar ao jogar"
            aria-label="Maximizar ao jogar"
            aria-pressed={maximize}
            onClick={() => {
              toggle(!maximize)
              try {
                config.set('studio.maximizePlay', !maximize)
              } catch {}
              refocus()
            }}
          >
            {maximize ? <Fullscreen size={14} /> : <Maximize size={13} />}
            <span>Maximizar ao jogar</span>
          </button>
        </div>
        {meter && (
          <div className="game-stats">
            <b>
              <ChartNoAxesColumn size={14} />
              Estatísticas
            </b>
            <span>Tela de referência</span>
            <strong>{screen}</strong>
            <span>Área visível</span>
            <strong>
              {Math.round(Math.min(areaW, (areaH * project.width) / project.height) * Math.min(zoom, 1))} ×{' '}
              {Math.round(Math.min(areaH, (areaW * project.height) / project.width) * Math.min(zoom, 1))}
            </strong>
            {playing && stats ? (
              <>
                <span>Quadros/s</span>
                <strong>{stats.fps} FPS</strong>
                <span>CPU por quadro</span>
                <strong>{stats.ms.toFixed(2)} ms</strong>
                <span>Desenhos</span>
                <strong>{stats.draws}</strong>
                <span>Triângulos</span>
                <strong>{stats.triangles.toLocaleString('pt-BR')}</strong>
                <span>Corpos físicos</span>
                <strong>{stats.bodies}</strong>
              </>
            ) : (
              <small>{playing ? 'Coletando amostras…' : 'Pressione F5 para medir o jogo.'}</small>
            )}
          </div>
        )}
      </>
    )
  }
  return { project, viewport, muted, confine, maximize, modal, bar }
}
