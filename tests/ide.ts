// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { unzipSync, zipSync } from 'fflate'
import { clone, project, VERSION } from '../engine/model'
import { readWorkspace, scriptWorkspace } from '../engine/ide'

const encoder = new TextEncoder()
const bytes = (s: string) => encoder.encode(s)
const text = (b: Uint8Array) => new TextDecoder().decode(b)

export function testIde() {
  const runtime = readFileSync('engine/runtime.bin')
  const p = project('Edição externa', '3D')
  const original = 'using Somnium;\npublic class Rotação : SomniumBehaviour { public int voltas = 2; }\n'
  p.scripts = [
    { id: 'motor', name: 'Rotação.cs', code: original },
    { id: 'torre', name: 'Torre.cs', code: 'using Somnium;\npublic class Torre : SomniumBehaviour {}\n' },
  ]
  p.scenes[0].entities[0].components = [
    { id: 'instancia', script: 'motor', enabled: true, values: { voltas: 5 } },
  ]
  const before = clone(p)
  const archive = scriptWorkspace(p, runtime)
  const files = unzipSync(archive)
  const library = unzipSync(runtime, { filter: (e) => e.name === 'Somnium.dll' })['Somnium.dll']
  assert.deepEqual(files['Somnium.dll'], library)
  assert.match(text(files['LEIA-ME.txt']), /Somnium • Scripts C#/)
  assert.match(text(files['Projeto.csproj']), /<TargetFramework>net10\.0<\/TargetFramework>/)
  assert.match(text(files['Projeto.csproj']), /<HintPath>Somnium\.dll<\/HintPath>/)
  assert.match(text(files['Projeto.csproj']), /<Compile Include="Scripts\/\*\.cs"/)
  assert.equal(text(files['Scripts/Rotação.cs']), original)
  const metadata = JSON.parse(text(files['Somnium.json']))
  assert.equal(metadata.engine, VERSION)
  assert.equal(metadata.project.id, p.id)
  assert.equal(metadata.scripts[0].id, 'motor')
  assert.deepEqual(scriptWorkspace(p, runtime), archive)
  assert.deepEqual(readWorkspace(p, archive), [])
  const viewWithPrefix = new Uint8Array(archive.length + 9)
  viewWithPrefix.set(archive, 9)
  assert.deepEqual(readWorkspace(p, viewWithPrefix.subarray(9)), [])
  const withBOM = { ...p, scripts: [{ ...p.scripts[0], code: '\uFEFF' + original }] }
  assert.deepEqual(readWorkspace(withBOM, scriptWorkspace(withBOM, runtime)), [])
  const empty = project('Vazio', '2D')
  assert.deepEqual(readWorkspace(empty, scriptWorkspace(empty, runtime)), [])
  assert.throws(() => scriptWorkspace(p, zipSync({ 'outra.dll': bytes('x') })), /Somnium\.dll/)

  const mixed = clone(p)
  const unity = 'using UnityEngine; public class Mira : MonoBehaviour { public int zoom = 1; }'
  mixed.scripts.push({ id: 'scope', name: 'Mira.cs', code: unity })
  const compiler = readFileSync('engine/compiler.bin')
  const workspace = scriptWorkspace(mixed, runtime, compiler)
  const sources = unzipSync(workspace)
  assert.match(text(sources['LEIA-ME.txt']), /originais da pasta Scripts/)
  assert.equal(text(sources['Scripts/Mira.cs']), unity)
  assert.equal(text(sources['Scripts/Rotação.cs']), original)
  assert.match(text(sources['Projeto.csproj']), /<AdditionalFiles Include="Scripts\/\*\.cs"/)
  assert.match(text(sources['Projeto.csproj']), /<Analyzer Include="Somnium\.Compiler\.dll"/)
  assert.doesNotMatch(text(sources['Projeto.csproj']), /<Compile Include="Scripts/)
  assert.deepEqual(
    Object.keys(sources)
      .filter((n) => n.endsWith('.dll'))
      .sort(),
    ['Somnium.Compiler.dll', 'Somnium.dll'],
  )
  assert.deepEqual(readWorkspace(mixed, workspace), [])
  assert.throws(() => scriptWorkspace(mixed, runtime), /adaptador/)
  const edited = unity.replace('1;', '2;')
  sources['Scripts/Mira.cs'] = bytes(edited)
  sources['Gerados/Somnium.Compiler/Somnium.Compiler.WorkspaceGenerator/Mira.cs'] = bytes('ignorar')
  assert.deepEqual(readWorkspace(mixed, zipSync(sources)), [{ id: 'scope', name: 'Mira.cs', code: edited }])

  const updated = original.replace('2;', '3;')
  const external = zipSync({
    'Meu projeto/Scripts/rotação.CS': bytes('\uFEFF' + updated),
    'Meu projeto/Scripts/Outro.cs': bytes('class Outro {}'),
    'Meu projeto/Somnium.json': bytes('metadados ignorados'),
    'Meu projeto/Somnium.dll': new Uint8Array([0xff, 0xff]),
    'Meu projeto/obj/Debug/net10.0/Gerado.cs': bytes('class Gerado {}'),
    'Meu projeto/bin/Debug/Outro.cs': bytes('ignorar'),
    'Meu projeto/Scripts/obj/Gerado.cs': bytes('ignorar'),
    'Meu projeto/Extra.cs': bytes('ignorar'),
    'Meu projeto/Scripts/Imagem.png': new Uint8Array(1100000),
  })
  const changes = readWorkspace(p, external)
  assert.equal(changes.length, 2)
  assert.deepEqual(changes[0], { id: 'motor', name: 'Rotação.cs', code: updated })
  assert.equal(changes[1].name, 'Outro.cs')
  assert.equal(changes[1].code, 'class Outro {}')
  assert.ok(changes[1].id && !p.scripts.some((s) => s.id === changes[1].id))
  assert.deepEqual(
    readWorkspace(p, zipSync({ 'Scripts\\Rotação.cs': bytes('\uFEFF' + original) }, { level: 0 })),
    [],
  )

  // Há blocos que atravessam os lotes de descompressão e caracteres UTF-8 multibyte.
  const lots = Array.from({ length: 4800 }, (_, i) => '// ' + i + ' · çã').join('\n')
  assert.equal(readWorkspace(p, zipSync({ 'Scripts/Notas.cs': bytes(lots) }))[0].code, lots)
  const read = (name: string, data: Uint8Array = bytes('class A {}')) =>
    readWorkspace(p, zipSync({ [name]: data }))
  for (const path of [
    '../Scripts/A.cs',
    'Scripts/../A.cs',
    'C:\\Scripts\\A.cs',
    '/Scripts/A.cs',
    'Scripts/NUL.cs',
    'Scripts/2.cs',
    'Scripts/a-b.cs',
  ])
    assert.throws(() => read(path))
  assert.throws(() => read('Scripts/A.cs', new Uint8Array([0xc3, 0x28])), /UTF-8/)
  assert.throws(() => read('Scripts/A.cs', bytes('a\0b')), /binários/)
  assert.throws(() => read('Scripts/A.cs', bytes('x'.repeat(250001))), /250 mil/)
  assert.throws(() => read('Scripts/A.cs', new Uint8Array(1000004)), /grande/)
  assert.throws(() => read('obj/A.cs'), /Scripts/)
  assert.throws(
    () => readWorkspace(p, zipSync({ 'Scripts/A.cs': bytes('1'), 'Scripts/a.cs': bytes('2') })),
    /repetido/,
  )
  assert.throws(
    () => readWorkspace(p, zipSync({ 'A/Scripts/A.cs': bytes('1'), 'B/Scripts/B.cs': bytes('2') })),
    /única pasta/,
  )
  const full = {
    ...p,
    scripts: Array.from({ length: 512 }, (_, i) => ({ id: 's' + i, name: 'S' + i + '.cs', code: '' })),
  }
  assert.throws(() => readWorkspace(full, zipSync({ 'Scripts/Novo.cs': bytes('') })), /512/)

  // ZIPs danificados devem falhar sem devolver uma atualização parcial.
  const unsupported = (patch: (view: DataView, central: number) => void) => {
    const zip = zipSync({ 'Scripts/Primeiro.cs': bytes('class Primeiro {}') })
    const view = new DataView(zip.buffer, zip.byteOffset, zip.byteLength)
    patch(view, view.getUint32(zip.length - 6, true))
    return () => readWorkspace(p, zip)
  }
  assert.throws(
    unsupported((v, c) => v.setUint32(c + 38, 0xa0000000, true)),
    /simbólico/,
  )
  assert.throws(
    unsupported((v, c) => {
      v.setUint16(c + 8, 1, true)
      v.setUint16(6, 1, true)
    }),
    /senha/,
  )
  assert.throws(
    unsupported((v, c) => {
      v.setUint16(c + 10, 99, true)
      v.setUint16(8, 99, true)
    }),
    /Compressão/,
  )
  assert.throws(
    unsupported((v) => v.setUint8(30, 0)),
    /inválido/,
  )
  assert.throws(
    unsupported((v) => {
      v.setUint16(v.byteLength - 12, 4097, true)
      v.setUint16(v.byteLength - 14, 4097, true)
    }),
    /4\.096/,
  )
  const stored = zipSync({ 'Scripts/A.cs': bytes('class A {}') }, { level: 0 })
  stored[30 + 'Scripts/A.cs'.length] ^= 1
  assert.throws(() => readWorkspace(p, stored), /corrompido/)
  const mismatch = zipSync({ 'Scripts/A.cs': bytes('class A {}') })
  const view = new DataView(mismatch.buffer, mismatch.byteOffset, mismatch.byteLength)
  const central = view.getUint32(mismatch.length - 6, true)
  view.setUint32(22, 2, true)
  view.setUint32(central + 24, 2, true)
  assert.throws(() => readWorkspace(p, mismatch), /inválido/)
  assert.throws(() => readWorkspace(p, archive.subarray(0, -1)), /inválido/)
  assert.throws(() => readWorkspace(p, new Uint8Array(4)), /inválido/)
  assert.deepEqual(p, before)
}
