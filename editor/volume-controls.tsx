// SPDX-License-Identifier: MIT
import { useState } from 'react'
import { Plus, SlidersHorizontal, Trash2 } from 'lucide-react'
import { clone, maxSceneVolumes, type Project, type Scene, type Volume } from '../engine/model'
import { volumeChannels } from '../engine/volume-api'
import type { Edit } from './history'
import { neutralVolume, templateLooks } from './template-looks'
import { Color, Field, Num, Section, Select } from './ui'
type Channel = keyof typeof volumeChannels

const titles: Record<Channel, string> = {
  exposure: 'Exposição EV',
  contrast: 'Contraste',
  saturation: 'Saturação',
  temperature: 'Temperatura',
  tint: 'Filtro de cor',
  filmic: 'Curva fílmica',
  whiteTint: 'Verde / rosa',
  hue: 'Matiz',
  vignette: 'Vinheta',
  vignetteColor: 'Cor da vinheta',
  vignetteSmoothness: 'Suavidade',
  vignetteX: 'Centro X',
  vignetteY: 'Centro Y',
  bloom: 'Intensidade',
  threshold: 'Limiar',
  spread: 'Dispersão',
  bloomTint: 'Cor do brilho',
  distortion: 'Distorção',
  lensX: 'Centro óptico X',
  lensY: 'Centro óptico Y',
  lensAxisX: 'Eixo X',
  lensAxisY: 'Eixo Y',
  lensScale: 'Escala da lente',
  fringe: 'Aberração',
  grain: 'Granulação',
  grainResponse: 'Resposta',
  splitShadows: 'Sombras',
  splitHighlights: 'Realces',
  splitBalance: 'Balanço',
  mixRR: 'R ← R',
  mixRG: 'R ← G',
  mixRB: 'R ← B',
  mixGR: 'G ← R',
  mixGG: 'G ← G',
  mixGB: 'G ← B',
  mixBR: 'B ← R',
  mixBG: 'B ← G',
  mixBB: 'B ← B',
  liftR: 'Lift R',
  liftG: 'Lift G',
  liftB: 'Lift B',
  liftW: 'Lift W',
  gammaR: 'Gamma R',
  gammaG: 'Gamma G',
  gammaB: 'Gamma B',
  gammaW: 'Gamma W',
  gainR: 'Gain R',
  gainG: 'Gain G',
  gainB: 'Gain B',
  gainW: 'Gain W',
}
const wheels: [string, Channel[]][] = [
  ['Lift (sombras)', ['liftR', 'liftG', 'liftB', 'liftW']],
  ['Gamma (meios-tons)', ['gammaR', 'gammaG', 'gammaB', 'gammaW']],
  ['Gain (luzes)', ['gainR', 'gainG', 'gainB', 'gainW']],
]
const groups: [string, Channel[]][] = [
  [
    'Ajuste de cor',
    ['exposure', 'contrast', 'saturation', 'temperature', 'whiteTint', 'hue', 'tint', 'filmic'],
  ],
  ['Bloom', ['bloom', 'threshold', 'spread', 'bloomTint']],
  ['Vinheta', ['vignette', 'vignetteColor', 'vignetteSmoothness', 'vignetteX', 'vignetteY']],
  [
    'Óptica e película',
    [
      'distortion',
      'lensX',
      'lensY',
      'lensAxisX',
      'lensAxisY',
      'lensScale',
      'fringe',
      'grain',
      'grainResponse',
    ],
  ],
  ['Misturador RGB', ['mixRR', 'mixRG', 'mixRB', 'mixGR', 'mixGG', 'mixGB', 'mixBR', 'mixBG', 'mixBB']],
  ['Tonalização dividida', ['splitShadows', 'splitHighlights', 'splitBalance']],
  ...wheels,
]
const fallback: Partial<Volume> = {
  ...neutralVolume(),
  vignetteColor: '#000000',
  bloomTint: '#ffffff',
  vignetteX: 0.5,
  vignetteY: 0.5,
  vignetteSmoothness: 0.44,
  lensX: 0.5,
  lensY: 0.5,
  lensAxisX: 1,
  lensAxisY: 1,
  lensScale: 1,
  mixRR: 1,
  mixGG: 1,
  mixBB: 1,
  splitShadows: '#808080',
  splitHighlights: '#808080',
  liftR: 1,
  liftG: 1,
  liftB: 1,
  liftW: 0,
  gammaR: 1,
  gammaG: 1,
  gammaB: 1,
  gammaW: 0,
  gainR: 1,
  gainG: 1,
  gainB: 1,
  gainW: 0,
}
const all = Object.keys(titles) as Channel[]
const wheelFor = (key: Channel) => wheels.find(([, fields]) => fields.includes(key))?.[1]

function applies(v: Volume, key: Channel) {
  const wheel = wheelFor(key)
  if (!wheel) return v.overrides?.includes(key) ?? true
  return wheel.some((field) => v.overrides?.includes(field) ?? v[field] != null)
}

function setOverride(v: Volume, key: Channel, enabled: boolean) {
  const fields = wheelFor(key) ?? [key]
  if (!enabled) {
    // Perfis sem máscara aplicam os efeitos antigos e apenas os vetores já definidos.
    const mask = v.overrides ?? all.filter((k) => applies(v, k))
    v.overrides = mask.filter((k) => !fields.includes(k))
    return
  }
  for (const field of fields) {
    if (v[field] == null) Object.assign(v, { [field]: fallback[field] ?? 0 })
    if (v.overrides && !v.overrides.includes(field)) v.overrides.push(field)
  }
}

