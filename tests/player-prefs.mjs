// SPDX-License-Identifier: MIT
// Todas as gravações ficam no armazenamento simulado e no diretório descartável do teste.
import assert from 'node:assert/strict'
import { execFileSync } from 'node:child_process'
import { once } from 'node:events'
import fs from 'node:fs'
import path from 'node:path'
import { pathToFileURL } from 'node:url'
import { Worker } from 'node:worker_threads'
import { build } from 'esbuild'

const folder = fs.mkdtempSync(path.resolve('build/prefs-check-'))
const file = (name) => path.join(folder, name)
const options = { bundle: true, loader: { '.wasm': 'binary', '.lua': 'text', '.hlsl': 'text' } }

function browserProfile() {
  const data = new Map([
    ['somnium.settings.release.id', 'outras opções'],
    ['somnium.player.release.id.fase', '73'],
  ])
  return {
    data,
    getItem: (key) => data.get(key) ?? null,
    setItem: (key, value) => data.set(key, value),
  }
}

function unit({ PlayerPreferences, World, project, openPlayerPrefs }) {
  const messages = []
  const log = (text) => messages.push(text)
  const profile = browserProfile()
  const open = (id = 'id', preview = false) => openPlayerPrefs(id, preview, log, () => profile)
  const first = open()
  const other = open()
  const world = new World(project('Perfil', '3D'))
  try {
    const call = (op, key, value = 0) =>
      world.managedCall('prefs:' + op, key, typeof value === 'string' ? value : '', Number(value) || 0, 0, 0)
    assert.equal(call('setInt', 'x', -2147483648), '1')
    assert.equal(call('setInt', 'x', 2147483648), '0')
    assert.equal(call('getInt', 'x'), '-2147483648')
    assert.equal(call('getFloat', 'x'), '')
    assert.equal(call('setString', '__proto__', '🎮'), '1')
    assert.equal(call('getString', '__proto__'), '1🎮')
    assert.equal(call('setString', 'empty', ''), '1')
    assert.equal(call('getString', 'empty'), '1')
    assert.equal(call('setInt', 'constructor', 0), '1')
    assert.equal(call('getInt', 'constructor'), '0')
    const snapshot = world.playerPrefs.take()
    assert.equal(JSON.parse(snapshot).entries.length, 4)
    assert.equal(world.playerPrefs.take(), undefined)
    first.savePlayerPrefs(snapshot)
    assert.equal(open().playerPrefs, snapshot)
    assert.equal(open('other').playerPrefs, undefined)
    assert.equal(open('id', true).playerPrefs, undefined)
    assert.equal(openPlayerPrefs('id', false, log, () => browserProfile()).playerPrefs, undefined)
    other.savePlayerPrefs('antigo')
    assert.equal(open().playerPrefs, snapshot)
    assert(messages.some((text) => text.includes('outra janela')))
    world.restart()
    assert.equal(call('has', 'x'), '1')
    call('clear', '')
    first.savePlayerPrefs(world.playerPrefs.take())
    assert.deepEqual(JSON.parse(open().playerPrefs).entries, [])
    assert.equal(profile.getItem('somnium.settings.release.id'), 'outras opções')
    assert.equal(profile.getItem('somnium.player.release.id.fase'), '73')
  } finally {
    world.dispose()
  }

  const set = (prefs, k, v) => prefs.call('setString', k, v, 0)
  const map = new PlayerPreferences()
  for (const key of ['', 'a\0b', 'z'.repeat(129)]) assert.equal(set(map, key, 'a'), '0')
  assert.equal(set(map, 'ok', 'a'.repeat(4097)), '0')
  for (let i = 0; i < 256; ++i) assert.equal(set(map, String(i), 'A'), '1')
  assert.equal(set(map, '257', 'a'), '0')
  assert.equal(set(map, '0', 'B'), '1')
  map.call('delete', '0')
  assert.equal(set(map, '257', 'a'), '1')
  const full = new PlayerPreferences()
  for (let i = 0; i < 21; i++) assert.equal(set(full, String(i), '界'.repeat(4096)), '1')
  assert.equal(set(full, 'extra', '界'.repeat(4096)), '0')
  assert(Buffer.byteLength(full.take()) <= 262144)
  full.call('delete', '1')
  assert.equal(set(full, 'extra', '界'.repeat(4096)), '1')
  const duplicate = [['x', 'int', 1], ['x', 'int', 2]]
  for (const raw of [
    '', '{', '{"version":2,"entries":[]}', JSON.stringify({ version: 1, entries: duplicate }),
    '{"version":1,"entries":[["x","int",1.2]]}', '{"version":1,"entries":[["x","other",true]]}',
  ]) {
    const errors = []
    const prefs = new PlayerPreferences(raw, (text) => errors.push(text))
    assert.equal(errors.length, 1)
    assert.equal(prefs.call('has', 'x'), '0')
    set(prefs, 'y', 'ok')
    assert.equal(prefs.call('getString', 'y'), '1ok')
    assert.equal(prefs.take(), undefined)
  }
  const blocked = () => { throw Error('Indisponível') }
  assert.equal(openPlayerPrefs('id', false, log, blocked).savePlayerPrefs, undefined)
  const quota = openPlayerPrefs('id', false, log, () => ({ ...profile, setItem: blocked }))
  quota.savePlayerPrefs('a')
  assert(messages.some((text) => text.includes('gravar PlayerPrefs')))
  console.log('PlayerPrefs • tipos, limites, Unicode, chaves especiais, isolamento e dados inválidos.')
}

