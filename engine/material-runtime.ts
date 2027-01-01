// SPDX-License-Identifier: MIT
import type { Entity, LiveEntity, Material, MaterialChanges, SurfaceField } from './model'

type Override = Partial<Pick<Material, SurfaceField | 'color' | 'opacity'>>
type Block = {
  wire: string
  values: Override
  surface: MaterialChanges
  base?: MaterialChanges
  merged?: MaterialChanges
}

// Somente a apresentação vê o bloco. O material original continua recebendo
// alterações de scripts e animações mesmo com um canal encoberto pelo bloco.
const blocks = new WeakMap<Entity, Block>()

// A visibilidade do desenho não interfere na simulação, na luz nem nos filhos.
export function rendererVisible(mesh: NonNullable<Entity['mesh']>) {
  return mesh.enabled !== false && !mesh.forceRenderingOff
}

export function rendererSetting(e: LiveEntity, key: string, write: boolean, x: number) {
  const m = e.mesh
  if (m && key === 'shadowMode') {
    const current = !m.cast ? 0 : m.shadowMode === 'twoSided' ? 2 : m.shadowMode === 'only' ? 3 : 1
    if (write && current !== x && Number.isInteger(x) && x >= 0 && x <= 3) {
      m.cast = x !== 0
      m.shadowMode = x === 2 ? 'twoSided' : x === 3 ? 'only' : 'normal'
      e.materialChanges = { ...e.materialChanges, cast: m.cast, shadowMode: m.shadowMode }
    }
    return String(current)
  }
  if (!m || (key !== 'enabled' && key !== 'forceRenderingOff' && key !== 'cast' && key !== 'receive'))
    return ''
  const current = m[key] ?? key !== 'forceRenderingOff'
  if (write && current !== !!x) {
    m[key] = !!x
    e.materialChanges = { ...e.materialChanges, [key]: !!x }
  }
  return current ? '1' : '0'
}

const limit = (x: number, low = 0, high = 1) => Math.max(low, Math.min(high, x))
function textureTransform(x: number, y: number, u: number, v: number) {
  const tile = limit(x, 0.01, 256)
  const tileY = limit(y, 0.01, 256)
  // Unity mede V a partir de baixo. O projeto usa o canto superior esquerdo.
  const offsetUV: [number, number] = [limit(u, -1e6, 1e6), limit(1 - tileY - v, -1e6, 1e6)]
  return { tile, tileY, offsetUV }
}

export function readUV({ mesh }: Entity, field: string) {
  if (!mesh) return ''
  const height = mesh.tileY ?? mesh.tile
  return field === 'scale'
    ? [mesh.tile, height, 0].join(',')
    : [mesh.offsetUV?.[0] ?? 0, 1 - height - (mesh.offsetUV?.[1] ?? 0), 0].join(',')
}

export function writeUV(e: LiveEntity, field: string, x: number, y: number) {
  const m = e.mesh
  if (!m || (field !== 'scale' && field !== 'offset')) return
  const height = m.tileY ?? m.tile
  const uv =
    field === 'scale'
      ? textureTransform(x, y, m.offsetUV?.[0] ?? 0, 1 - height - (m.offsetUV?.[1] ?? 0))
      : textureTransform(m.tile, height, x, y)
  if (
    m.tile === uv.tile &&
    height === uv.tileY &&
    (m.offsetUV?.[0] ?? 0) === uv.offsetUV[0] &&
    (m.offsetUV?.[1] ?? 0) === uv.offsetUV[1]
  )
    return
  Object.assign(m, uv)
  e.materialChanges = { ...e.materialChanges, ...uv }
}

function decode(text: string): Override {
  if (!text) return {}
  const data = JSON.parse(text)
  const result: Override = {}
  for (const key of ['color', 'emission'] as const)
    if (typeof data[key] === 'string' && /^#[0-9a-f]{6}$/i.test(data[key])) result[key] = data[key]
  for (const key of [
    'opacity',
    'metalness',
    'roughness',
    'normalScale',
    'occlusionStrength',
    'alphaCut',
    'emissionIntensity',
  ] as const)
    if (Number.isFinite(data[key]))
      result[key] = limit(data[key], 0, key === 'normalScale' ? 4 : key === 'emissionIntensity' ? 65504 : 1)
  const uv = data.uv
  if (Array.isArray(uv) && uv.length === 4 && uv.every(Number.isFinite))
    Object.assign(result, textureTransform(uv[0], uv[1], uv[2], uv[3]))
  return result
}

export function setPropertyBlock(e: LiveEntity, text: string) {
  const m = e.mesh
  if (!m) return
  const previous = blocks.get(e)
  if ((previous?.wire ?? '') === text) return
  const values = decode(text)
  if (previous) {
    // A tela recebeu o bloco no quadro anterior. Envie também o valor que
    // volta a valer quando uma substituição é removida ou trocada.
    const changes = { ...e.materialChanges }
    for (const key of Object.keys(previous.surface) as SurfaceField[])
      if (!(key in values)) Object.assign(changes, { [key]: m[key] ?? null })
    e.materialChanges = changes
  }
  if (Object.keys(values).length === 0) {
    blocks.delete(e)
    return
  }
  // Cor e opacidade já seguem no estado principal de cada quadro.
  const { color, opacity, ...surface } = values
  blocks.set(e, { wire: text, values, surface })
}

export function renderEntity(e: LiveEntity): LiveEntity {
  const block = blocks.get(e)
  if (!block || !e.mesh) return e
  // O transporte Windows detecta mudanças pela identidade deste objeto.
  if (!block.merged || block.base !== e.materialChanges) {
    block.base = e.materialChanges
    block.merged = { ...block.base, ...block.surface }
  }
  return { ...e, mesh: { ...e.mesh, ...block.values }, materialChanges: block.merged }
}

export function applySurfaceDelta(mesh: NonNullable<Entity['mesh']>, delta: MaterialChanges) {
  for (const key of Object.keys(delta) as (keyof MaterialChanges)[]) {
    const value = delta[key]
    if (value == null) delete mesh[key]
    else Object.assign(mesh, { [key]: value })
  }
}
