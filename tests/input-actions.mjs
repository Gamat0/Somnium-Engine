// SPDX-License-Identifier: MIT
// O worker Web e a simulação do Windows recebem o mesmo roteiro em memória.
// Não são consultados teclado, mouse ou controle físicos.
import assert from 'node:assert/strict'
import { spawn } from 'node:child_process'
import { once } from 'node:events'
import fs from 'node:fs'
import path from 'node:path'
import { createInterface } from 'node:readline'
import { pathToFileURL } from 'node:url'
import { Worker } from 'node:worker_threads'
import { build } from 'esbuild'
import { unzlibSync, strFromU8 } from 'fflate'
import { configureAxes, verifyAxes } from './input-axes.mjs'

const tmp = fs.mkdtempSync(path.resolve('build/action-check-'))
const file = (name) => path.join(tmp, name)
const options = { bundle: true, loader: { '.wasm': 'binary', '.lua': 'text', '.hlsl': 'text' } }
const probe = `using Somnium;

public class InputProbe : SomniumBehaviour
{
    string early = "";
    string current = "";

    static string State(bool held, bool down, bool up)
    {
        return (held ? "H" : "-") + (down ? "D" : "-") + (up ? "U" : "-");
    }

    static string Button(string name)
    {
        return State(Input.GetButton(name), Input.GetButtonDown(name), Input.GetButtonUp(name));
    }

    static string Sample()
    {
        return Button("Esquiva") + " " +
            State(Input.GetKey(KeyCode.Q), Input.GetKeyDown("q"), Input.GetKeyUp(KeyCode.Q)) + " " +
            State(Input.GetMouseButton(3), Input.GetMouseButtonDown(3), Input.GetMouseButtonUp(3)) + " " +
            Button("Ação rápida") + " " + Button("Jump") + " " + Button("Fire1");
    }

    void FixedUpdate() { early = Sample(); }
    void Update() { current = Sample(); }
    void LateUpdate()
    {
        if (early != current || current != Sample()) Debug.LogError("Um evento desapareceu no meio do passo.");
        Debug.Log("ACTION " + Time.frameCount + " " + current);
    }
}`

const down = 'HD-', up = '--U', tap = '-DU', held = 'H--'
const row = (flags = {}) => ['dash', 'q', 'mouse', 'quick', 'jump', 'fire'].map((k) => flags[k] ?? '---').join(' ')
const none = row()
const packets = [
  [[], [], none],
  [['KeyQ'], ['KeyQ'], row({ dash: down, q: down }), row({ dash: held, q: held }), row({ dash: held, q: held })],
  [['KeyQ', 'Mouse3'], ['Mouse3'], row({ dash: held, q: held, mouse: down })],
  [['Mouse3'], [], row({ dash: held, q: up, mouse: held })],
  [[], [], row({ dash: up, mouse: up }), none],
  [[], ['Mouse3', 'KeyQ'], row({ dash: tap, mouse: tap, q: tap }), none],
  [['pad:y'], ['pad:y'], row({ dash: down })],
  [[], [], row({ dash: up }), none],
  [['pad:rt'], ['pad:rt'], row({ quick: down })],
  [['pad:rt', 'Mouse4'], ['Mouse4'], row({ quick: held })],
  [['Mouse4'], [], row({ quick: held })],
  [[], [], row({ quick: up })],
  [['Space', 'pad:fire'], ['Space', 'pad:fire'], row({ jump: down, fire: down }), row({ jump: held, fire: held })],
  [[], [], row({ jump: up, fire: up }), none],
  [['pad:jump', 'Mouse0'], ['pad:jump', 'Mouse0'], row({ jump: down, fire: down })],
  [[], [], row({ jump: up, fire: up })],
  [['KeyQ'], ['KeyQ'], row({ dash: down, q: down })],
  [['KeyQ'], ['KeyQ'], row({ dash: held, q: 'HDU' })],
  [[], [], row({ dash: up, q: up }), none],
]

