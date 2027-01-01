// SPDX-License-Identifier: MIT
// Execute com Node a partir da raiz da Somnium.
import { readFileSync, mkdirSync, writeFileSync } from 'node:fs'
import { createHash } from 'node:crypto'
import { build } from 'esbuild'
import { zipSync, unzipSync } from 'fflate'
import assert from 'node:assert/strict'

const dir = 'extras/Compatibilidade/'
const read = (f) => readFileSync(f, 'utf8')
const base64 = (f) => readFileSync(f, 'base64')
const version = JSON.parse(read('package.json')).version
assert.match(version, /^\d+\.\d+\.\d+$/)
const prefix = 'Somnium-' + version + '-Conversor'
const loader = read('engine/dotnet.bin')
const code = (
  await build({
    entryPoints: [dir + 'interface.mjs'],
    bundle: true,
    format: 'iife',
    target: 'es2022',
    write: false,
    minify: true,
  })
).outputFiles[0].text
const worker = loader + '\n' + read(dir + 'compilador.mjs')
assert.ok(!/<\/script/i.test(worker + code))
const items = {
  version,
  runtime: base64('engine/runtime.bin'),
  compiler: base64('engine/compiler.bin'),
  app: code,
  css: read(dir + 'estilo.css'),
  worker,
  examples: JSON.stringify(
    ['Perfis.cs', 'Impacto.cs'].map((name) => ({ name, code: read('art/components/' + name) })),
  ).replaceAll('<', '\\u003c'),
  license: (read('LICENSE') + '\n\n' + read('dist/Licencas.txt'))
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;'),
}
const html = read(dir + 'painel.html').replace(/\{\{(\w+)\}\}/g, (_, key) => {
  assert.ok(Object.hasOwn(items, key), key)
  return items[key]
})
mkdirSync('release', { recursive: true })
const names = [
  'painel.html',
  'estilo.css',
  'interface.mjs',
  'compilador.mjs',
  'gerar.mjs',
  'testar.mjs',
  'validar-ide.mjs',
  'LEIA-ME.md',
]
const archive = Object.fromEntries(names.map((n) => [dir + n, readFileSync(dir + n)]))
archive.LICENSE = readFileSync('LICENSE')
archive['Conversor.html'] = Buffer.from(html)
const packed = zipSync(archive, { level: 4, mtime: new Date(2000, 0, 1) })
const unpacked = unzipSync(packed)
for (const [k, v] of Object.entries(archive)) assert.equal(Buffer.compare(unpacked[k], v), 0, k)
let hashes = ''
for (const [ext, data] of [
  ['html', html],
  ['zip', packed],
]) {
  const filename = prefix + '.' + ext
  hashes += createHash('sha256').update(data).digest('hex') + '  ' + filename + '\n'
  writeFileSync('release/' + filename, data)
}
writeFileSync('release/' + prefix + '.sha256', hashes)
console.log('Conversor offline em release/' + prefix + '.html e código da ferramenta no ZIP.')
