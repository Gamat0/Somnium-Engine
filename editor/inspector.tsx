import { useRef } from 'react'
import type { Popup } from './menu'
import { useMenus } from './menu'
import { componentMenus } from './inspector-actions'
import { InspectorVector, ComponentFilter, ComponentPicker, useScaleLink } from './inspector-controls'
import { PhysicsFields } from './body-rotation'
import { TerrainFields } from './terrain'
import './inspector.css'
import type { Scripts } from './csharp'
import { materialFields, unlinkMaterial } from '../engine/materials'
import { materialDrag, VisibleFaces } from './material-controls'
import type { Materials } from './material-controls'
import { ScriptComponents } from './csharp-fields'
import { ClickEventAction } from './click-event'
import { SpriteControl } from './sprite-sheet'
import { SpriteLayers } from './sprite-layers'
import { behaviors, parameters } from '../extensions'
import { Camera, CodeXml, Globe2, Move3D, PackagePlus, Plus, X, Clapperboard, Paintbrush, Sun } from 'lucide-react'
import type { Component, Project, Scene, Entity, Vec, Rule } from '../engine/model'
import {
  activeBaseCamera, actions, defaults, defaultSourceRadius, events, isBaseCamera, maxSourceRadius, part, shapes, subtree,
} from '../engine/model'
import { VolumeControls } from './volume-controls'
import { CameraFields } from './camera-fields'
import { removeFromStacks } from './camera-stack'
import { componentNames, shapeNames, glyph } from './catalog'
import { Field, Icon, Num, Section, Select, Color } from './ui'
import type { Edit } from './history'
import type { PreviewTransform, Tool } from './viewport'
export interface Props {
  popup?: Popup
  cs?: Scripts
  prefabControls?: React.ReactNode
  materials?: Materials
  p: Project
  s: Scene
  e?: Entity
  previewTransform: PreviewTransform
  edit: (fn: Edit, group?: string) => void
  panel: (k: 'script' | 'animator' | 'assets') => void
  tool: (t: Tool) => void
  prefab: () => void
  camera: () => void
  select?: (id: string) => void
  component: (key: Component, target: Entity) => void
}
const descriptors: Record<string, string> = {
  shape: 'Forma',
  color: 'Cor',
  emission: 'Emissão',
  roughness: 'Rugosidade',
  metalness: 'Metálico',
  opacity: 'Opacidade',
  asset: 'Recurso',
  unlit: 'Sem luz',
  spriteLit: 'Receber luz 2D',
  spriteLayer: 'ID de ordenação',
  cast: 'Projeta sombra',
  tile: 'Repetição',
  text: 'Texto',
  frames: 'Quadros',
  fps: 'Quadros/s',
  clip: 'Clipe GLB',
  type: 'Tipo',
  size: 'Tamanho',
  offset: 'Deslocamento',
  gravity: 'Gravidade',
  velocity: 'Velocidade',
  mode: 'Modo',
  eye: 'Altura dos olhos',
  sensitivity: 'Sensibilidade',
  speed: 'Velocidade',
  jump: 'Salto',
  health: 'Vida',
  face: 'Olhar ao mover',
  projection: 'Projeção',
  nearClip: 'Corte próximo',
  farClip: 'Corte distante',
  backgroundColor: 'Fundo da câmera',
  postProcessing: 'Pós-processamento',
  fxaa: 'Suavizar bordas (FXAA)',
  enabled: 'Ativo',
  forceRenderingOff: 'Forçar ocultação',
  renderShadows: 'Sombras da câmera',
  cullingMask: 'Máscara visível',
  volumeMask: 'Máscara de volumes',
  volumeAnchor: 'Origem dos volumes',
  fov: 'Ângulo (°)',
  follow: 'Seguir',
  smoothing: 'Suavização',
  power: 'Intensidade',
  range: 'Alcance',
  innerRadius: 'Raio interno',
  outerAngle2D: 'Ângulo externo',
  innerAngle2D: 'Ângulo interno',
  falloff2D: 'Queda da luz',
  shadows: 'Sombras',
  shadowStrength: 'Força da sombra',
  hardShadows: 'Bordas rígidas',
  spotAngle: 'Abertura (°)',
  penumbra: 'Penumbra',
  volume: 'Volume',
  loop: 'Repetir',
  autoplay: 'Ao iniciar',
  spatial: 'Espacial',
  tone: 'Efeito',
  duration: 'Duração (s)',
  auto: 'Ao iniciar',
  pingpong: 'Ida e volta',
  end: 'Cor final',
  count: 'Quantidade',
  lifetime: 'Vida (s)',
  spread: 'Dispersão',
  target: 'Alvo',
  stop: 'Distância',
  grid: 'Célula',
  x: 'Centro X (%)',
  y: 'Centro Y (%)',
  width: 'Largura (%)',
  height: 'Altura (%)',
  background: 'Fundo',
  align: 'Alinhamento',
  cell: 'Célula',
  solid: 'Sólido',
  seed: 'Semente',
  detail: 'Divisões',
  ambient: 'Luz ambiente',
  sky: 'Céu',
  sun: 'Sol',
  sunSize: 'Diâmetro (°)',
  skyTint: 'Tonalidade',
  skyExposure: 'Exposição (EV)',
  skyClouds: 'Nuvens',
  skyHaze: 'Bruma',
  skyImage: 'Panorama',
  skyRotation: 'Giro (°)',
  aimFromRotation: 'Orientar por rotação',
  fog: 'Neblina',
  camera: 'Câmera',
}
type Pairs = [string, string][]
function choices(key: string, labels: string): Pairs {
  return key.split(' ').map((v, i) => [v, labels.split('|')[i]])
}
const enums: Record<string, Pairs> = {
  'mesh.shape': shapes.map((k) => [k, shapeNames[k][0]]),
  'controller.mode': choices(
    'top platform walk fly first',
    'Visão superior|Plataforma|Caminhar 3D|Voar 3D|Primeira pessoa',
  ),
  'camera.projection': choices('orthographic perspective', 'Ortográfica|Perspectiva'),
  'scene.sky': choices('clear lagoon skybox', 'Cor sólida|Lagoa|Skybox'),
  'light.type': choices('point sun spot ambient global2d spot2d', 'Ponto|Direcional|Refletor|Ambiente|Global 2D|Local 2D'),
  'sound.tone': choices('chime tap error jump none', 'Sino|Toque|Erro|Salto|Nenhum'),
  'ui.type': choices('label button bar image', 'Rótulo|Botão|Barra|Imagem'),
  'ui.align': choices('left center right', 'Esquerda|Centro|Direita'),
}
const limits: Record<string, [number, number, number]> = {
  spriteLayer: [-2147483648, 2147483647, 1],
  innerRadius: [0, 1e6, 0.1],
  outerAngle2D: [0, 360, 0.5],
  innerAngle2D: [0, 360, 0.5],
  falloff2D: [0, 1, 0.05],
  shadowStrength: [0, 1, 0.01],
  spotAngle: [1, 178, 1],
  penumbra: [0, 1, 0.01],
  sensitivity: [0.01, 5, 0.01],
  roughness: [0, 1, 0.05],
  metalness: [0, 1, 0.05],
  opacity: [0, 1, 0.05],
  volume: [0, 1, 0.05],
  fog: [0, 1, 0.001],
  sunSize: [0, 20, 0.1],
  skyExposure: [-4, 4, 0.1],
  skyClouds: [0, 1, 0.01],
  skyHaze: [0, 1, 0.01],
  skyRotation: [-360, 360, 1],
  tile: [0.01, 256, 0.1],
  frames: [1, 512, 1],
  fps: [0, 120, 1],
  fov: [5, 165, 1],
  nearClip: [0.001, 999999, 0.01],
  farClip: [0.01, 1000000, 0.1],
  cullingMask: [0, 65535, 1],
  volumeMask: [0, 65535, 1],
  smoothing: [0, 100, 0.5],
  power: [0, 100000, 0.1],
  duration: [0.01, 3600, 0.1],
  count: [1, 2000, 1],
  lifetime: [0.05, 100, 0.1],
  grid: [0.1, 50, 0.1],
  cell: [0.01, 100, 0.1],
  detail: [2, 128, 1],
}
const triggers: Record<Rule['when'], string> = {
  start: 'Ao iniciar',
  enter: 'Ao tocar',
  exit: 'Ao separar',
  interact: 'Ao interagir',
  key: 'Ao pressionar',
  timer: 'A cada intervalo',
  score: 'Pontos ≥',
  click: 'Ao clicar',
}
const effects: Record<Rule['action'], string> = {
  message: 'Mostrar texto',
  add: 'Somar pontos',
  win: 'Vencer',
  lose: 'Perder',
  destroy: 'Destruir',
  enable: 'Ativar',
  disable: 'Desativar',
  toggle: 'Inverter ativo',
  sound: 'Tocar áudio',
  scene: 'Trocar de cena',
  move: 'Deslocar',
  velocity: 'Dar velocidade',
  spawn: 'Criar prefab',
  restart: 'Reiniciar',
  color: 'Mudar cor',
  animate: 'Animar',
  set: 'Definir variável',
  damage: 'Causar dano',
}
const solarPositions: { label: string; rotation: Vec }[] = [
  { label: 'Manhã', rotation: [-16, -158, 0] },
  { label: 'Meio-dia', rotation: [-78, -180, 0] },
  { label: 'Entardecer', rotation: [-3, 159, 0] },
  { label: 'Noite', rotation: [24, 159, 0] },
]
function SolarPosition({ value, change }: { value: Vec; change: (rotation: Vec) => void }) {
  const current = solarPositions.findIndex(({ rotation }) => rotation.every((v, i) => v === value[i]))
  return (
    <Field label="Posição solar" title="Aplica uma rotação local à luz direcional.">
      <select
        value={current}
        aria-label="Posição solar"
        onChange={(ev) => {
          const preset = solarPositions[Number(ev.target.value)]
          if (preset) change([...preset.rotation])
        }}
      >
        <option disabled value={-1}>Personalizada</option>
        {solarPositions.map(({ label }, i) => <option key={label} value={i}>{label}</option>)}
      </select>
    </Field>
  )
}
function ScenePhysics({ scene, edit }: { scene: Scene; edit: Props['edit'] }) {
  const lastLimit = useRef(100)
  const flat = scene.mode === '2D'
  const axis = (key: 'gravityX' | 'gravity' | 'gravityZ', name: string) => {
    const label = 'Gravidade ' + name
    return (
      <Field label={label} title={'Aceleração no eixo ' + name + ' em m/s²'}>
        <Num
          label={label}
          precision={7}
          step={0.01}
          value={scene[key] ?? 0}
          change={(value) => edit((s) => { s[key] = value }, 'scene.' + key)}
        />
      </Field>
    )
  }
  return (
    <Section title="Física da cena" icon={Move3D}>
      {axis('gravityX', 'X')}
      {axis('gravity', 'Y')}
      {!flat && axis('gravityZ', 'Z')}
      {flat && (
        <Field label="Limitar translação" title="Limita o deslocamento total de cada corpo 2D por passo de física.">
          <input
            type="checkbox"
            checked={scene.maxTranslationSpeed2D !== undefined}
            onChange={(event) => {
              const enabled = event.target.checked
              if (!enabled) lastLimit.current = scene.maxTranslationSpeed2D ?? 100
              edit((s) => {
                if (enabled) s.maxTranslationSpeed2D = lastLimit.current
                else delete s.maxTranslationSpeed2D
              })
            }}
          />
        </Field>
      )}
      {flat && scene.maxTranslationSpeed2D !== undefined && (
        <Field
          label="Máx. por passo (m)"
          title="Distância máxima por passo. A 60 Hz, 1 metro por passo equivale a 60 m/s."
        >
          <Num
            label="Máx. por passo (m)"
            min={0.0001}
            max={3.4028234663852886e38}
            precision={7}
            value={scene.maxTranslationSpeed2D}
            change={(value) => edit((s) => { s.maxTranslationSpeed2D = value }, 'scene.maxTranslationSpeed2D')}
          />
        </Field>
      )}
    </Section>
  )
}

