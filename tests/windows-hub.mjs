// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { spawnSync } from 'node:child_process'
import { existsSync, mkdirSync, mkdtempSync, readFileSync } from 'node:fs'
import { join, resolve } from 'node:path'

const version = JSON.parse(readFileSync('package.json')).version
const root = resolve(process.argv[2] || 'dist/Windows-' + version)
const manifest = JSON.parse(readFileSync(join(root, 'Files.json')))
for (const exe of ['Somnium.Hub.exe', 'Somnium.Editor.exe']) {
  assert.ok(
    existsSync(join(root, exe)) && manifest.editor.includes(exe) && !manifest.player.includes(exe),
    exe,
  )
}
mkdirSync('build', { recursive: true })
const report = resolve(process.argv[3] ?? mkdtempSync('build/hub-windows-'))
assert.ok(!existsSync(join(report, 'Perfil')), 'Escolha uma pasta nova para o perfil de teste.')
const result = spawnSync(join(root, 'Somnium.Hub.exe'), ['--test', report, '--hub-checks'], {
  cwd: root,
  windowsHide: true,
})
if (result.error) throw result.error
if (result.status !== 0) {
  const error = join(report, 'error.txt')
  throw Error(existsSync(error) ? readFileSync(error, 'utf8') : 'O teste do Hub falhou.')
}
const run = JSON.parse(readFileSync(join(report, 'hub.json')))
assert.equal(new Set([run.hub, ...run.editors]).size, 3)
assert.equal(run.editors.length, 2)
assert.equal(run.passed, run.checks.length)
assert.ok(run.passed >= 70)
assert.ok(run.createdEditor && run.createdEditor !== run.hub && run.createdEditor !== run.editors[1])
for (const name of [
  'hub-bem-vindo',
  'hub-destaque',
  'hub-biblioteca',
  'hub-lista',
  'hub-criar',
  'hub-duplicar',
  'hub-modelos',
  'hub-lixeira',
  'hub-editores',
  'hub-aprender',
  'hub-farol-compacto',
  'hub-oficina-compacto',
  'hub-preferencias',
  'hub-compacto',
]) {
  const image = readFileSync(join(report, name + '.png'))
  assert.equal(image.readUInt32BE(0), 0x89504e47)
  const compact = name.endsWith('-compacto')
  assert.equal(image.readUInt32BE(16), compact ? 900 : 1280)
  assert.equal(image.readUInt32BE(20), compact ? 580 : name === 'hub-destaque' ? 718 : 768)
}
for (const name of ['hub', 'primeiro-editor', 'dois-editores', 'editor-fechado']) {
  const image = readFileSync(join(report, name + '.png'))
  assert.equal(image.readUInt32BE(0), 0x89504e47)
  assert.equal(image.readUInt32BE(16), 1280)
}
console.log(run.passed + ' verificações no Hub, dois editores simultâneos e criação de um estudo. ' + report)
