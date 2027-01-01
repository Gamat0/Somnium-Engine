// SPDX-License-Identifier: MIT
import { ClipboardPaste, Copy, RotateCcw } from 'lucide-react'
import { assignMaterial } from '../engine/materials'
import { clone, part, problems, vec } from '../engine/model'
import { eventMethods } from '../engine/script-events'
import type { CSharpComponent, Component, Entity, Project, Scene } from '../engine/model'
import type { ScriptType } from '../engine/managed'
import { parameters } from '../extensions'
import type { Popup, Entry } from './menu'

type Kind = Component | 'transform'
type Source = Kind | CSharpComponent
type Patch = Partial<Entity>
type Mutate = (fn: (o: Entity) => void) => void
export type ActionMenu = (source: Source, info?: ScriptType) => React.MouseEventHandler | undefined

// O Inspetor é remontado ao mudar de seleção. Só a cópia temporária passa de um
// objeto para outro, sem usar a área de transferência do SO ou o arquivo do jogo.
let buffer:
  { project: string; scene: string; owner: string; key: string; data: Patch; code?: string } | undefined

// A cópia contém IDs da própria instância. Só troque destinos identificáveis
// no novo objeto. Referências a terceiros continuam apontando para a cena.
function rebindSelf(
  part: CSharpComponent,
  owner: string,
  dest: Entity,
  script: CSharpComponent,
  info: ScriptType,
  scene: Scene,
) {
  if (!part.events) return
  const native = eventMethods(dest, () => undefined, info.nativeMethods, scene)
  for (const rows of Object.values(part.events))
    for (const row of rows) {
      if (row.mode === 'GameObject' && row.argument === owner) row.argument = dest.id
      if (row.target !== owner) continue
      if (row.component === part.id) {
        row.target = dest.id
        row.component = script.id
      } else if (!row.component || native.some((group) => group.component === row.component))
        row.target = dest.id
    }
}

// Mantém os eventos indisponíveis durante uma recompilação. Ao colar, protege
// também os campos que não receberam vínculos no componente de origem.
export function resetScriptEvents(target: CSharpComponent, info: ScriptType, source?: CSharpComponent) {
  if (!target.events && !source?.events) return
  const events = { ...target.events }
  for (const field of info.events ?? []) {
    const names = [field.name, ...(field.aliases ?? [])]
    if (source && !names.some((name) => source.events && Object.hasOwn(source.events, name))) continue
    for (const name of names) delete events[name]
  }
  if (Object.keys(events).length || source?.events) target.events = { ...events, ...source?.events }
  else delete target.events
}

function initialValues(key: Kind, o: Entity, s: Scene): Patch {
  const flat = s.mode === '2D'
  switch (key) {
    case 'transform':
      return { position: vec(), rotation: vec(), scale: vec(1, 1, 1) }
    case 'controller':
      return { controller: part('controller', { mode: flat ? 'top' : 'walk' }) }
    case 'camera':
      return {
        camera: part('camera', {
          follow: o.camera!.follow,
          renderType: o.camera!.renderType,
          cameraStack: o.camera!.cameraStack?.slice(),
          projection: flat ? 'orthographic' : 'perspective',
          fov: 60,
          nearClip: 0.3,
          farClip: 1000,
        }),
      }
    case 'behavior':
      return { behavior: { id: o.behavior!.id, values: parameters(o.behavior!.id) } }
    case 'mesh': {
      const { shape, material, asset, clip, sheet } = o.mesh!
      return { mesh: part('mesh', { shape, material, asset, clip, sheet, unlit: flat }) }
    }
    case 'tiles':
      return { tiles: part('tiles', { data: o.tiles!.data }) }
    case 'animator':
      return { animator: part('animator', { keys: o.animator!.keys, duration: o.animator!.duration }) }
    case 'sound':
      return { sound: part('sound', { asset: o.sound!.asset }) }
    case 'agent':
      return { agent: part('agent', { target: o.agent!.target }) }
    case 'ui':
      return { ui: part('ui', { type: o.ui!.type, asset: o.ui!.asset }) }
    case 'collider':
      return {
        collider: part(
          'collider',
          o.controller || o.agent
            ? {
                type: 'dynamic',
                gravity: o.controller ? +['platform', 'walk', 'first'].includes(o.controller.mode) : +!flat,
              }
            : {},
        ),
      }
    default:
      return { [key]: part(key) }
  }
}

