import { build } from 'esbuild'
import { readFileSync as read, writeFileSync as write, existsSync, mkdirSync, readdirSync } from 'node:fs'
import '../art/studio.mjs'
import { localArt } from '../art/identity.mjs'

const folder = 'dist'
mkdirSync(folder, { recursive: true })
const text = (p) => read(p, 'utf8')
const dev = process.argv.includes('--dev')
const options = {
  bundle: true,
  write: false,
  minify: !dev,
  target: 'es2022',
  charset: 'utf8',
  legalComments: 'inline',
  loader: {
    '.hlsl': 'text',
    '.lua': 'text',
    '.cs': 'text',
    '.wasm': 'binary',
    '.woff2': 'dataurl',
    '.png': 'dataurl',
    '.webp': 'dataurl',
    '.svg': 'dataurl',
    '.md': 'text',
  },
}
const license = (packages, desktop) => {
  let result = 'Somnium Engine ' + JSON.parse(text('package.json')).version + '\n\n' + text('LICENSE')
  for (const f of readdirSync('licenses'))
    if (desktop || !f.startsWith('WebView2')) result += '\n\n' + f + '\n' + text('licenses/' + f)
  for (const name of packages) {
    const dir = 'node_modules/' + name + '/'
    const l = readdirSync(dir).find((f) => /^license(\.md|\.txt)?$/i.test(f))
    result += '\n\n' + name + ' ' + JSON.parse(text(dir + 'package.json')).version + '\n' + text(dir + l)
  }
  return result
}
const libraries = ['three', 'fflate', 'zod']
const playerLicenses = license(libraries, false)
const deps = Object.entries(JSON.parse(text('package-lock.json')).packages)
  .filter(([k, v]) => k && !v.dev)
  .map(([k]) => k.slice(13))
const allLicenses =
  license(deps, true) +
  (localArt
    ? '\n\nArte privada do Hub\nA prévia SOMNIUM.png do arquivo de referência é do respectivo titular e está excluída da licença MIT. O código-fonte usa uma arte livre gerada separadamente.\n'
    : '')
write(folder + '/Licencas.txt', allLicenses)
write(folder + '/Player-Licencas.txt', license(libraries, true))
async function html(entry, head, body, title, define, notice, inject = []) {
  const result = await build({
    ...options,
    entryPoints: [entry],
    outdir: 'build/bundle',
    define,
    inject,
    metafile: true,
  })
  const css = result.outputFiles.find((f) => f.path.endsWith('.css'))?.text || ''
  const js = result.outputFiles.find((f) => f.path.endsWith('.js')).text
  write('build/' + title + '-modules.json', JSON.stringify(result.metafile.inputs, null, 2))
  return (
    '<!DOCTYPE html><html lang="pt-BR"><head><meta charset="utf-8"><title>' +
    title +
    '</title>' +
    '<meta name="viewport" content="width=device-width,initial-scale=1,user-scalable=no"><meta name="color-scheme" content="dark">' +
    "<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; script-src 'unsafe-inline' 'wasm-unsafe-eval'; worker-src blob:;" + (entry==='editor/index.tsx'?' frame-src blob:;':'') + " img-src blob: data:; style-src 'unsafe-inline'; font-src data:; connect-src blob: data:; media-src blob: data:;\">" +
    '<link rel="icon" href="data:image/svg+xml;base64,' +
    read('build/art/favicon.svg').toString('base64') +
    '"><style>body{margin:0;background:#0c111a;color:white}*{box-sizing:border-box}' +
    css +
    '</style>' +
    head +
    '</head><body>' +
    body +
    '<script>' +
    js +
    '</script><template id="licencas">' +
    notice.replaceAll('&', '&amp;').replaceAll('<', '&lt;') +
    '</template></body></html>'
  )
}
const makePlayer = (examples = false) => html(
  'player/index.ts',
  '',
  'SOMNIUM_MANAGED_ASSETS<script id="somnium" type="application/octet-stream">SOMNIUM_PAYLOAD</script>',
  examples ? 'Somnium Exemplos' : 'Somnium Player',
  examples ? {} : { SOMNIUM_EXAMPLE_LOOK: 'undefined' },
  playerLicenses,
  examples ? ['player/example-look.ts'] : [],
)
const player = await makePlayer()
write('build/player.html', player)
const worker = (await build({ ...options, entryPoints: ['engine/worker.ts'], format: 'iife' })).outputFiles[0]
  .text
if (process.argv.includes('--player-template')) {
  const library = 'build/d3d12/Library/'
  mkdirSync(library, { recursive: true })
  write(library + 'Player.template', player)
  write(library + 'Worker.txt', worker)
  console.log('Modelos portáteis do Player Web prontos.')
  process.exit(0)
}
const samples = await build({
  ...options,
  entryPoints: [
    'editor/templates.ts',
    'editor/forest.ts',
    'editor/hangar.ts',
    'editor/duet.ts',
    'editor/labs.ts',
    'engine/model.ts',
    'engine/export.ts',
    'scripts/cli.ts',
    'scripts/csharp-cli.ts',
  ],
  platform: 'node',
  format: 'esm',
  outdir: 'build/apps',
  outExtension: { '.js': '.mjs' },
})
for (const f of samples.outputFiles) {
  mkdirSync(f.path.slice(0, Math.max(f.path.lastIndexOf('/'), f.path.lastIndexOf('\\'))), { recursive: true })
  write(f.path, f.contents)
}
const { makeProject, templates } = await import('../build/apps/editor/templates.mjs')
const { standalone, binaryTag } = await import('../build/apps/engine/export.mjs')
const { compile, editorCatalog } = await import('../build/apps/scripts/csharp-cli.mjs')
const loader = text('engine/dotnet.bin')
const runtime =
  binaryTag('runtime', read('engine/runtime.bin', 'base64')) +
  binaryTag('dotnet', loader) +
  binaryTag('worker', worker)
