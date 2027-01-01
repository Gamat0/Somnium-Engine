// SPDX-License-Identifier: MIT
// Gera um conjunto fechado. A arte privada e outros arquivos locais ficam de fora.
import { mkdirSync, readFileSync, writeFileSync, renameSync } from 'node:fs'
import { dirname, join } from 'node:path'
import assert from 'node:assert/strict'
import { zipSync, unzipSync } from 'fflate'
import { artwork, cover, icon, render, windowsIcon } from '../art/signature.mjs'
import { guide } from '../art/brand-guide.mjs'

const prefix = 'Identidade-Somnium'
const output = join('release', prefix)
const files = {}
function put(key, bytes) {
  files[prefix + '/' + key] = Buffer.from(bytes)
  const path = join(output, key)
  mkdirSync(dirname(path), { recursive: true })
  writeFileSync(path, bytes)
}
const lines = [
  ['horizontal', 'Logo/Somnium-Engine', 'Horizontal', 3060],
  ['vertical', 'Logo/Somnium-Engine-Vertical', 'Vertical', 2240],
  ['symbol', 'Simbolo/Somnium', 'Símbolo', 2048],
]
const variants = [
  ['color', '', 'Fundo escuro', '#0B1021'],
  ['light', '-Fundo-Claro', 'Fundo claro', '#FAFAF6'],
  ['white', '-Branco', 'Branca', '#212B4A'],
  ['ink', '-Tinta', 'Azul-noite', '#E5E8F2'],
]
const previews = []
for (const [shape, filename, label, width] of lines) {
  const choices = []
  for (const [theme, suffix, name, bg] of variants) {
    const base = filename + suffix
    const svg = artwork(shape, theme)
    const png = render(svg, width)
    assert.equal(png.readUInt32BE(16), width)
    assert.equal(png[25], 6, 'A exportação precisa ter canal alfa.')
    put(base + '.svg', svg)
    put(base + '.png', png)
    choices.push({ name, bg, base, height: png.readUInt32BE(20) })
  }
  previews.push({ shape, label, width, choices })
}
put('Icones/Somnium.ico', windowsIcon())
put('Icones/Somnium.svg', icon())
put('Icones/favicon.svg', icon(true))
for (const width of [16, 24, 32, 48, 64, 128, 256, 512, 1024])
  put('Icones/Somnium-' + width + '.png', render(icon(width <= 24), width))
put('Simbolo/Somnium-Mini.svg', readFileSync('art/mark-small.svg'))
put('Somnium-Engine.png', render(cover(), 3600))
put('Somnium-Engine-Clara.png', render(cover(true), 3600))
put('Guia.html', guide(previews))
put('LICENSE.txt', readFileSync('LICENSE'))
const dest = join('release', prefix + '.zip')
const packed = zipSync(files, { level: 6, mtime: new Date(2000, 0, 1) })
writeFileSync(dest + '.tmp', packed)
const opened = unzipSync(readFileSync(dest + '.tmp'))
assert.deepEqual(Object.keys(opened).sort(), Object.keys(files).sort())
for (const [k, data] of Object.entries(files)) assert.ok(data.equals(opened[k]), k)
renameSync(dest + '.tmp', dest)
console.log(dest + ' · ' + Object.keys(files).length + ' arquivos verificados')
