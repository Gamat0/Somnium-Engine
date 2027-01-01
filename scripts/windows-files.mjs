// SPDX-License-Identifier: MIT
// Só o produto do publish e os recursos explícitos pertencem à distribuição.
// Um arquivo pessoal salvo ao lado do editor nunca deve ir para um jogo.
import { readdirSync, writeFileSync, readFileSync, statSync } from 'node:fs'
const root = 'dist/Windows-' + JSON.parse(readFileSync('package.json')).version + '/'
const editorHosts = ['Somnium.Hub.exe', 'Somnium.Editor.exe']
const player = readdirSync('build/windows-app', { recursive: true, withFileTypes: true })
  .filter((f) => f.isFile() && /\.(dll|exe|json)$/i.test(f.name))
  .filter((f) => !editorHosts.some((host) => host.toLowerCase() === f.name.toLowerCase()))
  .map((f) => (f.parentPath + '/' + f.name).replaceAll('\\', '/').split('windows-app/').at(-1))
if (!player.includes('Somnium.exe')) throw new Error('O executável de origem para Jogar.exe está ausente.')
const appHost = readFileSync(root + 'Somnium.exe')
for (const host of editorHosts) {
  if (!readFileSync(root + host).equals(appHost)) throw new Error('Executável desatualizado · ' + host)
}
const runtime = [
  'node.exe',
  'Somnium.Core.node',
  'runtime.bin',
  'dotnet.mjs',
  'simulation.mjs',
  'Licencas.txt',
]
player.push('Somnium.Graphics.dll', 'Shaders/Scene.hlsl', ...runtime.map((file) => 'Runtime/' + file))
const { templates, looks } = JSON.parse(readFileSync(root + 'Library/catalog.json'))
const library = [
  'catalog.json',
  'forest.somnium',
  'duet.somnium',
  'impact.somnium',
  'torque.somnium',
  'pendulum.somnium',
  'pipelines.somnium',
  'skybox.somnium',
  'hangar.somnium',
  'observatory.somnium',
  'Girar.txt',
  'Atelie.txt',
  'Player.template',
  'Worker.txt',
  'horizon.png',
  'wordmark.png',
  'mark-small.png',
  'engine.png',
  'scene-2d.png',
  'scene-3d.png',
  ...templates.map(({ key }) => key + '.somnium'),
]
const chapters = JSON.parse(readFileSync(root + 'Manual/indice.json')).books
const editor = [
  ...editorHosts,
  'Somnium.Fbx.dll',
  'ufbx-LICENSE.txt',
  'Runtime/compiler.bin',
  'VSCode/Somnium-CSharp.vsix',
  'Windows.md',
  'Manual/indice.json',
  ...chapters.map(({ file }) => 'Manual/' + file),
  ...library.map((file) => 'Library/' + file),
]
for (const file of [...player, ...editor]) {
  if (!file || file.includes('..') || !statSync(root + file).size)
    throw new Error('Arquivo ausente · ' + file)
}
editor.push(
  'Files.json',
  ...['forest', 'observatory', 'hangar', 'duet', 'impact', 'torque', 'pendulum', 'pipelines', 'skybox'].map(
    (key) => 'Library/' + key + '.png',
  ),
  ...templates
    .filter(({ key }) => !['flat', 'space'].includes(key))
    .flatMap(({ key }) => looks.map((item) =>
      'Library/' + key + (item.profile ? '-' + item.key : '') + '.png',
    )),
)
writeFileSync(root + 'Files.json', JSON.stringify({ player: player.sort(), editor: editor.sort() }, null, 2))