const editorResources = runtime + binaryTag('compiler', read('engine/compiler.bin', 'base64'))
write('build/dotnet-loader.mjs', loader)
write('build/runtime.html', runtime)
const examplePlayer = await makePlayer(true)
mkdirSync('build/games', { recursive: true })
for (const t of templates.filter((t) => !['flat', 'space'].includes(t.key))) {
  const p = makeProject(t.key, t.name)
  write('build/games/' + t.key + '.html', standalone(p, examplePlayer, await compile(p), runtime))
  write('build/games/' + t.key + '.somnium', JSON.stringify(p, null, 2))
}
const { forestStudy } = await import('../build/apps/editor/forest.mjs')
const { hangarStudy } = await import('../build/apps/editor/hangar.mjs')
const { duetStudy } = await import('../build/apps/editor/duet.mjs')
const { impactStudy, pipelineStudy, torqueStudy, pendulumStudy } = await import('../build/apps/editor/labs.mjs')
const observatory = JSON.parse(text('art/observatory.json'))
const fireflies = {
  ...observatory,
  start: observatory.scenes.find((s) => s.name === 'Vagalumes').id,
  goal: 'Reúna as oito luzes    ·    A e D ou setas para mover    ·    Espaço para voar',
}
mkdirSync('build/studies', { recursive: true })
for (const [key, p] of [
  ['cursor', (await import('./cursor-study.mjs')).cursorStudy(await import('../build/apps/engine/model.mjs'))],
  ['cais', (await import('./cais.mjs')).cais(await import('../build/apps/engine/model.mjs'))],
  ['skybox', (await import('./skybox-example.mjs')).default],
  ['forest', forestStudy()],
  ['hangar', hangarStudy(read('art/guide/Guia.glb', 'base64'))],
  ['duet', duetStudy(read('art/guide/Guia.glb', 'base64'))],
  ['impact', impactStudy()],
  ['torque', torqueStudy()],
  ['pendulum', pendulumStudy()],
  ['pipelines', pipelineStudy(JSON.parse(text('art/pipelines.json')))],
  ['observatory', observatory],
  ['fireflies', fireflies],
]) {
  write('build/studies/' + key + '.html', standalone(p, player, await compile(p), runtime))
  write('build/studies/' + key + '.somnium', JSON.stringify(p, null, 2))
}
if (!process.argv.includes('--games')) {
  // Artigos compartilhados entre os leitores offline. Não entram nos jogos.
  const guides = readdirSync('docs')
    .filter((f) =>
      /^(?:[a-z0-9-]+-Windows|Windows|Atalhos-Web|Seguir-selecao-Web|Sombras-D3D12|Sombras-locais-(?:Web|D3D12)|Luz-local-Inspector|Luzes-locais-D3D12|Campos-serializados|Acoes-de-entrada|CSharp-Runtime|Volumes-CSharp|Pilha-de-cameras|Passes-de-tela|Subgrafos-Unity|Matrizes-Camera|Cores-API|Terreno-e-Mapas|Prisma|Contatos-e-Gravidade|Forcas-Acumuladas|Sincronizacao-Fisica|Dobradicas(?:-CSharp)?|Consultas-de-malha|Distancia-2D|Fisica-no-Editor-Web)\.md$/i.test(f),
    )
    .sort()
    .map((file) => {
      const source = text('docs/' + file)
        .replace(/^\uFEFF/, '')
        .replaceAll('\r\n', '\n')
      if (!source.startsWith('# ')) throw Error('Capítulo sem título em ' + file)
      const name = file.slice(0, -3)
      const title = source.split('\n', 1)[0].slice(2).trim()
      return ['guia-' + name.toLowerCase(), title, source, name]
    })
  const help = { SOMNIUM_LICENSES: JSON.stringify(allLicenses), SOMNIUM_GUIDES: JSON.stringify(guides) }
  const manual = await html('editor/book.tsx', '', '<div id="root"></div>', 'Manual da Somnium', help, '')
  write(folder + '/Manual.html', manual)
  const app = await html(
    'editor/index.tsx',
    '',
    editorResources + '<div id="root"></div>',
    'Somnium',
    {
      SOMNIUM_PLAYER: JSON.stringify(player),
      SOMNIUM_BUILD: JSON.stringify(dev ? 'development' : 'release'),
      SOMNIUM_CATALOG: await editorCatalog(),
      ...help,
    },
    allLicenses,
  )
  write(folder + '/index.html', app)
  console.log('Somnium ' + (app.length / 1048576).toFixed(1) + ' MB')
}
console.log('Player ' + (player.length / 1048576).toFixed(1) + ' MB')
