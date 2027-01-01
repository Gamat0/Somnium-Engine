// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { pathToFileURL } from 'node:url'
import type { ManagedApi, Call } from '../engine/managed-api'
import { bindings, classesOf, diagnosticText } from '../engine/managed'
import type { Compilation } from '../engine/managed'
import { World } from '../engine/world'
import type { CSharpSource } from '../engine/model'

// Cada teste é sequencial. A ponte aponta para a sessão em execução.
// A suíte usa os mesmos módulos distribuídos com a Somnium, inclusive Roslyn.
await import(pathToFileURL('build/dotnet-loader.mjs').href)
const net = (
  globalThis as unknown as {
    somniumNet: (runtime: string, compiler: string, call: Call) => Promise<ManagedApi>
  }
).somniumNet
let active: World
const api = await net(
  readFileSync('engine/runtime.bin', 'base64'),
  readFileSync('engine/compiler.bin', 'base64'),
  (...args) => active.managedCall(...args),
)

export function runEditorTool<T>(command: string, data: unknown): T {
  return JSON.parse(api.EditorTool(command, JSON.stringify(data)))
}

export function portUnity(scripts: CSharpSource[]) {
  assert.ok(api.PortSources)
  const converted: CSharpSource[] = JSON.parse(api.PortSources(JSON.stringify(scripts))).scripts
  const analysis: Compilation = JSON.parse(api.Compile(JSON.stringify(converted)))
  return { converted, analysis }
}

export function world(...args: ConstructorParameters<typeof World>) {
  const p = args[0]
  const w = new World(...args)
  if (p.scripts.length) {
    active = w
    const result: Compilation = JSON.parse(api.Compile(JSON.stringify(p.scripts)))
    assert.ok(result.ok, result.diagnostics.map(diagnosticText).join('\n'))
    assert.deepEqual(bindings(p, result), [])
    w.attachManaged(api, classesOf(result, p))
  }
  return w
}
