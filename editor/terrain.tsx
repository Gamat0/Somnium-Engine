// SPDX-License-Identifier: MIT
import { useMemo, useRef, useState } from 'react'
import { createPortal } from 'react-dom'
import {
  ArrowDown,
  ArrowUp,
  Brush,
  Dices,
  Download,
  Eye,
  Grid3X3,
  Minus,
  Mountain,
  Orbit,
  Redo2,
  RotateCcw,
  Scissors,
  Undo2,
  Upload,
  Waves,
} from 'lucide-react'
import type { Entity } from '../engine/model'
import { part } from '../engine/model'
import {
  defaultTerrainRecipe,
  generateTerrain,
  resizeHeights,
  readRaw,
  writeRaw,
} from '../engine/terrain-generator'
import type { TerrainRecipe, RawOptions } from '../engine/terrain-generator'
import { encodeWeights, resizeSurface, terrainWeights } from '../engine/terrain-surface'
import { Color, Modal, Num, Select } from './ui'
import { TerrainPreview } from './terrain-preview'
import type { TerrainTool } from './terrain-preview'
import './terrain.css'

type Surface = NonNullable<Entity['terrain']>
type Draft = Surface & {
  heights: number[]
  generator: TerrainRecipe
  width: number
  depth: number
  source: 'Gerado' | 'Pintado' | 'Salvo' | 'RAW'
}
type Props = { entity: Entity; change: (edit: (o: Entity) => void) => void }
const modes = { hills: 'Colinas', mountains: 'Montanhas', dunes: 'Dunas', island: 'Ilha', flat: 'Plano' }
const tools = [
  ['orbit', 'Orbitar', Orbit],
  ['raise', 'Elevar', ArrowUp],
  ['lower', 'Baixar', ArrowDown],
  ['smooth', 'Suavizar', Waves],
  ['level', 'Nivelar', Minus],
  ['layer', 'Pintar', Brush],
  ['hole', 'Recortar', Scissors],
] as const
const palette = ['#6b9852', '#b09067', '#6b7077', '#e1e5df']
const limit = (v: number, min: number, max: number) => Math.min(max, Math.max(min, v))
function initial(entity: Entity): Draft {
  const old = entity.terrain!
  const [x, y, z] = entity.scale
  const detail = old.heights ? old.detail : [32, 64, 128].includes(old.detail) ? old.detail : 64
  const generator = { ...defaultTerrainRecipe, ...old.generator }
  const seed = limit(Math.round(old.seed), -1e6, 1e6)
  const draft = { ...old }
  resizeSurface(draft, detail)
  return {
    ...draft,
    seed,
    detail,
    generator,
    width: Math.abs(x) || 1,
    depth: Math.abs(z) || 1,
    height: Math.abs(old.height * (y || 1)),
    heights: Array.from(
      old.heights ? resizeHeights(old.heights, detail + 1) : generateTerrain(detail, seed, generator),
    ),
    source: old.heights ? 'Salvo' : 'Gerado',
  }
}
function sculpt(
  d: Draft,
  tool: TerrainTool,
  u: number,
  v: number,
  radius: number,
  strength: number,
  level: number,
  layer: number,
  reverse: boolean,
) {
  const n = d.detail,
    side = n + 1
  const radiusWorld = Math.min(d.width, d.depth) * radius
  const rx = Math.max(0.76, (radiusWorld / d.width) * n),
    rz = Math.max(0.76, (radiusWorld / d.depth) * n)
  const cx = u * n,
    cz = v * n
  const holes = tool === 'hole' ? new Set(d.holes) : undefined
  const weights = tool === 'layer' ? (terrainWeights(d) ?? new Uint8Array(4 * side * side)) : undefined
  const heights = weights || holes ? d.heights : d.heights.slice()
  const max = holes ? n - 1 : n
  const shift = holes ? 0.5 : 0
  for (let z = Math.max(0, Math.floor(cz - rz - shift)); z <= Math.min(max, cz + rz); z++)
    for (let x = Math.max(0, Math.floor(cx - rx - shift)); x <= Math.min(max, cx + rx); x++) {
      const distance = Math.hypot((x + shift - cx) / rx, (z + shift - cz) / rz)
      if (distance > 1) continue
      const i = x + z * side
      const falloff = (1 - distance * distance) ** 2 * strength
      if (holes) {
        if (reverse) holes.delete(x + z * n)
        else holes.add(x + z * n)
      } else if (weights) {
        let left = 255
        for (let k = 0; k < 4; k++) {
          const j = i * 4 + k
          const target = !reverse && k === layer ? 255 : 0
          weights[j] = Math.min(left, Math.round(weights[j] + (target - weights[j]) * falloff))
          left -= weights[j]
        }
      } else if (tool === 'smooth') {
        const a = d.heights
        const avg =
          (a[x ? i - 1 : i] + a[x < n ? i + 1 : i] + a[z ? i - side : i] + a[z < n ? i + side : i]) / 4
        heights[i] += (avg - a[i]) * falloff
      } else if (tool === 'level') heights[i] += (level - heights[i]) * falloff
      else heights[i] = limit(heights[i] + ((tool === 'lower') !== reverse ? -1 : 1) * falloff * 0.2, 0, 1)
    }
  const out = { ...d, heights, source: 'Pintado' as const }
  if (holes) out.holes = [...holes].sort((a, b) => a - b)
  if (weights) {
    out.paint = encodeWeights(weights)
    out.layers = d.layers ?? palette
  }
  return out
}