async function checkFrames(label, tick) {
  let frame = 0
  for (const [held, taps, ...expected] of packets) {
    const reply = await tick({
      steps: expected.length, held, taps, clicks: [], language: 'pt-BR',
      pad: [0, 0], rightStick: [0, 0], pointer: [0, 0], look: [0, 0],
    })
    assert.deepEqual(reply.events.filter((e) => e.error), [])
    const logged = reply.events.filter((e) => e.kind === 'log' && e.text.includes('ACTION '))
      .map((e) => e.text.slice(e.text.indexOf('ACTION ') + 7))
    assert.deepEqual(logged, expected.map((value) => ++frame + ' ' + value), label + ' · quadro ' + frame)
    for (const [index, signal, message] of [[1, 'D', 'Esquiva iniciada'], [2, 'U', 'Esquiva encerrada']])
      assert.equal(reply.events.filter((e) => e.kind === 'log' && e.text.includes(message)).length,
        expected.filter((value) => value[index] === signal).length, message)
    assert.equal(reply.state?.frame ?? reply.frame, frame)
  }
  console.log(label + ' · ' + frame + ' quadros C# e três fases por quadro')
  await verifyAxes(tick,label)
}

function projectData(api) {
  const source = api.project('Entradas', '3D')
  assert(!Object.hasOwn(api.validate(source), 'inputActions'))
  for (const [key, codes] of Object.entries(source.input)) {
    for (const code of [...codes.split(','), 'pad:' + key]) {
      const input = new api.Input(source.input)
      input.press(code)
      assert(input.has(key, true) && input.has(key))
      input.finishStep()
      assert(input.has(key) && !input.has(key, true))
      input.release(code)
      assert(input.released(key))
      input.finishStep()
      assert(!input.released(key))
    }
  }
  const binding = (name, bindings = 'KeyQ') => ({ name, bindings })
  for (const invalid of [
    [binding('Jump')], [binding('fire1')], [binding('KeyQ')], [binding('Mouse0')],
    [binding('Teste'), binding('teste')], [binding('á'), binding('a\u0301')],
    [binding('Começo ')], [binding('1')], [binding('')], [binding('A'.repeat(49))],
    [binding('Teste', 'Mouse5')], [binding('Teste', 'KeyX,KeyX')], [binding('Teste', 'KeyZ,')],
    [binding('Teste', 'pad:unknown')], Array.from({ length: 65 }, (_, i) => binding('A' + i)),
  ]) assert.throws(() => api.validate({ ...source, inputActions: invalid }))
  source.inputActions = [
    binding('Esquiva', 'KeyQ, Mouse3, pad:y'),
    binding('Ação rápida', 'Mouse4,pad:rt'),
    binding('Reservada', ''),
  ]
  const guide = fs.readFileSync('docs/Acoes-de-entrada.md', 'utf8')
  const sample = guide.split('```csharp')[1].split('```')[0].trim()
  source.scripts = [{ id: 'probe', name: 'InputProbe.cs', code: probe }, { id: 'demo', name: 'Esquiva.cs', code: sample }]
  configureAxes(source,api)
  source.scenes[0].entities[0].components = source.scripts.map(({ id }) => ({
    id: 'action-' + id, script: id, enabled: true, values: {},
  }))
  const checked = api.validate(JSON.parse(JSON.stringify(source)))
  assert.deepEqual(checked.inputActions, source.inputActions)
  const input = new api.Input(checked.input, checked.inputActions)
  input.press('Reservada')
  assert(!input.has('Reservada') && !input.has('Reservada', true))
  input.clear()
  input.press('Mouse3')
  assert(input.has('Esquiva', true))
  input.finishStep()
  input.clear()
  assert(!input.has('Esquiva') && !input.released('Esquiva'))
  return checked
}

