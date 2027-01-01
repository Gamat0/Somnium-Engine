import '../art/studio.mjs'
import { copyFileSync } from 'node:fs'
copyFileSync('engine/dotnet.bin', 'build/dotnet-loader.mjs')
import { build } from 'esbuild'
import { spawnSync } from 'node:child_process'
const native = process.argv.includes('--x64')
const suite = 'unit'
const outfile = 'build/' + suite + (native ? '-x64' : '') + '.mjs'
if (native) copyFileSync('build/d3d12/Runtime/Somnium.Core.node', 'build/Somnium.Core.node')
await build({
  entryPoints: ['tests/' + suite + '.ts'],
  outfile,
  inject: native ? ['windows/native-core.ts'] : [],
  bundle: true,
  platform: 'node',
  format: 'esm',
  loader: { '.wasm': 'binary', '.png': 'dataurl', '.lua': 'text', '.cs': 'text', '.hlsl': 'text' },
})
process.exitCode =
  spawnSync(process.execPath, ['--test', outfile], {
    stdio: 'inherit',
    windowsHide: true,
    env: { ...process.env, SOMNIUM_TEST_CORE: native ? 'C++ x64' : 'C++ WebAssembly' },
  }).status ?? 1
