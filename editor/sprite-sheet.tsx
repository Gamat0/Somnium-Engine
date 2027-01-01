// SPDX-License-Identifier: MIT
import { useEffect, useRef, useState } from 'react'
import type { CSSProperties, PointerEvent } from 'react'
import { Grid2X2, Pause, Play, StepBack, StepForward } from 'lucide-react'
import type { Asset, Entity, SpriteSheet } from '../engine/model'
import { spriteFrame, spriteSheet, spriteUV } from '../engine/sprites'
import { Icon, Modal, Num } from './ui'
import './sprite-sheet.css'

interface Props {
  mesh: NonNullable<Entity['mesh']>
  asset?: Asset
  apply: (sheet: SpriteSheet | undefined, fps: number) => void
}
export function SpriteControl({ mesh, asset, apply }: Props) {
  const [open, toggle] = useState(false)
  const ready = asset?.kind === 'image'
  const s = mesh.sheet
  return (
    <>
      {s && (
        <small>
          {s.columns} × {s.rows} ·{' '}
          {s.fixed !== undefined
            ? 'Quadro ' + (s.fixed + 1)
            : 'Quadros ' + (s.start + 1) + '–' + (s.end + 1) + ' · ' + mesh.fps + ' fps'}
        </small>
      )}
      <button
        className="btn sub-btn"
        disabled={!ready}
        title={ready ? 'Folha de sprites' : 'Selecione uma imagem em Recurso'}
        onClick={() => toggle(true)}
      >
        <Grid2X2 />
        Editar quadros
      </button>
      {ready && open && <SheetDialog mesh={mesh} asset={asset} close={() => toggle(false)} apply={apply} />}
    </>
  )
}

// Um intervalo contínuo precisa de no máximo três retângulos, mesmo em uma folha grande.
function selection(s: SpriteSheet) {
  const { columns, rows } = s
  const a = spriteUV(s, s.fixed ?? s.start),
    b = spriteUV(s, s.fixed ?? s.end)
  const rect = (x: number, y: number, w: number, h = 1) => (
    <i
      style={{
        left: (x / columns) * 100 + '%',
        top: (y / rows) * 100 + '%',
        width: (w / columns) * 100 + '%',
        height: (h / rows) * 100 + '%',
      }}
    />
  )
  if (a.row === b.row) return rect(a.column, a.row, b.column - a.column + 1)
  return (
    <>
      {rect(a.column, a.row, columns - a.column)}
      {b.row > a.row + 1 && rect(0, a.row + 1, columns, b.row - a.row - 1)}
      {rect(0, b.row, b.column + 1)}
    </>
  )
}