function prepare(p: Project, o: Entity, data: Patch) {
  const patch = clone(data)
  if (patch.mesh?.material) {
    const material = p.materials.find((m) => m.id === patch.mesh!.material)
    if (material) assignMaterial(patch.mesh, material)
  }
  if (patch.mesh?.shape === 'terrain' && !o.terrain) patch.terrain = part('terrain')
  if (patch.controller && o.collider)
    patch.collider = {
      ...o.collider,
      gravity: +['walk', 'platform', 'first'].includes(patch.controller.mode),
    }
  return patch
}

function compatible(p: Project, s: Scene, o: Entity, data: Patch) {
  if (data.camera?.follow === o.id || data.agent?.target === o.id || data.collider?.joint?.target === o.id)
    return false
  // Reutiliza as verificações de referências do editor, sem exigir que as
  // demais cenas e os componentes ainda em construção já estejam completos.
  const scene = { ...s, entities: s.entities.map((v) => (v.id === o.id ? { ...o, ...data } : v)) }
  const before = new Set(problems(p))
  return problems({ ...p, scenes: p.scenes.map((v) => (v.id === s.id ? scene : v)) }).every((error) =>
    before.has(error),
  )
}

export function componentMenus(p: Project, s: Scene, o: Entity, mutate: Mutate, popup: Popup): ActionMenu {
  return (source, info) => (ev) => {
    const script = typeof source === 'object' ? source : undefined
    const key = typeof source === 'string' ? source : 'cs:' + source.script
    const code = script && p.scripts.find((f) => f.id === script.script)?.code
    const enabled = !script || (!!info && code !== undefined)
    const get = (): Patch => {
      if (typeof source !== 'string') return { components: [source] }
      if (source === 'transform') return { position: o.position, rotation: o.rotation, scale: o.scale }
      return { [source]: o[source] }
    }
    const pasted =
      enabled &&
      buffer?.project === p.id &&
      buffer.scene === s.id &&
      buffer.key === key &&
      buffer.code === code
        ? prepare(p, o, buffer.data)
        : undefined
    const links = info?.fields.filter((f) => f.kind === 'GameObject') ?? []
    if (buffer && script && info && pasted?.components?.[0])
      rebindSelf(pasted.components[0], buffer.owner, o, script, info, s)
    const valid =
      pasted &&
      (script
        ? links.every((f) => {
            const target = pasted.components![0].values[f.name]
            return !target || s.entities.some((e) => e.id === target)
          })
        : compatible(p, s, o, pasted))
    const apply = (patch: Patch) =>
      mutate((dest) => {
        if (!script) {
          Object.assign(dest, patch)
          return
        }
        const target = dest.components?.find((c) => c.id === script.id && c.script === script.script)
        if (!target) return
        // O arquivo, a instância e o estado ativado pertencem ao destino.
        // Preserva vínculos locais se o script de origem não atribuiu o campo.
        const values = patch.components?.[0].values ?? {}
        for (const f of links)
          if (!Object.hasOwn(values, f.name) && Object.hasOwn(target.values, f.name))
            values[f.name] = target.values[f.name]
        target.values = values
        if (info) resetScriptEvents(target, info, patch.components?.[0])
      })
    const entries: Entry[] = [
      {
        label: 'Redefinir',
        icon: RotateCcw,
        disabled: !enabled,
        action: () => apply(typeof source === 'string' ? prepare(p, o, initialValues(source, o, s)) : {}),
      },
    ]
    if (source === 'transform') {
      entries.push(
        ...(['position', 'rotation', 'scale'] as const).map((k, i) => ({
          label: 'Redefinir ' + ['posição', 'rotação', 'escala'][i],
          action: () => apply({ [k]: k === 'scale' ? vec(1, 1, 1) : vec() }),
        })),
      )
    }
    entries.push(
      '-',
      {
        label: 'Copiar valores',
        icon: Copy,
        disabled: !enabled,
        action: () => {
          buffer = { project: p.id, scene: s.id, owner: o.id, key, data: clone(get()), code }
        },
      },
      {
        label: 'Colar valores',
        icon: ClipboardPaste,
        disabled: !valid,
        action: () => {
          if (valid && pasted) apply(pasted)
        },
      },
    )
    popup(ev, entries)
  }
}
