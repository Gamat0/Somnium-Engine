// SPDX-License-Identifier: MIT
// Cada prova usa o código atual e uma pasta de trabalho isolada. Este comando
// só arquiva evidências de testes. Nenhum projeto do usuário é aberto.
import { spawnSync } from 'node:child_process'
import {
  mkdirSync,
  mkdtempSync,
  readFileSync,
  readdirSync,
  statSync,
  existsSync,
  writeFileSync,
  copyFileSync,
} from 'node:fs'
import { join, resolve, basename } from 'node:path'
import { createHash } from 'node:crypto'
import { isUtf8 } from 'node:buffer'
import { pathToFileURL } from 'node:url'
import assert from 'node:assert/strict'
const args = process.argv.slice(2)
const option = (name) => args.find((a) => a.startsWith('--' + name + '='))?.split('=')[1]
const tasks = [
  ['d3d12', 'Pipeline HLSL e Direct3D 12', 'scripts/d3d12.ps1', '-Test'],
  ['kernel', 'Núcleo nativo x64', 'scripts/test.mjs', '--x64'],
  ['parity', 'Paridade de física, juntas e animação', 'tests/windows-kernel.mjs'],
  ['logic', 'Lógica visual', 'tests/logic.mjs', '--x64'],
  ['states', 'Controlador de animação', 'tests/state-machine.mjs', '--x64'],
  ['actions', 'Ações de entrada por nome', 'tests/input-actions.mjs', '--x64', '--browser'],
  ['lod', 'Níveis de detalhe e camadas no Player Web', 'tests/lod.mjs'],
  ['manual', 'Exemplos do manual de C# na distribuição', 'managed/api-tests/manual.mjs'],
  ['api', 'API de programação em C#', 'managed/api-tests/advanced.mjs'],
  ['random', 'Sementes, amostras e conversão de cores', 'tests/api-random.mjs'],
  ['prefs', 'PlayerPrefs no Windows e no Worker Web', 'tests/player-prefs.mjs', '--windows'],
  ['unitypackage', 'Importação de pacotes da Unity', 'tests/unity-package.mjs', '--web'],
  ['unityinput', 'Importação de eixos do Input Manager', 'tests/unity-input-manager.mjs'],
  ['runtime', 'Execução e serialização das cenas', 'tests/windows-runtime.mjs'],
  ['multiplayer', 'Multiplayer local e em rede, anfitrião e convidados', 'tests/windows-multiplayer.mjs'],
  ['compatibility', 'Leitura dos formatos anteriores', 'tests/windows-compatibility.mjs'],
  ['workshop', 'Extensões C# do editor', 'tests/windows-tools.mjs'],
  ['authoring', 'Animação, prefabs, lógica, física e efeitos', 'tests/windows-authoring.mjs'],
  ['scripts', 'Editor e projeto C# externo', 'tests/windows-scripts.mjs'],
  ['templates', 'Galeria de componentes C#', 'tests/windows-templates.mjs'],
  ['atlas', 'Atlas de sprites', 'tests/windows-atlas.mjs'],
  ['monitor', 'Monitor de scripts C#', 'tests/windows-monitor.mjs', '--examples'],
  ['settings', 'Configurações e localização', 'tests/windows-settings.mjs'],
  ['audio', 'Mixer de áudio', 'tests/windows-mixer.mjs'],
  ['packages', 'Pacotes e seus vínculos', 'tests/windows-packages.mjs'],
  ['playtests', 'Gravação e repetição de partidas', 'tests/windows-playtests.mjs'],
  ['viewport', 'Manipulação, terreno e interface', 'tests/windows-viewport.mjs'],
  ['viewport-warp', 'Manipulação, terreno e interface por software', 'tests/windows-viewport.mjs', '--warp'],
  ['assets', 'Biblioteca e inspeção de recursos', 'tests/windows-assets.mjs', '--both'],
  ['glb', 'Malhas e animação GLB', 'tests/windows-glb.mjs'],
  ['glb-warp', 'Animação GLB por software', 'tests/windows-glb.mjs', '--warp'],
  ['gltf', 'Importação de glTF local', 'tests/windows-gltf.mjs', '--both'],
  ['fbx', 'FBX, animação de malhas, pele e transições entre clipes', 'tests/windows-fbx.mjs'],
  ['modeling', 'Modelagem 3D e malhas exportadas', 'tests/windows-modeling.mjs', '--both'],
  ['splines', 'Curvas, geometria e trajetórias', 'tests/windows-splines.mjs', '--both'],
  ['scatter', 'Pincel de objetos e distribuição na cena', 'tests/windows-scatter.mjs', '--both'],
]
const groups = {
  atlas: 'atlas-',
  authoring: 'authoring-',
  viewport: 'viewport-',
  assets: 'assets-check-',
  glb: 'glb-check-',
  gltf: 'gltf-check-',
  fbx: 'fbx-check-',
  modeling: 'modeling-check-',
  splines: 'splines-check-',
  scatter: 'scatter-check-',
}
const only = option('only')?.split(',')
if (only)
  for (const key of only)
    assert.ok(
      tasks.some((t) => t[0] === key),
      'Prova desconhecida. ' + key,
    )
