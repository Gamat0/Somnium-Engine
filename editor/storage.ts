import { id, validate } from '../engine/model'
import type { Project, Asset } from '../engine/model'
import { standalone, base64 } from '../engine/export'
import { compileScripts, diagnosticText } from '../engine/managed'

type Native = {
  postMessage: (v: string) => void
  addEventListener: (e: 'message', f: (e: MessageEvent<string>) => void) => void
}
const bridge = (window as Window & { chrome?: { webview?: Native } }).chrome?.webview
export const windows = !!bridge
const pending = new Map<string, { resolve: (s: string) => void; reject: (e: Error) => void }>()
let ticket = 0
bridge?.addEventListener('message', ({ data }) => {
  if (typeof data !== 'string') return
  const i = data.indexOf('\n'),
    j = data.indexOf('\n', i + 1)
  const key = data.slice(0, i),
    callback = pending.get(key)
  if (!callback) return
  pending.delete(key)
  const text = data.slice(j + 1)
  if (data.slice(i + 1, j) === 'ok') callback.resolve(text)
  else callback.reject(Error(text))
})
function native(cmd: string, key = '', text = '') {
  return new Promise<string>((resolve, reject) => {
    const n = String(++ticket)
    if (!bridge) return reject(Error('Disponível no aplicativo para Windows.'))
    pending.set(n, { resolve, reject })
    try {
      bridge.postMessage([n, cmd, key, text].join('\n'))
    } catch (e) {
      pending.delete(n)
      reject(e)
    }
    setTimeout(() => {
      if (pending.delete(n)) reject(Error('O aplicativo não respondeu a tempo.'))
    }, 60000)
  })
}
let db: Promise<IDBDatabase> | undefined
function database() {
  return (db ??= new Promise<IDBDatabase>((resolve, reject) => {
    const req = indexedDB.open('Somnium', 1)
    req.onerror = () => reject(req.error)
    req.onupgradeneeded = () => {
      req.result.createObjectStore('projects', { keyPath: 'id' })
      req.result.createObjectStore('previous', { keyPath: 'id' })
    }
    req.onsuccess = () => resolve(req.result)
  }))
}
async function query<T>(fn: (s: IDBObjectStore) => IDBRequest<T>, store = 'projects') {
  const conn = await database()
  return new Promise<T>((resolve, reject) => {
    const r = fn(conn.transaction(store).objectStore(store))
    r.onsuccess = () => resolve(r.result)
    r.onerror = () => reject(r.error)
  })
}
export const maxSize = 96 * 1024 * 1024
export const config = {
  read<T>(k: string, def: T): T {
    try {
      return JSON.parse(localStorage.getItem('somnium.' + k) ?? 'null') ?? def
    } catch {
      return def
    }
  },
  set(k: string, v: unknown) {
    localStorage.setItem('somnium.' + k, JSON.stringify(v))
  },
}
export type Summary = Pick<Project, 'id' | 'name' | 'updated' | 'template' | 'cover' | 'version'> & {
  mode: string
  scenes: number
}
export function summary(p: Project): Summary {
  const { id, name, updated, template, cover, version } = p
  return {
    id,
    name,
    updated,
    template,
    cover,
    version,
    mode: p.scenes.find((s) => s.id === p.start)!.mode,
    scenes: p.scenes.length,
  }
}
export class ProjectConflict extends Error {
  constructor() {
    super('O projeto mudou em outra janela. Use Ctrl+S para salvar uma cópia das suas alterações.')
  }
}
export const storage = {
  async list(warn: (s: string) => void) {
    let keys = windows
      ? (await native('list')).split('\n').filter(Boolean)
      : ((await query((s) => s.getAllKeys())) as string[])
    const arr: Summary[] = []
    for (const key of keys)
      try {
        arr.push(summary(await storage.load(key)))
      } catch (e) {
        warn(key + ' — ' + String(e))
      }
    return arr
  },
  async load(key: string) {
    const value = windows ? JSON.parse(await native('read', key)) : await query((s) => s.get(key))
    const p = validate(value)
    if (p.id !== key) throw Error('Identificador diferente do arquivo. Importe como uma cópia.')
    return p
  },
  async previous(key: string) {
    const prev = await query((s) => s.get(key), 'previous')
    if (!prev) throw Error('Nenhuma versão anterior salva.')
    return { ...validate(prev), id: id(), name: String(prev.name).slice(0, 235) + ' (recuperado)' }
  },
  // A revisão pertence à janela que abriu o documento. Uma consulta à biblioteca
  // não pode autorizar a substituição de uma versão mais recente.
  async save(project: Project, base?: { updated: number; changed: boolean }) {
    const updated = base && !base.changed ? base.updated : Math.max(Date.now(), (base?.updated ?? 0) + 1)
    const p = validate({ ...project, updated })
    const data = JSON.stringify(p, null, 2)
    if (new Blob([data]).size > maxSize) throw Error('O projeto excede 96 MiB. Remova ou reduza recursos.')
    if (windows) await native('save', p.id, data)
    else {
      const conn = await database()
      await new Promise<void>((resolve, reject) => {
        const tx = conn.transaction(['projects', 'previous'], 'readwrite')
        const projects = tx.objectStore('projects'),
          old = projects.get(p.id)
        tx.oncomplete = () => resolve()
        tx.onabort = () => reject(tx.error ?? new ProjectConflict())
        old.onsuccess = () => {
          if (base ? old.result?.updated !== base.updated : old.result !== undefined) {
            tx.abort()
            return
          }
          // Atualizar a miniatura sem editar não deve descartar a última cópia recuperável.
          if (base && !base.changed) {
            if (old.result.cover !== p.cover) projects.put({ ...old.result, cover: p.cover })
            return
          }
          if (base) tx.objectStore('previous').put(old.result)
          projects.put(p)
        }
      })
    }
    return p
  },
  root: () => (windows ? native('root') : Promise.resolve('Armazenamento local deste navegador')),
  show: (k = '') => native('show', k),
  dirty: (v: boolean) => {
    if (windows) native('dirty', '', v ? '1' : '0').catch(console.error)
  },
}
function download(text: BlobPart, name: string) {
  const url = URL.createObjectURL(new Blob([text], { type: 'application/octet-stream' }))
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = name
  anchor.click()
  setTimeout(() => URL.revokeObjectURL(url), 30000)
}
export async function saveScriptWorkspace(project: Project, bytes: Uint8Array) {
  const file =
    'Scripts-' +
    (project.name
      .normalize('NFD')
      .replace(/[^A-Za-z0-9]+/g, '-')
      .replace(/^-+|-+$/g, '')
      .slice(0, 60) || 'Somnium')
  if (windows) return native('ide', file, base64(bytes))
  download(new Uint8Array(bytes), file + '.zip')
  return file + '.zip'
}
export async function exportCSharp(name: string, code: string) {
  if (windows) return native('cs', name.slice(0, -3), code || '// Somnium\n')
  download(code, name)
  return name
}
export async function saveScript(name: string, code: string) {
  const file =
    name
      .normalize('NFD')
      .replace(/[^A-Za-z0-9]+/g, '-')
      .slice(0, 64) || 'Script'
  if (windows) return native('lua', file, code || '-- Somnium\n')
  download(code, file + '.lua')
  return file + '.lua'
}
export type Format = 'windows' | 'html' | 'copy'
export async function deliver(p: Project, format: Format) {
  const slug =
    p.name
      .normalize('NFD')
      .replace(/[^A-Za-z0-9]+/g, '-')
      .replace(/^-+|-+$/g, '')
      .slice(0, 66) || 'Jogo'
  if (format !== 'copy' && p.scripts.length) {
    const result = await compileScripts(p.scripts)
    if (!result.ok) throw Error(result.diagnostics.map(diagnosticText).join('\n'))
  }
  const data = format === 'copy' ? JSON.stringify(p, null, 2) : standalone(p)
  if (windows) {
    const path = await native(format, slug, data)
    return { slug, path }
  }
  if (format === 'windows') throw Error('Use o aplicativo Windows para exportar o executável.')
  const name = slug + (format === 'html' ? '.html' : '.somnium')
  download(data, name)
  return { slug, path: name }
}
export async function readProject(file: File): Promise<Project> {
  if (file.size > maxSize) throw Error('Arquivo maior que 96 MiB.')
  const text = await file.text()
  let data: unknown
  try {
    data = JSON.parse(text.replace(/^\uFEFF/, ''))
  } catch {
    throw Error(
      'Não foi possível ler o projeto. Confira se o arquivo .somnium está completo e em formato JSON.',
    )
  }
  if (data && typeof data === 'object' && 'somniumFolder' in data && data.somniumFolder === 1)
    throw Error(
      'Este arquivo é o índice de uma pasta. No editor Windows, use Salvar como para gerar um arquivo .somnium e importe esse arquivo.',
    )
  const p = validate(data)
  return { ...p, id: id(), updated: Date.now() }
}
const formats: Record<string, [Asset['kind'], string]> = {
  jpg: ['image', 'image/jpeg'],
  jpeg: ['image', 'image/jpeg'],
  png: ['image', 'image/png'],
  gif: ['image', 'image/gif'],
  webp: ['image', 'image/webp'],
  glb: ['model', 'model/gltf-binary'],
  wav: ['audio', 'audio/wav'],
  mp3: ['audio', 'audio/mpeg'],
  ogg: ['audio', 'audio/ogg'],
  m4a: ['audio', 'audio/mp4'],
  webm: ['audio', 'audio/webm'],
}
export const accept = Object.keys(formats)
  .map((k) => '.' + k)
  .join(',')
