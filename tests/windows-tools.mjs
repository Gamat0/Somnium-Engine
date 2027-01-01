// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { spawnSync } from 'node:child_process'
import path from 'node:path'
import { strFromU8, unzlibSync } from 'fflate'
const folder = path.resolve('build/d3d12')
const read = (name) => JSON.parse(readFileSync(path.join(folder, 'Library', name), 'utf8'))
const project = read('prism.somnium')
const data = project.editorTools,
  catalog = read('catalog.json')
const scene = project.scenes[0]
const block = scene.entities.find((e) => e.name === '01_Bloco_Verde')
const locked = scene.entities.find((e) => e.locked)
const commands = [
  { op: 'tools', data },
  {
    op: 'tools',
    data: [
      {
        ...data[0],
        code: 'using Somnium.Editor; public class A { [MenuItem("Teste")] public static int Falha() => 1; }',
      },
    ],
  },
  {
    op: 'tools',
    data: [
      {
        ...data[0],
        code: 'using Somnium.Editor; public class A { static A()=>throw new System.Exception("Não deve executar"); [MenuItem("Teste")] public static void Ir(EditorContext c){} }',
      },
    ],
  },
  { op: 'analyze', data },
]
const action = (command, values, selected = block.id) => ({
  op: 'tools',
  data,
  project,
  scene: scene.id,
  command,
  args: { catalog, values, selection: [selected] },
})
commands.push(
  action('Prisma/Criar escada', { degraus: 3, largura: 3.25, colisao: false }),
  action('Seleção/Numerar objetos', { prefixo: 'Teste' }),
  action('Seleção/Numerar objetos', {}, locked.id),
  action('Prisma/Criar escada', { degraus: 140 }),
  { op: 'pack', project },
)
function run(request) {
  const task = spawnSync(
    path.join(folder, 'Runtime/node.exe'),
    ['--permission', '--allow-addons', '--allow-fs-read=.', 'simulation.mjs'],
    {
      cwd: path.join(folder, 'Runtime'),
      encoding: 'utf8',
      windowsHide: true,
      timeout: 60000,
      maxBuffer: 36 * 1024 * 1024,
      input: JSON.stringify(request) + '\n',
    },
  )
  assert.equal(task.status, 0, task.stderr)
  return JSON.parse(task.stdout)
}
const info = run(commands[0])
assert.ok(info.ok, JSON.stringify(info).slice(0, 1400))
assert.equal(info.commands.length, 2)
assert.equal(info.commands[0].parameters.length, 4)
assert.equal(info.commands[0].parameters[1].value, 0.25)
assert.equal(info.assembly, undefined)
const bad = run(commands[1])
assert.equal(bad.ok, false)
assert.equal(bad.diagnostics[0].code, 'SOM101')
assert.equal(run(commands[2]).ok, true)
assert.equal(run(commands[3]).ok, false)
const stairs = run(commands[4])
assert.ok(stairs.scene, stairs.error)
assert.equal(stairs.scene.entities.length, scene.entities.length + 3)
assert.equal(stairs.selection.length, 3)
assert.equal(stairs.scene.entities.at(-1).scale[0], 3.25)
assert.equal(stairs.scene.entities.at(-1).collider, undefined)
assert.equal(stairs.scene.entities.at(-1).position[0], block.position[0])
assert.equal(stairs.messages.length, 1)
const rename = run(commands[5])
assert.equal(rename.scene.entities.find((e) => e.id === block.id).name, 'Teste 01')
assert.match(run(commands[6]).error, /Desbloqueie/)
assert.match(run(commands[7]).error, /128 degraus/)
const p = run(commands[8])
assert.ok(p.data, p.error)
const exported = JSON.parse(strFromU8(unzlibSync(Buffer.from(p.data, 'base64'))))
assert.equal(exported.editorTools, undefined)
assert.equal(exported.scenes[0].editorView, undefined)
console.log(
  'Extensões C# · atributos, diagnóstico, descoberta sem execução, seleção, tipos, bloqueios, validação e remoção no player Web OK.',
)