function example(api) {
  const project = api.project('Preferências', '3D')
  const code = fs.readFileSync('tests/PlayerPrefsProbe.cs', 'utf8')
  const manual = fs.readFileSync('docs/PlayerPrefs-Windows.md', 'utf8')
  const sample = manual.split('```csharp')[1].split('```')[0].trim()
  project.scripts = [
    { id: 'prefs', name: 'PlayerPrefsProbe.cs', code },
    { id: 'example', name: 'Preferencias.cs', code: sample },
  ]
  project.scenes[0].entities[0].components = [
    { id: 'component', script: 'prefs', enabled: true, values: { mode: 'read' } },
  ]
  return api.validate(project)
}

async function web(api, project) {
  const source = await build({
    ...options, entryPoints: ['engine/worker.ts'], platform: 'browser', minify: true,
    target: 'es2022', format: 'iife', write: false,
  })
  const channel = `import { parentPort } from 'node:worker_threads'
globalThis.self = globalThis
globalThis.postMessage = (value, transfer) => parentPort.postMessage(value, transfer)
globalThis.addEventListener = (name, handler) => {
  if (name === 'message') parentPort.on('message', (data) => handler({data}))
}
`
  fs.writeFileSync(file('worker.mjs'), channel + fs.readFileSync('engine/dotnet.bin', 'utf8') + '\n' + source.outputFiles[0].text)
  const worker = new Worker(file('worker.mjs'))
  let id = 0
  async function request(op, payload) {
    const received = once(worker, 'message', { signal: AbortSignal.timeout(60000) })
    worker.postMessage({ op, id: ++id, payload })
    const [reply] = await received
    if (reply.error) throw Error(reply.error)
    assert.equal(reply.id, id)
    return reply.result
  }
  try {
    await request('init', {
      runtime: fs.readFileSync('engine/runtime.bin', 'base64'),
      compiler: fs.readFileSync('engine/compiler.bin', 'base64'),
    })
    const result = await request('compile', JSON.stringify(project.scripts))
    assert.equal(result.ok, true, JSON.stringify(result.diagnostics))
    const scripts = api.classesOf(result, project)
    const storage = browserProfile()
    const saves = new Map()
    const inputs = {
      steps: 1, held: [], taps: [], clicks: [], pointer: [0, 0], pad: [0, 0],
      look: [0, 0], rightStick: [0, 0], language: 'pt-BR',
    }
    for (const mode of ['empty', 'write', 'read', 'clear', 'cleared']) {
      const profile = api.openPlayerPrefs(project.id, true, (msg) => assert.fail(msg), () => storage)
      project.scenes[0].entities[0].components[0].values.mode = mode
      const first = await request('start', {
        project: { ...project, scripts: [], assets: [] }, scripts, language: 'pt-BR',
        scene: project.start, saves: [...saves], playerPrefs: profile.playerPrefs,
      })
      const next = await request('tick', inputs)
      for (const state of [first, next]) {
        if (state.playerPrefs !== undefined) profile.savePlayerPrefs(state.playerPrefs)
        for (const event of state.events) {
          if (event.error) assert.fail(event.text)
          if (event.kind === 'save') saves.set(event.key, event.value)
        }
      }
      assert.equal(next.message, mode, 'Perfil Web durante ' + mode)
      await request('stop')
    }
    assert.equal(saves.get('fase'), 73)
    console.log('PlayerPrefs • VM C#, worker Web, C++ WebAssembly e persistência entre sessões.')
  } finally {
    await worker.terminate()
  }
}

