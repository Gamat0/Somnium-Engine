// SPDX-License-Identifier: MIT
// Inclui a simulação e a VM existente. O desenho e as janelas ficam no aplicativo nativo.
import { build } from 'esbuild'
import fs from 'node:fs'
import path from 'node:path'
import { createHash } from 'node:crypto'
import { execFileSync } from 'node:child_process'

if (
  process.platform !== 'win32' ||
  process.arch !== 'x64' ||
  Number(process.versions.node.split('.')[0]) < 26
)
  throw Error('A distribuição Windows precisa do Node.js 26 ou superior para Windows x64.')

const out = 'build/d3d12/Runtime'
fs.mkdirSync(out, { recursive: true })
const built = await build({
  entryPoints: ['windows/simulation.ts'],
  inject: ['windows/native-core.ts'],
  bundle: true,
  platform: 'node',
  target: 'node26',
  format: 'esm',
  outfile: out + '/simulation.mjs',
  metafile: true,
  loader: { '.wasm': 'binary', '.lua': 'text' },
})
if (
  Object.keys(built.metafile.inputs).some((key) =>
    /node_modules\/three\/|engine\/stage\.ts|\.hlsl$/.test(key),
  )
)
  throw Error('A simulação local deve permanecer independente do renderizador.')
for (const file of ['runtime', 'compiler', 'dotnet'])
  fs.copyFileSync('engine/' + file + '.bin', out + '/' + (file === 'dotnet' ? 'dotnet.mjs' : file + '.bin'))

const nodeLicense = '.deps/Node-LICENSE-' + process.version + '.txt'
fs.mkdirSync('.deps', { recursive: true })
if (!fs.existsSync(nodeLicense)) {
  const installed = path.join(path.dirname(process.execPath), 'LICENSE')
  if (fs.existsSync(installed)) fs.copyFileSync(installed, nodeLicense)
  else {
    execFileSync(
      'curl.exe',
      [
        '--fail',
        '--silent',
        '--show-error',
        '--location',
        '--max-time',
        '60',
        'https://raw.githubusercontent.com/nodejs/node/' + process.version + '/LICENSE',
        '-o',
        nodeLicense + '.part',
      ],
      { windowsHide: true },
    )
    fs.renameSync(nodeLicense + '.part', nodeLicense)
  }
}
const nodeNotice = fs.readFileSync(nodeLicense, 'utf8').replaceAll('\r\n', '\n')
if (
  !nodeNotice.includes('Copyright Node.js contributors') ||
  (process.version === 'v26.15.1' &&
    createHash('sha256').update(nodeNotice).digest('hex') !==
      '1566d3e45ef9276ddbf693d9eb7e4fa60d25261c13f9feebb800158294d88cc8')
)
  throw Error('Confira a licença da distribuição Node.js em ' + nodeLicense)

const licenses = [
  'LICENSE',
  ...fs
    .readdirSync('licenses')
    .filter((x) => !x.startsWith('WebView2'))
    .map((x) => 'licenses/' + x),
]
for (const dep of ['zod', 'fflate']) {
  const folder = 'node_modules/' + dep + '/'
  licenses.push(folder + fs.readdirSync(folder).find((p) => /^license(\.txt|\.md)?$/i.test(p)))
}
fs.writeFileSync(
  out + '/Licencas.txt',
  licenses.map((name) => name + '\n' + fs.readFileSync(name, 'utf8')).join('\n\n') +
    '\n\nNode.js ' +
    process.version +
    '\n' +
    nodeNotice,
)
const host = out + '/node.exe'
try {
  fs.copyFileSync(process.execPath, host)
} catch (error) {
  // O teste de rede pode estar usando a mesma versão do host no Windows.
  if (error.code !== 'EBUSY' || !fs.readFileSync(host).equals(fs.readFileSync(process.execPath))) throw error
}
console.log('Simulação Windows · ' + process.version + ' · ' + out)
