// SPDX-License-Identifier: MIT
import { id, materialSchema } from './model'
import type { Entity, Material, Project } from './model'

type Mesh = NonNullable<Entity['mesh']>
export const materialFields = [
  'color',
  'emission',
  'emissionIntensity',
  'alphaMode',
  'cullFace',
  'normalYUp',
  'roughness',
  'metalness',
  'opacity',
  'asset',
  'unlit',
  'tile',
  'tileY',
  'offsetUV',
  'relief',
  'normalMap',
  'normalScale',
  'metalRoughMap',
  'occlusionMap',
  'occlusionStrength',
  'emissionMap',
  'occlusion',
  'alphaCut',
  'receive',
  'graph',
] as const
export function supportsMaterial(mesh?: Mesh) {
  return !!mesh && !['model', 'sprite', 'text'].includes(mesh.shape)
}
function checkMesh(mesh: Mesh) {
  if (!supportsMaterial(mesh))
    throw Error('Escolha uma malha simples. Modelos GLB, sprites e textos usam sua própria aparência.')
}
// O renderer e os scripts usam os valores locais da malha, sem consultar
// a biblioteca durante um quadro. Forma, sombras e animação ficam no objeto.
function surface(m: Mesh | Material) {
  const {
    color,
    emission,
    emissionIntensity,
    alphaMode,
    cullFace,
    normalYUp,
    roughness,
    metalness,
    opacity,
    asset,
    unlit,
    tile,
    tileY,
    offsetUV,
    relief,
    normalMap,
    normalScale,
    metalRoughMap,
    occlusionMap,
    occlusionStrength,
    emissionMap,
    occlusion,
    alphaCut,
    receive,
    graph,
  } = m
  return {
    color,
    emission,
    emissionIntensity,
    alphaMode,
    cullFace,
    normalYUp,
    roughness,
    metalness,
    opacity,
    asset,
    unlit,
    tile,
    tileY,
    offsetUV,
    relief,
    normalMap,
    normalScale,
    metalRoughMap,
    occlusionMap,
    occlusionStrength,
    emissionMap,
    occlusion,
    alphaCut,
    receive,
    graph: graph && { output: graph.output, nodes: graph.nodes.map((n) => ({ ...n })) },
  }
}
export function assignMaterial(mesh: Mesh, m: Material) {
  checkMesh(mesh)
  Object.assign(mesh, surface(m), { material: m.id })
}
export function unlinkMaterial(mesh: Mesh) {
  delete mesh.material
}

export function materialImages(m: Mesh | Material) {
  return [m.asset, m.normalMap, m.metalRoughMap, m.occlusionMap, m.emissionMap]
}
function validateEntry(p: Project, input: Material) {
  const entry = materialSchema.parse(input)
  if (p.materials.some((m) => m.id !== entry.id && m.name.toLowerCase() === entry.name.toLowerCase()))
    throw Error('Já existe um material com esse nome.')
  if (materialImages(entry).some((id) => id && !p.assets.some((a) => a.id === id && a.kind === 'image')))
    throw Error('Escolha uma imagem do projeto como textura.')
  return entry
}
export function createMaterial(p: Project, mesh: Mesh, name: string): Material {
  checkMesh(mesh)
  if (p.materials.length >= 1000) throw Error('O projeto já tem 1.000 materiais.')
  const m = validateEntry(p, { id: id(), name, ...surface(mesh) })
  p.materials.push(m)
  assignMaterial(mesh, m)
  return m
}
function linked(p: Project, key: string) {
  const result: Mesh[] = []
  for (const group of [...p.scenes, ...p.prefabs])
    for (const o of group.entities) if (o.mesh?.material === key) result.push(o.mesh)
  return result
}
export function updateMaterial(p: Project, input: Material) {
  const index = p.materials.findIndex((m) => m.id === input.id)
  if (index < 0) throw Error('Material ausente.')
  const entry = validateEntry(p, input),
    meshes = linked(p, entry.id)
  meshes.forEach(checkMesh)
  p.materials[index] = entry
  for (const mesh of meshes) assignMaterial(mesh, entry)
  return meshes.length
}
export function removeMaterial(p: Project, key: string) {
  const meshes = linked(p, key)
  for (const mesh of meshes) unlinkMaterial(mesh)
  p.materials = p.materials.filter((m) => m.id !== key)
  return meshes.length
}
export function materialErrors(p: Project) {
  const errors: string[] = [],
    names = new Set<string>()
  const ids = new Set(p.materials.map((m) => m.id))
  const images = new Set(p.assets.filter((a) => a.kind === 'image').map((a) => a.id))
  for (const m of p.materials) {
    const key = m.name.toLowerCase()
    if (names.has(key)) errors.push('Material duplicado — ' + m.name)
    names.add(key)
    if (materialImages(m).some((id) => id && !images.has(id)))
      errors.push('Material “' + m.name + '” precisa de uma textura de imagem válida.')
  }
  for (const group of [...p.scenes, ...p.prefabs])
    for (const o of group.entities) {
      if (!o.mesh?.material) continue
      if (!ids.has(o.mesh.material)) errors.push(group.name + ' / ' + o.name + ' — Material ausente.')
      else if (!supportsMaterial(o.mesh))
        errors.push(group.name + ' / ' + o.name + ' — Material incompatível com a forma.')
    }
  return errors
}
export function resolveMaterials(p: Project) {
  const errors = materialErrors(p)
  if (errors.length) throw Error(errors[0])
  if (!p.materials.length) return
  const files = new Map(p.materials.map((m) => [m.id, m]))
  for (const group of [...p.scenes, ...p.prefabs])
    for (const o of group.entities) if (o.mesh?.material) assignMaterial(o.mesh, files.get(o.mesh.material)!)
}