export async function readAsset(file: File): Promise<Asset> {
  const f = formats[file.name.split('.').at(-1)?.toLowerCase() ?? '']
  if (!f) throw Error('Formato não suportado — ' + file.name)
  if (!file.size || file.size > 32 * 1024 * 1024) throw Error('Recurso vazio ou maior que 32 MiB.')
  const [kind, type] = f
  if (kind === 'image') {
    const image = await createImageBitmap(file)
    const large = image.width > 8192 || image.height > 8192
    image.close()
    if (large) throw Error('Reduza a imagem a no máximo 8192 pixels de cada lado.')
  }
  if (kind === 'model') {
    const data = await file.arrayBuffer()
    const header = new DataView(data)
    if (
      header.getUint32(0, true) !== 0x46546c67 ||
      header.getUint32(4, true) !== 2 ||
      header.getUint32(8, true) !== data.byteLength
    )
      throw Error('GLB inválido.')
    const json = JSON.parse(new TextDecoder().decode(new Uint8Array(data, 20, header.getUint32(12, true))))
    if ([...(json.images ?? []), ...(json.buffers ?? [])].some((v) => v.uri && !v.uri.startsWith('data:')))
      throw Error('Inclua texturas e buffers dentro do GLB.')
    if (json.extensionsRequired?.some((key: string) => /draco|meshopt|basisu/i.test(key)))
      throw Error('Exporte o GLB sem Draco, Meshopt ou KTX2.')
  }
  const data = await new Promise<string>((resolve, reject) => {
    const reader = new FileReader()
    reader.onload = () => resolve('data:' + type + ';base64,' + String(reader.result).split(',')[1])
    reader.onerror = () => reject(reader.error)
    reader.readAsDataURL(file)
  })
  return { name: file.name, kind, data, id: id() }
}