export function Inspector({
  s,
  p,
  e,
  previewTransform,
  edit,
  panel,
  tool,
  prefab,
  prefabControls,
  popup,
  camera,
  select,
  component,
  cs,
  materials,
}: Props) {
  const fallback = useMenus()
  const scaleLink = useScaleLink(e ? [e] : [])
  const all = Object.keys(defaults()) as Component[]
  const mutate = (fn: (x: Entity, s: Scene) => void, group = '') => {
    if (e)
      edit(
        (scene) =>
          fn(
            scene.entities.find((o) => o.id === e.id)!,
            scene,
          ),
        group && e.id + group,
      )
  }
  const change = (component: Component | 'scene', key: string, v: unknown) => {
    if (component === 'scene') {
      edit((scene) => {
        Object.assign(scene, { [key]: v })
      }, 'scene.' + key)
    } else
      mutate(
        (o) => {
          if (component === 'mesh' && key === 'shape' && o.mesh) {
            if (o.mesh.shape === 'model' || v === 'model') o.mesh.asset = ''
            if (v === 'model' || v === 'sprite' || v === 'text') unlinkMaterial(o.mesh)
          }
          Object.assign(o[component]!, { [key]: v })
          if (component === 'light' && key === 'type' && v === 'spot2d' && o.light && o.light.range <= 0)
            o.light.range = 5
          if (component === 'mesh' && key === 'shape' && v === 'terrain') o.terrain ??= part('terrain')
          if (component === 'controller' && key === 'mode' && o.collider)
            o.collider.gravity = v === 'platform' || v === 'walk' || v === 'first' ? 1 : 0
        },
        component + '.' + key,
      )
  }
  const targets: Pairs = s.entities.map((o) => [o.id, o.name])
  function property(c: Component | 'scene', k: string, v: unknown) {
    const label = c === 'terrain' && k === 'height' ? 'Altura' : (descriptors[k] ?? k)
    const ch = (n: unknown) => change(c, k, n)
    const key = c + '.' + k
    if (key === 'mesh.shadowMode') return null
    if (key === 'mesh.cast' && e?.mesh) {
      const modes: Pairs = [['off', 'Desativada'], ['normal', 'Ativada'], ['twoSided', 'Duas faces'], ['only', 'Somente sombra']]
      return (
        <Field label={label} key={key}>
          <Select label={label} options={modes} value={e.mesh.cast ? e.mesh.shadowMode ?? 'normal' : 'off'}
            change={(value) => mutate((o) => {
              if (!o.mesh) return
              o.mesh.cast = value !== 'off'
              if (value === 'twoSided' || value === 'only') o.mesh.shadowMode = value
              else delete o.mesh.shadowMode
            })} />
        </Field>
      )
    }
    let options = enums[key]
    if (key === 'controller.mode')
      options = options.filter(([v]) =>
        s.mode === '2D' ? ['top', 'platform'].includes(v) : !['top', 'platform'].includes(v),
      )
    if ((k === 'eye' || k === 'sensitivity') && e?.controller?.mode !== 'first') return null
    if (k === 'pipelineData') return null
    if (c === 'light') {
      if (k === 'sourceRadius') {
        if (s.mode !== '3D' || (e?.light?.type !== 'point' && e?.light?.type !== 'spot')) return null
        const label = 'Raio HDRP (m)'
        return (
          <Field key={key} label={label} title="Raio da fonte em metros no perfil HDRP. O padrão é 0,025 m.">
            <Num
              label={label}
              value={e.light.sourceRadius ?? defaultSourceRadius}
              min={0}
              max={maxSourceRadius}
              step={0.001}
              precision={6}
              change={ch}
            />
          </Field>
        )
      }
      if ((k === 'shadowStrength' || k === 'hardShadows') && (!e?.light?.shadows || !['sun','spot','point'].includes(e.light.type))) return null
      if (k === 'shadows' && e?.light?.type === 'ambient') return null
      if ((k === 'spotAngle' || k === 'penumbra') && e?.light?.type !== 'spot') return null
      if (k === 'spriteLayers') return null
      if (e?.light?.type === 'global2d' && !['type', 'enabled', 'color', 'power'].includes(k)) return null
      if (e?.light?.type === 'spot2d') {
        if (['aimFromRotation', 'shadows', 'spotAngle', 'penumbra'].includes(k)) return null
        if (k === 'range')
          return <Field key={key} label="Raio externo"><Num value={e.light.range} min={0} change={ch} /></Field>
      } else if (['innerRadius', 'innerAngle2D', 'outerAngle2D', 'falloff2D'].includes(k)) return null
    }
    if (c === 'camera') {
      if (['cameraStack', 'screenPasses', 'enabled', 'clearDepth', 'renderType'].includes(k)) return null
      if (e?.camera?.renderType === 'overlay' && ['postProcessing', 'volumeMask', 'volumeAnchor', 'fxaa', 'backgroundColor'].includes(k)) return null
    }
    if (k === 'aimFromRotation' && (s.sky === 'skybox' || s.sun === e?.id || e?.light?.type !== 'sun')) return null
    if (key === 'light.range' && e?.light?.type === 'sun') return null
    if (key === 'scene.sun')
      options = [['', 'Automático'], ...s.entities.filter((o) => o.light?.type === 'sun').map((o) => [o.id, o.name] as [string, string])]
    if (key === 'scene.skyImage')
      options = [['', 'Céu procedural'], ...p.assets.filter((a) => a.kind === 'image').map((a) => [a.id, a.name] as [string, string])]
    if (k === 'volumeAnchor') options = [['', 'Câmera'], ...targets]
    if (k === 'follow' || k === 'target')
      options = [['', k === 'target' ? 'Jogador' : 'Nenhum'], ...targets.filter(([id]) => id !== e?.id)]
    if (k === 'asset')
      options = [
        ['', 'Nenhum'],
        ...p.assets
          .filter(
            (a) =>
              a.kind ===
              (c === 'sound' ? 'audio' : c === 'mesh' && e?.mesh?.shape === 'model' ? 'model' : 'image'),
          )
          .map((a) => [a.id, a.name] as [string, string]),
      ]
    if (k === 'camera')
      options = [
        ['', 'Nenhuma'],
        ...s.entities.filter(isBaseCamera).map((o) => [o.id, o.name] as [string, string]),
      ]
    if (k === 'keys' || k === 'data' || k === 'code') return null
    if (c === 'mesh' && e?.mesh) {
      const m = e.mesh
      if (k === 'spriteSize') {
        if (m.shape !== 'sprite') return null
        const size = m.spriteSize ?? [1, 1]
        return ['Largura do sprite', 'Altura do sprite'].map((name, axis) => (
          <Field key={key + axis} label={name} title="Tamanho local, antes da escala do objeto.">
            <Num
              value={size[axis]}
              min={0.00001}
              step={0.01}
              precision={6}
              change={(n) => mutate((o) => {
                const next = (o.mesh!.spriteSize ??= [1, 1])
                next[axis] = n
              }, key + axis)}
            />
          </Field>
        ))
      }
      if (k === 'spriteFlip') {
        if (m.shape !== 'sprite') return null
        return ['Inverter X', 'Inverter Y'].map((name, axis) => (
          <Field key={key + axis} label={name} title="Espelha somente o desenho do sprite.">
            <input
              type="checkbox"
              checked={!!((m.spriteFlip ?? 0) & (1 << axis))}
              onChange={() => mutate((o) => {
                o.mesh!.spriteFlip = (o.mesh!.spriteFlip ?? 0) ^ (1 << axis)
              })}
            />
          </Field>
        ))
      }
      if (k === 'spriteLit' && m.shape !== 'sprite') return null
      if (k === 'spriteLayer' && (m.shape !== 'sprite' || !m.spriteLit)) return null
      if (m.shape === 'sprite' && k === 'unlit') return null
      if (k === 'material' || (materials && m.material && materialFields.some((field) => field === k)))
        return null
      if (k === 'cullFace')
        return (
          <VisibleFaces
            key={key}
            value={m.cullFace}
            change={(side) =>
              mutate((obj) => {
                if (side) obj.mesh!.cullFace = side
                else delete obj.mesh!.cullFace
              })
            }
          />
        )
      if ((k === 'clip' && m.shape !== 'model') || (k === 'text' && m.shape !== 'text')) return null
      if (
        k === 'sheet' ||
        ((k === 'frames' || k === 'fps') && (m.shape !== 'sprite' || m.sheet)) ||
        (k === 'tile' && m.shape === 'sprite' && m.sheet)
      )
        return null
      if (
        (m.unlit || ['text', 'sprite'].includes(m.shape)) &&
        ['emission', 'metalness', 'roughness', 'cast'].includes(k)
      )
        return null
      if (m.shape === 'model' && !['asset', 'shape', 'clip', 'cast'].includes(k)) return null
    }
    if (c === 'ui' && k === 'asset' && e?.ui?.type !== 'image') return null
    if (k === 'tone' && e?.sound?.asset) return null
    if (Array.isArray(v)) return <InspectorVector key={key} label={label} value={v as Vec} change={ch} />
    if (typeof v === 'string' && ['color', 'emission', 'background', 'backgroundColor', 'ambient', 'skyTint', 'end'].includes(k))
      return <Color key={key} label={label} value={v} change={ch} />
    const range =
      key === 'camera.size'
        ? [0.1, 10000, 0.1]
        : key === 'scene.power'
          ? [0, 100, 0.1]
          : (limits[k] ?? [-1e6, 1e6, 0.1])
    return (
      <Field label={label} key={key}>
        {options ? (
          <Select label={label} value={v as string} options={options} change={ch} />
        ) : typeof v === 'boolean' ? (
          <input type="checkbox" checked={v} onChange={(ev) => ch(ev.target.checked)} />
        ) : typeof v === 'number' ? (
          <Num
            min={range[0]}
            max={range[1]}
            step={range[2]}
            value={v}
            change={(n) => ch(range[2] === 1 ? Math.round(n) : n)}
          />
        ) : (
          <input maxLength={250} value={v as string} onChange={(ev) => ch(ev.target.value)} />
        )}
      </Field>
    )
  }
  function rules() {
    return (
      <>
        {e?.rules?.map((r, i) => {
          const patch = (v: Partial<Rule>) =>
            mutate(
              (o) => {
                Object.assign(o.rules![i], v)
              },
              'rule' + i + Object.keys(v)[0],
            )
          const test = ['enter', 'exit', 'key', 'score', 'timer'].includes(r.when)
          const hasTarget = [
            'enable',
            'disable',
            'destroy',
            'toggle',
            'sound',
            'scene',
            'move',
            'velocity',
            'spawn',
            'color',
            'animate',
          ].includes(r.action)
          const hasValue = [
            'message',
            'add',
            'win',
            'lose',
            'move',
            'velocity',
            'color',
            'set',
            'damage',
          ].includes(r.action)
          const dest: Pairs =
            r.action === 'scene'
              ? [['', 'Escolha a cena'], ...p.scenes.map((obj) => [obj.id, obj.name] as [string, string])]
              : r.action === 'spawn'
                ? [
                    ['', 'Escolha o prefab'],
                    ...p.prefabs.map((obj) => [obj.id, obj.name] as [string, string]),
                  ]
                : [['', 'Este objeto'], ['$player', 'Jogador'], ...targets]
          return (
            <div className="rule" key={i}>
              <div className="row">
                <b>Regra {i + 1}</b>
                <div className="grow" />
                <Icon
                  title="Remover regra"
                  icon={X}
                  onClick={() =>
                    mutate((o) => {
                      o.rules!.splice(i, 1)
                    })
                  }
                />
              </div>
              <Field label="Quando">
                <Select
                  value={r.when}
                  change={(k) => patch({ when: k as Rule['when'], test: '' })}
                  options={events.map((k) => [k, triggers[k]])}
                />
              </Field>
              {test && (
                <Field
                  label={
                    r.when === 'key'
                      ? 'Tecla/ação'
                      : r.when === 'score'
                        ? 'Pontos'
                        : r.when === 'timer'
                          ? 'Segundos'
                          : 'Tag ou nome'
                  }
                >
                  <input
                    maxLength={250}
                    value={r.test}
                    placeholder={r.when === 'key' ? 'KeyF' : 'Qualquer'}
                    onChange={(ev) => patch({ test: ev.target.value })}
                  />
                </Field>
              )}
              <Field label="Ação">
                <Select
                  value={r.action}
                  change={(k) => patch({ action: k as Rule['action'], target: '', value: '' })}
                  options={actions.map((k) => [k, effects[k]])}
                />
              </Field>
              {hasTarget && (
                <Field label="Destino">
                  <Select value={r.target} change={(k) => patch({ target: k })} options={dest} />
                </Field>
              )}
              {hasValue && (
                <Field label="Valor">
                  <input
                    maxLength={250}
                    value={r.value}
                    placeholder={
                      r.action === 'set'
                        ? 'moedas=3'
                        : r.action === 'move' || r.action === 'velocity'
                          ? 'x, y, z'
                          : r.action === 'color'
                            ? '#ff8844'
                            : 'Texto ou número'
                    }
                    onChange={(ev) => patch({ value: ev.target.value })}
                  />
                </Field>
              )}
              <Field label="Uma vez">
                <input
                  type="checkbox"
                  checked={r.once}
                  onChange={(ev) => patch({ once: ev.target.checked })}
                />
              </Field>
            </div>
          )
        })}
        <button
          className="btn sub-btn"
          onClick={() =>
            mutate((o) => {
              o.rules!.push(defaults().rules[0])
            })
          }
        >
          <Plus />
          Nova regra
        </button>
      </>
    )
  }
  if (!e) {
    const lights = s.entities.filter((o) => o.light?.type === 'sun')
    const assigned = lights.find((o) => o.id === s.sun)
    const source = assigned ?? (lights.length === 1 ? lights[0] : undefined)
    const skySlider = (k: 'sunSize' | 'skyRotation' | 'skyClouds' | 'skyHaze' | 'skyExposure', initial: number) => {
      const label = descriptors[k]
      const value = s[k] ?? initial
      const [min, max, step] = limits[k]
      const update = (v: number) => change('scene', k, v)
      return (
        <div className="field" key={k}>
          <span>{label}</span>
          <div className="skybox-slider">
            <input
              type="range"
              aria-label={'Ajustar ' + label}
              min={min}
              max={max}
              step={step}
              value={value}
              onChange={(ev) => update(ev.target.valueAsNumber)}
            />
            <Num label={label} min={min} max={max} step={step} value={value} change={update} />
          </div>
        </div>
      )
    }
    return (
      <div className="inspector property-inspector">
        <div className="scene-name">
          <Globe2 size={17} /> <b>{s.name}</b>
          <span className="badge">{s.mode}</span>
        </div>
        <Section title="Ambiente" icon={Globe2}>
          <Field label="Cena">
            <input
              value={s.name}
              maxLength={100}
              onChange={(ev) => change('scene', 'name', ev.target.value)}
            />
          </Field>
          {(['camera', 'background', 'ambient', 'power', 'fog'] as const).map((k) =>
            property('scene', k, s[k]),
          )}
          {property('scene', 'sky', s.sky ?? 'clear')}
          <button
            className="btn sub-btn"
            disabled={p.start === s.id}
            onClick={() =>
              edit((scene, p) => {
                p.start = scene.id
              })
            }
          >
            {p.start === s.id ? 'Cena inicial' : 'Definir como cena inicial'}
          </button>
        </Section>
        <ScenePhysics key={'physics.' + s.id} scene={s} edit={edit} />
        {s.sky === 'skybox' && (
          <Section title="Skybox" icon={Sun}>
            {property('scene', 'sun', assigned?.id ?? '')}
            {select && source && (
              <button className="btn sub-btn" onClick={() => select(source.id)}>
                <Sun size={14} /> Selecionar luz · {source.name}
              </button>
            )}
            {skySlider('sunSize', 2.5)}
            {property('scene', 'skyImage', s.skyImage ?? '')}
            {s.skyImage ? skySlider('skyRotation', 0) : skySlider('skyClouds', 0.48)}
            {skySlider('skyHaze', 0.35)}
            {skySlider('skyExposure', 0)}
            {property('scene', 'skyTint', s.skyTint ?? '#ffffff')}
            <p className="hint">
              {!lights.length
                ? 'Adicione uma luz direcional para ver o sol.'
                : s.skyImage
                  ? 'Se o panorama já tem sol, ajuste o diâmetro para zero.'
                  : assigned
                    ? 'Gire a luz selecionada para mover o sol.'
                    : 'O modo automático usa a luz direcional ativa mais intensa.'}
            </p>
          </Section>
        )}
        <VolumeControls key={s.id} p={p} s={s} edit={edit} />
        <p className="hint">Selecione um objeto na hierarquia ou na cena para editar seus componentes.</p>
      </div>
    )
  }
  const menu = componentMenus(p, s, e, mutate, popup ?? fallback.popup)
  const Glyph = glyph(e)
  const family = new Set(subtree(s.entities, e.id).map((o) => o.id))
  return (
    <div
      className="inspector property-inspector"
      onDragOver={(ev) => {
        if (ev.dataTransfer.types.some((t) => t === 'somnium/csharp' || t === materialDrag))
          ev.preventDefault()
      }}
      onDrop={(ev) => {
        const material = ev.dataTransfer.getData(materialDrag)
        if (material && materials) {
          ev.preventDefault()
          ev.stopPropagation()
          materials.attach(material, e.id)
          return
        }
        const key = ev.dataTransfer.getData('somnium/csharp')
        if (key && cs) {
          ev.preventDefault()
          ev.stopPropagation()
          cs.attach(key, e.id)
        }
      }}
    >
      <div className="identity">
        <Glyph className="object-glyph" size={26} strokeWidth={1.6} />
        <div className="row">
          <input
            title="Ativo"
            aria-label="Ativo"
            type="checkbox"
            checked={e.active}
            onChange={(ev) =>
              mutate((o) => {
                o.active = ev.target.checked
              })
            }
          />
          <input
            aria-label="Nome do objeto"
            value={e.name}
            maxLength={100}
            onChange={(ev) =>
              mutate((o) => {
                o.name = ev.target.value
              }, 'name')
            }
          />
          <Icon
            title={e.prefab ? 'Salvar como variante' : 'Salvar como prefab'}
            icon={PackagePlus}
            onClick={prefab}
          />
        </div>
        <Field label="Tag">
          <input
            placeholder="Sem tag"
            maxLength={128}
            value={e.tag}
            onChange={(ev) =>
              mutate((o) => {
                o.tag = ev.target.value
              }, 'tag')
            }
          />
        </Field>
        <Field label="Camada">
          <Select
            label="Camada de renderização"
            value={String(e.renderLayer ?? 0)}
            change={(id) =>
              mutate((o) => {
                o.renderLayer = Number(id)
              }, 'renderLayer')
            }
            options={Array.from(
              { length: 16 },
              (_, i) =>
                [String(i), p.layerNames?.[i] ?? (i === 0 ? 'Padrão' : 'Camada ' + i)] as [string, string],
            )}
          />
        </Field>
        <Field label="Pai">
          <Select
            label="Pai"
            value={e.parent}
            change={(id) =>
              mutate((o) => {
                o.parent = id
              })
            }
            options={[['', 'Raiz da cena'], ...targets.filter(([id]) => !family.has(id))]}
          />
        </Field>
      </div>
      {prefabControls}
      <ComponentFilter />
      <Section icon={Move3D} title="Transformação" menu={menu('transform')}>
        {(
          [
            ['position', 'Posição'],
            ['rotation', 'Rotação'],
            ['scale', 'Escala'],
          ] as const
        ).map(([k, l]) => (
          <InspectorVector
            label={l}
            value={e[k]}
            key={k}
            scale={k === 'scale' ? scaleLink : undefined}
            step={k === 'rotation' ? 0.25 : 0.01}
            previewDrag={(v) => previewTransform(v && ((o) => (o.id === e.id ? { ...o, [k]: v } : o)))}
            change={(v, dragged) =>
              mutate(
                (o) => {
                  o[k] = v
                },
                dragged ? '' : k,
              )
            }
          />
        ))}
      </Section>
      {all
        .filter((key) => e[key])
        .map((key) => {
          const [label, Glyph] = componentNames[key]
          const attached = key === 'collider' && s.entities.find((o) => o.collider?.joint?.target === e.id)
          return (
            <Section
              key={key}
              title={label}
              menu={menu(key)}
              icon={Glyph}
              action={
                <Icon
                  title={attached ? 'Desconecte a junta de ' + attached.name + ' antes de remover este colisor.' : 'Remover ' + label}
                  disabled={!!attached}
                  icon={X}
                  size={14}
                  onClick={() =>
                    mutate((o, scene) => {
                      delete o[key]
                      if (key === 'light' && scene.sun === o.id) delete scene.sun
                      if (key === 'camera') {
                        removeFromStacks(scene, new Set([o.id]))
                        if (scene.camera === o.id)
                          scene.camera = activeBaseCamera(scene)?.id ?? scene.entities.find(isBaseCamera)?.id ?? ''
                      }
                    })
                  }
                />
              }
            >
              {key === 'mesh' && materials?.slot}
              {key === 'behavior' && e.behavior ? (
                <>
                  <Field label="Extensão">
                    <Select
                      value={e.behavior.id}
                      change={(id) =>
                        mutate((o) => {
                          o.behavior = { id, values: parameters(id) }
                        })
                      }
                      options={Array.from(behaviors, ([id, v]) => [id, v.name])}
                    />
                  </Field>
                  <small>
                    {behaviors.get(e.behavior.id)?.description ?? 'Extensão ausente neste editor.'}
                  </small>
                  {Object.entries(behaviors.get(e.behavior.id)?.fields ?? {}).map(([k, def]) => (
                    <Field key={k} label={def.label}>
                      <Num
                        value={e.behavior!.values[k] ?? def.initial}
                        change={(value) =>
                          mutate((o) => {
                            o.behavior!.values[k] = value
                          }, 'behavior.' + k)
                        }
                      />
                    </Field>
                  ))}
                </>
              ) : key === 'terrain' ? (
                <TerrainFields key={e.id} entity={e} change={mutate} />
              ) : key === 'collider' ? (
                <PhysicsFields
                  key={e.id}
                  body={e.collider!}
                  mode={s.mode}
                  entity={e}
                  scene={s}
                  assets={p.assets}
                  edit={(fn, field) => mutate((o) => fn(o.collider!), field && 'collider.' + field)}
                />
              ) : key === 'mesh' ? (
                Object.entries({
                  enabled: e.mesh?.enabled ?? true,
                  cullFace: undefined,
                  spriteSize: undefined,
                  spriteFlip: undefined,
                  spriteLit: false,
                  spriteLayer: 0,
                  ...e.mesh,
                }).map(
                  ([k, v]) => property(key, k, v),
                )
              ) : key === 'camera' ? (
                <CameraFields key={e.id} p={p} s={s} e={e} edit={edit} select={select}
                  field={(k, v) => property('camera', k, v)} />
              ) : key === 'rules' ? (
                rules()
              ) : key === 'light' && e.light && ['global2d', 'spot2d'].includes(e.light.type) ? (
                <>
                  {Object.entries({ enabled: true, ...e.light,
                    innerRadius: e.light.innerRadius ?? 0, outerAngle2D: e.light.outerAngle2D ?? 360,
                    innerAngle2D: e.light.innerAngle2D ?? 360, falloff2D: e.light.falloff2D ?? 0.5,
                  }).map(([k, v]) => property(key, k, v))}
                  {e.light.type === 'spot2d' && (
                    <small>360° ilumina em círculo. Gire em Z para orientar o cone. Os limites internos respeitam os externos.</small>
                  )}
                  <SpriteLayers key={e.id} value={e.light.spriteLayers}
                    change={(ids) => mutate((o) => {
                      if (ids) o.light!.spriteLayers = ids
                      else delete o.light!.spriteLayers
                    })} />
                </>
              ) : (
                Object.entries(key === 'light' && e.light ? {
                  ...e.light,
                  sourceRadius: e.light.sourceRadius,
                  spotAngle: e.light.spotAngle ?? 120,
                  penumbra: e.light.penumbra ?? 0,
                  shadowStrength: e.light.shadowStrength ?? 1,
                  hardShadows: e.light.hardShadows ?? false,
                } : e[key]!).map(([k, v]) => property(key, k, v))
              )}
              {key === 'light' && e.light?.type === 'sun' && (
                <>
                  {s.sky === 'skybox' && (
                    <SolarPosition
                      value={e.rotation}
                      change={(angles) => mutate((o) => { o.rotation = angles })}
                    />
                  )}
                  <button
                    className="btn sub-btn"
                    onClick={() => edit((sc) => {
                      if (sc.sky === 'skybox' && sc.sun === e.id) delete sc.sun
                      else {
                        sc.sky = 'skybox'
                        sc.sun = e.id
                      }
                    })}
                  >
                    <Sun size={14} />
                    {s.sky === 'skybox' && s.sun === e.id ? 'Sol do Skybox · Voltar ao automático' : 'Usar como sol do Skybox'}
                  </button>
                  {s.sky === 'skybox' && (
                    <p className="hint">Gire em X para ajustar a altura do sol e em Y para mudar a direção.</p>
                  )}
                </>
              )}
              {key === 'camera' && isBaseCamera(e) && (
                <button
                  className="btn sub-btn"
                  onClick={() => {
                    edit((sc) => {
                      sc.camera = e.id
                    })
                    camera()
                  }}
                >
                  <Camera />
                  {s.camera === e.id ? 'Ver pela câmera' : 'Usar como principal'}
                </button>
              )}
              {key === 'ui' && (
                <button className="btn sub-btn" onClick={camera}>
                  <Camera />
                  Ver na câmera
                </button>
              )}
              {key === 'ui' && e.ui?.type === 'button' && cs && <ClickEventAction p={p} e={e} edit={edit} />}
              {key === 'script' && (
                <button className="btn sub-btn" onClick={() => panel('script')}>
                  <CodeXml />
                  Editar Lua
                </button>
              )}
              {key === 'mesh' && e.mesh?.shape === 'sprite' && (
                <SpriteControl
                  mesh={e.mesh}
                  asset={p.assets.find((a) => a.id === e.mesh?.asset)}
                  apply={(sheet, fps) =>
                    mutate((o) => {
                      Object.assign(o.mesh!, { sheet, fps, frames: 1 })
                    })
                  }
                />
              )}
              {key === 'animator' && (
                <button className="btn sub-btn" onClick={() => panel('animator')}>
                  <Clapperboard />
                  Linha do tempo
                </button>
              )}
              {key === 'tiles' && (
                <button className="btn sub-btn" onClick={() => tool('paint')}>
                  <Paintbrush />
                  Pintar blocos
                </button>
              )}
              {key === 'collider' && e.parent && (
                <small className="err">Coloque o corpo na raiz da cena.</small>
              )}
            </Section>
          )
        })}
      {cs && <ScriptComponents cs={cs} s={s} p={p} e={e} mutate={mutate} menu={menu} />}
      <ComponentPicker e={e} p={p} cs={cs} keys={all} add={(key) => component(key, e)} />
      {fallback.element}
    </div>
  )
}