function checkPad(api) {
  const buttons = Array.from({ length: 16 }, () => ({ value: 0, pressed: false }))
  const device = { buttons, axes: [0.5, -0.5, 0, 0], connected: true }
  const input = new api.Input(api.project('Controle', '2D').input)
  const mapping = ['jump', 'use', 'fire', 'y', 'lb', 'rb', 'lt', 'rt', 'back', 'start', 'ls', 'rs', 'up', 'down', 'left', 'right']
  const existing = Object.getOwnPropertyDescriptor(navigator, 'getGamepads')
  Object.defineProperty(navigator, 'getGamepads', { configurable: true, value: () => [device] })
  try {
    for (const [index, code] of mapping.entries()) {
      const trigger = index === 6 || index === 7
      buttons[index] = { value: trigger ? 0.5 : 1, pressed: !trigger }
      input.poll()
      assert.deepEqual([...input.held], ['pad:' + code])
      assert.deepEqual([...input.taps], ['pad:' + code])
      input.finishStep()
      input.poll()
      assert.equal(input.taps.size, 0)
      buttons[index] = { value: trigger ? 0.499 : 0, pressed: false }
      input.poll()
      assert(input.released('pad:' + code))
      input.finishStep()
    }
    assert.deepEqual(input.pad, [0.5, 0.5])
    device.connected = false
    input.poll()
    assert.equal(input.axis('x'), 0)
  } finally {
    if (existing) Object.defineProperty(navigator, 'getGamepads', existing)
    else delete navigator.getGamepads
  }
}

// Apenas a troca de mensagens é adaptada para o Node. O código Web do World,
// o worker do produto e o runtime .NET WebAssembly são os de produção.
async function web(project, api, source) {
  const channel = `import { parentPort } from 'node:worker_threads'
globalThis.self = globalThis
globalThis.postMessage = (value, transfer) => parentPort.postMessage(value, transfer)
globalThis.addEventListener = (name, handler) => {
  if (name === 'message') parentPort.on('message', (data) => handler({data}))
}
`
  fs.writeFileSync(file('worker.mjs'), channel + fs.readFileSync('engine/dotnet.bin', 'utf8') + '\n' + source)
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
    const compilation = await request('compile', JSON.stringify(project.scripts))
    assert.equal(compilation.ok, true, JSON.stringify(compilation.diagnostics))
    const packed = JSON.parse(strFromU8(unzlibSync(Buffer.from(api.pack(project, compilation), 'base64'))))
    assert.deepEqual(packed.inputActions, project.inputActions)
    assert.deepEqual(packed.inputAxes, project.inputAxes)
    assert.equal(packed.scripts[0].code, '')
    const { managed, ...build } = packed
    await request('start', {
      project: { ...build, scripts: [], assets: [] }, scripts: managed,
      language: 'pt-BR', scene: build.start, saves: [],
    })
    await checkFrames('Worker Web · C++ WebAssembly', (input) => request('tick', input))
    await request('stop')
  } finally {
    await worker.terminate()
  }
}

// O teste opcional no navegador usa ManagedWorker e RemoteSession diretamente,
// em uma página local de teste, sem enviar eventos ao teclado ou ao mouse.
async function inBrowser(project, api, source) {
  const { browser, watch } = await import('./browser.mjs')
  const host = await browser()
  try {
    const page = await host.newPage()
    const verify = watch(page)
    const modules = [
      api.binaryTag('dotnet', fs.readFileSync('engine/dotnet.bin', 'utf8')),
      api.binaryTag('worker', source),
      api.binaryTag('runtime', fs.readFileSync('engine/runtime.bin', 'base64')),
      api.binaryTag('compiler', fs.readFileSync('engine/compiler.bin', 'base64')),
    ]
    fs.writeFileSync(file('input.html'), '<!doctype html><meta charset="UTF-8">' + modules.join('\n'))
    await page.goto(pathToFileURL(file('input.html')).href)
    const runner = await build({
      ...options, platform: 'browser', target: 'es2022', format: 'iife', write: false,
      stdin: {
        resolveDir: process.cwd(),
        contents: `import { ManagedWorker } from './engine/managed'
import { playerData } from './engine/export'
import { World } from './engine/world'
import { RemoteSession } from './player/remote'

window.startInputTest = async (source) => {
  const compiler = new ManagedWorker()
  let exported
  try {
    await compiler.init(true)
    const result = await compiler.call('compile', JSON.stringify(source.scripts))
    if (!result.ok) throw Error(JSON.stringify(result.diagnostics))
    exported = playerData(source, result)
  } finally {
    compiler.dispose()
  }
  let events = []
  const output = {
    language: 'pt-BR',
    log: (text, error) => events.push({ kind: 'log', text, error }),
    sound: () => {}, stopSound: () => {},
  }
  const world = new World(exported.project, source.start, output, true)
  const remote = new RemoteSession(world, output)
  await remote.start(exported.managed, [])
  window.inputTestTick = async ({ held, taps, steps, ...sample }) => {
    events = []
    const input = world.input
    Object.assign(input,{gamepads:[],touches:[],touchSupported:false,...sample})
    for (const code of input.held) if (!held.includes(code) || taps.includes(code)) input.release(code)
    for (const code of taps) {
      input.press(code)
      if (!held.includes(code)) input.release(code)
    }
    await remote.advance(steps)
    return { events, frame: world.frame }
  }
  window.stopInputTest = () => { remote.dispose(); world.dispose() }
}`,
      },
    })
    await page.addScriptTag({ content: runner.outputFiles[0].text })
    await page.evaluate((value) => window.startInputTest(value), project)
    await checkFrames('Navegador · RemoteSession e Web Worker', (input) =>
      page.evaluate((value) => window.inputTestTick(value), input))
    await page.evaluate(() => window.stopInputTest())
    verify()
  } finally {
    await host.close()
  }
}

