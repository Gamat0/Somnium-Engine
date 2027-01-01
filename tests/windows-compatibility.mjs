// SPDX-License-Identifier: MIT
// Exercita os cinco exemplos e as duas cenas antigas sem alterar a biblioteca.
import { readFileSync, existsSync } from 'node:fs'
import { join, resolve } from 'node:path'
import { spawnSync } from 'node:child_process'
import { createHash } from 'node:crypto'
import assert from 'node:assert/strict'
const dig = (b) => createHash('sha256').update(b).digest('hex')
const oldRoot = process.argv[2] ?? 'dist/Windows/Library'
const historic = existsSync(join(oldRoot, 'stars.somnium'))
if (process.argv[2]) assert.ok(historic, 'Biblioteca antiga não encontrada')
const root = historic ? oldRoot : 'build/d3d12/Library'
const runtime = resolve('build/d3d12/Runtime')
console.log(
  historic
    ? 'Origem · Biblioteca anterior da Somnium'
    : 'Origem · Cópias sem campos opcionais posteriores à versão 0.3',
)
for (const key of ['flat', 'space', 'stars', 'doors', 'archipelago', 'orbit', 'boreal']) {
  const file = join(root, key + '.somnium')
  const before = readFileSync(file)
  const project = JSON.parse(before)
  if (!historic) {
    delete project.layerNames
    delete project.inputActions
    delete project.editorTools
    for (const scene of [...project.scenes, ...project.prefabs]) {
      delete scene.volumes
      for (const e of scene.entities) {
        delete e.renderLayer
        delete e.lodIndex
        delete e.lodGroup
        if (e.camera) delete e.camera.cullingMask
      }
    }
  }
  const commands = [
    { op: 'validate', project },
    { op: 'start', project },
    { op: 'tick', steps: 60, held: [], taps: [] },
    { op: 'stop' },
  ]
  const run = spawnSync(
    join(runtime, 'node.exe'),
    ['--permission', '--allow-addons', '--allow-fs-read=.', 'simulation.mjs'],
    {
      cwd: runtime,
      input: commands.map((c) => JSON.stringify(c)).join('\n') + '\n',
      encoding: 'utf8',
      windowsHide: true,
      maxBuffer: 96 * 1024 * 1024,
      timeout: 60000,
    },
  )
  assert.equal(run.status, 0, run.stderr)
  const parsed = run.stdout
    .trim()
    .split(/\r?\n/)
    .map((s) => JSON.parse(s))
  assert.equal(parsed.length, commands.length)
  for (const reply of parsed) assert.ok(!reply.error, reply.error)
  const [restored, initial, after] = parsed
  assert.equal(restored.name, project.name)
  assert.deepEqual(
    restored.scenes.map((s) => s.entities.map((e) => e.id)),
    project.scenes.map((s) => s.entities.map((e) => e.id)),
  )
  assert.deepEqual(restored.scripts, project.scripts)
  assert.equal(initial.state.kernel, 'C++ x64')
  assert.equal(initial.scene.id, restored.start)
  assert.equal(after.state.kernel, 'C++ x64')
  assert.ok(after.state.frame >= 60 || after.state.status !== 'playing')
  assert.equal(dig(readFileSync(file)), dig(before))
  console.log(
    restored.name +
      ' · ' +
      restored.scenes.length +
      ' cena(s) · ' +
      after.state.frame +
      ' passos · arquivo preservado',
  )
}
