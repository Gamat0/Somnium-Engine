import { strToU8, zlibSync } from 'fflate'
import { validate, problems, importedMotion2D, importedTriggers3D } from './model'
import { materialImages } from './materials'
import type { Project } from './model'
import { bindings, classesOf, lookup, scriptData } from './managed'
import type { Compilation } from './managed'

export function base64(input: Uint8Array) {
  let s = ''
  for (let i = 0; i < input.length; i += 32768) s += String.fromCharCode(...input.subarray(i, i + 32768))
  return btoa(s)
}
export function playerData(p: Project, validated?: Compilation) {
  const copy = validate(p)
  const errors = problems(copy)
  if (errors.length) throw Error(errors.join('\n'))
  if (copy.scripts.length && !validated?.ok) throw Error('Compile os scripts C# antes de exportar.')
  if (validated) {
    const missing = bindings(copy, validated)
    if (missing.length) throw Error(missing.join('\n'))
  }
  const used = new Set<string>()
  delete copy.editorTools
  for (const scene of copy.scenes) {
    if (importedMotion2D(copy, scene)) scene.deferredMoves2D = true
    if (importedTriggers3D(copy, scene)) scene.initialTriggers3D = true
    if (scene.skyImage) used.add(scene.skyImage)
    delete scene.editorView
    delete scene.director
  }
  delete copy.unityImports
  // As malhas já contêm seus valores locais. Os passes consultam os grafos por ID,
  // inclusive nos prefabs que só serão instanciados durante o jogo.
  const passes = new Set<string>()
  for (const s of [...copy.scenes, ...copy.prefabs])
    for (const e of s.entities) {
      for (const pass of e.camera?.screenPasses ?? []) passes.add(pass.material)
      if (e.mesh) {
        delete e.mesh.material
        for (const image of materialImages(e.mesh)) if (image) used.add(image)
      }
      for (const key of [e.sound?.asset, e.ui?.asset]) if (key) used.add(key)
    }
  copy.materials = copy.materials.filter((m) => passes.has(m.id))
  for (const m of copy.materials) for (const image of materialImages(m)) if (image) used.add(image)
  copy.cover = ''
  copy.assets = copy.assets.filter((a) => used.has(a.id))
  const managed = validated ? classesOf(validated, p) : undefined
  for (const file of copy.scripts) file.code = ''
  return { project: copy, managed }
}
export function pack(p: Project, validated?: Compilation) {
  const { project, managed } = playerData(p, validated)
  return base64(zlibSync(strToU8(JSON.stringify({ ...project, managed })), { level: 6 }))
}

export function binaryTag(name: string, text: string) {
  if (/<\/script/i.test(text)) throw Error('Conteúdo de módulo inválido.')
  return '<script type="application/octet-stream" id="somnium-' + name + '">' + text + '</script>'
}
export function standalone(p: Project, template = SOMNIUM_PLAYER, verified = lookup(p), assets?: string) {
  const payload = pack(p, verified)
  const sources = p.scripts.length
    ? (assets ?? ['runtime', 'dotnet', 'worker'].map((name) => binaryTag(name, scriptData(name))).join(''))
    : ''
  return template.replace('SOMNIUM_PAYLOAD', () => payload).replace('SOMNIUM_MANAGED_ASSETS', () => sources)
}