function SheetDialog({ mesh, asset, close, apply }: Props & { asset: Asset; close: () => void }) {
  const [s, set] = useState(() => spriteSheet(mesh))
  const [fps, rate] = useState(mesh.fps)
  const [playing, play] = useState(true)
  const [frame, show] = useState(s.fixed ?? s.start)
  const [size, measure] = useState({ w: 0, h: 0 })
  const [failed, fail] = useState(false)
  const drag = useRef<number | undefined>(undefined)
  const elapsed = useRef(0)
  const { rows, columns, start, end } = s
  const last = columns * rows - 1
  const fixed = s.fixed !== undefined
  const canPlay = !fixed && end > start && fps > 0
  const running = playing && canPlay
  const invalid = columns > size.w || rows > size.h
  const update = (patch: Partial<SpriteSheet>) => {
    const next = { ...s, ...patch }
    set(next)
    show(next.fixed ?? next.start)
    elapsed.current = 0
    play(true)
  }
  const resize = (columns: number, rows: number) => {
    columns = Math.round(columns)
    rows = Math.round(rows)
    const n = columns * rows - 1
    update({
      columns,
      rows,
      start: Math.min(start, n),
      end: end === last ? n : Math.min(end, n),
      fixed: s.fixed === undefined ? undefined : Math.min(n, s.fixed),
    })
  }
  useEffect(() => {
    if (!running) return
    const origin = performance.now() - elapsed.current * 1000
    let raf = 0
    const tick = (now: number) => {
      elapsed.current = Math.max(0, now - origin) / 1000
      show(spriteFrame(s, fps, elapsed.current))
      if (!s.loop && elapsed.current * fps >= (s.end - s.start) * (s.pingpong ? 2 : 1)) {
        elapsed.current = 0
        play(false)
      } else raf = requestAnimationFrame(tick)
    }
    raf = requestAnimationFrame(tick)
    return () => cancelAnimationFrame(raf)
  }, [running, s, fps])
  const step = (dir: number) => {
    if (fixed) {
      update({ fixed: (frame + dir + last + 1) % (last + 1) })
      return
    }
    const length = end - start + 1
    const next = start + ((frame - start + dir + length) % length)
    play(false)
    show(next)
    elapsed.current = fps ? (next - start) / fps : 0
  }
  type Pointer = PointerEvent<HTMLDivElement>
  const cell = (ev: Pointer) => {
    const r = ev.currentTarget.getBoundingClientRect()
    const at = (v: number, n: number) => Math.max(0, Math.min(n - 1, Math.floor(n * v)))
    return at((ev.clientX - r.left) / r.width, columns) + columns * at((ev.clientY - r.top) / r.height, rows)
  }
  const choose = (index: number) => {
    const anchor = drag.current ?? index
    if (fixed) update({ fixed: index })
    else update({ start: Math.min(index, anchor), end: Math.max(index, anchor) })
    play(false)
    show(index)
  }
  const done = () => {
    drag.current = undefined
    show(s.fixed ?? start)
    play(true)
  }
  const { column, row } = spriteUV(s, frame)
  const ratio = size.w / (size.h || 1) || 1
  const fit = (aspect: number) => ({ aspectRatio: aspect, width: 'min(100cqw, ' + aspect * 100 + 'cqh)' })
  const confirm = () => {
    apply(last === 0 ? undefined : s, fps)
    close()
  }
  return (
    <Modal
      title="Folha de sprites"
      close={close}
      wide="sprite-dialog"
      actions={
        <>
          <button className="btn" onClick={() => resize(1, 1)}>
            Imagem inteira
          </button>
          <div className="grow" />
          <button className="btn" onClick={close}>
            Cancelar
          </button>
          <button className="btn primary" disabled={invalid || failed} onClick={confirm}>
            Aplicar
          </button>
        </>
      }
    >
      <div className="sp-left">
        <div className="sp-title">
          <b>{asset.name}</b>
          <span>
            {size.w} × {size.h} px
          </span>
        </div>
        <div className="sp-stage">
          <div
            className="sp-board"
            style={{ ...fit(ratio), '--cols': columns, '--rows': rows } as CSSProperties}
            onPointerDown={(ev) => {
              if (ev.button !== 0 || drag.current !== undefined) return
              ev.preventDefault()
              ev.currentTarget.setPointerCapture(ev.pointerId)
              drag.current = ev.shiftKey ? start : cell(ev)
              choose(cell(ev))
            }}
            onPointerMove={(ev) => {
              if (drag.current !== undefined) choose(cell(ev))
            }}
            onPointerUp={done}
            onPointerCancel={done}
          >
            <img
              src={asset.data}
              alt={asset.name}
              draggable={false}
              onError={() => fail(true)}
              onLoad={(ev) =>
                measure({ w: ev.currentTarget.naturalWidth, h: ev.currentTarget.naturalHeight })
              }
            />
            {selection(s)}
            <span style={{ left: (column / columns) * 100 + '%', top: (row / rows) * 100 + '%' }} />
          </div>
        </div>
        <div className="sp-caption">
          {failed ? (
            <span className="err">Não foi possível carregar a imagem.</span>
          ) : invalid ? (
            <span className="err">A grade precisa de pelo menos um pixel por quadro.</span>
          ) : fixed ? (
            'Clique no quadro que deseja exibir.'
          ) : (
            'Arraste do primeiro ao último quadro. Shift + clique ajusta o fim.'
          )}
          {!invalid && (
            <span>
              {+(size.w / columns).toFixed(2)} × {+(size.h / rows).toFixed(2)} px
            </span>
          )}
        </div>
      </div>
      <div className="sp-controls">
        <div className="sp-preview">
          <div style={fit((ratio * rows) / columns)}>
            <img
              src={asset.data}
              alt={'Prévia do quadro ' + (frame + 1)}
              draggable={false}
              style={{
                left: -column * 100 + '%',
                top: -row * 100 + '%',
                width: columns * 100 + '%',
                height: rows * 100 + '%',
              }}
            />
          </div>
        </div>
        <div className="sp-playback">
          <Icon title="Quadro anterior" icon={StepBack} size={14} onClick={() => step(-1)} />
          <Icon
            title={running ? 'Pausar prévia' : 'Reproduzir prévia'}
            icon={running ? Pause : Play}
            size={14}
            disabled={!canPlay}
            onClick={() => play(!playing)}
          />
          <Icon title="Próximo quadro" icon={StepForward} size={14} onClick={() => step(1)} />
          <output>
            {frame + 1} / {last + 1}
          </output>
        </div>
        <div className="sp-pair">
          <label>
            Colunas
            <Num label="Colunas" min={1} max={512} step={1} value={columns} change={(v) => resize(v, rows)} />
          </label>
          <label>
            Linhas
            <Num label="Linhas" min={1} max={512} step={1} value={rows} change={(v) => resize(columns, v)} />
          </label>
        </div>
        <div className="sp-modes">
          <button aria-pressed={!fixed} onClick={() => update({ fixed: undefined })}>
            Animação
          </button>
          <button aria-pressed={fixed} onClick={() => update({ fixed: frame })}>
            Quadro fixo
          </button>
        </div>
        {fixed ? (
          <label>
            Número do quadro
            <Num
              label="Número do quadro"
              min={1}
              max={last + 1}
              step={1}
              value={frame + 1}
              change={(v) => update({ fixed: Math.round(v) - 1 })}
            />
          </label>
        ) : (
          <>
            <div className="sp-pair">
              <label>
                Quadro inicial
                <Num
                  label="Quadro inicial"
                  min={1}
                  max={last + 1}
                  step={1}
                  value={start + 1}
                  change={(v) => update({ start: Math.round(v) - 1, end: Math.max(end, Math.round(v) - 1) })}
                />
              </label>
              <label>
                Quadro final
                <Num
                  label="Quadro final"
                  min={1}
                  max={last + 1}
                  step={1}
                  value={end + 1}
                  change={(v) =>
                    update({ end: Math.round(v) - 1, start: Math.min(start, Math.round(v) - 1) })
                  }
                />
              </label>
            </div>
            <label className="sp-rate">
              Quadros por segundo
              <Num
                label="Quadros por segundo"
                min={0}
                max={120}
                step={1}
                value={fps}
                change={(v) => {
                  rate(v)
                  update({})
                }}
              />
            </label>
            <div className="sp-options">
              <label>
                <input
                  type="checkbox"
                  checked={s.loop}
                  onChange={(ev) => update({ loop: ev.target.checked })}
                />
                Repetir
              </label>
              <label>
                <input
                  type="checkbox"
                  checked={s.pingpong}
                  onChange={(ev) => update({ pingpong: ev.target.checked })}
                />
                Ida e volta
              </label>
            </div>
          </>
        )}
      </div>
    </Modal>
  )
}
