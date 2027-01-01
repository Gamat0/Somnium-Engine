// SPDX-License-Identifier: MIT
import { parentPort, workerData } from 'node:worker_threads'
import { readFileSync, lstatSync, readdirSync } from 'node:fs'
import { join } from 'node:path'
import { pathToFileURL } from 'node:url'

const { root, framework } = workerData
const scripts = join(root, 'Scripts')
const utf8 = new TextDecoder('utf-8', { fatal: true })
const files = new Map()
const namePattern = /^[\p{L}_][\p{L}\p{N}_]{0,79}\.cs$/iu

// A pasta de trabalho fornece texto e metadados, nunca código do servidor.
function read(path, max) {
  const info = lstatSync(path)
  if (!info.isFile() || info.size > max) throw Error('Arquivo inválido ou grande demais em ' + path)
  const bytes = readFileSync(path)
  if (bytes.length > max) throw Error('Limite de leitura excedido em ' + path)
  return bytes
}

async function start() {
  const manifest = JSON.parse(utf8.decode(read(join(root, 'Somnium.json'), 2 * 1024 * 1024)))
  if (manifest.format !== 1 || !Array.isArray(manifest.scripts) || !manifest.project?.id)
    throw Error('Use a pasta de scripts exportada pela Somnium.')
  const api = read(join(root, 'Somnium.dll'), 16 * 1024 * 1024)
  const local = (name) => join(framework, name)
  globalThis.dotnetSidecar = true
  const { dotnet } = await import(pathToFileURL(local('dotnet.js')).href)
  const net = await dotnet.withConfig({ maxParallelDownloads: 256 }).create()
  const bridge = (await net.getAssemblyExports('Somnium.Code.dll')).Somnium.Compiler.Bridge
  // Mesmas referências do compilador de jogos em managed/vm/boot.mjs.
  for (const name of [
    'System.Private.CoreLib',
    'System.Runtime',
    'System.Collections',
    'System.Linq',
    'System.Console',
    'System.Numerics.Vectors',
    'System.ObjectModel',
    'System.Runtime.Extensions',
    'System.Text.Json',
    'System.Text.RegularExpressions',
    'netstandard',
  ])
    bridge.Reference(new Uint8Array(readFileSync(local(name + '.dll'))))
  bridge.Reference(new Uint8Array(api))
  return bridge
}

// O primeiro pedido faz o inventário. A partir daí, o editor envia somente
// os buffers modificados e pede nova leitura do disco ao salvar ou renomear.
function update(bridge, reload, buffers) {
  const next = new Map()
  const delta = Object.create(null)
  let total = 0
  function include(file, text) {
    if (text.length > 250000 || text.includes('\0')) throw Error('Texto inválido ou extenso em ' + file)
    total += Buffer.byteLength(text)
    if (total > 32 * 1024 * 1024 || next.size >= 512) throw Error('Use até 512 scripts e 32 MiB de fontes.')
    if (files.get(file) !== text) delta[file] = text
    next.set(file, text)
  }
  if (reload) {
    if (!lstatSync(scripts).isDirectory()) throw Error('Pasta Scripts ausente ou inválida.')
    for (const entry of readdirSync(scripts, { withFileTypes: true })) {
      if (!entry.isFile() || !namePattern.test(entry.name)) continue
      include(entry.name, buffers[entry.name] ?? utf8.decode(read(join(scripts, entry.name), 1_000_003)))
    }
  } else for (const [file, text] of files) include(file, buffers[file] ?? text)
  for (const [file, text] of Object.entries(buffers))
    if (namePattern.test(file) && !next.has(file)) include(file, text)
  for (const file of files.keys()) if (!next.has(file)) delta[file] = null
  if (!files.size || Object.keys(delta).length) bridge.Update(JSON.stringify(delta))
  files.clear()
  for (const [file, text] of next) files.set(file, text)
}

const bridge = await start()
parentPort.on('message', ({ id, kind, file = '', offset = 0, reload, buffers }) => {
  try {
    if (reload || buffers) update(bridge, reload, buffers ?? {})
    const result = JSON.parse(bridge.Request(kind, file, offset))
    parentPort.postMessage({ id, result })
  } catch (error) {
    parentPort.postMessage({ id, error: String(error.message || error) })
  }
})
