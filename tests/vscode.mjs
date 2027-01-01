// SPDX-License-Identifier: MIT
// Usa a extensão empacotada, uma cópia do exemplo da Bancada e um perfil
// descartável. Não lê nem grava as configurações pessoais do VS Code.
import assert from 'node:assert/strict'
import { execFileSync } from 'node:child_process'
import fs from 'node:fs'
import path from 'node:path'
import { pathToFileURL } from 'node:url'
import { Worker } from 'node:worker_threads'
import { build } from 'esbuild'
import { unzipSync } from 'fflate'

const get = (file) => fs.readFileSync(file)
const config = JSON.parse(get('extensions/vscode/package.json'))
const out = path.resolve('build/vscode')
const vsix = path.join(out, config.name + '-' + config.version + '.vsix')
if (!fs.existsSync(vsix)) throw Error('Gere o VSIX com npm run vscode antes de executar o teste.')
const folder = fs.mkdtempSync(path.join(out, 'teste-'))
console.log('Validação em ' + folder)
const root = path.join(folder, 'Exemplo de rotação')
const foreign = path.join(folder, 'CSharp', 'Scripts')
const extract = (base, buffer) => {
  for (const [key, bytes] of Object.entries(unzipSync(buffer))) {
    const file = path.resolve(base, key)
    assert.ok(file.startsWith(base + path.sep))
    if (key.endsWith('/')) continue
    fs.mkdirSync(path.dirname(file), { recursive: true })
    fs.writeFileSync(file, bytes)
  }
}
const fixture = path.join(folder, 'fixture.mjs')
await build({
  stdin: {
    resolveDir: process.cwd(),
    contents:
      "export {torqueStudy} from './editor/torque-study'; export {scriptWorkspace} from './engine/ide'",
  },
  bundle: true,
  platform: 'node',
  format: 'esm',
  outfile: fixture,
  loader: { '.cs': 'text', '.lua': 'text', '.wasm': 'binary', '.png': 'dataurl', '.hlsl': 'text' },
})
const { torqueStudy, scriptWorkspace } = await import(pathToFileURL(fixture).href)
const example = torqueStudy()
const workspace = scriptWorkspace(example, get('engine/runtime.bin'), get('engine/compiler.bin'))
extract(root, workspace)
const source = path.join(root, 'Scripts', 'Rotores.cs')
const original = get(source)
fs.writeFileSync(path.join(root, 'Scripts', 'Teste.cs'), '')
fs.mkdirSync(foreign, { recursive: true })
fs.writeFileSync(path.join(foreign, 'Externo.cs'), 'class Externo { void Update(){ transform. } }')

const unpacked = path.join(folder, 'unpacked')
extract(unpacked, get(vsix))
const extension = path.join(unpacked, 'extension')
const worker = new Worker(path.join(extension, 'service.mjs'), {
  workerData: { root, framework: path.join(extension, 'framework') },
})
let count = 0
const request = (payload) =>
  new Promise((resolve, reject) => {
    const id = ++count
    const onError = (e) => reject(e)
    worker.once('error', onError)
    worker.once('message', (response) => {
      worker.off('error', onError)
      if (response.error) return reject(Error(response.error))
      assert.equal(id, response.id)
      resolve(response.result)
    })
    worker.postMessage({ id, ...payload })
  })
const query = (kind, code) =>
  request({
    kind,
    file: 'Teste.cs',
    offset: code.indexOf('|'),
    buffers: { 'Teste.cs': code.replace('|', '') },
  })