const cinema: Volume = {
  ...neutralVolume(),
  name: 'Cinema âmbar',
  overrides: wheels.flatMap(([, fields]) => fields),
  liftR: 0.97,
  liftG: 1,
  liftB: 1.04,
  liftW: 0.01,
  gammaR: 1.05,
  gammaG: 1,
  gammaB: 0.96,
  gammaW: 0.03,
  gainR: 1.1,
  gainG: 1.02,
  gainB: 0.91,
  gainW: 0.04,
}
const options: [string, string][] = [
  ['', 'Escolher estilo…'],
  ['clear', 'Neutro'],
  ['cinema-amber', cinema.name],
  ...templateLooks.slice(1).map((x) => [x.key, x.name] as [string, string]),
]

export function VolumeControls({
  p,
  s,
  edit,
}: {
  p: Project
  s: Scene
  edit: (fn: Edit, group?: string) => void
}) {
  const layers = s.volumes ?? []
  const [active, pick] = useState(layers.length - 1)
  const index = Math.max(0, Math.min(layers.length - 1, active))
  const current = layers[index]
  const limit = maxSceneVolumes(p, s)
  const change = (apply: (v: Volume) => void, key?: string) =>
    edit(
      (scene) => {
        const v = scene.volumes?.[index]
        if (v) apply(v)
      },
      key ? 'volume.' + s.id + '.' + index + '.' + key : undefined,
    )

  function replace(key: string) {
    if (!key) return
    const preset = key === 'cinema-amber' ? cinema : templateLooks.find((l) => l.key === key)?.profile
    if (!preset && key !== 'clear') return
    change((v) => {
      const next = preset ? clone(preset) : neutralVolume()
      for (const k of all) delete v[k]
      for (const k of all) if (next[k] != null) Object.assign(v, { [k]: next[k] })
      v.overrides = next.overrides
      v.name = next.name
      delete v.effects
    })
  }
  function add() {
    if (layers.length >= limit) return
    edit((scene) => {
      const list = (scene.volumes ??= [])
      const v = neutralVolume()
      v.priority = Math.max(0, ...list.map((other) => (other.priority ?? 0) + 1))
      v.name = 'Volume ' + (list.length + 1)
      list.push(v)
    })
    pick(layers.length)
  }
  function remove() {
    edit((scene) => {
      scene.volumes?.splice(index, 1)
      if (!scene.volumes?.length) delete scene.volumes
    })
    pick(Math.max(0, index - 1))
  }
  function control(key: Channel) {
    const label = titles[key],
      value = current[key] ?? fallback[key] ?? 0
    const range = volumeChannels[key]
    const on = applies(current, key)
    const update = (val: number | string) =>
      change((v) => {
        Object.assign(v, { [key]: val })
        setOverride(v, key, true)
      }, key)
    return (
      <div key={key} className="volume-row" data-active={on}>
        <input
          type="checkbox"
          checked={on}
          title={on ? 'Herdar ' + label : 'Substituir ' + label}
          aria-label={'Substituir ' + label}
          onChange={() => change((v) => setOverride(v, key, !on))}
        />
        {range === 'color' ? (
          <Color label={label} value={String(value)} change={update} />
        ) : (
          <Field label={label}>
            <Num
              label={label}
              value={Number(value)}
              min={range[0]}
              max={range[1]}
              step={0.01}
              change={update}
            />
          </Field>
        )}
      </div>
    )
  }
  return (
    <Section title="Volumes e pós-processamento" icon={SlidersHorizontal} initial={!!layers.length}>
      {current && (
        <>
          <Field label="Volume">
            <Select
              label="Volume selecionado"
              value={String(index)}
              options={layers.map((v, i) => [String(i), i + 1 + ' · ' + v.name])}
              change={(i) => pick(+i)}
            />
          </Field>
          <Field label="Ativo">
            <input
              type="checkbox"
              checked={current.enabled}
              onChange={() =>
                change((v) => {
                  v.enabled = !v.enabled
                })
              }
            />
          </Field>
          <Field label="Intensidade">
            <Num
              label="Peso do volume"
              min={0}
              max={1}
              step={0.01}
              value={current.weight}
              change={(n) =>
                change((v) => {
                  v.weight = n
                }, 'weight')
              }
            />
          </Field>
          <Field label="Predefinição">
            <Select label="Predefinição do volume" value="" options={options} change={replace} />
          </Field>
          <p className="hint">Desmarque um campo para herdar o valor das camadas anteriores.</p>
          {groups.map(([title, fields]) => (
            <details className="volume-fields" key={title}>
              <summary>{title}</summary>
              {wheelFor(fields[0]) && (
                <p className="hint">R, G e B ajustam a cor. W ajusta o nível. A seleção vale para o grupo.</p>
              )}
              {fields.map(control)}
            </details>
          ))}
          <button className="btn sub-btn" onClick={remove}>
            <Trash2 />
            Remover volume
          </button>
        </>
      )}
      <button disabled={layers.length >= limit} className="btn sub-btn" onClick={add}>
        <Plus />
        Adicionar volume global
      </button>
      {layers.length >= limit && <p className="hint">A composição atingiu o limite de 16 volumes.</p>}
    </Section>
  )
}