async function native(project) {
  await build({
    ...options, entryPoints: ['windows/simulation.ts'], inject: ['windows/native-core.ts'],
    platform: 'node', target: 'node26', format: 'esm', outfile: file('simulation.mjs'),
  })
  fs.copyFileSync('build/d3d12/Runtime/Somnium.Core.node', file('Somnium.Core.node'))
  for (const item of ['runtime.bin', 'compiler.bin', 'dotnet.bin'])
    fs.copyFileSync(path.join('engine', item), file(item === 'dotnet.bin' ? 'dotnet.mjs' : item))
  const child = spawn(process.execPath, ['--permission', '--allow-fs-read=.', '--allow-addons', 'simulation.mjs'], {
    cwd: tmp, windowsHide: true, stdio: ['pipe', 'pipe', 'inherit'], timeout: 120000,
  })
  const closed = once(child, 'close')
  const lines = createInterface({ input: child.stdout, crlfDelay: Infinity })[Symbol.asyncIterator]()
  async function request(data) {
    child.stdin.write(JSON.stringify(data) + '\n')
    const line = await lines.next()
    if (line.done) throw Error('A simulação foi encerrada durante a verificação.')
    const response = JSON.parse(line.value)
    if (response.error) throw Error(response.error)
    return response
  }
  try {
    const start = await request({ op: 'start', project, scene: project.start, language: 'pt-BR' })
    assert.equal(start.state.kernel, 'C++ x64')
    await checkFrames('Windows · C++ x64', (input) => request({ op: 'tick', ...input }))
    await request({ op: 'stop' })
  } finally {
    child.stdin.end()
    child.kill()
    await closed
  }
}

try {
  await build({
    ...options, platform: 'node', format: 'esm', outfile: file('api.mjs'),
    stdin: {
      resolveDir: process.cwd(),
      contents: "export {Input} from './engine/input'; export {newAxis} from './engine/input-axes'; export {project, validate} from './engine/model'; export {pack, binaryTag} from './engine/export'",
    },
  })
  const api = await import(pathToFileURL(file('api.mjs')).href)
  const project = projectData(api)
  checkPad(api)
  const worker = await build({
    ...options, entryPoints: ['engine/worker.ts'], platform: 'browser', minify: true,
    target: 'es2022', format: 'iife', write: false,
  })
  const source = worker.outputFiles[0].text
  await web(project, api, source)
  if (process.argv.includes('--x64')) await native(project)
  if (process.argv.includes('--browser')) await inBrowser(project, api, source)
} finally {
  fs.rmSync(tmp, { recursive: true, force: true, maxRetries: 4, retryDelay: 200 })
}
