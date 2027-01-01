// SPDX-License-Identifier: MIT
import type { Asset, LiveEntity as Entity, Project } from './model'

interface Clip {
  id: string
  name: string
  length: number
}
interface Glb {
  animations?: Array<{ name?: string; samplers: Array<{ input: number }> }>
  accessors?: Array<{
    bufferView: number
    byteOffset?: number
    type: string
    componentType: number
    count: number
    max?: number[]
  }>
  bufferViews?: Array<{ byteOffset?: number; byteLength: number; byteStride?: number }>
}
const cache = new WeakMap<Asset, Clip[]>()
export type ClipCatalog = Map<string, Clip[]>
const catalogs = new WeakMap<Project, ClipCatalog>()
export function clipCatalog(project: Project) {
  const catalog: ClipCatalog = new Map()
  for (const file of project.assets) {
    if (file.kind === 'model') catalog.set(file.id, assetClips(file))
  }
  return catalog
}
export function attachClips(project: Project, catalog?: ClipCatalog) {
  if (catalog) catalogs.set(project, catalog)
}

// Decodifica só o JSON e, se necessário, a última chave temporal de cada
// trilha. Nunca duplica o buffer de uma malha grande só para obter a duração.
function readClips(source: string): Clip[] {
  const base = source.indexOf(',') + 1
  if (!base) return []
  const bytes = (offset: number, length: number) => {
    const first = Math.floor(offset / 3)
    const end = Math.ceil((offset + length) / 3)
    const block = atob(source.slice(base + first * 4, base + end * 4))
    const begin = offset - first * 3
    if (block.length < begin + length) throw new Error('GLB incompleto')
    const result = new Uint8Array(length)
    for (let i = 0; i < length; i++) result[i] = block.charCodeAt(begin + i)
    return result
  }
  const uint = (offset: number) => new DataView(bytes(offset, 4).buffer).getUint32(0, true)
  if (uint(0) !== 0x46546c67 || uint(4) !== 2 || uint(16) !== 0x4e4f534a) return []
  const size = uint(12)
  if (size > 16 * 1024 * 1024 || size + 28 > uint(8)) return []
  const header = JSON.parse(new TextDecoder().decode(bytes(20, size))) as Glb
  if (!Array.isArray(header.animations)) return []
  const ends = new Map<number, number>()
  function endOf(input: number) {
    if (ends.has(input)) return ends.get(input)!
    const accessor = header.accessors?.[input]
    if (!accessor || accessor.type !== 'SCALAR' || accessor.componentType !== 5126 || accessor.count < 1)
      return 0
    let last = accessor.max?.[0]
    if (last === undefined) {
      const view = header.bufferViews?.[accessor.bufferView]
      if (!view) return 0
      const start = (accessor.byteOffset ?? 0) + (accessor.count - 1) * (view.byteStride ?? 4)
      if (start < 0 || start + 4 > view.byteLength) return 0
      const offset = size + 28 + (view.byteOffset ?? 0) + start
      if (!Number.isSafeInteger(offset) || offset < 0 || offset + 4 > uint(8)) return 0
      last = new DataView(bytes(offset, 4).buffer).getFloat32(0, true)
    }
    last = Number.isFinite(last) && last >= 0 ? last : 0
    ends.set(input, last)
    return last
  }
  return header.animations.map((clip, index) => {
    let length = 0
    for (const sampler of clip.samplers) length = Math.max(length, endOf(sampler.input))
    const id = '#' + index
    return { id, name: typeof clip.name === 'string' && clip.name ? clip.name : id, length }
  })
}
function assetClips(file: Asset) {
  const known = cache.get(file)
  if (known) return known
  let result: Clip[] = []
  try {
    result = readClips(file.data)
  } catch {
    /* A validação do arquivo pertence ao importador. */
  }
  cache.set(file, result)
  return result
}
function clips(project: Project, entity: Entity) {
  const mesh = entity.mesh
  if (!mesh || mesh.shape !== 'model') return []
  const packed = catalogs.get(project)
  if (packed) return packed.get(mesh.asset) ?? []
  const file = project.assets.find((a) => a.id === mesh.asset && a.kind === 'model')
  return file ? assetClips(file) : []
}
export function hasModelClips(project: Project, e: Entity) {
  return clips(project, e).length > 0
}

export function modelCommand(
  project: Project,
  e: Entity,
  op: string,
  name: string,
  now: number,
  duration = 0,
  offset = 0,
  progress = 0,
): string {
  const list = clips(project, e)
  if (!list.length) return ''
  // A troca de um modelo por outro pode remover o clipe em andamento.
  const m = e.modelMotion && list[e.modelMotion.index] ? e.modelMotion : undefined
  const requested = e.mesh?.clip
  const byIndex = list.findIndex((c) => c.id === requested)
  const initial =
    byIndex >= 0
      ? byIndex
      : Math.max(
          0,
          list.findIndex((c) => c.name === requested),
        )
  const index = m?.index ?? initial
  const current = list[index]
  const origin = m?.origin ?? 0
  if (op === 'animInfo')
    return JSON.stringify({
      ...current,
      normalizedTime: current.length ? (now - origin) / current.length : 0,
      loop: true,
      pingPong: false,
    })
  if (op === 'animBlend') return m && m.duration > 0 && now < m.start + m.duration ? '1' : '0'
  let next = op === 'animate' ? initial : list.findIndex((c) => c.id === name)
  if (next < 0) {
    next = list.findIndex((c) => c.name === name)
    if (next >= 0 && list.some((c, i) => i !== next && c.name === name)) return '0'
  }
  if (op === 'animHas' || next < 0) return next >= 0 ? '1' : '0'
  const seconds = op === 'animFadeSeconds'
  const span =
    index === next || op === 'animPlay' ? 0 : Math.max(0, duration) * (seconds ? 1 : current.length)
  const skip = Math.max(0, offset) * (seconds ? 1 : list[next].length)
  if (!Number.isFinite(span + skip + progress) || span > 1e7 || skip > 1e7) return '0'
  e.modelMotion = {
    index: next,
    origin: now - skip,
    previous: index,
    previousOrigin: origin,
    start: now - span * Math.min(1, Math.max(0, progress)),
    duration: span,
  }
  return '1'
}
