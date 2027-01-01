// SPDX-License-Identifier: MIT
import type { Project, CSharpSource, CSharpValue } from './model'
export interface ScriptField {
  name: string
  kind: 'float' | 'double' | 'int' | 'bool' | 'string' | 'Vector2' | 'Vector3' | 'Color' | 'GameObject'
  tooltip?: string
  header?: string
  space?: number
  lines?: number | null
  minLines?: number | null
  maxLines?: number | null
  min?: number
  max?: number
  initial: CSharpValue | null
}
export interface ScriptEvent {
  name: string
  parameters: string[]
  aliases: string[]
  header?: string | null
  tooltip?: string | null
}
export interface EventMethod {
  name: string
  parameters: string[]
}
export interface ScriptType {
  id: string
  file: string
  name: string
  component?: {
    menu: string | null
    order: number
    hierarchy: string[]
    unique: string | null
    required: string[]
  }
  fields: ScriptField[]
  events?: ScriptEvent[]
  hiddenEvents?: string[]
  methods?: EventMethod[]
  nativeMethods?: Record<string, EventMethod[]>
}
export interface Diagnostic {
  file: string
  line: number
  column: number
  length: number
  code: string
  message: string
  severity: 'warning' | 'error'
}
export interface Compilation {
  ok: boolean
  assembly: string
  types: ScriptType[]
  nativeMethods?: Record<string, EventMethod[]>
  diagnostics: Diagnostic[]
}
export interface BuiltScripts {
  assembly: string
  classes: Record<string, string>
  interacts: string[]
}
export function classesOf(c: Compilation, p: Project): BuiltScripts {
  return {
    assembly: c.assembly,
    classes: Object.fromEntries(c.types.map((t) => [t.id, t.name])),
    interacts: p.scripts.filter((f) => f.code.includes('OnInteract')).map((f) => f.id),
  }
}
export function bindings(p: Project, c: Compilation) {
  const errors: string[] = []
  const types = new Set(c.types.map((t) => t.id))
  const files = new Map(p.scripts.map((t) => [t.id, t.name]))
  for (const sc of [...p.scenes, ...p.prefabs])
    for (const obj of sc.entities)
      for (const part of obj.components ?? []) {
        if (!types.has(part.script))
          errors.push(
            obj.name +
              ' · ' +
              (files.get(part.script) ?? 'Script ausente') +
              ' precisa de uma classe que herde de SomniumBehaviour.',
          )
      }
  return errors
}
export function scriptData(name: string) {
  const data = document.getElementById('somnium-' + name)?.textContent
  if (!data) throw Error('O módulo ' + name + ' não está disponível neste pacote da Somnium.')
  return data
}

// Compilar e jogar usam ambientes independentes. Um erro ou laço sem fim
// pode ser interrompido sem desmontar o editor e sem gravar a cena em disco.
export class ManagedWorker {
  private worker: Worker
  private id = 0
  private calls = new Map<number, { ok: (data: unknown) => void; error: (e: Error) => void; clock: number }>()
  private source: string
  closed = false
  constructor() {
    const code = scriptData('dotnet') + '\n' + scriptData('worker')
    this.source = URL.createObjectURL(new Blob([code], { type: 'text/javascript' }))
    this.worker = new Worker(this.source, { name: 'Somnium • C#' })
    this.worker.onerror = (e) => {
      e.preventDefault()
      this.dispose(e.message || 'O ambiente C# foi interrompido.')
    }
    this.worker.onmessage = ({ data }) => {
      const request = this.calls.get(data.id)
      if (!request) return
      this.calls.delete(data.id)
      window.clearTimeout(request.clock)
      if (data.error) request.error(Error(data.error))
      else request.ok(data.result)
    }
  }
  call<T>(op: string, payload: unknown, timeout = 15000): Promise<T> {
    return new Promise<T>((ok, error) => {
      if (this.closed) return error(Error('A sessão C# foi encerrada.'))
      const id = ++this.id
      const clock = window.setTimeout(
        () =>
          this.dispose('C# excedeu o tempo de resposta. Verifique laços e chamadas recursivas nos scripts.'),
        timeout,
      )
      this.calls.set(id, { ok: (result) => ok(result as T), error, clock })
      this.worker.postMessage({ id, op, payload })
    })
  }
  async init(compiler = false) {
    return this.call(
      'init',
      { runtime: scriptData('runtime'), compiler: compiler ? scriptData('compiler') : '' },
      60000,
    )
  }
  dispose(reason = 'Ambiente C# encerrado.') {
    if (this.closed) return
    this.closed = true
    this.worker.terminate()
    URL.revokeObjectURL(this.source)
    for (const request of this.calls.values()) {
      window.clearTimeout(request.clock)
      request.error(Error(reason))
    }
    this.calls.clear()
  }
}

let compiler: ManagedWorker | undefined
let starting: Promise<unknown> | undefined
let sources = ''
let latest: Promise<Compilation> | undefined
let compiled: Compilation | undefined
// O editor e o compilador compartilham uma VM. As partidas usam VMs próprias.
async function editorSession() {
  if (!compiler || compiler.closed) {
    compiler = new ManagedWorker()
    starting = compiler.init(true)
  }
  const current = compiler
  try {
    await starting
    return current
  } catch (error) {
    current.dispose()
    throw error
  }
}
export async function editorTool<T>(command: string, data: unknown) {
  const vm = await editorSession()
  return vm.call<T>('editor', { command, json: JSON.stringify(data) }, 60000)
}
export function lookup(p: Project) {
  return p.scripts.length && JSON.stringify(p.scripts) === sources ? compiled : undefined
}
export function compileScripts(scripts: CSharpSource[]) {
  const key = JSON.stringify(scripts)
  if (key === sources && latest) return latest
  sources = key
  compiled = undefined
  latest = (async () => {
    let current: ManagedWorker | undefined
    try {
      current = await editorSession()
      const result = await current.call<Compilation>('compile', key, 60000)
      for (const type of result.types) type.nativeMethods = result.nativeMethods
      if (sources === key) compiled = result
      return result
    } catch (error) {
      if (sources === key) {
        sources = ''
        latest = undefined
      }
      current?.dispose()
      throw error
    }
  })()
  return latest
}
export function diagnosticText(d: Diagnostic) {
  return d.file + '(' + d.line + ',' + d.column + ') · ' + d.code + ' · ' + d.message
}
