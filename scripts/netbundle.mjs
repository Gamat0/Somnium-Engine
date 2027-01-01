// Empacota o interpretador .NET para o Player e o Roslyn para o editor.
// Regere este arquivo distribuível com "npm run managed".
import fs from 'node:fs'
import { build } from 'esbuild'
import { zipSync } from 'fflate'

const folder = 'build/net10/wwwroot/_framework/'
const bind = 'build/dotnet-bundle/'
fs.mkdirSync(bind, { recursive: true })
const editor = {},
  player = {}
const compiler = (name) =>
  name.startsWith('Microsoft.CodeAnalysis') ||
  name === 'Somnium.Compiler.dll' ||
  name === 'Somnium.Editor.dll'
const read = (p) => fs.readFileSync(p, 'utf8')
for (const name of fs.readdirSync(folder)) {
  const p = folder + name
  if (!fs.statSync(p).isFile()) continue
  if (name.endsWith('.js')) {
    let src = read(p).replaceAll('import.meta.url', JSON.stringify('file:///C:/somnium/' + name))
    if (name === 'dotnet.js') {
      const json = src.split('/*json-start*/')[1].split('/*json-end*/')[0]
      const config = JSON.parse(json)
      delete config.resources.satelliteResources
      const game = structuredClone(config)
      game.resources.assembly = game.resources.assembly.filter((r) => !compiler(r.name))
      src = src.replace(
        /\/\*json-start\*\/[\s\S]+?\/\*json-end\*\//,
        () => '(globalThis.somniumEditor?' + JSON.stringify(config) + ':' + JSON.stringify(game) + ')',
      )
      // Esbuild vincula os dois módulos correspondentes sem depender de um URL da rede.
      const runtime = 'import(/*! webpackIgnore: true */e.resolvedUrl)'
      const native = 'import(/*! webpackIgnore: true */t.resolvedUrl)'
      if (!src.includes(runtime) || !src.includes(native))
        throw Error('Verifique a versão do SDK e o carregador do ambiente .NET.')
      src = src
        .replace(runtime, "import('./dotnet.runtime.js')")
        .replace(native, "import('./dotnet.native.js')")
    }
    fs.writeFileSync(bind + name, src)
  } else if (name.endsWith('.dll') || name === 'dotnet.native.wasm') {
    const out = compiler(name) ? editor : player
    out[name] = fs.readFileSync(p)
  }
}
fs.copyFileSync('managed/vm/boot.mjs', bind + 'boot.mjs')
const boot = await build({
  entryPoints: [bind + 'boot.mjs'],
  write: false,
  bundle: true,
  format: 'esm',
  target: 'es2022',
  minify: true,
  external: ['module', 'process'],
})
const loader = '(async()=>{' + boot.outputFiles[0].text + '})();'
if (/<\/script/i.test(loader)) throw Error('Texto inválido no carregador.')
fs.writeFileSync('engine/dotnet.bin', loader)
for (const [file, group] of [
  ['runtime', player],
  ['compiler', editor],
]) {
  const entries = Object.fromEntries(
    Object.entries(group).map(([name, bytes]) => [name, [bytes, { mtime: new Date(2000, 0, 1) }]]),
  )
  const packed = zipSync(entries, { level: 7 })
  fs.writeFileSync('engine/' + file + '.bin', packed)
  console.log(file, (packed.length / 1048576).toFixed(2) + ' MiB')
}
const runtime = '.deps/nuget/microsoft.netcore.app.runtime.mono.browser-wasm/10.0.16/'
fs.copyFileSync(runtime + 'LICENSE.TXT', 'licenses/DotNet.txt')
fs.copyFileSync(runtime + 'THIRD-PARTY-NOTICES.TXT', 'licenses/DotNet-NOTICES.txt')
const roslyn = read('.deps/nuget/microsoft.codeanalysis.common/5.0.0/ThirdPartyNotices.rtf')
  .split('The MIT License (MIT)')[1]
  .split('================================')[0]
  .replaceAll('\\par', '\n')
  .replace('\\highlight0', '')
  .trim()
fs.writeFileSync(
  'licenses/Roslyn.txt',
  'Microsoft.CodeAnalysis.CSharp e Microsoft.CodeAnalysis.Common 5.0.0\n.NET Compiler Platform\nhttps://github.com/dotnet/roslyn\nThe MIT License (MIT)\n\n' +
    roslyn +
    '\n',
)