try {
  assert.deepEqual(await request({ kind: 'diagnostics', reload: true }), [])
  const types = await request({ kind: 'types' })
  for (const type of ['Rigidbody2D', 'Physics', 'Camera', 'SomniumBehaviour', 'GameObject', 'Transform'])
    assert.ok(types.includes(type), type)
  const api = await request({ kind: 'api', file: 'Rigidbody2D' })
  assert.ok(api[0].members.some((m) => m.name === 'AddTorque'))
  assert.ok(!api[0].members.some((m) => m.text.includes('private ')))
  const native = 'using Somnium; class Teste : SomniumBehaviour { void Update() { '
  const unity =
    'using UnityEngine; using UnityEngine.SceneManagement; class Teste : MonoBehaviour { void Update() { '
  for (const initial of [native, unity]) {
    const members = await query('complete', initial + 'GetComponent<Rigidbody2D>().| } }')
    assert.ok(members.items.some((m) => m.name === 'useAutoMass'))
    assert.ok(!members.items.some((m) => m.name === 'GetType' && m.key))
    const vector = await query('complete', initial + 'Vector3.| } }')
    assert.ok(vector.items.some((m) => m.name === 'Lerp'))
    assert.ok(!vector.items.some((m) => m.name === 'normalized'))
    const chain = await query('complete', initial + 'transform.position.| } }')
    assert.ok(chain.items.some((m) => m.name === 'normalized'))
    const signature = await query(
      'signature',
      initial + 'GetComponent<Rigidbody2D>().AddForce(new Vector2(1,2), |); } }',
    )
    assert.equal(signature[0].index, 1)
    assert.match(signature[0].text, /ForceMode2D/)
    const wrong =
      initial +
      'var texto = "🌎"; Debug.Log(texto); transform.position = Vector3.zero; transform.Inexistente(); } }'
    const errors = await query('diagnostics', wrong + '|')
    assert.deepEqual(
      errors.map((e) => e.code),
      ['CS1061'],
    )
    const [, start, , end] = errors[0].range
    assert.equal(wrong.slice(start, end), 'Inexistente')
    assert.deepEqual(await query('diagnostics', wrong.replace('Inexistente()', 'Rotate(1, 2, 3)') + '|'), [])
    const binding = await query('complete', initial + 'GetComponent<Camera>()?.| } }')
    assert.ok(binding.items.some((m) => m.name === 'fieldOfView'))
    const comments = await query('complete', initial + '/* transform.| */ } }')
    assert.equal(comments, null)
  }
  assert.deepEqual(await request({ kind: 'diagnostics', reload: true }), [])
  console.log(types.length + ' tipos públicos e ' + count + ' consultas no serviço local aprovadas.')
} finally {
  await worker.terminate()
}

if (!process.argv.includes('--service')) {
  const profile = path.join(folder, 'data')
  const extensions = path.join(folder, 'extensions')
  const args = ['--user-data-dir', profile, '--extensions-dir', extensions]
  const windows = process.platform === 'win32'
  const common = { windowsHide: true, timeout: 120000, stdio: 'inherit' }
  const exe =
    process.env.SOMNIUM_CODE ||
    (windows
      ? path.resolve(
          path.dirname(
            execFileSync('where.exe', ['code.cmd'], { encoding: 'utf8', windowsHide: true })
              .trim()
              .split(/\r?\n/)[0],
          ),
          '..',
          'Code.exe',
        )
      : 'code')
  if (windows) {
    const bin = path.dirname(exe)
    const cmd = get(
      path.join(bin, 'bin', /insiders/i.test(path.basename(exe)) ? 'code-insiders.cmd' : 'code.cmd'),
    ).toString()
    const revision = cmd.match(/\\([0-9a-f]{7,40})\\resources\\app\\out\\cli\.js/i)?.[1] ?? ''
    const js = path.join(bin, revision, 'resources', 'app', 'out', 'cli.js')
    execFileSync(exe, [js, ...args, '--install-extension', vsix], {
      ...common,
      env: { ...process.env, ELECTRON_RUN_AS_NODE: '1' },
    })
  } else execFileSync(exe, [...args, '--install-extension', vsix], common)
  try {
    execFileSync(
      exe,
      [
        ...args,
        '--disable-telemetry',
        '--disable-updates',
        '--skip-welcome',
        '--skip-release-notes',
        '--disable-gpu',
        '--disable-workspace-trust',
        '--extensionDevelopmentPath=' + path.resolve('tests/vscode'),
        '--extensionTestsPath=' + path.resolve('tests/vscode/host.cjs'),
        root,
      ],
      { ...common, stdio: 'pipe' },
    )
  } catch (error) {
    const failure = path.join(folder, 'failure.log')
    if (fs.existsSync(failure)) throw Error(get(failure).toString())
    throw error
  }
  const log = get(path.join(folder, 'checks.log')).toString()
  console.log(log)
  assert.ok(log.endsWith('OK\n'))
  assert.deepEqual(get(source), original)
}
