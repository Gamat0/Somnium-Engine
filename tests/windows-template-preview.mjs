// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { mkdirSync, mkdtempSync, readFileSync, readdirSync, existsSync, writeFileSync } from 'node:fs'
import { createHash } from 'node:crypto'
import { resolve, join } from 'node:path'
import { spawnSync } from 'node:child_process'

const version = JSON.parse(readFileSync('package.json')).version
const args = process.argv.slice(2).filter((x) => !x.startsWith('--'))
const all = process.argv.includes('--all-looks')
const root = resolve(args[0] || 'dist/Windows-' + version)
mkdirSync('build', { recursive: true })
const output = resolve(args[1] || mkdtempSync('build/template-preview-'))
const warp = process.argv.includes('--warp')
const { templates, looks } = JSON.parse(readFileSync(join(root, 'Library/catalog.json')))
const examples = templates.filter((t) => !['flat', 'space'].includes(t.key))
assert.equal(examples.length, 8)
assert.equal(looks.length, 4)
const hash = (path) => createHash('sha256').update(readFileSync(path)).digest('hex')
const run = (key, style, dir) =>
  spawnSync(
    join(root, 'Somnium.Editor.exe'),
    ['--try-template', key, style, '--test', dir, ...(warp ? ['--warp'] : [])],
    { cwd: root, windowsHide: true },
  )
const checks = []
for (const [i, { key, name }] of examples.entries()) {
  const source = join(root, 'Library', key + '.somnium')
  const original = hash(source)
  const covers = new Set(
    looks.map((p) => hash(join(root, 'Library', key + (p.profile ? '-' + p.key : '') + '.png'))),
  )
  assert.equal(covers.size, 4)
  const variants = all ? looks : [looks[(i + 1) % looks.length]]
  const images = ['beginSHA256', 'playSHA256', 'winSHA256'].map((field) => ({ field, hashes: new Set() }))
  for (const profile of variants) {
    const dir = all ? join(output, key, profile.key) : join(output, key)
    const result = run(key, profile.key, dir)
    if (result.error) throw result.error
    const failure = join(dir, 'error.txt')
    assert.equal(result.status, 0, existsSync(failure) ? readFileSync(failure, 'utf8') : name)
    const info = JSON.parse(readFileSync(join(dir, 'result.json')))
    assert.equal(info.mode, 'Prévia')
    assert.equal(info.api, 'Direct3D 12')
    if (warp) assert.match(info.adapter, /^WARP/)
    for (const { field, hashes } of images) {
      const digest = info.games[0][field]
      assert.match(digest, /^[a-f0-9]{64}$/i)
      hashes.add(digest)
    }
    assert.equal(info.games.length, 1)
    assert.equal(info.games[0].key, key)
    assert.equal(info.games[0].status, 'won')
    assert.equal(info.games[0].previewStyle, profile.key)
    assert.equal(hash(source), original)
    assert.ok(
      !readdirSync(dir, { recursive: true }).some((f) =>
        /\.somnium$|Projeto\.somnium\.json$|\.prefs\.json$/.test(f),
      ),
    )
    checks.push({ name, style: profile.name, adapter: info.adapter, ...info.games[0] })
    console.log(name, profile.name, info.games[0].status)
  }
  for (const { field, hashes } of images) assert.equal(hashes.size, variants.length, name + ' · ' + field)
}
for (const [key, style] of [
  ['space', 'original'],
  ['../exemplo', 'moon'],
  ['tides', 'ausente'],
]) {
  const dir = join(output, 'recusado-' + style)
  const result = run(key, style, dir)
  assert.equal(result.status, 1)
  assert.match(
    readFileSync(join(dir, 'error.txt'), 'utf8'),
    /Escolha um jogo de exemplo|Estilo de projeto desconhecido/,
  )
}
writeFileSync(join(output, 'previas.json'), JSON.stringify(checks, null, 2))
console.log(
  checks.length + ' partidas em 8 jogos sem criar projetos, 32 prévias visuais e 3 entradas inválidas OK',
)
