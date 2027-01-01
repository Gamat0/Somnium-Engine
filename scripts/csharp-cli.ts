import { readFileSync } from 'node:fs'
import { pathToFileURL } from 'node:url'
import { bindings, diagnosticText } from '../engine/managed'
import type { Compilation } from '../engine/managed'
import type { ManagedApi } from '../engine/managed-api'
import type { Project } from '../engine/model'
import { shapes } from '../engine/model'

let vm: ManagedApi | undefined
async function session() {
  if (!vm) {
    await import(pathToFileURL('build/dotnet-loader.mjs').href)
    const net = (
      globalThis as unknown as {
        somniumNet: (runtime: string, compiler: string, call: () => string) => Promise<ManagedApi>
      }
    ).somniumNet
    vm = await net(
      readFileSync('engine/runtime.bin', 'base64'),
      readFileSync('engine/compiler.bin', 'base64'),
      () => '',
    )
  }
  return vm
}
export async function editorCatalog() {
  return (await session()).EditorTool('catalog', JSON.stringify(shapes))
}
export async function verifyTools(p:Project){
  if(!p.editorTools?.length)return
  const result:Compilation=JSON.parse((await session()).CompileTools(JSON.stringify(p.editorTools)))
  if(!result.ok)throw Error(result.diagnostics.map(diagnosticText).join('\n'))
}
export async function compile(p: Project): Promise<Compilation | undefined> {
  if (!p.scripts.length) return
  const result: Compilation = JSON.parse((await session()).Compile(JSON.stringify(p.scripts)))
  if (!result.ok) throw Error(result.diagnostics.map(diagnosticText).join('\n'))
  const errors = bindings(p, result)
  if (errors.length) throw Error(errors.join('\n'))
  return result
}