assert.equal(process.platform, 'win32', 'As provas do editor nativo requerem Windows x64.')
assert.ok(existsSync('build/d3d12/Runtime/Somnium.Core.node'), 'Execute npm run native antes.')
const dest = option('output') ? resolve(option('output')) : mkdtempSync('build/provas-')
if (existsSync(dest) && readdirSync(dest).length > 0) throw Error('Escolha uma pasta de resultados nova.')
mkdirSync(dest, { recursive: true })
console.log('Resultados em ' + dest)
const digest = (data) => createHash('sha256').update(data).digest('hex')
const report = {
  version: JSON.parse(readFileSync('package.json')).version,
  started: new Date().toISOString(),
  complete: false,
  tests: [],
}
const record = () => writeFileSync(join(dest, 'tools.json'), JSON.stringify(report, null, 2))
// Alguns executáveis .NET usam a página de códigos local nas saídas redirecionadas.
// Separam-se as linhas para não reinterpretar as mensagens UTF-8 do Node e do SDK.
const oem850 =
  'ÇüéâäàåçêëèïîìÄÅÉæÆôöòûùÿÖÜø£Ø×ƒáíóúñÑªº¿®¬½¼¡«»░▒▓│┤ÁÂÀ©╣║╗╝¢¥┐└┴┬├─┼ãÃ╚╔╩╦╠═╬¤ðÐÊËÈıÍÎÏ┘┌█▄¦Ì▀ÓßÔÒõÕµþÞÚÛÙýÝ¯´\u00ad±‗¾¶§÷¸°¨·¹³²■\u00a0'
const decode = (bytes) => {
  if (!Buffer.isBuffer(bytes)) return String(bytes ?? '')
  const parts = []
  for (let begin = 0; begin < bytes.length;) {
    const next = bytes.indexOf(10, begin)
    const row = bytes.subarray(begin, next < 0 ? bytes.length : next + 1)
    parts.push(
      isUtf8(row)
        ? row.toString('utf8')
        : row.toString('latin1').replace(/[\x80-\xff]/g, (c) => oem850[c.charCodeAt(0) - 128]),
    )
    begin += row.length
  }
  return parts.join('')
}
const clean = (s) => {
  for (const [dir, label] of [
    [process.cwd(), '<Somnium>'],
    [process.env.USERPROFILE, '<perfil>'],
  ])
    if (dir)
      s = s
        .replaceAll(pathToFileURL(dir).href, label)
        .replaceAll(dir, label)
        .replaceAll(dir.replaceAll('\\', '/'), label)
  return s.replaceAll('\r\n', '\n').replaceAll('\x07', '•')
}
for (const [key, name, file, ...rest] of tasks) {
  if (only && !only.includes(key)) continue
  const start = Date.now()
  const before = new Set(readdirSync('build'))
  const powershell = file.endsWith('.ps1')
  const command = powershell
    ? ['powershell.exe', '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', file, ...rest]
    : [process.execPath, file, ...rest]
  console.log('\n• ' + name)
  const result = spawnSync(command[0], command.slice(1), {
    maxBuffer: 16 * 1024 * 1024,
    timeout: 600000,
    windowsHide: true,
    env: {
      ...process.env,
      SOMNIUM_PANEL_PREVIEW: '1',
      DOTNET_CLI_FORCE_UTF8_ENCODING: '1',
      DOTNET_GENERATE_ASPNET_CERTIFICATE: 'false',
    },
  })
  const log = clean(
    [result.stdout, result.stderr, result.error?.message].filter(Boolean).map(decode).join('\n'),
  )
  const status = result.status === 0 ? 'ok' : 'error'
  const test = {
    key,
    name,
    status,
    seconds: (Date.now() - start) / 1000,
    command: [basename(command[0]), ...command.slice(1)],
    log: key + '.txt',
    images: [],
  }
  writeFileSync(join(dest, test.log), log, 'utf8')
  report.tests.push(test)
  const preserve = (path, label) => {
    if (!/^[\p{L}\d _.-]+\.png$/u.test(label)) return
    const bytes = readFileSync(path)
    if (bytes.length < 50 || bytes.readUInt32BE(0) !== 0x89504e47) return
    const file = key + '-' + label
    copyFileSync(path, join(dest, file))
    test.images.push({
      file,
      sha256: digest(bytes),
      width: bytes.readUInt32BE(16),
      height: bytes.readUInt32BE(20),
    })
  }
  const prefix = groups[key.replace('-warp', '')]
  for (const entry of readdirSync('build', { withFileTypes: true })) {
    const path = join('build', entry.name)
    if (entry.isFile() && /^panel-.*\.png$/.test(entry.name) && statSync(path).mtimeMs >= start - 1)
      preserve(path, entry.name)
    if (!prefix || !entry.isDirectory() || !entry.name.startsWith(prefix) || before.has(entry.name)) continue
    for (const sub of ['', 'gpu', 'warp']) {
      const dir = join(path, sub)
      if (!existsSync(dir) || !statSync(dir).isDirectory()) continue
      for (const f of readdirSync(dir, { withFileTypes: true }))
        if (f.isFile() && f.name.endsWith('.png'))
          preserve(join(dir, f.name), (sub ? sub + '-' : '') + f.name)
    }
  }
  console.log(status + '   ' + test.seconds.toFixed(1) + ' s    ' + test.images.length + ' capturas')
  record()
  if (status !== 'ok') {
    console.error(log.slice(-1800))
    if (!args.includes('--all-errors')) break
  }
}
report.complete = report.tests.length === tasks.length && report.tests.every((t) => t.status === 'ok')
report.finished = new Date().toISOString()
record()
const failed = report.tests.filter((t) => t.status !== 'ok')
console.log(report.tests.length - failed.length + ' de ' + report.tests.length + ' grupos aprovados.')
if (failed.length) {
  console.error(failed.map((t) => t.key).join(', '))
  process.exitCode = 1
}