export function TerrainFields({ entity, change }: Props) {
  const t = entity.terrain!
  const [open, setOpen] = useState(false)
  return (
    <>
      <button className="btn sub-btn" onClick={() => setOpen(true)}>
        <Mountain size={15} />
        Editar terreno
      </button>
      <small>
        {t.generator ? modes[t.generator.preset] : 'Relevo'} · {t.detail + 1} × {t.detail + 1} ·{' '}
        {t.solid ? 'Com colisão' : 'Sem colisão'}
      </small>
      <Color
        label="Cor do topo"
        value={t.color}
        change={(color) =>
          change((o) => {
            o.terrain!.color = color
          })
        }
      />
      {open &&
        createPortal(
          <Landscape entity={entity} change={change} close={() => setOpen(false)} />,
          document.body,
        )}
    </>
  )
}
function Landscape({ entity, change, close }: Props & { close: () => void }) {
  const [draft, setDraft] = useState(() => initial(entity))
  const head = useRef(draft)
  const [tool, setTool] = useState<TerrainTool>('orbit')
  const [radius, setRadius] = useState(0.1),
    [strength, setStrength] = useState(0.45),
    [level, setLevel] = useState(0.45)
  const [layer, setLayer] = useState(0)
  const [wire, setWire] = useState(false),
    [top, setTop] = useState(false),
    [reset, setReset] = useState(0)
  const [raw, setRaw] = useState<RawOptions>({ bits: 16, littleEndian: true, flip: false })
  const [error, report] = useState('')
  const [busy, setBusy] = useState(false)
  const input = useRef<HTMLInputElement>(null)
  const log = useRef({ past: [] as Draft[], future: [] as Draft[], group: '', time: 0 }).current
  const canCollide =
    !entity.collider?.triangleMesh && !entity.parent && entity.rotation.every((v) => v === 0) && entity.scale[0] !== 0 && entity.scale[2] !== 0
  const y = Math.abs(entity.scale[1]) || 1
  const view = useMemo<Entity>(
    () => ({
      ...entity,
      mesh: entity.mesh ?? part('mesh'),
      terrain: draft,
      scale: [draft.width, 1, draft.depth],
    }),
    [draft, entity],
  )
  const recipe = draft.generator
  const side = draft.detail + 1
  const sizes = [
    ...new Set(
      [33, 65, 129, entity.terrain!.detail + 1].filter(
        (v) => v !== entity.terrain!.detail + 1 || !!entity.terrain!.heights || [33, 65, 129].includes(v),
      ),
    ),
  ].sort((a, b) => a - b)
  function replace(next: Draft) {
    head.current = next
    report('')
    setDraft(next)
  }
  function commit(next: Draft, group = '') {
    const now = performance.now()
    if (!group || group !== log.group || (!group.startsWith('stroke') && now - log.time > 900)) {
      log.past.push(head.current)
      if (log.past.length > 32) log.past.shift()
    }
    log.group = group
    log.time = now
    log.future = []
    replace(next)
  }
  function history(redo = false) {
    const dest = (redo ? log.future : log.past).pop()
    if (!dest) return
    ;(redo ? log.past : log.future).push(head.current)
    log.group = ''
    replace(dest)
  }
  function regenerate(delta: Partial<TerrainRecipe>, seed = head.current.seed, group = '') {
    const d = head.current,
      generator = { ...d.generator, ...delta }
    commit(
      {
        ...d,
        seed,
        generator,
        heights: Array.from(generateTerrain(d.detail, seed, generator)),
        source: 'Gerado',
      },
      group,
    )
  }
  function resize(size: number) {
    const d = { ...head.current }
    resizeSurface(d, size - 1)
    d.detail = size - 1
    d.heights = Array.from(
      d.source === 'Gerado' ? generateTerrain(d.detail, d.seed, d.generator) : resizeHeights(d.heights, size),
    )
    commit(d)
  }
  function apply() {
    const { width, depth, source, ...terrain } = head.current
    terrain.height = terrain.height / y
    change((o) => {
      o.terrain = terrain
      o.scale = [o.scale[0] < 0 ? -width : width, o.scale[1] || 1, o.scale[2] < 0 ? -depth : depth]
      o.mesh ??= part('mesh')
      o.mesh.shape = 'terrain'
    })
    close()
  }
  async function importFile(file: File) {
    setBusy(true)
    try {
      if (file.size > 4097 * 4097 * (raw.bits / 8))
        throw Error('O limite do RAW é de 4.097 amostras por lado.')
      const data = await file.arrayBuffer()
      commit({
        ...head.current,
        heights: Array.from(readRaw(data, head.current.detail + 1, raw)),
        source: 'RAW',
      })
    } catch (reason) {
      report(reason instanceof Error ? reason.message : 'Não foi possível ler o mapa.')
    } finally {
      setBusy(false)
    }
  }
  function exportFile() {
    const link = document.createElement('a')
    link.href = URL.createObjectURL(new Blob([writeRaw(Float32Array.from(draft.heights), raw)]))
    link.download = entity.name + '-' + side + '-' + raw.bits + '.raw'
    link.click()
    setTimeout(() => URL.revokeObjectURL(link.href), 1000)
  }
  const slider = (
    label: string,
    value: number,
    min: number,
    max: number,
    step: number,
    change: (v: number) => void,
  ) => (
    <div className="tr-slider">
      <span>{label}</span>
      <input
        type="range"
        aria-label={'Ajustar ' + label}
        {...{ value, min, max, step }}
        onChange={(e) => change(+e.target.value)}
      />
      <Num
        {...{ label, value, min, max, step }}
        change={(v) => {
          const next = step === 1 ? Math.round(v) : v
          if (value !== next) change(next)
        }}
      />
    </div>
  )
  const setting = (
    key: Exclude<keyof TerrainRecipe, 'preset'>,
    label: string,
    min: number,
    max: number,
    step = 1,
  ) =>
    slider(label, recipe[key], min, max, step, (v) =>
      regenerate(
        { [key]: key === 'terraces' && v === 1 ? (recipe.terraces ? 0 : 2) : v },
        head.current.seed,
        key,
      ),
    )
  const isBrush = tool !== 'orbit'
  return (
    <Modal
      title="Editar terreno"
      close={close}
      wide="terrain-window"
      actions={
        <>
          <span className="tr-status" role="status">
            {error || draft.source + ' · ' + side + ' × ' + side + ' amostras'}
          </span>
          <button className="btn" onClick={close}>
            Cancelar
          </button>
          <button className="btn primary" disabled={busy} onClick={apply}>
            Aplicar
          </button>
        </>
      }
    >
      <div
        className="terrain-work"
        onKeyDown={(e) => {
          if (
            !(e.ctrlKey || e.metaKey) ||
            !['z', 'y'].includes(e.key.toLowerCase()) ||
            (e.target instanceof HTMLInputElement && e.target.type === 'number')
          )
            return
          e.preventDefault()
          history(e.shiftKey || e.key.toLowerCase() === 'y')
        }}
      >
        <div className="tr-left">
          <div className="tr-bar">
            {tools.map(([mode, label, Glyph]) => (
              <button
                key={mode}
                title={label}
                aria-label={label}
                aria-pressed={tool === mode}
                onClick={() => setTool(mode)}
              >
                <Glyph size={16} />
                {mode === tool && label}
              </button>
            ))}
            <i />
            <button
              title="Desfazer no terreno"
              aria-label="Desfazer no terreno"
              disabled={!log.past.length}
              onClick={() => history()}
            >
              <Undo2 size={16} />
            </button>
            <button
              title="Refazer no terreno"
              aria-label="Refazer no terreno"
              disabled={!log.future.length}
              onClick={() => history(true)}
            >
              <Redo2 size={16} />
            </button>
          </div>
          <div className="tr-view">
            <TerrainPreview
              entity={view}
              tool={tool}
              radius={radius}
              top={top}
              wire={wire}
              reset={reset}
              stroke={(x, z, reverse, index) =>
                commit(
                  sculpt(head.current, tool, x, z, radius, strength, level, layer, reverse),
                  'stroke' + index,
                )
              }
            />
            <div className="tr-bar tr-corner">
              <button title="Vista superior" aria-pressed={top} onClick={() => setTop(!top)}>
                <Eye size={14} />
                {top ? 'Superior' : '3D'}
              </button>
              <button title="Mostrar malha" aria-pressed={wire} onClick={() => setWire(!wire)}>
                <Grid3X3 size={14} />
              </button>
              <button
                title="Restaurar vista"
                onClick={() => {
                  setTop(false)
                  setReset(reset + 1)
                }}
              >
                <RotateCcw size={14} />
              </button>
            </div>
            <span className="tr-caption">
              {draft.width} × {draft.depth} m ·{' '}
              {(2 * (draft.detail ** 2 - (draft.holes?.length ?? 0))).toLocaleString('pt-BR')} triângulos
            </span>
          </div>
          <div className="tr-brush">
            {isBrush && (
              <>
                {slider('Raio (%)', Math.round(radius * 100), 1, 45, 1, (v) => setRadius(v / 100))}
                {tool !== 'hole' &&
                  slider('Força (%)', Math.round(strength * 100), 1, 100, 1, (v) => setStrength(v / 100))}
                {tool === 'level' &&
                  slider('Nível (%)', Math.round(level * 100), 0, 100, 1, (v) => setLevel(v / 100))}
                {tool === 'layer' && (
                  <div className="tr-layers">
                    {(draft.layers ?? palette).map((color, i) => (
                      <button
                        key={i}
                        style={{ background: color }}
                        aria-pressed={layer === i}
                        aria-label={'Camada ' + (i + 1)}
                        onClick={() => setLayer(i)}
                      />
                    ))}
                    <input
                      type="color"
                      aria-label="Cor da camada"
                      value={(draft.layers ?? palette)[layer]}
                      onChange={(e) => {
                        const layers = [...(draft.layers ?? palette)]
                        layers[layer] = e.target.value
                        commit({ ...draft, layers }, 'layer' + layer)
                      }}
                    />
                  </div>
                )}
              </>
            )}
            <small>
              {tool === 'orbit'
                ? 'Arraste para girar. Use a roda para aproximar ou afastar.'
                : tool === 'hole'
                  ? 'Clique para abrir um recorte. Shift + clique fecha o recorte.'
                  : tool === 'layer'
                    ? 'Pinte com a camada escolhida. Segure Shift para apagar.'
                    : 'Arraste para esculpir. Use o botão direito para girar a vista.'}
            </small>
          </div>
        </div>
        <div className="tr-controls">
          <h3>Dimensões</h3>
          <div className="tr-size">
            {(
              [
                ['width', 'Largura X'],
                ['depth', 'Fundo Z'],
                ['height', 'Altura Y'],
              ] as const
            ).map(([key, label]) => (
              <label key={key}>
                {label}
                <Num
                  label={label}
                  min={key === 'height' ? 0 : 0.01}
                  max={key === 'height' ? Math.min(1e6, 1e6 * y) : 1e6}
                  value={draft[key]}
                  change={(v) => {
                    if (head.current[key] !== v) commit({ ...head.current, [key]: v }, key)
                  }}
                />
              </label>
            ))}
          </div>
          <label>
            Resolução
            <Select
              label="Resolução do terreno"
              value={String(side)}
              options={sizes.map((n) => [String(n), n + ' × ' + n])}
              change={(v) => resize(+v)}
            />
          </label>
          <label
            title={
              canCollide
                ? 'A superfície substitui a caixa de colisão no movimento.'
                : entity.collider?.triangleMesh
                  ? 'Remova a malha de colisão para ativar a colisão do terreno.'
                  : 'Exige um objeto raiz sem rotação e com escalas X e Z diferentes de zero.'
            }
          >
            Colisão do terreno
            <input
              type="checkbox"
              checked={draft.solid ?? false}
              disabled={!canCollide && !draft.solid}
              onChange={(e) => commit({ ...draft, solid: e.target.checked })}
            />
          </label>
          <h3>Gerador</h3>
          <label>
            Relevo
            <Select
              label="Relevo"
              value={recipe.preset}
              options={Object.entries(modes)}
              change={(v) => regenerate({ preset: v as TerrainRecipe['preset'] })}
            />
          </label>
          <div className="tr-seed">
            <span>Semente</span>
            <Num
              label="Semente do terreno"
              value={draft.seed}
              step={1}
              min={-1e6}
              max={1e6}
              change={(n) => {
                if (Math.round(n) !== head.current.seed) regenerate({}, Math.round(n), 'seed')
              }}
            />
            <button title="Sortear semente" onClick={() => regenerate({}, Math.floor(Math.random() * 1e6))}>
              <Dices size={15} />
            </button>
          </div>
          {setting('frequency', 'Frequência', 0.125, 32, 0.125)}
          {setting('erosion', 'Erosão', 0, 24)}
          {setting('terraces', 'Terraços', 0, 64)}
          <details>
            <summary>Ruído e deslocamento</summary>
            {setting('octaves', 'Oitavas', 1, 8)}
            {setting('persistence', 'Persistência', 0, 1, 0.01)}
            {setting('lacunarity', 'Lacunaridade', 1, 4, 0.05)}
            {setting('offsetX', 'Deslocar X', -4096, 4096, 0.01)}
            {setting('offsetZ', 'Deslocar Z', -4096, 4096, 0.01)}
          </details>
          <button className="btn tr-regen" onClick={() => regenerate({})}>
            <RotateCcw size={14} />
            Gerar novamente
          </button>
          {draft.source !== 'Gerado' && (
            <small>Ajustar a geração substitui o relevo atual. Use Desfazer para recuperá-lo.</small>
          )}
          <details>
            <summary>Mapa de alturas RAW</summary>
            <label>
              Formato
              <Select
                label="Formato RAW"
                value={raw.bits === 8 ? '8' : raw.littleEndian ? '16le' : '16be'}
                options={[
                  ['16le', '16 bits · Little Endian'],
                  ['16be', '16 bits · Big Endian'],
                  ['8', '8 bits'],
                ]}
                change={(v) => setRaw({ ...raw, bits: v === '8' ? 8 : 16, littleEndian: v !== '16be' })}
              />
            </label>
            <label>
              Inverter verticalmente
              <input
                type="checkbox"
                checked={raw.flip}
                onChange={(e) => setRaw({ ...raw, flip: e.target.checked })}
              />
            </label>
            <input
              ref={input}
              hidden
              type="file"
              accept=".raw,.r16,.r8"
              onChange={(e) => {
                const f = e.target.files?.[0]
                if (f) void importFile(f)
                e.target.value = ''
              }}
            />
            <div className="tr-files">
              <button className="btn" disabled={busy} onClick={() => input.current?.click()}>
                <Upload size={14} />
                Importar RAW
              </button>
              <button className="btn" onClick={exportFile}>
                <Download size={14} />
                Exportar RAW
              </button>
            </div>
            <small>
              Grade quadrada sem cabeçalho, reamostrada para {side} × {side}.
            </small>
          </details>
        </div>
      </div>
    </Modal>
  )
}
