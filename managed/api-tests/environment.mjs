// SPDX-License-Identifier: MIT
// Cada teste Node inicia uma VM isolada com o mesmo conjunto de referências do jogo.
import { readFileSync, mkdirSync, mkdtempSync, copyFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { pathToFileURL } from 'node:url'

// Na distribuição de fontes, as DLLs do build intermediário não existem.
// Por padrão, teste o mesmo carregador, runtime e compilador entregues ao usuário.
async function packaged() {
  const root = new URL('../../', import.meta.url)
  const build = new URL('build/', root)
  mkdirSync(build, { recursive: true })
  const loader = resolve(mkdtempSync(new URL('manual-api-', build)), 'loader.mjs')
  copyFileSync(new URL('engine/dotnet.bin', root), loader)
  await import(pathToFileURL(loader).href)
  let host
  const net = {
    setModuleImports(name, imports) {
      if (name !== 'somnium') throw Error('Módulo desconhecido: ' + name)
      host = imports.command
    },
  }
  const vm = await globalThis.somniumNet(
    readFileSync(new URL('engine/runtime.bin', root), 'base64'),
    readFileSync(new URL('engine/compiler.bin', root), 'base64'),
    (...args) => host(...args),
  )
  return { net, vm }
}

// A opção de testar uma DLL avulsa continua usando o SDK na árvore de desenvolvimento.
async function development() {
  const framework = new URL('../vm/bin/Release/net10.0/wwwroot/_framework/', import.meta.url)
  const { dotnet } = await import(new URL('dotnet.js', framework))
  const api = pathToFileURL(resolve(process.argv[2]))
  const dll = (name) => readFileSync(name === 'Somnium' ? api : new URL(name + '.dll', framework))
  const net = await dotnet
    .withResourceLoader((kind, name) => {
      if (name === 'Somnium.dll') {
        return Promise.resolve(
          new Response(dll('Somnium'), { headers: { 'Content-Type': 'application/octet-stream' } }),
        )
      }
    })
    .create()
  const vm = (await net.getAssemblyExports('Somnium.VM.dll')).Somnium.VM.Bridge
  for (const name of [
    'System.Private.CoreLib',
    'System.Runtime',
    'System.Collections',
    'System.Linq',
    'System.Console',
    'netstandard',
    'Somnium',
  ])
    vm.AddReference(dll(name))
  return { net, vm }
}
export const { net, vm } = await (process.argv[2] ? development() : packaged())
