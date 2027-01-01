import { spawnSync } from 'node:child_process'
import { readFileSync, writeFileSync, mkdtempSync, statSync, existsSync, mkdirSync } from 'node:fs'
import { join } from 'node:path'
import assert from 'node:assert/strict'
import { zipSync, strToU8, strFromU8, unzipSync } from 'fflate'

const root = mkdtempSync('build/cli-')
const cli = (...args) => {
  const result = spawnSync(process.execPath, ['build/apps/scripts/cli.mjs', ...args], {
    encoding: 'utf8',
    windowsHide: true,
  })
  assert.equal(result.status, 0, result.stdout + ' ' + result.stderr)
  return result.stdout
}
const file = join(root, 'Projeto original.somnium'),
  zip = join(root, 'Fontes.zip')
const edited = join(root, 'Alterado.somnium')
assert.match(cli('modelos'), /boreal/)
for (const [key, source] of [
  ['pipelines', 'Perfis.cs'],
  ['impact', 'Impacto.cs'],
  ['torque', 'Rotores.cs'],
]) {
  const input = join('build/studies', key + '.somnium')
  const output = join(root, key + '.zip')
  cli('scripts', input, output)
  const workspace = unzipSync(readFileSync(output))
  assert.ok(workspace['Somnium.Compiler.dll']?.length > 0)
  assert.ok(strFromU8(workspace['Scripts/' + source]).includes('using UnityEngine;'))
  assert.ok(strFromU8(workspace['Projeto.csproj']).includes('Gerados'))
}
const prisma = join(root, 'Prisma.somnium')
cli('criar', 'prism', prisma)
cli('verificar', prisma)
const withTools = JSON.parse(readFileSync(prisma))
assert.ok(withTools.editorTools?.length)
withTools.editorTools[0].code = 'public class Ferramenta { valor abc; }'
const invalidTools = join(root, 'Ferramenta inválida.somnium')
writeFileSync(invalidTools, JSON.stringify(withTools))
assert.throws(() => cli('verificar', invalidTools), /CS0246/)
cli('criar', 'boreal', file, 'Missão nº 1')
const initial = readFileSync(file, 'utf8'),
  p = JSON.parse(initial)
assert.equal(p.name, 'Missão nº 1')
const folder = join(root, 'Repositório')
mkdirSync(join(folder, 'Assets', 'Scenes'), { recursive: true })
const { scenes, scripts, materials, prefabs, assets, editorTools, ...project } = p
const links = (items, category, suffix, source = false) =>
  items.map((item) => {
    const path = 'Assets/' + category + '/' + item.id + '.' + suffix
    mkdirSync(join(folder, 'Assets', category), { recursive: true })
    writeFileSync(join(folder, path), source ? item.code : JSON.stringify(item))
    return { path, id: item.id, name: item.name }
  })
const files = {
  scenes: links(scenes, 'Scenes', 'scene.json'),
  scripts: links(scripts, 'Scripts', 'cs', true),
  materials: links(materials, 'Materials', 'mat.json'),
  prefabs: links(prefabs, 'Prefabs', 'prefab.json'),
  assets: [],
}
if (editorTools) files.editorTools = links(editorTools, 'Editor', 'cs', true)
mkdirSync(join(folder, 'Assets', 'Textures'), { recursive: true })
files.assets = assets.map(({ id, kind, name, data }) => {
  const path = 'Assets/Textures/' + id + '.png'
  assert.ok(data.startsWith('data:image/png;base64,'))
  writeFileSync(join(folder, path), Buffer.from(data.split(',')[1], 'base64'))
  return { path, id, kind, name, mime: 'image/png' }
})
const index = join(folder, 'Projeto.somnium.json'),
  portable = join(root, 'Reunido.somnium')
const saveIndex = () => writeFileSync(index, JSON.stringify({ project, files, somniumFolder: 1 }))
saveIndex()
cli('empacotar', folder, portable)
assert.deepEqual(JSON.parse(readFileSync(portable)), p)
cli('verificar', index)
assert.throws(() => cli('empacotar', folder, portable))
files.scripts[0].path = 'Assets/Scripts/../../externo.cs'
saveIndex()
assert.throws(() => cli('verificar', folder), /Caminho inválido/)
assert.throws(() => cli('criar', 'flat', file))
assert.equal(readFileSync(file, 'utf8'), initial)
cli('verificar', file)
cli('scripts', file, zip)
const unpack = unzipSync(readFileSync(zip))
const src = 'Scripts/BorealAntenna.cs'
const after = strFromU8(unpack[src]).replace('16f;', '32f;')
assert.notEqual(strFromU8(unpack[src]), after)
unpack[src] = strToU8(after)
const modified = join(root, 'Modificado.zip')
writeFileSync(modified, zipSync(unpack))
cli('atualizar', file, modified, edited)
const next = JSON.parse(readFileSync(edited, 'utf8'))
const key = next.scripts.find((f) => f.name === 'BorealAntenna.cs').id
assert.equal(next.scripts.find((f) => f.id === key).code, after)
assert.equal(p.scripts.find((f) => f.name === 'BorealAntenna.cs').id, key)
assert.deepEqual(next.scenes, p.scenes)
assert.equal(readFileSync(file, 'utf8'), initial)
const html = join(root, 'Build.html')
cli('web', edited, html)
assert.ok(readFileSync(html, 'utf8').includes('id="somnium-runtime"'))
if (process.argv.includes('--desktop')) {
  const harbor = join(root, 'Luzes do Cais')
  cli('windows', join('build/studies', 'cais.somnium'), harbor)
  const exported = JSON.parse(readFileSync(join(harbor, 'Jogo.json')))
  assert.ok(exported.scripts.assembly)
  const objects = exported.project.scenes[0].entities
  assert.deepEqual(objects.filter((o) => o.light?.type === 'global2d').map((o) => o.light.spriteLayers), [[1], [2]])
  assert.deepEqual(objects.filter((o) => o.light?.type === 'spot2d').map((o) => o.light.outerAngle2D), [68])
  assert.deepEqual(objects.filter((o) => o.mesh?.spriteLit).map((o) => o.mesh.spriteLayer), [1, 2])
  assert.equal(exported.project.assets.length, 3)
  const dest = join(root, 'Para Windows')
  cli('windows', edited, dest)
  for (const f of [
    'Jogar.exe',
    'Jogo.json',
    'Somnium.Graphics.dll',
    'Shaders/Scene.hlsl',
    'Runtime/Licencas.txt',
    'Runtime/Somnium.Core.node',
  ])
    assert.ok(statSync(join(dest, f)).size)
  for (const f of ['Runtime/compiler.bin', 'Library', 'index.html', 'WebView2Loader.dll'])
    assert.ok(!existsSync(join(dest, f)))
  const game = JSON.parse(readFileSync(join(dest, 'Jogo.json')))
  assert.ok(game.scripts.assembly && game.project.scripts.every((script) => !script.code))
  const sample = join(root, 'Projeto em pasta nova')
  cli('windows', prisma, sample)
  const published = JSON.parse(readFileSync(join(sample, 'Jogo.json')))
  assert.equal(published.project.editorTools, undefined)
  assert.equal(published.project.scenes[0].editorView, undefined)
  assert.equal(published.project.materials.length, 0)
  assert.ok(!existsSync(join(sample, 'Manual')))
  assert.throws(() => cli('windows', edited, sample))
  assert.equal(readFileSync(join(sample, 'Jogo.json'), 'utf8'), JSON.stringify(published))
}
console.log('CLI · listagem, criação, conflito, validação, ida e volta C#, empacotamento OK')
