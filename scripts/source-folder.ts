// SPDX-License-Identifier: MIT
import { lstatSync, readFileSync } from 'node:fs'
import { basename, join, resolve, dirname } from 'node:path'
import { z } from 'zod'

// Mesma versão de Projeto.somnium.json que o editor Windows produz em ProjectTree.cs.
const entry = 'Projeto.somnium.json'
const limit = 96 * 1024 * 1024
const text = new TextDecoder('utf-8', { fatal: true })
const formats = new Map([
  ['image/png', 'png'],
  ['image/jpeg', 'jpg'],
  ['image/gif', 'gif'],
  ['image/webp', 'webp'],
  ['audio/wav', 'wav'],
  ['audio/mpeg', 'mp3'],
  ['audio/ogg', 'ogg'],
  ['audio/webm', 'webm'],
  ['audio/mp4', 'm4a'],
  ['model/gltf-binary', 'glb'],
])
const media = new Map([
  ['image', 'Textures'],
  ['audio', 'Audio'],
  ['model', 'Models'],
])
const locations = new Map([
  ['scripts', ['Scripts', 'cs']],
  ['editorTools', ['Editor', 'cs']],
  ['materials', ['Materials', 'mat.json']],
  ['scenes', ['Scenes', 'scene.json']],
  ['prefabs', ['Prefabs', 'prefab.json']],
])
const ref = z.object({
  path: z.string().max(220),
  id: z.string().regex(/^[\w-]{1,80}$/),
  name: z.string().optional(),
  mime: z.string().optional(),
  kind: z.string().optional(),
})
const manifest = z.object({
  somniumFolder: z.literal(1),
  project: z.record(z.string(), z.unknown()),
  files: z.record(z.string(), z.array(ref)),
})

export function projectFromDisk(input: string): unknown {
  const target = resolve(input)
  const info = lstatSync(target)
  if (info.isSymbolicLink()) throw Error('O projeto contém um link.')
  if (info.isFile() && basename(target).toLowerCase() !== entry.toLowerCase()) {
    if (info.size > limit) throw Error('O projeto excede 96 MiB.')
    return JSON.parse(text.decode(readFileSync(target)))
  }
  const dir = info.isDirectory() ? target : dirname(target)
  if (lstatSync(dir).isSymbolicLink()) throw Error('Link na pasta do projeto.')
  let total = 0
  const seen = new Set<string>()
  function bytes(relative: string) {
    const key = relative.toLowerCase()
    if (seen.has(key)) throw Error('Arquivo repetido no índice. ' + relative)
    seen.add(key)
    let path = dir
    for (const piece of relative.split('/')) {
      path = join(path, piece)
      if (lstatSync(path).isSymbolicLink()) throw Error('O projeto contém um link. ' + relative)
    }
    const file = lstatSync(path)
    total += file.size
    if (!file.isFile() || file.size > limit || total > limit * 2)
      throw Error('Arquivo inválido ou maior que o limite. ' + relative)
    return readFileSync(path)
  }
  const { files, project } = manifest.parse(JSON.parse(text.decode(bytes(entry))))
  for (const bucket of [...locations.keys(), 'assets'])
    if (Object.hasOwn(project, bucket)) throw Error('Dados duplicados no índice de autoria.')
  for (const [bucket, links] of Object.entries(files)) {
    if (bucket !== 'assets' && !locations.has(bucket)) throw Error('Categoria desconhecida. ' + bucket)
    project[bucket] = links.map(({ id, path, kind, mime, name }) => {
      const [folder, extension] =
        bucket === 'assets' ? [media.get(kind || ''), formats.get(mime || '')] : locations.get(bucket)!
      const [root, sub, file, ...extra] = path.split('/')
      if (
        !folder ||
        !extension ||
        root !== 'Assets' ||
        sub !== folder ||
        !file ||
        extra.length ||
        file.length > 160 ||
        /[\\:*?"<>|\u0000-\u001f]/.test(file) ||
        /^(con|aux|prn|nul|com\d|lpt\d)(\.|$)/i.test(file) ||
        !file.toLowerCase().endsWith('.' + extension)
      )
        throw Error('Caminho inválido no projeto. ' + path)
      const raw = bytes(path)
      if (bucket === 'assets') {
        if (raw.byteLength > 33750000) throw Error('Mídia maior que o limite.')
        return { id, name, kind, data: 'data:' + mime + ';base64,' + raw.toString('base64') }
      }
      const source = text.decode(raw)
      if (bucket === 'scripts' || bucket === 'editorTools') return { id, name, code: source }
      const item = JSON.parse(source)
      if (item?.id !== id) throw Error('ID diferente do índice. ' + path)
      return item
    })
  }
  if (Buffer.byteLength(JSON.stringify(project)) > limit) throw Error('O projeto reconstruído excede 96 MiB.')
  return project
}