async function windows(project, compileOnly) {
  const dotnet = path.resolve('.deps/dotnet')
  const run = (...args) => execFileSync(path.join(dotnet, 'dotnet.exe'), args, {
    cwd: folder, windowsHide: true, stdio: 'inherit', timeout: 180000,
    env: {
      ...process.env, DOTNET_ROOT: dotnet, DOTNET_CLI_HOME: path.resolve('.deps/dotnet_home'),
      NUGET_PACKAGES: path.resolve('.deps/nuget'), DOTNET_CLI_TELEMETRY_OPTOUT: '1',
      DOTNET_GENERATE_ASPNET_CERTIFICATE: 'false',
    },
  })
  fs.writeFileSync(file('Check.csproj'), `<Project Sdk="Microsoft.NET.Sdk">
    <PropertyGroup>
      <OutputType>Exe</OutputType><TargetFramework>net10.0-windows</TargetFramework>
      <UseWindowsForms>true</UseWindowsForms><AllowUnsafeBlocks>true</AllowUnsafeBlocks>
      <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
      <UseSharedCompilation>false</UseSharedCompilation><NuGetAudit>false</NuGetAudit>
    </PropertyGroup>
    <ItemGroup>
      <Compile Include="../../managed/windows/Runtime/*.cs" />
      <Compile Include="../../tests/PlayerPrefsChecks.cs" />
    </ItemGroup>
  </Project>`)
  run('build', 'Check.csproj', '--nologo', '-v:q')
  if (compileOnly) {
    // Também exercita a API recém-alterada antes de publicar novos binários da VM.
    fs.mkdirSync(file('Contracts'))
    fs.writeFileSync(file('Contracts/Preferencias.cs'), project.scripts[1].code)
    fs.writeFileSync(file('Contracts/Contracts.csproj'), `<Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup>
        <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
        <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
        <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
        <UseSharedCompilation>false</UseSharedCompilation><NuGetAudit>false</NuGetAudit>
      </PropertyGroup>
      <ItemGroup>
        <Compile Include="../../../managed/api/*.cs" />
        <Compile Include="../../../tests/PlayerPrefsProbe.cs" />
      </ItemGroup>
    </Project>`)
    fs.writeFileSync(file('Contracts/Program.cs'), String.raw`using Somnium;
void Reject(Action run) {
    try { run(); }
    catch (ArgumentException) { return; }
    throw new InvalidDataException("Valor inválido aceito.");
}
Reject(() => PlayerPrefs.GetString(""));
Reject(() => PlayerPrefs.DeleteKey(new string('a', 129)));
Reject(() => PlayerPrefs.HasKey(null!));
Reject(() => PlayerPrefs.SetString("x", new string('b', 4097)));
Reject(() => PlayerPrefs.SetFloat("x", float.PositiveInfinity));
Runtime.Call = (op, id, text, x, y, z) => op == "prefs:getString" ? "1" : "";
if (PlayerPrefs.GetInt("a", 3) != 3 || PlayerPrefs.GetFloat("a", 0.5f) != 0.5f ||
    PlayerPrefs.GetString("a", "não vazio") != "") throw new Exception("Padrões inválidos.");
try { PlayerPrefs.SetInt("a", 1); }
catch (InvalidOperationException) { return; }
throw new Exception("Falha de gravação ignorada.");`)
    run('build', 'Contracts/Contracts.csproj', '--nologo', '-v:q')
    run(file('Contracts/bin/Debug/net10.0/Contracts.dll'))
    return
  }
  fs.writeFileSync(file('project.json'), JSON.stringify(project))
  const runtime = file('Runtime')
  fs.mkdirSync(runtime)
  for (const item of ['node.exe', 'Somnium.Core.node'])
    fs.copyFileSync(path.join('build/d3d12/Runtime', item), path.join(runtime, item))
  for (const item of ['runtime.bin', 'compiler.bin', 'dotnet.bin'])
    fs.copyFileSync(path.join('engine', item), path.join(runtime, item === 'dotnet.bin' ? 'dotnet.mjs' : item))
  await build({
    ...options, entryPoints: ['windows/simulation.ts'], inject: ['windows/native-core.ts'],
    platform: 'node', target: 'node26', format: 'esm', outfile: path.join(runtime, 'simulation.mjs'),
  })
  run(file('bin/Debug/net10.0-windows/Check.dll'))
}

try {
  await build({
    ...options, platform: 'node', format: 'esm', outfile: file('api.mjs'),
    stdin: {
      resolveDir: process.cwd(),
      contents: `export { PlayerPreferences } from './engine/player-prefs'
        export { World } from './engine/world'
        export { openPlayerPrefs } from './player/prefs-profile'
        export { project, validate } from './engine/model'
        export { classesOf } from './engine/managed'`,
    },
  })
  const api = await import(pathToFileURL(file('api.mjs')).href)
  unit(api)
  const project = example(api)
  const unitOnly = process.argv.includes('--unit')
  if (!unitOnly) await web(api, project)
  if (process.argv.includes('--windows')) await windows(project, unitOnly)
} finally {
  fs.rmSync(folder, { recursive: true, force: true, maxRetries: 4, retryDelay: 200 })
}
